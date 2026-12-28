using Game.Contracts;
using Game.Server.Privacy;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Rooms;

/// <summary>The open room of a friend stands in the list of friends, and only for whoever could sit down in it.</summary>
[Collection(ServerTests.Name)]
public sealed class FriendRoomTests(PostgresFixture postgres)
{
    [Fact]
    public async Task ItIsSeen()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(4);
        var (ann, bob, cid, joe) = (players[0], players[1], players[2], players[3]);
        foreach (var friend in new[] { bob, cid }) await BefriendAsync(server, ann, friend);
        Assert.Null(await SeenAsync(server, bob, ann)); // she has none yet

        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats", RoomKind.Friends)));
        Assert.Equal(("st_rats", 1, 4), await SeenAsync(server, bob, ann) is { } seen ? (seen.Stage, seen.Players, seen.MostPlayers) : default);
        await bob.DoAsync(hub => hub.Join(Friend(bob, EntryAsync(server, bob, ann).Result.Id)));
        Assert.Equal(2, (await SeenAsync(server, cid, ann))!.Players);
        Assert.Null(await SeenAsync(server, bob, ann)); // he sits in it
        Assert.Null(await SeenAsync(server, ann, bob)); // a guest has no room of his own to show
        Assert.Empty((await FriendsAsync(server, joe)).Rooms); // a stranger has nobody in the list at all

        // Joe knows Bob, and not Ann: it is not Bob's room to let him into.
        await BefriendAsync(server, joe, bob);
        Assert.Null(await SeenAsync(server, joe, bob));

        // Somebody who sits there has blocked him, or he that one. Then there is no room, and nobody says why.
        foreach (var (who, whom) in new[] { (bob, cid), (cid, bob) })
        {
            await BlockAsync(server, who, whom);
            Assert.Null(await SeenAsync(server, cid, ann));
            await ExecuteAsync(server.Server.Database, "DELETE FROM friend_blocks");
            Assert.NotNull(await SeenAsync(server, cid, ann));
        }
        // Too young for others, on either side.
        foreach (var child in new[] { cid, bob })
        {
            await server.AgeAsync(child.Id, AgeBand.Child);
            Assert.Null(await SeenAsync(server, cid, ann));
            await server.AgeAsync(child.Id, AgeBand.Adult);
        }
        // He has not reached that fight.
        Tests.Battles.Knobs.Of(cid.Id).Closed = "st_rats";
        Assert.Null(await SeenAsync(server, cid, ann));
        Tests.Battles.Knobs.Of(cid.Id).Closed = "";
        Assert.NotNull(await SeenAsync(server, cid, ann));

        // While they fight nobody can come in.
        foreach (var player in new[] { ann, bob }) await player.ChooseAsync();
        await server.FightAsync(ann, bob);
        Assert.Null(await SeenAsync(server, cid, ann));
    }

    /// <summary>With a room for whoever has the code, or for the guild, friends are not meant.</summary>
    [Theory]
    [InlineData(RoomKind.Code)]
    [InlineData(RoomKind.Guild)]
    public async Task ARoomForOthersIsNotShown(RoomKind kind)
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        await BefriendAsync(server, players[0], players[1]);
        await server.GuildAsync(players[0]);
        await players[0].DoAsync(hub => hub.Create(players[0].NewRoom("r_rats", kind)));
        Assert.NotNull(server.Room(players[0]));
        Assert.Null(await SeenAsync(server, players[1], players[0]));
    }

    /// <summary>Full, closed to him, or closed for all.</summary>
    [Fact]
    public async Task OnlyWhileThereIsASeatForHim()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(5);
        var (ann, cid) = (players[0], players[4]);
        foreach (var friend in players[1..]) await BefriendAsync(server, ann, friend);
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats", RoomKind.Friends)));
        foreach (var guest in players[1..4])
        {
            Assert.NotNull(await SeenAsync(server, cid, ann));
            var entry = (await EntryAsync(server, guest, ann)).Id;
            await guest.DoAsync(hub => hub.Join(Friend(guest, entry)));
        }
        Assert.Null(await SeenAsync(server, cid, ann));
        await players[1].DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await cid.DoAsync(hub => hub.Join(Friend(cid, EntryAsync(server, cid, ann).Result.Id)));
        await server.UntilAsync(() => ann.Room!.Seats.Any(seat => seat.Tag == cid.Tag));
        await ann.DoAsync(hub => hub.Remove(new() { RequestId = Guid.NewGuid(), Seat = ann.Room!.Seats.Single(seat => seat.Tag == cid.Tag).Number }));
        Assert.Null(await SeenAsync(server, cid, ann)); // she asked him to go
        Assert.Null(await SeenAsync(server, players[1], ann) is { Players: 3 } ? null : "the one who left by himself still sees it");
        foreach (var one in players[2..4].Append(ann)) await one.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        Assert.Null(await SeenAsync(server, players[1], ann));
    }

    private static JoinRoomRequest Friend(RoomPlayer player, Guid entry)
    {
        var request = player.Code("");
        request.Friend = entry;
        return request;
    }

    private static async Task<GetFriendsReply> FriendsAsync(RoomServer server, RoomPlayer player)
    {
        using var phone = server.Server.Connect(player.Account.Token);
        return await phone.Service<IFriendService>().GetFriends();
    }

    private static async Task<FriendInfo> EntryAsync(RoomServer server, RoomPlayer player, RoomPlayer friend) => (await FriendsAsync(server, player)).Friends.Single(one => one.Tag == friend.Tag);

    private static async Task<FriendRoomInfo?> SeenAsync(RoomServer server, RoomPlayer player, RoomPlayer friend)
    {
        var all = await FriendsAsync(server, player);
        return all.Rooms.SingleOrDefault(room => room.Friend == all.Friends.Single(one => one.Tag == friend.Tag).Id);
    }

    private static Task BefriendAsync(RoomServer server, RoomPlayer one, RoomPlayer other) => ExecuteAsync(server.Server.Database,
        "INSERT INTO friendships (low, high, since) VALUES (least(@one, @other), greatest(@one, @other), now())", ("one", one.Id), ("other", other.Id));

    private static Task BlockAsync(RoomServer server, RoomPlayer who, RoomPlayer whom) =>
        ExecuteAsync(server.Server.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", who.Id), ("whom", whom.Id));
}
