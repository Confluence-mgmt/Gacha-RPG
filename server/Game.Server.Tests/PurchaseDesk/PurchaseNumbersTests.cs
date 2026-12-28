using System.Net;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.PurchaseDesks;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Game.Server.Tests.Admin;
using Game.Server.Tests.Purchases;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.PurchaseDesks;

[Collection(ServerTests.Name)]
public sealed class PurchaseNumbersTests(PostgresFixture postgres)
{
    /// <summary>
    /// Two days, worked out by hand. The first: Anna buys 499 and 199 and half of the 499 goes back, Ben 999 that goes back whole after he spent it. A tester buys
    /// for 1,999 of nothing and owes for it. One waits for cash, one is held.
    /// </summary>
    [Fact]
    public async Task AddUp()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        var day = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1); // the accounts are made today, by the clock of the database
        shop.Now = At(day, 10);
        using var anna = await shop.BuyerAsync();
        using var ben = await shop.BuyerAsync();
        using var tester = await shop.BuyerAsync();
        await ExecuteAsync(shop.Server.Database, "INSERT INTO purchase_testers (player_id) VALUES (@me)", ("me", tester.Id));
        // One that support has closed waits for nobody any more.
        await ExecuteAsync(shop.Server.Database,
            "INSERT INTO purchase_payments (store, sandbox, key, player_id, product, pieces, step, reason, cents, crystals, doubled, paid_at, booked_at, closed_at) VALUES (1, false, 'closed', @me, 'p', 1, 2, 2, 499, 0, false, now(), now(), now())", ("me", anna.Id));

        var half = await anna.PayAsync();
        await anna.DeliverAsync(half);
        await anna.DeliverAsync(await anna.PayAsync("crystals_5", PurchaseStore.Apple));
        var spent = await ben.PayAsync("crystals_27");
        await ben.DeliverAsync(spent);
        await CrystalsOwedTests.TradeAsync(ben.Player.Phone, take: 50); // of 54
        var test = shop.Google.Sell("crystals_56", await tester.StartAsync("crystals_56"), shop.Now, sandbox: true);
        await tester.DeliverAsync(test);
        await CrystalsOwedTests.TradeAsync(tester.Player.Phone, take: 112);
        await SayAsync(half, 50_000);
        await SayAsync(spent, 100_000);
        await SayAsync(test, 100_000);
        await anna.DeliverAsync(await anna.PayAsync("crystals_145", state: StoreState.Waits));
        await tester.DeliverAsync(shop.Google.Sell("crystals_13", await tester.StartAsync(), shop.Now, StoreState.Waits, sandbox: true));
        Assert.Equal(PurchaseOutcome.Held, (await ben.DeliverAsync(shop.Google.Sell("crystals_13", Guid.NewGuid(), shop.Now))).Outcome);
        await CountAsync(day.AddDays(1));

        Assert.Equal(new()
        {
            ["purchases"] = 3,
            ["sales_cents"] = 499 + 199 + 999,
            ["refunded_cents"] = 249 + 999,
            ["purchases_waiting"] = 2,
            ["crystals_owed"] = 50,
            ["purchases_test"] = 1,
        }, await WholeAsync(day));
        Assert.Equal("crystals_13 499, crystals_27 999, crystals_5 199", await PartsAsync("sales_cents"));
        Assert.Equal("Cash or a parent 1, Held for support 1", await PartsAsync("purchases_waiting"));

        // The next day has its own sales. What stands is as it is then: a refund was taken back, and it is paid with cash.
        shop.Now = At(day.AddDays(1), 0); // midnight belongs to the new day
        await anna.DeliverAsync(await anna.PayAsync("crystals_5"));
        await SayAsync(spent, 0);
        await CountAsync(day.AddDays(2));
        Assert.Equal(new()
        {
            ["purchases"] = 1,
            ["sales_cents"] = 199,
            ["refunded_cents"] = 249,
            ["purchases_waiting"] = 2,
            ["crystals_owed"] = 0,
            ["purchases_test"] = 0,
        }, await WholeAsync(day.AddDays(1)));
        Assert.Equal(1_697, (await WholeAsync(day))["sales_cents"]); // and the finished one stays

        var sentences = BasicNumbers.With(shop.Server.Services.GetServices<DailyNumber>()).ToDictionary(number => number.Key, number => number.Sentence);
        Assert.All(new[] { "sales_cents", "refunded_cents" }, key => Assert.Contains("not what the stores pay out", sentences[key]));
        using var browser = await shop.Server.LoggedInAsync();
        Assert.Equal(HttpStatusCode.OK, (await browser.GetAsync("/Numbers")).Status);

        async Task SayAsync(string proof, int share)
        {
            shop.Now += TimeSpan.FromSeconds(1);
            var store = proof.Contains("Apple", StringComparison.Ordinal) ? shop.Apple : shop.Google;
            await shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfShare(store.Of(proof).Key, share, shop.Now), default);
            await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM refunds WHERE turn > done_turn") == 0, "a refund was not settled");
        }
        Task CountAsync(DateOnly on) => shop.Server.Services.GetRequiredService<NumbersJob>().CountAsync(default, At(on, 12).UtcDateTime);
        async Task<Dictionary<string, long>> WholeAsync(DateOnly on)
        {
            var values = new Dictionary<string, long>();
            foreach (var key in PurchaseNumbers.All.Select(number => number.Key).Append("crystals_owed"))
                values[key] = await ScalarAsync<long>(shop.Server.Database, "SELECT value FROM daily_numbers WHERE day = @day AND number = @key AND about = ''", ("day", on), ("key", key));
            return values;
        }
        Task<string> PartsAsync(string key) => ScalarAsync<string>(shop.Server.Database,
            "SELECT string_agg(about || ' ' || value, ', ' ORDER BY about COLLATE \"C\") FROM daily_numbers WHERE day = @day AND number = @key AND about <> ''", ("day", day), ("key", key));
    }

    /// <summary>Held for support are those that somebody has to look at: not one that was put away, for whatever reason, and no test without money. One that is judged anew is there again.</summary>
    [Fact]
    public async Task ClosedIsNotHeld()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var browser = await shop.Server.LoggedInAsync();
        using var buyer = await shop.BuyerAsync();
        await ExecuteAsync(shop.Server.Database, "INSERT INTO purchase_testers (player_id) VALUES (@me)", ("me", buyer.Id));
        var (over, forgotten, stays) = (await HeldAsync(false), await HeldAsync(false), await HeldAsync(false));
        await HeldAsync(true);
        var day = DateOnly.FromDateTime(shop.Now.UtcDateTime);
        Assert.Equal(3, await CountedAsync(day = day.AddDays(1)));

        shop.Google.Now(over, one => one with { State = StoreState.Over });
        shop.Google.Forget(forgotten);
        foreach (var proof in new[] { over, forgotten })
            Assert.Equal(HttpStatusCode.OK, (await browser.PostAsync("/Purchases", "/Purchases?handler=close", ("purchase", (await IdAsync(proof)).ToString()))).Status);
        Assert.Equal(1, await CountedAsync(day = day.AddDays(1)));
        shop.Google.Now(over, one => one with { State = StoreState.Paid });
        await buyer.DeliverAsync(over);
        Assert.Equal(2, await CountedAsync(day.AddDays(1)));
        Assert.NotEqual(over, stays);

        async Task<string> HeldAsync(bool sandbox)
        {
            var proof = shop.Google.Sell("crystals_13", Guid.NewGuid(), shop.Now, sandbox: sandbox);
            Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(proof)).Outcome);
            keys[proof] = shop.Google.Of(proof).Key.Key;
            return proof;
        }
        Task<Guid> IdAsync(string proof) => ScalarAsync<Guid>(shop.Server.Database, "SELECT id FROM purchase_payments WHERE key = @key", ("key", keys[proof]));
        async Task<long> CountedAsync(DateOnly on)
        {
            var number = PurchaseNumbers.All.Single(one => one.Key == "purchases_waiting");
            await using var source = Npgsql.NpgsqlDataSource.Create(shop.Server.Database);
            await using var read = source.CreateCommand(number.Sql);
            read.Parameters.AddWithValue("from", new DateTime(on, TimeOnly.MinValue, DateTimeKind.Utc));
            read.Parameters.AddWithValue("until", new DateTime(on, TimeOnly.MinValue, DateTimeKind.Utc));
            await using var row = await read.ExecuteReaderAsync();
            while (await row.ReadAsync())
                if (row.GetString(0) == "Held for support") return row.GetInt64(1);
            return -1;
        }
    }

    private readonly Dictionary<string, string> keys = [];

    /// <summary>Pieces and shares are rounded as the refund itself rounds them.</summary>
    [Fact]
    public async Task MoneyBackIsRoundedLikeTheRefund()
    {
        var database = await postgres.NewDatabaseAsync();
        foreach (var (cents, pieces, share, left) in new (long, int, int?, int?)[] { (1, 3, null, 1), (1_997, 3, null, 1), (1_997, 7, null, 9), (4_999, 1, 33_333, null), (4_999, 1, 0, null), (4_999, 1, 100_000, null), (999_999_999_999, 1, 99_999, null) })
            Assert.Equal(RefundedShare.From(share, left, pieces).Of(cents), await ScalarAsync<long>(database,
                $"SELECT {SeenPurchases.PaidBack} FROM (VALUES (@cents::bigint, @pieces::integer)) p (cents, pieces), (VALUES (@share::integer, @left::integer)) r (share, pieces_left)",
                ("cents", cents), ("pieces", pieces), ("share", (object?)share ?? DBNull.Value), ("left", (object?)left ?? DBNull.Value)));
    }

    [Fact]
    public async Task PaidBalanceAtADate()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        shop.Now = new(2027, 4, 2, 12, 0, 0, TimeSpan.Zero);
        var players = new List<Buyer>();
        for (var i = 0; i < 4; i++) players.Add(await shop.BuyerAsync());
        var (anna, ben, tester, gone) = (players[0], players[1], players[2], players[3]);
        // 31 March ends in Japan at 15:00 UTC.
        await WroteAsync(anna, 100, "2027-03-30 12:00Z");
        await WroteAsync(anna, -30, "2027-03-31 14:59:59.999999Z");
        await WroteAsync(anna, -20, "2027-03-31 15:00Z");
        await WroteAsync(anna, 7, "2027-04-01 00:00Z");
        await WroteAsync(ben, 40, "2027-03-31 23:59:59.999999Z");
        await WroteAsync(ben, 500, "2027-03-31 10:00Z", "crystals_free");
        await WroteAsync(gone, 9, "2027-03-29 10:00Z");
        await ExecuteAsync(shop.Server.Database, "INSERT INTO privacy_deletions (player_id, ends_at, latest_at, is_final, gone_at, gone_in) VALUES (@me, '2027-03-31 20:00Z', '2027-03-31 20:00Z', true, '2027-03-31 20:00Z', pg_current_xact_id())", ("me", gone.Id));
        await WroteAsync(tester, 26, "2027-03-20 10:00Z");
        await ExecuteAsync(shop.Server.Database,
            """
            INSERT INTO purchase_payments (store, sandbox, key, player_id, count_id, product, offer, pieces, step, cents, crystals, doubled, paid_at, booked_at)
            VALUES (1, true, 'k', @me, gen_random_uuid(), 'crystals_13', 'crystals_13', 1, 1, 499, 26, true, '2027-03-20 10:00Z', '2027-03-20 10:00Z')
            """, ("me", tester.Id));

        using var browser = await shop.Server.LoggedInAsync();
        var page = await ShowAsync("2027-03-31");
        Assert.Contains("<td>World clock (UTC)</td><td>2027-04-01 00:00:00</td><td>125</td><td>9</td><td>26</td><td>90</td><td>4</td>", page);
        Assert.Contains("<td>Japan</td><td>2027-03-31 15:00:00</td><td>105</td><td>0</td><td>26</td><td>79</td><td>3</td>", page);
        Assert.Contains("<td>2027-03-20 00:00:00</td><td>0</td>", await ShowAsync("2027-03-19"));

        // By another way: what each had after the last line before that moment.
        await using var scope = shop.Server.Services.CreateAsyncScope();
        var paid = scope.ServiceProvider.GetRequiredService<PaidCrystals>();
        foreach (var on in new[] { new DateOnly(2027, 3, 29), new(2027, 3, 30), new(2027, 3, 31), new(2027, 4, 1) })
            foreach (var zone in new[] { TimeSpan.Zero, PaidCrystals.Japan })
            {
                var balance = await paid.AtEndOfAsync(on, zone, default);
                Assert.Equal(await ScalarAsync<long>(shop.Server.Database,
                    """
                    SELECT coalesce(sum(balance_after), 0)::bigint FROM (SELECT DISTINCT ON (player_id) balance_after FROM wallet_ledger
                    WHERE item = 'crystals_paid' AND created_at < @until ORDER BY player_id, created_at DESC) last
                    """, ("until", balance.Until)), balance.All);
            }

        // A day that is not over has no answer, and neither has what is no day.
        foreach (var bad in new[] { "2027-04-02", "2027-13-01", "", "0001-01-01", "9999-12-31", "31.03.2027" })
            Assert.Equal(HttpStatusCode.Conflict, (await browser.PostAsync("/Purchases", "/Purchases?handler=paid", ("day", bad))).Status);
        foreach (var player in players) player.Dispose();

        async Task<string> ShowAsync(string on)
        {
            var answer = await browser.PostAsync("/Purchases", "/Purchases?handler=paid", ("day", on));
            Assert.Equal(HttpStatusCode.OK, answer.Status);
            return System.Text.RegularExpressions.Regex.Replace(answer.Text, @">\s+<", "><");
        }
        Task WroteAsync(Buyer who, long change, string at, string item = "crystals_paid") => ExecuteAsync(shop.Server.Database,
            """
            INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id, created_at)
            VALUES (@me, @item, @change, @change + (SELECT coalesce(sum(change), 0) FROM wallet_ledger WHERE player_id = @me AND item = @item), 'Test', gen_random_uuid(), @at::timestamptz);
            INSERT INTO wallet (player_id, item, amount) SELECT player_id, item, sum(change) FROM wallet_ledger WHERE player_id = @me AND item = @item GROUP BY 1, 2
            ON CONFLICT (player_id, item) DO UPDATE SET amount = excluded.amount
            """, ("me", who.Id), ("item", item), ("change", change), ("at", at));
    }

    private static DateTimeOffset At(DateOnly day, int hour) => new(day.ToDateTime(new(hour, 0)), TimeSpan.Zero);
}
