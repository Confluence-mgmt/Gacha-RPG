using Game.Contracts;
using Game.Server.Box;
using Game.Server.Refunds;
using Game.Server.StoreGoogle;
using Game.Server.Tests.Admin;
using Game.Server.Tests.Box;
using Game.Server.Tests.Packs;
using Game.Server.Tests.PurchaseDesks;
using Game.Server.Tests.Purchases;
using Game.Server.Tests.Configs;
using Game.Server.Tests.StoreGoogle;
using Game.Server.Tests.StoreNotices;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.DirectPulls;

/// <summary>Buy, use it, ask the money back, and again. All of it on servers of our own, with stand-ins for the stores.</summary>
[Collection(ServerTests.Name)]
public sealed class RefundLoopTests(PostgresFixture postgres)
{
    private static readonly string[] Everything = ["crystals_5", "crystals_300", "pull_1", "pull_11", "monthly_card", "starter_pack"];

    private static readonly TimeSpan Window = TimeSpan.FromDays(90);

    /// <summary>
    /// The attack of 28 December: a pull, its refund, packs until the debt is paid, their refund, and again. Four rounds gave 44 pulls, and all of
    /// the money went back. Now the third refund ends it, and the price of every pull that was made is still owed.
    /// </summary>
    [Fact]
    public async Task FourRoundsGiveNothing()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var first = shop.Now;
        var refunds = 0;
        for (var round = 0; round < 4 && await IsOpenAsync("pull_11"); round++)
        {
            await BackAsync(await buyer.BuyAsync("pull_11"));
            var packs = new List<string>();
            while ((await WalletAsync(buyer)).CrystalsOwed > 0 && await IsOpenAsync("crystals_56"))
            {
                packs.Add(await buyer.PayAsync("crystals_56"));
                await buyer.DeliverAsync(packs[^1]);
            }
            foreach (var pack in packs) await BackAsync(pack);
        }
        Assert.Equal((3, 22L, "0, 0, 100"), (refunds, await PullsAsync(buyer), await buyer.HasAsync())); // 50 for each eleven
        await PausedAsync(buyer, first.AddSeconds(1) + Window);
        Assert.Equal(0, await buyer.UsedAsync());

        // The debt is paid by whatever is earned, and that opens nothing.
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 120));
        Assert.Equal("0, 20, 0", await buyer.HasAsync());
        await PausedAsync(buyer, first.AddSeconds(1) + Window);
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));

        async Task<bool> IsOpenAsync(string offer) => (await buyer.OfferAsync(offer)).Refused == null;
        async Task BackAsync(string proof)
        {
            await shop.RefundAsync(proof, 100_000);
            refunds++;
        }
    }

    /// <summary>The same with packs alone: a larger one each time, so that something is left after the debt.</summary>
    [Fact]
    public async Task PacksAlone()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        long spent = 0;
        foreach (var pack in new[] { "crystals_27", "crystals_145", "crystals_300", "crystals_300" })
        {
            if ((await buyer.OfferAsync(pack)).Refused != null) break;
            var proof = await buyer.PayAsync(pack);
            await buyer.DeliverAsync(proof);
            var (paid, _) = await buyer.CrystalsAsync();
            await CrystalsOwedTests.TradeAsync(buyer.Player.Phone, take: paid);
            spent += paid;
            await shop.RefundAsync(proof, 100_000);
        }
        Assert.Equal($"0, 0, {spent}", await buyer.HasAsync());
        Assert.Equal(3, await shop.CountAsync("refunds"));
        await PausedAsync(buyer);
    }

    /// <summary>One refund, and a second one, change nothing. During a pause the rest of the game goes on, and it ends by itself to the moment.</summary>
    [Fact]
    public async Task TheFirstOnesChangeNothingAndAPauseEnds()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var begun = new List<DateTimeOffset>();
        for (var i = 0; i < 3; i++)
        {
            await OpenAsync(buyer);
            await shop.RefundAsync(await GotAsync(buyer, "crystals_5"), 100_000);
            begun.Add(shop.Now);
            shop.Now += TimeSpan.FromDays(10);
        }
        await PausedAsync(buyer, begun[0] + Window);

        // Earning, summoning with crystals and the own purchases are as always.
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 5));
        var page = await buyer.RequestAsync("pull_1");
        await buyer.Player.Phone.Service<ISummonService>().Pull(new() { RequestId = Guid.NewGuid(), BannerId = page.Banner, Version = page.BannerVersion, SeenPulls = page.SeenPulls });
        Assert.Equal(3, (await buyer.Purchases.GetMyPurchases(new())).Purchases.Length);

        shop.Now = begun[0] + Window - TimeSpan.FromSeconds(1);
        await PausedAsync(buyer, begun[0] + Window);
        shop.Now = begun[0] + Window;
        await OpenAsync(buyer);
        // Two still count, so the next one closes it again.
        await shop.RefundAsync(await GotAsync(buyer, "crystals_5"), 100_000);
        await PausedAsync(buyer, begun[1] + Window);
    }

    /// <summary>
    /// What we gave back ourselves does not count, and Google's list says so. Until it does, such a refund counts like every other one. Whatever else Google writes
    /// counts (ruling R109).
    /// </summary>
    [Fact]
    public async Task OnlyAskedRefundsCount()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        await RefundedAsync((1, 0), (1, 2), (1, 3), (1, 0));
        await ListAsync();
        await OpenAsync(buyer);
        // The notice alone does not say it: until the list does, it counts.
        await RefundedAsync((1, 0), (1, 2), (1, 3));
        await PausedAsync(buyer);
        await ListAsync();
        await OpenAsync(buyer);
        await RefundedAsync((0, 1), (2, 5));
        await ListAsync();
        await OpenAsync(buyer);
        await RefundedAsync((2, 7));
        await ListAsync();
        await PausedAsync(buyer);

        // Whether the refund stands is asked again each day. Nothing of that makes it younger or takes the word back.
        var (since, asked) = (await SinceAsync(), await AskedAsync());
        for (var day = 0; day < 3; day++)
        {
            shop.Now += TimeSpan.FromDays(1);
            await ListAsync();
        }
        Assert.Equal((since, asked), (await SinceAsync(), await AskedAsync()));

        async Task RefundedAsync(params (int Source, int Reason)[] all)
        {
            var made = new List<string>();
            foreach (var _ in all) made.Add(await shop.PayGoogleAsync(buyer, "crystals_5"));
            foreach (var token in made) Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(token, PurchaseStore.Google)).Outcome);
            await shop.Shop.AllToldAsync();
            foreach (var (token, (source, reason)) in made.Zip(all))
            {
                shop.Google.Refund(token, shop.Now, source: source, reason: reason);
                shop.Google.Tell(StandInGoogle.Voided(token, "GPA.1", 1, shop.Now));
            }
            await shop.Fetch.RunOnceAsync(default);
            await shop.SettleAsync();
        }
        async Task ListAsync()
        {
            shop.Now += TimeSpan.FromHours(7);
            await shop.CatchUp.RunOnceAsync(default);
            await shop.SettleAsync();
        }
        Task<string> SinceAsync() => ScalarAsync<string>(shop.Shop.Server.Database, "SELECT string_agg(back_since::text, ' ' ORDER BY id) FROM refunds");
        Task<string> AskedAsync() => ScalarAsync<string>(shop.Shop.Server.Database, "SELECT string_agg(asked::text, ' ' ORDER BY id) FROM refunds");
    }

    /// <summary>
    /// The second attack: six rounds of a pull and a large pack that pays its debt, of which Google writes down each refund as its own or as ours. That excuses
    /// nobody who gets the money back again and again.
    /// </summary>
    [Theory]
    [InlineData(2, 1)]
    [InlineData(2, 4)]
    [InlineData(2, 5)]
    [InlineData(1, 1)]
    public async Task NoOtherNameForARefundOpensTheLoop(int source, int reason)
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        for (var round = 0; round < 6; round++)
            foreach (var offer in new[] { "pull_11", "crystals_300" })
            {
                if ((await buyer.OfferAsync(offer)).Refused != null) continue;
                var token = await shop.PayGoogleAsync(buyer, offer);
                await buyer.DeliverAsync(token, PurchaseStore.Google);
                await shop.Shop.AllToldAsync();
                shop.Google.Refund(token, shop.Now, source: source, reason: reason);
                shop.Now += TimeSpan.FromHours(7);
                await shop.CatchUp.RunOnceAsync(default);
                await shop.SettleAsync();
            }
        Assert.Equal((22L, 3L), (await PullsAsync(buyer), await shop.Shop.CountAsync("refunds")));
        await PausedAsync(buyer);
    }

    /// <summary>Every pair of Google's two numbers, with one that is missing and one that is new. Only three excuse.</summary>
    [Fact]
    public void WhoGaveItBack()
    {
        foreach (var source in new int?[] { null, 0, 1, 2, 3 })
            foreach (var reason in Enumerable.Range(0, 10).Select(one => (int?)one).Prepend(null))
                Assert.True(GoogleStore.IsAsked(source, reason) == !(source == 1 && reason is (0 or 2 or 3)), $"source {source}, reason {reason}");
    }

    /// <summary>
    /// A thousandth of the money went back, and support or Google's list excused it. When all of it goes back later, that counts, from that day on. The same word
    /// again, or less, takes no excuse away.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AnExcuseIsOnlyForWhatWasBack(bool bySupport)
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var made = new List<string>();
        for (var i = 0; i < 3; i++) made.Add(await GotAsync(buyer, "crystals_5"));
        await AllAsync(100);
        await PausedAsync(buyer);
        if (bySupport) await buyer.SparedAsync();
        else foreach (var proof in made) await JobOf(shop).WhoAskedAsync(shop.Google.Of(proof).Key, false, default);
        foreach (var share in new[] { 100, 50 })
        {
            await AllAsync(share);
            await OpenAsync(buyer);
        }
        shop.Now += TimeSpan.FromDays(60);
        var from = shop.Now;
        await AllAsync(100_000);
        await PausedAsync(buyer, from.AddSeconds(1) + Window);

        async Task AllAsync(int share)
        {
            foreach (var proof in made) await shop.RefundAsync(proof, share);
        }
    }

    /// <summary>Of a purchase that went back in parts one part that was asked for is enough, in whatever order the parts are heard.</summary>
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(false, false, false)]
    public async Task PartsOfOnePurchase(bool first, bool second, bool counts)
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        for (var i = 0; i < 3; i++)
        {
            var proof = await GotAsync(buyer, "crystals_5");
            await shop.RefundAsync(proof, 30_000);
            foreach (var asked in new[] { first, second }) await JobOf(shop).WhoAskedAsync(shop.Google.Of(proof).Key, asked, default);
        }
        await (counts ? PausedAsync(buyer) : OpenAsync(buyer));
    }

    /// <summary>
    /// The same refund twice, a part and then more of it, an old word that comes late, one that is taken back, one of something that gave nothing, and tests
    /// without money: a purchase counts once, and only as long as money of it is back.
    /// </summary>
    [Fact]
    public async Task EachPurchaseCountsOnce()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var (one, two, three) = (await GotAsync(buyer, "crystals_5"), await GotAsync(buyer, "crystals_13", PurchaseStore.Apple), await GotAsync(buyer, "pull_1"));
        foreach (var share in new[] { 1, 50_000, 50_000, 100_000, 100_000 }) await shop.RefundAsync(one, share);
        await shop.RefundAsync(two, 100_000);
        await JobOf(shop).SayAsync(StoreRefund.OfShare(shop.Apple.Of(two).Key, 0, shop.Now.AddMinutes(-1)), default); // said before the refund, heard after it
        await OpenAsync(buyer);

        // Held, and the money goes back: nothing was given, so there is nothing to count. The same in the sandbox.
        await shop.RefundAsync(await HeldAsync(shop, buyer), 100_000);
        await ExecuteAsync(shop.Server.Database, "INSERT INTO purchase_testers (player_id) VALUES (@me)", ("me", buyer.Id));
        var test = shop.Google.Sell("crystals_5", await buyer.StartAsync("crystals_5"), shop.Now, sandbox: true);
        await buyer.DeliverAsync(test);
        await shop.RefundAsync(test, 100_000);
        // One that was refunded before the app brought it counts from its booking on, and pieces count like a share.
        await OpenAsync(buyer);

        await shop.RefundAsync(three, 100_000);
        await PausedAsync(buyer);
        await shop.RefundAsync(two, 0); // the store took it back
        await OpenAsync(buyer);
        var pieces = shop.Google.Sell("crystals_5", await buyer.StartAsync("crystals_5"), shop.Now, pieces: 3);
        await buyer.DeliverAsync(pieces);
        foreach (var (left, paused) in new[] { (3, false), (2, true), (3, false), (0, true) })
        {
            shop.Now += TimeSpan.FromSeconds(1);
            await JobOf(shop).SayAsync(StoreRefund.OfPiecesLeft(shop.Google.Of(pieces).Key, left, shop.Now), default);
            await shop.SettledAsync();
            await (paused ? PausedAsync(buyer) : OpenAsync(buyer));
        }
    }

    /// <summary>
    /// Many windows were opened before the first refund. What is paid during a pause arrives, for the money was taken, but a pull comes as its price, which pays
    /// the debt. What was paid before it is rolled, however late we hear of it.
    /// </summary>
    [Fact]
    public async Task StartsFromBeforeThePause()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var (inTime, late, pack) = (await buyer.StartAsync("pull_11"), await buyer.StartAsync("pull_11"), await buyer.StartAsync("crystals_5"));
        var paid = shop.Google.Sell("pull_11", inTime, shop.Now);
        var made = new List<string>();
        for (var i = 0; i < 3; i++) made.Add(await GotAsync(buyer, "crystals_5"));
        shop.Now += TimeSpan.FromSeconds(1);
        foreach (var proof in made) await shop.RefundAsync(proof, 100_000);
        await PausedAsync(buyer);

        var receipt = await buyer.DeliverAsync(shop.Google.Sell("pull_11", late, shop.Now)); // its window is still open
        Assert.Equal((PurchaseOutcome.Given, 50L, true), (receipt.Outcome, receipt.Crystals, receipt.Finish));
        Assert.Contains(await buyer.Player.Phone.MailAsync(), mail => mail.Reason == "DirectPulls.Late");
        Assert.Equal(0, await PullsAsync(buyer)); // so the counter is as it was shown, and only the pause can be the reason
        Assert.Equal(0, (await buyer.DeliverAsync(paid)).Crystals);
        Assert.Equal((11L, 5L), (await PullsAsync(buyer), (await buyer.DeliverAsync(shop.Google.Sell("crystals_5", pack, shop.Now))).Crystals));
    }

    /// <summary>An app of somebody's own asks our server for nothing and pays at the store. Google's money goes back, Apple's waits for the end of the pause or for support.</summary>
    [Fact]
    public async Task NoWayPastItWithoutAStart()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var browser = await shop.Server.LoggedInAsync();
        using var buyer = await shop.BuyerAsync();
        var used = await buyer.StartAsync("crystals_5");
        await buyer.DeliverAsync(shop.Google.Sell("crystals_5", used, shop.Now));
        for (var i = 0; i < 3; i++) await shop.RefundAsync(await GotAsync(buyer, "crystals_13"), 100_000);
        var before = await buyer.HasAsync();

        foreach (var id in new Guid?[] { null, used }) // a start is good for one
        {
            var back = await buyer.DeliverAsync(shop.Google.Sell("crystals_300", id, shop.Now));
            Assert.Equal((PurchaseOutcome.MoneyBack, false), (back.Outcome, back.Finish));
        }
        var (one, two) = (shop.Apple.Sell("crystals_5", null, shop.Now), shop.Apple.Sell("crystals_5", null, shop.Now));
        foreach (var proof in new[] { one, two }) Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(proof)).Outcome);
        Assert.Equal(before, await buyer.HasAsync());
        Assert.Contains("while buying is paused after several refunds", (await browser.GetAsync("/Purchases")).Text);
        Assert.DoesNotContain(shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("Paused", StringComparison.Ordinal)); // nobody has to do anything

        var id2 = await ScalarAsync<Guid>(shop.Server.Database, "SELECT id FROM purchase_payments WHERE key = @key", ("key", shop.Apple.Of(two).Key.Key));
        Assert.Contains("It was given, with 5 crystals", (await browser.PostAsync("/Purchases", "/Purchases?handler=give", ("purchase", id2.ToString()))).Text);
        shop.Now += Window;
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(one)).Outcome);
    }

    /// <summary>Several purchases side by side, refunded at one moment, each said by two servers: three count, and everything that was given is owed.</summary>
    [Fact]
    public async Task SideBySide()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Server.Database);
        using var buyer = await shop.BuyerAsync();
        using var other = await shop.BuyerAsync();
        var paid = await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(() => buyer.PayAsync("crystals_5"))));
        await Task.WhenAll(paid.Select(proof => Task.Run(() => buyer.DeliverAsync(proof))));
        await CrystalsOwedTests.TradeAsync(buyer.Player.Phone, take: 30);
        second.Now = shop.Now += TimeSpan.FromSeconds(1);
        await Task.WhenAll(paid.SelectMany(proof => new[] { shop, second }.Select(server => Task.Run(async () =>
        {
            await JobOf(server).SayAsync(StoreRefund.OfShare(shop.Google.Of(proof).Key, 100_000, shop.Now), default);
            await JobOf(server).RunOnceAsync(default);
        }))));
        await shop.SettledAsync();
        Assert.Equal("0, 0, 30", await buyer.HasAsync());
        await PausedAsync(buyer, shop.Now + Window);
        await OpenAsync(other); // it is about nobody else
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));
    }

    /// <summary>
    /// Refunds that were not the player's doing, at Apple, which never says so: support looks and lets them buy again. The debt stays, later refunds count, and an
    /// account that is gone is in no list.
    /// </summary>
    [Fact]
    public async Task SupportLetsThemBuyAgain()
    {
        await using var shop = await DeskServer.OwnAsync(postgres);
        using var browser = await shop.Server.LoggedInAsync();
        using var buyer = await shop.BuyerAsync();
        using var gone = await shop.BuyerAsync();
        foreach (var one in new[] { buyer, gone }) await PauseAsync(one);
        Assert.Contains(gone.Id.ToString(), await ListAsync());
        Assert.True((await gone.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        Assert.DoesNotContain(gone.Id.ToString(), await ListAsync());
        Assert.Contains(buyer.Id.ToString(), await ListAsync());

        var (owed, before) = (await buyer.HasAsync(), await shop.Server.LogEndAsync());
        Assert.Contains("They can buy again. What is owed stays owed.", (await SpareAsync(buyer.Id.ToString())).Text);
        Assert.Contains("No refund of this player counts now", (await SpareAsync(buyer.Id.ToString())).Text);
        foreach (var nobody in new[] { gone.Id.ToString(), Guid.NewGuid().ToString(), "" }) Assert.Equal(System.Net.HttpStatusCode.Conflict, (await SpareAsync(nobody)).Status);
        Assert.Equal(["purchase.spare true", "purchase.spare false nothing_counts", "purchase.spare false no_player", "purchase.spare false no_player", "purchase.spare false no_player"], await shop.Server.LogAsync(before));
        await OpenAsync(buyer);
        Assert.Equal(owed, await buyer.HasAsync());
        Assert.DoesNotContain(buyer.Id.ToString(), await ListAsync());
        await PauseAsync(buyer);

        async Task PauseAsync(Buyer one)
        {
            for (var i = 0; i < 3; i++)
            {
                await OpenAsync(one);
                await shop.RefundAsync(await GotAsync(one, "crystals_5", PurchaseStore.Apple), 100_000);
            }
            await PausedAsync(one);
        }
        async Task<string> ListAsync() => (await browser.GetAsync("/Purchases")).Text.Split("<h2>Buying is paused</h2>")[1].Split("<h2>")[0];
        Task<AdminAnswer> SpareAsync(string typed) => browser.PostAsync("/Purchases", "/Purchases?handler=spare", ("typed", typed));
    }

    /// <summary>A server from before 0050 writes no day for a refund. With the next look at it, each day, it counts.</summary>
    [Fact]
    public async Task HeardByAnOldServer()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var made = new List<string>();
        for (var i = 0; i < 3; i++) made.Add(await GotAsync(buyer, "crystals_5"));
        foreach (var proof in made) await shop.RefundAsync(proof, 100_000);
        await ExecuteAsync(shop.Server.Database, "UPDATE refunds SET back_since = NULL");
        await OpenAsync(buyer);
        foreach (var proof in made) await shop.RefundAsync(proof, 100_000);
        await PausedAsync(buyer);
    }

    /// <summary>What the migration makes of refunds that are there already.</summary>
    [Fact]
    public async Task RefundsFromBeforeTheMigration()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var (stands, back) = (await GotAsync(buyer, "crystals_5"), await GotAsync(buyer, "crystals_5"));
        await shop.RefundAsync(stands, 100_000);
        await shop.RefundAsync(back, 100_000);
        await shop.RefundAsync(back, 0);
        await ExecuteAsync(shop.Server.Database, "ALTER TABLE refunds DROP COLUMN back_since, DROP COLUMN asked, DROP COLUMN spared_at; ALTER TABLE purchase_payments DROP COLUMN closed_why");
        await ExecuteAsync(shop.Server.Database, await File.ReadAllTextAsync(Path.Combine(FeatureTests.ServerSource(), "Migrations", "0050_refund_pause.sql")));
        Assert.Equal((1L, 0L), (await shop.CountAsync("refunds WHERE share > 0 AND back_since = said_at"), await shop.CountAsync("refunds WHERE share = 0 AND back_since IS NOT NULL")));
    }

    private static async Task<string> GotAsync(Buyer buyer, string offer, PurchaseStore store = PurchaseStore.Google)
    {
        var proof = await buyer.PayAsync(offer, store);
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(proof)).Outcome);
        return proof;
    }

    private static async Task<string> HeldAsync(PurchaseServer shop, Buyer buyer)
    {
        var proof = shop.Google.Sell("crystals_5", Guid.NewGuid(), shop.Now);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(proof)).Outcome);
        return proof;
    }

    /// <summary>Nothing at all can be begun, and the page says so before the tap, with the day.</summary>
    private static async Task PausedAsync(Buyer buyer, DateTimeOffset? until = null)
    {
        var page = await buyer.Purchases.GetPurchases(new() { Store = PurchaseStore.Google });
        Assert.All(page.Offers, offer => Assert.Equal(PurchasesErrorCodes.Paused, offer.Refused));
        Assert.Equal(Everything.Order(StringComparer.Ordinal), page.Offers.Select(offer => offer.Id).Intersect(Everything).Order(StringComparer.Ordinal));
        Assert.True(page.PausedUntilMs > page.NowMs);
        if (until is { } day) Assert.Equal(day.ToUnixTimeMilliseconds(), page.PausedUntilMs);
        foreach (var store in new[] { PurchaseStore.Google, PurchaseStore.Apple })
            foreach (var offer in Everything)
                Assert.Equal(page.PausedUntilMs, (await buyer.RefusedAsync(PurchasesErrorCodes.Paused, () => buyer.StartAsync(offer, store))).PausedUntilMs);
    }

    private static async Task OpenAsync(Buyer buyer)
    {
        var page = await buyer.Purchases.GetPurchases(new() { Store = PurchaseStore.Google });
        Assert.Null(page.PausedUntilMs);
        Assert.All(page.Offers.Where(offer => Everything.Contains(offer.Id)), offer => Assert.NotEqual(PurchasesErrorCodes.Paused, offer.Refused));
        Assert.Null(page.Offers.Single(offer => offer.Id == "crystals_300").Refused);
        await buyer.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = await buyer.StartAsync("crystals_300"), Store = PurchaseStore.Google });
    }

    private static RefundJob JobOf(PurchaseServer shop) => shop.Server.Services.GetRequiredService<RefundJob>();

    private static async Task<Balances> WalletAsync(Buyer buyer) => await buyer.Player.Phone.Service<IWalletService>().GetWallet();

    private static Task<long> PullsAsync(Buyer buyer) => ScalarAsync<long>(buyer.Database, "SELECT count(*) FROM pulls WHERE player_id = @me", ("me", buyer.Id));
}
