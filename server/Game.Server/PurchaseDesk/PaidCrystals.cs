using Npgsql;

namespace Game.Server.PurchaseDesks;

/// <param name="Until">The moment at which the day was over.</param>
/// <param name="All">What everybody together had bought and not spent.</param>
/// <param name="OfGone">Of them in accounts that were deleted by then: nobody can spend those.</param>
/// <param name="OfTesters">Of the rest in accounts that ever got something from the sandbox. Perhaps nobody paid for those.</param>
internal sealed record PaidBalance(DateTimeOffset Until, long All, long OfGone, long OfTesters, long Holders)
{
    public long OfPlayers => All - OfGone - OfTesters;
}

/// <summary>
/// All bought crystals that nobody had spent at the end of a day: for the books, and for Japan, which asks on 31 March and 30 September
/// (docs/PURCHASES_AND_LINKING.md). It adds up the ledger, of which no line can ever change, so every day can be asked for at any time.
/// </summary>
internal sealed class PaidCrystals(NpgsqlDataSource database, TimeProvider clock)
{
    /// <summary>Japan has no summer time.</summary>
    public static readonly TimeSpan Japan = TimeSpan.FromHours(9);

    /// <summary>What was begun before midnight is saved by then, as in NumbersJob.</summary>
    private static readonly TimeSpan Settled = TimeSpan.FromMinutes(5);

    public bool IsOver(DateOnly day, TimeSpan zone) => day.Year is > 2000 and < 3000 && EndOf(day, zone) + Settled <= clock.GetUtcNow();

    public async Task<PaidBalance> AtEndOfAsync(DateOnly day, TimeSpan zone, CancellationToken cancel)
    {
        var until = EndOf(day, zone);
        await using var read = database.CreateCommand(
            """
            -- By way of the wallet, which keeps a line for whoever ever had some. The ledger of everybody has no index by time and would take too long.
            WITH had AS (SELECT w.player_id, l.held FROM wallet w CROSS JOIN LATERAL (
                SELECT sum(change) AS held FROM wallet_ledger WHERE player_id = w.player_id AND item = 'crystals_paid' AND created_at < @until) l
                WHERE w.item = 'crystals_paid' AND l.held <> 0),
            whose AS (SELECT held,
                EXISTS (SELECT FROM privacy_deletions d WHERE d.player_id = had.player_id AND d.gone_at < @until) AS gone,
                EXISTS (SELECT FROM purchase_payments p WHERE p.player_id = had.player_id AND p.sandbox AND p.step = 1) AS tests FROM had)
            SELECT coalesce(sum(held), 0)::bigint, coalesce(sum(held) FILTER (WHERE gone), 0)::bigint, coalesce(sum(held) FILTER (WHERE tests AND NOT gone), 0)::bigint, count(*) FROM whose
            """);
        read.Parameters.AddWithValue("until", until);
        await using var row = await read.ExecuteReaderAsync(cancel);
        await row.ReadAsync(cancel);
        return new(until, row.GetInt64(0), row.GetInt64(1), row.GetInt64(2), row.GetInt64(3));
    }

    private static DateTimeOffset EndOf(DateOnly day, TimeSpan zone) => new DateTimeOffset(day.AddDays(1).ToDateTime(TimeOnly.MinValue), zone).ToUniversalTime();
}
