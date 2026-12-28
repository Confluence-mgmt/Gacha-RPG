using Game.Contracts;
using Game.Server.Refunds;
using Npgsql;

namespace Game.Server.Purchases;

/// <summary>What a player reads about the own purchases: the payments, and what was begun and is not paid. Never the number at the store.</summary>
public sealed class MyPurchases(PurchaseStarts starts, TimeProvider clock)
{
    private const int PageSize = 20;

    /// <summary>More of one moment nobody has, and a larger number only costs time.</summary>
    private const int MostSkipped = 100_000;

    private static readonly long LastMicrosecond = (DateTimeOffset.MaxValue - DateTimeOffset.UnixEpoch).Ticks / TimeSpan.TicksPerMicrosecond;

    public static bool IsPlace(MyPurchasesPlace? place) => place is null || (place.AtMicroseconds >= 0 && place.AtMicroseconds <= LastMicrosecond && place.Skip is >= 0 and <= MostSkipped);

    /// <summary>
    /// The place is the moment of the last one shown and how many of that moment were shown, so what is bought meanwhile moves nothing. One
    /// statement, so a purchase that is paid at this moment is there once.
    /// </summary>
    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    public async Task<MyPurchasesInfo> PageAsync(Func<string, NpgsqlCommand> command, MyPurchasesPlace? after, CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        var (open, waits) = starts.OverBefore(now);
        await using var read = command(
            """
            SELECT at, offer, pieces, store, sandbox, paid, begun, waits_since, crystals, doubled, share, pieces_left, unsettled, forgotten,
                (SELECT coalesce(sum(t.crystals), 0)::bigint FROM refund_parts t WHERE (t.store, t.sandbox, t.key) = (a.store, a.sandbox, a.key) AND t.undone_at IS NULL)
            FROM (
                SELECT p.paid_at AS at, p.offer, p.pieces, p.store, p.sandbox, p.key, p.step AS paid, NULL::smallint AS begun, NULL::timestamptz AS waits_since,
                    p.crystals, p.doubled, r.share, r.pieces_left, coalesce(r.turn > r.done_turn, false) AS unsettled,
                    p.closed_at IS NOT NULL AND p.closed_why IS NOT DISTINCT FROM @forgot AS forgotten, p.key AS last
                FROM purchase_payments p LEFT JOIN refunds r USING (store, sandbox, key) WHERE p.player_id = @me
                UNION ALL
                SELECT s.started_at, s.offer, 1, NULL, false, NULL, NULL, s.step, s.waits_since, 0, false, NULL, NULL, false, false, s.id::text
                FROM purchase_starts s WHERE s.player_id = @me AND (s.step = 1 AND s.started_at > @open OR s.step IN (2, 3) AND s.waits_since IS NOT NULL)
                    -- One that a payment names is that payment, also when it is held or goes back, unless another purchase still waits for the same start.
                    AND (NOT EXISTS (SELECT FROM purchase_payments n WHERE n.player_id = @me AND n.named_start = s.id)
                        OR EXISTS (SELECT FROM purchase_waits w WHERE w.player_id = @me AND w.start_id = s.id
                            AND NOT EXISTS (SELECT FROM purchase_payments o WHERE (o.store, o.sandbox, o.key) = (w.store, w.sandbox, w.key))))
            ) a
            WHERE at <= @at ORDER BY at DESC, last COLLATE "C" LIMIT @most OFFSET @skip
            """);
        read.Parameters.AddWithValue("forgot", (short)WhyClosed.StoreForgot);
        read.Parameters.AddWithValue("open", open.ToUniversalTime());
        read.Parameters.AddWithValue("at", after is null ? DateTime.MaxValue.ToUniversalTime() : DateTimeOffset.UnixEpoch.AddTicks(after.AtMicroseconds * TimeSpan.TicksPerMicrosecond).UtcDateTime);
        read.Parameters.AddWithValue("skip", after?.Skip ?? 0);
        read.Parameters.AddWithValue("most", PageSize + 1);

        var found = new List<(DateTimeOffset At, MyPurchaseInfo Info)>();
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel)) found.Add((row.GetFieldValue<DateTimeOffset>(0), Read(row, waits)));

        var page = found.Take(PageSize).ToArray();
        return new()
        {
            NowMs = now.ToUnixTimeMilliseconds(),
            Purchases = [.. page.Select(one => one.Info)],
            More = found.Count > PageSize ? Next(page[^1].At, page, after) : null,
        };
    }

    private static MyPurchasesPlace Next(DateTimeOffset last, (DateTimeOffset At, MyPurchaseInfo)[] page, MyPurchasesPlace? after)
    {
        var at = (last - DateTimeOffset.UnixEpoch).Ticks / TimeSpan.TicksPerMicrosecond;
        return new() { AtMicroseconds = at, Skip = page.Count(one => one.At == last) + (after?.AtMicroseconds == at ? after.Skip : 0) };
    }

    private MyPurchaseInfo Read(NpgsqlDataReader row, DateTimeOffset waitsUntilNow)
    {
        var info = new MyPurchaseInfo
        {
            AtMs = row.GetFieldValue<DateTimeOffset>(0).ToUnixTimeMilliseconds(),
            Offer = row.IsDBNull(1) ? "" : row.GetString(1),
            Pieces = row.GetInt32(2),
        };
        if (row.IsDBNull(5)) return Begun(info, (StartStep)row.GetInt16(6), row.IsDBNull(7) ? null : row.GetFieldValue<DateTimeOffset>(7), waitsUntilNow);

        info.Store = (PurchaseStore)row.GetInt16(3);
        info.IsTest = row.GetBoolean(4);
        info.State = (PaymentStep)row.GetInt16(5) switch
        {
            PaymentStep.Given => MyPurchaseState.Given,
            PaymentStep.MoneyBack => MyPurchaseState.MoneyBack,
            _ => row.GetBoolean(13) ? MyPurchaseState.Forgotten : MyPurchaseState.Held,
        };
        (info.Crystals, info.WasDouble) = (row.GetInt64(8), row.GetBoolean(9));
        int? share = row.IsDBNull(10) ? null : row.GetInt32(10), left = row.IsDBNull(11) ? null : row.GetInt32(11);
        if (share == null && left == null) return info;
        var refunded = RefundedShare.From(share, left, info.Pieces);
        info.Refund = refunded.IsNone ? MyRefund.None : refunded.IsAll ? MyRefund.All : MyRefund.Part;
        // Then the store did say it, before it forgot the purchase.
        if (info.State == MyPurchaseState.Forgotten && refunded.IsAll) info.State = MyPurchaseState.Held;
        info.RefundedCrystals = row.GetInt64(14);
        info.RefundSettles = info.State == MyPurchaseState.Given && row.GetBoolean(12); // of what gave nothing nothing goes back
        return info;
    }

    /// <summary>By the clock, whether the job that ends old starts was here or not.</summary>
    private MyPurchaseInfo Begun(MyPurchaseInfo info, StartStep step, DateTimeOffset? waitsSince, DateTimeOffset waitsUntilNow)
    {
        var (open, waits) = starts.OverBefore(DateTimeOffset.UnixEpoch);
        info.State = step == StartStep.Open ? MyPurchaseState.Begun : step == StartStep.Waits && waitsSince > waitsUntilNow ? MyPurchaseState.Waiting : MyPurchaseState.NotPaid;
        info.UntilMs = info.State switch
        {
            MyPurchaseState.Begun => info.AtMs - open.ToUnixTimeMilliseconds(),
            MyPurchaseState.Waiting => waitsSince!.Value.ToUnixTimeMilliseconds() - waits.ToUnixTimeMilliseconds(),
            _ => null,
        };
        return info;
    }
}
