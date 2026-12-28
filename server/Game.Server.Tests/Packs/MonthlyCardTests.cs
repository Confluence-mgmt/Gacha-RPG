using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Tests.Box;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Purchases;
using Grpc.Core;
using static Game.Server.Tests.Packs.PackSteps;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Packs;

/// <summary>10 crystals at once and 2 on each of 30 days of the game, whenever the player comes for them.</summary>
[Collection(ServerTests.Name)]
public sealed class MonthlyCardTests(PostgresFixture postgres)
{
    [Fact]
    public async Task GivesAllSeventy()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        Assert.Equal("0, 0", await buyer.CardAsync());
        Assert.Equal((0, 0, null), await buyer.TakeAsync() is var none ? (none.Crystals, none.Days, none.Balances) : default);

        await buyer.BuyAsync(Card);
        Assert.Equal(("10, 0, 0", "1, 29"), (await buyer.HasAsync(), await buyer.CardAsync()));
        var first = await buyer.TakeAsync();
        Assert.Equal((2, 1, 12, 0, 29), (first.Crystals, first.Days, first.Balances!.CrystalsPaid, first.Now.Card.DaysReady, first.Now.Card.DaysToCome));
        Assert.Equal(0, (await buyer.TakeAsync()).Crystals);

        // The day ends at the hour of the game, not at midnight.
        var day = shop.Now.Date + DayStart;
        Assert.Equal(new DateTimeOffset(day.AddDays(1), TimeSpan.Zero).ToUnixTimeMilliseconds(), first.Now.DayEndsAtMs);
        shop.Now = new(day.AddDays(1).AddMilliseconds(-1), TimeSpan.Zero);
        Assert.Equal(0, (await buyer.TakeAsync()).Crystals);
        shop.Now = new(day.AddDays(1), TimeSpan.Zero);
        Assert.Equal(2, (await buyer.TakeAsync()).Crystals);

        // Day 3 to 9 without playing: they come together.
        shop.Now += TimeSpan.FromDays(7);
        Assert.Equal("7, 21", await buyer.CardAsync());
        Assert.Equal((14, 7), await buyer.TakeAsync() is var missed ? (missed.Crystals, missed.Days) : default);

        // Half a year later all the rest is still there, once, and nothing more ever.
        shop.Now += TimeSpan.FromDays(180);
        Assert.Equal((42, 21), await buyer.TakeAsync() is var rest ? (rest.Crystals, rest.Days) : default);
        shop.Now += TimeSpan.FromDays(40);
        Assert.Equal((0, "0, 0", "70, 0, 0"), ((await buyer.TakeAsync()).Crystals, await buyer.CardAsync(), await buyer.HasAsync()));
    }

    /// <summary>Somebody who comes every day.</summary>
    [Fact]
    public async Task TwoADayForThirtyDays()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        await buyer.BuyAsync(Card);
        var given = new List<long>();
        for (var day = 0; day < 33; day++, shop.Now += TimeSpan.FromDays(1)) given.Add((await buyer.TakeAsync()).Crystals);
        Assert.Equal([.. Enumerable.Repeat(2L, 30), 0, 0, 0], given);
        Assert.Equal("70, 0, 0", await buyer.HasAsync());
    }

    [Fact]
    public async Task TwoCardsAreOneAfterTheOther()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        await buyer.BuyAsync(Card);
        long all = 0;
        for (var day = 0; day < 62; day++, shop.Now += TimeSpan.FromDays(1))
        {
            // On a day that was taken, on one that was not yet, and on the last one of all before it.
            if (day == 10) await buyer.BuyAsync(Card);
            var today = (await buyer.TakeAsync()).Crystals;
            Assert.Equal(day < 60 ? 2 : 0, today);
            all += today;
        }
        Assert.Equal((120, "140, 0, 0"), (all, await buyer.HasAsync()));

        // After a gap the next one begins on the day on which it is bought.
        await buyer.BuyAsync(Card, PurchaseStore.Apple);
        await buyer.BuyAsync(Card);
        Assert.Equal("1, 59", await buyer.CardAsync());
        shop.Now += TimeSpan.FromDays(29); // the last day of the first one
        Assert.Equal(60, (await buyer.TakeAsync()).Crystals);
        await buyer.BuyAsync(Card);
        Assert.Equal((0, "0, 60"), ((await buyer.TakeAsync()).Crystals, await buyer.CardAsync()));
        shop.Now += TimeSpan.FromDays(400);
        Assert.Equal(120, (await buyer.TakeAsync()).Crystals);

        // Two in one purchase are two.
        var proof = shop.Google.Sell(Card, await buyer.StartAsync(Card), shop.Now, pieces: 2);
        Assert.Equal(20, (await buyer.DeliverAsync(proof)).Crystals);
        Assert.Equal("0, 60", await buyer.CardAsync()); // today is over for cards: the player took crystals already
        shop.Now += TimeSpan.FromDays(1);
        Assert.Equal((2, "0, 59"), ((await buyer.TakeAsync()).Crystals, await buyer.CardAsync()));
    }

    [Fact]
    public async Task OncePerDay()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Server.Database);
        using var buyer = await shop.BuyerAsync();
        await buyer.BuyAsync(Card);

        // The phone says no time at all, so its clock can do nothing.
        Assert.Equal(["RequestId"], typeof(TakeCardDaysRequest).GetProperties().Select(property => property.Name));

        for (var day = 1; day <= 12; day++)
        {
            shop.Now = second.Now = shop.Now + TimeSpan.FromDays(1);
            var before = (await buyer.CrystalsAsync()).Paid;
            var same = new TakeCardDaysRequest { RequestId = Guid.NewGuid() };
            using var phone = buyer.SecondPhone();
            using var other = second.Server.Connect(buyer.Player.Account.Token);
            var replies = await Task.WhenAll(Enumerable.Range(0, 9).Select(i => Task.Run(async () => i < 3
                ? await buyer.Packs(i == 0 ? other : phone).TakeCardDays(same)
                : await buyer.TakeAsync(i % 2 == 0 ? phone : other))));
            var expected = day == 1 ? 4 : 2; // the day of the purchase was not taken
            Assert.Equal(before + expected, (await buyer.CrystalsAsync()).Paid);
            Assert.Contains(replies, reply => reply.Crystals == expected);
            Assert.Equal(replies[0].Crystals, replies[1].Crystals); // the same request has the same answer
        }

        // A server whose clock went back a little, right after midnight on the other one.
        var midnight = new DateTimeOffset(shop.Now.Date.AddDays(1) + DayStart, TimeSpan.Zero);
        (shop.Now, second.Now) = (midnight, midnight.AddSeconds(-1));
        using var late = second.Server.Connect(buyer.Player.Account.Token);
        Assert.Equal(2, (await buyer.TakeAsync()).Crystals);
        Assert.Equal(0, (await buyer.TakeAsync(late)).Crystals);
        second.Now = midnight.AddSeconds(1);
        Assert.Equal(0, (await buyer.TakeAsync(late)).Crystals);

        // Long after the ids of the requests are forgotten.
        await ExecuteAsync(shop.Server.Database, "DELETE FROM requests");
        Assert.Equal(0, (await buyer.TakeAsync()).Crystals);
        Assert.Equal("38, 0, 0", await buyer.HasAsync()); // 10, and 14 days
    }

    /// <summary>The same purchase from two phones on two servers is one card.</summary>
    [Fact]
    public async Task TheSamePurchaseTwiceIsOneCard()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Server.Database);
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync(Card);
        var here = second.Google.Sell(Card, null, shop.Now);
        second.Google.Now(here, _ => shop.Google.Of(proof)); // both servers ask the same store
        using var other = second.Server.Connect(buyer.Player.Account.Token);
        var receipts = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(() => i % 2 == 0 ? buyer.DeliverAsync(proof) : buyer.DeliverAsync(here, phone: other))));
        Assert.All(receipts, receipt => Assert.Equal((PurchaseOutcome.Given, 10), (receipt.Outcome, receipt.Crystals)));
        Assert.Equal(("10, 0, 0", "1, 29"), (await buyer.HasAsync(), await buyer.CardAsync()));
    }

    [Fact]
    public async Task CountsAsPaid()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 3));
        await buyer.BuyAsync(Card);
        await buyer.BuyAsync(Starter);
        await buyer.TakeAsync();
        Assert.Equal("42, 3, 0", await buyer.HasAsync());
        Assert.Equal("crystals_free Test.Run 3, crystals_paid Packs.CardDays 2, crystals_paid Packs.MonthlyCard 10, crystals_paid Packs.StarterPack 30", await ScalarAsync<string>(shop.Server.Database,
            "SELECT string_agg(item || ' ' || reason || ' ' || change, ', ' ORDER BY item, reason) FROM wallet_ledger WHERE player_id = @me AND item LIKE 'crystals%'", ("me", buyer.Id)));
        Assert.Equal((499 * 2, 0), (await buyer.UsedAsync(), (await LedgerProofTests.ProofAsync(shop.Server)).Count()));
    }

    /// <summary>After each table that one of the steps writes, and at its commit, the connection is gone, as if the server had died there.</summary>
    [Fact]
    public async Task CrashAnywhereLosesNothing()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        shop.Google.Before = (what, _) => what == "check" ? Task.CompletedTask : throw new InvalidOperationException("nobody is told here, so that nothing moves by itself");
        await ExecuteAsync(shop.Server.Database, "CREATE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_terminate_backend(pg_backend_pid()); PERFORM pg_sleep(1); RETURN NULL; END $$");
        foreach (var (step, table) in new[]
        {
            (Card, "monthly_cards"), (Card, "wallet"), (Card, "wallet_ledger"), (Card, "purchase_closings"), (Card, "requests"),
            (Starter, "starter_packs"), (Starter, "wallet"), (Starter, "wallet_ledger"), (Starter, "requests"),
            ("take", "monthly_cards"), ("take", "wallet"), ("take", "wallet_ledger"), ("take", "requests"),
            ("use", "starter_packs"), ("use", "units"), ("use", "box_history"), ("use", "requests"),
        })
        {
            using var buyer = await shop.BuyerAsync();
            if (step == "take") await buyer.BuyAsync(Card);
            if (step == "use") await buyer.BuyAsync(Starter);
            var before = await buyer.HasAsync();
            var proof = step is Card or Starter ? await buyer.PayAsync(step) : "";
            Func<Task> run = step switch
            {
                "take" => () => buyer.TakeAsync(),
                "use" => () => buyer.UseAsync("u05"),
                _ => () => buyer.DeliverAsync(proof),
            };
            foreach (var commit in new[] { false, true })
            {
                var tables = await shop.TablesAsync();
                await ExecuteAsync(shop.Server.Database, commit
                    ? $"CREATE CONSTRAINT TRIGGER crash AFTER INSERT OR UPDATE ON {table} DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION crash()"
                    : $"CREATE TRIGGER crash AFTER INSERT OR UPDATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION crash()");
                await Assert.ThrowsAsync<RpcException>(run);
                await ExecuteAsync(shop.Server.Database, $"DROP TRIGGER crash ON {table}");
                Assert.Equal(tables, await shop.TablesAsync());
            }

            for (var again = 0; again < 2; again++)
            {
                if (step == "use" && again == 1) await NoAsync(PacksErrorCodes.TicketUsed, run);
                else await run();
                Assert.Equal(step switch { Card => "10, 0, 0", Starter => "30, 0, 0", "take" => "12, 0, 0", _ => before }, await buyer.HasAsync());
            }
            if (step == "use") Assert.Equal("u05", Assert.Single((await buyer.Player.Phone.BoxAsync()).Units).Unit);
        }
    }
}
