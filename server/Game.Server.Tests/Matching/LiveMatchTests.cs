using Game.Contracts;
using Game.Server.Matching;
using Game.Server.Privacy;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Switches;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Rooms;
using Game.Server.Tests.Summon;
using Game.Server.Tests.WeeklyRaid;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using AgeBand = Game.Server.Privacy.AgeBand;

namespace Game.Server.Tests.Matching;

/// <summary>The line on a real server, with real phones: what the rules decide (MatchRulesTests, MatchTests) reaches the players.</summary>
[Collection(ServerTests.Name)]
public sealed class LiveMatchTests(PostgresFixture postgres)
{
    /// <summary>Four taps, and they fight together in one room. The host pays, nobody else.</summary>
    [Fact]
    public async Task FourStrangersFightTogether()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all[..3]);
        await server.LookAsync();
        Assert.Equal(3, server.Line().WaitingCount);
        await all[3].JoinAsync();
        await server.LookAsync();
        await server.FightAsync(all);
        var room = Assert.Single(all.Select(one => server.Room(one.Player)).Distinct())!;
        Assert.All(all, one => Assert.Null(one.Player.Wrong));
        Assert.All(all, one => Assert.Equal((4, "r_tough"), (one.Found!.Players, one.Found.Raid)));
        Assert.Equal(RoomKind.Public, all[0].Player.Room!.Kind);
        Assert.Empty(all[0].Player.Fight!.Borrowed);
        Assert.Equal([0, 1, 2, 3], all[0].Player.Fight!.Units.Select(unit => unit.PlayerSlot).Order());
        foreach (var one in all) Assert.Equal(one.Id == room.Host ? RoomServer.FullEnergy - 11 : RoomServer.FullEnergy, await one.Player.EnergyAsync());
        Assert.Equal(0, server.Line().WaitingCount);

        // In a room nobody can wait for another one, and with its code no stranger comes in.
        await all[0].RefusedAsync(MatchingErrorCodes.InARoom);
        var stranger = await server.PlayerAsync();
        Assert.Equal(RoomsErrorCodes.NoRoom, await stranger.AskAsync(hub => hub.Join(stranger.Code(room.Code))));
    }

    /// <summary>
    /// A phone in a tunnel is still connected. The others do not get somebody who may never come, and it loses nothing: with its next sign of life it is the first in the line again.
    /// </summary>
    [Fact]
    public async Task ASilentPhoneKeepsItsPlaceAndIsPutIntoNoGroup()
    {
        await using var server = await MatchServer.StartAsync(postgres, (RoomKnobs.HandBeats, "yes"), ("Rooms:HeartbeatMs", "1000"));
        var all = await server.SeekersAsync(8);
        await MatchServer.JoinAsync(all[..4]);
        server.Knobs.Move(3_000);
        await MatchServer.JoinAsync(all[1..5]); // they speak, the first one does not
        await server.LookAsync();
        await server.UntilAsync(() => all[1..5].All(one => one.Found is not null), what: "the group of the others");
        Assert.Equal((1, null, 0), (server.Line().WaitingCount, all[0].Found, all[0].Ends.Count));

        var waited = (await all[0].JoinAsync()).WaitedMs;
        Assert.Equal(3_000, waited);
        await MatchServer.JoinAsync(all[5..]);
        await server.LookAsync();
        await server.UntilAsync(() => all[0].Found is not null, what: "its own group");
        Assert.Equal(0, server.Line().WaitingCount);
    }

    /// <summary>Waiting is silence of the player, not of the phone: whoever only answers the server keeps the place and gets a group. Whoever is in a tunnel for 10 seconds has lost both, line and place.</summary>
    [Fact]
    public async Task WhoOnlyAnswersKeepsThePlaceAndATunnelLosesIt()
    {
        await using var server = await MatchServer.StartAsync(postgres, (RoomKnobs.HandBeats, "yes"), ("Rooms:HeartbeatMs", "1000"), ("Rooms:PhoneSilentMs", "10000"));
        var tunnel = new Tunnel(() => server.Knobs.Now);
        var lost = await new Seeking(server, await server.PlayerAsync(connected: false)).ConnectAsync(through: tunnel);
        var all = await server.SeekersAsync(4);
        await lost.JoinAsync();
        await MatchServer.JoinAsync(all);
        tunnel.IsDark = true;
        var ids = all.Select(one => one.Id).ToHashSet();
        for (var i = 1; i <= 12; i++)
        {
            if (i != 11) Assert.Equal(i <= 10 ? 5 : 4, server.Line().WaitingCount);
            server.Knobs.Move(1_000);
            server.Knobs.Beats.Advance(TimeSpan.FromSeconds(1));
            await server.UntilAsync(() => server.Line().Phones.Where(phone => ids.Contains(phone.Player)).All(phone => phone.Line.HeardAt == server.Knobs.Now), what: "the answers");
            if (i == 11) await server.UntilAsync(() => server.IsAfterOneMore(() => server.Line().WaitingCount == 4), what: "the one in the tunnel is out");
        }
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null), what: "the group");
        Assert.Null(lost.Found);
    }

    /// <summary>The app is in the background: its line is alive, but nobody is there to come into a room.</summary>
    [Fact]
    public async Task AnAppThatStandsStillKeepsItsPlaceAndIsPutIntoNoGroup()
    {
        await using var server = await MatchServer.StartAsync(postgres, (RoomKnobs.HandBeats, "yes"), ("Rooms:HeartbeatMs", "1000"), ("Rooms:PhoneSilentMs", "10000"));
        var app = new AppThread();
        var first = await new Seeking(server, await server.PlayerAsync(connected: false)).ConnectAsync(app: app);
        var all = await server.SeekersAsync(4);
        await first.JoinAsync();
        await MatchServer.JoinAsync(all);
        app.Freeze();
        for (var i = 0; i < 4; i++)
        {
            server.Knobs.Move(1_000);
            server.Knobs.Beats.Advance(TimeSpan.FromSeconds(1));
            await server.UntilAsync(() => server.Line().Phones.All(phone => (phone.Player == first.Id ? phone.Line.LineAt : phone.Line.HeardAt) == server.Knobs.Now), what: "the answers, and the own beat of the first");
        }
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null), what: "the group of the others");
        Assert.Equal((1, 5), (server.Line().WaitingCount, server.Line().PhoneCount));
        app.Thaw();
        Assert.Equal(4_000, (await first.JoinAsync()).WaitedMs);
        Assert.Equal((null, 0), (first.Found, first.Ends.Count));
    }

    /// <summary>Whoever hangs up is out of the line at once, and whoever comes on another phone is there once.</summary>
    [Fact]
    public async Task NoGhosts()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(5);
        await MatchServer.JoinAsync(all[..3]);
        await all[0].HangUpAsync();
        Assert.Equal(2, server.Line().WaitingCount);
        await all[3].JoinAsync();
        await server.LookAsync();
        Assert.Equal(3, server.Line().WaitingCount); // four came, three are there

        // A newer phone that does nothing yet costs nobody the place. When it joins, it has it.
        var second = await all[1].OtherPhone().ConnectAsync();
        Assert.Equal(3, server.Line().WaitingCount);
        server.Knobs.Move(700);
        Assert.Equal(700, (await second.JoinAsync()).WaitedMs);
        await server.UntilAsync(() => all[1].Ended is not null);
        Assert.Equal((MatchingErrorCodes.OtherPhone, true), (all[1].Ended!.Code, all[1].Ended!.Ends));
        Assert.Equal(3, server.Line().WaitingCount);

        await all[4].JoinAsync();
        await server.LookAsync();
        await server.UntilAsync(() => second.Found is not null);
        Assert.Null(all[1].Found);
        await server.FightAsync(second, all[2], all[3], all[4]);
    }

    /// <summary>Somebody whose phone dies after the group was found holds up the others for a moment only, and counts as lost.</summary>
    [Fact]
    public async Task WhoeverDoesNotComeLosesTheSeat()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all);
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null));
        foreach (var one in all[..3]) await one.Player.ComeBackAsync();
        await server.PassAsync(9_000);
        Assert.Equal(4, server.Room(all[0].Player)!.Seats.Count);
        // Nobody chooses anything here: all have said yes already.
        var first = all[0].Player;
        Assert.Equal(RoomsErrorCodes.Started, await first.AskAsync(hub => hub.SetReady(new() { RequestId = Guid.NewGuid(), Ready = false, Seen = 100 })));
        Assert.Equal(RoomsErrorCodes.Started, await first.AskAsync(hub => hub.ChooseUnits(new() { RequestId = Guid.NewGuid(), Units = first.Units })));
        await server.PassAsync(1_100);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => all[..3].All(one => one.Player.Fight is not null));
        Assert.Null(server.Room(all[3].Player));
        Assert.Equal(RoomsErrorCodes.NoRoom, await (await all[3].Player.ConnectAsync()).AskAsync(hub => hub.Join(all[3].Player.Code(""))));
        // With nobody to borrow from, they bring the missing unit themselves.
        Assert.Equal(4, all[0].Player.Fight!.Units.Length);

        // Lost twice is free here, the third time is not. Each of the others leaves the room, so that they can wait again.
        await server.LookAsync();
        Assert.Equal(1, Lost(all[3]));
        Assert.Equal(0, Lost(all[0]));
        int Lost(Seeking one) => LeavesOf(server, one)?.Lost.Length ?? 0;
    }

    /// <summary>Leaving is counted, in the line and in the room of the group before the fight, and costs a pause when it is too often.</summary>
    [Fact]
    public async Task LeavingTooOftenCostsAPause()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all);
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null));
        foreach (var one in all[..3]) await one.Player.ComeBackAsync();
        await all[0].Player.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.LookAsync();
        Assert.Single(LeavesOf(server, all[0])!.Left);
        Assert.Equal(MatchingErrorCodes.NotWaiting, (await all[0].LeaveAsync()).Refused);
        await all[0].JoinAsync();
        Assert.Equal((null, 9_000), await all[0].LeaveAsync() is var second ? (second.Refused, second.PauseMs) : default);
        server.Knobs.Move(4_000);
        var paused = await all[0].AskAsync(hub => hub.Join(all[0].Request()));
        Assert.Equal((MatchingErrorCodes.Paused, 5_000), (paused.Refused, paused.PauseMs));
        server.Knobs.Move(5_000);
        await all[0].JoinAsync();
    }

    /// <summary>Boss, power, version, config, region, units, energy, and what the age and the progress allow.</summary>
    [Fact]
    public async Task WhoFits()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(5);
        var who = all[4];
        await who.RefusedAsync(RoomsErrorCodes.RaidClosed, request => request.Raid = "r_none");
        await who.RefusedAsync(MatchingErrorCodes.ChooseUnits, request => request.Units = request.Units[..3]);
        await who.RefusedAsync(RoomsErrorCodes.ChooseUnits, request => request.Units = all[0].Player.Units); // of somebody else
        server.Knobs.Move(10_000);
        await who.RefusedAsync(MatchingErrorCodes.NoRegion, request => request.Delays = [new() { Region = "moon", Ms = 1 }]);
        await who.RefusedAsync(ErrorCodes.BadRequest, request => request.Delays = [new() { Region = "eu", Ms = -1 }]);
        server.Knobs.Move(10_000);
        await ExecuteAsync(server.Server.Database, "INSERT INTO energy (player_id, points, counted_at, regen_ms, cap, refills) VALUES (@me, 10, now(), 600000, 60, 0) ON CONFLICT (player_id) DO UPDATE SET points = 10", ("me", who.Id));
        await who.RefusedAsync(MatchingErrorCodes.NotEnoughEnergy); // it costs 11, and everybody can become the host
        await who.JoinAsync(request => request.Raid = "r_rats"); // 7
        await MatchServer.JoinAsync(all[..2]);
        // Another unit in front, and so another power.
        var strong = MatchKnobsFeature.Terms.Rules.BorrowPowerBp;
        var (one, other) = (await PowerAsync(server, all[0], 0), await PowerAsync(server, all[2], 1));
        Assert.False(MatchRules.AreNear(one, other, strong), $"{one} and {other} are no test");
        await all[2].JoinAsync(request => request.Units = [.. request.Units.Skip(1), request.Units[0]]);
        await server.LookAsync();
        await server.LookAsync(15_000);
        Assert.All(all, seeker => Assert.Null(seeker.Found));
        await all[2].JoinAsync();
        await all[3].JoinAsync();
        await server.LookAsync();
        await server.UntilAsync(() => all[..4].All(seeker => seeker.Found is not null));
        Assert.Equal(1, server.Line().WaitingCount);
    }

    [Fact]
    public async Task SameVersion()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var one = (await server.SeekersAsync(1))[0];
        await one.RefusedAsync(MatchingErrorCodes.WrongVersion, request => request.Version++);
        await one.RefusedAsync(MatchingErrorCodes.WrongConfig, request => request.ConfigHash = new string('0', 64));
        Assert.Equal(0, server.Line().WaitingCount);
    }

    /// <summary>Whoever is not old enough gets in nowhere, also when the age is put right while waiting. Blocks from before and from while they wait count, whoever blocked whom. Nobody hears why.</summary>
    [Fact]
    public async Task NeverTogether()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(6);
        await server.AgeAsync(all[5].Id, AgeBand.Child);
        var refused = (await all[5].AskAsync(hub => hub.Join(all[5].Request()))).Refused;
        Assert.StartsWith("privacy_", refused, StringComparison.Ordinal);

        await BlockAsync(server, all[0], all[1]); // before
        await MatchServer.JoinAsync(all[..5]);
        await server.AgeAsync(all[4].Id, AgeBand.Child); // while waiting
        await server.LookAsync();
        await server.UntilAsync(() => all[4].Ended is not null);
        Assert.Equal((refused, false), (all[4].Ended!.Code, all[4].Ended!.Ends));
        Assert.All(all, one => Assert.Null(one.Found));
        Assert.Equal(4, server.Line().WaitingCount);

        await server.AgeAsync(all[4].Id, AgeBand.Adult);
        await all[4].JoinAsync();
        await BlockAsync(server, all[4], all[0]); // while waiting: now nobody of these two fits to the first one
        await server.LookAsync();
        await server.UntilAsync(() => all[1..5].All(one => one.Found is not null));
        Assert.Equal((null, null, 0), (all[0].Found, all[0].Ended, all[0].Offers));
    }

    /// <summary>
    /// Three wait, and one of them blocks a fourth who joins while the server is still asking about the three. Nobody has looked at
    /// that block yet, so the fourth sits this round out, and the next one has seen it.
    /// </summary>
    [Fact]
    public async Task WhoeverJoinsWhileTheServerAsksSitsTheRoundOut()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all[..3]);
        await BlockAsync(server, all[0], all[3]);
        await using var source = NpgsqlDataSource.Create(server.Server.Database);
        await using var other = await source.OpenConnectionAsync();
        await using var slow = await other.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("LOCK TABLE logins IN ACCESS EXCLUSIVE MODE", other, slow)) await hold.ExecuteNonQueryAsync(); // the look asks there first
        var look = server.LookAsync();
        await server.UntilAsync(() => ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM pg_locks WHERE NOT granted AND relation = 'logins'::regclass").Result > 0, what: "the look waits");
        await all[3].JoinAsync();
        await slow.RollbackAsync();
        await look;
        Assert.Equal(4, server.Line().WaitingCount);
        await server.LookAsync();
        Assert.Equal(4, server.Line().WaitingCount);
        Assert.All(all, one => Assert.Null(one.Found));
    }

    /// <summary>After 20 seconds comes the offer, and again 20 later. Whoever says yes starts with borrowed units, which are labeled and play by themselves.</summary>
    [Fact]
    public async Task TwentySeconds()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all[..3]);
        await server.LookAsync();
        await all[3].JoinAsync();
        await server.LookAsync();
        await server.FightAsync(all);
        await server.UntilAsync(() => LendersAsync(server).Result == 4, what: "the copies");
        // Three of them go. Their own units stay for others to borrow.
        var one = (await server.SeekersAsync(1))[0];
        await one.JoinAsync();
        var began = server.Knobs.Now;
        Assert.Equal(MatchingErrorCodes.NotOffered, (await one.AskAsync(hub => hub.Answer(new() { RequestId = Guid.NewGuid(), Fill = true }))).Refused);
        await server.LookAsync(19_999);
        Assert.Equal(0, one.Offers);
        await server.LookAsync(1);
        await server.UntilAsync(() => one.Offers == 1);
        Assert.Equal(20_000, one.Offer!.WaitedMs);
        await server.LookAsync(20_000);
        await server.UntilAsync(() => one.Offers == 2);
        Assert.Null(one.Found);
        await one.DoAsync(hub => hub.Answer(new() { RequestId = Guid.NewGuid(), Fill = true }));
        await server.LookAsync(1_000);
        await server.FightAsync(one);
        Assert.Equal(41_000 + 3_100, server.Knobs.Now - began);

        var fight = one.Player.Fight!;
        Assert.Equal(1, one.Found!.Players);
        Assert.Equal([1, 2, 3], fight.Borrowed.Select(borrowed => borrowed.Seat));
        Assert.Subset(all.Select(owner => owner.Player.Tag).ToHashSet(), fight.Borrowed.Select(borrowed => borrowed.Tag).ToHashSet());
        Assert.Equal(3, fight.Borrowed.DistinctBy(borrowed => borrowed.Tag).Count());
        Assert.Equal([0, 1, 2, 3], fight.Units.Select(unit => unit.PlayerSlot).Order());
        Assert.All(fight.Units.Where(unit => unit.PlayerSlot != 0), unit => Assert.Equal((0, 0), (unit.Id, unit.Luck)));
        // Nobody taps, and they fight all the same: the server itself has them on auto from the first tick on.
        await server.PassAsync(3_000);
        Assert.Null(one.Player.Wrong);
        Assert.Contains(one.Player.Inputs, input => fight.Borrowed.Any(borrowed => borrowed.Seat == input.PlayerSlot));
        Assert.DoesNotContain(one.Player.Inputs, input => input.PlayerSlot == 0);
    }

    /// <summary>The copy of one of them cannot be saved. The log says so, with the fight, the others lend all the same, and the fight goes on.</summary>
    [Fact]
    public async Task AUnitThatCouldNotBeLentIsInTheLog()
    {
        var log = new LogCatcher();
        await using var server = await MatchServer.StartAsync(postgres, log);
        var all = await server.SeekersAsync(2);
        var (ann, bob) = (all[0].Player, all[1].Player);
        await ExecuteAsync(server.Server.Database,
            $"""
            CREATE FUNCTION on_purpose() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF NEW.player_id = '{ann.Id}' THEN RAISE EXCEPTION 'on purpose'; END IF; RETURN NEW; END $$;
            CREATE TRIGGER on_purpose BEFORE INSERT ON match_lenders FOR EACH ROW EXECUTE FUNCTION on_purpose()
            """);
        foreach (var player in new[] { ann, bob }) await player.ConnectAsync();
        await server.RoomAsync("r_rats", ann, bob); // the host is the one who fails, and comes first
        await server.FightAsync(ann, bob);
        await server.UntilAsync(() => log.Lines.Any(Says), what: "a line in the log");
        Assert.Equal(1, await LendersAsync(server));
        Assert.Equal(1, await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM match_lenders WHERE player_id = @bob", ("bob", bob.Id)));
        await server.ToTheEndAsync(ann, bob);
        Assert.Equal((null, "won paid f"), (ann.Wrong, await server.FightRowAsync(ann.Id)));

        bool Says(string line) => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains($"1 units of fight {ann.Fight!.Fight} are not there to borrow", StringComparison.Ordinal);
    }

    /// <summary>With borrowed units a fight is won and paid like any other, and only those who were there get something.</summary>
    [Fact]
    public async Task BorrowedUnitsGetNothing()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(2);
        await LendAsync(server, all[0]);
        var tooth = await all[0].Player.HasAsync("ma_tooth");
        await all[1].JoinAsync(request => request.Raid = "r_rats");
        await server.LookAsync(20_000);
        await server.UntilAsync(() => all[1].Offers == 1);
        await all[1].DoAsync(hub => hub.Answer(new() { RequestId = Guid.NewGuid(), Fill = true }));
        await server.LookAsync();
        await server.FightAsync(all[1]);
        var fight = all[1].Player.Fight!;
        Assert.Equal(all[0].Player.Tag, Assert.Single(fight.Borrowed).Tag);
        Assert.Equal([0, 0, 0, 1], fight.Units.Select(unit => unit.PlayerSlot).Order()); // one to borrow, so three of one's own
        await server.ToTheEndAsync(all[1].Player);
        Assert.Equal("won paid f", await server.FightRowAsync(all[1].Id));
        Assert.Equal(tooth, await all[0].Player.HasAsync("ma_tooth"));
        Assert.Equal(1, await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM room_fighters WHERE fight_id = @fight", ("fight", fight.Fight)));

        // They can go on in the same room, as in any other.
        await server.UntilAsync(() => all[1].Player.Room!.Stage == RoomStage.Results);
        await all[1].Player.DoAsync(hub => hub.PlayAgain(RoomPlayer.Plain));
        await server.UntilAsync(() => all[1].Player.Room!.Stage == RoomStage.Lobby);
        await all[1].Player.ChooseAsync();
        await server.FightAsync(all[1].Player);
        Assert.Single(all[1].Player.Fight!.Borrowed);
    }

    /// <summary>In an empty game everybody who waits gets the offer again and again, and starts with units of their own.</summary>
    [Fact]
    public async Task NobodyForgotten()
    {
        await using var server = await MatchServer.StartAsync(postgres, ("Matching:RoundMs", "500"));
        var one = (await server.SeekersAsync(1))[0];
        await one.JoinAsync();
        await PassAsync(() => one.Offers >= 3);
        await one.DoAsync(hub => hub.Answer(new() { RequestId = Guid.NewGuid(), Fill = true }));
        await PassAsync(() => one.Found is not null); // by the job alone
        await server.FightAsync(one);
        Assert.Empty(one.Player.Fight!.Borrowed);
        Assert.All(one.Player.Fight.Units, unit => Assert.Equal(0, unit.PlayerSlot));
        Assert.Equal(4, one.Player.Fight.Units.Length);

        async Task PassAsync(Func<bool> done) => await server.UntilAsync(() =>
        {
            if (!done()) server.Knobs.Move(100);
            return done();
        });
    }

    /// <summary>The host had the energy in the line and has it no longer. The others go on without waiting for that.</summary>
    [Fact]
    public async Task SomebodyElsePaysWhenTheHostCannot()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all);
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null));
        var host = all.Single(one => one.Id == server.Room(all[0].Player)!.Host);
        await ExecuteAsync(server.Server.Database, "INSERT INTO energy (player_id, points, counted_at, regen_ms, cap, refills) VALUES (@me, 10, now(), 600000, 60, 0) ON CONFLICT (player_id) DO UPDATE SET points = 10", ("me", host.Id));
        var rest = all.Where(one => one != host).ToArray();
        foreach (var one in all) await one.Player.ComeBackAsync();
        await server.PassAsync(3_100);
        await server.UntilAsync(() => host.Player.Closed is not null, what: "the host is out");
        await server.PassAsync(3_100);
        await server.UntilAsync(() => rest.All(one => one.Player.Fight is not null), what: "the fight of the others");
        Assert.Equal(10, await host.Player.EnergyAsync());
    }

    /// <summary>The page switches the line off, or all rooms: nobody joins, and whoever waits is told, with the text of the page.</summary>
    [Theory]
    [InlineData(MatchDoor.Feature)]
    [InlineData(RoomSwitch.Feature)]
    public async Task ItCanBeSwitchedOff(string feature)
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(2);
        await all[0].JoinAsync();
        await ExecuteAsync(server.Server.Database, SwitchOff, ("name", feature));
        await server.LookAsync();
        await server.UntilAsync(() => all[0].Ended is not null);
        Assert.Equal((SwitchesErrorCodes.Off, true), (all[0].Ended!.Code, all[0].Ended!.Off is not null));
        var refused = await all[1].AskAsync(hub => hub.Join(all[1].Request()));
        Assert.Equal((SwitchesErrorCodes.Off, true), (refused.Refused, refused.Off is not null));
        Assert.Equal(0, server.Line().WaitingCount);
    }

    /// <summary>
    /// The switch of the Weekly Raid stops the line for its raids and no other: nobody joins, whoever waits is put out with the text of the
    /// page, and a group that was found already does not begin. Nobody pays, and nothing is written down.
    /// </summary>
    [Fact]
    public async Task TheWeeklyRaidIsSwitchedOff()
    {
        await using var server = await RaidServer.OnAsync(await postgres.NewDatabaseAsync(), more: [MatchKnobsFeature.Setting, ("Matching:RoundMs", "60000")]);
        var rooms = server.Rooms;
        var all = new Seeking[5];
        for (var i = 0; i < all.Length; i++) all[i] = await new Seeking(rooms, await server.PlayerAsync(connected: false)).ConnectAsync();
        var (found, waits, late, rats) = (all[..2], all[2], all[3], all[4]);
        foreach (var one in found) await one.JoinAsync(Wyrm);
        await rooms.LookAsync();
        await rooms.LookAsync(20_000);
        await rooms.UntilAsync(() => found.All(one => one.Offers > 0), what: "the offers");
        foreach (var one in found) await one.DoAsync(hub => hub.Answer(new() { RequestId = Guid.NewGuid(), Fill = true }));
        await rooms.LookAsync(1_000);
        await rooms.UntilAsync(() => found.All(one => one.Found is not null), what: "the group");
        await waits.JoinAsync(Wyrm);
        await rats.JoinAsync(request => request.Raid = "r_rats");

        await ExecuteAsync(server.Database, SwitchOff, ("name", RoomSwitch.WeeklyRaid));
        var refused = await late.AskAsync(hub => hub.Join(late.Request("wyrm_1")));
        Assert.Equal((SwitchesErrorCodes.Off, "soon"), (refused.Refused, refused.Off?.Text));
        await rooms.LookAsync(1_000);
        await rooms.UntilAsync(() => waits.Ended is not null, what: "out of the line");
        Assert.Equal((SwitchesErrorCodes.Off, "soon"), (waits.Ended!.Code, waits.Ended.Off?.Text));
        Assert.Equal((null, 1), (rats.Ended, rooms.Line().WaitingCount));

        foreach (var one in found) await one.Player.ComeBackAsync();
        await rooms.PassAsync(3_100);
        await rooms.UntilAsync(() => found.All(one => one.Player.Room?.Problem is not null), what: "why it does not start");
        Assert.All(found, one => Assert.Equal((SwitchesErrorCodes.Off, "soon"), (one.Player.Room!.Problem, one.Player.Room.Off?.Text)));
        Assert.Equal(0L, await ScalarAsync<long>(server.Database, "SELECT (SELECT count(*) FROM room_fights) + (SELECT count(*) FROM weekly_raid_fights)"));
        foreach (var one in found) Assert.Equal(RoomServer.FullEnergy, await one.Player.EnergyAsync());

        static void Wyrm(JoinMatchRequest request) => request.Raid = "wyrm_1";
    }

    /// <summary>The real door of Progress/: neither raids with others nor Giant Bosses are open for somebody new.</summary>
    [Fact]
    public async Task ItHasToBeUnlocked()
    {
        await using var server = await MatchServer.StartAsync(postgres, ProgressServer.Content, (ProgressServer.Setting, "odd"));
        server.Server.Knobs().Dice = ProgressServer.High;
        var one = await new Seeking(server, await server.PlayerAsync(connected: false, bare: true)).ConnectAsync();
        using var walker = new Walker(server.Server, one.Player.Account);
        await walker.ToAsync(SessionStep.LaterStages);
        await walker.WinAsync("t_b");
        await one.RefusedAsync(ProgressErrorCodes.FeatureLocked, request => request.Raid = "king");
        await walker.RankAsync(6);
        await one.RefusedAsync(ProgressErrorCodes.FeatureLocked, request => request.Raid = "king");
        await walker.WinAsync("t_c");
        server.Knobs.Move(10_000);
        await one.JoinAsync(request => request.Raid = "king");
    }

    /// <summary>A flood is cut off, an old session ends, and so does a phone that only sits there. A server that stops says so.</summary>
    [Fact]
    public async Task PhonesThatDoNotBelongThereAreCutOff()
    {
        await using var server = await MatchServer.StartAsync(postgres, ("Matching:IdlePhoneSeconds", "30"));
        var all = await server.SeekersAsync(4);
        for (var i = 0; i < 300 && all[0].Ended is null; i++)
        {
            try
            {
                await all[0].LeaveAsync();
            }
            catch (Exception) when (all[0].Ended is not null)
            {
                break;
            }
        }
        await server.UntilAsync(() => all[0].Ended is not null);
        Assert.Equal(ErrorCodes.TooManyRequests, all[0].Ended!.Code);

        await MatchServer.JoinAsync(all[1], all[2]);
        await ExecuteAsync(server.Server.Database, "UPDATE logins SET session_expires_at = now() - interval '1 second' WHERE player_id = @me", ("me", all[1].Id));
        await server.LookAsync();
        await server.UntilAsync(() => all[1].Ended is not null);
        Assert.Equal(ErrorCodes.NotLoggedIn, all[1].Ended!.Code);
        Assert.Equal(1, server.Line().WaitingCount);

        await server.LookAsync(30_000);
        await server.UntilAsync(() => all[3].Ended is not null);
        Assert.Equal(MatchingErrorCodes.Idle, all[3].Ended!.Code);
        Assert.Null(all[2].Ended);
        server.Line().Stop();
        await server.UntilAsync(() => all[2].Ended is not null);
        Assert.Equal((MatchingErrorCodes.ServerStops, true), (all[2].Ended!.Code, all[2].Ended!.Ends));
    }

    /// <summary>A server without a place for one more room puts nobody into a group, and everybody keeps the place in the line.</summary>
    [Fact]
    public async Task ABusyServerStartsNoGroup()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all);
        server.Knobs.LoopMs = 30;
        await server.LookAsync();
        Assert.Equal(4, server.Line().WaitingCount);
        server.Knobs.LoopMs = 0;
        await server.LookAsync(100);
        await server.FightAsync(all);
    }

    /// <summary>The numbers of /config, on a server as it ships: the line takes players, and after 20 seconds comes the offer.</summary>
    [Fact]
    public async Task WithTheNumbersOfTheConfigItIsOpen()
    {
        await using var server = await RoomServer.StartAsync(postgres, ("Matching:RoundMs", "60000"));
        Assert.Empty(server.Server.Services.GetRequiredService<MatchPlan>().Missing);
        var one = await new Seeking(server, await server.PlayerAsync(connected: false)).ConnectAsync();
        await one.JoinAsync();
        await server.LookAsync();
        await server.LookAsync(19_900);
        Assert.Equal((1, 0), (server.Line().WaitingCount, one.Offers));
        await server.LookAsync(100);
        await server.UntilAsync(() => one.Offers > 0, what: "the offer");
    }

    /// <summary>A config from before the numbers: closed for everybody, and the log says what is missing. Rooms with friends work.</summary>
    [Fact]
    public async Task WithoutRulesInTheConfigItIsClosed()
    {
        await using var server = await RoomServer.StartAsync(postgres, MatchKnobsFeature.Closed);
        var one = await new Seeking(server, await server.PlayerAsync(connected: false)).ConnectAsync();
        await one.RefusedAsync(MatchingErrorCodes.Closed);
        Assert.NotEmpty(server.Server.Services.GetRequiredService<MatchPlan>().Missing);
        Assert.Equal(0, await LendersAsync(server));
    }

    internal static Task<long> LendersAsync(RoomServer server) => ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM match_lenders");

    /// <summary>One raid in a room of their own, so that others can borrow from them.</summary>
    internal static async Task LendAsync(RoomServer server, Seeking one)
    {
        var before = await LendersAsync(server);
        await one.Player.ConnectAsync();
        await server.RoomAsync("r_tough", one.Player);
        await server.FightAsync(one.Player);
        await server.UntilAsync(() => LendersAsync(server).Result > before, what: "the copy");
    }

    internal static Task BlockAsync(RoomServer server, Seeking one, Seeking other) =>
        ExecuteAsync(server.Server.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@one, @other, now())", ("one", one.Id), ("other", other.Id));

    private const string SwitchOff = "INSERT INTO switches (kind, name, text) VALUES ('feature', @name, 'soon')";

    internal static async Task<int> PowerAsync(RoomServer server, Seeking one, int unit)
    {
        await using var scope = server.Server.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<MatchDoor>().PowerAsync(one.Id, one.Player.Units[unit], default);
    }

    private static Leaves? LeavesOf(RoomServer server, Seeking one) => server.Line().LeavesOf(one.Id);
}
