using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Growth;
using Game.Server.Progress;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Progress;
using Game.Sim;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.Growth.Grower;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Growth;

/// <summary>Nobody is Ascended at the launch (R79). The tier is still there, for later and for whoever has it already.</summary>
public sealed partial class GrowthTests
{
    /// <summary>T-143, done when 5: everything is in place. With a config that opens the tier, the step, the price, the saved value and the message work as they are.</summary>
    [Fact]
    public async Task AscendedStillWorks()
    {
        await using var server = await ShippedAsync(await postgres.NewDatabaseAsync(), TestConfig.WithAscension(TestConfig.Quiet));
        using var walker = new Walker(server, await server.NewPlayerAsync());
        var hero = await AscendAsync(walker);
        Assert.Equal((4, 120, 7), (hero.Unit.Tier, hero.LevelCap, hero.MaxBreaks));
        Assert.Null(hero.NextTier);
        Assert.Equal((short)4, await ScalarAsync<short>(server.Database, "SELECT tier FROM units WHERE id = @id", ("id", hero.Unit.Id)));
        // The feature has opened at level 90, and the app hears of it.
        Assert.True((await walker.LookAsync()).Unlocks.Single(row => row.What == Game.Contracts.Unlock.Ascension).Open);
        Assert.True(await FightAsync(walker, hero.Unit.Id));
    }

    /// <summary>T-143, done when 6: a hero that ascended before, on a server with the config of the launch. It keeps the tier, the level, the breaks and its strength, grows on to its own ends and fights.</summary>
    [Fact]
    public async Task OldAscendedHero()
    {
        var database = await postgres.NewDatabaseAsync();
        TestPlayer player;
        GrowthInfo before;
        await using (var old = await ShippedAsync(database, TestConfig.WithAscension(TestConfig.Quiet)))
        {
            player = await old.NewPlayerAsync();
            using var there = new Walker(old, player);
            before = await AscendAsync(there);
            await there.Phone.GiveAsync(Gift.Goods("break_stone", 1));
        }

        await using var server = await ShippedAsync(database, TestConfig.Quiet);
        using var walker = new Walker(server, player);
        var growth = walker.Phone.Service<IGrowthService>();
        var id = before.Unit.Id;
        var now = await growth.GetGrowth(new() { UnitId = id });
        Assert.Equal((Text(before.Unit), Text(before.Stats)), (Text(now.Unit), Text(now.Stats)));
        Assert.Equal((4, 120, 7, 5), (now.Unit.Tier, now.LevelCap, now.MaxBreaks, now.Unit.Breaks));
        Assert.Null(now.NextTier);

        // Two breaks are left, although an awakened one ends at five: a copy that comes now is a break and no tokens.
        Assert.Equal(0, now.TokensForDuplicate);
        var food = await GiveUnitAsync(walker, 1);
        var broken = new LimitBreakRequest { RequestId = Guid.NewGuid(), UnitId = id, With = BreakWith.Duplicate, Duplicates = [food], Stones = 1 };
        broken.Seen = (await growth.GetLimitBreakPreview(broken)).Seen;
        now = (await growth.LimitBreak(broken)).Now;
        Assert.Equal((7, 10), (now.Unit.Breaks, now.TokensForDuplicate));
        Assert.Equal(ReceivedAs.UnitAsTokens, (await walker.Phone.GiveAsync(Gift.Unit("u01", 1))).Lines.Single().As);

        // From 90 on only battles give levels, and they still do.
        await BoxSamples.ChangeAsync(server, player.Id, (box, change, request) => box.SaveAsync(change, request, "Test", id, new GrowthState(Server.Growth.UnitTier.Ascended, 119, 0, 7, now.Unit.Luck, None)));
        Assert.True(await FightAsync(walker, id));
        now = await growth.GetGrowth(new() { UnitId = id });
        Assert.True(now.Unit is { Level: 119, Xp: > 0 } or { Level: 120 }, $"level {now.Unit.Level}, {now.Unit.Xp} XP");
        Assert.True(now.Stats.Atk > before.Stats.Atk);
        // It is not said to the app, and what was written down for the day it opens is still there.
        Assert.DoesNotContain((await walker.LookAsync()).Unlocks, row => row.What == Game.Contracts.Unlock.Ascension);
        Assert.Equal(1, await ScalarAsync<long>(database, "SELECT count(*) FROM progress_features WHERE player_id = @me AND feature = 'Ascension'", ("me", player.Id)));
    }

    /// <summary>Nothing in it is a double, and the numbers are those of these files.</summary>
    private static Task<TestServer> ShippedAsync(string database, ConfigFiles files) =>
        TestServer.StartAsync(database, DailyServer.AnyTime, Wiring.RealSeamsFeature.Setting, ("Game:ConfigFolder", TestConfig.Write(files)));

    private static async Task<long> GiveUnitAsync(Walker walker, int luck) => (await walker.Phone.GiveAsync(Gift.Unit("u01", luck))).Lines.Single().Unit!.Id;

    /// <summary>A u01 that is awakened, at level 90 with 5 breaks, and takes the last step for its price.</summary>
    private static async Task<GrowthInfo> AscendAsync(Walker walker)
    {
        await walker.PassAsync(SessionStep.AgeQuestion);
        await walker.PassAsync(SessionStep.OpeningFight);
        await walker.PassAsync(SessionStep.StoryScene);
        await walker.ChooseAsync("u01");
        await walker.DrawAsync();
        await walker.KeepAsync();
        var id = await GiveUnitAsync(walker, 1);
        await BoxSamples.ChangeAsync(walker.Server, walker.Id, (box, change, request) => box.SaveAsync(change, request, "Test", id, new GrowthState(Server.Growth.UnitTier.Awakened, 90, 0, 5, 1, None)));
        Assert.Contains(Game.Contracts.Unlock.Ascension, (await walker.OpenAsync()).Opened);
        var growth = walker.Phone.Service<IGrowthService>();
        var now = await growth.GetGrowth(new() { UnitId = id });
        var needs = now.NextTier!.Ways.Single().Needs;
        Assert.Equal((TierCall.Ascend, true), (now.NextTier.Call, needs.Any(need => need.Item == "raid_core")));
        await walker.Phone.GiveAsync([.. needs.Select(need => Gift.Goods(need.Item, need.Count))]);
        now = await growth.GetGrowth(new() { UnitId = id });
        return (await growth.Ascend(new() { RequestId = Guid.NewGuid(), UnitId = id, Seen = now.Seen })).Now;
    }

    /// <summary>A real battle of stage 1-1 from the start to the win that the server believes.</summary>
    /// <returns>Whether the hero has super_arts, as the sim has it.</returns>
    private static async Task<bool> FightAsync(Walker walker, long hero)
    {
        var battles = walker.Phone.Service<IBattleService>();
        var info = await battles.StartBattle(new()
        {
            RequestId = Guid.NewGuid(),
            Stage = "s1_1",
            Units = [hero],
            ConfigHash = walker.Server.Services.GetRequiredService<Game.Server.Configs.ServerConfig>().LiveHash.ToString(),
            SimVersion = Sim.SimInfo.Version,
        });
        Assert.Equal(4, info.Units.Single().Tier);
        await BattleSamples.AgeAsync(walker.Server, info.Token, TimeSpan.FromMinutes(10));
        var folder = ("", walker.Server.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>()["Game:ConfigFolder"]!);
        var (_, setup) = BattleSamples.Begin(folder, info);
        var battle = BattleSamples.Create(folder, info);
        Assert.Equal(300_000, battle.State.Units[0].Gauge.MaxMilli);
        while (battle.State.Outcome == BattleOutcome.Running) battle.Step();
        Assert.Equal(BattleOutcome.Victory, battle.State.Outcome);
        await battles.FinishBattle(new()
        {
            RequestId = Guid.NewGuid(),
            Token = info.Token,
            Taps = [],
            Won = true,
            Ticks = battle.State.Tick,
            EndHash = battle.StateHash(),
            AppVersion = "1.2.3-test",
        });
        return setup.Players[0].Unit.ActionIn(ActionSlot.SuperArts) is not null;
    }
}
