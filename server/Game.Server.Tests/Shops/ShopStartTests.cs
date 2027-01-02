using System.Text.Json.Nodes;
using Game.Config;
using Game.Contracts;
using Game.Server.Shops;
using Game.Server.Tests.Box;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Shops.ShopContents;
using static Game.Server.Tests.Shops.ShopSamples;

namespace Game.Server.Tests.Shops;

/// <summary>A config that is missing something, or takes back what was promised, is heard of when the server starts and not when a player buys.</summary>
[Collection(ServerTests.Name)]
public sealed class ShopStartTests(PostgresFixture postgres)
{
    [Fact]
    public async Task WithoutShopsItIsClosedAndSaysSo()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, BoxSamples.Content);
        Assert.Contains(log.Lines, line => line.Contains("No shop is open", StringComparison.Ordinal));
        using var player = await server.PlayerAsync();
        Assert.Empty((await player.Shops.GetShops()).Shops);
        Assert.Empty((await player.Shops.GetEvents()).Events);
        Assert.Empty((await player.Shops.GetLeftovers()).Leftovers);
        await BoxSamplesNotFoundAsync(() => player.PageAsync("sh_medal"));
    }

    /// <summary>shop.json as it is, bought from the first line to the last thing it can do: places, goods for tokens, a stock.</summary>
    [Fact]
    public async Task TheShopsOfTheConfigSell()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Daily.DailyServer.AnyTime);
        using var player = await server.PlayerAsync(("crystals", 7), ("dupe_token", 120), ("guild_mark", 1_000));
        // The event has not begun, so nobody hears of its shop.
        Assert.Equal(["sh_arena", "sh_garden", "sh_guild", "sh_shrine", "sh_smith", "sh_supplies", "sh_tokens", "sh_weekly_raid"], (await player.Shops.GetShops()).Shops.Select(shop => shop.Id).Order(StringComparer.Ordinal));
        await player.BuyAsync("sh_supplies", "supplies_item_places", 2);
        await player.BuyAsync("sh_tokens", "tokens_break_stone", 2);
        await player.BuyAsync("sh_guild", "guild_soul", 2);
        Assert.Equal("break_stone 2, crystals_free 1, dupe_token 20, guild_mark 800, soul 10", await player.HasAsync());
        await Refusal.IsAsync(Grpc.Core.StatusCode.FailedPrecondition, ShopsErrorCodes.SoldOut, () => player.BuyAsync("sh_guild", "guild_soul", 1));
    }

    /// <summary>T-267: what a new player can buy with his first gold, by price, amount and how often a day.</summary>
    [Fact]
    public async Task TheCampStoreSellsForGold()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Daily.DailyServer.AnyTime);
        using var player = await server.PlayerAsync(("gold", 6_500));
        var lines = (await player.PageAsync("sh_smith")).Lines;
        Assert.Equal(
            [("smith_enhance_small", "enhance_small", 3, "gold", 1_000, 3, StockEvery.Day), ("smith_xp_small", "xp_small", 10, "gold", 1_000, 3, StockEvery.Day)],
            lines.Select(line => (line.Id, Assert.Single(line.Gives).Item, (int)line.Gives[0].Count, Assert.Single(line.Price).Item, (int)line.Price[0].Count, line.Stock, line.StockEvery)));
        foreach (var line in lines)
        {
            await player.BuyAsync("sh_smith", line.Id, 3);
            await Refusal.IsAsync(Grpc.Core.StatusCode.FailedPrecondition, ShopsErrorCodes.SoldOut, () => player.BuyAsync("sh_smith", line.Id, 1));
        }
        Assert.Equal("enhance_small 9, gold 500, xp_small 30", await player.HasAsync());
    }

    /// <summary>The event of /config, on a clock of its own: open for 14 days, its shop for 7 more, and energy that was paid counts.</summary>
    [Fact]
    public void TheEventOfTheConfigRunsWhenItSays()
    {
        var config = ConfigLoader.Load(TestConfig.Shipped);
        var content = ShopContent.From(config);
        var start = At("2027-03-01T04:00Z");
        var shops = new ShopsOfConfig(content, config, start);
        var plan = content.Events.Single(plan => plan.Id == "ev_market_01");
        Assert.Equal((start, start.AddDays(14), 1, 50), (plan.Start, plan.End, plan.CurrencyPerEnergy, plan.LeftoverGold));
        // The one before it ends in the same moment, and the next one begins when it is over: each win counts for one of them.
        string Earns(DateTimeOffset at) => Assert.Single(shops.Events.Enter("s1_1", at).Earns).Gives.ToString();
        Assert.Equal(new[] { "root_acorn", "market_bell", "market_bell", "reed_lantern" }.Select(item => new ItemAmount(item, 5).ToString()),
            new[] { start.AddTicks(-1), start, start.AddDays(14).AddTicks(-1), start.AddDays(14) }.Select(Earns));
        Assert.Empty(shops.Events.Enter("s1_1", content.Events.Min(one => one.Start).AddTicks(-1)).Earns);
        Assert.Empty(shops.Events.Enter("s1_1", content.Events.Max(one => one.End)).Earns);
        Assert.Equal(7, content.EventRules.ShopStaysOpen.TotalDays);
        Assert.All(content.Stages, stage => Assert.Equal((stage.Energy * 100, false), (stage.GoldWorth, stage.EventOnly)));
        Assert.Null(content.Shops.Single(shop => shop.Id == "sh_market").Lines[^1].Stock);
        Stock? StockOf(string line) => content.Shops.SelectMany(shop => shop.Lines).Single(one => one.Id == line).Stock;
        Assert.Equal([new(3, StockPer.Event), new(2, StockPer.Week), new(10, StockPer.Month), null], new[] { "market_crystals", "guild_soul", "arena_soul", "arena_break_stone" }.Select(StockOf));
        // The two lists are written down twice, so every word of one must be in the other.
        Assert.Equal(Enum.GetNames<StockPeriod>(), Enum.GetNames<StockPer>());
    }

    /// <summary>A unit event, from the file to the plan: every key of it goes where it belongs.</summary>
    [Fact]
    public void AUnitEventOfTheConfig()
    {
        var events = JsonNode.Parse(TestConfig.Shipped.Text("events")!)!;
        events["events"] = JsonNode.Parse("""
            [{ "id": "ev_unit", "template": "unit", "startsAt": "2027-05-01T04:00:00Z", "endsAt": "2027-05-15T04:00:00Z", "shop": "sh_market", "currency": "market_bell", "leftoverGold": 9, "unit": "u05",
               "stages": [{ "stage": "s1_1", "currency": 3 }, { "stage": "fire_giant_advanced", "currency": 11, "coopBoss": true }] }]
            """);
        var content = ShopContent.From(ConfigLoader.Load(TestConfig.Shipped.With("events", events.ToJsonString())));
        var plan = Assert.Single(content.Events);
        Assert.Equal((EventTemplate.Unit, "sh_market", "market_bell", 9, "u05", 0), (plan.Template, plan.Shop, plan.Currency, plan.LeftoverGold, plan.Unit, plan.CurrencyPerEnergy));
        Assert.Equal([new("s1_1", 3), new("fire_giant_advanced", 11, true)], plan.Stages);
        Assert.Equal(["fire_giant_advanced", "s1_1"], content.Stages.Where(stage => stage.EventOnly).Select(stage => stage.Id).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task AClosedEventStaysClosedWithItsShopAndTheLogSaysWhy()
    {
        var log = new LogCatcher();
        // The first stage of /config under two other names.
        var stage = JsonNode.Parse(TestConfig.Shipped.Text("stages")!)!["stages"]![0]!;
        foreach (var key in new[] { "drops", "luckTable", "mainItem" }) stage.AsObject().Remove(key);
        JsonNode Named(string id)
        {
            var copy = stage.DeepClone();
            copy["id"] = id;
            return copy;
        }
        // It takes the place of the market. The other events stay, because their shops are there too.
        var events = JsonNode.Parse(TestConfig.Quiet.Text("events")!)!;
        var market = events["events"]!.AsArray().Single(it => (string?)it!["id"] == "ev_market_01")!;
        market.ReplaceWith(JsonNode.Parse("""{ "id": "ev_one", "closed": "its unit is not drawn", "shop": "sh_market", "currency": "market_bell", "stages": [{ "stage": "st_event" }] }"""));
        var config = TestConfig.With(
            ("events", events.ToJsonString()),
            ("stages", new JsonObject { ["stages"] = new JsonArray(Named("st_event"), Named("st_story")) }.ToJsonString()));
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, config);
        Assert.Contains(log.Lines, line => line.Contains("ev_one (its unit is not drawn)", StringComparison.Ordinal) && line.Contains("stay closed", StringComparison.Ordinal));
        using var player = await server.PlayerAsync();
        Assert.DoesNotContain("sh_market", (await player.Shops.GetShops()).Shops.Select(shop => shop.Id));
        await BoxSamplesNotFoundAsync(() => player.BeginAsync(Guid.NewGuid(), "st_event"));
        Assert.Equal("", await player.BeginAsync(Guid.NewGuid(), "st_story"));
    }

    /// <summary>Found in the review: with its drops left in, such a stage stopped the server, and the check of the config had said nothing.</summary>
    [Fact]
    public async Task AStageOfAClosedEventKeepsItsDrops()
    {
        var files = TestConfig.Quiet;
        var stages = JsonNode.Parse(files.Text("stages")!)!;
        var copy = stages["stages"]!.AsArray().Single(stage => (string?)stage!["id"] == "fire_giant_advanced")!.DeepClone();
        Assert.True(copy["drops"]!.AsArray().Count > 0 && copy["luckTable"] is not null && copy["mainItem"] is not null);
        copy["id"] = "ev_s1";
        stages["stages"]!.AsArray().Add(copy);
        var events = JsonNode.Parse(files.Text("events")!)!;
        events["events"]!.AsArray().Add(JsonNode.Parse("""{ "id": "ev_wait", "closed": "a test", "stages": [{ "stage": "ev_s1" }] }"""));
        files = files.With("stages", stages.ToJsonString()).With("events", events.ToJsonString());
        Assert.Empty(new Game.Config.Validator.ConfigValidator().Check(files));

        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Daily.DailyServer.AnyTime, ("Game:ConfigFolder", TestConfig.Write(files)));
        using var player = await server.PlayerAsync();
        await BoxSamplesNotFoundAsync(() => player.BeginAsync(Guid.NewGuid(), "ev_s1"));
        await BoxSamplesNotFoundAsync(async () => await player.Phone.Service<IDropService>().GetStageDrops(new() { StageId = "ev_s1" }));
        Assert.NotNull(await player.Phone.Service<IDropService>().GetStageDrops(new() { StageId = "fire_giant_advanced" }));
    }

    /// <summary>The shop of a closed event is no shop for every day.</summary>
    [Fact]
    public void TheShopOfAClosedEventIsClosedToo()
    {
        var events = JsonNode.Parse(TestConfig.Shipped.Text("events")!)!;
        Assert.Contains("sh_market", Shops());
        var open = Shops();
        events["events"]!.AsArray().Single(it => (string?)it!["id"] == "ev_market_01")!["closed"] = "a test";
        Assert.Equal(open.Except(["sh_market"]), Shops());

        string[] Shops() => [.. ShopContent.From(ConfigLoader.Load(TestConfig.Shipped.With("events", events.ToJsonString()))).Shops.Select(shop => shop.Id).Order(StringComparer.Ordinal)];
    }

    /// <summary>One id for two things: a currency, and a place in the box.</summary>
    private static (string Name, string Value) PlacesAreACurrency { get; } = BoxSamples.With("""
        { "currencies": [{ "id": "crystals" }, { "id": "dupe_token" }, { "id": "medal" }, { "id": "mark" }, { "id": "break_stone" }, { "id": "soul" },
          { "id": "kaeda_token" }, { "id": "snowflake" }, { "id": "ice" }, { "id": "late_token" }, { "id": "unit_places" }], "shops": [] }
        """);

    public static TheoryData<string, string> Broken => new()
    {
        { "price", "\"nothing_like_it\"" }, { "price_unit", "\"u4\"" }, { "gives", "\"nothing_like_it\"" }, { "places", "unit_places without a limit" }, { "places_many", "unit_places without a limit of at most 1000000" }, { "two_things", "and only one" }, { "tokens", "buying in a loop" }, { "limit", "eq_1" },
        { "currency", "no currency \"kaeda_coin\"" }, { "unit", "no unit \"u9\"" }, { "gold", "\"golf\"" }, { "many", "more than 1000 units" }, { "count", "more than 2147483647" },
        { "luck", "less than no Luck" }, { "loop", "buying in a loop" },
    };

    [Theory, MemberData(nameof(Broken))]
    public async Task WhatCouldNotBeSoldStopsTheServer(string what, string says)
    {
        var held = Normal.Rules.MostHeld;
        var content = what switch
        {
            "price" => With("a_day", line => line with { Price = [new("nothing_like_it", 1)] }),
            "price_unit" => With("a_day", line => line with { Price = [new("u4", 1)] }),
            "gives" => With("a_day", line => line with { Gives = [new("nothing_like_it", 1)] }),
            "places" => Normal with { Rules = new(37, new Dictionary<string, long> { [ShopsItems.ItemPlaces] = 19 }) },
            "places_many" => Normal with { Rules = new(37, new Dictionary<string, long>(held) { [ShopsItems.UnitPlaces] = 1_000_001 }) },
            "two_things" => Normal,
            "tokens" => With("a_gold", line => line with { Price = [new("dupe_token", 9)], Gives = [new("u5", 1)] }), // it can become 10
            "limit" => Normal with { Rules = new(37, new Dictionary<string, long>(held) { ["eq_1"] = 5 }) },
            "currency" => With(KaedaPlan with { Currency = "kaeda_coin" }) with
            {
                Shops = [.. With("k_copy", line => line with { Price = [new("kaeda_coin", 40)] }).Shops.Select(shop => shop.Id == "kaeda_shop" ? shop with { Lines = [shop.Lines[0]] } : shop)],
            },
            "unit" => With("k_copy", line => line with { Gives = [new("u9", 1)] }) with { Events = [KaedaPlan with { Unit = "u9" }, SnowPlan, IcePlan, LatePlan] },
            "gold" => Normal with { EventRules = Normal.EventRules with { Gold = "golf" }, Shops = [.. With("w_gold", line => line with { Gives = [new("golf", 1)] }).Shops.Select(shop => shop.Id == "ice_shop" ? shop with { Lines = [shop.Lines[0] with { Gives = [new("golf", 1)] }] } : shop)] },
            "many" => With("a_ever", line => line with { Gives = [new("eq_1", 251)] }),
            "count" => With("a_gold", line => line with { Gives = [new("break_stone", 58_040_099)] }),
            "luck" => Normal with { UnitLuck = -1 },
            "loop" => With("a_gold", line => line with { Price = [new("soul", 1)], Gives = [new("crystals", 9)] }),
            _ => throw new ArgumentOutOfRangeException(nameof(what)),
        };
        var refused = await Assert.ThrowsAnyAsync<Exception>(async () => await TestServer.StartAsync(
            await postgres.NewDatabaseAsync(), what == "two_things" ? PlacesAreACurrency : Setting, ShopKnobs.Start(content), Daily.DailyServer.AnyTime));
        Assert.Contains(says, refused.ToString(), StringComparison.Ordinal);
    }

    /// <summary>The largest that still go: 250 x 4 pieces, 58040098 x 37 of a material.</summary>
    [Fact]
    public async Task TheLargestPurchaseGoesThrough()
    {
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), Noon, With("a_ever", line => line with { Gives = [new("eq_1", 250)] }) with { });
        using var player = await server.PlayerAsync(("medal", 1_000));
        await player.BuyAsync("arena", "a_ever", 4);
        Assert.Equal(1_000, (await player.Phone.BoxAsync()).Items.Length);
        GoLive(server, With("a_gold", line => line with { Gives = [new("break_stone", 58_040_098)] }));
        await player.BuyAsync("arena", "a_gold", 37);
        Assert.Equal("break_stone 2147483626, medal 575", await player.HasAsync()); // 1000 - 240 - 185
    }

    /// <summary>The server goes on with the shops it had, and says so.</summary>
    [Fact]
    public async Task ABrokenConfigThatGoesLiveChangesNoShop()
    {
        var log = new LogCatcher();
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), Noon, log: log);
        using var player = await server.PlayerAsync(("medal", 100));
        var before = await player.PageAsync("arena");
        foreach (var (content, says) in new[]
        {
            (With("a_day", line => line with { Price = [new("nothing_like_it", 1)] }), "nothing_like_it"),
            (With(KaedaPlan with { LeftoverGold = 16 }), "kaeda_farm"), // 17 were promised
            (Normal with { Shops = [Normal.Shops[0] with { Closes = At("2027-01-30T00:00Z") }, .. Normal.Shops.Skip(1)], Events = [KaedaPlan with { End = KaedaPlan.End.AddTicks(-1) }, SnowPlan, IcePlan, LatePlan] }, "kaeda_farm"),
        }.Select(broken => (broken.Item1 with { Stages = [.. Normal.Stages, new("farm_new", 5, 900), new("event_new", 5, 900, EventOnly: true)] }, broken.Item2)))
        {
            GoLive(server, content);
            // Its new stages are open all the same, and earn nothing. Those of its events are not there yet.
            Assert.Equal("", await player.BeginAsync(Guid.NewGuid(), "farm_new"));
            await BoxSamplesNotFoundAsync(() => player.BeginAsync(Guid.NewGuid(), "event_new"));
            await BoxSamplesNotFoundAsync(() => player.BeginAsync(Guid.NewGuid(), "nowhere"));
            Assert.Equal("kaeda_farm/kaeda_token 3, snow/snowflake 14", await player.BeginAsync(Guid.NewGuid(), "kx_1"));
            Assert.Equivalent(before, await player.PageAsync("arena"), strict: true);
            Assert.Equal(17, (await player.Shops.GetEvents()).Events[0].LeftoverGold);
            Assert.Contains(log.Lines, line => line.Contains("do not go live", StringComparison.Ordinal) && line.Contains(says, StringComparison.Ordinal));
        }
        GoLive(server, With("a_day", line => line with { Price = [new("medal", 6)] }));
        Assert.Equal("medal 6", Show((await player.LineAsync("arena", "a_day")).Price));
    }

    /// <summary>What a server showed before it was stopped still counts for the next one.</summary>
    [Fact]
    public async Task AConfigThatTakesBackAnEventDoesNotStart()
    {
        var database = await postgres.NewDatabaseAsync();
        // Near the real time, because it is the database that says what has begun.
        var today = DateTimeOffset.UtcNow.Date is var date ? new DateTimeOffset(date, TimeSpan.Zero) : default;
        var on = Only(KaedaPlan with { Start = today.AddDays(-3), End = today.AddDays(11) });
        var plan = on.Events[0];
        await (await StartsAsync(on)).DisposeAsync();
        await (await StartsAsync(on)).DisposeAsync();
        Assert.Equal(1L, await RowsAsync());
        foreach (var broken in new[] { Only(plan) with { EventRules = on.EventRules with { ShopStaysOpen = on.EventRules.ShopStaysOpen - TimeSpan.FromTicks(1) } }, Only(plan with { Start = today.AddDays(-2) }), Only(plan with { LeftoverGold = 16 }), Only(null) })
        {
            var refused = await Assert.ThrowsAnyAsync<Exception>(() => StartsAsync(broken));
            Assert.Contains("takes back what players were promised", refused.ToString(), StringComparison.Ordinal);
            Assert.Contains("kaeda_farm", refused.ToString(), StringComparison.Ordinal);
        }
        Assert.Equal(1L, await RowsAsync());

        // What nobody has seen yet may change. Servers that start together keep it once.
        var later = on with { Events = [plan, LatePlan with { Start = today.AddDays(30), End = today.AddDays(40) }], Shops = [.. on.Shops, Normal.Shops.Single(shop => shop.Id == "late_shop")], Stages = Normal.Stages };
        foreach (var server in await Task.WhenAll(StartsAsync(later), StartsAsync(later))) await server.DisposeAsync();
        Assert.Equal(2L, await RowsAsync());
        await (await StartsAsync(on)).DisposeAsync();
        Assert.Equal(3L, await RowsAsync());

        Task<TestServer> StartsAsync(ShopContent content) => TestServer.StartAsync(database, Setting, ShopKnobs.Start(content));
        Task<long> RowsAsync() => ScalarAsync<long>(database, "SELECT count(*) FROM event_books");
        static ShopContent Only(EventPlan? plan) => Normal with
        {
            Events = plan == null ? [] : [plan],
            Shops = [.. Normal.Shops.Where(shop => shop.Id == "arena" || (plan != null && shop.Id == "kaeda_shop"))],
        };
    }

    /// <summary>The same for a shop of no event.</summary>
    [Fact]
    public async Task AConfigThatClosesAShopEarlierDoesNotStart()
    {
        var database = await postgres.NewDatabaseAsync();
        var closes = new DateTimeOffset(DateTimeOffset.UtcNow.Date.AddDays(9), TimeSpan.Zero);
        await (await StartsAsync(closes)).DisposeAsync();
        var refused = await Assert.ThrowsAnyAsync<Exception>(() => StartsAsync(closes.AddMinutes(-1)));
        Assert.Contains("shop arena: players have seen its end", refused.ToString(), StringComparison.Ordinal);
        await (await StartsAsync(closes.AddMinutes(1))).DisposeAsync();
        Assert.Equal(2L, await ScalarAsync<long>(database, "SELECT count(*) FROM event_books"));

        Task<TestServer> StartsAsync(DateTimeOffset closes) => TestServer.StartAsync(database, Setting, ShopKnobs.Start(
            Normal with { Events = [], Shops = [Normal.Shops.Single(shop => shop.Id == "arena") with { Closes = closes }] }));
    }

    /// <summary>It stays in the config for ever, for the currency of players who were away. What it sold may be gone from the game.</summary>
    [Fact]
    public async Task AnEventThatIsOverDoesNotHoldUpTheServer()
    {
        var plan = KaedaPlan with { Start = At("2025-01-05T04:00Z"), End = At("2025-01-19T04:00Z"), Unit = "u_gone" };
        var content = Normal with { Events = [plan], Shops = [Normal.Shops[0], new("kaeda_shop", [new("k_copy", [new("u_gone", 1)], [new("kaeda_token", 40)], new(6, StockPer.Event))])] };
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), Setting, ShopKnobs.Start(content));
        using var player = await server.PlayerAsync();
        Assert.Equal(["arena"], (await player.Shops.GetShops()).Shops.Select(shop => shop.Id));
    }

    /// <summary>The numbers of the spec, 11.1, 12.2 and 7.4, and our own start values, written down once more by hand.</summary>
    [Fact]
    public void TheNumbersAreThoseOfTheSpec()
    {
        var content = ShopContent.From(ShopContents.Config);
        Assert.Equal(new EventRules(new TimeSpan(7, 0, 0, 0), "gold", 4, 1, 6), content.EventRules);
        Assert.Equal((100, 1, 0, 0, 0), (content.Rules.MostAtOnce, content.UnitLuck, content.Shops.Count, content.Events.Count, content.Closed.Count));
        var tables = ShopContents.Config.Tables;
        // Besides the places: the limit of every material, and of every currency that no event takes away again.
        Assert.Equal(["item_places 1000", "unit_places 1000"], content.Rules.MostHeld
            .Where(most => !tables.MaterialTable.TryFindById(most.Key, out _) && !tables.CurrencyTable.TryFindById(most.Key, out _)).Select(most => $"{most.Key} {most.Value}").Order(StringComparer.Ordinal));
        Assert.All(tables.MaterialTable.All, row => Assert.Equal((long)row.Limit!, content.Rules.MostHeld[row.Id]));
        Assert.All(tables.CurrencyTable.All, row => Assert.Equal(row.Kind == Game.Config.CurrencyKind.Event ? null : (long?)row.Limit, content.Rules.MostHeld.TryGetValue(row.Id, out var most) ? most : null));
        Assert.Contains(tables.CurrencyTable.All, row => row.Kind == Game.Config.CurrencyKind.Event);
    }

    /// <summary>Each server that the tests above start has them all.</summary>
    [Fact]
    public void TheJobsRun() => Assert.Equal(["EventPromises", "LeftoverJob"], postgres.Server.Services.GetServices<IHostedService>()
        .Where(service => service.GetType().Namespace == typeof(ShopBook).Namespace && service is BackgroundService).Select(service => service.GetType().Name));

    private static Task BoxSamplesNotFoundAsync(Func<Task> call) => Refusal.IsAsync(Grpc.Core.StatusCode.NotFound, ErrorCodes.NotFound, call);
}
