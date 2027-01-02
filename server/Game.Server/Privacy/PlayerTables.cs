using Npgsql;

namespace Game.Server.Privacy;

/// <summary>
/// Everything the features said about their tables, held against the tables that there really are. Only what fits together
/// completely is used: a table or column that somebody forgot stops every deletion and every export, instead of being kept in
/// silence.
/// </summary>
public sealed class PlayerTables(IEnumerable<PlayerTable> said, IEnumerable<ILeavingAccount> leaving)
{
    // Of a type that can hold a name or something typed. Numbers, times and yes or no cannot.
    private static readonly string[] Texts = ["text", "character", "json", "xml", "bytea", "name", "citext", "hstore", "inet"];

    private readonly PlayerTable[] all = [.. said];
    private readonly ILeavingAccount[] leaving = [.. leaving];

    /// <summary>All of them that are about players, as they are in the database now.</summary>
    /// <param name="command">Makes a command for the connection in use.</param>
    /// <exception cref="InvalidOperationException">Something was forgotten.</exception>
    public async Task<PlayerTablesNow> ReadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var catalog = await TableCatalog.ReadAsync(command, cancel);
        var problems = Problems(catalog);
        return problems.Count == 0
            ? new(all.Where(table => table.NoPlayersBecause == null).OrderBy(table => table.Name, StringComparer.Ordinal).ToArray(), catalog)
            : throw new InvalidOperationException($"No account can be deleted and no export made (Privacy/README.md):\n  {string.Join("\n  ", problems)}");
    }

    /// <summary>What does not fit. Empty: nothing was forgotten.</summary>
    public IReadOnlyList<string> Problems(TableCatalog catalog)
    {
        var problems = new List<string>();
        var real = catalog.Columns.ToLookup(column => column.Table);
        foreach (var twice in all.GroupBy(table => table.Name).Where(same => same.Count() > 1)) problems.Add($"{twice.Key}: said twice");
        foreach (var table in real.Where(table => all.All(one => one.Name != table.Key)))
            problems.Add($"{table.Key}: nobody says what is shown and what becomes of it. AddPlayerTables in its feature");
        foreach (var table in all) problems.AddRange(ProblemsOf(table, [.. real[table.Name]], catalog).Select(problem => $"{table.Name}: {problem}"));
        if (real.Contains("friendships") && leaving.All(one => one.Ends != ILeavingAccount.Friendships))
            problems.Add("friendships: nobody ends them when a deletion begins. An ILeavingAccount in the feature of friends");
        return problems;
    }

    private IEnumerable<string> ProblemsOf(PlayerTable table, TableColumn[] columns, TableCatalog catalog)
    {
        if (columns.Length == 0)
        {
            yield return "there is no such table";
            yield break;
        }
        var toPlayers = catalog.Links.Where(link => link.From == table.Name && link.To == TableCatalog.Players).SelectMany(link => link.Columns).ToHashSet();
        if (table.NoPlayersBecause != null)
        {
            // Not every feature links its ids to players, and for a list of them the database cannot.
            foreach (var column in columns.Where(column => toPlayers.Contains(column.Name) || column.Name.Contains("player", StringComparison.OrdinalIgnoreCase)
                || (column.Type is "uuid" or "uuid[]" && !table.OtherIds.Contains(column.Name))))
                yield return $"it is said to be not about players, and has {column.Name}";
            yield break;
        }

        if (table.Whose.Count == 0 && table.Where == null) yield return "nothing says whose a row is";
        if (table.Where != null && toPlayers.Count > 0) yield return "a column holds the player, so name it";
        var said = table.Whose.Concat(table.AlsoRemovedBy).Concat(table.Fields.Select(field => field.Column)).ToArray();
        foreach (var twice in said.GroupBy(name => name).Where(same => same.Count() > 1)) yield return $"{twice.Key}: said twice";
        foreach (var column in columns.Where(column => !said.Contains(column.Name))) yield return $"{column.Name}: nobody says what it is";
        foreach (var name in said.Except(columns.Select(column => column.Name))) yield return $"{name}: there is no such column";

        foreach (var field in table.Fields)
        {
            if (field.Text.Length == 0) yield return $"{field.Column}: no words for the player";
            if (field.IsShown && toPlayers.Contains(field.Column)) yield return $"{field.Column}: it is another person, so hide it";
        }
        foreach (var name in table.Whose.Concat(table.AlsoRemovedBy))
            if (columns.FirstOrDefault(column => column.Name == name) is { Type: not ("uuid" or "uuid[]") }) yield return $"{name}: it holds no player";

        if (table.StaysBecause == null)
        {
            if (catalog.AddOnly.Contains(table.Name)) yield return "nothing can be removed from it, so say why it stays";
            foreach (var field in table.Fields.Where(field => toPlayers.Contains(field.Column) && !field.IsKeptByOthers))
                yield return $"{field.Column}: when this other person's account goes, does the row go too (AlsoRemovedBy) or stay (KeptByOthers)";
            foreach (var link in catalog.Links.Where(link => link.To == table.Name && all.Any(one => one.Name == link.From && one.StaysBecause != null)))
                yield return $"it is removed, and {link.From} stays and points at it";
        }
        else
        {
            if (table.AlsoRemovedBy.Count > 0) yield return "it stays, and rows of others are to be removed";
            foreach (var field in table.Fields)
            {
                var column = columns.FirstOrDefault(column => column.Name == field.Column);
                if (field is { IsCleared: false, HoldsNoName: false } && Texts.Any(type => column?.Type.StartsWith(type, StringComparison.Ordinal) == true))
                    yield return $"{field.Column}: it stays. Clear it, or say that it holds no name";
                if (field.IsCleared && column?.CanBeCleared == false) yield return $"{field.Column}: it has no default, so it cannot be cleared";
                if (field.IsCleared && catalog.Unchangeable.Contains(table.Name)) yield return $"{field.Column}: nothing in this table can be changed";
            }
        }
    }
}

/// <summary>The tables about players, checked against the database.</summary>
public sealed record PlayerTablesNow(IReadOnlyList<PlayerTable> Tables, TableCatalog Catalog)
{
    /// <summary>
    /// Those that point at another one first, or the database would refuse. The logins as early as that allows: a trigger of
    /// another feature can then see that the account goes.
    /// </summary>
    public IEnumerable<PlayerTable> InOrderOfRemoval()
    {
        var left = Tables.Where(table => table.StaysBecause == null).OrderBy(table => table.Name != "logins").ToList();
        while (left.Count > 0)
        {
            var next = left.FirstOrDefault(table => !Catalog.Links.Any(link => link.To == table.Name && link.From != table.Name && left.Any(one => one.Name == link.From)))
                ?? left[0]; // two that point at each other: the database says whether that works
            left.Remove(next);
            yield return next;
        }
    }

    /// <summary>The condition for the rows of @me.</summary>
    /// <param name="also">With the rows of others that name the player.</param>
    /// <remarks>Each table needs an index for it, a list a gin one (which helps with @> and not with ANY): ExportTests.NobodyReadsTheRowsOfEverybody.</remarks>
    public string RowsOf(PlayerTable table, bool also) => table.Where ?? string.Join(" OR ", table.Whose.Concat(also ? table.AlsoRemovedBy : []).Select(name =>
        Catalog.Columns.Single(column => column.Table == table.Name && column.Name == name).Type == "uuid[]" ? $"{Quoted(name)} @> ARRAY[@me]" : $"{Quoted(name)} = @me"));

    /// <summary>All names come from our own code and were found in the database.</summary>
    internal static string Quoted(string name) => string.Join('.', name.Split('.').Select(part => $"\"{part}\""));
}
