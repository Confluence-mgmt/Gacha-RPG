using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using MessagePack;
using Npgsql;

namespace Game.Server.DirectPulls;

/// <summary>What the player was shown when the purchase began.</summary>
/// <param name="SeenPulls">The player's pulls on the counter of that banner. Whoever has the same number holds the same promises.</param>
/// <param name="Pulls">How many were for sale in that offer then.</param>
/// <param name="Worth">What the same pull cost in crystals then.</param>
internal sealed record ShownPull(string Banner, string Version, string Odds, int SeenPulls, int Pulls, long Worth, DateTimeOffset StartedAt);

/// <summary>The table of 0039_direct_pulls.sql. The only place with SQL that writes it.</summary>
internal static class DirectPullRows
{
    /// <summary>What comes in one answer. The next ones follow as soon as these were seen.</summary>
    private const int AtOnce = 20;

    public static async Task AddAsync(Change change, Guid start, ShownPull shown)
    {
        await using var write = change.Command(
            "INSERT INTO direct_pulls (start_id, player_id, banner, banner_version, odds, seen_pulls, pulls, worth) VALUES (@start, @me, @banner, @version, @odds, @seen, @pulls, @worth)");
        write.Parameters.AddWithValue("start", start);
        write.Parameters.AddWithValue("banner", shown.Banner);
        write.Parameters.AddWithValue("version", shown.Version);
        write.Parameters.AddWithValue("odds", shown.Odds);
        write.Parameters.AddWithValue("seen", shown.SeenPulls);
        write.Parameters.AddWithValue("pulls", shown.Pulls);
        write.Parameters.AddWithValue("worth", shown.Worth);
        await write.ExecuteNonQueryAsync(change.Cancel);
    }

    public static async Task<ShownPull?> ShownAsync(Change change, Guid start)
    {
        await using var read = change.Command(
            """
            SELECT d.banner, d.banner_version, d.odds, d.seen_pulls, d.pulls, d.worth, s.started_at FROM direct_pulls d JOIN purchase_starts s ON s.id = d.start_id
            WHERE d.start_id = @start AND d.player_id = @me
            """);
        read.Parameters.AddWithValue("start", start);
        await using var row = await read.ExecuteReaderAsync(change.Cancel);
        return await row.ReadAsync(change.Cancel) ? new(row.GetString(0), row.GetString(1), row.GetString(2), row.GetInt32(3), row.GetInt32(4), row.GetInt64(5), row.GetFieldValue<DateTimeOffset>(6)) : null;
    }

    /// <summary>Once: whoever comes a second time breaks the whole change, and with it the second roll.</summary>
    public static async Task RolledAsync(Change change, IChangeRequest request, Guid start, PullReply result, DateTimeOffset now)
    {
        await using var write = change.Command(
            "UPDATE direct_pulls SET request_id = @request, result = @result, rolled_at = @now WHERE start_id = @start AND player_id = @me AND rolled_at IS NULL");
        write.Parameters.AddWithValue("start", start);
        write.Parameters.AddWithValue("request", request.RequestId);
        write.Parameters.AddWithValue("result", MessagePackSerializer.Serialize(result, Wire.Options, change.Cancel));
        write.Parameters.AddWithValue("now", now.ToUniversalTime());
        if (await write.ExecuteNonQueryAsync(change.Cancel) != 1) throw new InvalidOperationException("This start was rolled before");
    }

    /// <returns>False: nothing was rolled for it, or it is not this player's.</returns>
    public static async Task<bool> SeenAsync(Change change, Guid start, DateTimeOffset now)
    {
        await using (var write = change.Command("UPDATE direct_pulls SET seen_at = @now WHERE start_id = @start AND player_id = @me AND rolled_at IS NOT NULL AND seen_at IS NULL"))
        {
            write.Parameters.AddWithValue("start", start);
            write.Parameters.AddWithValue("now", now.ToUniversalTime());
            if (await write.ExecuteNonQueryAsync(change.Cancel) == 1) return true;
        }
        await using var read = change.Command("SELECT EXISTS (SELECT FROM direct_pulls WHERE start_id = @start AND player_id = @me AND seen_at IS NOT NULL)");
        read.Parameters.AddWithValue("start", start);
        return (bool)(await read.ExecuteScalarAsync(change.Cancel))!;
    }

    /// <summary>
    /// Is the price of a pull that was rolled and refunded still owed? Not when nothing of it had to be owed, when the refund was taken back, or when
    /// the player owed nothing at any moment since: then that debt was paid, and one of now comes from something else.
    /// </summary>
    public static async Task<bool> OwesOneAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command(
            """
            SELECT EXISTS (
                SELECT FROM refund_parts r JOIN purchase_payments p USING (store, sandbox, key) JOIN direct_pulls d ON d.start_id = p.start_id
                    JOIN crystals_taken_back t ON t.id = r.id
                WHERE r.player_id = @me AND r.undone_at IS NULL AND d.rolled_at IS NOT NULL AND t.owed > 0
                    AND NOT EXISTS (SELECT FROM crystals_owed_ledger l WHERE l.player_id = @me AND l.balance_after = 0
                        AND l.id > (SELECT max(o.id) FROM crystals_owed_ledger o WHERE o.player_id = @me AND o.request_id = t.request_id AND o.change > 0)))
            """);
        return (bool)(await read.ExecuteScalarAsync(cancel))!;
    }

    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    public static async Task<DirectPullsInfo> WaitingAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command(
            "SELECT start_id, banner, rolled_at, result FROM direct_pulls WHERE player_id = @me AND rolled_at IS NOT NULL AND seen_at IS NULL ORDER BY rolled_at, start_id LIMIT @most");
        read.Parameters.AddWithValue("most", AtOnce);
        var waiting = new List<DirectPullResult>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            waiting.Add(new()
            {
                PurchaseId = row.GetGuid(0),
                BannerId = row.GetString(1),
                AtMs = row.GetFieldValue<DateTimeOffset>(2).ToUnixTimeMilliseconds(),
                Result = MessagePackSerializer.Deserialize<PullReply>(row.GetFieldValue<byte[]>(3), Wire.Options, cancel),
            });
        return new() { Waiting = [.. waiting] };
    }
}
