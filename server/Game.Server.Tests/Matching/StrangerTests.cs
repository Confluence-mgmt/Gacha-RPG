using Game.Contracts;
using Game.Server.Matching;
using Game.Server.Rooms;
using Game.Server.Social;
using Game.Server.Tests.PlayerNames;
using Game.Server.Tests.Rooms;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Matching;

/// <summary>What the page "Anyone" of the app promises, on the real server. The app's side of it: client/Assets/Game/RoomScreens/Tests/Logic/StrangerTests.cs.</summary>
[Collection(ServerTests.Name)]
public sealed class StrangerTests(PostgresFixture postgres)
{
    /// <summary>
    /// A blocks B with the button that a player has. Whatever the two do then in the search, they never share a room, and neither gets the other's
    /// hero lent. Nobody is told why: B waits like anybody whom nobody fits.
    /// </summary>
    [Fact]
    public async Task Blocked()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(6);
        var (ann, bob) = (all[0], all[1]);
        foreach (var one in new[] { ann, bob }) // both heroes are there to borrow
        {
            await LiveMatchTests.LendAsync(server, one);
            await one.Player.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
            await server.UntilAsync(() => server.Room(one.Player) is null, 330, "the end of that fight");
        }
        await BlockAsync(server, ann, bob);

        // Alone in the line with each other, for longer than any widening of the search takes.
        await MatchServer.JoinAsync(ann, bob);
        foreach (var wait in new[] { 0, 5_000, 5_000, 15_000 }) await server.LookAsync(wait);
        await server.UntilAsync(() => ann.Offers > 0 && bob.Offers > 0, what: "the offers");
        Assert.Equal((null, null), (ann.Found, bob.Found));
        Assert.Equal((null, null), (ann.Ended, bob.Ended));

        // Both want to start with borrowed heroes: two rooms, and in none of them the hero of the other one.
        foreach (var one in new[] { ann, bob }) await one.DoAsync(hub => hub.Answer(new() { RequestId = Guid.NewGuid(), Fill = true }));
        await server.LookAsync(1_000);
        await server.UntilAsync(() => ann.Found is not null && bob.Found is not null, what: "a room for each");
        Assert.Equal((1, 1), (ann.Found!.Players, bob.Found!.Players));
        Assert.NotSame(server.Room(ann.Player), server.Room(bob.Player));
        await server.FightAsync(ann, bob);
        Assert.DoesNotContain(ann.Player.Fight!.Borrowed, one => one.Tag == bob.Player.Tag);
        Assert.DoesNotContain(bob.Player.Fight!.Borrowed, one => one.Tag == ann.Player.Tag);
    }

    /// <summary>With three others who fit to both, only one of the two gets in, and it is not both one after the other into the same room.</summary>
    [Fact]
    public async Task BlockedAmongOthers()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(5);
        await BlockAsync(server, all[1], all[0]);
        await MatchServer.JoinAsync(all);
        await server.LookAsync();
        await server.UntilAsync(() => all[2..].All(one => one.Found is not null), what: "the group");
        Assert.Equal(1, new[] { all[0], all[1] }.Count(one => one.Found is null));
        Assert.Equal(1, server.Line().WaitingCount);
    }

    /// <summary>They wait already when one of them blocks the other, and a moment later the group would have been full.</summary>
    [Fact]
    public async Task BlockedWhileTheyWait()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all[..3]);
        await server.LookAsync();
        await BlockAsync(server, all[2], all[0]);
        await all[3].JoinAsync();
        foreach (var wait in new[] { 0, 5_000, 10_000 }) await server.LookAsync(wait);
        Assert.All(all, one => Assert.Null(one.Found));
        Assert.Equal(4, server.Line().WaitingCount);
    }

    /// <summary>Nobody was there, he looked for a minute, was asked twice and went: no energy is gone, nothing is owed, no room is left.</summary>
    [Fact]
    public async Task LookingCostsNothing()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var one = (await server.SeekersAsync(1))[0];
        await one.JoinAsync();
        for (var i = 0; i < 12; i++) await server.LookAsync(5_000);
        await server.UntilAsync(() => one.Offers > 1, what: "the offers");
        Assert.Null((await one.LeaveAsync()).Refused);
        await server.LookAsync(1_000);
        Assert.Equal(RoomServer.FullEnergy, await one.Player.EnergyAsync());
        Assert.Equal((0L, 0L), (await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM energy_payments"), await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM room_fights")));
        Assert.Null(server.Room(one.Player));
        Assert.Null(one.Found);
    }

    /// <summary>While the group comes the room says that it starts by itself. In the lobby after the fight it is one like any other.</summary>
    [Fact]
    public async Task TheRoomSaysThatItGathers()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        await MatchServer.JoinAsync(all);
        await server.LookAsync();
        await server.UntilAsync(() => all.All(one => one.Found is not null));
        var ann = all[0].Player;
        await ann.ComeBackAsync();
        await server.UntilAsync(() => ann.Room is not null);
        Assert.Equal((RoomStage.Lobby, true), (ann.Room!.Stage, ann.Room.Gathers));
        await server.PassAsync(10_100); // the others never come
        await server.PassAsync(3_100);
        await server.UntilAsync(() => ann.Fight is not null, what: "the fight");
        await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Fighting);
        Assert.False(ann.Room!.Gathers);
    }

    /// <summary>The start fails for a reason that they have to look at: then it does not start by itself any more, and they can choose, wait or go.</summary>
    [Fact]
    public async Task WhenItCannotStartItIsAnOrdinaryLobby()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var ann = (await server.SeekersAsync(1))[0];
        await ann.JoinAsync();
        await server.LookAsync();
        await server.LookAsync(20_000);
        await server.UntilAsync(() => ann.Offers > 0, what: "the offer");
        await ann.DoAsync(hub => hub.Answer(new() { RequestId = Guid.NewGuid(), Fill = true }));
        await server.LookAsync(1_000);
        await server.UntilAsync(() => ann.Found is not null, what: "the room");
        await ann.Player.ComeBackAsync();
        await ExecuteAsync(server.Server.Database, "INSERT INTO switches (kind, name, text) VALUES ('feature', 'Rooms', 'soon')");
        await server.PassAsync(3_100);
        await server.UntilAsync(() => ann.Player.Room is { Stage: RoomStage.Lobby, Problem: not null }, what: "the lobby");
        Assert.Equal((false, "soon"), (ann.Player.Room!.Gathers, ann.Player.Room.Off?.Text));
        Assert.Equal(RoomServer.FullEnergy, await ann.Player.EnergyAsync());
    }

    /// <summary>Support takes the name of the owner away, or the account goes, while others fight with the unit. It goes from their screens too, and the number stays.</summary>
    [Fact]
    public async Task TheNameOfAnOwnerGoesFromTheScreens()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(2);
        var (owner, me) = (all[0], all[1]);
        await server.Server.NameAsync(owner.Player.Account, "Wolf 7");
        await LiveMatchTests.LendAsync(server, owner);
        await server.AloneAsync(me);
        await server.UntilAsync(() => me.Player.Room!.Borrowed.Length > 0, what: "the room says it");
        Assert.Equal((owner.Player.Tag, "Wolf 7"), me.Player.Room!.Borrowed.Select(one => (one.Tag, one.Name)).Single());

        await ExecuteAsync(server.Server.Database, "DELETE FROM player_names WHERE player_id = @owner", ("owner", owner.Id));
        await server.RunJobAsync();
        await server.UntilAsync(() => me.Player.Room!.Borrowed.Single().Name == "", what: "the name is gone");
        Assert.Equal(owner.Player.Tag, me.Player.Room!.Borrowed.Single().Tag);

        // Whoever comes back into the fight does not hear the old one either.
        await me.Player.HangUpAsync();
        var again = await me.Player.OtherPhone().ConnectAsync();
        await again.DoAsync(hub => hub.Join(again.Code("")));
        await server.UntilAsync(() => again.Fight is not null, what: "the fight");
        Assert.Equal("", again.Fight!.Borrowed.Single().Name);
    }

    private static async Task BlockAsync(RoomServer server, Seeking who, Seeking whom)
    {
        // They have met in a fight: from there everybody can block everybody.
        await ExecuteAsync(server.Server.Database, "INSERT INTO friend_met (player_id, other_id, met_at, paid) VALUES (@who, @whom, now(), true) ON CONFLICT DO NOTHING", ("who", who.Id), ("whom", whom.Id));
        using var phone = server.Server.Connect(who.Player.Account.Token);
        var friends = phone.Service<IFriendService>();
        var entry = (await friends.GetFriends()).Met.Single(met => met.Tag == whom.Player.Tag).Id;
        Assert.Equal(whom.Player.Tag, (await friends.Block(new() { RequestId = Guid.NewGuid(), EntryId = entry })).Tag);
    }
}
