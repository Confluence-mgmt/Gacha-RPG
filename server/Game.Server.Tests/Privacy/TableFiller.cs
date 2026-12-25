using Game.Server.Privacy;
using Npgsql;

namespace Game.Server.Tests.Privacy;

/// <summary>
/// Puts a row for a player into every table that there is, also into those of a feature that this test has never heard of. It
/// asks the database what they look like, so nobody has to write rows for it. Only in a database of its own: it takes the CHECKs
/// away, because no general value fits all of them.
/// </summary>
internal sealed class TableFiller(string database, IReadOnlyList<PlayerTable> tables)
{
    private readonly Dictionary<(string Table, Guid Player), Dictionary<string, string?>> written = [];
    private int next = 100;

    public TableCatalog Catalog { get; private set; } = null!;

    public async Task PrepareAsync()
    {
        await using var source = NpgsqlDataSource.Create(database);
        Catalog = await TableCatalog.ReadAsync(source.CreateCommand, default);
        await using var drop = source.CreateCommand(
            """
            DO $$ DECLARE one record; BEGIN
                FOR one IN SELECT conrelid::regclass AS owner, conname FROM pg_constraint WHERE contype = 'c' AND connamespace = 'public'::regnamespace
                LOOP EXECUTE format('ALTER TABLE %s DROP CONSTRAINT %I', one.owner, one.conname); END LOOP;
            END $$
            """);
        await drop.ExecuteNonQueryAsync();
    }

    /// <summary>All dates are far away, so that nothing goes because it is old.</summary>
    /// <remarks>Not into a table with a Where: no general row fits one. Each of those has a test of its own.</remarks>
    /// <param name="name">Is in every text of the player, but for a row that belongs to the other one too.</param>
    /// <param name="other">Stands in every column that holds somebody else.</param>
    public async Task FillAsync(Guid player, string name, Guid other)
    {
        // Rows that no real change would write beside each other. The triggers that guard such changes rest meanwhile,
        // and so do links to tables that are about no player and stay empty.
        await using var source = NpgsqlDataSource.Create(database + ";Options=-c session_replication_role=replica");
        var modes = await TriggersRestAsync(source);
        var account = ColumnsOf(TableCatalog.Players).ToDictionary(column => column.Name, column => (string?)Value(column, name));
        account["id"] = player.ToString();
        written[(TableCatalog.Players, player)] = account;
        written.TryAdd((TableCatalog.Players, other), new() { ["id"] = other.ToString() });
        await using (var update = source.CreateCommand($"UPDATE players SET {string.Join(", ", account.Where(cell => cell.Key != "id").Select(cell => $"{cell.Key} = {Typed(TableCatalog.Players, cell)}"))} WHERE id = '{player}'"))
            await update.ExecuteNonQueryAsync();

        var left = tables.Where(table => table is { NoPlayersBecause: null, Where: null } && table.Name != TableCatalog.Players).ToList();
        while (left.Count > 0)
        {
            var table = left.First(one => !Catalog.Links.Any(link => link.From == one.Name && link.To != one.Name && left.Any(l => l.Name == link.To)));
            left.Remove(table);
            var row = ColumnsOf(table.Name).ToDictionary(column => column.Name, column => (string?)Value(column, IsShared(table) ? "both" : name));
            foreach (var link in Catalog.Links.Where(link => link.From == table.Name && link.To != table.Name))
                for (var i = 0; i < link.Columns.Length; i++)
                {
                    var owner = link.To == TableCatalog.Players && link.Columns[i] != table.Whose.FirstOrDefault() ? other : player;
                    if (written.TryGetValue((link.To, owner), out var target)) row[link.Columns[i]] = target[link.ToColumns[i]];
                }
            foreach (var (whose, i) in table.Whose.Select((column, i) => (column, i)))
                row[whose] = ColumnsOf(table.Name).Single(c => c.Name == whose).Type == "uuid[]" ? $"{{{player},{other}}}" : (i == 0 ? player : other).ToString();
            foreach (var also in table.AlsoRemovedBy) row[also] = other.ToString();
            written[(table.Name, player)] = row;
            // What making the account wrote goes first: one row for each player and table.
            if (table.StaysBecause == null)
            {
                await using var clean = source.CreateCommand($"DELETE FROM {table.Name} WHERE player_id = '{player}'");
                if (row.ContainsKey("player_id")) await clean.ExecuteNonQueryAsync();
            }
            await using var insert = source.CreateCommand(
                $"INSERT INTO {table.Name} ({string.Join(", ", row.Keys)}) OVERRIDING SYSTEM VALUE VALUES ({string.Join(", ", row.Select(cell => Typed(table.Name, cell)))})");
            await insert.ExecuteNonQueryAsync();
        }
        await using var on = source.CreateCommand(modes);
        await on.ExecuteNonQueryAsync();
    }

    /// <returns>What makes them work again, each as it was.</returns>
    private static async Task<string> TriggersRestAsync(NpgsqlDataSource source)
    {
        await using var read = source.CreateCommand(
            """
            SELECT coalesce(string_agg(format('ALTER TABLE %s ENABLE %s TRIGGER %I;', tgrelid::regclass, CASE tgenabled WHEN 'A' THEN 'ALWAYS' WHEN 'R' THEN 'REPLICA' ELSE '' END, tgname), ' '), ''),
                coalesce(string_agg(format('ALTER TABLE %s DISABLE TRIGGER %I;', tgrelid::regclass, tgname), ' '), '')
            FROM pg_trigger WHERE NOT tgisinternal AND tgenabled <> 'D'
            """);
        string again, rest;
        await using (var row = await read.ExecuteReaderAsync())
        {
            await row.ReadAsync();
            (again, rest) = (row.GetString(0), row.GetString(1));
        }
        await using var stop = source.CreateCommand(rest);
        await stop.ExecuteNonQueryAsync();
        return again;
    }

    /// <summary>A row that belongs to more than one player: two friends, a list of fighters.</summary>
    public bool IsShared(PlayerTable table) => table.Whose.Count > 1 || ColumnsOf(table.Name).Any(column => column.Type == "uuid[]" && table.Whose.Contains(column.Name));

    /// <summary>What the row of this player has there.</summary>
    public string? Written(string table, Guid player, string column) => written[(table, player)][column];

    /// <summary>Every row of the database as text, with its table in front.</summary>
    public async Task<string[]> RowsAsync()
    {
        await using var source = NpgsqlDataSource.Create(database);
        var rows = new List<string>();
        foreach (var table in Catalog.Columns.Select(column => column.Table).Distinct())
        {
            await using var read = source.CreateCommand($"SELECT to_jsonb(t)::text FROM {table} t");
            await using var row = await read.ExecuteReaderAsync();
            while (await row.ReadAsync()) rows.Add($"{table}: {row.GetString(0)}");
        }
        return [.. rows];
    }

    private string Typed(string table, KeyValuePair<string, string?> cell) => $"{Literal(cell.Value)}::{ColumnsOf(table).Single(column => column.Name == cell.Key).Type}";

    private IEnumerable<TableColumn> ColumnsOf(string table) => Catalog.Columns.Where(column => column.Table == table);

    private string Value(TableColumn column, string name)
    {
        var number = ++next;
        return column.Type switch
        {
            var list when list.EndsWith("[]", StringComparison.Ordinal) =>
                $"{{\"{Value(column with { Type = list[..^2] }, name).Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"}}",
            "uuid" => Guid.NewGuid().ToString(),
            "boolean" => "true",
            "smallint" or "integer" or "bigint" or "xid8" or "numeric" or "oid" or "double precision" or "real" => number.ToString(),
            "date" => new DateOnly(2041, 1, 1).AddDays(number).ToString("yyyy-MM-dd"),
            "timestamp with time zone" => new DateTime(2041, 1, 1).AddHours(number).ToString("yyyy-MM-dd HH:00:00+00"),
            "json" or "jsonb" => $$"""{"of": "{{name}} {{number}}"}""",
            "bytea" => @"\x" + Convert.ToHexString(System.Text.Encoding.UTF8.GetBytes($"{name} {number}")),
            "text" => $"{name} {number}",
            _ => throw new NotSupportedException($"{column.Table}.{column.Name} is {column.Type}: say here what to put into one"),
        };
    }

    private static string Literal(string? value) => value == null ? "NULL" : $"'{value.Replace("'", "''", StringComparison.Ordinal)}'";
}
