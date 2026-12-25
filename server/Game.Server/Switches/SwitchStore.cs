using Game.Contracts;
using Npgsql;

namespace Game.Server.Switches;

/// <summary>What one switch closes. Kind: one of SwitchKinds.</summary>
public readonly record struct SwitchKey(string Kind, string Name)
{
    public static readonly SwitchKey All = new(SwitchKinds.All, "");
}

/// <summary>One time that something was off, as in the table switches.</summary>
/// <param name="ShownEnd">The end that players could see while it was off. Only from EndsAsync.</param>
/// <param name="OnAt">Null: it is still off.</param>
public sealed record OffTime(long Id, SwitchKey Key, string Text, DateTimeOffset? Until, DateTimeOffset? ShownEnd, DateTimeOffset OffAt, DateTimeOffset? OnAt)
{
    /// <summary>From EndsAsync: what the founder switched off, which can be the whole game, and since when.</summary>
    public (SwitchKey Key, DateTimeOffset OffAt)? By { get; init; }
}

/// <summary>
/// Reads the switches. There is no copy of them in memory, so every server knows a new one with its next call. Only the admin
/// page writes them.
/// </summary>
internal static class SwitchStore
{
    private const string Columns = "SELECT id, kind, name, text, until, NULL::timestamptz, off_at, on_at FROM switches";

    /// <param name="command">Says in which connection and transaction.</param>
    /// <returns>The first of these that is off. Null: none.</returns>
    public static async Task<OffTime?> FirstAsync(Func<string, NpgsqlCommand> command, IReadOnlyList<SwitchKey> keys, CancellationToken cancel)
    {
        await using var find = command($"{Columns} WHERE on_at IS NULL AND (kind, name) IN (SELECT * FROM unnest(@kinds, @names)) ORDER BY array_position(@kinds, kind), id LIMIT 1");
        find.Parameters.AddWithValue("kinds", keys.Select(key => key.Kind).ToArray());
        find.Parameters.AddWithValue("names", keys.Select(key => key.Name).ToArray());
        return (await ReadAsync(find, cancel)).SingleOrDefault();
    }

    /// <summary>All that is off now.</summary>
    public static async Task<List<OffTime>> OffAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command($"{Columns} WHERE on_at IS NULL ORDER BY id");
        return await ReadAsync(read, cancel);
    }

    /// <summary>Each thing with an end that was closed lately, once for each switch that closed it, from when it was open.</summary>
    /// <param name="days">Counted from when it went on again.</param>
    public static async Task<List<OffTime>> EndsAsync(Func<string, NpgsqlCommand> command, int days, CancellationToken cancel)
    {
        await using var read = command(
            """
            SELECT s.id, e.kind, e.name, s.text, s.until, e.shown_end, greatest(s.off_at, e.opened_at), s.on_at, s.kind, s.name, s.off_at
            FROM switches s JOIN switch_ends e ON e.switch_id = s.id
            WHERE s.on_at IS NULL OR s.on_at > now() - make_interval(days => @days) ORDER BY s.id, e.kind, e.name
            """);
        read.Parameters.AddWithValue("days", days);
        return await ReadAsync(read, cancel);
    }

    /// <summary>Once for each thing: what was written down first counts, because players saw that.</summary>
    public static async Task KeepEndsAsync(Func<string, NpgsqlCommand> command, long id, IReadOnlyCollection<ShownEnd> ends, CancellationToken cancel)
    {
        await using var keep = command(
            """
            INSERT INTO switch_ends (switch_id, kind, name, opened_at, shown_end)
            SELECT @id, * FROM unnest(@kinds, @names, @opened, @ends) ON CONFLICT DO NOTHING
            """);
        keep.Parameters.AddWithValue("id", id);
        keep.Parameters.AddWithValue("kinds", ends.Select(end => end.Key.Kind).ToArray());
        keep.Parameters.AddWithValue("names", ends.Select(end => end.Key.Name).ToArray());
        keep.Parameters.AddWithValue("opened", ends.Select(end => end.Opens?.UtcDateTime).ToArray());
        keep.Parameters.AddWithValue("ends", ends.Select(end => end.End.UtcDateTime).ToArray());
        await keep.ExecuteNonQueryAsync(cancel);
    }

    /// <summary>The clock that wrote the times down.</summary>
    public static async Task<DateTimeOffset> NowAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT clock_timestamp()");
        return (DateTime)(await read.ExecuteScalarAsync(cancel))!;
    }

    private static async Task<List<OffTime>> ReadAsync(NpgsqlCommand read, CancellationToken cancel)
    {
        var all = new List<OffTime>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            all.Add(new(row.GetInt64(0), new(row.GetString(1), row.GetString(2)), row.GetString(3), Time(4), Time(5), row.GetDateTime(6), Time(7))
            {
                By = row.FieldCount > 8 ? (new(row.GetString(8), row.GetString(9)), row.GetDateTime(10)) : null,
            });
        return all;

        DateTimeOffset? Time(int column) => row.IsDBNull(column) ? null : new DateTimeOffset(row.GetDateTime(column));
    }
}
