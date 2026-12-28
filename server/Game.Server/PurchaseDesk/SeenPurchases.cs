using System.Globalization;
using Game.Config;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Npgsql;

namespace Game.Server.PurchaseDesks;

/// <summary>One payment as support sees it. The store's key is not among the columns that are read, so no page can show it.</summary>
/// <param name="Id">Our own random number for it.</param>
/// <param name="IsLate">The store should long know of it.</param>
/// <param name="PaidBack">So many of the cents went back. Null: the store never said such a thing.</param>
/// <param name="Refund">How it stands with a refund that is not settled. Empty: there is none.</param>
/// <param name="IsGone">The account was deleted, before or after it was held.</param>
/// <param name="IsClosed">A held one that support has put away.</param>
/// <param name="Pulled">So many pulls were made for it: then it needs no crystals.</param>
/// <param name="Closed">What the store said when it was put away. Null: it is not, or a server from before 0050 did it and did not write it down.</param>
internal sealed record SeenPurchase(
    long Place, Guid Id, Guid Player, PurchaseStore Store, bool Sandbox, string Product, string? Offer, int Pieces, long Cents, long Crystals, bool Doubled,
    PaymentStep Step, WhyHeld? Why, DateTimeOffset PaidAt, bool IsLate, long? PaidBack, string Refund, bool IsGone, bool IsClosed, int Pulled, WhyClosed? Closed)
{
    public string What => Offer ?? Product;

    /// <summary>Support can try. The booking still asks for everything else.</summary>
    public bool CanBeGiven => Step == PaymentStep.Held && !IsGone && Why != WhyHeld.AccountGone;

    /// <summary>Support can try. The store is asked first whether the money went back.</summary>
    public bool CanBeClosed => Step == PaymentStep.Held && !IsClosed;

    /// <summary>What arrived, in crystals and in pulls.</summary>
    public string Gave => (Crystals, Pulled) switch
    {
        (0, 0) => "0",
        (var some, 0) => AdminWords.Number(some),
        (0, var pulls) => Pulls(pulls),
        var (some, pulls) => $"{Pulls(pulls)} and {AdminWords.Number(some)}",
    };

    public static string Pulls(int count) => count == 1 ? "1 pull" : $"{AdminWords.Number(count)} pulls";

    public string Stands => Step switch
    {
        PaymentStep.Given => "Given",
        PaymentStep.MoneyBack => $"Refused, the money goes back: {Reason}",
        _ => $"{(!IsClosed ? "Held" : $"Closed by support{Closed switch { WhyClosed.StoreOver => ", the money went back", WhyClosed.StoreForgot => ", the store does not know it any more. Nobody said that money went back", _ => "" }}. It was held")}: {Reason}{(IsGone && Why != WhyHeld.AccountGone ? ". The account was deleted since" : "")}",
    };

    private string Reason => Why switch
    {
        WhyHeld.UnknownStart => "it names a start that we never gave",
        WhyHeld.UnknownProduct => "the game does not know this product",
        WhyHeld.OtherProduct => "another offer was started than the one that was paid",
        WhyHeld.AccountGone => "the account was deleted. Whoever paid can ask the store for the money back",
        WhyHeld.NoGoods => "nothing gives this kind of offer yet",
        WhyHeld.NotAllowed => "not started in the game, and the player may not buy: age, country or a running deletion",
        WhyHeld.NotKnownYet => "not started in the game, and the player has not said an age or a country yet. It is settled with the answer",
        WhyHeld.Paused => "not started in the game, while buying is paused after several refunds. It is given when the pause is over, or by support",
        WhyHeld.OnlyOnce => "the player has it already, and nobody can have two",
        _ => "no reason was written down",
    };
}

/// <summary>Somebody who cannot buy for a while.</summary>
/// <param name="Refunds">So many count.</param>
internal sealed record PausedPlayer(Guid Player, long Refunds, DateTimeOffset Until);

internal sealed record LateClosing(DateTimeOffset PaidAt, PurchaseStore Store, bool Sandbox, string Product, Guid Player, bool MoneyBack, int Tries, DateTimeOffset NextAt);

/// <param name="Player">Null: nobody has brought the purchase.</param>
internal sealed record OpenRefund(DateTimeOffset SaidAt, PurchaseStore Store, bool Sandbox, string? What, Guid? Player, string Stands);

/// <summary>Something that a store asked and that names no player whom we know.</summary>
internal sealed record StoreQuestion(DateTimeOffset SaidAt, PurchaseStore Store, bool Sandbox, string Kind, string Detail);

/// <summary>Reads the book of purchases for the admin page. It changes nothing.</summary>
internal sealed class SeenPurchases(NpgsqlDataSource database, GameConfig config, TimeProvider clock)
{
    /// <summary>
    /// Of a refund r and its payment p: so many cents are paid back, rounded down as in <see cref="RefundedShare"/>.
    /// </summary>
    internal const string PaidBack =
        "CASE WHEN r.share IS NOT NULL THEN p.cents * r.share / 100000 ELSE p.cents * (p.pieces - least(p.pieces, r.pieces_left)) / p.pieces END";

    public const int Most = 100;

    /// <summary>On one page of the held ones.</summary>
    public const int HeldAtOnce = 50;

    /// <summary>The newest first, without those that support has closed. One more than fits on a page: then there are older ones.</summary>
    /// <param name="after">The last one of the page before. Null, or one that is not there: from the newest on. It may have been given meanwhile.</param>
    public Task<IReadOnlyList<SeenPurchase>> HeldAsync(Guid? after, CancellationToken cancel) => ReadAsync(
        """
        SELECT 0::bigint AS place, * FROM purchase_payments WHERE step = 2 AND closed_at IS NULL
            AND (NOT EXISTS (SELECT FROM purchase_payments l WHERE l.id = @after) OR (paid_at, id) < (SELECT l.paid_at, l.id FROM purchase_payments l WHERE l.id = @after))
        ORDER BY paid_at DESC, id DESC LIMIT @most
        """, "p.paid_at DESC, p.id DESC", cancel, new("most", HeldAtOnce + 1), new("after", after ?? Guid.Empty));

    public async Task<SeenPurchase?> FindAsync(Guid id, CancellationToken cancel) =>
        (await ReadAsync("SELECT 0::bigint AS place, * FROM purchase_payments WHERE id = @id", "p.id", cancel, new NpgsqlParameter("id", id))).SingleOrDefault();

    public async Task<SeenPurchase?> FindAsync(StoreKey key, CancellationToken cancel) => (await ReadAsync(
        "SELECT 0::bigint AS place, * FROM purchase_payments WHERE store = @store AND sandbox = @sandbox AND key = @key", "p.id", cancel,
        new("store", (short)key.Store), new("sandbox", key.Sandbox), new("key", key.Key))).SingleOrDefault();

    /// <summary>Those of one player, the newest first, with a number to go through them by.</summary>
    public Task<IReadOnlyList<SeenPurchase>> OfPlayerAsync(Guid player, long before, int most, CancellationToken cancel) => ReadAsync(
        """
        SELECT * FROM (SELECT row_number() OVER (ORDER BY paid_at, id) AS place, * FROM purchase_payments WHERE player_id = @player) mine
        WHERE place < @before ORDER BY place DESC LIMIT @most
        """, "p.place DESC", cancel, new("player", player), new("before", before), new("most", most));

    /// <summary>For Google or Apple to answer us, and never on a page.</summary>
    public async Task<StoreKey?> KeyAsync(Guid id, CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT store, sandbox, key FROM purchase_payments WHERE id = @id");
        read.Parameters.AddWithValue("id", id);
        await using var row = await read.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? new((PurchaseStore)row.GetInt16(0), row.GetBoolean(1), row.GetString(2)) : null;
    }

    /// <summary>What a store should long know, by the same rule as the alarm in the log.</summary>
    public async Task<IReadOnlyList<LateClosing>> LateAsync(CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            $"SELECT paid_at, store, sandbox, product, player_id, money_back, tries, next_at FROM purchase_closings WHERE {ClosingJob.Late} ORDER BY paid_at LIMIT @most");
        ClosingJob.AddLate(read, Alarm, clock.GetUtcNow());
        read.Parameters.AddWithValue("most", Most);
        var late = new List<LateClosing>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            late.Add(new(row.GetFieldValue<DateTimeOffset>(0), (PurchaseStore)row.GetInt16(1), row.GetBoolean(2), row.GetString(3), row.GetGuid(4), row.GetBoolean(5), row.GetInt32(6), row.GetFieldValue<DateTimeOffset>(7)));
        return late;
    }

    /// <summary>What a store said about money that went back and that is not settled. What failed most often comes first, what waits for its purchase last.</summary>
    public async Task<IReadOnlyList<OpenRefund>> RefundsAsync(CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            $"""
            SELECT r.said_at, r.store, r.sandbox, coalesce(p.offer, p.product), p.player_id, {RefundsFeature.OpenText}
            FROM refunds r LEFT JOIN purchase_payments p USING (store, sandbox, key) WHERE r.turn > r.done_turn AND p.closed_at IS NULL
            ORDER BY r.tries DESC, p.step NULLS LAST, r.said_at LIMIT @most
            """);
        read.Parameters.AddWithValue("most", Most);
        var open = new List<OpenRefund>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            open.Add(new(row.GetFieldValue<DateTimeOffset>(0), (PurchaseStore)row.GetInt16(1), row.GetBoolean(2), row.IsDBNull(3) ? null : row.GetString(3), row.IsDBNull(4) ? null : row.GetGuid(4), row.GetString(5)));
        return open;
    }

    /// <summary>Whose buying is paused now (<see cref="RefundPause"/>), the newest first.</summary>
    public async Task<IReadOnlyList<PausedPlayer>> PausedAsync(CancellationToken cancel)
    {
        if (config.Money is not { RefundPauseCount: > 0 } rules) return [];
        await using var read = database.CreateCommand(
            $"""
            SELECT p.player_id, count(*), (array_agg(r.back_since ORDER BY r.back_since DESC))[@count] FROM refunds r JOIN purchase_payments p USING (store, sandbox, key)
            WHERE r.back_since > @since AND {RefundPause.Counts} AND NOT EXISTS (SELECT FROM privacy_deletions d WHERE d.player_id = p.player_id AND d.gone_at IS NOT NULL)
            GROUP BY p.player_id HAVING count(*) >= @count ORDER BY max(r.back_since) DESC, p.player_id LIMIT @most
            """);
        read.Parameters.AddWithValue("since", clock.GetUtcNow().AddDays(-rules.RefundPauseDays).ToUniversalTime());
        read.Parameters.AddWithValue("count", rules.RefundPauseCount);
        read.Parameters.AddWithValue("most", Most);
        var paused = new List<PausedPlayer>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) paused.Add(new(row.GetGuid(0), row.GetInt64(1), row.GetFieldValue<DateTimeOffset>(2).AddDays(rules.RefundPauseDays)));
        return paused;
    }

    /// <summary>Those with a player stand on the page of that player (StoreNotices/). The newest first.</summary>
    public async Task<IReadOnlyList<StoreQuestion>> QuestionsAsync(CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            "SELECT said_at, store, coalesce(sandbox, false), kind, detail FROM store_notices WHERE is_question AND player_id IS NULL ORDER BY number DESC LIMIT @most");
        read.Parameters.AddWithValue("most", Most);
        var questions = new List<StoreQuestion>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) questions.Add(new(row.GetFieldValue<DateTimeOffset>(0), (PurchaseStore)row.GetInt16(1), row.GetBoolean(2), row.GetString(3), row.GetString(4)));
        return questions;
    }

    public static string Store(PurchaseStore store, bool sandbox) => sandbox ? $"{store}, test" : store.ToString();

    public static string Dollars(long cents) => string.Create(CultureInfo.InvariantCulture, $"${cents / 100m:N2}");

    private TimeSpan Alarm => TimeSpan.FromHours(config.Money?.ClosingAlarmHours ?? 0);

    /// <param name="which">Rows of purchase_payments with a place.</param>
    private async Task<IReadOnlyList<SeenPurchase>> ReadAsync(string which, string order, CancellationToken cancel, params NpgsqlParameter[] values)
    {
        await using var read = database.CreateCommand(
            $"""
            SELECT p.place, p.id, p.player_id, p.store, p.sandbox, p.product, p.offer, p.pieces, p.cents, p.crystals, p.doubled, p.step, p.reason, p.paid_at,
                EXISTS (SELECT FROM purchase_closings c WHERE (c.store, c.sandbox, c.key) = (p.store, p.sandbox, p.key) AND {ClosingJob.Late}),
                CASE WHEN r.id IS NOT NULL THEN {PaidBack} END, CASE WHEN r.turn > r.done_turn THEN {RefundsFeature.OpenText} ELSE '' END,
                EXISTS (SELECT FROM privacy_deletions d WHERE d.player_id = p.player_id AND d.gone_at IS NOT NULL), p.closed_at IS NOT NULL,
                coalesce((SELECT d.pulls FROM direct_pulls d WHERE d.start_id = p.start_id AND d.rolled_at IS NOT NULL), 0),
                CASE WHEN p.closed_at IS NOT NULL THEN p.closed_why END
            FROM ({which}) p LEFT JOIN refunds r USING (store, sandbox, key) ORDER BY {order}
            """);
        ClosingJob.AddLate(read, Alarm, clock.GetUtcNow());
        read.Parameters.AddRange(values);
        var seen = new List<SeenPurchase>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            seen.Add(new(row.GetInt64(0), row.GetGuid(1), row.GetGuid(2), (PurchaseStore)row.GetInt16(3), row.GetBoolean(4), row.GetString(5), row.IsDBNull(6) ? null : row.GetString(6),
                row.GetInt32(7), row.GetInt64(8), row.GetInt64(9), row.GetBoolean(10), (PaymentStep)row.GetInt16(11), row.IsDBNull(12) ? null : (WhyHeld)row.GetInt16(12),
                row.GetFieldValue<DateTimeOffset>(13), row.GetBoolean(14), row.IsDBNull(15) ? null : row.GetInt64(15), row.GetString(16),
                row.GetBoolean(17), row.GetBoolean(18), row.GetInt32(19), row.IsDBNull(20) ? null : (WhyClosed)row.GetInt16(20)));
        return seen;
    }
}

/// <summary>On the page of the player: everything that was paid.</summary>
internal sealed class PurchasePanel(SeenPurchases purchases) : IPlayerPanel
{
    private const int RowsOnAPage = 50;

    public string Title => "Purchases";

    public string About => "What this player paid for, and what became of it. The money is our price list in US dollars, not what the store pays out. What a refund took is under \"Refunds\".";

    public async Task<PanelRows> ReadAsync(Guid player, long before, CancellationToken cancel)
    {
        var found = await purchases.OfPlayerAsync(player, before, RowsOnAPage + 1, cancel);
        var rows = found.Take(RowsOnAPage).ToArray();
        return new(["Paid (UTC)", "Store", "What", "Pieces", "Price", "Crystals", "How it stands", "Money back"],
            [.. rows.Select(one => (IReadOnlyList<string>)[AdminWords.Time(one.PaidAt), SeenPurchases.Store(one.Store, one.Sandbox), one.What, AdminWords.Number(one.Pieces), SeenPurchases.Dollars(one.Cents),
                one.Gave + (one.Doubled ? ", with the first doubling" : ""), one.Stands + (one.IsLate ? ". The store was not told yet, and it is late" : ""), Back(one)])],
            found.Count > RowsOnAPage ? rows[^1].Place : null);
    }

    private static string Back(SeenPurchase one) => one.PaidBack is not { } cents ? "" : SeenPurchases.Dollars(cents) + (one.Refund.Length > 0 ? $". {one.Refund}" : "");
}
