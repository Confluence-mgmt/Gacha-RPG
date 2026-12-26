using Game.Contracts;
using Game.Server.Matching;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Rooms;
using Game.Server.Tests.WeeklyRaid;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using AgeBand = Game.Server.Privacy.AgeBand;

namespace Game.Server.Tests.Matching;

/// <summary>Several phones of one player, many players at once, and what happens between the line and the room.</summary>
[Collection(ServerTests.Name)]
public sealed class LivePhoneTests(PostgresFixture postgres)
{
    /// <summary>
    /// After a restart everybody joins at once, and there are more of them than connections. Only so many ask at the same time, each
    /// with one connection, so the rest of the server goes on, and nobody waits for a connection that another one who waits has.
    /// </summary>
    [Fact]
    public async Task ManyJoinAtOnce()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await RoomServer.OnAsync(database + ";Maximum Pool Size=4;Timeout=10", null, MatchKnobsFeature.Setting, ("Matching:RoundMs", "60000"), ("Matching:JoinsAtOnce", "2"));
        var all = await server.SeekersAsync(10);
        await using var source = NpgsqlDataSource.Create(database);
        await using var other = await source.OpenConnectionAsync();
        await using var slow = await other.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("LOCK TABLE units IN ACCESS EXCLUSIVE MODE", other, slow)) await hold.ExecuteNonQueryAsync();
        var joins = all.Select(one => one.JoinAsync()).ToArray();
        await server.UntilAsync(() => AskingAsync().Result >= 2, what: "the first ones ask for their units");
        for (var i = 0; i < 5; i++) await server.LookAsync(); // the others have a connection meanwhile
        Assert.Equal(2, await AskingAsync());
        await slow.RollbackAsync();
        await Task.WhenAll(joins);
        Assert.Equal(10, server.Line().WaitingCount);

        Task<long> AskingAsync() => ScalarAsync<long>(database, "SELECT count(*) FROM pg_locks WHERE NOT granted AND relation = 'units'::regclass");
    }

    /// <summary>One connection is left for all of them. A join that needs a second one while it has the first would never get it.</summary>
    [Fact]
    public async Task AJoinNeedsOneConnection()
    {
        await using var server = await RoomServer.OnAsync(await postgres.NewDatabaseAsync() + ";Maximum Pool Size=4;Timeout=5", null, MatchKnobsFeature.Setting, ("Matching:RoundMs", "60000"));
        var all = await server.SeekersAsync(4);
        var pool = server.Server.Services.GetRequiredService<NpgsqlDataSource>();
        await using (var first = await pool.OpenConnectionAsync())
        await using (var second = await pool.OpenConnectionAsync())
        await using (var third = await pool.OpenConnectionAsync())
            await Task.WhenAll(all.Select(one => one.JoinAsync()));
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null), what: "the group");
    }

    /// <summary>An older phone may stay while it waits. Then it hears that there is a newer one, and nobody has to look for it any more.</summary>
    [Fact]
    public async Task AnOlderPhoneStaysOnlyWhileItWaits()
    {
        await using var server = await MatchServer.StartAsync(postgres, ("Matching:MostPhones", "2"));
        var all = await server.SeekersAsync(1);
        var (older, late) = (all[0], await server.PlayerAsync(connected: false));
        await older.JoinAsync();
        var newer = await older.OtherPhone().ConnectAsync();
        await server.UntilAsync(() => server.Line().PhoneCount == 2);
        var full = await new Seeking(server, late).ConnectAsync(); // both of the first player count
        await server.UntilAsync(() => full.Ended is not null);
        Assert.Equal(MatchingErrorCodes.ServerFull, full.Ended!.Code);
        await older.LeaveAsync();
        await server.UntilAsync(() => older.Ended is not null);
        Assert.Equal((MatchingErrorCodes.OtherPhone, true), (older.Ended!.Code, older.Ended.Ends));
        Assert.Equal(1, server.Line().PhoneCount);
        await newer.JoinAsync();

        // The newer one goes, and the one that waits is the newest again: it can leave and come back as if nothing had been.
        var third = await newer.OtherPhone().ConnectAsync();
        await server.UntilAsync(() => server.Line().PhoneCount == 2);
        await third.HangUpAsync();
        await newer.LeaveAsync();
        server.Knobs.Move(10_000); // the pause for leaving twice
        await newer.JoinAsync();
        Assert.Null(newer.Ended);
        // A phone that does nothing goes when an even newer one comes.
        await newer.LeaveAsync();
        server.Knobs.Move(10_000);
        var fourth = await newer.OtherPhone().ConnectAsync();
        await server.UntilAsync(() => newer.Ended is not null);
        await fourth.JoinAsync();
        Assert.Equal((1, 1), (server.Line().PhoneCount, server.Line().WaitingCount));
        // The stop reaches both.
        var fifth = await fourth.OtherPhone().ConnectAsync();
        await server.UntilAsync(() => server.Line().PhoneCount == 2);
        server.Line().Stop();
        await server.UntilAsync(() => fourth.Ended is not null && fifth.Ended is not null);
        Assert.Equal((MatchingErrorCodes.ServerStops, MatchingErrorCodes.ServerStops), (fourth.Ended!.Code, fifth.Ended!.Code));
    }

    /// <summary>The one that waits is out of the line because the newer one heard that this player may not play with strangers.</summary>
    [Fact]
    public async Task TheOlderPhoneHearsWhyItWaitsNoLonger()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var older = (await server.SeekersAsync(1))[0];
        await older.JoinAsync();
        var newer = await older.OtherPhone().ConnectAsync();
        await server.AgeAsync(older.Id, AgeBand.Child);
        var refused = (await newer.AskAsync(hub => hub.Join(newer.Request()))).Refused!;
        Assert.StartsWith("privacy_", refused, StringComparison.Ordinal);
        await server.UntilAsync(() => older.Ends.Count == 2);
        Assert.Equal([(refused, false), (MatchingErrorCodes.OtherPhone, true)], older.Ends.Select(end => (end.Code, end.Ends)));
        Assert.Equal((0, 1), (server.Line().WaitingCount, server.Line().PhoneCount));
    }

    /// <summary>A no about another raid says nothing about the one that this player waits for.</summary>
    [Fact]
    public async Task ARefusedJoinKeepsTheWait()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var one = (await server.SeekersAsync(1))[0];
        await one.JoinAsync();
        Knobs.Of(one.Id).Closed = "st_rats";
        await one.RefusedAsync("test_closed", request => request.Raid = "r_rats");
        await one.RefusedAsync(RoomsErrorCodes.RaidClosed, request => request.Raid = "r_none");
        await server.LookAsync();
        Assert.Equal((1, null), (server.Line().WaitingCount, one.Ended));
        await one.LeaveAsync();
        server.Knobs.Move(10_000);
        Knobs.Of(one.Id).Closed = "st_tough"; // so that there is something to refuse here
        await one.RefusedAsync("test_closed");
    }

    /// <summary>Leave the group and join again before the server has looked: that is what a player does who taps fast.</summary>
    [Fact]
    public async Task WaitingAgainRightAfterLeavingTheGroup()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        var one = all[0];
        await GroupAsync();
        await one.Player.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await one.JoinAsync(); // the first time is free
        await server.LookAsync();
        Assert.Equal((1, 1, null), (server.Line().WaitingCount, server.Line().LeavesOf(one.Id)!.Left.Length, one.Ended));

        // The second time costs a pause, also when nobody has looked yet.
        await one.LeaveAsync();
        var paused = await one.AskAsync(hub => hub.Join(one.Request()));
        Assert.Equal((MatchingErrorCodes.Paused, 9_000), (paused.Refused, paused.PauseMs));
        server.Knobs.Move(10_000);
        var others = await server.SeekersAsync(3);
        all = [one, .. others];
        await GroupAsync();
        await one.Player.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        paused = await one.AskAsync(hub => hub.Join(one.Request()));
        Assert.Equal((MatchingErrorCodes.Paused, 9_000), (paused.Refused, paused.PauseMs));

        async Task GroupAsync()
        {
            await MatchServer.JoinAsync(all);
            await server.LookAsync();
            await server.UntilAsync(() => all.All(seeker => seeker.Found is not null), what: "the group");
            await one.Player.ComeBackAsync();
        }
    }

    /// <summary>
    /// A second phone asks to join while the first one gets its group, and is in the line when the player leaves that group. The
    /// server counts the leaving only now, but it costs nothing, so there is no reason to end the wait.
    /// </summary>
    [Fact]
    public async Task ANewWaitEndsOnlyForAPause()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all);
        var second = await all[0].OtherPhone().ConnectAsync();
        await using var source = NpgsqlDataSource.Create(server.Server.Database);
        await using var other = await source.OpenConnectionAsync();
        await using var slow = await other.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("LOCK TABLE units IN ACCESS EXCLUSIVE MODE", other, slow)) await hold.ExecuteNonQueryAsync();
        var join = second.JoinAsync();
        await server.UntilAsync(() => ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM pg_locks WHERE NOT granted AND relation = 'units'::regclass").Result > 0, what: "the join waits");
        await server.LookAsync(); // asks nothing about units
        await server.UntilAsync(() => all[0].Ended is not null);
        Assert.Equal((4, MatchingErrorCodes.OtherPhone), (all[0].Found!.Players, all[0].Ended!.Code));
        await slow.RollbackAsync();
        await join;
        await all[0].Player.ComeBackAsync();
        await all[0].Player.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.LookAsync();
        Assert.Equal((1, 1), (server.Line().WaitingCount, server.Line().LeavesOf(all[0].Id)!.Left.Length));
        Assert.Null(second.Ended);
    }

    /// <summary>Somebody goes into a room of friends in the moment in which the group gets its own.</summary>
    [Fact]
    public async Task WhoeverIsInAnotherRoomMeanwhile()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(5);
        var (one, late) = (all[0], all[4]);
        await one.Player.ConnectAsync();
        await MatchServer.JoinAsync(all[..4]);
        server.Knobs.BeforeLoad = () => one.Player.DoAsync(hub => hub.Create(one.Player.NewRoom("r_rats"))).GetAwaiter().GetResult();
        await server.LookAsync();
        await server.UntilAsync(() => one.Ended is not null && all[1..4].All(seeker => seeker.Found is not null));
        Assert.Equal((MatchingErrorCodes.InARoom, false, null), (one.Ended!.Code, one.Ended.Ends, one.Found));
        Assert.All(all[1..4], seeker => Assert.Equal(3, seeker.Found!.Players));
        Assert.Equal(RoomKind.Code, one.Player.Room!.Kind);
        await server.FightAsync(all[1..4]);
        Assert.Equal(0, server.Line().WaitingCount);

        // The same with time enough for a look.
        await late.JoinAsync();
        await late.Player.ConnectAsync();
        await late.Player.DoAsync(hub => hub.Create(late.Player.NewRoom("r_rats")));
        await server.LookAsync();
        await server.UntilAsync(() => late.Ended is not null);
        Assert.Equal((MatchingErrorCodes.InARoom, false), (late.Ended!.Code, late.Ended.Ends));
        Assert.Equal(0, server.Line().WaitingCount);
    }

    /// <summary>Two groups, and the server has a place for one room. The others wait on, as long as they have waited.</summary>
    [Fact]
    public async Task WithoutARoomEverybodyKeepsThePlace()
    {
        await using var server = await MatchServer.StartAsync(postgres, ("Rooms:Loops", "1"), ("Rooms:RoomsPerLoop", "1"));
        var all = await server.SeekersAsync(8);
        await MatchServer.JoinAsync(all);
        await server.LookAsync(700);
        await server.UntilAsync(() => all.Count(one => one.Found is not null) == 4, what: "one group");
        var rest = all.Where(one => one.Found is null).ToArray();
        Assert.Equal(4, server.Line().WaitingCount);
        server.Knobs.Move(300);
        foreach (var one in rest) Assert.Equal((1_000, null), ((await one.JoinAsync()).WaitedMs, one.Ended));
        await server.LookAsync();
        Assert.All(rest, one => Assert.Null(one.Found));
    }

    /// <summary>All of them said yes to whoever comes, so the host sends nobody away.</summary>
    [Fact]
    public async Task TheHostRemovesNobodyWhileTheyGather()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all);
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null));
        var host = all.Single(one => one.Id == server.Room(all[0].Player)!.Host).Player;
        await host.ComeBackAsync();
        foreach (var seat in Enumerable.Range(0, 4).Where(seat => seat != host.Room!.You))
            Assert.Equal(RoomsErrorCodes.Started, await host.AskAsync(hub => hub.Remove(new() { RequestId = Guid.NewGuid(), Seat = seat })));
        Assert.Equal(4, server.Room(host)!.Seats.Count);
    }

    /// <summary>The start is refused for a reason that nobody can put right by going. Then they sit in a lobby like any other, and see why.</summary>
    [Fact]
    public async Task AStartThatFailsEndsInALobby()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all);
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null));
        var host = all.Single(one => one.Id == server.Room(all[0].Player)!.Host);
        Knobs.Of(host.Id).Closed = "st_tough";
        foreach (var one in all) await one.Player.ComeBackAsync();
        await server.PassAsync(3_100);
        await server.UntilAsync(() => all.All(one => one.Player.Room is { Stage: RoomStage.Lobby, Problem: not null }), what: "the reason");
        await server.PassAsync(15_000);
        var room = server.Room(host.Player)!;
        Assert.Equal((RoomPhase.Lobby, false, 4), (room.Phase, room.IsGathering, room.Seats.Count));
        Assert.All(all, one => Assert.Equal((null, "test_closed"), (one.Player.Fight, one.Player.Room!.Problem)));
        Assert.Equal(RoomServer.FullEnergy, await host.Player.EnergyAsync());
        // When the reason is gone they say yes themselves, as in any other lobby.
        Knobs.Of(host.Id).Closed = "";
        await server.ReadyAsync([.. all.Select(one => one.Player)]);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => all.All(one => one.Player.Fight is not null), what: "the fight");
    }

    [Fact]
    public async Task FriendsBorrowNothing()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(2);
        await LiveMatchTests.LendAsync(server, all[0]);
        await all[1].Player.ConnectAsync();
        await server.RoomAsync("r_tough", all[1].Player);
        await server.FightAsync(all[1].Player);
        Assert.Empty(all[1].Player.Fight!.Borrowed);
        Assert.All(all[1].Player.Fight!.Units, unit => Assert.Equal(0, unit.PlayerSlot));
    }

    /// <summary>The first one always comes along, the others may be left out for somebody else. So only the first one says how strong somebody is.</summary>
    [Fact]
    public async Task PowerIsThatOfTheFirstUnit()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        var strong = MatchKnobsFeature.Terms.Rules.BorrowPowerBp;
        var (second, last) = (await LiveMatchTests.PowerAsync(server, all[0], 1), await LiveMatchTests.PowerAsync(server, all[0], 3));
        Assert.False(MatchRules.AreNear(second, last, strong), $"{second} and {last} are no test");
        for (var i = 0; i < 4; i++) await all[i].JoinAsync(request => request.Units = i % 2 == 0 ? request.Units : [request.Units[0], request.Units[3], request.Units[2], request.Units[1]]);
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null), what: "the group");
    }

    /// <summary>Whoever sends bytes that nobody can read is cut off as fast as with any other flood.</summary>
    [Fact]
    public async Task AFloodOfBrokenBytesIsCutOff()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var broken = new RoomLoopTests.BrokenSerializer();
        var one = await new Seeking(server, await server.PlayerAsync(connected: false)).ConnectAsync(broken);
        broken.Bytes = [0xc1];
        for (var i = 0; i < 400 && one.Ended is null; i++) await Assert.ThrowsAnyAsync<Exception>(() => one.LeaveAsync());
        Assert.Equal((ErrorCodes.TooManyRequests, true), (one.Ended?.Code, one.Ended?.Ends));
    }

    /// <summary>Also a server on which nobody can wait gets rid of phones that only sit there, by its own job.</summary>
    [Fact]
    public async Task IdlePhonesGoAlsoWhileItIsClosed()
    {
        await using var server = await RoomServer.StartAsync(postgres, MatchKnobsFeature.Closed, ("Matching:IdlePhoneSeconds", "30"));
        var one = await new Seeking(server, await server.PlayerAsync(connected: false)).ConnectAsync();
        await one.RefusedAsync(MatchingErrorCodes.Closed);
        await server.UntilAsync(() =>
        {
            server.Knobs.Move(500);
            return one.Ended is not null;
        }, what: "the job");
        Assert.Equal((MatchingErrorCodes.Idle, 0), (one.Ended!.Code, server.Line().PhoneCount));
    }

    /// <summary>The door asks the feature that has the raid, the room plays it by the rules of the week, and the raid keeps its own book.</summary>
    [Fact]
    public async Task AWeeklyRaid()
    {
        await using var raid = new RaidServer(await MatchServer.StartAsync(postgres, RaidServer.Content, (RaidServer.Setting, "spec")));
        var (server, now) = (raid.Rooms, raid.Clock.Now!.Value);
        raid.Knobs.Plan = _ => RaidServer.PlanAt(now);
        var all = new Seeking[4];
        for (var i = 0; i < 4; i++) all[i] = await new Seeking(server, await raid.PlayerAsync(connected: false)).ConnectAsync();
        await raid.RankAsync(all[3].Id, 1);
        await all[3].RefusedAsync(ProgressErrorCodes.FeatureLocked, request => request.Raid = "wyrm_1");
        await raid.RankAsync(all[3].Id, 20);
        foreach (var one in all) await one.JoinAsync(request => request.Raid = "wyrm_1");
        await server.LookAsync();
        await server.FightAsync(all);
        Assert.All(all, one => Assert.NotEmpty(one.Player.Fight!.Rules));
        await server.ToTheEndAsync([.. all.Select(one => one.Player)]);
        foreach (var one in all)
        {
            Assert.Null(one.Player.Wrong);
            Assert.Equal("wyrm_1 paid", await ScalarAsync<string>(raid.Database, "SELECT string_agg(raid || CASE WHEN paid_at IS NULL THEN ' open' ELSE ' paid' END, ', ') FROM weekly_raid_fights WHERE player_id = @me", ("me", one.Id)));
        }
    }
}
