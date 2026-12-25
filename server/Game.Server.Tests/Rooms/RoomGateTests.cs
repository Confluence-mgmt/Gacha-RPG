using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Rooms;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Summon;
using Game.Sim;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Rooms;

/// <summary>What a player must have reached for a raid, raids that belong to another feature, and the switch.</summary>
[Collection(ServerTests.Name)]
public sealed class RoomGateTests(PostgresFixture postgres)
{
    /// <summary>The real door of Progress/, with a story and with raids. No stand-in would see that it lets nobody into a raid.</summary>
    [Fact]
    public async Task ARaidIsOpenForWhoeverUnlockedItAndOnlyInARoom()
    {
        await using var server = await RoomServer.StartAsync(postgres, ProgressServer.Content, (ProgressServer.Setting, "odd"));
        server.Server.Knobs().Dice = ProgressServer.High;
        RoomPlayer[] players = [await server.PlayerAsync(bare: true), await server.PlayerAsync(bare: true)];
        var (ann, bob) = (players[0], players[1]);
        using var walker = new Walker(server.Server, ann.Account);
        using var other = new Walker(server.Server, bob.Account);
        await walker.ToAsync(SessionStep.LaterStages);
        await walker.WinAsync("t_b");
        await LockedAsync(ann); // no co-op yet
        await walker.RankAsync(6);
        await LockedAsync(ann); // no Giant Bosses yet
        await walker.WinAsync("t_c");
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("king")));
        await server.UntilAsync(() => ann.Room is not null);

        // A guest needs the same, but hears it only when there is such a room.
        var code = ann.Room!.Code;
        Assert.NotEqual(RoomsErrorCodes.NoRoom, await bob.AskAsync(hub => hub.Join(bob.Code(code))));
        Assert.Equal(RoomsErrorCodes.NoRoom, await bob.AskAsync(hub => hub.Join(bob.Code("ZZZZZZ"))));
        await other.ToAsync(SessionStep.LaterStages);
        await other.WinAsync("t_b");
        await other.RankAsync(6);
        Assert.Equal(ProgressErrorCodes.FeatureLocked, await bob.AskAsync(hub => hub.Join(bob.Code(code))));
        await other.WinAsync("t_c");
        server.Knobs.Move(30_000);
        await bob.DoAsync(hub => hub.Join(bob.Code(code)));
        foreach (var player in players) await player.ChooseAsync();
        await server.FightAsync(players);
        Assert.All(players, player => Assert.Null(player.Wrong));

        // Nobody fights it alone, whatever they have reached.
        using var fighter = await walker.FighterAsync();
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => fighter.StartAsync("r_king"));

        // And no other stage gets in by the way of the rooms.
        await using var scope = server.Server.Services.CreateAsyncScope();
        var (gate, stages) = (scope.ServiceProvider.GetRequiredService<IRoomGate>(), scope.ServiceProvider.GetRequiredService<GameConfig>().Tables.StageTable);
        foreach (var stage in new[] { "t_a", "x_giant", "v_fair" })
            Assert.Equal(ErrorCodes.NotFound, (await Assert.ThrowsAsync<RefusedException>(() => BoxSamples.ChangeAsync(server.Server, ann.Id, (_, change, _) => gate.EnterAsync(change, stages.FindById(stage))))).Message);

        async Task LockedAsync(RoomPlayer player) => Assert.Equal(ProgressErrorCodes.FeatureLocked, await player.AskAsync(hub => hub.Create(player.NewRoom("king"))));
    }

    /// <summary>It is asked again for everybody at the start, and the host learns no more of the others than that there is a reason.</summary>
    [Fact]
    public async Task SomebodyWhoHasNotUnlockedItKeepsTheRaidClosed()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_rats", ann, bob);
        Knobs.Of(bob.Id).Closed = "st_tough";
        Assert.Equal(RoomsErrorCodes.SomebodyLocked, await ann.AskAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "r_tough" })));
        Assert.Equal(RoomsErrorCodes.OnlyHost, await bob.AskAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "r_tough" })));
        Assert.Equal("r_rats", server.Room(ann)!.Raid);

        foreach (var (who, code) in new[] { (bob, RoomsErrorCodes.SomebodyLocked), (ann, "test_closed") })
        {
            Knobs.Of(bob.Id).Closed = "";
            Knobs.Of(who.Id).Closed = "st_rats";
            await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Lobby && ann.Room.Seats.All(seat => !seat.Ready));
            await server.ReadyAsync(players);
            await server.PassAsync(3_100);
            await server.UntilAsync(() => ann.Room!.Problem == code, what: code);
        }
        Assert.Equal(RoomServer.FullEnergy, await ann.EnergyAsync());
    }

    /// <summary>A switch keeps new fights from beginning. What is running goes on and is paid.</summary>
    [Fact]
    public async Task ASwitchStopsNewFightsOnly()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        var (ann, bob, cid) = (players[0], players[1], players[2]);
        await server.RoomAsync("r_rats", ann);
        await server.RoomAsync("r_rats", bob);
        await server.FightAsync(ann);
        server.Knobs.Off = "test_off";
        Assert.Equal("test_off", await cid.AskAsync(hub => hub.Create(cid.NewRoom("r_rats"))));
        await bob.ReadyAsync();
        await server.PassAsync(3_100);
        await server.UntilAsync(() => bob.Room!.Problem == "test_off");
        await server.ToTheEndAsync(ann);
        Assert.Equal((RoomOutcome.Won, RoomServer.FullEnergy), (ann.Reward!.Outcome, await bob.EnergyAsync()));
    }

    /// <summary>A raid with rules, limits and rewards of its own, from the door to the results.</summary>
    [Fact]
    public async Task AFeatureCanHaveARaidOfItsOwn()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var mine = new TestRaids("r_rats");
        server.Knobs.Raids = mine;
        var players = await server.PlayersAsync(3);
        var (ann, bob, cid) = (players[0], players[1], players[2]);
        foreach (var player in players) player.RaidRules["half"] = Half;
        mine.Closed[ann.Id] = "test_not_yet";
        Assert.Equal("test_not_yet", await ann.AskAsync(hub => hub.Create(ann.NewRoom("r_rats"))));
        mine.Closed.Clear();
        mine.Closed[cid.Id] = "test_not_you";
        var code = await server.RoomAsync("r_rats", ann, bob);
        Assert.Equal("test_not_you", await cid.AskAsync(hub => hub.Join(cid.Code(code))));

        // It fails in the change of the host: nobody paid, and nothing of it is left.
        mine.Fails = "test_full";
        await server.ReadyAsync(ann, bob);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => ann.Room!.Problem == "test_full");
        Assert.Equal((RoomServer.FullEnergy, 0L), (await ann.EnergyAsync(), await ann.HasAsync("test_mark")));
        mine.Fails = null;

        await server.FightAsync(ann, bob);
        Assert.Equal(["half"], bob.Fight!.Rules);
        Assert.Equal((null, null), (ann.Wrong, bob.Wrong)); // the phones made the same fight, with the rule
        await server.PassAsync(200);
        await ann.TapAsync();
        await server.ToTheEndAsync(ann, bob);
        Assert.Equal((null, null), (ann.Wrong, bob.Wrong));
        Assert.Equal((7, 7), (ann.Reward!.Raid!.WinsOfWeek, (await bob.LastAsync())!.Reward!.Raid!.WinsOfWeek));
        Assert.Equal((true, false), (mine.Wins[ann.Id].Acted, mine.Wins[bob.Id].Acted));
        Assert.Equal((ann.Reward.Fight, "r_rats", 0, false), (mine.Wins[bob.Id].Fight, mine.Wins[bob.Id].Raid, mine.Wins[bob.Id].IdleWinsBefore, mine.Wins[bob.Id].Halved));
        Assert.Equal((1L, 103L), (await ann.HasAsync("test_mark"), await ann.HasAsync("ma_tooth"))); // the drops of the stage come by themselves

        // Another raid is no business of it.
        server.Knobs.Move(30_000);
        await cid.DoAsync(hub => hub.Create(cid.NewRoom("r_tough")));
    }

    /// <summary>The weekly raid is not one more open boss while nobody has brought its rules along.</summary>
    [Fact]
    public async Task AWeeklyRaidThatNobodyHasIsClosed()
    {
        var files = RoomServer.Files.Select(file => file.File != "enemies" ? file : (file.File, file.Text.Replace("\"id\": \"e_tough\",", "\"id\": \"e_tough\", \"kind\": \"weekly_raid\",", StringComparison.Ordinal))).ToArray();
        await using var server = await RoomServer.StartAsync(postgres, TestConfig.With(files));
        var ann = await server.PlayerAsync();
        Assert.Equal(RoomsErrorCodes.RaidClosed, await ann.AskAsync(hub => hub.Create(ann.NewRoom("r_tough"))));
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats")));
        Assert.Equal(RoomsErrorCodes.RaidClosed, await ann.AskAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "r_tough" })));
        server.Knobs.Raids = new TestRaids("r_tough");
        await ann.DoAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "r_tough" }));
    }

    private static BattleSetup Half(BattleSetup setup) => setup with { Players = [.. setup.Players.Select(unit => unit with { ContentBp = unit.ContentBp / 2 })] };

    /// <summary>A feature as T-061 has it, but small.</summary>
    private sealed class TestRaids(string raid) : IRoomRaids
    {
        public Dictionary<Guid, string> Closed { get; } = [];

        public string? Fails { get; set; }

        public System.Collections.Concurrent.ConcurrentDictionary<Guid, RoomRaidWin> Wins { get; } = [];

        public bool Has(string id) => id == raid;

        public Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, string id, CancellationToken cancel)
        {
            using var ask = command("SELECT 1");
            return Task.FromResult(Closed.GetValueOrDefault((Guid)ask.Parameters["me"].Value!));
        }

        public Task<RoomRaidRules> RulesAsync(FightOrder order, CancellationToken cancel) => Task.FromResult(new RoomRaidRules(["half"], Half, order.FightId));

        public async Task BeginAsync(Change change, FightOrder order, RoomRaidRules rules)
        {
            Assert.Equal((order.Payer, order.FightId), (change.PlayerId, rules.Mine));
            await using var write = change.Command("INSERT INTO wallet (player_id, item, amount) VALUES (@me, 'test_mark', 1)");
            await write.ExecuteNonQueryAsync(change.Cancel);
            if (Fails is { } code) throw new RefusedException(StatusCode.FailedPrecondition, code);
        }

        public Task<RoomRaidReward?> WonAsync(Change change, IChangeRequest request, RoomRaidWin win) =>
            Wins.TryAdd(change.PlayerId, win) ? Task.FromResult<RoomRaidReward?>(new() { Full = true, WinsOfWeek = 7 }) : throw new InvalidOperationException("twice");
    }
}
