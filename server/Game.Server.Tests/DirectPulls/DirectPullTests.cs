using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.DirectPulls;
using Game.Server.Privacy;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Game.Server.Summon;
using Game.Server.Tests.Box;
using Game.Server.Tests.Purchases;
using Game.Server.Tests.Summon;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.DirectPulls;

/// <summary>A pull that is paid with money: the same pull as one for crystals, once, on the banner that was shown, or its price.</summary>
[Collection(ServerTests.Name)]
public sealed class DirectPullTests : IClassFixture<PurchaseServer>
{
    private const string Banner = "ba_equipment_01"; // the only one that is open in /config: 5 crystals, 50 for 11
    private readonly PurchaseServer _shop;
    private readonly PostgresFixture _postgres;

    public DirectPullTests(PurchaseServer shop, PostgresFixture postgres)
    {
        (_shop, _postgres) = (shop, postgres);
        shop.Google.Before = null;
        var knobs = shop.Server.Knobs();
        knobs.Terms.Clear();
        knobs.Dice = null;
        shop.Now += TimeSpan.FromSeconds(1);
    }

    /// <summary>Two players with the same luck, one with crystals and one with money: everything about their pulls is the same.</summary>
    [Fact]
    public async Task SameRollerOnce()
    {
        using var crystals = await _shop.BuyerAsync();
        using var money = await _shop.BuyerAsync();
        await crystals.Player.Phone.GiveAsync(Gift.Goods("crystals", 500));
        foreach (var multi in new[] { false, true, true, true, true, false }) // 46 pulls: over the guarantee at 40
        {
            Lucky();
            var pulled = await crystals.Player.Phone.PullAsync(Banner, multi);
            Lucky();
            var receipt = await money.DeliverAsync(await money.PayAsync(multi ? "pull_11" : "pull_1"));
            Assert.Equivalent(new PurchaseReceipt { Outcome = PurchaseOutcome.Given, Offer = multi ? "pull_11" : "pull_1", Finish = true }, receipt, strict: true);
            var result = Assert.Single(await WaitingAsync(money));
            Assert.Equal((Banner, _shop.Now.ToUnixTimeMilliseconds()), (result.BannerId, result.AtMs));
            Assert.Equal(SummonContent.Show(pulled.Pulls), SummonContent.Show(result.Result.Pulls));
            Assert.Equal(SummonContent.Show(pulled.Counters), SummonContent.Show(result.Result.Counters));
            Assert.Equal(pulled.Received.Lines.Select(line => (line.As, line.Id, line.Count)), result.Result.Received.Lines.Select(line => (line.As, line.Id, line.Count)));
            Assert.Empty(await SeenAsync(money, result.PurchaseId));
        }

        const string Pulls = "SELECT string_agg(concat_ws(' ', id, place, banner, banner_version, kind, carry_group, since_best, featured_sure, pulls_before, result, tier, featured), ',' ORDER BY id) FROM pulls WHERE player_id = @me";
        Assert.Equal(await TextAsync(crystals, Pulls), await TextAsync(money, Pulls));
        foreach (var table in new[] { "summon_counters", "missions" })
            Assert.Equal((await crystals.Player.RowAsync(table)).Replace($"{crystals.Id}", "", StringComparison.Ordinal), (await money.Player.RowAsync(table)).Replace($"{money.Id}", "", StringComparison.Ordinal));
        Assert.Equal(await CountAsync(crystals, "missions"), await CountAsync(money, "missions"));
        Assert.NotEqual(0, await CountAsync(money, "missions")); // both forgotten would be equal too
        Assert.Equal((46L, (0L, 0L)), (await CountAsync(money, "equipment"), await money.CrystalsAsync()));
        Assert.Equal(2 * 199 + 4 * 1999, await money.UsedAsync());

        void Lucky()
        {
            var last = 0;
            _shop.Server.Knobs().Dice = below => (int)(last++ * 7919L % below);
        }
    }

    [Fact]
    public async Task TwiceShowsTheSame()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        await using var twin = await PurchaseServer.OwnAsync(_postgres, shop.Server.Database);
        using var buyer = await shop.BuyerAsync();
        using var second = twin.Server.Connect(buyer.Player.Account.Token);
        for (var run = 1; run <= 6; run++)
        {
            var proof = await buyer.PayAsync("pull_11");
            twin.Google.Knows(proof, shop.Google.Of(proof));
            var receipts = await Task.WhenAll(Enumerable.Range(0, 8).Select(i => buyer.DeliverAsync(proof, phone: i % 2 == 0 ? second : null)));
            Assert.All(receipts, one => Assert.Equal((PurchaseOutcome.Given, 0L, true), (one.Outcome, one.Crystals, one.Finish)));
            var result = Assert.Single(await WaitingAsync(buyer));
            Assert.Equal(11 * run, await CountAsync(buyer, "pulls"));

            // The same call again, and long after the request ids are forgotten: the same result, on every server.
            await ExecuteAsync(shop.Server.Database, "DELETE FROM requests");
            await buyer.DeliverAsync(proof);
            Same(result, Assert.Single(await WaitingAsync(buyer)));
            Same(result, Assert.Single((await second.Service<IDirectPullService>().GetDirectPulls()).Waiting));
            Assert.Equal((11L * run, 11L * run), (await CountAsync(buyer, "pulls"), await CountAsync(buyer, "equipment")));
            Assert.Empty(await SeenAsync(buyer, result.PurchaseId));
        }

        // The database would not let a second roll in either.
        var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(shop.Server.Database, "UPDATE direct_pulls SET rolled_at = now(), result = 'x' WHERE player_id = @me", ("me", buyer.Id)));
        Assert.Equal(PostgresErrorCodes.RestrictViolation, e.SqlState);
    }

    /// <summary>After each table that such a booking writes, the connection is gone. The list is what a good booking really changes.</summary>
    [Fact]
    public async Task CrashAnywhereRollsOnce()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        shop.Google.Before = (what, _) => what == "check" ? Task.CompletedTask : throw new InvalidOperationException("nobody is told here, so that nothing moves by itself");
        await ExecuteAsync(shop.Server.Database, "CREATE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_terminate_backend(pg_backend_pid()); PERFORM pg_sleep(1); RETURN NULL; END $$");
        using var buyer = await shop.BuyerAsync();
        var first = await buyer.PayAsync("pull_1");
        var before = await shop.TablesAsync();
        await buyer.DeliverAsync(first);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM purchase_closings WHERE tries = 1") == 1, "the first try to tell the store");
        var after = await shop.TablesAsync();
        var steps = before.Keys.Where(table => before[table] != after[table]).Order(StringComparer.Ordinal).ToArray();
        Assert.Superset(new HashSet<string> { "direct_pulls", "equipment", "pulls", "purchase_closings", "purchase_payments", "purchase_starts", "requests", "summon_counters" }, steps.ToHashSet());

        var pulls = 1L;
        foreach (var table in steps)
        {
            shop.Now += TimeSpan.FromDays(1); // so that the missions of the day move each time
            var proof = await buyer.PayAsync("pull_1");
            before = await shop.TablesAsync();
            await ExecuteAsync(shop.Server.Database, $"CREATE TRIGGER crash AFTER INSERT OR UPDATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION crash()");
            Assert.True(await Record.ExceptionAsync(() => buyer.DeliverAsync(proof)) is RpcException, $"{table} was not written this time");
            await ExecuteAsync(shop.Server.Database, $"DROP TRIGGER crash ON {table}");
            Assert.Equal(before, await shop.TablesAsync());

            Assert.Equal((PurchaseOutcome.Given, 0L), await buyer.DeliverAsync(proof) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
            pulls++;
            Assert.Equal((pulls, pulls, (int)pulls), (await CountAsync(buyer, "pulls"), await CountAsync(buyer, "equipment"), (await WaitingAsync(buyer)).Length));
        }
    }

    [Theory]
    [InlineData(AgeBand.OldTeen, "DE", null, PrivacyErrorCodes.NotForThisAccount)] // old enough to buy, not for what is random
    [InlineData(AgeBand.Adult, "BR", null, PrivacyErrorCodes.CountryClosed)]
    [InlineData(AgeBand.Adult, "DE", "BR", PrivacyErrorCodes.CountryClosed)] // the connection of this very call
    public async Task AsksTheGate(AgeBand band, string country, string? connection, string code)
    {
        using var buyer = await _shop.BuyerAsync(band, country);
        if (connection != null) buyer.Player.Lands = [connection];
        foreach (var offer in new[] { "pull_1", "pull_11" })
        {
            Assert.Equal(code, (await buyer.OfferAsync(offer)).Refused);
            await buyer.RefusedAsync(code, () => buyer.StartAsync(offer));
        }
        Assert.Equal((0L, 0L, 0L), (await CountAsync(buyer, "purchase_starts"), await CountAsync(buyer, "direct_pulls"), await buyer.UsedAsync()));
        Assert.Null((await buyer.OfferAsync("crystals_5")).Refused);
    }

    /// <summary>What a pull for crystals is refused for, a start is refused for too, and nothing is written.</summary>
    [Fact]
    public async Task OnlyWhatThePageSays()
    {
        using var buyer = await _shop.BuyerAsync();
        await RefusedAsync(SummonErrorCodes.BannerChanged, r => r.BannerVersion = "old");
        await RefusedAsync(SummonErrorCodes.CountersMoved, r => r.SeenPulls = 1);
        await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => StartAsync(r => r.Banner = ""));
        foreach (var banner in new[] { "nothing", "ba_limited_01" }) // closed in /config
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => StartAsync(r => r.Banner = banner));

        var seen = await buyer.RequestAsync("pull_1");
        _shop.Server.Knobs().Terms[Banner] = new(null, _shop.Now, null);
        await buyer.RefusedAsync(SummonErrorCodes.BannerClosed, async () => await buyer.Purchases.StartPurchase(seen));
        _shop.Server.Knobs().Terms.Clear();

        foreach (var (kind, name) in new[] { ("banner", Banner), ("feature", "Summon"), ("feature", "Purchases") })
            await SwitchedOffAsync(kind, name, async () =>
            {
                var e = await Assert.ThrowsAsync<RpcException>(() => StartAsync(_ => { }));
                Assert.Equal(SwitchesErrorCodes.Off, e.Status.Detail);
                Assert.NotNull(e.Trailers.GetValueBytes(SwitchedOff.Trailer)); // the text for the player
            });
        Assert.Equal((0L, 0L, 0L), (await CountAsync(buyer, "purchase_starts"), await CountAsync(buyer, "direct_pulls"), await buyer.UsedAsync()));

        async Task StartAsync(Action<StartPurchaseRequest> change)
        {
            var request = await buyer.RequestAsync("pull_1");
            change(request);
            await buyer.Purchases.StartPurchase(request);
        }

        async Task RefusedAsync(string code, Action<StartPurchaseRequest> change)
        {
            var now = await buyer.RefusedAsync(code, () => StartAsync(change));
            Assert.Null(now.Offers.Single(offer => offer.Id == "pull_1").Refused); // the money would be welcome
        }
    }

    [Theory]
    [InlineData("over", true)]
    [InlineData("other odds", true)]
    [InlineData("gone", true)]
    [InlineData("the guarantee was used", true)]
    [InlineData("switched off", true)]
    [InlineData("all summoning off", true)]
    [InlineData("the whole game off", true)]
    [InlineData("no start", true)]
    [InlineData("nothing", false)]
    [InlineData("paid in time, brought after the end", false)]
    [InlineData("ends later", false)] // R52: an end may move later, and that takes nothing from anybody
    [InlineData("costs more crystals", false)]
    public async Task LateMoneyNeverOtherOdds(string what, bool late)
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        var knobs = shop.Server.Knobs();
        knobs.Terms[Banner] = new(null, shop.Now.AddHours(1), null);
        using var buyer = await shop.BuyerAsync();
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 5));
        var proof = await buyer.PayAsync("pull_11");
        var pulls = 0;
        switch (what)
        {
            case "over":
                shop.Now += TimeSpan.FromHours(1); // the very moment of the end
                shop.Google.Now(proof, one => one with { PaidAt = shop.Now });
                break;
            case "paid in time, brought after the end":
                shop.Google.Now(proof, one => one with { PaidAt = shop.Now.AddMinutes(59) });
                shop.Now += TimeSpan.FromDays(2);
                break;
            case "other odds":
                GoLive(shop, banner => (banner["ratesBp"]!["star5"], banner["ratesBp"]!["star3"]) = (301, 7699));
                break;
            case "costs more crystals":
                Dearer(shop);
                break;
            case "gone":
                shop.Now += TimeSpan.FromHours(2);
                var files = Changed(banner => banner["closed"] = "it is over");
                var things = ConfigLoader.Parse(files, "equipment");
                foreach (var thing in things["equipment"]!) thing["unearnable"] ??= "its banner is over";
                GoLive(shop, files.With("equipment", things.ToString()));
                break;
            case "the guarantee was used":
                await buyer.Player.Phone.PullAsync(Banner);
                pulls = 1;
                break;
            case "ends later":
                knobs.Terms[Banner] = new(null, shop.Now.AddHours(9), null);
                shop.Now += TimeSpan.FromHours(3);
                shop.Google.Now(proof, one => one with { PaidAt = shop.Now });
                break;
            case "switched off" or "all summoning off" or "the whole game off":
                var (kind, name) = what switch { "switched off" => (SwitchKinds.Banner, Banner), "all summoning off" => (SwitchKinds.Feature, "Summon"), _ => (SwitchKinds.All, "") };
                await ExecuteAsync(shop.Server.Database, "INSERT INTO switches (kind, name, text) VALUES (@kind, @name, 'Back at 3')", ("kind", kind), ("name", name));
                break;
            case "no start":
                shop.Google.Now(proof, one => one with { PurchaseId = null });
                break;
        }

        for (var i = 0; i < 2; i++)
        {
            var receipt = await buyer.DeliverAsync(proof);
            Assert.Equal((PurchaseOutcome.Given, late ? 50L : 0L, true), (receipt.Outcome, receipt.Crystals, receipt.Finish));
            Assert.Equal((late ? 50 : 0, pulls == 1 ? 0 : 5), await buyer.CrystalsAsync()); // bought ones
            Assert.Equal(late ? pulls : 11, await CountAsync(buyer, "pulls"));
            Assert.Equal(late ? 0 : 1, (await WaitingAsync(buyer)).Length);
            var mail = await buyer.Player.Phone.MailAsync();
            Assert.Equal(late ? ["DirectPulls.Late: crystals 50"] : [], mail.Select(one => $"{one.Reason}: {string.Join(", ", one.Facts.Select(fact => $"{fact.Name} {fact.Count}"))}"));
        }
        Assert.Equal(1, await CountAsync(buyer, "purchase_payments"));
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));
    }

    /// <summary>The clock of the store is behind ours, so the payment seems older than its start, and older than the banner. Nobody can have paid before he was shown it.</summary>
    [Fact]
    public async Task APaymentBeforeItsStartIsOneAtItsStart()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        shop.Server.Knobs().Terms[Banner] = new(shop.Now, null, null); // it opens at this moment
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync("pull_1");
        shop.Google.Now(proof, one => one with { PaidAt = shop.Now.AddMinutes(-3) });
        Assert.Equal(0, (await buyer.DeliverAsync(proof)).Crystals);
        Assert.Equal((1L, 1), (await CountAsync(buyer, "pulls"), (await WaitingAsync(buyer)).Length));
    }

    /// <summary>The two offers change places while somebody pays. What was bought is 11 pulls for 50 crystals, and stays so.</summary>
    [Fact]
    public async Task TheOfferSellsSomethingElseByNow()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync("pull_11");
        GoLive(shop, Changed(_ => { }, offer =>
        {
            var many = (string?)offer["id"] == "pull_1";
            (offer["pull"]!["count"], offer["pull"]!["worthCrystals"], offer["usCents"]) = many ? (11, 50, 1999) : (1, 5, 199);
        }));
        Assert.Equal(0, (await buyer.DeliverAsync(proof)).Crystals);
        Assert.Equal((11L, 11), (await CountAsync(buyer, "pulls"), Assert.Single(await WaitingAsync(buyer)).Result.Pulls.Length));
        await RefundAsync(shop, proof, 100_000);
        Assert.Equal("0, 0, 50", await HasAsync(buyer));
    }

    /// <summary>
    /// A config whose banners do not go live, because they take back an end. Its offers do, and they are not those on the page that players
    /// see, whatever they are called. So nobody can begin to pay for them.
    /// </summary>
    [Theory]
    [InlineData("another name")]
    [InlineData("another price")]
    [InlineData("they changed places")]
    [InlineData("ten and not eleven")]
    [InlineData("another worth")]
    public async Task OnlyWhatThePageSells(string what)
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        GoLive(shop, banner => banner["endsAt"] = $"{shop.Now.AddDays(20):yyyy-MM-dd}T04:00:00Z");
        var seen = await buyer.RequestAsync("pull_11");
        var files = Changed(banner => banner["endsAt"] = $"{shop.Now.AddDays(10):yyyy-MM-dd}T04:00:00Z", offer =>
        {
            var (many, pull) = ((string?)offer["id"] == "pull_11", offer["pull"]!);
            if (what == "another name") offer["id"] = $"{offer["id"]}_new";
            if (what == "another price" && many) offer["usCents"] = 1899;
            if (what == "they changed places") (pull["count"], pull["worthCrystals"], offer["usCents"]) = many ? (1, 5, 199) : (11, 50, 1999);
            if (what == "ten and not eleven" && many) pull["count"] = 10;
            if (what == "ten and not eleven" && !many) offer["usCents"] = 299; // else ten would be dearer than ten single ones, which no config may have
            if (what == "another worth" && many) pull["worthCrystals"] = 49;
        });
        var banners = files.Text("banners")!;
        if (what == "ten and not eleven") banners = banners.Replace("\"multiCount\": 11", "\"multiCount\": 10", StringComparison.Ordinal);
        if (what == "another worth") banners = banners.Replace("\"crystalsMulti\": 50", "\"crystalsMulti\": 49", StringComparison.Ordinal);
        GoLive(shop, files.With("banners", banners));
        Assert.Equal(seen.BannerVersion, (await buyer.RequestAsync("pull_11")).BannerVersion);
        if (what == "another name") seen.Offer = "pull_11_new";
        await buyer.RefusedAsync(PurchasesErrorCodes.NotForSale, async () => await buyer.Purchases.StartPurchase(seen));
        Assert.Equal((0L, 0L), (await CountAsync(buyer, "purchase_starts"), await buyer.UsedAsync()));
    }

    /// <summary>The new banners do not go live. An offer that is the same as on the page is still sold, by its page of before.</summary>
    [Fact]
    public async Task WhatStayedTheSameIsStillSold()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        GoLive(shop, banner => banner["endsAt"] = $"{shop.Now.AddDays(20):yyyy-MM-dd}T04:00:00Z");
        var seen = await buyer.RequestAsync("pull_11");
        GoLive(shop, Changed(banner => banner["endsAt"] = $"{shop.Now.AddDays(10):yyyy-MM-dd}T04:00:00Z", offer => { if ((string?)offer["id"] == "pull_1") offer["usCents"] = 299; }));
        var started = await buyer.Purchases.StartPurchase(seen);
        Assert.Equal(0, (await buyer.DeliverAsync(shop.Google.Sell("pull_11", started.PurchaseId, shop.Now))).Crystals);
        Assert.Equal(11, await CountAsync(buyer, "pulls"));
        await buyer.RefusedAsync(PurchasesErrorCodes.NotForSale, () => buyer.StartAsync("pull_1"));
    }

    /// <summary>A hero joins the banner between the question and the note of the start. What is kept must be what the player was shown, so the start is refused.</summary>
    [Fact]
    public async Task TheBannerChangesInTheMiddleOfAStart()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        var seen = await buyer.RequestAsync("pull_1");
        seen.BannerVersion = "the one of a moment ago";
        await using var scope = shop.Server.Services.CreateAsyncScope();
        var offer = scope.ServiceProvider.GetRequiredService<GameConfig>().Tables.MoneyOfferTable.FindById("pull_1");
        var goods = scope.ServiceProvider.GetServices<IOfferGoods>().Single(one => one.Kind == OfferKind.DirectPull);
        var e = await Assert.ThrowsAsync<Game.Server.Hosting.RefusedException>(() => shop.Server.Services.GetRequiredService<ChangeHandler>().RunForJobAsync(
            "Test.Started", DateOnly.FromDateTime(shop.Now.UtcDateTime), buyer.Id, async (change, _) =>
            {
                await goods.StartedAsync(change, seen, Guid.NewGuid(), offer);
                return true;
            }, default));
        Assert.Equal(SummonErrorCodes.BannerChanged, e.Message);
        Assert.Equal(0, await CountAsync(buyer, "direct_pulls"));
    }

    /// <summary>Whatever became of a start: money that was paid for it is booked. If its pulls cannot be rolled there, their price comes.</summary>
    [Fact]
    public async Task AStartThatFitsNoMoreGivesItsPrice()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync("pull_11");
        await ExecuteAsync(shop.Server.Database, "ALTER TABLE direct_pulls DISABLE TRIGGER only_forward; UPDATE direct_pulls SET pulls = 10; ALTER TABLE direct_pulls ENABLE ALWAYS TRIGGER only_forward");
        for (var i = 0; i < 2; i++) Assert.Equal((PurchaseOutcome.Given, 50L, true), await buyer.DeliverAsync(proof) is var receipt ? (receipt.Outcome, receipt.Crystals, receipt.Finish) : default);
        Assert.Equal(((50, 0), 0L), (await buyer.CrystalsAsync(), await CountAsync(buyer, "pulls")));
        Assert.Equal("DirectPulls.Late", Assert.Single(await buyer.Player.Phone.MailAsync()).Reason);
    }

    /// <summary>What decides whether it is still the banner that was shown: every chance and the counter, not the times and the prices.</summary>
    [Fact]
    public void TheOddsAreTheChancesAndTheCounter()
    {
        var shown = Book(_ => { });
        var odds = DirectOffers.OddsOf(shown);
        Assert.NotEqual(odds, DirectOffers.OddsOf(shown with { Row = shown.Row with { Kind = BannerKind.Standard } }));
        Assert.NotEqual(odds, DirectOffers.OddsOf(shown with { Row = shown.Row with { CarryGroup = "another" } }));
        Assert.NotEqual(odds, DirectOffers.OddsOf(Book(banner => banner["multiCount"] = 10)));
        Assert.NotEqual(odds, DirectOffers.OddsOf(Book(banner => banner["hardAt"] = 41)));
        Assert.Equal(odds, DirectOffers.OddsOf(Book(banner => (banner["crystalsSingle"], banner["endsAt"]) = (6, "2999-01-01T04:00:00Z"))));
    }

    /// <summary>The code that writes the result finds it by itself, before the database has to.</summary>
    [Fact]
    public async Task ASecondResultIsRefused()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await buyer.PayAsync("pull_1");
        await buyer.DeliverAsync(proof);
        var before = Assert.Single(await WaitingAsync(buyer));
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => _shop.Server.Services.GetRequiredService<ChangeHandler>().RunForJobAsync(
            "Test.Again", DateOnly.FromDateTime(_shop.Now.UtcDateTime), buyer.Id, async (change, request) =>
            {
                await DirectPullRows.RolledAsync(change, request, before.PurchaseId, new(), _shop.Now);
                return true;
            }, default));
        Assert.Contains("rolled before", e.Message, StringComparison.Ordinal);
        Same(before, Assert.Single(await WaitingAsync(buyer)));
    }

    /// <summary>T-144: one hero, 90 pulls at the most. His line is rolled for money like for crystals, and only he ends the count.</summary>
    [Fact]
    public async Task TheHeroOfABanner()
    {
        await using var shop = await HeroShopAsync("2999-01-01T04:00:00Z");
        using var buyer = await shop.BuyerAsync();
        var page = (await buyer.Player.Phone.PageAsync(HeroSamples.Id)).Info;
        Assert.Equal((90L, (89 * 199L) + 1999), (page.Direct!.WorstCasePulls, page.Direct.WorstCaseCents));
        await ExecuteAsync(shop.Server.Database, "INSERT INTO summon_counters VALUES (@me, 0, 'limited_units', 88, true, 88)", ("me", buyer.Id));
        shop.Server.Knobs().Dice = SummonSamples.Unlucky;
        await BuyAsync(shop, buyer, HeroSamples.Id, _ => { });
        await BuyAsync(shop, buyer, HeroSamples.Id, _ => { });
        var results = (await WaitingAsync(buyer)).Select(one => $"{SummonContent.Show(one.Result.Pulls)}, {SummonContent.Show(one.Result.Counters)}").ToArray();
        Assert.Equal("since 89, sure True, pulls 89", results[0][(results[0].IndexOf(',', StringComparison.Ordinal) + 2)..]);
        Assert.Equal($"{HeroSamples.Hero} Star5!, since 0, sure False, pulls 90", results[1]);
    }

    /// <summary>T-144: a hero joins the standard banner on a day, without a new config. When the money was paid decides which one it is.</summary>
    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task AHeroJoinsWhileSomebodyPays(int seconds, bool late)
    {
        await using var shop = await HeroShopAsync($"{_shop.Now.AddDays(300):yyyy-MM-dd}T04:00:00Z");
        var day = Moment.Read($"{_shop.Now.AddDays(300):yyyy-MM-dd}T04:00:00Z");
        shop.Now = day.AddMinutes(-10);
        using var buyer = await shop.BuyerAsync();
        var seen = (await buyer.Player.Phone.PageAsync("std_a")).Info.Version;
        // The luckiest numbers: the best tier, and of it the hero, if he were there.
        shop.Server.Knobs().Dice = SummonSamples.InTurn(0, 0, 0);
        var receipt = await BuyAsync(shop, buyer, "std_a", proof =>
        {
            shop.Google.Now(proof, one => one with { PaidAt = day.AddSeconds(seconds) });
            shop.Now = day.AddDays(2);
        });
        Assert.NotEqual(seen, (await buyer.Player.Phone.PageAsync("std_a")).Info.Version);
        Assert.Equal(late ? 5 : 0, receipt.Crystals);
        if (late) Assert.Equal(0, await CountAsync(buyer, "pulls"));
        else Assert.Equal($"u5 {seen}", await TextAsync(buyer, "SELECT result || ' ' || banner_version FROM pulls WHERE player_id = @me"));
    }

    /// <summary>The limited banner of T-144 and a standard one, both open, with the two offers of /config.</summary>
    private async Task<PurchaseServer> HeroShopAsync(string standardFrom)
    {
        var files = HeroSamples.Files(standardFrom);
        var (banners, money) = (ConfigLoader.Parse(files, "banners"), ConfigLoader.Parse(TestConfig.Shipped, "money"));
        banners["banners"] = new JArray(banners["banners"]!.Where(row => (string?)row["id"] is HeroSamples.Id or "std_a")); // the others have other prices
        var standard = banners["banners"]!.Single(row => (string?)row["id"] == "std_a");
        (standard["crystalsSingle"], standard["crystalsMulti"]) = (5, 50);
        money["offers"] = new JArray(money["offers"]!.Where(offer => (string?)offer["kind"] == "direct_pull"));
        var shop = await PurchaseServer.OwnAsync(_postgres, null, SummonContent.Setting(files.With("banners", banners.ToString()).With("money", money.ToString())));
        shop.Server.Knobs().Terms[HeroSamples.Id] = new(null, null, null);
        return shop;
    }

    /// <param name="paid">What happens between the payment and the news of it.</param>
    private static async Task<PurchaseReceipt> BuyAsync(PurchaseServer shop, Buyer buyer, string banner, Action<string> paid)
    {
        var started = await buyer.Purchases.StartPurchase(await buyer.RequestAsync("pull_1", banner: banner));
        var proof = shop.Google.Sell("pull_1", started.PurchaseId, shop.Now);
        paid(proof);
        shop.Now += TimeSpan.FromSeconds(1);
        return await buyer.DeliverAsync(proof);
    }

    /// <summary>The page was for one multi pull. Nobody was shown a second one, so it comes as its price.</summary>
    [Fact]
    public async Task OfSeveralPiecesOneIsRolled()
    {
        using var buyer = await _shop.BuyerAsync();
        var id = await buyer.StartAsync("pull_1");
        var proof = _shop.Google.Sell("pull_1", id, _shop.Now, pieces: 3);
        Assert.Equal(10, (await buyer.DeliverAsync(proof)).Crystals);
        Assert.Equal(((10, 0), 1L, 1), (await buyer.CrystalsAsync(), await CountAsync(buyer, "pulls"), (await WaitingAsync(buyer)).Length));
        await RefundAsync(_shop, proof, 100_000);
        Assert.Equal("0, 0, 5", await HasAsync(buyer));
    }

    /// <summary>It is booked by somebody else's phone while the app of the buyer is closed, as a notice of the store will do it (T-109).</summary>
    [Fact]
    public async Task ResultWaits()
    {
        using var buyer = await _shop.BuyerAsync();
        using var other = await _shop.BuyerAsync();
        var (one, eleven) = (await buyer.PayAsync("pull_1"), "");
        Assert.Equal(PurchaseOutcome.OtherAccount, (await other.DeliverAsync(one)).Outcome);
        _shop.Now += TimeSpan.FromMinutes(1);
        eleven = await buyer.PayAsync("pull_11");
        Assert.Equal(PurchaseOutcome.OtherAccount, (await other.DeliverAsync(eleven)).Outcome);
        Assert.Empty(await WaitingAsync(other));

        _shop.Now += TimeSpan.FromDays(30);
        using var phone = buyer.SecondPhone(); // the next start of the app
        var waiting = (await phone.Service<IDirectPullService>().GetDirectPulls()).Waiting;
        Assert.Equal([(_shop.Google.Of(one).PurchaseId!.Value, 1), (_shop.Google.Of(eleven).PurchaseId!.Value, 11)], waiting.Select(result => (result.PurchaseId, result.Result.Pulls.Length)));

        // Seen once, and again, and never by somebody else or for something that was not rolled.
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => SeenAsync(other, waiting[0].PurchaseId));
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => SeenAsync(buyer, Guid.NewGuid()));
        var open = await buyer.StartAsync("pull_1");
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => SeenAsync(buyer, open));
        for (var i = 0; i < 2; i++) Same(waiting[1], Assert.Single(await SeenAsync(buyer, waiting[0].PurchaseId)));
        Assert.Empty(await SeenAsync(buyer, waiting[1].PurchaseId));
        Assert.Empty(await WaitingAsync(buyer));
    }

    [Fact]
    public async Task RefundOwesThePrice()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync("pull_11");
        await buyer.DeliverAsync(proof);
        var things = await buyer.Player.RowAsync("equipment");

        // What it cost when it was bought, whatever it costs by now.
        Dearer(shop);
        await RefundAsync(shop, proof, 50_000);
        Assert.Equal("0, 0, 25", await HasAsync(buyer));
        await RefundAsync(shop, proof, 100_000);
        Assert.Equal("0, 0, 50", await HasAsync(buyer));
        Assert.Equal((things, 11L, 1, 0L), (await buyer.Player.RowAsync("equipment"), await CountAsync(buyer, "pulls"), (await WaitingAsync(buyer)).Length, await buyer.UsedAsync()));
        await RefundAsync(shop, proof, 0);
        Assert.Equal("0, 0, 0", await HasAsync(buyer));

        // One that came as crystals gives those back, and owes nothing.
        var late = shop.Google.Sell("pull_1", null, shop.Now);
        await buyer.DeliverAsync(late);
        Assert.Equal("6, 0, 0", await HasAsync(buyer));
        await RefundAsync(shop, late, 100_000);
        Assert.Equal("0, 0, 0", await HasAsync(buyer));
    }

    /// <summary>
    /// Buy one, ask the money back, and again: each would be a pull for nothing, because a debt takes only crystals. Whoever still owes the price of
    /// a refunded pull begins no other one. The page says so before the tap, everything else can be bought, and what pays the debt opens it again.
    /// </summary>
    [Fact]
    public async Task OwedAndAgain()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync("pull_1");
        await buyer.DeliverAsync(proof);
        var soon = await buyer.StartAsync("pull_1"); // before anybody asked the money back
        await RefundAsync(shop, proof, 100_000);
        Assert.Equal("0, 0, 5", await HasAsync(buyer));
        await ClosedAsync();
        Assert.Null((await buyer.OfferAsync("crystals_5")).Refused);
        Assert.Null((await buyer.OfferAsync("monthly_card")).Refused);

        // The window was open: whoever was let in before and pays in time gets the pull.
        Assert.Equal(0, (await buyer.DeliverAsync(shop.Google.Sell("pull_1", soon, shop.Now))).Crystals);
        Assert.Equal((2L, "0, 0, 5"), (await CountAsync(buyer, "pulls"), await HasAsync(buyer)));

        // The price of that pull in crystals pays it.
        var late = shop.Google.Sell("pull_11", null, shop.Now);
        Assert.Equal(50, (await buyer.DeliverAsync(late)).Crystals);
        Assert.Equal((2L, "45, 0, 0"), (await CountAsync(buyer, "pulls"), await HasAsync(buyer)));

        // Paid: open again. And that one back too brings no pull, only the debt.
        await OpenAsync();
        await RefundAsync(shop, late, 100_000);
        Assert.Equal("0, 0, 5", await HasAsync(buyer));
        await OpenAsync(); // it came as crystals and was no pull
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));

        async Task ClosedAsync()
        {
            foreach (var offer in new[] { "pull_1", "pull_11" })
            {
                Assert.Equal(PurchasesErrorCodes.OwesPull, (await buyer.OfferAsync(offer)).Refused);
                await buyer.RefusedAsync(PurchasesErrorCodes.OwesPull, () => buyer.StartAsync(offer));
            }
        }
        async Task OpenAsync() => Assert.Null((await buyer.OfferAsync("pull_1")).Refused);
    }

    /// <summary>
    /// A store of starts from before the debt is no way round: after the hour in which its window may be open, the price comes, and pays the debt. A
    /// parent who says yes later than that is in time, and whoever owes nothing gets the pull however late the money is.
    /// </summary>
    [Theory]
    [InlineData(59, false, true, true)]
    [InlineData(60, false, true, false)]
    [InlineData(60, false, false, true)]
    [InlineData(71 * 60, true, true, true)]
    [InlineData(72 * 60, true, true, false)]
    public async Task AStartThatWasKept(int minutes, bool waits, bool owes, bool rolled)
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        var first = await buyer.PayAsync("pull_1");
        await buyer.DeliverAsync(first);
        var kept = shop.Google.Sell("pull_11", await buyer.StartAsync("pull_11"), shop.Now, waits ? StoreState.Waits : StoreState.Paid);
        var begun = shop.Now;
        if (waits) await buyer.DeliverAsync(kept);
        if (owes) await RefundAsync(shop, first, 100_000);
        shop.Now = begun.AddMinutes(minutes);
        shop.Google.Now(kept, one => one with { State = StoreState.Paid, PaidAt = shop.Now });
        Assert.Equal((PurchaseOutcome.Given, rolled ? 0L : 50L, true), await buyer.DeliverAsync(kept) is var receipt ? (receipt.Outcome, receipt.Crystals, receipt.Finish) : default);
        Assert.Equal((rolled ? 12L : 1L, rolled ? owes ? "0, 0, 5" : "0, 0, 0" : "45, 0, 0"), (await CountAsync(buyer, "pulls"), await HasAsync(buyer)));
        Assert.Equal(rolled ? 0 : 1, (await buyer.Player.Phone.MailAsync()).Count(mail => mail.Reason == "DirectPulls.Late"));
    }

    /// <summary>A pull that came as its price in crystals: exactly these go back, what was spent of them is owed, and it is no pull that closes the others.</summary>
    [Fact]
    public async Task ARefundOfThePriceInCrystals()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        var kept = shop.Google.Sell("pull_11", await buyer.StartAsync("pull_11"), shop.Now);
        await buyer.DeliverAsync(await buyer.PayAsync("pull_1")); // so the counter is another one than on the page
        Assert.Equal(50, (await buyer.DeliverAsync(kept)).Crystals);
        await CrystalsOwedTests.TradeAsync(buyer.Player.Phone, take: 20);
        await RefundAsync(shop, kept, 50_000);
        Assert.Equal("5, 0, 0", await HasAsync(buyer));
        await RefundAsync(shop, kept, 100_000);
        Assert.Equal(("0, 0, 20", 1L), (await HasAsync(buyer), await CountAsync(buyer, "pulls")));
        Assert.Null((await buyer.OfferAsync("pull_1")).Refused);
        await RefundAsync(shop, kept, 0);
        Assert.Equal("30, 0, 0", await HasAsync(buyer));
    }

    /// <summary>Nobody is held up who owes nothing for a pull: with a debt from a pack, with one that was paid since, after a refund that was taken back, or when the crystals were there.</summary>
    [Fact]
    public async Task OnlyWhoOwesAPullIsHeldUp()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        var pack = await buyer.PayAsync("crystals_5");
        await buyer.DeliverAsync(pack);
        await CrystalsOwedTests.TradeAsync(buyer.Player.Phone, take: 10);
        await RefundAsync(shop, pack, 100_000);
        Assert.Equal(("0, 0, 10", null), (await HasAsync(buyer), await RefusedAsync()));

        // The debt of a pack and that of a pull are one number. A part of it paid is not enough, and all of it is.
        var pull = await buyer.PayAsync("pull_1");
        await buyer.DeliverAsync(pull);
        await RefundAsync(shop, pull, 100_000);
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 14));
        Assert.Equal(("0, 0, 1", PurchasesErrorCodes.OwesPull), (await HasAsync(buyer), await RefusedAsync()));
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 1));
        Assert.Equal(("0, 0, 0", null), (await HasAsync(buyer), await RefusedAsync()));

        // Years later a pack goes back: that has nothing to do with the pull of then.
        shop.Now += TimeSpan.FromDays(2 * 365);
        var other = await buyer.PayAsync("crystals_13");
        await buyer.DeliverAsync(other);
        await CrystalsOwedTests.TradeAsync(buyer.Player.Phone, take: 26);
        await RefundAsync(shop, other, 100_000);
        Assert.Equal(("0, 0, 26", null), (await HasAsync(buyer), await RefusedAsync()));

        // Taken back by the store: the pull is paid for again, and its debt is gone.
        var again = await buyer.PayAsync("pull_1");
        await buyer.DeliverAsync(again);
        await RefundAsync(shop, again, 100_000);
        Assert.Equal(("0, 0, 31", PurchasesErrorCodes.OwesPull), (await HasAsync(buyer), await RefusedAsync()));
        await RefundAsync(shop, again, 0);
        Assert.Equal(("0, 0, 26", null), (await HasAsync(buyer), await RefusedAsync()));

        // Whoever had the crystals has given them back, and owes nothing.
        using var rich = await shop.BuyerAsync();
        await rich.Player.Phone.GiveAsync(Gift.Goods("crystals", 5));
        var one = await rich.PayAsync("pull_1");
        await rich.DeliverAsync(one);
        await RefundAsync(shop, one, 100_000);
        Assert.Equal(("0, 0, 0", null), (await HasAsync(rich), (await rich.OfferAsync("pull_1")).Refused));

        async Task<string?> RefusedAsync() => (await buyer.OfferAsync("pull_1")).Refused;
    }

    [Fact]
    public async Task WorstCaseInMoney()
    {
        using var buyer = await _shop.BuyerAsync();
        var summon = buyer.Player.Phone.Service<ISummonService>();
        var page = (await summon.GetBanner(new() { BannerId = Banner })).Info;
        // The best tier comes on pull 40 at the latest and is the featured one every second time at the latest: 80. The dearest way there: 79 single ones, and 11 for the last.
        var said = new DirectPullInfo
        {
            Offers = [new() { Id = "pull_1", Pulls = 1, UsCents = 199 }, new() { Id = "pull_11", Pulls = 11, UsCents = 1999 }],
            WorstCasePulls = 80,
            WorstCaseCents = (79 * 199) + 1999,
        };
        Assert.Equal(80, page.FeaturedWithin);
        Assert.Equivalent(said, page.Direct, strict: true);
        Assert.Equivalent(said, Assert.Single((await summon.GetBanners()).Banners).Direct, strict: true);

        // Of each kind of banner: without a featured one the best tier counts, without a guarantee there is no worst case, and what costs other
        // crystals than the offer is worth is not sold directly.
        Assert.Equal((40, (39 * 199) + 1999), Worst(b => { b["featured"] = null; b["featuredShareBp"] = 0; }));
        Assert.Equal((0, 0), Worst(b => { b.Remove("hardAt"); b["softFrom"] = b["softStepBp"] = 0; }));
        Assert.Null(Direct(b => (b["crystalsSingle"], b["crystalsMulti"]) = (6, 60)));
        Assert.Null(Direct(_ => { }, offer => offer["closed"] = "no longer"));
        // Where 11 at once are no cheaper for each, seven times 11 and then 11 more are dearer than single ones: 77 of 79, two singles, 11.
        Assert.Equal((7 * 2199) + (2 * 199) + 2199, Direct(_ => { }, offer => { if ((string?)offer["id"] == "pull_11") offer["usCents"] = 2199; })!.WorstCaseCents);
        Assert.NotEqual(Book(_ => { }).Version, Book(_ => { }, offer => offer["usCents"] = 299).Version); // a price that was shown

        static (long, long)? Worst(Action<JObject> change) => Direct(change) is { } direct ? (direct.WorstCasePulls, direct.WorstCaseCents) : null;

        static DirectPullInfo? Direct(Action<JObject> change, Action<JObject>? offers = null) =>
            SummonReplies.Info(Book(change, offers), new(new Dictionary<(BannerKind, string), SummonCounters>(), false)).Direct;
    }

    private static OpenBanner Book(Action<JObject> change, Action<JObject>? offers = null)
    {
        var config = ConfigLoader.Load(Changed(change, offers));
        return new SummonBook(config, SummonTerms.From(config), Microsoft.Extensions.Logging.Abstractions.NullLogger<SummonBook>.Instance).Find(Banner, DateTimeOffset.UtcNow);
    }

    private static ConfigFiles Changed(Action<JObject> change, Action<JObject>? offers = null)
    {
        var (banners, money) = (ConfigLoader.Parse(TestConfig.Shipped, "banners"), ConfigLoader.Parse(TestConfig.Shipped, "money"));
        change((JObject)banners["banners"]!.Single(row => (string?)row["id"] == Banner));
        foreach (var offer in money["offers"]!.Where(row => (string?)row["kind"] == "direct_pull").Cast<JObject>()) offers?.Invoke(offer);
        return TestConfig.Shipped.With("banners", banners.ToString()).With("money", money.ToString()); // written anew, so TestConfig leaves the offers in
    }

    private static void GoLive(PurchaseServer shop, Action<JObject> change) => GoLive(shop, Changed(change));

    private static void GoLive(PurchaseServer shop, ConfigFiles files) => Assert.Empty(shop.Server.Services.GetRequiredService<ServerConfig>().Store.Upload(files));

    /// <summary>Each pull costs 6 crystals and 60 for 11, on every banner, and the direct ones are worth as much.</summary>
    private static void Dearer(PurchaseServer shop)
    {
        var files = Changed(_ => { }, offer => offer["pull"]!["worthCrystals"] = (int)offer["pull"]!["count"]! == 1 ? 6 : 60);
        GoLive(shop, files.With("banners", files.Text("banners")!.Replace("\"crystalsSingle\": 5", "\"crystalsSingle\": 6", StringComparison.Ordinal).Replace("\"crystalsMulti\": 50", "\"crystalsMulti\": 60", StringComparison.Ordinal)));
    }

    private async Task SwitchedOffAsync(string kind, string name, Func<Task> test)
    {
        await ExecuteAsync(_shop.Server.Database, "INSERT INTO switches (kind, name, text) VALUES (@kind, @name, 'Back at 3')", ("kind", kind), ("name", name));
        try
        {
            await test();
        }
        finally
        {
            await ExecuteAsync(_shop.Server.Database, "UPDATE switches SET on_at = now() WHERE on_at IS NULL");
        }
    }

    private static async Task RefundAsync(PurchaseServer shop, string proof, int share)
    {
        shop.Now += TimeSpan.FromSeconds(1);
        await shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfShare(shop.Google.Of(proof).Key, share, shop.Now), default);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM refunds WHERE turn > done_turn") == 0, "a refund was not settled");
    }

    private static async Task<string> HasAsync(Buyer buyer) =>
        await buyer.Player.Phone.Service<IWalletService>().GetWallet() is var now ? $"{now.CrystalsPaid}, {now.CrystalsFree}, {now.CrystalsOwed}" : "";

    private static async Task<DirectPullResult[]> WaitingAsync(Buyer buyer) => (await buyer.Player.Phone.Service<IDirectPullService>().GetDirectPulls()).Waiting;

    private static async Task<DirectPullResult[]> SeenAsync(Buyer buyer, Guid purchase) =>
        (await buyer.Player.Phone.Service<IDirectPullService>().SayDirectPullSeen(new() { RequestId = Guid.NewGuid(), PurchaseId = purchase })).Waiting;

    private static void Same(DirectPullResult one, DirectPullResult other) => Assert.Equal(MessagePackSerializer.Serialize(one), MessagePackSerializer.Serialize(other));

    private static Task<long> CountAsync(Buyer buyer, string table) => ScalarAsync<long>(buyer.Database, $"SELECT count(*) FROM {table} WHERE player_id = @me", ("me", buyer.Id));

    private static Task<string> TextAsync(Buyer buyer, string sql) => ScalarAsync<string>(buyer.Database, sql, ("me", buyer.Id));
}
