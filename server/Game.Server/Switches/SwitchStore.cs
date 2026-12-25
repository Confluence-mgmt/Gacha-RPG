using Game.Contracts;
using Npgsql;

namespace Game.Server.Switches;

/// <summary>What one switch closes. Kind: one of SwitchKinds.</summary>
public readonly record struct SwitchKey(string Kind, string Name)
{
    public static readonly SwitchKey All = new(SwitchKinds.All, "");
}

/// <summary>One time that something was off, as in the table switches.</summary>
/// <param name="ShownEnd">The end that players had seen when it went off. Null: it had none.</param>
/// <param name="OnAt">Null: it is still off.</param>
public sealed record OffTime(long Id, SwitchKey Key, string Text, DateTimeOffset? Until, DateTimeOffset? ShownEnd, DateTimeOffset OffAt, DateTimeOffset? OnAt);

/// <summary>
/// Reads the switches. There is no copy of them in memory, so every server knows a new one with its next call. Only the admin
/// page writes them.
/// </summary>
internal static class SwitchStore
{
    private const string Columns = "SELECT id, kind, name, text, until, shown_end, off_at, on_at FROM switches";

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

    /// <summary>What was off lately, the oldest first.</summary>
    /// <param name="days">Counted from when it went on again.</param>
    public static async Task<List<OffTime>> LatelyAsync(Func<string, NpgsqlCommand> command, int days, CancellationToken cancel)
    {
        await using var read = command($"{Columns} WHERE on_at IS NULL OR on_at > now() - make_interval(days => @days) ORDER BY id");
        read.Parameters.AddWithValue("days", days);
        return await ReadAsync(read, cancel);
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
            all.Add(new(row.GetInt64(0), new(row.GetString(1), row.GetString(2)), row.GetString(3), Time(4), Time(5), row.GetDateTime(6), Time(7)));
        return all;

        DateTimeOffset? Time(int column) => row.IsDBNull(column) ? null : new DateTimeOffset(row.GetDateTime(column));
    }
}
