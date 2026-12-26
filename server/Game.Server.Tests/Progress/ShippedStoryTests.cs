using System.Text.Json;
using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Progress;
using Game.Server.Social;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Privacy;
using Game.Sim;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Progress;

/// <summary>A battle with the real drops, units and items of /config. Until T-067 plugs them in for every server.</summary>
internal sealed class ShippedSeamsFeature : IFeature
{
    public static (string Name, string Value) Setting { get; } = (ProgressServer.Setting, "shipped");

    public void AddServices(IServiceCollection services)
    {
        Real<IStageDrops, ShippedSeams>();
        Real<IUnitNumbers, ShippedSeams>();
        Real<IItemNumbers, ShippedSeams>();

        void Real<T, TReal>()
            where T : class
            where TReal : T
        {
            var last = services.Last(one => one.ServiceType == typeof(T));
            services.AddScoped<T>(s => s.GetRequiredService<IConfiguration>()[Setting.Name] == Setting.Value
                ? ActivatorUtilities.CreateInstance<TReal>(s)
                : (T)(last.ImplementationFactory?.Invoke(s) ?? ActivatorUtilities.CreateInstance(s, last.ImplementationType!)));
        }
    }
}

internal sealed class ShippedSeams(StageLooter looter) : IStageDrops, IUnitNumbers, IItemNumbers
{
    public async Task<StageWin> RollAsync(Change change, WonBattle won) =>
        new((await looter.RollAsync(change, new(won.Token, won.Stage.Id, won.Config, change.PlayerId, [new(change.PlayerId, [.. won.Units.Select(unit => unit.Luck)])]))).Gifts, 0);

    (UnitGrowth Rules, OwnedUnit Unit) IUnitNumbers.Of(GameConfig config, BoxUnit unit) => (GrowthBook.Of(config).Rules, GrowthBook.Of(config).Owned(unit));

    ItemWorkshop IItemNumbers.Of(GameConfig config) => EquipmentBook.Of(config).Rules;
}

/// <summary>/config as it is, and a real player in it.</summary>
[Collection(ServerTests.Name)]
public sealed class ShippedStoryTests(PostgresFixture postgres)
{
    /// <summary>
    /// Everything that the app does in the first session, with every call that it makes, and nothing given by the test: the age question,
    /// a starter, the free draw, stage 1-1, a level up and an item with what that stage gave, then 1-2 and 1-3.
    /// </summary>
    [Theory]
    [InlineData("u01")]
    [InlineData("u02")]
    [InlineData("u04")]
    public async Task ANewPlayerComesThroughTheFirstSession(string starter)
    {
        await using var server = await StartAsync(new());
        using var walker = new Walker(server, await server.NewPlayerAsync());
        Assert.Equal(SessionStep.AgeQuestion, (await walker.SessionAsync()).Step);
        await walker.RefusedAsync(ProgressErrorCodes.AgeNotAnswered, () => walker.PassAsync(SessionStep.AgeQuestion));
        await walker.Phone.Service<IPrivacyService>().AnswerAge(PrivacyPlayer.Answer(1990, 6));
        await walker.PassAsync(SessionStep.AgeQuestion);
        await walker.PassAsync(SessionStep.OpeningFight);
        await walker.PassAsync(SessionStep.StoryScene);
        Assert.Equal(["u01", "u02", "u04"], (await walker.SessionAsync()).Starters);
        var first = (await walker.ChooseAsync(starter)).Received.Lines.Single().Unit!.Id;

        // As a player would: draw until there are three others for a team.
        var next = 0;
        Game.Server.Tests.Summon.SummonContent.Knobs(server).Dice = limit => next++ % limit;
        var team = new List<string> { starter };
        for (var draw = 0; team.Count < 4; draw++)
        {
            Assert.True(draw <= 10, "no team after all redraws");
            var free = (await walker.DrawAsync()).Progress.Session.Free!;
            Assert.Equal((11, 10 - draw), (free.Drawn.Length, free.RedrawsLeft));
            team = [starter, .. free.Drawn.Select(one => one.Id).Where(unit => unit != starter).Distinct().Take(3)];
        }
        Assert.Equal(11, (await walker.KeepAsync()).Received.Lines.Length);
        var units = await ScalarAsync<long[]>(server.Database, "SELECT array_agg(id ORDER BY nr) FROM (SELECT nr, min(id) AS id FROM units JOIN unnest(@team) WITH ORDINALITY AS t(unit, nr) USING (unit) WHERE player_id = @me GROUP BY nr) AS u",
            ("me", walker.Id), ("team", team.ToArray()));
        units[0] = first;

        var won = await WinAsync("s1_1");
        Assert.Equal(SessionStep.Grow, (await walker.SessionAsync()).Step);
        Assert.Contains(won.Received.Lines, line => line.Item?.Item == "eq_worn_clapper_spear");
        Assert.Contains(won.Received.Lines, line => line.Item?.Item == "eq_worn_storm_glass");

        // With what the stage gave, and nothing else.
        var growth = walker.Phone.Service<IGrowthService>();
        var level = new LevelUpRequest { RequestId = Guid.NewGuid(), UnitId = first, Items = [new() { Item = "xp_small", Count = (int)await HeldAsync("xp_small") }] };
        level.Seen = (await growth.GetLevelUpPreview(level)).Seen;
        Assert.InRange((await growth.LevelUp(level)).Now.Unit.Level, 2, 10);
        var equipment = walker.Phone.Service<IEquipmentService>();
        var item = won.Received.Lines.Single(line => line.Item?.Item == (starter == "u02" ? "eq_worn_storm_glass" : "eq_worn_clapper_spear")).Item!.Id;
        var equip = new EquipRequest { RequestId = Guid.NewGuid(), UnitId = first, Slot = 0, ItemId = item };
        equip.Seen = (await equipment.GetEquipPreview(equip)).Seen;
        await equipment.Equip(equip);

        Assert.Equal(SessionStep.LaterStages, (await walker.SessionAsync()).Step);
        await WinAsync("s1_2");
        await WinAsync("s1_3");
        await walker.PassAsync(SessionStep.Home);

        var now = await walker.LookAsync();
        Assert.Equal((SessionStep.Finished, NextKind.Story, "s1_4"), (now.Session.Step, now.Next.Kind, now.Next.Stage));
        Assert.Equal(["s1_1", "s1_2", "s1_3", "s1_4"], now.Stages.Select(stage => stage.Id));
        Assert.Equal([Game.Contracts.Unlock.DailyMissions, Game.Contracts.Unlock.Shop], now.Unlocks.Where(row => row.Open).Select(row => row.What));
        // One crystal for each goal that was met.
        var done = now.Stages.SelectMany(stage => stage.Goals).Count(goal => goal.Done);
        Assert.InRange(done, 1, 9);
        Assert.Equal(done, await ScalarAsync<long>(server.Database, "SELECT amount FROM wallet WHERE player_id = @me AND item = 'crystals_free'", ("me", walker.Id)) - (3 * 5)); // the double of IWinReport gives 5 for each win

        Task<long> HeldAsync(string good) => ScalarAsync<long>(server.Database, "SELECT coalesce(sum(amount), 0)::bigint FROM wallet WHERE player_id = @me AND item = @item", ("me", walker.Id), ("item", good));

        async Task<FinishBattleReply> WinAsync(string stage)
        {
            var battles = walker.Phone.Service<IBattleService>();
            var info = await battles.StartBattle(new()
            {
                RequestId = Guid.NewGuid(),
                Stage = stage,
                Units = units,
                ConfigHash = ((Game.Server.Configs.ServerConfig)server.Services.GetService(typeof(Game.Server.Configs.ServerConfig))!).LiveHash.ToString(),
            });
            await BattleSamples.AgeAsync(server, info.Token, TimeSpan.FromMinutes(10));
            // Nobody touches the screen: auto does what it does on a new unit.
            var battle = BattleSamples.Create(("", TestConfig.Folder), info);
            while (battle.State.Outcome == BattleOutcome.Running) battle.Step();
            Assert.True(battle.State.Outcome == BattleOutcome.Victory, $"{stage} was lost by {string.Join(' ', team)}");
            return await battles.FinishBattle(new() { RequestId = Guid.NewGuid(), Token = info.Token, Taps = [], Won = true, Ticks = battle.State.Tick, EndHash = battle.StateHash(), AppVersion = "1.2.3-test" });
        }
    }

    /// <summary>The story is open, and the log says what is still closed.</summary>
    [Fact]
    public async Task TheServerStartsWithTheConfigOfToday()
    {
        var log = new LogCatcher();
        await using var server = await StartAsync(log);
        Assert.DoesNotContain(log.Lines, line => line.Contains("The story is closed", StringComparison.Ordinal));
        using var walker = new Walker(server, await server.NewPlayerAsync());
        await walker.OpenAsync();
        // Each stage has its page, with the odds that roll.
        var config = ConfigLoader.Load(TestConfig.Shipped);
        foreach (var stage in new[] { "s1_1", "h3_10", "d_evolve_dark_3" })
        {
            var page = await walker.Phone.Service<IDropService>().GetStageDrops(new() { StageId = stage });
            Assert.Equal(config.Tables.StageTable.FindById(stage).Drops.Count, page.Tables.Length);
        }
    }

    /// <summary>What opens friends and what the screen says that it opens them.</summary>
    [Fact]
    public void FriendsAskForTheStageOfTheUnlocks()
    {
        var shipped = ConfigLoader.Load(TestConfig.Shipped);
        var row = ProgressTerms.From(shipped).Unlocks!.Single(row => row.Feature == Game.Server.Progress.Feature.Friends);
        Assert.Equal(("s1_10", "s1_10"), (row.Stage, FriendTerms.From(shipped).Gates.FriendsStage));
        var moved = ConfigLoader.Load(Changed("stages", root => root["rules"]!["unlocks"]!.Single(one => (string?)one["feature"] == "friends")["stage"] = "s2_2"));
        Assert.Equal("s2_2", FriendTerms.From(moved).Gates.FriendsStage);
    }

    /// <summary>A number or name that nobody reads would be a lie. Each is changed once, and the server must notice.</summary>
    [Fact]
    public void EveryValueCounts()
    {
        foreach (var (file, atLeast) in new[] { ("stages", 1_000), ("regions", 4), ("units", 3) })
        {
            var before = Made(TestConfig.Shipped);
            var root = ConfigLoader.Parse(TestConfig.Shipped, file);
            var leaves = root.Descendants().OfType<JValue>().Where(value => file switch
            {
                "stages" => value.Path.StartsWith("rules.", StringComparison.Ordinal) || value.Path.Contains("].story.", StringComparison.Ordinal) || value.Path.Contains("].daily.", StringComparison.Ordinal)
                    || value.Path.EndsWith(".luckTable", StringComparison.Ordinal) || value.Path.EndsWith(".mainItem", StringComparison.Ordinal),
                "units" => value.Path.EndsWith(".starter", StringComparison.Ordinal),
                _ => value.Path.StartsWith("ages.", StringComparison.Ordinal),
            })
                // The validator holds the kind to the good, and the wallet goes by the name of it.
                .Where(value => !value.Path.Contains("].gets[", StringComparison.Ordinal) || !value.Path.EndsWith(".kind", StringComparison.Ordinal)).ToArray();
            Assert.InRange(leaves.Length, atLeast, 5_000);
            // Those of one stage are as good as those of the others.
            foreach (var leaf in leaves.Where(value => !value.Path.StartsWith("stages[", StringComparison.Ordinal) || value.Ancestors().OfType<JObject>().Any(row => (string?)row["id"] is "s1_10" or "h2_10" or "d_evolve_dark_3")))
            {
                var was = leaf.Value;
                leaf.Value = leaf.Path.EndsWith(".number", StringComparison.Ordinal) ? 0L : Other(was); // it is the order: the last one has to move
                Assert.True(Made(TestConfig.Shipped.With(file, root.ToString())) != before, $"{file}.json: nobody reads {leaf.Path}");
                leaf.Value = was;
            }
        }

        // A word from a list becomes another word of it.
        static object Other(object? was) => was switch
        {
            long number => number + 1,
            bool yes => !yes,
            "falls" => "units",
            "units" or "time_ms" => "falls",
            "fire" => "water",
            "water" or "earth" or "light" or "dark" => "fire",
            "ascended" => "star5",
            "awakened_unit" => "ascended_unit_at_cap",
            "ascended_unit_at_cap" => "awakened_unit",
            "currency" => "material",
            "arena" => "shop",
            string word when Enum.GetNames<UnlockFeature>().Contains(word.Replace("_", "", StringComparison.Ordinal), StringComparer.OrdinalIgnoreCase) => "arena",
            _ => was + "_x",
        };
    }

    /// <summary>Two wires that are swapped would still be read. So here is where each goes.</summary>
    [Fact]
    public void EachValueGoesWhereItBelongs()
    {
        var terms = ProgressTerms.From(ConfigLoader.Load(Changed("stages", root =>
        {
            root["rules"]!["firstSession"] = JObject.Parse("""
                { "firstStages": ["a"], "laterStages": ["b", "c"], "freeSummon": { "id": "f", "pool": ["u02", "u01"], "ratesBp": { "ascended": 1, "star5": 2, "star4": 3, "star3": 4 }, "multiCount": 5, "multiFloor": "star4", "redraws": 6 } }
                """);
            root["rules"]!["week"] = JObject.Parse("""{ "monday": ["fire"], "tuesday": ["water"], "wednesday": ["earth"], "thursday": ["light"], "friday": ["dark"], "saturday": [], "sunday": ["dark", "fire"] }""");
            root["rules"]!["unlocks"] = JArray.Parse("""[{ "feature": "guilds", "stage": "s", "chapter": 7, "rank": 8, "unit": "awakened_unit" }, { "feature": "shop", "unit": "ascended_unit_at_cap" }]""");
            root["stages"] = JArray.Parse("""
                [{ "id": "late", "energy": 1, "waves": [], "story": { "chapter": 2, "number": 1, "after": [], "goals": [] } },
                 { "id": "hard", "energy": 1, "waves": [], "story": { "chapter": 1, "number": 9, "hardOf": "early", "after": [], "goals": [] } },
                 { "id": "early", "energy": 1, "waves": [], "story": { "chapter": 1, "number": 9, "after": ["x", "y"], "goals": [
                   { "id": "g", "count": "time_ms", "most": 10, "gets": [{ "kind": "currency", "id": "gold", "count": 11 }, { "kind": "material", "id": "m", "count": 12 }] },
                   { "id": "h", "count": "falls", "most": 13, "gets": [] }, { "id": "i", "count": "units", "most": 14, "gets": [] }] } },
                 { "id": "day", "energy": 1, "waves": [], "daily": {} }, { "id": "dark", "energy": 1, "waves": [], "daily": { "element": "dark" } }]
                """);
        })));
        Assert.Equal(["early", "late", "hard"], terms.Story!.Select(stage => stage.Id));
        var early = terms.Story![0];
        Assert.Equal((1, null, "x y"), (early.Chapter, early.HardOf, string.Join(' ', early.After)));
        Assert.Equal(["g Time 10 gold 11,m 12", "h Falls 13 ", "i Units 14 "], early.Goals.Select(goal => $"{goal.Id} {goal.Need!.Count} {goal.Need.Most} {string.Join(',', goal.Gets.Select(gives => $"{gives.Item} {gives.Count}"))}"));
        Assert.Equal((1, "early"), (terms.Story![2].Chapter, terms.Story[2].HardOf));
        Assert.Equal([new(Game.Server.Progress.Feature.Guilds, "s", 7, 8, UnitNeed.AwakenedUnit), new(Game.Server.Progress.Feature.Shop, null, null, null, UnitNeed.AscendedUnitAtCap)], terms.Unlocks!);
        Assert.Equal(("a", "b c", 6), (string.Join(' ', terms.FirstStages!), string.Join(' ', terms.LaterStages!), terms.Redraws));
        var free = terms.FreeBanner!;
        Assert.Equal(("f", 5, Game.Server.Summon.PullTier.Star4, null, null), (free.Id, free.MultiCount, free.MultiFloor, free.HardAt, free.ChoiceAfter));
        Assert.Equal(["Ascended 1 u02 u01", "Star5 2 ", "Star4 3 ", "Star3 4 "], free.Tiers.Select(line => $"{line.Tier} {line.ChanceBp} {string.Join(' ', line.Pool)}"));
        Assert.Equal(["dark dark", "day "], terms.Daily!.Select(stage => $"{stage.Id} {stage.Element}"));
        Assert.Equal(["Sunday dark fire", "Monday fire", "Tuesday water", "Wednesday earth", "Thursday light", "Friday dark", "Saturday "],
            Enum.GetValues<DayOfWeek>().Select(day => $"{day} {string.Join(' ', terms.Week![day])}"));
    }

    /// <summary>A version from before the story closes it, as today's start says.</summary>
    [Fact]
    public void AnOldVersionIsClosed()
    {
        var old = ConfigLoader.Load(TestConfig.WithoutStory(TestConfig.Shipped).With("regions", """{ "regions": [] }"""));
        var terms = ProgressTerms.From(old);
        Assert.Equal((null, null, null, null, null, null, null, null, null), (terms.Story, terms.Unlocks, terms.FirstStages, terms.LaterStages, terms.FreeBanner, terms.Redraws, terms.Daily, terms.Week, PrivacyTerms.From(old, DailyRules.From(old)).Ages));
        Assert.Equal("1-10", FriendTerms.From(old).Gates.FriendsStage);
    }

    private async Task<TestServer> StartAsync(LogCatcher log)
    {
        var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, DailyServer.AnyTime, ShippedSeamsFeature.Setting);
        server.Services.GetRequiredService<ProgressKnobs>().AgeIsGiven = null; // the answer that Privacy/ has saved
        return server;
    }

    private static ConfigFiles Changed(string file, Action<JObject> change)
    {
        var root = ConfigLoader.Parse(TestConfig.Shipped, file);
        change(root);
        return TestConfig.Shipped.With(file, root.ToString());
    }

    private static string Made(ConfigFiles files)
    {
        var config = ConfigLoader.Load(files);
        return JsonSerializer.Serialize(new
        {
            Progress = ProgressTerms.From(config),
            PrivacyTerms.From(config, DailyRules.From(config)).Ages,
            Friends = FriendTerms.From(config).Ages,
            Drops = config.Tables.StageTable.All.Select(DropTerms.From(config).Of),
        });
    }
}
