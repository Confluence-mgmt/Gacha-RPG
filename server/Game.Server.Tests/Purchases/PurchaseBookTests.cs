using System.Collections.Concurrent;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Privacy;
using Game.Server.Purchases;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Purchases;

/// <summary>What was paid arrives exactly once, whatever happens in between.</summary>
[Collection(ServerTests.Name)]
public sealed class PurchaseBookTests : IClassFixture<PurchaseServer>
{
    private readonly PurchaseServer _shop;
    private readonly PostgresFixture _postgres;

    public PurchaseBookTests(PurchaseServer shop, PostgresFixture postgres)
    {
        (_shop, _postgres) = (shop, postgres);
        (shop.Now, shop.Google.Before, shop.Apple.Before) = (Privacy.PrivacySamples.Now, null, null);
    }

    [Theory]
    [InlineData(PurchaseStore.Apple)]
    [InlineData(PurchaseStore.Google)]
    public async Task TwiceGivesOnce(PurchaseStore store)
    {
        using var buyer = await _shop.BuyerAsync();
        using var second = buyer.SecondPhone();
        var proof = await buyer.PayAsync(store: store);

        // At once from two phones, each time with a request id of its own.
        var answers = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => buyer.DeliverAsync(proof, phone: i % 2 == 0 ? second : null)));
        await SameAsync(answers);

        // The same call again, from a phone that never got the answer.
        var request = new DeliverPurchaseRequest { RequestId = Guid.NewGuid(), Store = store, Proof = proof };
        await SameAsync(await buyer.Purchases.DeliverPurchase(request), await buyer.Purchases.DeliverPurchase(request));

        // Long after the request ids are forgotten, when the store has another word for it. After the offer closed: AClosedOfferStillGives.
        await ExecuteAsync(_shop.Server.Database, "DELETE FROM requests WHERE player_id = @me", ("me", buyer.Id));
        _shop.Now += TimeSpan.FromDays(8);
        await SameAsync(await buyer.DeliverAsync(proof), await buyer.Purchases.DeliverPurchase(request));
        _shop.Store(store).Now(proof, one => one with { State = StoreState.Over });
        await SameAsync(await buyer.DeliverAsync(proof));

        async Task SameAsync(params PurchaseReceipt[] receipts)
        {
            Assert.All(receipts, one => Assert.Equivalent(new PurchaseReceipt { Outcome = PurchaseOutcome.Given, Offer = "crystals_13", Crystals = 26, WasDouble = true, Finish = true }, one, strict: true));
            Assert.Equal(((26, 0), 1), (await buyer.CrystalsAsync(), await LedgerAsync(buyer)));
            Assert.Equal(499, (await ScalarAsync<long>(_shop.Server.Database, "SELECT sum(cents)::bigint FROM privacy_purchases WHERE player_id = @me AND step = 1", ("me", buyer.Id))));
        }
    }

    /// <summary>
    /// After each table that a booking writes, the connection is gone, as if the server had died there. The list of tables is what a good
    /// booking really changes, so a new step comes into this test by itself.
    /// </summary>
    [Fact]
    public async Task CrashAnywhereLosesNothing()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        shop.Google.Before = (what, _) => what == "check" ? Task.CompletedTask : throw new InvalidOperationException("nobody is told here, so that nothing moves by itself");
        await ExecuteAsync(shop.Server.Database, "CREATE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_terminate_backend(pg_backend_pid()); PERFORM pg_sleep(1); RETURN NULL; END $$");
        using var buyer = await shop.BuyerAsync();

        var first = await buyer.PayAsync("crystals_5");
        var before = await shop.TablesAsync();
        await buyer.DeliverAsync(first);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM purchase_closings WHERE tries = 1") == 1, "the first try to tell the store");
        var after = await shop.TablesAsync();
        var steps = before.Keys.Where(table => before[table] != after[table]).Order(StringComparer.Ordinal).ToArray();
        Assert.Equal(["privacy_purchases", "purchase_closings", "purchase_payments", "purchase_starts", "requests", "wallet", "wallet_ledger"], steps);

        long crystals = 10, cents = 199;
        foreach (var (table, when) in steps.Select(table => (table, "AFTER INSERT OR UPDATE")).Append(("requests", "at the commit")))
        {
            var proof = await buyer.PayAsync("crystals_13");
            before = await shop.TablesAsync();
            await ExecuteAsync(shop.Server.Database, when == "at the commit"
                ? $"CREATE CONSTRAINT TRIGGER crash AFTER INSERT ON {table} DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION crash()"
                : $"CREATE TRIGGER crash {when} ON {table} FOR EACH STATEMENT EXECUTE FUNCTION crash()");
            var request = new DeliverPurchaseRequest { RequestId = Guid.NewGuid(), Store = PurchaseStore.Google, Proof = proof };
            await Assert.ThrowsAsync<RpcException>(async () => await buyer.Purchases.DeliverPurchase(request));
            await ExecuteAsync(shop.Server.Database, $"DROP TRIGGER crash ON {table}");
            Assert.Equal(before, await shop.TablesAsync());

            // The very same call goes through now, or a new one after the app was started again.
            var receipt = when == "at the commit" ? await buyer.DeliverAsync(proof) : await buyer.Purchases.DeliverPurchase(request);
            Assert.Equal(PurchaseOutcome.Given, receipt.Outcome);
            (crystals, cents) = (crystals + receipt.Crystals, cents + 499);
            Assert.Equal(((crystals, 0), cents), (await buyer.CrystalsAsync(), await buyer.UsedAsync()));
        }
        Assert.Equal(10 + 13 + (8 * 13), crystals); // the first one doubled, and only that
    }

    /// <summary>What nothing in the server gives cannot be started, and its money is held until something does.</summary>
    [Fact]
    public async Task AKindWithoutGoodsIsHeld()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres, null, NoPulls.Off);
        using var buyer = await shop.BuyerAsync();
        await buyer.RefusedAsync(PurchasesErrorCodes.NotForSale, () => buyer.StartAsync("pull_1"));
        var proof = shop.Google.Sell("pull_1", null, shop.Now);
        for (var i = 0; i < 2; i++)
            Assert.Equal((PurchaseOutcome.Held, 0, false), await buyer.DeliverAsync(proof) is var receipt ? (receipt.Outcome, receipt.Crystals, receipt.Finish) : default);
        Assert.Equal((0, 0), await buyer.CrystalsAsync());
        Assert.Equal("2 5", await ScalarAsync<string>(shop.Server.Database, "SELECT step || ' ' || reason FROM purchase_payments WHERE player_id = @me", ("me", buyer.Id)));
        Assert.DoesNotContain(shop.Google.Calls, call => !call.StartsWith("check", StringComparison.Ordinal));
        Assert.Single(shop.Log.Lines, line => line.Contains("Critical A purchase at Google was paid and gives nothing", StringComparison.Ordinal));
    }

    /// <summary>Must-hold: nothing of this gives anything to anybody, also when it is tried again and by somebody else.</summary>
    [Theory]
    [InlineData("forged", null)]
    [InlineData("altered", null)]
    [InlineData("of the other store", null)]
    [InlineData("in the sandbox", null)]
    [InlineData("waiting", PurchaseOutcome.Waiting)]
    [InlineData("declined or paid back", PurchaseOutcome.NotPaid)]
    [InlineData("another product", PurchaseOutcome.Held)]
    [InlineData("a product that nobody knows", PurchaseOutcome.Held)]
    [InlineData("an id that we never gave", PurchaseOutcome.Held)]
    [InlineData("an id that is none", PurchaseOutcome.Held)]
    public async Task BadProofsGiveNothing(string what, PurchaseOutcome? outcome)
    {
        using var buyer = await _shop.BuyerAsync();
        using var other = await _shop.BuyerAsync();
        var store = _shop.Google;
        var proof = await buyer.PayAsync();
        switch (what)
        {
            case "forged": proof = "proof-Google.1.made-up"; break;
            case "altered": proof = proof[..^1] + (proof[^1] == '0' ? '1' : '0'); break;
            case "in the sandbox": store.Now(proof, one => one with { Key = one.Key with { Sandbox = true } }); break;
            case "waiting": store.Now(proof, one => one with { State = StoreState.Waits }); break;
            case "declined or paid back": store.Now(proof, one => one with { State = StoreState.Over }); break;
            case "another product": store.Now(proof, one => one with { Product = "crystals_300" }); break;
            case "a product that nobody knows": store.Now(proof, one => one with { Product = "crystals_999" }); break;
            case "an id that we never gave": store.Now(proof, one => one with { PurchaseId = Guid.NewGuid() }); break;
            case "an id that is none": store.Now(proof, one => one with { PurchaseId = Guid.Empty }); break;
        }
        PurchaseStore? to = what == "of the other store" ? PurchaseStore.Apple : null;

        foreach (var who in new[] { buyer, other, buyer })
        {
            if (outcome is null) await Buyer.NotGoodAsync(() => who.DeliverAsync(proof, to));
            else Assert.Equal((outcome.Value, 0, false), await who.DeliverAsync(proof, to) is var receipt ? (receipt.Outcome, receipt.Crystals, receipt.Finish) : default);
        }

        foreach (var who in new[] { buyer, other }) Assert.Equal(((0, 0), 0), (await who.CrystalsAsync(), await LedgerAsync(who)));
        Assert.Equal(what == "declined or paid back" ? 0 : 499, await buyer.UsedAsync());
        Assert.Equal(outcome == PurchaseOutcome.Held ? 1 : 0, await ScalarAsync<long>(_shop.Server.Database, "SELECT count(*) FROM purchase_payments WHERE player_id = ANY(@who)", ("who", new[] { buyer.Id, other.Id })));
        Assert.DoesNotContain(_shop.Google.Calls, call => !call.StartsWith("check", StringComparison.Ordinal) && call.Contains(proof["proof-".Length..], StringComparison.Ordinal)); // the store is told nothing
        var word = outcome == PurchaseOutcome.Held ? "Critical A purchase at Google was paid and gives nothing" : "Nothing was given";
        if (outcome is null or PurchaseOutcome.Held) Assert.Contains(_shop.Log.Lines, line => line.Contains(word, StringComparison.Ordinal) && line.Contains(buyer.Id.ToString(), StringComparison.Ordinal));
        Assert.DoesNotContain(_shop.Log.Lines, line => line.Contains(proof["proof-".Length..], StringComparison.Ordinal)); // nor stands a token in the log
        // Three deliveries, one line: nobody reads what rings at every start of the app.
        if (outcome == PurchaseOutcome.Held) Assert.Single(_shop.Log.Lines, line => line.Contains(word, StringComparison.Ordinal) && line.Contains(buyer.Id.ToString(), StringComparison.Ordinal));

        if (outcome is not (PurchaseOutcome.Waiting or PurchaseOutcome.Held)) return;
        // It becomes good: paid at last, or put right at the store by support. Then once, and once only.
        var id = await ScalarAsync<Guid>(_shop.Server.Database, "SELECT id FROM purchase_starts WHERE player_id = @me", ("me", buyer.Id));
        store.Now(proof, one => one with { State = StoreState.Paid, Product = "crystals_13", PurchaseId = id });
        await buyer.DeliverAsync(proof);
        await buyer.DeliverAsync(proof);
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
    }

    /// <summary>A store that answers nonsense, breaks or never ends. The money is not lost: the same proof is good later.</summary>
    [Fact]
    public async Task AStoreThatFailsLosesNothing()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres, null, ("Purchases:StoreSeconds", "1"));
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        var good = shop.Google.Of(proof);
        foreach (var bad in new[]
        {
            good with { Pieces = 0 }, good with { Pieces = 1001 }, good with { State = StoreState.None }, good with { State = (StoreState)9 }, good with { Product = "" }, good with { Product = "a\0" },
            good with { Key = good.Key with { Key = "" } }, good with { Key = good.Key with { Store = PurchaseStore.Apple } }, good with { Key = good.Key with { Key = new string('x', 1001) } },
        })
        {
            shop.Google.Now(proof, _ => bad);
            await AwayAsync();
        }
        shop.Google.Now(proof, _ => good);
        shop.Google.Before = (_, _) => throw new HttpRequestException("500");
        await AwayAsync();
        shop.Google.Before = (_, _) => Task.Delay(Timeout.Infinite, CancellationToken.None); // does not even heed its token
        await AwayAsync();
        Assert.Equal((0, 0), await buyer.CrystalsAsync());
        shop.Google.Before = null;
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(proof)).Outcome);

        Task AwayAsync() => Refusal.IsAsync(StatusCode.Unavailable, PurchasesErrorCodes.StoreAway, () => buyer.DeliverAsync(proof));
    }

    [Fact]
    public async Task FirstOfEachSizeIsDouble()
    {
        using var buyer = await _shop.BuyerAsync();
        using var other = await _shop.BuyerAsync();
        using var second = buyer.SecondPhone();

        // Two different purchases of one size, brought at the same moment by two phones. Several times, since a race can be lost by luck.
        long all = 0;
        foreach (var (offer, count) in new[] { ("crystals_5", 5), ("crystals_13", 13), ("crystals_27", 27), ("crystals_56", 56), ("crystals_145", 145) })
        {
            Assert.True((await buyer.OfferAsync(offer)).IsDouble);
            string[] proofs = [await buyer.PayAsync(offer), await buyer.PayAsync(offer, PurchaseStore.Apple)];
            var receipts = await Task.WhenAll(buyer.DeliverAsync(proofs[0]), buyer.DeliverAsync(proofs[1], phone: second));
            Assert.Equal([(count, false), (count * 2, true)], receipts.Select(one => ((int)one.Crystals, one.WasDouble)).Order());
            Assert.False((await buyer.OfferAsync(offer)).IsDouble);
            Assert.Equal((all += count * 3, 0), await buyer.CrystalsAsync()); // bought ones, all of them
        }

        // Three pieces in one purchase: the first of them is the first. Somebody else has a first of his own.
        var three = await other.PayAsync("crystals_5");
        _shop.Google.Now(three, one => one with { Pieces = 3 });
        Assert.Equal((20, true), await other.DeliverAsync(three) is var receipt ? (receipt.Crystals, receipt.WasDouble) : default);
        Assert.Equal(((20, 0), 3 * 199), (await other.CrystalsAsync(), await other.UsedAsync()));

        // The database would not let a second one in either.
        var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_shop.Server.Database,
            """
            INSERT INTO purchase_payments (store, sandbox, key, player_id, count_id, product, offer, pieces, step, cents, crystals, doubled, paid_at, booked_at)
            VALUES (1, false, 'x', @me, gen_random_uuid(), 'crystals_5', 'crystals_5', 1, 1, 199, 10, true, now(), now())
            """, ("me", buyer.Id)));
        Assert.Equal(PostgresErrorCodes.UniqueViolation, e.SqlState);
    }

    [Fact]
    public async Task TheRightPlayerGetsIt()
    {
        using var buyer = await _shop.BuyerAsync();
        using var other = await _shop.BuyerAsync();
        using var child = await _shop.BuyerAsync(AgeBand.YoungTeen);

        // Started by one, brought by the other, and by both at once.
        var proof = await buyer.PayAsync();
        var receipts = await Task.WhenAll(other.DeliverAsync(proof), buyer.DeliverAsync(proof), other.DeliverAsync(proof), buyer.DeliverAsync(proof));
        Assert.Equal([PurchaseOutcome.OtherAccount, PurchaseOutcome.Given, PurchaseOutcome.OtherAccount, PurchaseOutcome.Given], receipts.Select(one => one.Outcome));
        Assert.Equivalent(new PurchaseReceipt { Outcome = PurchaseOutcome.OtherAccount, Offer = "crystals_13", Finish = true }, receipts[0], strict: true); // not what the other one got
        await HasAsync(buyer, 26, 499);
        await HasAsync(other, 0, 0);

        // A second payment with the same id was never let in by us, so the gate is asked, for the player of the id.
        await other.DeliverAsync(Sell(_shop.Google, _shop.Google.Of(proof).PurchaseId));
        await HasAsync(buyer, 26 + 13, 2 * 499);
        await HasAsync(other, 0, 0);

        // Without an id it is for whoever brings it, once: here two at the same moment.
        var free = Sell(_shop.Google, null);
        using var third = await _shop.BuyerAsync();
        receipts = await Task.WhenAll(other.DeliverAsync(free), third.DeliverAsync(free));
        Assert.Equal([PurchaseOutcome.Given, PurchaseOutcome.OtherAccount], receipts.Select(one => one.Outcome).Order());
        Assert.Equal(26, (await other.CrystalsAsync()).Paid + (await third.CrystalsAsync()).Paid);

        // If the gate does not let that player: Google gives the money back, Apple's is held, and given once the gate is open.
        var (back, held) = (Sell(_shop.Google, null), Sell(_shop.Apple, null));
        Assert.Equal(PurchaseOutcome.MoneyBack, (await child.DeliverAsync(back)).Outcome);
        await _shop.AllToldAsync();
        Assert.Contains($"back {_shop.Google.Of(back).Key.Key}", _shop.Google.Calls);
        Assert.DoesNotContain($"close {_shop.Google.Of(back).Key.Key}", _shop.Google.Calls);
        Assert.Equal(PurchaseOutcome.Held, (await child.DeliverAsync(held)).Outcome);
        Assert.DoesNotContain(_shop.Apple.Calls, call => call == $"close {_shop.Apple.Of(held).Key.Key}"); // Apple keeps offering it
        await HasAsync(child, 0, 0);
        await ExecuteAsync(_shop.Server.Database, "UPDATE privacy_players SET band = 3 WHERE player_id = @me", ("me", child.Id));
        Assert.Equal(PurchaseOutcome.MoneyBack, (await child.DeliverAsync(back)).Outcome); // that is final
        Assert.Equal(PurchaseOutcome.Given, (await child.DeliverAsync(held)).Outcome);
        await HasAsync(child, 26, 499);

        // Whoever was let in gets it, also when nothing would let them in now.
        using var younger = await _shop.BuyerAsync();
        proof = await younger.PayAsync();
        await younger.Player.DeleteAsync(DeletionChoice.AfterWait);
        await ExecuteAsync(_shop.Server.Database, "UPDATE privacy_players SET band = 0 WHERE player_id = @me", ("me", younger.Id));
        Assert.Equal(PurchaseOutcome.Given, (await younger.DeliverAsync(proof)).Outcome);
        await HasAsync(younger, 26, 499);

        string Sell(StandInStore store, Guid? id) => store.Sell("crystals_13", id, _shop.Now);

        static async Task HasAsync(Buyer who, long crystals, long cents) => Assert.Equal(((crystals, 0), cents), (await who.CrystalsAsync(), await who.UsedAsync()));
    }

    /// <summary>
    /// Money that nobody was let in for, from accounts that must not buy: one that is leaving, and one whose country forbids random things.
    /// The gate says no for the player who would get it, by what is known of that player.
    /// </summary>
    [Fact]
    public async Task TheGateIsAskedForThePlayerWhoGetsIt()
    {
        using var leaving = await _shop.BuyerAsync();
        await leaving.Player.DeleteAsync(DeletionChoice.AfterWait);
        Assert.Equal(PurchaseOutcome.MoneyBack, (await leaving.DeliverAsync(_shop.Google.Sell("crystals_13", null, _shop.Now))).Outcome);
        Assert.Equal(PurchaseOutcome.Held, (await leaving.DeliverAsync(_shop.Apple.Sell("crystals_13", null, _shop.Now))).Outcome);
        Assert.Equal(((0, 0), 0), (await leaving.CrystalsAsync(), await leaving.UsedAsync()));

        // Random: the second payment with an id of the buyer, brought by a phone in Brazil. That phone says nothing about where the buyer is.
        using var buyer = await _shop.BuyerAsync();
        using var abroad = await _shop.BuyerAsync(country: "BR");
        var id = _shop.Google.Of(await buyer.PayAsync("pull_1")).PurchaseId;
        await buyer.DeliverAsync(_shop.Google.Sell("pull_1", id, _shop.Now));
        var countries = await buyer.Player.RowAsync("privacy_countries");
        Assert.Equal(PurchaseOutcome.OtherAccount, (await abroad.DeliverAsync(_shop.Google.Sell("pull_1", id, _shop.Now))).Outcome);
        Assert.Equal((2 * 199, countries), (await buyer.UsedAsync(), await buyer.Player.RowAsync("privacy_countries")));
        // And the other way round: a phone in Germany opens nothing for a buyer in Brazil, nor for itself.
        Assert.Equal(PurchaseOutcome.MoneyBack, (await abroad.DeliverAsync(_shop.Google.Sell("pull_1", null, _shop.Now))).Outcome);
        var pack = _shop.Google.Of(await abroad.PayAsync()).PurchaseId;
        await abroad.DeliverAsync(_shop.Google.Sell("crystals_13", pack, _shop.Now));
        await ExecuteAsync(_shop.Server.Database, "UPDATE privacy_players SET band = 0 WHERE player_id = @me", ("me", abroad.Id));
        Assert.Equal(PurchaseOutcome.MoneyBack, (await buyer.DeliverAsync(_shop.Google.Sell("crystals_13", pack, _shop.Now))).Outcome);
        Assert.Equal((26, 0), await abroad.CrystalsAsync());
    }

    /// <summary>
    /// A promo code that Google hands to the app before the question about the age was answered. To give it back would be for good, so it is held:
    /// the answer decides. Nobody of ours has to look at it.
    /// </summary>
    [Theory]
    [InlineData(3, PurchaseOutcome.Given)]
    [InlineData(0, PurchaseOutcome.MoneyBack)]
    public async Task WaitsForTheAnswerAboutTheAge(int band, PurchaseOutcome outcome)
    {
        using var buyer = await _shop.BuyerAsync();
        await ExecuteAsync(_shop.Server.Database, "UPDATE privacy_players SET band = NULL WHERE player_id = @me", ("me", buyer.Id));
        var code = _shop.Google.Sell("crystals_13", null, _shop.Now);
        for (var i = 0; i < 2; i++) Assert.Equal((PurchaseOutcome.Held, false), await buyer.DeliverAsync(code) is var held ? (held.Outcome, held.Finish) : default);
        await _shop.Closings.RunOnceAsync(default);
        Assert.DoesNotContain($"back {_shop.Google.Of(code).Key.Key}", _shop.Google.Calls);
        Assert.DoesNotContain(_shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains($"{buyer.Id}", StringComparison.Ordinal));
        await ExecuteAsync(_shop.Server.Database, "UPDATE privacy_players SET band = @band WHERE player_id = @me", ("me", buyer.Id), ("band", band));
        Assert.Equal(outcome, (await buyer.DeliverAsync(code)).Outcome);
        Assert.Equal((outcome == PurchaseOutcome.Given ? 26 : 0, 0), await buyer.CrystalsAsync());
    }

    /// <summary>What was paid is counted with the price of the start and for each piece, also when nobody started it here.</summary>
    [Fact]
    public async Task EveryCentIsCounted()
    {
        using var buyer = await _shop.BuyerAsync();
        await buyer.DeliverAsync(_shop.Apple.Sell("crystals_13", null, _shop.Now));
        Assert.Equal(499, await buyer.UsedAsync());
        await buyer.DeliverAsync(_shop.Google.Sell("crystals_5", null, _shop.Now, pieces: 3));
        Assert.Equal(499 + (3 * 199), await buyer.UsedAsync());
        var started = await buyer.PayAsync("crystals_5");
        Assert.Equal(499 + (4 * 199), await buyer.UsedAsync());
        await buyer.DeliverAsync(started);
        Assert.Equal(499 + (4 * 199), await buyer.UsedAsync()); // once, not again when it is paid
        Assert.Equal(499 + (4 * 199), await ScalarAsync<long>(_shop.Server.Database, "SELECT sum(cents)::bigint FROM purchase_payments WHERE player_id = @me", ("me", buyer.Id)));
    }

    /// <summary>Money that was taken is never refused by the player's own limit, with a start or without. It counts, and the next start is refused (decision 0105).</summary>
    [Fact]
    public async Task TheLimitNeverRefusesMoneyThatWasTaken()
    {
        using var buyer = await _shop.BuyerAsync();
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 499 });
        var first = await buyer.PayAsync();
        await buyer.DeliverAsync(first);
        await buyer.DeliverAsync(_shop.Google.Sell("crystals_13", _shop.Google.Of(first).PurchaseId, _shop.Now)); // its start is used
        Assert.Equal(((39, 0), 2 * 499), (await buyer.CrystalsAsync(), await buyer.UsedAsync()));
        await buyer.DeliverAsync(_shop.Apple.Sell("crystals_5", null, _shop.Now)); // never had one
        Assert.Equal(((49, 0), (2 * 499) + 199), (await buyer.CrystalsAsync(), await buyer.UsedAsync()));
        await buyer.RefusedAsync(PrivacyErrorCodes.OverLimit, () => buyer.StartAsync("crystals_5"));
    }

    /// <summary>A start that was paid says only whose the next payment with its id is. What it gives says the product.</summary>
    [Fact]
    public async Task AUsedStartIsGoodForAnotherPackToo()
    {
        using var buyer = await _shop.BuyerAsync();
        using var other = await _shop.BuyerAsync();
        var first = await buyer.PayAsync();
        await buyer.DeliverAsync(first);
        var second = _shop.Google.Sell("crystals_5", _shop.Google.Of(first).PurchaseId, _shop.Now);
        Assert.Equal(PurchaseOutcome.OtherAccount, (await other.DeliverAsync(second)).Outcome);
        Assert.Equal((PurchaseOutcome.Given, 10L), await buyer.DeliverAsync(second) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
        Assert.Equal(((36, 0), 499 + 199), (await buyer.CrystalsAsync(), await buyer.UsedAsync()));
        Assert.Equal((0, 0), await other.CrystalsAsync());
    }

    /// <summary>
    /// The offer was closed after it was paid, and the two stores have names of their own for it. What was bought still gives what stands there,
    /// nobody can start it any more, and the name of one store means nothing at the other.
    /// </summary>
    [Fact]
    public async Task AClosedOfferStillGives()
    {
        var money = Game.Config.ConfigLoader.Parse(TestConfig.Shipped, "money");
        var pack = money["offers"]!.Single(one => (string?)one["id"] == "crystals_13");
        (pack["apple"], pack["google"]) = ("pack_13_apple", "pack_13_google");
        await using var open = await PurchaseServer.OwnAsync(_postgres, null, TestConfig.With(("money", money.ToString())));
        using var buyer = await open.BuyerAsync();
        var (apple, google) = (await buyer.StartAsync(store: PurchaseStore.Apple), Guid.Empty);
        var early = open.Apple.Sell("pack_13_apple", apple, open.Now);
        var receipt = await buyer.DeliverAsync(early);
        Assert.Equal((PurchaseOutcome.Given, 26L), (receipt.Outcome, receipt.Crystals));
        google = await buyer.StartAsync();
        await open.AllToldAsync();

        pack["closed"] = "a test closed it";
        await using var shop = await PurchaseServer.OwnAsync(_postgres, open.Server.Database, TestConfig.With(("money", money.ToString())));
        using var phone = shop.Server.Connect(buyer.Player.Account.Token);
        await buyer.RefusedAsync(PurchasesErrorCodes.NotForSale, async () => await buyer.On(phone).StartPurchase(new() { RequestId = Guid.NewGuid(), Store = PurchaseStore.Google, Offer = "crystals_13" }));
        Assert.DoesNotContain((await buyer.On(phone).GetPurchases(new() { Store = PurchaseStore.Google })).Offers, offer => offer.Id == "crystals_13");

        // Swapped names, and the id of the offer itself, are products that nobody knows.
        foreach (var (store, product) in new[] { (shop.Google, "pack_13_apple"), (shop.Apple, "pack_13_google"), (shop.Google, "crystals_13") })
            Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(store.Sell(product, null, shop.Now), phone: phone)).Outcome);
        Assert.Equal((26, 0), await buyer.CrystalsAsync());

        await GivesAsync(shop.Google.Sell("pack_13_google", google, shop.Now)); // started while it was open
        await GivesAsync(shop.Apple.Sell("pack_13_apple", null, shop.Now));
        Assert.Equal((26 + 13 + 13, 0), await buyer.CrystalsAsync());
        var again = shop.Apple.Sell("pack_13_apple", apple, shop.Now);
        shop.Apple.Now(again, one => one with { Key = open.Apple.Of(early).Key });
        Assert.Equivalent(receipt, await buyer.DeliverAsync(again, phone: phone), strict: true); // the same answer as before it closed

        async Task GivesAsync(string proof) => Assert.Equal((PurchaseOutcome.Given, 13L), await buyer.DeliverAsync(proof, phone: phone) is var one ? (one.Outcome, one.Crystals) : default);
    }

    /// <summary>One start is paid once, also if our own code would forget that.</summary>
    [Fact]
    public async Task TheDatabaseLetsAStartBePaidOnce()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        await buyer.DeliverAsync(proof);
        var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_shop.Server.Database,
            """
            INSERT INTO purchase_payments (store, sandbox, key, player_id, start_id, count_id, product, offer, pieces, step, cents, crystals, doubled, paid_at, booked_at)
            VALUES (2, false, 'second', @me, @start, gen_random_uuid(), 'crystals_13', 'crystals_13', 1, 1, 499, 13, false, now(), now())
            """, ("me", buyer.Id), ("start", _shop.Google.Of(proof).PurchaseId!.Value)));
        Assert.Equal((PostgresErrorCodes.UniqueViolation, "purchase_payments_start_id"), (e.SqlState, e.ConstraintName));
    }

    /// <summary>It stands in log lines and errors. Whoever has the token of a purchase could ask Google with it.</summary>
    [Fact]
    public void TheNameOfAKeyHidesTheToken() =>
        Assert.Equal(("Google", "Apple (sandbox)"), (new StoreKey(PurchaseStore.Google, false, "token").ToString(), $"{new StoreKey(PurchaseStore.Apple, true, "token")}"));

    /// <summary>What gives the goods learns which payment and which start it is for: a refund has to find them again.</summary>
    [Fact]
    public async Task TheGoodsKnowTheirPayment()
    {
        using var buyer = await _shop.BuyerAsync();
        var started = await buyer.PayAsync("pull_1");
        var free = _shop.Google.Sell("pull_1", _shop.Google.Of(started).PurchaseId, _shop.Now);
        await buyer.DeliverAsync(started);
        await buyer.DeliverAsync(free);
        await buyer.DeliverAsync(free);
        // With its start it is the pull that was shown. Without one nobody knows a banner, so the price comes, and only once.
        var pull = Assert.Single((await buyer.Player.Phone.Service<IDirectPullService>().GetDirectPulls()).Waiting);
        Assert.Equal((_shop.Google.Of(started).PurchaseId, 1), (pull.PurchaseId, pull.Result.Pulls.Length));
        Assert.Equal((5, 0), await buyer.CrystalsAsync());
        Assert.Equal((0, 5), (await CrystalsOfAsync(started), await CrystalsOfAsync(free)));

        Task<long> CrystalsOfAsync(string proof) =>
            ScalarAsync<long>(_shop.Server.Database, "SELECT crystals FROM purchase_payments WHERE key = @key", ("key", _shop.Google.Of(proof).Key.Key));
    }

    /// <summary>The app must leave it open: Google gives back by itself what nobody consumed, should our own word not get through.</summary>
    [Fact]
    public async Task MoneyBackIsNotFinishedByTheApp()
    {
        using var child = await _shop.BuyerAsync(AgeBand.YoungTeen);
        var proof = _shop.Google.Sell("crystals_13", null, _shop.Now);
        for (var i = 0; i < 2; i++)
        {
            Assert.Equivalent(new PurchaseReceipt { Outcome = PurchaseOutcome.MoneyBack, Offer = "crystals_13" }, await child.DeliverAsync(proof), strict: true);
            await _shop.AllToldAsync(); // at once all the same, not at the next look
        }
        Assert.Contains($"back {_shop.Google.Of(proof).Key.Key}", _shop.Google.Calls);
    }

    /// <summary>The price at the start is what counts, also when the offer costs something else by now.</summary>
    [Fact]
    public async Task ThePriceOfTheStartCounts()
    {
        using var buyer = await _shop.BuyerAsync();
        var id = Guid.NewGuid();
        await ExecuteAsync(_shop.Server.Database, "INSERT INTO purchase_starts (id, player_id, offer, cents, step, started_at) VALUES (@id, @me, 'crystals_13', 450, 1, @now)", ("id", id), ("me", buyer.Id), ("now", _shop.Now.ToUniversalTime()));
        await buyer.DeliverAsync(_shop.Google.Sell("crystals_13", id, _shop.Now));
        Assert.Equal((450, 450), (await buyer.UsedAsync(), await ScalarAsync<long>(_shop.Server.Database, "SELECT cents FROM purchase_payments WHERE player_id = @me", ("me", buyer.Id))));
    }

    /// <summary>
    /// Without an id, brought by a child and an adult at the same moment. The child is first and it is held for that account; the adult, who
    /// saw nothing of it before, must not get what stands there under another name.
    /// </summary>
    [Fact]
    public async Task WhatIsHeldForOneIsNotGivenToTheNext()
    {
        using var child = await _shop.BuyerAsync(AgeBand.YoungTeen);
        using var adult = await _shop.BuyerAsync();
        var proof = _shop.Apple.Sell("crystals_13", null, _shop.Now);
        await using var connection = new NpgsqlConnection(_shop.Server.Database);
        await connection.OpenAsync();
        await using var first = await connection.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand(
            """
            INSERT INTO purchase_payments (store, sandbox, key, player_id, product, offer, pieces, step, reason, cents, crystals, doubled, paid_at, booked_at)
            VALUES (1, false, @key, @child, 'crystals_13', 'crystals_13', 1, 2, 6, 499, 0, false, @now, @now)
            """, connection, first)
        { Parameters = { new("key", _shop.Apple.Of(proof).Key.Key), new("child", child.Id), new("now", _shop.Now.ToUniversalTime()) } })
            await hold.ExecuteNonQueryAsync();
        var second = adult.DeliverAsync(proof);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(_shop.Server.Database,
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE 'INSERT INTO purchase_payments%'") == 1, "the second one at the row of the first");
        await first.CommitAsync();
        Assert.Equal(PurchaseOutcome.Held, (await second).Outcome);
        Assert.Equal((0, 0), await adult.CrystalsAsync());
        Assert.Equal(PurchaseOutcome.Held, (await adult.DeliverAsync(proof)).Outcome);
    }

    [Fact]
    public async Task SandboxIsApart()
    {
        using var buyer = await _shop.BuyerAsync();
        using var other = await _shop.BuyerAsync();
        var proof = await buyer.PayAsync("crystals_5", PurchaseStore.Apple);
        _shop.Apple.Now(proof, one => one with { Key = one.Key with { Sandbox = true } });
        var sold = _shop.Apple.Of(proof);
        await Buyer.NotGoodAsync(() => buyer.DeliverAsync(proof));

        // The same accounts on a server that knows the first one as a tester.
        await using var shop = await PurchaseServer.OwnAsync(_postgres, _shop.Server.Database, ("Purchases:Testers", $"{Guid.NewGuid()};{buyer.Id}"));
        var again = shop.Apple.Sell("crystals_5", sold.PurchaseId, shop.Now, sandbox: true);
        using var phone = shop.Server.Connect(buyer.Player.Account.Token);
        using var stranger = shop.Server.Connect(other.Player.Account.Token);
        Assert.Equal((PurchaseOutcome.Given, 10), await buyer.DeliverAsync(again, phone: phone) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
        await Buyer.NotGoodAsync(() => other.DeliverAsync(shop.Apple.Sell("crystals_5", null, shop.Now, sandbox: true), phone: stranger));
        Assert.Equal((0, 0), await other.CrystalsAsync());
        Assert.True(await ScalarAsync<bool>(shop.Server.Database, "SELECT sandbox FROM purchase_payments WHERE player_id = @me", ("me", buyer.Id))); // the books can leave it out

        // It goes by who gets it, not by who brings it.
        var (his, hers) = (await buyer.StartAsync("crystals_27", PurchaseStore.Apple), await other.StartAsync("crystals_27", PurchaseStore.Apple));
        await Buyer.NotGoodAsync(() => buyer.DeliverAsync(shop.Apple.Sell("crystals_27", hers, shop.Now, sandbox: true), phone: phone));
        Assert.Equal((0, 0), await other.CrystalsAsync());
        Assert.Equal(PurchaseOutcome.OtherAccount, (await other.DeliverAsync(shop.Apple.Sell("crystals_27", his, shop.Now, sandbox: true), phone: stranger)).Outcome);
        Assert.Equal((10 + 54, 0), await buyer.CrystalsAsync());

        await shop.AllToldAsync(); // or the other server, whose stores know nothing of these, takes one of the notes

        // A real purchase with the number of a test is another purchase.
        var real = await buyer.PayAsync("crystals_13", PurchaseStore.Apple);
        _shop.Apple.Now(real, one => one with { Key = shop.Apple.Of(again).Key with { Sandbox = false } });
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(real)).Outcome);
        Assert.Equal((36 + 54, 0), await buyer.CrystalsAsync());
    }

    /// <summary>While a store is asked or told, this server holds no lock of a change: a slow store would stop the players, not only wait itself.</summary>
    [Fact]
    public async Task NoStoreInsideAChange()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        var seen = new ConcurrentQueue<(string What, long Locks)>();
        shop.Google.Before = async (what, _) => seen.Enqueue((what, await ScalarAsync<long>(shop.Server.Database,
            """
            SELECT count(*) FROM pg_locks l JOIN pg_class c ON c.oid = l.relation
            WHERE l.database = (SELECT oid FROM pg_database WHERE datname = current_database()) AND l.pid <> pg_backend_pid() AND l.mode <> 'AccessShareLock'
                AND (c.relname IN ('players', 'requests', 'wallet', 'privacy_purchases') OR c.relname LIKE 'purchase\_%')
            """)));
        using var buyer = await shop.BuyerAsync();
        using var child = await shop.BuyerAsync(AgeBand.YoungTeen);
        await buyer.DeliverAsync(await buyer.PayAsync());
        await shop.AllToldAsync(); // else the store hears of this one while the next is booked, and the locks of that change are seen
        await child.DeliverAsync(shop.Google.Sell("crystals_13", null, shop.Now));
        await shop.AllToldAsync();
        Assert.Equal(["back", "check", "check", "close"], seen.Select(one => one.What).Order(StringComparer.Ordinal));
        Assert.All(seen, one => Assert.Equal(0, one.Locks));

        // The question is a real one: a change does hold such locks.
        var player = buyer.Id;
        await shop.Server.Services.GetRequiredService<ChangeHandler>().RunForJobAsync("Test.Locks", DateOnly.FromDateTime(shop.Now.UtcDateTime), player, async (_, _) =>
        {
            await shop.Google.Before!("inside", default);
            return true;
        }, default);
        Assert.NotEqual(0, seen.Last().Locks);
    }

    private Task<long> LedgerAsync(Buyer who) => ScalarAsync<long>(_shop.Server.Database, "SELECT count(*) FROM wallet_ledger WHERE player_id = @me", ("me", who.Id));
}
