using Npgsql;

namespace Game.Server.Privacy;

/// <param name="CanBeCleared">It may be empty, or has a default.</param>
public sealed record TableColumn(string Table, string Name, string Type, bool CanBeCleared);

/// <summary>From columns of one table to those of another.</summary>
public sealed record TableLink(string From, string[] Columns, string To, string[] ToColumns);

/// <summary>What tables there really are. Asked from the database each time, so that nobody has to keep a list right.</summary>
/// <param name="AddOnly">Tables from which nothing can be removed.</param>
public sealed record TableCatalog(IReadOnlyList<TableColumn> Columns, IReadOnlyList<TableLink> Links, IReadOnlySet<string> AddOnly)
{
    /// <summary>Tables in which nothing can be changed. Not each of the above: a gift stays, and its note can be emptied.</summary>
    public IReadOnlySet<string> Unchangeable { get; init; } = AddOnly;

    public const string Players = "players";

    // A table in another schema has a dot in its name, so it cannot be taken for one of ours.
    private const string Name = "CASE WHEN {0}.relnamespace = 'public'::regnamespace THEN {0}.relname::text ELSE {0}.relnamespace::regnamespace || '.' || {0}.relname END";

    private static readonly string ColumnSql =
        $"""
        SELECT {Of("c")}, a.attname::text, format_type(a.atttypid, a.atttypmod), NOT a.attnotnull OR a.atthasdef
        FROM pg_class c JOIN pg_attribute a ON a.attrelid = c.oid AND a.attnum > 0 AND NOT a.attisdropped
        WHERE c.relkind IN ('r', 'p', 'm', 'f') AND NOT c.relispartition AND c.relpersistence <> 't'
            AND c.relnamespace NOT IN ('pg_catalog'::regnamespace, 'information_schema'::regnamespace, 'pg_toast'::regnamespace)
        ORDER BY 1, a.attnum
        """;

    private static readonly string LinkSql =
        $"""
        SELECT {Of("c")}, {Of("t")},
            ARRAY(SELECT a.attname::text FROM unnest(k.conkey) WITH ORDINALITY AS u (num, nr) JOIN pg_attribute a ON a.attrelid = k.conrelid AND a.attnum = u.num ORDER BY u.nr),
            ARRAY(SELECT a.attname::text FROM unnest(k.confkey) WITH ORDINALITY AS u (num, nr) JOIN pg_attribute a ON a.attrelid = k.confrelid AND a.attnum = u.num ORDER BY u.nr)
        FROM pg_constraint k JOIN pg_class c ON c.oid = k.conrelid JOIN pg_class t ON t.oid = k.confrelid
        WHERE k.contype = 'f' ORDER BY 1, k.conname
        """;

    // @bit@: a bit of pg_trigger.tgtype, 8 for DELETE and 16 for UPDATE.
    private static readonly string RefusedSql =
        $"""
        SELECT DISTINCT {Of("c")} FROM pg_trigger g JOIN pg_class c ON c.oid = g.tgrelid JOIN pg_proc p ON p.oid = g.tgfoid
        WHERE p.proname = 'refuse_change' AND NOT g.tgisinternal AND g.tgtype & @bit@ <> 0 AND g.tgqual IS NULL -- every one. Some only refuse TRUNCATE
        """;

    /// <param name="command">Makes a command for the connection in use.</param>
    public static async Task<TableCatalog> ReadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => new(
        await ReadAsync(command, ColumnSql, row => new TableColumn(row.GetString(0), row.GetString(1), row.GetString(2), row.GetBoolean(3)), cancel),
        await ReadAsync(command, LinkSql, row => new TableLink(row.GetString(0), row.GetFieldValue<string[]>(2), row.GetString(1), row.GetFieldValue<string[]>(3)), cancel),
        await RefusedAsync(command, "8", cancel))
    {
        Unchangeable = await RefusedAsync(command, "16", cancel),
    };

    private static async Task<HashSet<string>> RefusedAsync(Func<string, NpgsqlCommand> command, string bit, CancellationToken cancel) =>
        [.. await ReadAsync(command, RefusedSql.Replace("@bit@", bit, StringComparison.Ordinal), row => row.GetString(0), cancel)];

    private static string Of(string alias) => Name.Replace("{0}", alias, StringComparison.Ordinal);

    private static async Task<List<T>> ReadAsync<T>(Func<string, NpgsqlCommand> command, string sql, Func<NpgsqlDataReader, T> read, CancellationToken cancel)
    {
        var found = new List<T>();
        await using var ask = command(sql);
        await using var row = await ask.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) found.Add(read(row));
        return found;
    }
}
