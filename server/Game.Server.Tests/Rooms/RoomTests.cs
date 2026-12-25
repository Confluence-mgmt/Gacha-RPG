using Game.Contracts;
using Game.Sim;
using Microsoft.Extensions.DependencyInjection;
using Xunit.Abstractions;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Rooms;

/// <summary>Raid rooms from the phone to the database and back: spec 13.1, 13.2, 13.4 and 23.</summary>
[Collection(ServerTests.Name)]
public sealed class RoomTests(PostgresFixture postgres, ITestOutputHelper output)
{
    [Fact]
    public async Task WholeEvening()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_rats", ann, bob);
        await server.UntilAsync(() => ann.Room!.Seats.Length == 2 && ann.Room.Seats[1].Units.Length == 4);
        Assert.Equal((RoomStage.Lobby, 0, 0, 1), (ann.Room!.Stage, ann.Room.Host, ann.Room.You, bob.Room!.You));
        Assert.Equal([(ann.Tag, 2, true), (bob.Tag, 2, true)], ann.Room.Seats.Select(seat => (seat.Tag, seat.Brings, seat.Here)));
        Assert.Equal(["u_ace", "u_mate", "u_three", "u_four"], ann.Room.Seats[1].Units.Select(unit => unit.Unit));

        await server.ReadyAsync(ann, bob);
        await server.UntilAsync(() => bob.Room!.Stage == RoomStage.Countdown);
        Assert.Equal(3_000, bob.Room!.StartsInMs);
        await server.PassAsync(2_990);
        Assert.Equal(RoomServer.FullEnergy, await ann.EnergyAsync());
        await server.PassAsync(10);
        await server.UntilAsync(() => ann.Fight is not null && bob.Fight is not null);
        Assert.Equal((RoomServer.FullEnergy - RoomServer.Energy, RoomServer.FullEnergy), (await ann.EnergyAsync(), await bob.EnergyAsync()));
        Assert.Equal("open fighting", await server.FightRowAsync(bob.Id));

        await server.PassAsync(1_000);
        await ann.TapAsync();
        await bob.TapAsync();
        await server.ToTheEndAsync(ann, bob);
        foreach (var player in players)
        {
            Assert.Null(player.Wrong);
            Assert.Equal((RoomOutcome.Won, RoomOutcome.Won, BattleOutcome.Victory), (player.Result!.Outcome, player.Reward!.Outcome, player.Battle!.State.Outcome));
            Assert.Equal((103, 5), (await player.HasAsync("ma_tooth"), await player.HasAsync("dupe_token"))); // 100: the first battle with the other one
            Assert.Equal("won paid t", await server.FightRowAsync(player.Id));
        }
        Assert.Equal(RoomServer.FullEnergy - RoomServer.Energy, await ann.EnergyAsync());
        await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Results);

        // Again, with the same people. Bob says it, and everybody has to say yes anew.
        await bob.DoAsync(hub => hub.PlayAgain(RoomPlayer.Plain));
        await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Lobby && bob.Room!.Stage == RoomStage.Lobby);
        await server.FightAsync(ann, bob);
        await server.ToTheEndAsync(ann, bob);
        Assert.Equal((106, 10, 106), (await ann.HasAsync("ma_tooth"), await ann.HasAsync("dupe_token"), await bob.HasAsync("ma_tooth")));
        await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await bob.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.PassAsync(33);
        Assert.Equal(0, server.Keeper.RoomCount);
    }

    [Theory]
    [InlineData(1, "0000")]
    [InlineData(2, "0011")]
    [InlineData(3, "0012")]
    [InlineData(4, "0123")]
    public async Task AlwaysFour(int count, string seats)
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(count);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        foreach (var player in players)
        {
            Assert.Equal(seats, string.Concat(player.Fight!.Units.Select(unit => unit.PlayerSlot)));
            Assert.Equal(4, player.Battle!.State.PlayerCount);
            Assert.Null(player.Wrong);
            // The first ones that each has chosen, with the numbers of this player's own box.
            Assert.Equal(player.Units.Take(player.Me.Brings), player.Fight.Units.Where(unit => unit.PlayerSlot == player.Me.Number).Select(unit => unit.Id));
            Assert.Equal(new string?[] { null, "eq_shield", null }, player.Fight.Units[0].Items);
            // Nothing about the others that the battle does not need.
            Assert.All(player.Fight.Units.Where(unit => unit.PlayerSlot != player.Me.Number), unit => Assert.Equal((0, 0), (unit.Id, unit.Luck)));
            Assert.Equal(4, player.Fight.Units.First(unit => unit.PlayerSlot == player.Me.Number).Luck);
        }
    }

    [Fact]
    public async Task SameHash()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(4);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        var random = new Random(77);
        while (!players.All(player => player.Reward is not null))
        {
            foreach (var player in players)
                if (player.Result is null && random.Next(4) == 0)
                    _ = await player.AskAsync(hub => hub.Tap(player.NewTap((InputAction)random.Next((int)InputAction.Skill, (int)InputAction.Equip3 + 1), target: random.Next(-1, 7))));
            await server.PassAsync(random.Next(1, 200));
            await Task.Delay(1);
        }
        var end = await ScalarAsync<long>(server.Server.Database, "SELECT end_hash FROM room_fights");
        var ticks = await ScalarAsync<int>(server.Server.Database, "SELECT ticks FROM room_fights");
        Assert.All(players, player => Assert.Equal((null, ticks, unchecked((ulong)end)), (player.Wrong, player.Battle!.State.Tick, player.Battle.StateHash())));
        Assert.All(players, player => Assert.True(player.Hashes > ticks / 30 - 2 && player.Inputs.Count > 10, $"{player.Hashes} hashes, {player.Inputs.Count} inputs"));
        // The seed and the inputs are all there is: played once more from nothing it is the same end.
        var again = players[0];
        var copy = again.OtherPhone();
        again.Fight!.Inputs = [.. again.Inputs];
        again.Fight.Tick = ticks;
        ((IRoomHubReceiver)copy).OnFight(again.Fight);
        Assert.Equal(unchecked((ulong)end), copy.Battle!.StateHash());
    }

    [Fact]
    public async Task ComeBack()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_tough", ann, bob);
        await server.FightAsync(ann, bob);
        await server.UntilAsync(() => ann.Battle!.State.Tick > 60, 33);
        await bob.HangUpAsync();
        var lost = ann.Battle!.State.Tick;
        await server.PassAsync(2_900);
        await server.UntilAsync(() => ann.Battle.State.Tick >= lost + 84);
        Assert.Empty(ann.Inputs);
        Assert.False(ann.Room!.Seats[1].Here);
        await server.UntilAsync(() => ann.Inputs.Count > 0, 33);
        // Three seconds after the loss, both of his units: each slot that was not on.
        Assert.InRange(ann.Inputs[0].Tick - lost, 88, 95);
        Assert.All(ann.Inputs, input => Assert.Equal((1, (int)InputAction.SetAuto), (input.PlayerSlot, input.Action)));
        Assert.Equal([0, 1], ann.Inputs.Select(input => input.UnitSlot).Distinct());
        await server.PassAsync(20_000);

        await bob.ComeBackAsync();
        await server.UntilAsync(() => bob.Battle is not null && ann.Room!.Seats[1].Here && bob.Inputs.Count > 0);
        Assert.True(bob.Battle!.State.Tick > lost + 600);
        var takeover = ann.Inputs.Count;
        await server.PassAsync(500);
        await server.UntilAsync(() => bob.Battle.State.Tick == ann.Battle.State.Tick && ann.Inputs.Count > takeover);
        Assert.Equal(ann.Battle.StateHash(), bob.Battle.StateHash());
        Assert.Equal(ann.Inputs.Select(Text), bob.Inputs.Select(Text));
        // The settings are his own again, and he can play.
        Assert.All(bob.Battle.State.Units.Where(unit => unit.Side == Side.Players), unit => Assert.Equal(AutoMode.BossOnly, unit.Auto[AutoSlot.Skill]));
        await bob.TapAsync();
        // Again and again, at any moment.
        for (var i = 0; i < 5; i++)
        {
            await bob.HangUpAsync();
            await server.PassAsync(1_000 + (i * 990));
            await bob.ComeBackAsync();
            await server.PassAsync(1_000);
        }
        await server.UntilAsync(() => bob.Battle!.State.Tick == ann.Battle.State.Tick);
        Assert.Equal((null, null, ann.Battle.StateHash()), (ann.Wrong, bob.Wrong, bob.Battle!.StateHash()));

        static string Text(RoomInput input) => $"{input.Tick} {input.PlayerSlot} {input.UnitSlot} {input.Action} {input.Target}";
    }

    /// <summary>13.4, row by row.</summary>
    [Theory]
    [InlineData("lost")]
    [InlineData("guest leaves")]
    [InlineData("host leaves")]
    [InlineData("server restarts")]
    public async Task DisconnectTable(string row)
    {
        var server = await RoomServer.StartAsync(postgres);
        await using var _ = server;
        var players = await server.PlayersAsync(3);
        var (ann, bob, cid) = (players[0], players[1], players[2]);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        await server.PassAsync(500);
        foreach (var player in players) await player.TapAsync();
        switch (row)
        {
            case "lost": // and never comes back before the end
                await bob.HangUpAsync();
                await server.ToTheEndAsync(ann, cid);
                await server.UntilAsync(() => server.FightRowAsync(bob.Id).Result == "won paid t");
                Assert.Equal((3, 5), (await bob.HasAsync("ma_tooth") - 200, await bob.HasAsync("dupe_token")));
                var last = await bob.LastAsync();
                Assert.Equal((RoomOutcome.Won, 0, false, 5L), (last!.Outcome, last.EnergyBack, last.RewardComes, last.Reward!.Loot.Luck.Single().Count));
                // His seat is still his.
                await bob.ComeBackAsync();
                await server.UntilAsync(() => bob.Room is { Stage: RoomStage.Results });
                break;

            case "guest leaves":
                await bob.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
                await server.PassAsync(100);
                await server.UntilAsync(() => ann.Inputs.Any(input => input.Action == (int)InputAction.SetAuto));
                var takeover = ann.Inputs.Where(input => input.Action == (int)InputAction.SetAuto).ToArray(); // at once
                Assert.All(takeover, input => Assert.Equal((1, takeover[0].Tick), (input.PlayerSlot, input.Tick)));
                Assert.Equal(RoomsErrorCodes.NoRoom, await bob.AskAsync(hub => hub.Join(bob.Code(""))) is RoomsErrorCodes.Left ? RoomsErrorCodes.NoRoom : "");
                await server.ToTheEndAsync(ann, cid);
                Assert.Equal(("won none t", 0, 0), (await server.FightRowAsync(bob.Id), await bob.HasAsync("ma_tooth"), await bob.HasAsync("dupe_token")));
                Assert.Null((await bob.LastAsync())!.Reward);
                Assert.Equal(5, await cid.HasAsync("dupe_token"));
                break;

            case "host leaves": // paid is paid, and the Luck of the host counts on
                await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
                await server.UntilAsync(() => !bob.Room!.Seats[0].Here);
                await server.ToTheEndAsync(bob, cid);
                Assert.Equal((RoomServer.FullEnergy - RoomServer.Energy, RoomServer.FullEnergy, "won none t"), (await ann.EnergyAsync(), await bob.EnergyAsync(), await server.FightRowAsync(ann.Id)));
                await server.UntilAsync(() => bob.Room!.Stage == RoomStage.Results);
                Assert.Equal((1, 2), (bob.Room!.Host, bob.Room.Seats.Length));
                Assert.Equal(5, await bob.HasAsync("dupe_token"));
                break;

            default:
                await server.DisposeAsync();
                Assert.All(players, player => Assert.Equal((RoomsErrorCodes.ServerStops, null), (player.Closed!.Code, player.Reward)));
                await using (var next = await RoomServer.OnAsync(server.Server.Database, null))
                {
                    var sorry = await ann.OtherPhone(next).LastAsync();
                    Assert.Equal((RoomOutcome.Cancelled, RoomServer.Energy, false), (sorry!.Outcome, sorry.EnergyBack, sorry.RewardComes));
                    Assert.Equal((RoomOutcome.Cancelled, 0), ((await bob.OtherPhone(next).LastAsync())!.Outcome, (await bob.OtherPhone(next).LastAsync())!.EnergyBack));
                    Assert.Equal(RoomServer.FullEnergy, await ann.EnergyAfterAsync());
                    // And at once into the next one.
                    var phone = await ann.OtherPhone(next).ConnectAsync();
                    await next.RoomAsync("r_rats", phone);
                    await next.FightAsync(phone);
                }
                break;
        }
        Assert.All(players, player => Assert.Null(player.Wrong));
    }

    /// <summary>13.4, the last row: no input at all is paid in full three times a day, then half (ruling R50).</summary>
    [Fact]
    public async Task IdlePlayersGetHalfAfterAWhile()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        server.Server.Services.GetRequiredService<Drops.DropKnobs>().Dice = _ => 9_999; // nothing that is halved stays
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_rats", ann, bob);
        var got = new List<(bool, long)>();
        for (var i = 0; i < 6; i++)
        {
            if (i > 0) await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Results && bob.Room!.Stage == RoomStage.Results);
            if (i > 0) await ann.DoAsync(hub => hub.PlayAgain(RoomPlayer.Plain));
            await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Lobby && bob.Room!.Stage == RoomStage.Lobby);
            await server.FightAsync(ann, bob);
            await ann.TapAsync();
            if (i == 4) await bob.TapAsync(); // one tap is enough
            await server.ToTheEndAsync(ann, bob);
            Assert.False(ann.Reward!.Loot.Halved);
            got.Add((bob.Reward!.Loot.Halved, bob.Reward.Loot.Own.Concat(bob.Reward.Loot.Luck).Sum(line => line.Count)));
        }
        Assert.Equal([(false, 8), (false, 8), (false, 8), (true, 0), (false, 8), (true, 0)], got);
        // The next game day begins anew.
        await ExecuteAsync(server.Server.Database,
            "ALTER TABLE room_fighters DISABLE TRIGGER guard_room_fighter; UPDATE room_fighters SET idle_win = idle_win - interval '1 day'; ALTER TABLE room_fighters ENABLE ALWAYS TRIGGER guard_room_fighter");
        await server.UntilAsync(() => bob.Room!.Stage == RoomStage.Results);
        await ann.DoAsync(hub => hub.PlayAgain(RoomPlayer.Plain));
        await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Lobby && bob.Room!.Stage == RoomStage.Lobby);
        await server.FightAsync(ann, bob);
        await server.ToTheEndAsync(ann, bob);
        Assert.False(bob.Reward!.Loot.Halved);
    }

    [Fact]
    public async Task LastSeat()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(5);
        for (var round = 0; round < 5; round++)
        {
            var code = await server.RoomAsync("r_rats", players[..3]);
            var answers = await Task.WhenAll(players[3..].Select(player => player.AskAsync(hub => hub.Join(player.Code(code)))));
            Assert.Equal([null, RoomsErrorCodes.Full], answers.Order());
            await server.UntilAsync(() => players[0].Room!.Seats.Length == 4);
            // Whoever was too late is in no room, and can go into another one.
            var late = players[3 + Array.IndexOf(answers, RoomsErrorCodes.Full)];
            await late.DoAsync(hub => hub.Create(late.NewRoom("r_rats")));
            foreach (var player in players) await player.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
            Assert.Equal(0, server.Keeper.RoomCount);
            server.Knobs.Move(60_000);
        }
    }

    [Fact]
    public async Task NewestPhone()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_tough", ann, bob);
        await server.FightAsync(ann, bob);
        await server.PassAsync(1_000);
        var tablet = await bob.OtherPhone().ConnectAsync();
        await server.UntilAsync(() => bob.Closed is not null);
        Assert.Equal((RoomsErrorCodes.OtherPhone, true), (bob.Closed!.Code, bob.Closed.Ends));
        // Neither a tap nor a try to get the seat back.
        await server.UntilAsync(() => bob.Battle!.State.Tick > 0);
        var played = ann.Inputs.Count;
        Assert.Equal(RoomsErrorCodes.OtherPhone, await Try(() => bob.AskAsync(hub => hub.Tap(bob.NewTap()))));
        Assert.Equal(RoomsErrorCodes.OtherPhone, await Try(() => bob.AskAsync(hub => hub.Join(bob.Code("")))));
        await tablet.DoAsync(hub => hub.Join(tablet.Code("")));
        await server.UntilAsync(() => tablet.Battle is not null);
        await tablet.TapAsync();
        await server.PassAsync(200);
        await server.UntilAsync(() => ann.Inputs.Count > played && tablet.Battle!.State.Tick == ann.Battle!.State.Tick);
        Assert.Equal((1, (int)InputAction.Skill), (ann.Inputs[^1].PlayerSlot, ann.Inputs[^1].Action));

        // The old one hangs up by itself or is cut off, and that takes nothing away from the new one.
        await bob.Hub.WaitForDisconnect().WaitAsync(TimeSpan.FromSeconds(30));
        await server.PassAsync(5_000);
        await server.UntilAsync(() => ann.Battle!.State.Tick > 150);
        Assert.True(ann.Room!.Seats[1].Here);
        Assert.DoesNotContain(ann.Inputs, input => input.Action == (int)InputAction.SetAuto);

        // Many phones of one account at one moment: one of them has the seat, and it is one that is still connected.
        var many = Enumerable.Range(0, 8).Select(_ => bob.OtherPhone()).ToArray();
        await Task.WhenAll(many.Select(async phone =>
        {
            await phone.ConnectAsync();
            await Try(() => phone.AskAsync(hub => hub.Join(phone.Code(""))));
        }));
        await server.UntilAsync(() => many.Count(phone => phone.Closed is { Ends: true }) == 7);
        var newest = many.Single(phone => phone.Closed is null);
        if (newest.Battle is null) await newest.DoAsync(hub => hub.Join(newest.Code("")));
        await server.UntilAsync(() => newest.Battle is not null);
        await newest.TapAsync();
        Assert.Equal(2, server.Keeper.PhoneCount);

        static async Task<string?> Try(Func<Task<string?>> ask)
        {
            try
            {
                return await ask();
            }
            catch (Exception e) when (e is Grpc.Core.RpcException or ObjectDisposedException or OperationCanceledException)
            {
                return RoomsErrorCodes.OtherPhone; // cut off already
            }
        }
    }

    [Fact]
    public async Task ArtsChain()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(5);
        // Four players whose Arts are full at about the same moment: each one more within three seconds is a link.
        var together = await ArtsAsync(players[..4]);
        Assert.Contains((1, 1_000), together);
        Assert.Contains((2, 2_000), together);
        Assert.Contains((3, 3_000), together);
        Assert.All(together, link => Assert.Equal(Math.Min(3_000, link.Links * 1_000), link.Bonus));
        // The same units and the same taps of one player alone: never a link.
        Assert.Empty(await ArtsAsync(players[4]));

        async Task<List<(long Links, long Bonus)>> ArtsAsync(params RoomPlayer[] team)
        {
            await server.RoomAsync("r_tough", team);
            var off = new BattleAuto { Modes = [.. Enumerable.Repeat((int)AutoMode.Off, AutoState.Slots)] };
            foreach (var player in team) await player.ChooseAsync(off, off, off, off); // or each starts as soon as it can
            await server.FightAsync(team);
            Assert.Equal((90, 1_000, 3_000), (team[0].Fight!.ArtsChain.Ticks, team[0].Fight!.ArtsChain.StepBp, team[0].Fight!.ArtsChain.MostBp));
            // Nobody taps before all four are ready. Then everybody at once, until each has started.
            await server.UntilAsync(() => Players().All(unit => !unit.Alive || IsReady(unit)), 330, "four full gauges");
            for (var round = 0; round < 40; round++)
            {
                for (var unit = 0; unit < 4; unit++)
                {
                    var player = team[team[0].Fight!.Units[unit].PlayerSlot];
                    if (IsReady(Players()[unit])) await player.DoAsync(hub => hub.Tap(player.NewTap(InputAction.Arts, unit)));
                }
                await server.PassAsync(800); // one of a team taps four times in it
            }
            Assert.All(team, player => Assert.Null(player.Wrong));
            var started = team[0].Events.Where(e => e.Type == BattleEventType.ActionStarted && (ActionSlot)e.Kind == ActionSlot.Arts && e.Source < 4).ToArray();
            Assert.Contains(started, one => started.Any(other => other.Source != one.Source && other.Tick >= one.Tick && other.Tick - one.Tick < 90)); // in time for a link
            output.WriteLine(string.Join(", ", team[0].Events.Where(e => e.Type is BattleEventType.ArtsChained).Select(e => $"tick {e.Tick} unit {e.Source}: {e.Amount}").Append($"{started.Length} started")));
            return [.. team[0].Events.Where(e => e.Type == BattleEventType.ArtsChained).Select(e => (e.Amount, e.Extra))];

            static bool IsReady(UnitState unit) => unit.Gauge.Milli >= unit.Config.ActionIn(ActionSlot.Arts)!.GaugeCostMilli;

            UnitState[] Players() => [.. team[0].Battle!.State.Units.Where(unit => unit.Side == Side.Players)];
        }
    }

    [Fact]
    public async Task HostileInputs()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        var (ann, bob, eve) = (players[0], players[1], players[2]);
        await server.RoomAsync("r_tough", ann, bob);
        await RefusedAsync(bob, RoomsErrorCodes.NoFight, new() { RequestId = Guid.NewGuid() });
        await server.FightAsync(ann, bob);
        await server.UntilAsync(() => bob.Battle!.State.Tick > 90, 66);
        var tick = bob.Battle!.State.Tick;
        await server.PassAsync(66);

        await RefusedAsync(bob, RoomsErrorCodes.NotYourUnit, bob.NewTap(unit: 0)); // of the host
        await RefusedAsync(bob, RoomsErrorCodes.NotYourUnit, bob.NewTap(unit: 4)); // an enemy
        await RefusedAsync(bob, RoomsErrorCodes.NotYourUnit, bob.NewTap(unit: -1));
        await RefusedAsync(bob, RoomsErrorCodes.InputAhead, bob.NewTap(seenTick: tick + 1_000));
        await RefusedAsync(bob, RoomsErrorCodes.InputLate, bob.NewTap(seenTick: tick - 60));
        await RefusedAsync(bob, RoomsErrorCodes.InputLate, bob.NewTap(seenTick: int.MinValue));
        await RefusedAsync(bob, ErrorCodes.BadRequest, bob.NewTap((InputAction)99));
        await RefusedAsync(bob, ErrorCodes.BadRequest, bob.NewTap((InputAction)(-1)));
        await RefusedAsync(bob, ErrorCodes.BadRequest, bob.NewTap(InputAction.Continue));
        await RefusedAsync(bob, ErrorCodes.BadRequest, bob.NewTap(target: -99));
        var nameless = bob.NewTap();
        nameless.RequestId = Guid.Empty;
        await RefusedAsync(bob, ErrorCodes.BadRequest, nameless);
        // From somebody in no room, and in another room.
        await RefusedAsync(eve, RoomsErrorCodes.NotInRoom, bob.NewTap());
        await eve.DoAsync(hub => hub.Create(eve.NewRoom("r_rats")));
        await RefusedAsync(eve, RoomsErrorCodes.NoFight, bob.NewTap());
        await server.PassAsync(1_000);
        await server.UntilAsync(() => ann.Battle!.State.Tick == bob.Battle.State.Tick && bob.Battle.State.Tick > tick);
        Assert.Empty(ann.Inputs);

        // The same tap three times is one. Then a flood: a few get in, all others are refused, and everybody sees the same fight.
        var one = bob.NewTap();
        for (var i = 0; i < 3; i++) await bob.DoAsync(hub => hub.Tap(one));
        await server.PassAsync(1_000);
        await server.UntilAsync(() => ann.Inputs.Count > 0 && ann.Battle!.State.Tick == bob.Battle.State.Tick);
        Assert.Single(ann.Inputs);
        var answers = await Task.WhenAll(Enumerable.Range(0, 60).Select(_ => bob.AskAsync(hub => hub.Tap(bob.NewTap()))));
        Assert.InRange(answers.Count(answer => answer is null), 1, 10);
        Assert.All(answers.Where(answer => answer is not null), answer => Assert.Equal(ErrorCodes.TooManyRequests, answer));
        await ann.TapAsync();
        await server.PassAsync(1_000);
        await server.UntilAsync(() => ann.Inputs.Any(input => input.PlayerSlot == 0));
        Assert.InRange(ann.Inputs.Count, 3, 12);
        Assert.Null(ann.Wrong);

        // Whoever goes on and on is cut off, and the fight goes on without them.
        for (var i = 0; i < 10 && bob.Closed is null; i++)
        {
            try
            {
                await Task.WhenAll(Enumerable.Range(0, 60).Select(_ => bob.AskAsync(hub => hub.Tap(bob.NewTap()))));
            }
            catch (Exception e) when (e is Grpc.Core.RpcException or ObjectDisposedException or OperationCanceledException)
            {
                break;
            }
        }
        await server.UntilAsync(() => !ann.Room!.Seats[1].Here);
        Assert.Equal((ErrorCodes.TooManyRequests, true), (bob.Closed!.Code, bob.Closed.Ends));

        static async Task RefusedAsync(RoomPlayer player, string code, RoomTapRequest tap) => Assert.Equal(code, await player.AskAsync(hub => hub.Tap(tap)));
    }

    /// <summary>
    /// The server stands still for a moment, or the network does. In the first case the fight has not gone on either, so the tap of
    /// before still counts. In the second it is late: nothing happens, and the same tap counts when the phone names the tick it sees now.
    /// </summary>
    [Fact]
    public async Task ATapAfterAPause()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_tough", ann);
        await server.FightAsync(ann);
        await server.PassAsync(1_000);
        foreach (var pause in new[] { 900, 4_000, 600_000 })
        {
            var tick = ann.Battle!.State.Tick;
            var before = ann.NewTap();
            server.Knobs.Move(pause); // and no round of the loop
            await server.PassAsync(33);
            await ann.DoAsync(hub => hub.Tap(before));
            await server.PassAsync(330);
            Assert.InRange(ann.Battle.State.Tick - tick, 5, 45); // no race for what was missed
            Assert.Contains(ann.Inputs, input => input.Tick > tick);
            await server.PassAsync(1_000);
        }

        var late = ann.NewTap();
        await server.PassAsync(1_200);
        var count = ann.Inputs.Count;
        Assert.Equal(RoomsErrorCodes.InputLate, await ann.AskAsync(hub => hub.Tap(late)));
        late.SeenTick = ann.Battle!.State.Tick;
        await ann.DoAsync(hub => hub.Tap(late));
        await server.PassAsync(200);
        Assert.Equal((count + 1, null), (ann.Inputs.Count, ann.Wrong));
    }

    [Fact]
    public async Task VersionCheck()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        var code = await server.RoomAsync("r_rats", ann);
        foreach (var version in new[] { RoomsVersion.Current - 1, RoomsVersion.Current + 1, 0 })
        {
            await RefusedAsync(RoomsErrorCodes.WrongVersion, create => create.Version = version, join => join.Version = version);
            Assert.Null(bob.Room);
        }
        foreach (var hash in new[] { "", null, new string('0', 64), server.Hash.ToUpperInvariant(), server.Hash[..32] })
            await RefusedAsync(RoomsErrorCodes.WrongConfig, create => create.ConfigHash = hash!, join => join.ConfigHash = hash!);
        // Also into one's own room: an app that was updated in the middle cannot show the fight.
        var old = ann.Code("");
        old.Version--;
        Assert.Equal(RoomsErrorCodes.WrongVersion, await ann.AskAsync(hub => hub.Join(old)));
        await bob.DoAsync(hub => hub.Join(bob.Code(code)));

        async Task RefusedAsync(string why, Action<CreateRoomRequest> wrongCreate, Action<JoinRoomRequest> wrongJoin)
        {
            var (create, join) = (bob.NewRoom("r_rats"), bob.Code(code));
            wrongCreate(create);
            wrongJoin(join);
            Assert.Equal((why, why), (await bob.AskAsync(hub => hub.Create(create)), await bob.AskAsync(hub => hub.Join(join))));
            server.Knobs.Move(5_000);
        }
    }
}
