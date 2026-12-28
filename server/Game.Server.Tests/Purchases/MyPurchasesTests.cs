using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Purchases;

/// <summary>What a player reads about the own purchases is what really happened to each of them, also after a refund.</summary>
[Collection(ServerTests.Name)]
public sealed class MyPurchasesTests : IClassFixture<PurchaseServer>
{
    private readonly PurchaseServer _shop;
    private readonly PostgresFixture _postgres;

    public MyPurchasesTests(PurchaseServer shop, PostgresFixture postgres)
    {
        (_shop, _postgres) = (shop, postgres);
        shop.Now += TimeSpan.FromSeconds(1); // whatever is said in a test is newer than what was said before it
    }

    private long NowMs => _shop.Now.ToUnixTimeMilliseconds();

    [Fact]
    public async Task ShowsWhatArrived()
    {
        using var buyer = await _shop.BuyerAsync();
        Assert.Empty((await ReadAsync(buyer)).Purchases);
        await buyer.DeliverAsync(await buyer.PayAsync());
        var first = NowMs;
        _shop.Now += TimeSpan.FromMinutes(1);
        await buyer.DeliverAsync(_shop.Apple.Sell("crystals_13", null, _shop.Now, pieces: 2));

        var page = await ReadAsync(buyer);
        Assert.Equal((NowMs, null), (page.NowMs, page.More));
        Assert.Equivalent(new[]
        {
            new MyPurchaseInfo { AtMs = NowMs, Offer = "crystals_13", Pieces = 2, Store = PurchaseStore.Apple, State = MyPurchaseState.Given, Crystals = 26 },
            new MyPurchaseInfo { AtMs = first, Offer = "crystals_13", Pieces = 1, Store = PurchaseStore.Google, State = MyPurchaseState.Given, Crystals = 26, WasDouble = true },
        }, page.Purchases, strict: true);
    }

    /// <summary>What was only begun is there while money can still come for it, and what waited stays there when none came. A window that was closed is no purchase.</summary>
    [Fact]
    public async Task ShowsWhatIsNotPaid()
    {
        using var buyer = await _shop.BuyerAsync();
        var cancelled = await buyer.StartAsync("crystals_5");
        await buyer.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = cancelled, Store = PurchaseStore.Google });
        Assert.Empty((await ReadAsync(buyer)).Purchases);

        var id = await buyer.StartAsync();
        var begun = NowMs;
        var one = await OneAsync(buyer);
        Assert.Equivalent(new MyPurchaseInfo { AtMs = begun, Offer = "crystals_13", Pieces = 1, State = MyPurchaseState.Begun, UntilMs = begun + 3_600_000 }, one, strict: true);

        _shop.Now += TimeSpan.FromMinutes(5);
        var proof = _shop.Google.Sell("crystals_13", id, _shop.Now, StoreState.Waits);
        await buyer.DeliverAsync(proof);
        one = await OneAsync(buyer);
        Assert.Equal((begun, MyPurchaseState.Waiting, NowMs + 72 * 3_600_000L), (one.AtMs, one.State, one.UntilMs));

        // The time is over, whether the job was here or not.
        _shop.Now += TimeSpan.FromHours(72);
        Assert.Equal((MyPurchaseState.NotPaid, null), (await OneAsync(buyer)) is var over ? (over.State, over.UntilMs) : default);
        await _shop.Starts.RunOnceAsync(default);
        Assert.Equal((MyPurchaseState.NotPaid, null), (await OneAsync(buyer)) is var after ? (after.State, after.UntilMs) : default);

        // And paid all the same: one line, not two.
        _shop.Google.Now(proof, sold => sold with { State = StoreState.Paid });
        await buyer.DeliverAsync(proof);
        Assert.Equal((MyPurchaseState.Given, 26), (await OneAsync(buyer)) is var paid ? (paid.State, paid.Crystals) : default);
    }

    /// <summary>One that was begun and never heard of again goes after its time, with the job or without.</summary>
    [Fact]
    public async Task ABeginningGoes()
    {
        using var buyer = await _shop.BuyerAsync();
        await buyer.StartAsync();
        _shop.Now += TimeSpan.FromMinutes(59);
        Assert.Equal(MyPurchaseState.Begun, (await OneAsync(buyer)).State);
        _shop.Now += TimeSpan.FromMinutes(1);
        Assert.Empty((await ReadAsync(buyer)).Purchases);
        await _shop.Starts.RunOnceAsync(default);
        Assert.Empty((await ReadAsync(buyer)).Purchases);
    }

    [Fact]
    public async Task ShowsHeldAndMoneyBack()
    {
        using var child = await _shop.BuyerAsync(AgeBand.YoungTeen);
        await child.DeliverAsync(_shop.Google.Sell("crystals_5", null, _shop.Now));
        Assert.Equal((MyPurchaseState.MoneyBack, 0, PurchaseStore.Google), (await OneAsync(child)) is var back ? (back.State, back.Crystals, back.Store) : default);

        using var other = await _shop.BuyerAsync(AgeBand.YoungTeen);
        var proof = _shop.Apple.Sell("crystals_5", null, _shop.Now);
        await other.DeliverAsync(proof);
        Assert.Equal((MyPurchaseState.Held, 0, MyRefund.None), (await OneAsync(other)) is var held ? (held.State, held.Crystals, held.Refund) : default);
        // Nothing was given, so nothing is left to settle, and the money went back all the same.
        await SayAsync(proof, 100_000, settled: false);
        Assert.Equal((MyPurchaseState.Held, MyRefund.All, false), (await OneAsync(other)) is var gone ? (gone.State, gone.Refund, gone.RefundSettles) : default);

        // Of what we do not know the product there is no name.
        using var buyer = await _shop.BuyerAsync();
        await buyer.DeliverAsync(_shop.Google.Sell("crystals_999", null, _shop.Now));
        Assert.Equal((MyPurchaseState.Held, ""), (await OneAsync(buyer)) is var strange ? (strange.State, strange.Offer) : default);
    }

    /// <summary>One purchase is one line. Its start was waited for, and then it was held or went back: that start is not told as "not paid" beside it.</summary>
    [Theory]
    [InlineData(PurchaseStore.Apple, "twice", MyPurchaseState.Held)]
    [InlineData(PurchaseStore.Google, "twice", MyPurchaseState.MoneyBack)]
    [InlineData(PurchaseStore.Google, "other product", MyPurchaseState.Held)]
    [InlineData(PurchaseStore.Apple, "other product", MyPurchaseState.Held)]
    public async Task HeldStandsOnce(PurchaseStore store, string why, MyPurchaseState state)
    {
        const string Once = "starter_pack";
        var offer = why == "twice" ? Once : "crystals_13";
        using var buyer = await _shop.BuyerAsync();
        var id = await buyer.StartAsync(offer, store);
        if (store == PurchaseStore.Apple) await buyer.Purchases.SayPurchaseWaits(new() { RequestId = Guid.NewGuid(), PurchaseId = id, Store = store });
        var proof = _shop.Store(store).Sell(offer, id, _shop.Now, store == PurchaseStore.Apple ? StoreState.Paid : StoreState.Waits);
        if (store == PurchaseStore.Google) await buyer.DeliverAsync(proof);
        Assert.Equal(MyPurchaseState.Waiting, (await OneAsync(buyer)).State);
        if (why == "twice") await buyer.DeliverAsync(_shop.Apple.Sell(Once, null, _shop.Now.AddDays(-1)));
        var others = (await ReadAsync(buyer)).Purchases.Length - 1;

        // It comes while it is waited for, and long after.
        _shop.Store(store).Now(proof, one => one with { State = StoreState.Paid, Product = why == "twice" ? Once : "crystals_999" });
        for (var i = 0; i < 2; i++)
        {
            await buyer.DeliverAsync(proof);
            var list = (await ReadAsync(buyer)).Purchases;
            Assert.Equal((others + 1, state, store), (list.Length, list[0].State, list[0].Store));
            Assert.DoesNotContain(list, one => one.State is MyPurchaseState.NotPaid or MyPurchaseState.Waiting or MyPurchaseState.Begun);
            _shop.Now += TimeSpan.FromHours(73);
            await _shop.Starts.RunOnceAsync(default);
        }
    }

    /// <summary>The store leaves our id out when the purchase comes once more. Which start it was is known from the first time, so there is no second line.</summary>
    [Fact]
    public async Task ItsStartStaysKnown()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await buyer.PayAsync(state: StoreState.Waits);
        await buyer.DeliverAsync(proof);
        _shop.Google.Now(proof, one => one with { State = StoreState.Paid, Product = "crystals_999" });
        await buyer.DeliverAsync(proof);
        Assert.Equal(MyPurchaseState.Held, (await OneAsync(buyer)).State);
        _shop.Google.Now(proof, one => one with { PurchaseId = null });
        await buyer.DeliverAsync(proof);
        Assert.Equal(MyPurchaseState.Held, (await OneAsync(buyer)).State);
        _shop.Google.Now(proof, one => one with { Product = "crystals_13" });
        await buyer.DeliverAsync(proof);
        Assert.Equal(MyPurchaseState.Given, (await OneAsync(buyer)).State);
    }

    /// <summary>Support gives it although it was started for something else. It arrived, so its start is not told as "not paid" beside it.</summary>
    [Fact]
    public async Task WhatSupportGaveStandsOnce()
    {
        using var buyer = await _shop.BuyerAsync();
        var id = await buyer.StartAsync("crystals_5");
        var proof = _shop.Google.Sell("crystals_5", id, _shop.Now, StoreState.Waits);
        await buyer.DeliverAsync(proof);
        _shop.Google.Now(proof, one => one with { State = StoreState.Paid, Product = "crystals_13" });
        await buyer.DeliverAsync(proof);
        Assert.Equal(MyPurchaseState.Held, (await OneAsync(buyer)).State);
        await using (var scope = _shop.Server.Services.CreateAsyncScope())
            await _shop.Server.Services.GetRequiredService<Game.Server.Data.ChangeHandler>().RunForJobAsync("Test.Support", DateOnly.FromDateTime(_shop.Now.UtcDateTime), buyer.Id,
                (change, request) => scope.ServiceProvider.GetRequiredService<PurchaseDesk>().BookAsync(change, null, request, _shop.Google.Of(proof), bySupport: true), default);
        Assert.Equal((MyPurchaseState.Given, 26L), (await OneAsync(buyer)) is var one ? (one.State, one.Crystals) : default);
    }

    /// <summary>Two were paid for one start: what still waits is told, also when the other one is held.</summary>
    [Fact]
    public async Task AnotherOneThatWaitsIsStillTold()
    {
        using var buyer = await _shop.BuyerAsync();
        var id = await buyer.StartAsync();
        var (waits, held) = (_shop.Google.Sell("crystals_13", id, _shop.Now, StoreState.Waits), _shop.Google.Sell("crystals_999", id, _shop.Now));
        await buyer.DeliverAsync(waits);
        await buyer.DeliverAsync(held);
        Assert.Equal([MyPurchaseState.Waiting, MyPurchaseState.Held], (await ReadAsync(buyer)).Purchases.Select(one => one.State).Order());
        // Both held: two purchases, two lines.
        _shop.Google.Now(waits, one => one with { State = StoreState.Paid, Product = "crystals_999" });
        await buyer.DeliverAsync(waits);
        Assert.Equal([MyPurchaseState.Held, MyPurchaseState.Held], (await ReadAsync(buyer)).Purchases.Select(one => one.State));
    }

    /// <summary>A part, all of it, and the refund taken back: at each moment what holds then.</summary>
    [Fact]
    public async Task ShowsARefund()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres, null, ("Purchases:LookEverySeconds", "3600"));
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        await buyer.DeliverAsync(proof);
        var other = await buyer.PayAsync("crystals_5", PurchaseStore.Apple);
        await buyer.DeliverAsync(other);

        foreach (var (share, refund, crystals) in new[] { (50_000, MyRefund.Part, 13L), (100_000, MyRefund.All, 26L), (0, MyRefund.None, 0L), (1, MyRefund.Part, 0L) })
        {
            shop.Now += TimeSpan.FromSeconds(1);
            // Heard of, but not settled: nobody can take the row while this holds it.
            await ExecuteAsync(shop.Server.Database, "CREATE FUNCTION stop() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RAISE EXCEPTION 'not now'; END $$; CREATE TRIGGER stop BEFORE UPDATE ON refunds FOR EACH ROW WHEN (NEW.done_turn <> OLD.done_turn) EXECUTE FUNCTION stop()");
            var before = await FindAsync(shop, buyer, PurchaseStore.Google);
            await Job(shop).SayAsync(StoreRefund.OfShare(shop.Google.Of(proof).Key, share, shop.Now), default);
            var told = await FindAsync(shop, buyer, PurchaseStore.Google);
            Assert.Equal((refund, true, before.RefundedCrystals), (told.Refund, told.RefundSettles, told.RefundedCrystals));
            await ExecuteAsync(shop.Server.Database, "DROP TRIGGER stop ON refunds; DROP FUNCTION stop()");

            await Data.Waits.UntilAsync(async () =>
            {
                shop.Now += TimeSpan.FromMinutes(5);
                await Job(shop).RunOnceAsync(default);
                return !(await FindAsync(shop, buyer, PurchaseStore.Google)).RefundSettles;
            }, "the refund");
            var settled = await FindAsync(shop, buyer, PurchaseStore.Google);
            Assert.Equal((MyPurchaseState.Given, 26L, refund, crystals), (settled.State, settled.Crystals, settled.Refund, settled.RefundedCrystals));
            Assert.Equal((MyRefund.None, false, 0L), (await FindAsync(shop, buyer, PurchaseStore.Apple)) is var untouched ? (untouched.Refund, untouched.RefundSettles, untouched.RefundedCrystals) : default);
        }
    }

    /// <summary>Google counts pieces.</summary>
    [Fact]
    public async Task CountsPieces()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = _shop.Google.Sell("crystals_5", null, _shop.Now, pieces: 3);
        await buyer.DeliverAsync(proof); // 5 more for the first
        foreach (var (left, refund, crystals) in new[] { (3, MyRefund.None, 0L), (2, MyRefund.Part, 6L), (0, MyRefund.All, 20L) })
        {
            _shop.Now += TimeSpan.FromSeconds(1);
            await Job(_shop).SayAsync(StoreRefund.OfPiecesLeft(_shop.Google.Of(proof).Key, left, _shop.Now), default);
            await SettledAsync();
            Assert.Equal((3, 20L, refund, crystals), (await OneAsync(buyer)) is var one ? (one.Pieces, one.Crystals, one.Refund, one.RefundedCrystals) : default);
        }
    }

    /// <summary>Many of them at one and the same moment: each comes once, whatever is bought while the player turns the pages.</summary>
    [Fact]
    public async Task PageByPage()
    {
        using var buyer = await _shop.BuyerAsync();
        var at = _shop.Now;
        for (var i = 0; i < 47; i++) await buyer.DeliverAsync(_shop.Google.Sell("crystals_5", null, i < 45 ? at : at.AddSeconds(-i), pieces: i + 1));
        await buyer.StartAsync(); // at the same moment too

        var (seen, pages) = (new List<MyPurchaseInfo>(), 0);
        MyPurchasesPlace? place = null;
        do
        {
            var page = await ReadAsync(buyer, place);
            Assert.InRange(page.Purchases.Length, 1, 20);
            seen.AddRange(page.Purchases);
            place = page.More;
            pages++;
            _shop.Now += TimeSpan.FromSeconds(1);
            await buyer.DeliverAsync(_shop.Google.Sell("crystals_5", null, _shop.Now, pieces: 100 + pages));
        }
        while (place != null);

        Assert.Equal((3, 48), (pages, seen.Count));
        Assert.Equal(Enumerable.Range(1, 47), seen.Where(one => one.State == MyPurchaseState.Given).Select(one => one.Pieces).Order());
        Assert.Equal(seen.Select(one => one.AtMs).OrderDescending(), seen.Select(one => one.AtMs));
    }

    /// <summary>Exactly one page leads nowhere on.</summary>
    [Fact]
    public async Task AFullPageIsTheEnd()
    {
        using var buyer = await _shop.BuyerAsync();
        for (var i = 0; i < 20; i++) await buyer.DeliverAsync(_shop.Google.Sell("crystals_5", null, _shop.Now.AddSeconds(-i)));
        Assert.Equal((20, null), (await ReadAsync(buyer)) is var page ? (page.Purchases.Length, page.More) : default);
    }

    [Theory]
    [InlineData(long.MaxValue, 0)]
    [InlineData(long.MinValue, 0)]
    [InlineData(-1, 0)]
    [InlineData(1, -1)]
    [InlineData(1, int.MaxValue)]
    public async Task AStrangePlaceIsRefused(long at, int skip)
    {
        using var buyer = await _shop.BuyerAsync();
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => ReadAsync(buyer, new() { AtMicroseconds = at, Skip = skip }));
    }

    /// <summary>Nobody sees those of another one, and nobody the number at the store: with Google's anybody could ask about the purchase.</summary>
    [Fact]
    public async Task OnlyMineAndNoSecret()
    {
        using var buyer = await _shop.BuyerAsync();
        using var other = await _shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        await buyer.DeliverAsync(proof);
        await SayAsync(proof, 50_000);
        await other.StartAsync("crystals_5");
        Assert.Equal("crystals_5", (await OneAsync(other)).Offer);
        var all = MessagePack.MessagePackSerializer.SerializeToJson(await ReadAsync(buyer), Game.Server.Hosting.Wire.Options);
        Assert.DoesNotContain(_shop.Google.Of(proof).Key.Key, all, StringComparison.Ordinal);
        Assert.DoesNotContain(_shop.Google.Of(proof).PurchaseId.ToString()!, all, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A tester pays nothing, and is told so.</summary>
    [Fact]
    public async Task ATestSaysSo()
    {
        await using var first = await PurchaseServer.OwnAsync(_postgres);
        using var tester = await first.BuyerAsync();
        await using var shop = await PurchaseServer.OwnAsync(_postgres, first.Server.Database, ("Purchases:Testers", tester.Id.ToString()));
        var phone = shop.Server.Connect(tester.Player.Account.Token);
        await tester.DeliverAsync(shop.Apple.Sell("crystals_5", null, shop.Now, sandbox: true), phone: phone);
        Assert.True(Assert.Single((await tester.On(phone).GetMyPurchases(new())).Purchases).IsTest);
    }

    private static async Task<MyPurchasesInfo> ReadAsync(Buyer buyer, MyPurchasesPlace? after = null) => await buyer.Purchases.GetMyPurchases(new() { After = after });

    private static async Task<MyPurchaseInfo> OneAsync(Buyer buyer) => Assert.Single((await ReadAsync(buyer)).Purchases);

    private static async Task<MyPurchaseInfo> FindAsync(PurchaseServer _, Buyer buyer, PurchaseStore store) => (await ReadAsync(buyer)).Purchases.Single(one => one.Store == store);

    private static RefundJob Job(PurchaseServer shop) => shop.Server.Services.GetRequiredService<RefundJob>();

    private async Task SayAsync(string proof, int share, bool settled = true)
    {
        _shop.Now += TimeSpan.FromSeconds(1);
        var store = proof.Contains("Apple", StringComparison.Ordinal) ? _shop.Apple : _shop.Google;
        await Job(_shop).SayAsync(StoreRefund.OfShare(store.Of(proof).Key, share, _shop.Now), default);
        if (settled) await SettledAsync();
    }

    private async Task SettledAsync()
    {
        await Job(_shop).RunOnceAsync(default);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(_shop.Server.Database,
            "SELECT count(*) FROM refunds JOIN purchase_payments USING (store, sandbox, key) WHERE turn > done_turn AND step = 1") == 0, "the refunds");
    }
}
