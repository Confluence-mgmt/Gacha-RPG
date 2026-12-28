using Game.Config;
using Game.Contracts;
using Game.Server.Rooms;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Rooms;
using Game.Sim;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;
using Feature = Game.Server.Progress.Feature;
using UnitTier = Game.Server.Growth.UnitTier;

namespace Game.Server.Tests.Progress;

/// <summary>T-224, with /config as it is and no double: a line in raids.json gives a giant a room, and does not take the fight alone away.</summary>
[Collection(ServerTests.Name)]
public sealed class GiantAloneTests(PostgresFixture postgres)
{
    private const string Giant = "fire_giant_advanced";

    private static readonly GameConfig Shipped = ConfigLoader.Load(TestConfig.Shipped);

    /// <summary>/config has no mission yet that counts bosses or rooms, but the server reports both. Here are two that listen.</summary>
    private static ConfigFiles Counting { get; } = TestConfig.Quiet.With("missions", TestConfig.Quiet.Text("missions")!.Replace("\"missions\": [", """
        "missions": [
            { "id": "test_boss", "period": "once", "counts": "boss_won", "goal": 9, "rewards": [{ "kind": "currency", "id": "gold", "count": 1 }] },
            { "id": "test_coop", "period": "once", "counts": "coop_won", "goal": 9, "rewards": [{ "kind": "currency", "id": "gold", "count": 1 }] },
        """, StringComparison.Ordinal));

    /// <summary>Done when 1. Alone it costs, gives and counts what the same fight in a room does, but for the word that somebody was with him.</summary>
    [Fact]
    public async Task TheGiantCanBeFoughtAlone()
    {
        await using var world = await UnlockWorld.StartAsync(postgres, Counting);
        var database = world.Server.Database;
        using var player = await UnlockWorld.PlayerAsync(world, UnlockWorld.AllBut(Feature.GiantBosses, Feature.Coop));
        var team = await TeamAsync(player);

        var before = await player.EverythingAsync();
        await Refusal.IsAsync(StatusCode.FailedPrecondition, ProgressErrorCodes.FeatureLocked, () => StartAsync(world, player, Giant, team));
        Assert.Equal(before, await player.EverythingAsync());

        // Co-op stays closed: alone he needs nobody.
        await player.OpenAsync(Feature.GiantBosses);
        var won = await WinAloneAsync(world, player, team);
        var alone = await CountedAsync(database, player.Id);
        Assert.Equal((1, 0, 1), (alone.Bosses, alone.Together, alone.Clears));

        await player.OpenAsync(Feature.Coop);
        var phone = await player.InRoomsAsync(team);
        await world.RoomAsync(Giant, phone);
        do
        {
            await FillAsync(database, player.Id);
            if (phone.Reward is not null) await AgainAsync(world, phone);
            await world.FightAsync(phone);
            await world.ToTheEndAsync(phone);
        } while (phone.Reward!.Outcome != RoomOutcome.Won);
        var both = await CountedAsync(database, player.Id);
        Assert.Equal((2, 1, 2), (both.Bosses, both.Together, both.Clears));

        // The same price, the same XP, the same tables: neither way is the better one to farm.
        var energy = Shipped.Tables.StageTable.FindById(Giant).Energy;
        Assert.Equal($"{energy} {energy}", await ScalarAsync<string>(database, "SELECT concat_ws(' ', min(paid), max(paid)) FROM energy_payments WHERE player_id = @me", ("me", player.Id)));
        Assert.Equal(won.Rank!.Gained, phone.Reward.Rank!.Gained);
        Assert.Null(phone.Reward.Raid);
        var stage = Shipped.Tables.StageTable.FindById(Giant);
        var drops = stage.Drops.Append(stage.LuckTable!).SelectMany(id => Shipped.Tables.DropTable.FindById(id).Entries).Select(entry => entry.Reward.Id).ToHashSet();
        Assert.All(won.Loot!.Own.Concat(won.Loot.Luck).Concat(phone.Reward.Loot!.Own).Concat(phone.Reward.Loot.Luck), drop => Assert.Contains(drop.Id, drops));
        // Nothing of the Weekly Raid is written by either.
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT (SELECT count(*) FROM weekly_raid_weeks WHERE player_id = @me) + (SELECT count(*) FROM weekly_raid_fights WHERE player_id = @me)", ("me", player.Id)));
    }

    /// <summary>All that a line in raids.json gives beyond the drops of its stage belongs to the Weekly Raid, and that one lets nobody in alone.</summary>
    [Fact]
    public async Task WhatOnlyARoomGivesNobodyGetsAlone()
    {
        await using var world = await UnlockWorld.StartAsync(postgres, TestConfig.Quiet);
        using var player = await UnlockWorld.PlayerAsync(world, UnlockWorld.AllBut());
        var team = await TeamAsync(player);
        foreach (var raid in Shipped.Tables.RaidTable.All)
        {
            var isWeekly = RoomDoor.IsWeekly(Shipped, Shipped.Tables.StageTable.FindById(raid.Stage));
            Assert.True(isWeekly || raid is { Always: null, Full: null, Crystals: null, Frame: null }, $"{raid.Id} gives more in a room, and can be fought alone");
            if (!isWeekly) continue;
            var before = await player.EverythingAsync();
            await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => StartAsync(world, player, raid.Stage, team));
            Assert.Equal(before, await player.EverythingAsync());
        }
    }

    private static async Task<long[]> TeamAsync(UnlockPlayer player)
    {
        var team = new List<long>();
        foreach (var kind in new[] { "u01", "u02", "u04", "u05" }) team.Add(await player.UnitAsync(UnitTier.Awakened, 90, kind, breaks: 5));
        return [.. team];
    }

    private static async Task<BattleInfo> StartAsync(RoomServer world, UnlockPlayer player, string stage, long[] team) => await player.Phone.Service<IBattleService>()
        .StartBattle(new() { RequestId = Guid.NewGuid(), Stage = stage, Units = team, ConfigHash = world.Hash, SimVersion = SimInfo.Version });

    /// <summary>On auto, until it is won: the dice are those of the server.</summary>
    private static async Task<FinishBattleReply> WinAloneAsync(RoomServer world, UnlockPlayer player, long[] team)
    {
        for (var tries = 0; tries < 10; tries++)
        {
            await FillAsync(world.Server.Database, player.Id);
            var info = await StartAsync(world, player, Giant, team);
            await BattleSamples.AgeAsync(world.Server, info.Token, TimeSpan.FromMinutes(10));
            var battle = BattleSamples.Create(world.Played, info);
            while (battle.State.Outcome == BattleOutcome.Running) battle.Step();
            var won = battle.State.Outcome == BattleOutcome.Victory;
            var reply = await player.Phone.Service<IBattleService>().FinishBattle(new()
            {
                RequestId = Guid.NewGuid(),
                Token = info.Token,
                Taps = [],
                Won = won,
                Ticks = battle.State.Tick,
                EndHash = battle.StateHash(),
                AppVersion = "1.2.3-test",
            });
            Assert.Equal(won ? BattleResult.Won : BattleResult.Lost, reply.Result);
            if (won) return reply;
        }
        throw new InvalidOperationException("the strongest team there is lost ten times");
    }

    private static async Task AgainAsync(RoomServer world, RoomPlayer phone)
    {
        await phone.DoAsync(hub => hub.PlayAgain(RoomPlayer.Plain));
        await world.UntilAsync(() => phone.Room!.Stage == RoomStage.Lobby, what: "the lobby again");
    }

    /// <summary>Every try has the energy it needs.</summary>
    private static Task FillAsync(string database, Guid player) => ExecuteAsync(database, "UPDATE energy SET points = 100 WHERE player_id = @me", ("me", player));

    /// <summary>What the missions have counted, and the clears of the giant that count towards its main item.</summary>
    private static async Task<(int Bosses, int Together, int Clears)> CountedAsync(string database, Guid player)
    {
        return (await DoneAsync("test_boss"), await DoneAsync("test_coop"),
            await ScalarAsync<int>(database, "SELECT clears FROM drop_counters WHERE player_id = @me AND stage = @stage", ("me", player), ("stage", Giant)));

        Task<int> DoneAsync(string mission) => ScalarAsync<int>(database, "SELECT coalesce(max(done), 0) FROM missions WHERE player_id = @me AND mission = @mission", ("me", player), ("mission", mission));
    }
}
