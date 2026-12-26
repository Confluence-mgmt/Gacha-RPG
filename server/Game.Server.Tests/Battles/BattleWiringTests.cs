using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Daily;
using Game.Server.Drops;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Drops;
using Game.Server.Tests.Progress;
using Game.Sim.FromConfig;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Summon.SummonContent;
using IDailyFight = Game.Server.Tests.Daily.ITestFightService;

namespace Game.Server.Tests.Battles;

/// <summary>A battle as players have it: every number and every reward comes from the feature that it belongs to.</summary>
[Collection(ServerTests.Name)]
public sealed class BattleWiringTests(WiringServer world) : IClassFixture<WiringServer>, IDisposable
{
    public void Dispose() => world.Reset();

    /// <summary>Without any help from the tests: a seam that only a test plugs in would be open for players.</summary>
    [Fact]
    public async Task ARealServerHasEveryPart()
    {
        await using var app = ServerApp.Build([], builder => builder.Configuration.AddInMemoryCollection([new(ServerApp.DatabaseVariable, "Host=/nowhere")]));
        await using var scope = app.Services.CreateAsyncScope();
        Assert.Equal(
            ("EnergyCost", "StageEntry", "LootDrops", "GrowthNumbers", "EquipmentNumbers"),
            (Name<IStageCost>(), Name<IStageGate>(), Name<IStageDrops>(), Name<IUnitNumbers>(), Name<IItemNumbers>()));
        Assert.Equal(["EventWins", "StageWins"], scope.ServiceProvider.GetServices<IWinReport>().Select(one => one.GetType().Name).Order(StringComparer.Ordinal));
        ActivatorUtilities.CreateInstance<BattleService>(scope.ServiceProvider);
        // The XP of the stage in the config. A stage that says none gives none.
        var stages = Newtonsoft.Json.Linq.JObject.Parse(BattleSamples.Files.Single(file => file.File == "stages").Text);
        stages["stages"]![0]!["unitXp"] = 731;
        var config = BattleSamples.Load(TestConfig.With([.. BattleSamples.Files.Where(file => file.File != "stages"), ("stages", stages.ToString())]));
        var xp = config.Tables.StageTable.All.ToDictionary(stage => stage.Id, stage => scope.ServiceProvider.GetRequiredService<StageXpOf>().Units(config, stage));
        Assert.Equal(731, xp[(string)stages["stages"]![0]!["id"]!]);
        Assert.Equal(731, xp.Values.Sum());

        // And they are what the servers of this class have.
        await using var here = world.Server.Services.CreateAsyncScope();
        Assert.Equal(("EnergyCost", "StageEntry", "LootDrops"),
            (here.ServiceProvider.GetRequiredService<IStageCost>().GetType().Name, here.ServiceProvider.GetRequiredService<IStageGate>().GetType().Name, here.ServiceProvider.GetRequiredService<IStageDrops>().GetType().Name));

        string Name<T>()
            where T : notnull => scope.ServiceProvider.GetRequiredService<T>().GetType().Name;
    }

    /// <summary>Nobody finds out in the middle of a battle that a part is not there.</summary>
    [Theory]
    [InlineData(nameof(IStageGate))]
    [InlineData(nameof(IStageCost))]
    [InlineData(nameof(IStageDrops))]
    [InlineData(nameof(IUnitNumbers))]
    [InlineData(nameof(IItemNumbers))]
    public async Task AServerWithoutAPartDoesNotStart(string part)
    {
        var refused = await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            await using var server = await TestServer.StartAsync(world.Server.Database, null, WiringServer.Content, DailyServer.AnyTime, Wiring.RealSeamsFeature.Setting, (Wiring.RealSeamsFeature.Missing, part));
        });
        Assert.Contains(part, refused.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public void NorOneInWhichNobodyHearsOfAWin() =>
        Assert.Contains(nameof(IWinReport), Assert.Throws<InvalidOperationException>(() => Seams.NeedAll(new ServiceCollection().BuildServiceProvider())).Message, StringComparison.Ordinal);

    /// <summary>
    /// Ruling R57 in the free first days: the first win of a stage counts like a paid one, the next give drops alone. One that
    /// was given up is no win. Once the days are over, and it is paid, it counts each time.
    /// </summary>
    [Fact]
    public async Task AFreeStageGivesItsEventCurrencyOnce()
    {
        using var fighter = await world.FighterAsync(ProgressServer.Now.AddDays(-1));
        using var there = fighter.On(world.Twin);
        await fighter.GiveUpAsync((await fighter.StartAsync("t_b")).Token);

        // Another fight in the same stage began before the first win, as if it were a battle on another phone.
        using var phone = world.Server.Connect(fighter.Player.Token);
        var other = Guid.NewGuid();
        await phone.Service<Shops.ITestEventFightService>().Begin(new() { Fight = other, Stage = "t_b", Paid = 0 });
        var info = await fighter.StartAsync("t_b");
        Assert.Equal(0, info.CostBack);
        var played = info.Play(WiringServer.Content);
        Assert.Equal(["battle_over", "ok"], (await TogetherAsync([() => fighter.FinishAsync(played), () => there.FinishAsync(played.Again())])).Order(StringComparer.Ordinal));
        Assert.Equal((12, 7), (await fighter.HeldAsync("flake"), await fighter.HeldAsync("dupe_token")));

        Assert.Empty((await phone.Service<Shops.ITestEventFightService>().Win(new() { Fight = other })).Lines);
        for (var wins = 2; wins <= 3; wins++)
        {
            Assert.Equal(BattleResult.Won, (await WinAsync(fighter, await fighter.StartAsync("t_b"))).Item1);
            Assert.Equal((12, 7 * wins), (await fighter.HeldAsync("flake"), await fighter.HeldAsync("dupe_token")));
        }

        await ExecuteAsync(world.Server.Database, "UPDATE players SET created_at = @at WHERE id = @me", ("me", fighter.Id), ("at", ProgressServer.Now.AddDays(-40)));
        await WinAsync(fighter, await fighter.StartAsync("t_b"));
        Assert.Equal((24, WiringServer.FullEnergy - WiringServer.StoryEnergy), (await fighter.HeldAsync("flake"), await EnergyAsync(fighter)));
    }

    /// <summary>
    /// The founder switches something off after the door was asked and before the event is: the start waits at the energy meanwhile.
    /// Nobody pays for a battle that gives less than the player was shown. A stage of the story is worth it without its event.
    /// </summary>
    [Theory]
    [InlineData("all", "", "v_wild", SwitchesErrorCodes.Maintenance)]
    [InlineData("all", "", "t_a", SwitchesErrorCodes.Maintenance)]
    [InlineData("event", "wild", "v_wild", SwitchesErrorCodes.Off)]
    [InlineData("event", "snow", "v_wild", null)]
    [InlineData("event", "snow", "t_a", null)]
    public async Task SwitchedOffInTheMiddleOfAStart(string kind, string name, string stage, string? code)
    {
        using var fighter = await world.FighterAsync();
        var before = await WiringServer.EverythingAsync(fighter);
        Task<BattleInfo> start;
        await using (var other = await world.Server.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync())
        await using (var hold = await other.BeginTransactionAsync())
        {
            await using (var take = new NpgsqlCommand("LOCK TABLE energy", other, hold)) await take.ExecuteNonQueryAsync();
            start = fighter.StartAsync(stage);
            for (var i = 0; await ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'") == 0; i++)
            {
                Assert.True(i < 400 && !start.IsCompleted, "the start never came to the energy");
                await Task.Delay(10);
            }
            await ExecuteAsync(world.Server.Database, "INSERT INTO switches (kind, name, text) VALUES (@kind, @name, 'back at noon')", ("kind", kind), ("name", name));
        }

        try
        {
            if (code is null)
            {
                var info = await start;
                Assert.Equal((WiringServer.FullEnergy - WiringServer.StoryEnergy, WiringServer.StoryEnergy), (info.Energy!.Points, info.CostBack));
                Assert.Equal(BattleResult.Won, (await WinAsync(fighter, info)).Item1);
                Assert.Equal((0, stage == "v_wild" ? 17 : 0), (await fighter.HeldAsync("flake"), await fighter.HeldAsync("wild_coin")));
                return;
            }

            var refusal = await Assert.ThrowsAsync<RpcException>(() => start);
            Assert.Equal((StatusCode.FailedPrecondition, code), (refusal.StatusCode, refusal.Status.Detail));
            var off = SwitchedOff.Of(refusal)!; // the player reads why, as from the door
            Assert.Equal((kind, name, "back at noon"), (off.Kind, off.Name, off.Text));
            Assert.Equal(before, await WiringServer.EverythingAsync(fighter));
        }
        finally
        {
            await ExecuteAsync(world.Server.Database, "UPDATE switches SET on_at = clock_timestamp() WHERE on_at IS NULL");
        }
    }

    /// <summary>What the player reads on the two screens, added up by hand, is what fights.</summary>
    [Fact]
    public async Task SameNumbersAsTheScreens()
    {
        using var fighter = await world.FighterAsync();
        using var phone = world.Server.Connect(fighter.Player.Token);
        var seen = new HashSet<(long, int, int)>();
        foreach (var (unit, sword, shield) in new[]
        {
            ("tier = 2, level = 1", "level = 1, breaks = 0", "level = 1, breaks = 0"),
            ("tier = 2, level = 37, breaks = 2, boost_hp = 40, boost_atk = 9, boost_def = 3", "level = 6, breaks = 3", "level = 2, breaks = 10"),
            ("tier = 3, level = 61, breaks = 5", "level = 10, breaks = 10", "level = 10, breaks = 0"),
        })
        {
            await SetAsync("units", fighter.Ace, unit);
            await SetAsync("equipment", fighter.Items["eq_sword"], sword);
            await SetAsync("equipment", fighter.Items["eq_shield"], shield);

            var info = await fighter.StartAsync("t_a");

            var ace = info.Units[0];
            var stats = (await phone.Service<IGrowthService>().GetGrowth(new() { UnitId = fighter.Ace })).Stats;
            var items = new[] { await NumbersAsync("eq_sword"), await NumbersAsync("eq_shield") };
            Assert.Equal(
                ((long)stats.Hp + items.Sum(item => item.Hp), (long)stats.Atk + items.Sum(item => item.Atk), (long)stats.Def + items.Sum(item => item.Def)),
                (ace.MaxHealth, ace.Attack, ace.Defense));
            Assert.Equal(items.Select(item => (item.StrengthBp, item.PowerBp, item.CooldownMs)), ace.Worn.Take(2).Select(item => (item!.StrengthBp, item.PowerBp, item.CooldownMs)));
            Assert.Null(ace.Worn[2]);
            Assert.Equal((await phone.BoxAsync()).Units.Single(one => one.Id == fighter.Ace).Tier, ace.Tier);
            var mate = (await phone.Service<IGrowthService>().GetGrowth(new() { UnitId = fighter.Mate })).Stats;
            Assert.Equal((mate.Hp, mate.Atk, mate.Def), (info.Units[1].MaxHealth, info.Units[1].Attack, info.Units[1].Defense));

            // And that is what the sim gets, not only the answer.
            var hero = BattleSamples.Begin(WiringServer.Content, info).Setup.Players[0].Unit;
            var slash = hero.ActionIn(Sim.ActionSlot.Equip1)!;
            Assert.Equal((ace.MaxHealth, (long)items[0].PowerBp, items[0].CooldownMs * 30 / 1_000), (hero.MaxHealth, slash.Hits.Sum(hit => hit.RateBp), slash.CooldownTicks));
            Assert.True(seen.Add((ace.MaxHealth, items[0].PowerBp, items[0].CooldownMs)), "the states have to differ");
            await fighter.GiveUpAsync(info.Token);
        }

        // Level 1 has 55% of its stats and 73% of its strength (config/README.md), the last level all of it.
        Assert.Contains(seen, one => one.Item2 == 657_000);
        Assert.Contains(seen, one => one.Item2 == 900_000);

        Task SetAsync(string table, long id, string what) => ExecuteAsync(world.Server.Database, $"UPDATE {table} SET {what} WHERE id = @id", ("id", id));

        async Task<ItemNumbersInfo> NumbersAsync(string item) => (await phone.Service<IEquipmentService>().GetItem(new() { ItemId = fighter.Items[item] })).Item.Numbers;
    }

    /// <summary>The app makes the same fight from the answer. Without the strength of the items it would be another one.</summary>
    [Fact]
    public async Task SameStart()
    {
        using var fighter = await world.FighterAsync();
        await ExecuteAsync(world.Server.Database, "UPDATE equipment SET level = 4, breaks = 3 WHERE player_id = @me", ("me", fighter.Id));

        var info = await fighter.StartAsync("t_b");

        Assert.Equal(info.StartHash, HashOf(info));
        Assert.Equal(info.StartHash, HashOf((await fighter.On(world.Twin).Battles.GetOpenBattle()).Battle!)); // after a restart of the app, from another server
        var played = info.Play(WiringServer.Content);
        Assert.Equal(BattleResult.Won, (await fighter.FinishAsync(played)).Result);
        info.Units[0].Worn[0]!.StrengthBp += 500;
        Assert.NotEqual(info.StartHash, HashOf(info));

        static ulong HashOf(BattleInfo info)
        {
            var (rules, setup) = BattleSamples.Begin(WiringServer.Content, info);
            return BattleFingerprint.Of(rules, setup, info.Seed);
        }
    }

    /// <summary>Two phones on two servers begin, give up and finish at the same moment.</summary>
    [Fact]
    public async Task EnergyOnce()
    {
        using var fighter = await world.FighterAsync();
        using var there = fighter.On(world.Twin);
        const int full = WiringServer.FullEnergy, cost = WiringServer.StoryEnergy;
        for (var round = 0; round < 5; round++)
        {
            Assert.Equal(["battle_still_open", "ok"], (await TogetherAsync([() => fighter.StartAsync("t_a"), () => there.StartAsync("t_a")])).Order(StringComparer.Ordinal));
            var open = (await fighter.Battles.GetOpenBattle()).Battle!;
            Assert.Equal((full - cost, cost), (await EnergyAsync(fighter), open.CostBack));

            Assert.Equal(["battle_over", "ok"], (await TogetherAsync([() => fighter.GiveUpAsync(open.Token), () => there.GiveUpAsync(open.Token)])).Order(StringComparer.Ordinal));
            Assert.Equal(full, await EnergyAsync(fighter));
        }

        // The server comes to another end than the phone: back too, and once. One request again, and one from another phone.
        var differs = (await fighter.StartAsync("t_a")).Play(WiringServer.Content);
        differs.EndHash++;
        var other = differs.Again();
        await TogetherAsync([() => fighter.FinishAsync(differs), () => there.FinishAsync(differs), () => there.FinishAsync(other)]);
        Assert.Equal((full, "differs"), (await EnergyAsync(fighter), await fighter.EndAsync(differs.Token)));

        // Fought and lost, or won: it is gone.
        var info = await fighter.StartAsync("t_a");
        Assert.Equal(full - cost, info.Energy!.Points);
        Assert.Equal((BattleResult.Won, 0), await WinAsync(fighter, info));
        Assert.Equal(full - cost, await EnergyAsync(fighter));
    }

    /// <summary>The first days are free for the story and for nothing else. What was free brings nothing back.</summary>
    [Fact]
    public async Task OnlyTheStoryIsFreeForANewPlayer()
    {
        using var fighter = await world.FighterAsync(ProgressServer.Now.AddDays(-1), "t_b", "t_c");
        foreach (var (stage, cost) in new[] { ("t_a", 0), ("t_a_hard", 0), ("n_sun", WiringServer.StoryEnergy), ("x_giant", WiringServer.GiantEnergy), ("v_wild", WiringServer.StoryEnergy) })
        {
            var info = await fighter.StartAsync(stage);
            Assert.Equal((cost, WiringServer.FullEnergy - cost), (info.CostBack, info.Energy!.Points));
            Assert.Equal(cost, await fighter.GiveUpAsync(info.Token));
            Assert.Equal(WiringServer.FullEnergy, await EnergyAsync(fighter));
        }
    }

    /// <summary>A battle that nobody ended, and whose payment is forgotten by now: a new one begins all the same.</summary>
    [Fact]
    public async Task ABattleWithoutItsPaymentLocksNobodyOut()
    {
        using var fighter = await world.FighterAsync();
        using var phone = world.Server.Connect(fighter.Player.Token);

        // Open for 8 days, and a room was paid in between.
        var old = await fighter.StartAsync("t_a");
        await BattleSamples.AgeAsync(world.Server, old.Token, TimeSpan.FromDays(8));
        world.Server.Services.GetRequiredService<DailyKnobs>().Now = ProgressServer.Now.AddDays(8);
        await phone.Service<IDailyFight>().Run(new() { Pay = Guid.NewGuid(), Cost = 1 });
        Assert.Equal(0, await PaymentsAsync(old.Token));
        var next = await fighter.StartAsync("t_a");
        Assert.Equal((old.Token, 0), (next.Closed!.Token, next.Closed.CostBack));

        // And one that is young, for whatever reason: the next start closes it, or the player gives it up.
        await ForgetAsync(next.Token);
        await BattleSamples.AgeAsync(world.Server, next.Token, TimeSpan.FromHours(1));
        var last = await fighter.StartAsync("t_a");
        Assert.Equal((next.Token, 0), (last.Closed!.Token, last.Closed.CostBack));
        await ForgetAsync(last.Token);
        Assert.Equal(0, await fighter.GiveUpAsync(last.Token));
        await fighter.StartAsync("t_a");

        Task<long> PaymentsAsync(Guid token) => ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM energy_payments WHERE fight_id = @token", ("token", token));
        Task ForgetAsync(Guid token) => ExecuteAsync(world.Server.Database, "DELETE FROM energy_payments WHERE fight_id = @token", ("token", token));
    }

    /// <summary>A stage and a boss, each for its own missions, also with two phones and a repeat. Not when it is given up.</summary>
    [Fact]
    public async Task MissionsOnce()
    {
        using var fighter = await world.FighterAsync(null, "t_b", "t_c");
        using var there = fighter.On(world.Twin);
        await fighter.GiveUpAsync((await fighter.StartAsync("t_a")).Token);
        Assert.Equal((0, 0), (await DoneAsync("today"), await DoneAsync("list_boss")));

        await TwiceAsync("t_a");
        Assert.Equal((1, 0), (await DoneAsync("today"), await DoneAsync("list_boss")));
        await TwiceAsync("x_giant");
        Assert.Equal((1, 1), (await DoneAsync("today"), await DoneAsync("list_boss")));

        async Task TwiceAsync(string stage)
        {
            var played = (await fighter.StartAsync(stage)).Play(WiringServer.Content);
            Assert.True(played.Won);
            var ends = await TogetherAsync([() => fighter.FinishAsync(played), () => there.FinishAsync(played.Again())]);
            Assert.Single(ends, "ok");
            await fighter.FinishAsync(played.Again()).ContinueWith(_ => { }, TaskScheduler.Default);
        }

        async Task<int> DoneAsync(string mission)
        {
            using var phone = world.Server.Connect(fighter.Player.Token);
            return (await phone.Service<IDailyService>().GetDaily()).Missions.Single(one => one.Id == mission).Done;
        }
    }

    /// <summary>Drops, Luck, the event, the goal, the mission and XP: in one answer and one change, however many ask for it.</summary>
    [Fact]
    public async Task EverythingOfOneWin()
    {
        using var fighter = await world.FighterAsync();
        using var there = fighter.On(world.Twin);
        await ExecuteAsync(world.Server.Database, "UPDATE units SET luck = 70 WHERE id = @mate", ("mate", fighter.Mate)); // two slots, and the highest counts, wherever it stands
        var info = await fighter.StartAsync("t_b");
        var played = info.Play(WiringServer.Content);
        Assert.True(played.Won);
        var before = await WiringServer.EverythingAsync(fighter);

        // Something fails at the end: nothing of it stays, and the same request works afterwards.
        await ExecuteAsync(world.Server.Database, "ALTER TABLE wallet_ledger ADD CONSTRAINT t067_broken CHECK (item <> 'flake') NOT VALID");
        try
        {
            await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => fighter.FinishAsync(played));
            Assert.Equal(before.Split('\n'), (await WiringServer.EverythingAsync(fighter)).Split('\n'));
            Assert.Equal("open", await fighter.EndAsync(info.Token));
        }
        finally
        {
            await ExecuteAsync(world.Server.Database, "ALTER TABLE wallet_ledger DROP CONSTRAINT t067_broken");
        }

        // Five phones on two servers, all with a request of their own.
        FinishBattleReply? won = null;
        FinishBattleRequest? first = null;
        var ends = await TogetherAsync(Enumerable.Range(0, 5).Select(i => (Func<Task>)(async () =>
        {
            var request = played.Again();
            var answer = await (i % 2 == 0 ? fighter : there).FinishAsync(request);
            (won, first) = (answer, request);
        })));
        Assert.Single(ends, "ok");

        // Seven tokens and an item from its own tables, twice 11 teeth from Luck, 9 teeth for the goal, and two flakes for each of 6 points of energy.
        Assert.Equal((BattleResult.Won, 0), (won!.Result, won.CostBack));
        Assert.Equal("Goods dupe_token 7, Goods flake 12, Goods ma_tooth 31, Item eq_1 1", Show(won.Received));
        Assert.Equal(("Currency dupe_token 7, Equipment eq_1 1", "Material ma_tooth 11, Material ma_tooth 11", true, 0), (DropContent.Show(won.Loot!.Own), DropContent.Show(won.Loot.Luck), won.Loot.GotMain, won.Loot.ClearsWithoutMain));
        Assert.Equal([fighter.Ace, fighter.Mate], won.Units.Select(unit => unit.Id));

        var after = await WiringServer.EverythingAsync(fighter);
        Assert.Equal((7, 12, 31), (await fighter.HeldAsync("dupe_token"), await fighter.HeldAsync("flake"), await fighter.HeldAsync("ma_tooth")));
        Assert.Equal("1 1 1 1 1", await ScalarAsync<string>(world.Server.Database,
            """
            SELECT concat_ws(' ', (SELECT count(*) FROM equipment WHERE player_id = @me AND item = 'eq_1'), (SELECT count(*) FROM drop_clears WHERE player_id = @me),
                (SELECT count(*) FROM event_fights WHERE player_id = @me AND paid_at IS NOT NULL), (SELECT count(*) FROM progress_goals WHERE player_id = @me),
                (SELECT count(*) FROM progress_stages WHERE player_id = @me AND stage = 't_b' AND won_at IS NOT NULL))
            """, ("me", fighter.Id)));
        // Both had none: a level takes 40, the next one more.
        Assert.Equal(WiringServer.UnitXp, await XpAsync(fighter.Ace));
        Assert.Equal(WiringServer.UnitXp, await XpAsync(fighter.Mate));

        // The answer got lost: the same one again, from the other server, and nothing moves. A new battle has nothing to do with it.
        var again = await there.FinishAsync(first!);
        Assert.Equal((Show(won.Received), won.Loot.GotMain), (Show(again.Received), again.Loot!.GotMain));
        await BoxSamples.RefusedAsync(BattleErrorCodes.Over, () => there.FinishAsync(played.Again()));
        Assert.Equal(after, await WiringServer.EverythingAsync(fighter));

        // The goal is paid once for ever, all the rest for each win.
        var second = await fighter.StartAsync("t_b");
        Assert.Equal("Goods dupe_token 7, Goods flake 12, Goods ma_tooth 22, Item eq_1 1", Show((await fighter.FinishAsync(second.Play(WiringServer.Content))).Received));

        static string Show(Received got) => string.Join(", ", got.Lines.GroupBy(line => $"{line.As} {line.Id}").Select(line => $"{line.Key} {line.Sum(one => one.Count)}").Order(StringComparer.Ordinal));

        async Task<int> XpAsync(long unit)
        {
            using var phone = world.Server.Connect(fighter.Player.Token);
            var row = (await phone.BoxAsync()).Units.Single(one => one.Id == unit);
            return row.Xp + GrowthBook.Of(BattleSamples.Load(WiringServer.Content)).Rules.TotalXp(row.Level);
        }
    }

    /// <summary>The XP of a win brings a unit to its cap, and what that opens is open with the same win, not with the next one.</summary>
    [Fact]
    public async Task WhatTheXpOfAWinOpensIsOpenWithIt()
    {
        using var fighter = await world.FighterAsync();
        using (var phone = world.Server.Connect(fighter.Player.Token)) await phone.GiveAsync(Gift.Unit("w_king", 1));
        // The newest: the free summon can have given one too.
        var king = (await BattleSamples.IdsAsync(world.Server, fighter.Id, "(SELECT * FROM units WHERE unit = 'w_king' ORDER BY id DESC LIMIT 1) AS u", "unit"))["w_king"];
        var rules = GrowthBook.Of(BattleSamples.Load(WiringServer.Content)).Rules;
        var cap = rules.LevelCapOf(Game.Server.Growth.UnitTier.Ascended);
        await ExecuteAsync(world.Server.Database, "UPDATE units SET tier = 4, level = @level, xp = @xp WHERE id = @king",
            ("level", cap - 1), ("xp", rules.TotalXp(cap) - rules.TotalXp(cap - 1) - 1), ("king", king));
        Assert.Equal(0, await OpenAsync());

        var team = fighter with { Mate = king };
        var won = await team.FinishAsync((await team.StartAsync("t_a")).Play(WiringServer.Content));

        Assert.Equal((king, cap), (won.Units[1].Id, won.Units[1].Level));
        Assert.Equal(1, await OpenAsync());

        Task<long> OpenAsync() => ScalarAsync<long>(world.Server.Database, "SELECT count(*) FROM progress_features WHERE player_id = @me AND feature = 'Ascension'", ("me", fighter.Id));
    }

    /// <summary>Whatever the start is refused for, the player has what there was before.</summary>
    [Fact]
    public async Task RefusedStartCostsNothing()
    {
        using var fighter = await world.FighterAsync();
        await RefusedAsync(StatusCode.FailedPrecondition, ProgressErrorCodes.StageClosed, "t_c"); // not open yet
        await RefusedAsync(StatusCode.FailedPrecondition, ProgressErrorCodes.NotToday, "n_moon");
        await RefusedAsync(StatusCode.FailedPrecondition, EventsErrorCodes.Over, "v_fair");
        await RefusedAsync(StatusCode.NotFound, ErrorCodes.NotFound, "v_lost"); // of an event of which nobody knows the time, so it has no page

        using (var phone = world.Server.Connect(fighter.Player.Token))
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => phone.Service<IDropService>().GetStageDrops(new() { StageId = "v_lost" }).ResponseAsync);

        // A config went live whose odds nobody can work out.
        var knobs = DropContent.Knobs(world.Server);
        knobs.Terms = config => DropContent.Terms(config) with { Of = _ => new(null, null) };
        await RefusedAsync(StatusCode.NotFound, ErrorCodes.NotFound, "t_b");
        Assert.Contains(world.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("t_b", StringComparison.Ordinal));
        knobs.Terms = DropContent.Terms;

        // Too little energy.
        for (var left = WiringServer.FullEnergy; left >= WiringServer.StoryEnergy; left -= WiringServer.StoryEnergy)
            Assert.Equal(BattleResult.Won, (await WinAsync(fighter, await fighter.StartAsync("t_a"))).Item1);
        await RefusedAsync(StatusCode.FailedPrecondition, DailyErrorCodes.NotEnoughEnergy, "t_a");

        // The same with an old battle that the start would have closed: it stays, with its energy.
        world.Reset();
        using var other = await world.FighterAsync();
        var open = await other.StartAsync("t_a");
        await BattleSamples.AgeAsync(world.Server, open.Token, TimeSpan.FromHours(1));
        var before = await WiringServer.EverythingAsync(other);
        await BoxSamples.RefusedAsync(EventsErrorCodes.Over, () => other.StartAsync("v_fair"));
        Assert.Equal((before, "open"), (await WiringServer.EverythingAsync(other), await other.EndAsync(open.Token)));
        Assert.Equal(WiringServer.StoryEnergy, await other.GiveUpAsync(open.Token));

        async Task RefusedAsync(StatusCode status, string code, string stage)
        {
            var before = await WiringServer.EverythingAsync(fighter);
            await Refusal.IsAsync(status, code, () => fighter.StartAsync(stage));
            Assert.Equal(before, await WiringServer.EverythingAsync(fighter));
        }
    }

    private static async Task<(BattleResult, int)> WinAsync(Fighter fighter, BattleInfo info)
    {
        var answer = await fighter.FinishAsync(info.Play(WiringServer.Content));
        return (answer.Result, answer.CostBack);
    }

    private static async Task<int> EnergyAsync(Fighter fighter)
    {
        using var phone = fighter.Server.Connect(fighter.Player.Token);
        return (await phone.Service<IDailyService>().GetDaily()).Energy.Points;
    }
}
