using Game.Server.Admin;

namespace Game.Server.PurchaseDesks;

/// <summary>
/// The money in the numbers of a day. Two are what happened on the day, by the moment of the booking: money can come late, and a finished day is
/// counted once. The others are how things stood when it was counted, because the tables keep only the newest word.
/// </summary>
internal static class PurchaseNumbers
{
    private const string Prices = "US cents of our own price list, not what the stores pay out: they keep their share, and taxes go off too.";
    private const string AsCounted = "As it stood when the day was counted, shortly after its midnight.";
    private const string BookedThen = "step = 1 AND booked_at >= @from AND booked_at < @until";

    /// <summary>The job asks for each ten minutes and adds up. What stands is counted once, with the last of them.</summary>
    private const string OnlyOnce = "WHERE (@until AT TIME ZONE 'UTC')::time = time '00:00'";

    /// <summary>An account with purchases in the sandbox: its debts and starts do not say which side they are from.</summary>
    private static string IsTester(string player) =>
        $"(EXISTS (SELECT FROM purchase_testers t WHERE t.player_id = {player}) OR EXISTS (SELECT FROM purchase_payments s WHERE s.player_id = {player} AND s.sandbox))";

    public static IEnumerable<DailyNumber> All { get; } =
    [
        // It takes the place of the one that was expected.
        new("purchases", "Purchases", "How many purchases with real money were given on this day. Tests in the sandbox are not among them.",
            $"SELECT coalesce(offer, ''), count(*), NULL::bigint FROM purchase_payments WHERE {BookedThen} AND NOT sandbox GROUP BY GROUPING SETS ((offer), ())") { By = "Offer" },
        new("sales_cents", "Sales in US cents", $"The price of the purchases of this day, before refunds. {Prices}",
            $"SELECT coalesce(offer, ''), coalesce(sum(cents), 0)::bigint, NULL::bigint FROM purchase_payments WHERE {BookedThen} AND NOT sandbox GROUP BY GROUPING SETS ((offer), ())") { By = "Offer" },
        new("refunded_cents", "Paid back so far, in US cents", $"What went back of all sales since the beginning, not only of this day. It gets smaller when a refund is taken back. {AsCounted} {Prices}",
            $"SELECT '', (SELECT coalesce(sum({SeenPurchases.PaidBack}), 0)::bigint FROM refunds r JOIN purchase_payments p USING (store, sandbox, key) WHERE p.step = 1 AND NOT sandbox), NULL::bigint {OnlyOnce}"),
        new("purchases_waiting", "Waiting purchases", $"How many wait for cash or for a parent, and how many are held for support, on the page \"Purchases\". {AsCounted}",
            $"""
            SELECT about, sum(count)::bigint, NULL::bigint FROM (
                SELECT 'Cash or a parent' AS kind, count(*) FROM purchase_starts w WHERE w.step = 2 AND NOT {IsTester("w.player_id")}
                UNION ALL SELECT 'Held for support', count(*) FROM purchase_payments WHERE step = 2 AND NOT sandbox) waits
            CROSS JOIN LATERAL (VALUES (''), (kind)) abouts (about) {OnlyOnce} GROUP BY about
            """) { By = "Waits for" },
        new("crystals_owed", "Crystals owed", $"What all players together owe, because it was spent before their money went back. Without accounts that test and accounts that are gone. {AsCounted}",
            $"""
            SELECT '', (SELECT coalesce(sum(amount), 0)::bigint FROM crystals_owed o WHERE NOT {IsTester("o.player_id")}
                AND NOT EXISTS (SELECT FROM privacy_deletions d WHERE d.player_id = o.player_id AND d.gone_at IS NOT NULL)), NULL::bigint {OnlyOnce}
            """),
        new("purchases_test", "Test purchases", "How many purchases were given in the sandbox of the stores. Nobody paid for them, and they are in no other number about money.",
            $"SELECT '', count(*), NULL::bigint FROM purchase_payments WHERE {BookedThen} AND sandbox"),
    ];
}
