using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Rooms;
using Game.Server.Shops;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Shops;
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
    public async Task ARaidIsOpenForWhoeverUnlockedIt()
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
        await LockedAsync(ann); // no Giant Bosses yet, and not alone either
        using (var early = await walker.FighterAsync()) await Refusal.IsAsync(StatusCode.FailedPrecondition, ProgressErrorCodes.FeatureLocked, () => early.StartAsync("r_king"));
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

        // A Giant Boss can be fought alone too (T-224). This was refused before, and the app offered it all the same.
        using var fighter = await walker.FighterAsync();
        Assert.Equal("r_king", (await fighter.StartAsync("r_king")).Stage);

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

    /// <summary>13.4 and R52: switched off between opening the room and the start. Nobody paid, the room stays, all read the text. What is running goes on.</summary>
    [Theory]
    [InlineData(SwitchKinds.All, "", SwitchesErrorCodes.Maintenance)]
    [InlineData(SwitchKinds.Feature, "Rooms", SwitchesErrorCodes.Off)]
    [InlineData(SwitchKinds.Event, "fair", SwitchesErrorCodes.Off)]
    public async Task ASwitchStopsNewFightsOnly(string kind, string name, string code)
    {
        await using var server = await RoomServer.StartAsync(postgres, ShopKnobs.Start(Fair()));
        var players = await server.PlayersAsync(4);
        var (ann, bob, cid, dan) = (players[0], players[1], players[2], players[3]);
        await server.RoomAsync("r_rats", ann);
        await server.RoomAsync("r_rats", bob, cid);
        await server.FightAsync(ann);
        await ExecuteAsync(server.Server.Database, "INSERT INTO switches (kind, name, text) VALUES (@kind, @name, 'Back at 3')", ("kind", kind), ("name", name));

        var refused = await dan.Hub.Create(dan.NewRoom("r_rats"));
        Assert.Equal((code, "Back at 3"), (refused.Refused, refused.Off!.Text));
        await server.ReadyAsync(bob, cid);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => bob.Room!.Problem is not null && cid.Room!.Problem is not null);
        Assert.Equal((code, "Back at 3", RoomStage.Lobby, 2), (cid.Room!.Problem, cid.Room.Off!.Text, cid.Room.Stage, cid.Room.Seats.Length));
        Assert.Equal((RoomServer.FullEnergy, 0L), (await bob.EnergyAsync(), await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM room_fighters WHERE player_id = @me", ("me", bob.Id))));

        // The fight that had begun: also for a phone that comes back into it.
        await ann.HangUpAsync();
        await ann.ComeBackAsync();
        await server.ToTheEndAsync(ann);
        Assert.Equal((RoomOutcome.Won, "won paid f"), (ann.Reward!.Outcome, await server.FightRowAsync(ann.Id)));

        // Only the event is off: every other raid is open.
        var other = await dan.Hub.Create(dan.NewRoom("r_tough"));
        Assert.Equal(kind == SwitchKinds.Event ? null : code, other.Refused);
        if (other.Refused is null) Assert.Equal(code, (await dan.Hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "r_rats" })).Refused);

        await ExecuteAsync(server.Server.Database, "UPDATE switches SET on_at = clock_timestamp()");
        await server.FightAsync(bob, cid);
        Assert.Null(cid.Room!.Off);
    }

    /// <summary>12.1 and R57: a win gives the currency of the event to everybody, also to those who joined for free, and half to whoever did nothing too often.</summary>
    [Fact]
    public async Task EventsPayEverybodyInTheRoom()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log, ShopKnobs.Start(Fair()));
        server.Server.Services.GetRequiredService<Drops.DropKnobs>().Dice = _ => 9_999; // no drop that is halved stays
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_rats", players);
        for (var i = 0; i < 4; i++)
        {
            if (i > 0) await ann.DoAsync(hub => hub.PlayAgain(RoomPlayer.Plain));
            await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Lobby && bob.Room!.Stage == RoomStage.Lobby);
            await server.FightAsync(players);
            await ann.TapAsync();
            await server.ToTheEndAsync(players);
            await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Results && bob.Room!.Stage == RoomStage.Results);
            // 3 are the drop, the rest is from the event.
            Assert.Equal((8L, i < 3 ? 8L : 2L), (Got(ann), Got(bob)));
            Assert.Equal((RoomServer.RankXp, i < 3 ? RoomServer.RankXp : RoomServer.RankXp / 2), (ann.Reward!.Rank!.Gained, bob.Reward!.Rank!.Gained));
            // R50: the XP of the units is halved too, and rounded down: unitXp of the stage is 35, so 35, 70, 105, and for Bob then 105 + 17.
            Assert.Equal((RoomServer.UnitXp * (i + 1), (RoomServer.UnitXp * Math.Min(i + 1, 3)) + (i < 3 ? 0 : RoomServer.UnitXp / 2)), (await XpAsync(ann), await XpAsync(bob)));
        }
        Assert.DoesNotContain(log.Lines, line => line.Contains("nobody said that it began", StringComparison.Ordinal));

        static async Task<int> XpAsync(RoomPlayer player)
        {
            var all = await player.UnitXpAsync();
            return player.Reward!.Units.Select(unit => all[unit.Unit]).Distinct().Single();
        }

        static long Got(RoomPlayer player) => player.Reward!.Received.Lines.Where(line => line.Id == "ma_tooth").Sum(line => line.Count);
    }

    /// <summary>A win is owed for longer than event_fights are kept, and the player goes on playing. What nobody owes any more goes away.</summary>
    [Fact]
    public async Task AnOldWinStillGivesItsCurrency()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log, ShopKnobs.Start(Fair()));
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_rats", ann);
        await server.FightAsync(ann);
        await ExecuteAsync(server.Server.Database,
            """
            CREATE FUNCTION on_purpose() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.state = 'paid' THEN RAISE EXCEPTION 'on purpose'; END IF; RETURN NEW; END $$;
            CREATE TRIGGER on_purpose BEFORE UPDATE ON room_fighters FOR EACH ROW EXECUTE FUNCTION on_purpose()
            """);
        await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Results && log.Lines.Any(line => line.Contains("still owed the reward", StringComparison.Ordinal)), 330);
        await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));

        await NineDaysAsync();
        await server.RoomAsync("r_rats", ann);
        await server.FightAsync(ann); // cleans up
        await ExecuteAsync(server.Server.Database, "DROP TRIGGER on_purpose ON room_fighters; DROP FUNCTION on_purpose()");
        await server.RunJobAsync();
        Assert.Equal(8, await ann.HasAsync("ma_tooth"));

        await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.UntilAsync(() => server.Keeper.OpenFights.Count == 0, 33);
        Assert.Equal(2L, await RowsAsync());
        await NineDaysAsync();
        await server.RoomAsync("r_rats", ann);
        await server.FightAsync(ann);
        Assert.Equal(1L, await RowsAsync()); // the won one is paid, the left one gives nothing

        Task<long> RowsAsync() => ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM event_fights");

        async Task NineDaysAsync()
        {
            await server.AgeAsync(TimeSpan.FromDays(9));
            await ExecuteAsync(server.Server.Database, "UPDATE event_fights SET began_at = began_at - interval '9 days', paid_at = paid_at - interval '9 days'");
        }
    }

    /// <summary>R56: host and guest get a new rank by one win, and with it all their energy.</summary>
    [Fact]
    public async Task AWinMovesTheRankOn()
    {
        var quick = ("player_ranks", """{ "rules": { "xpPerEnergy": 3, "stretches": [{ "from": 1, "to": 5, "first": 10, "more": 5 }] } }""");
        await using var server = await RoomServer.StartAsync(postgres, TestConfig.With([.. RoomServer.Files, quick]));
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        Assert.Equal(RoomServer.FullEnergy - RoomServer.Energy, await players[0].EnergyAsync());
        await server.ToTheEndAsync(players);
        foreach (var player in players)
        {
            var rank = player.Reward!.Rank!;
            Assert.Equal((21L, 1, 2, 11L), (rank.Gained, rank.Before.Rank, rank.After.Rank, rank.After.Xp)); // 7 energy, 3 XP each, and 10 make rank 2
            Assert.Equal((2, 11L), (await ScalarAsync<int>(server.Server.Database, "SELECT rank FROM players WHERE id = @me", ("me", player.Id)), await player.RankXpAsync()));
            Assert.InRange(await player.EnergyAsync(), RoomServer.FullEnergy, int.MaxValue);
            Assert.Equal(await player.EnergyAsync(), rank.Energy!.Points);
        }
    }

    /// <summary>It goes off when RoomSwitch has looked already, and before the event does: nobody pays, and the room can start again.</summary>
    [Theory]
    [InlineData(SwitchKinds.All, "", SwitchesErrorCodes.Maintenance)]
    [InlineData(SwitchKinds.Event, "fair", SwitchesErrorCodes.Off)]
    public async Task ASwitchInTheMiddleOfAStart(string kind, string name, string code)
    {
        await using var server = await RoomServer.StartAsync(postgres, ShopKnobs.Start(Fair()));
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players);
        server.Knobs.InTheStart = () => ExecuteAsync(server.Server.Database, "INSERT INTO switches (kind, name, text) VALUES (@kind, @name, 'Back at 3')", ("kind", kind), ("name", name));
        await server.ReadyAsync(players);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => players.All(player => player.Room!.Problem is not null));
        foreach (var player in players)
            Assert.Equal((code, "Back at 3", RoomStage.Lobby, RoomServer.FullEnergy), (player.Room!.Problem, player.Room.Off!.Text, player.Room.Stage, await player.EnergyAsync()));
        Assert.Equal(0L, await ScalarAsync<long>(server.Server.Database, "SELECT (SELECT count(*) FROM room_fights) + (SELECT count(*) FROM event_fights) + (SELECT count(*) FROM energy_payments)"));

        server.Knobs.InTheStart = null;
        await ExecuteAsync(server.Server.Database, "UPDATE switches SET on_at = clock_timestamp()");
        await server.FightAsync(players);
        Assert.Equal(2L, await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM event_fights"));
    }

    /// <summary>Else everybody would wait for a reward that can never be rolled.</summary>
    [Fact]
    public async Task ARaidWithBrokenDropsDoesNotStart()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var knobs = server.Server.Services.GetRequiredService<Drops.DropKnobs>();
        var good = knobs.Terms!;
        knobs.Terms = config => good(config) with { Of = _ => new(LuckTable: "d_none", MainItem: null) };
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_rats", ann);
        await server.ReadyAsync(ann);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => ann.Room!.Problem is not null);
        Assert.Equal((RoomsErrorCodes.RaidClosed, RoomServer.FullEnergy), (ann.Room!.Problem, await ann.EnergyAsync()));
    }

    /// <summary>An event is on, and the stage of r_rats belongs to it. A win there gives 5 of its currency.</summary>
    private static ShopContent Fair()
    {
        var start = DateTimeOffset.UtcNow.AddDays(-1);
        var content = ShopContent.From(RoomServer.Config);
        return content with
        {
            Rules = content.Rules with { MostHeld = content.Rules.MostHeld.Where(most => most.Key != "ma_tooth").ToDictionary() }, // the currency of an event has none
            Stages = [.. content.Stages.Select(stage => stage with { EventOnly = stage.Id == "st_rats", GoldWorth = 1_000_000 })],
            EventRules = new(TimeSpan.FromHours(1), "gold", UnitLevels: 1, UnitBosses: 0, UnitCopies: 1),
            Events = [new("fair", EventTemplate.Unit, start, start.AddDays(9), "fair_shop", "ma_tooth", 1, [new("st_rats", 5)], Unit: "u_ace")],
            Shops = [new("fair_shop", [new("copy", [new("u_ace", 1)], [new("ma_tooth", 1)], new(1, StockPer.Event))])],
            Closed = [],
        };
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
        Assert.Equal(WeeklyRaidErrorCodes.Closed, await ann.AskAsync(hub => hub.Create(ann.NewRoom("r_tough"))));
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats")));
        Assert.Equal(WeeklyRaidErrorCodes.Closed, await ann.AskAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "r_tough" })));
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
