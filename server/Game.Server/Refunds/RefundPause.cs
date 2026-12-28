using Game.Config;
using Npgsql;

namespace Game.Server.Refunds;

/// <summary>
/// Buy, use it, ask the money back, and again: each round would be pulls for nothing, because a debt can be paid with money that goes back too. So after
/// a number of refunds in some days (money.json) buying pauses. It is worked out from the refunds as they stand, so one that comes twice, late
/// or in another order counts once, and one that is taken back does not count.
/// </summary>
internal static class RefundPause
{
    /// <summary>
    /// Whether refund r of payment p counts: something was given, it was no test, money of it is back now, and we did not give it back ourselves, and support
    /// does not say that it was not the player's doing.
    /// </summary>
    internal const string Counts =
        "(p.step = 1 AND NOT p.sandbox AND r.back_since IS NOT NULL AND (r.share > 0 OR r.pieces_left < p.pieces) AND r.asked IS NOT FALSE AND r.spared_at IS NULL)";

    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    /// <param name="paidAt">Not null: whether it was so already when this was paid. What came back later does not matter then.</param>
    /// <returns>Until when it is. Null: the player can buy.</returns>
    public static async Task<DateTimeOffset?> UntilAsync(Func<string, NpgsqlCommand> command, MoneyNumbers? rules, DateTimeOffset now, CancellationToken cancel, DateTimeOffset? paidAt = null)
    {
        if (rules is not { RefundPauseCount: > 0 } its) return null;
        var days = TimeSpan.FromDays(its.RefundPauseDays);
        // The oldest of those that are needed for it: when that one is too old, the pause is over.
        await using var read = command(
            $"""
            SELECT r.back_since FROM purchase_payments p JOIN refunds r USING (store, sandbox, key)
            WHERE p.player_id = @me AND {Counts} AND r.back_since > @since AND (@paid::timestamptz IS NULL OR r.back_since <= @paid)
            ORDER BY r.back_since DESC OFFSET @others LIMIT 1
            """);
        read.Parameters.AddWithValue("since", ((paidAt ?? now) - days).ToUniversalTime());
        read.Parameters.Add(new("paid", NpgsqlTypes.NpgsqlDbType.TimestampTz) { Value = (object?)paidAt?.ToUniversalTime() ?? DBNull.Value });
        read.Parameters.AddWithValue("others", its.RefundPauseCount - 1);
        return await read.ExecuteScalarAsync(cancel) is DateTime oldest ? new DateTimeOffset(oldest) + days : null;
    }
}
