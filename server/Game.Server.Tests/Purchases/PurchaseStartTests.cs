using Game.Config;
using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Purchases;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Privacy;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.Privacy.PrivacyPlayer;

namespace Game.Server.Tests.Purchases;

[Collection(ServerTests.Name)]
public sealed class PurchaseStartTests : IClassFixture<PurchaseServer>
{
    private const string Pack = "crystals_13"; // 499 cents
    private const string Pull = "pull_1"; // random, 199 cents
    private readonly PurchaseServer _shop;
    private readonly PostgresFixture _postgres;

    public PurchaseStartTests(PurchaseServer shop, PostgresFixture postgres)
    {
        (_shop, _postgres) = (shop, postgres);
        shop.Now = PrivacySamples.Now;
    }

    /// <summary>The refusal comes before a store is asked, it stands on the screen before the tap (R51), and nothing is written.</summary>
    [Theory]
    [InlineData("too young", Pack, PrivacyErrorCodes.NotForThisAccount)]
    [InlineData("too young for random", Pull, PrivacyErrorCodes.NotForThisAccount)]
    [InlineData("wrong country", Pull, PrivacyErrorCodes.CountryClosed)]
    [InlineData("wrong connection", Pull, PrivacyErrorCodes.CountryClosed)]
    [InlineData("over the limit", Pack, PrivacyErrorCodes.OverLimit)]
    [InlineData("leaving", Pack, PrivacyErrorCodes.AccountLeaves)]
    public async Task AsksTheGateFirst(string who, string offer, string code)
    {
        using var buyer = await _shop.BuyerAsync(
            who switch { "too young" => AgeBand.YoungTeen, "too young for random" => AgeBand.OldTeen, _ => AgeBand.Adult }, who == "wrong country" ? "BR" : "DE");
        if (who == "wrong connection") buyer.Player.Lands = ["BR"];
        if (who == "over the limit") await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 498 });
        if (who == "leaving") await buyer.Player.DeleteAsync(DeletionChoice.AfterWait);
        var (asked, starts, counted) = (_shop.Google.Calls.Count, await buyer.Player.RowAsync("purchase_starts"), await buyer.UsedAsync());

        Assert.Equal(code, (await buyer.OfferAsync(offer)).Refused);
        var now = await buyer.RefusedAsync(code, () => buyer.StartAsync(offer));

        Assert.Equal(code, now.Offers.Single(one => one.Id == offer).Refused);
        Assert.Equal((asked, starts, counted), (_shop.Google.Calls.Count, await buyer.Player.RowAsync("purchase_starts"), await buyer.UsedAsync()));
        Assert.Equal(offer == Pull ? null : code, (await buyer.OfferAsync("crystals_300")).Refused); // what is not random is open to them
    }

    [Fact]
    public async Task AStartHasAnIdWithoutMeaning()
    {
        using var buyer = await _shop.BuyerAsync(AgeBand.OldTeen);
        Assert.Equal((null, true, false), await OfferAsync());
        var request = new StartPurchaseRequest { RequestId = Guid.NewGuid(), Store = PurchaseStore.Google, Offer = Pack };
        var started = await buyer.Purchases.StartPurchase(request);
        Assert.Equal(4, started.PurchaseId.Version); // random: a UUIDv7 would tell when
        Assert.Equal(_shop.Now.AddMinutes(60).ToUnixTimeMilliseconds(), started.HeldUntilMs);
        Assert.Equal(started.PurchaseId, (await buyer.Purchases.StartPurchase(request)).PurchaseId); // the same call again
        Assert.Equal(499, await buyer.UsedAsync());

        // Once more: another one. The window of the first may still be open and can be paid too, so both count (T-183).
        Assert.NotEqual(started.PurchaseId, await buyer.StartAsync());
        Assert.Equal(2 * 499, await buyer.UsedAsync());
        await buyer.StartAsync("crystals_5");
        Assert.Equal((2 * 499) + 199, await buyer.UsedAsync());

        async Task<(string?, bool, bool)> OfferAsync() => await buyer.OfferAsync() is var offer ? (offer.Refused, offer.IsDouble, offer.Waits) : default;
    }

    [Fact]
    public async Task ACancelledStartFreesTheLimit()
    {
        using var buyer = await _shop.BuyerAsync();
        using var other = await _shop.BuyerAsync();
        var id = await buyer.StartAsync();
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => CancelAsync(other, id));
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => CancelAsync(buyer, Guid.NewGuid()));
        Assert.Null((await CancelAsync(buyer, id)).Offers.Single(offer => offer.Id == Pack).Refused);
        await CancelAsync(buyer, id);
        Assert.Equal(0, await buyer.UsedAsync());

        static async Task<PurchasesInfo> CancelAsync(Buyer who, Guid id) =>
            await who.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = id, Store = PurchaseStore.Google });
    }

    /// <summary>What nobody sells, and a store that this server has not.</summary>
    [Fact]
    public async Task OnlyWhatIsForSale()
    {
        using var buyer = await _shop.BuyerAsync();
        foreach (var offer in new[] { "nothing", "" }) // a kind without goods: PurchaseBookTests.AKindWithoutGoodsIsHeld
            await buyer.RefusedAsync(PurchasesErrorCodes.NotForSale, () => buyer.StartAsync(offer));
        await buyer.RefusedAsync(PurchasesErrorCodes.StoreOff, () => buyer.StartAsync(store: PurchaseStore.None));
        Assert.Equal(PurchasesErrorCodes.StoreOff, (await buyer.OfferAsync(store: (PurchaseStore)7)).Refused);
        await Refusal.IsAsync(StatusCode.FailedPrecondition, PurchasesErrorCodes.StoreOff, () => buyer.DeliverAsync("x", (PurchaseStore)7));
        foreach (var proof in new[] { "", "two words", new string('x', 20_001), "zero\0" })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => buyer.DeliverAsync(proof, PurchaseStore.Google));
    }

    /// <summary>As the config is today nobody can start anything. A test that opens it brings a regions.json of its own.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ClosedUntilTheConfigOpensIt(bool open)
    {
        var regions = ConfigLoader.Parse(TestConfig.Shipped, "regions");
        var row = regions["privacy"]!["access"]!.Single(one => (string?)one["feature"] == "purchase");
        Assert.NotNull(row["closed"]);
        if (open) ((JObject)row).Remove("closed");
        await using var server = await TestServer.StartAsync(await _postgres.NewDatabaseAsync(), StandInStoresFeature.On, TestConfig.With(("regions", regions.ToString())));
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.AnswerAsync(1990, 6);
        var start = async () => await player.Phone.Service<IPurchasesService>().StartPurchase(new() { RequestId = Guid.NewGuid(), Store = PurchaseStore.Apple, Offer = Pack });
        if (open) Assert.NotEqual(Guid.Empty, (await start()).PurchaseId);
        else await RefusedAsync(PrivacyErrorCodes.Closed, start);
    }

    [Fact]
    public async Task OldStartsAreFreed()
    {
        using var buyer = await _shop.BuyerAsync();
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 499 });
        var proof = await buyer.PayAsync();
        var waiting = await _shop.BuyerAsync();
        var slow = await waiting.PayAsync(state: StoreState.Waits);
        Assert.Equal(PurchaseOutcome.Waiting, (await waiting.DeliverAsync(slow)).Outcome);

        _shop.Now += TimeSpan.FromMinutes(59);
        await _shop.Starts.RunOnceAsync(default);
        Assert.Equal((499, PrivacyErrorCodes.OverLimit), (await buyer.UsedAsync(), (await buyer.OfferAsync("crystals_5")).Refused));
        _shop.Now += TimeSpan.FromMinutes(1);
        await _shop.Starts.RunOnceAsync(default);
        Assert.Equal((0, null, 499), (await buyer.UsedAsync(), (await buyer.OfferAsync("crystals_5")).Refused, await waiting.UsedAsync()));

        // The money comes after all, a day later, and over a limit that was lowered since.
        _shop.Now += TimeSpan.FromDays(1);
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 0 });
        Assert.Equal((PurchaseOutcome.Given, 26), await buyer.DeliverAsync(proof) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
        Assert.Equal((499, (26, 0)), (await buyer.UsedAsync(), await buyer.CrystalsAsync()));

        // What waits for cash has 72 hours, counted from when the store said so.
        await waiting.RefusedAsync(PurchasesErrorCodes.Waits, () => waiting.StartAsync());
        _shop.Now += TimeSpan.FromDays(2);
        await _shop.Starts.RunOnceAsync(default);
        Assert.Equal((0, null, false), await waiting.OfferAsync() is var now ? (await waiting.UsedAsync(), now.Refused, now.Waits) : default);
        await waiting.DeliverAsync(slow); // it still waits, and does not close the pack again
        Assert.Null((await waiting.OfferAsync()).Refused);
        Assert.Equal(0, await waiting.UsedAsync()); // nor counts it once more
        _shop.Google.Now(slow, one => one with { State = StoreState.Paid });
        Assert.Equal(PurchaseOutcome.Given, (await waiting.DeliverAsync(slow)).Outcome);
        Assert.Equal((499, (26, 0)), (await waiting.UsedAsync(), await waiting.CrystalsAsync()));
        waiting.Dispose();
    }

    /// <summary>The store says "waits" only after the time of the start was over, or after the player closed its window: it counts again, whatever the limit is now.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhatWaitsAfterItWasOverCountsAgain(bool cancelled)
    {
        const PurchaseStore store = PurchaseStore.Google; // Apple sends nothing that says so
        using var buyer = await _shop.BuyerAsync();
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 499 });
        var slow = await buyer.PayAsync(store: store, state: StoreState.Waits);
        if (cancelled)
        {
            await buyer.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = _shop.Store(store).Of(slow).PurchaseId!.Value, Store = store });
        }
        else
        {
            _shop.Now += TimeSpan.FromMinutes(61);
            await _shop.Starts.RunOnceAsync(default);
        }
        Assert.Equal(0, await buyer.UsedAsync());
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 300 }); // never refused by it

        Assert.Equal(PurchaseOutcome.Waiting, (await buyer.DeliverAsync(slow)).Outcome);
        await buyer.DeliverAsync(slow);
        Assert.Equal(499, await buyer.UsedAsync());
        await buyer.RefusedAsync(PrivacyErrorCodes.OverLimit, () => buyer.StartAsync("crystals_5"));

        // An account that is deleted at once waits for it, and what is paid then still arrives.
        Assert.False((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        _shop.Store(store).Now(slow, one => one with { State = StoreState.Paid });
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(slow)).Outcome);
        Assert.Equal(((26, 0), 499), (await buyer.CrystalsAsync(), await buyer.UsedAsync()));
    }

    /// <summary>It waits, and the account went meanwhile: nothing is counted for nobody.</summary>
    [Fact]
    public async Task WhatWaitsForAGoneAccountCountsForNobody()
    {
        using var buyer = await _shop.BuyerAsync();
        var slow = await buyer.PayAsync(state: StoreState.Waits);
        await buyer.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = _shop.Google.Of(slow).PurchaseId!.Value, Store = PurchaseStore.Google });
        Assert.True((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        using var next = await _shop.BuyerAsync();
        Assert.Equal(PurchaseOutcome.Waiting, (await next.DeliverAsync(slow)).Outcome);
        Assert.Equal(("", 0), (await buyer.Player.RowAsync("privacy_purchases"), await next.UsedAsync()));
        _shop.Google.Now(slow, one => one with { State = StoreState.Paid });
        Assert.Equal(PurchaseOutcome.MoneyBack, (await next.DeliverAsync(slow)).Outcome);
    }

    /// <summary>
    /// Apple says "pending" without anything that could be delivered. The app says it for its own start: that holds its part of the limit until
    /// the longer time is over, counted once, and an account that is deleted at once waits for it.
    /// </summary>
    [Fact]
    public async Task TheAppCanSayThatAParentHasToApprove()
    {
        using var buyer = await _shop.BuyerAsync();
        using var other = await _shop.BuyerAsync();
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 499 });
        var id = await buyer.StartAsync(store: PurchaseStore.Apple);
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => WaitsAsync(other, id));
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => WaitsAsync(buyer, Guid.NewGuid()));
        _shop.Now += TimeSpan.FromMinutes(59);
        Assert.True((await WaitsAsync(buyer, id)).Offers.Single(offer => offer.Id == Pack).Waits);
        Assert.False((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);

        // Said again and again it does not last longer.
        foreach (var hours in new[] { 24, 47 }) // after 24 and 71
        {
            _shop.Now += TimeSpan.FromHours(hours);
            await _shop.Starts.RunOnceAsync(default);
            await WaitsAsync(buyer, id);
            Assert.Equal((499, PurchasesErrorCodes.Waits, (0, 0)), (await buyer.UsedAsync(), await CodeOfCancelAsync(), await buyer.CrystalsAsync()));
        }
        _shop.Now += TimeSpan.FromHours(1);
        Assert.False((await WaitsAsync(buyer, id)).Offers.Single(offer => offer.Id == Pack).Waits); // over, and the job was not here yet
        await _shop.Starts.RunOnceAsync(default);
        Assert.Equal(0, await buyer.UsedAsync());
        Assert.False((await WaitsAsync(buyer, id)).Offers.Single(offer => offer.Id == Pack).Waits);
        Assert.Equal(0, await buyer.UsedAsync());

        // The parent says yes after all.
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(_shop.Apple.Sell(Pack, id, _shop.Now))).Outcome);
        await WaitsAsync(buyer, id);
        Assert.Equal((499, (26, 0)), (await buyer.UsedAsync(), await buyer.CrystalsAsync()));

        async Task<string> CodeOfCancelAsync() => (await Assert.ThrowsAsync<RpcException>(async () =>
            await buyer.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = id, Store = PurchaseStore.Apple }))).Status.Detail;
    }

    /// <summary>Without a proof the word of the app wakes nothing: not what was cancelled, and not what ran out a moment ago.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task TheAppCannotReviveAStart(bool cancelled)
    {
        using var buyer = await _shop.BuyerAsync();
        var id = await buyer.StartAsync(store: PurchaseStore.Apple);
        if (cancelled) await buyer.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = id, Store = PurchaseStore.Apple });
        else _shop.Now += TimeSpan.FromMinutes(60);
        Assert.False((await WaitsAsync(buyer, id)).Offers.Single(offer => offer.Id == Pack).Waits);
        await _shop.Starts.RunOnceAsync(default);
        Assert.Equal(0, await buyer.UsedAsync());
        Assert.NotEqual(id, await buyer.StartAsync(store: PurchaseStore.Apple));
    }

    private static async Task<PurchasesInfo> WaitsAsync(Buyer who, Guid id) =>
        await who.Purchases.SayPurchaseWaits(new() { RequestId = Guid.NewGuid(), PurchaseId = id, Store = PurchaseStore.Apple });

    /// <summary>All the pieces, as soon as the store tells of them: the start knew only of one.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhatWaitsCountsWithAllItsPieces(bool saidBefore)
    {
        using var buyer = await _shop.BuyerAsync();
        var slow = await buyer.PayAsync(state: StoreState.Waits);
        _shop.Google.Now(slow, one => one with { Pieces = 3 });
        if (saidBefore) await WaitsAsync(buyer, _shop.Google.Of(slow).PurchaseId!.Value);
        Assert.Equal(499, await buyer.UsedAsync());
        await buyer.DeliverAsync(slow);
        Assert.Equal(3 * 499, await buyer.UsedAsync());
        _shop.Google.Now(slow, one => one with { State = StoreState.Paid });
        await buyer.DeliverAsync(slow);
        Assert.Equal((3 * 499, (13 * 4, 0)), (await buyer.UsedAsync(), await buyer.CrystalsAsync()));
    }

    /// <summary>Two purchases wait with the id of one start, which Google lets happen. Both may still be paid, so each counts and each holds the account.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TwoThatWaitForOneStartCountEach(bool firstIsPaid)
    {
        using var buyer = await _shop.BuyerAsync();
        var first = await buyer.PayAsync(state: StoreState.Waits);
        var second = _shop.Google.Sell(Pack, _shop.Google.Of(first).PurchaseId, _shop.Now, StoreState.Waits);
        foreach (var one in new[] { first, second, first, second }) Assert.Equal(PurchaseOutcome.Waiting, (await buyer.DeliverAsync(one)).Outcome);
        Assert.Equal(2 * 499, await buyer.UsedAsync());

        _shop.Google.Now(first, one => one with { State = firstIsPaid ? StoreState.Paid : StoreState.Over });
        for (var i = 0; i < 2; i++) Assert.Equal(firstIsPaid ? PurchaseOutcome.Given : PurchaseOutcome.NotPaid, (await buyer.DeliverAsync(first)).Outcome);
        Assert.Equal((firstIsPaid ? 2 : 1) * 499, await buyer.UsedAsync());
        if (!firstIsPaid) await buyer.RefusedAsync(PurchasesErrorCodes.Waits, () => buyer.StartAsync());
        Assert.False((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone); // the other one may still be paid

        // Its time is over at last, or it is paid.
        if (firstIsPaid)
        {
            _shop.Now += TimeSpan.FromHours(72);
            await _shop.Starts.RunOnceAsync(default);
            Assert.Equal(499, await buyer.UsedAsync());
        }
        _shop.Google.Now(second, one => one with { State = StoreState.Paid });
        for (var i = 0; i < 2; i++) Assert.True((await buyer.DeliverAsync(second)).Outcome is PurchaseOutcome.Given or PurchaseOutcome.MoneyBack); // the second with one id asks the gate, and this account leaves
        Assert.Equal((499, 0L), (await buyer.UsedAsync(), await PostgresFixture.ScalarAsync<long>(_shop.Server.Database, "SELECT count(*) FROM purchase_waits WHERE player_id = @me", ("me", buyer.Id))));
    }

    /// <summary>Another product waits with the id of a start: that start is not what waits.</summary>
    [Fact]
    public async Task AnotherProductDoesNotHoldTheStart()
    {
        using var buyer = await _shop.BuyerAsync();
        var id = await buyer.StartAsync();
        Assert.Equal(PurchaseOutcome.Waiting, (await buyer.DeliverAsync(_shop.Google.Sell("crystals_5", id, _shop.Now, StoreState.Waits))).Outcome);
        Assert.False((await buyer.OfferAsync()).Waits);
        _shop.Now += TimeSpan.FromMinutes(60);
        await _shop.Starts.RunOnceAsync(default);
        Assert.Equal(0, await buyer.UsedAsync());
    }

    /// <summary>The job is known for a day by its name. Two starts of one player on one day are two.</summary>
    [Fact]
    public async Task TheSecondStartOfADayIsFreedToo()
    {
        using var buyer = await _shop.BuyerAsync();
        for (var i = 0; i < 2; i++)
        {
            await buyer.StartAsync();
            _shop.Now += TimeSpan.FromMinutes(60);
            await _shop.Starts.RunOnceAsync(default);
            Assert.Equal(0, await buyer.UsedAsync());
        }
    }

    /// <summary>Nothing can be changed for an account that is gone, and there is no limit to free.</summary>
    [Fact]
    public async Task TheJobLeavesAGoneAccountAlone()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        Assert.True((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        await PostgresFixture.ExecuteAsync(shop.Server.Database, "INSERT INTO purchase_starts (id, player_id, offer, cents, step, started_at) VALUES (gen_random_uuid(), @me, 'crystals_13', 499, 1, @at)",
            ("me", buyer.Id), ("at", shop.Now.AddDays(-1).ToUniversalTime()));
        Assert.Equal(0, await shop.Starts.RunOnceAsync(default));
        Assert.DoesNotContain(shop.Log.Lines, line => line.Contains("was not freed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task WhatWaitsCannotBeCancelled()
    {
        using var buyer = await _shop.BuyerAsync();
        var slow = await buyer.PayAsync(state: StoreState.Waits);
        await buyer.DeliverAsync(slow);
        var id = _shop.Google.Of(slow).PurchaseId!.Value;
        var now = await buyer.RefusedAsync(PurchasesErrorCodes.Waits, async () => await buyer.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = id, Store = PurchaseStore.Google }));
        Assert.True(now.Offers.Single(offer => offer.Id == Pack).Waits);
        Assert.Equal(499, await buyer.UsedAsync());
    }

    /// <summary>The job leaves it alone until its 72 hours are over, and then frees it at once: a look an hour before, on the same day, must not use up its turn.</summary>
    [Fact]
    public async Task WhatWaitsIsFreedAfterItsOwnTime()
    {
        using var buyer = await _shop.BuyerAsync();
        await buyer.DeliverAsync(await buyer.PayAsync(state: StoreState.Waits));
        foreach (var hours in new[] { 2, 69 }) // after 2 and 71
        {
            _shop.Now += TimeSpan.FromHours(hours);
            await _shop.Starts.RunOnceAsync(default);
            Assert.Equal(499, await buyer.UsedAsync());
        }
        _shop.Now += TimeSpan.FromHours(1);
        await _shop.Starts.RunOnceAsync(default);
        Assert.Equal(0, await buyer.UsedAsync());
    }

    /// <summary>A start that is over is freed by the next start too, not only by the job.</summary>
    [Fact]
    public async Task WhatIsOverDoesNotStandInTheWay()
    {
        using var buyer = await _shop.BuyerAsync();
        await buyer.Player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 499 });
        await buyer.StartAsync();
        await buyer.RefusedAsync(PrivacyErrorCodes.OverLimit, () => buyer.StartAsync("crystals_5"));
        _shop.Now += TimeSpan.FromMinutes(60);
        await buyer.StartAsync("crystals_5");
        Assert.Equal(199, await buyer.UsedAsync());
    }

    [Fact]
    public async Task OnlySoManyADay()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres, null, ("Purchases:MostStartsPerDay", "2"), ("Purchases:DeliveriesPerMinutePerPlayer", "3"));
        using var buyer = await shop.BuyerAsync();
        await buyer.StartAsync();
        await buyer.StartAsync();
        Assert.Equal(PurchasesErrorCodes.TooMany, (await buyer.OfferAsync()).Refused);
        await buyer.RefusedAsync(PurchasesErrorCodes.TooMany, () => buyer.StartAsync());
        shop.Now += TimeSpan.FromHours(24);
        await buyer.StartAsync();

        for (var i = 0; i < 3; i++) await Buyer.NotGoodAsync(() => buyer.DeliverAsync("made-up"));
        await Refusal.IsAsync(StatusCode.ResourceExhausted, ErrorCodes.TooManyRequests, () => buyer.DeliverAsync("made-up"));
        Assert.Equal(3, shop.Google.Calls.Count);
    }

    [Fact]
    public async Task ABadSettingStopsTheServer()
    {
        var e = await Assert.ThrowsAnyAsync<Exception>(async () => await TestServer.StartAsync(await _postgres.NewDatabaseAsync(), ("Purchases:Testers", "somebody")));
        Assert.Contains("Purchases:Testers", e.Message);
    }
}
