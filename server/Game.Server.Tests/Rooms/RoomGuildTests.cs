using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Rooms;

/// <summary>Rooms for the members of a guild: who sees them, who gets in, and what a win gives the guild.</summary>
[Collection(ServerTests.Name)]
public sealed class RoomGuildTests(PostgresFixture postgres)
{
    [Fact]
    public async Task MembersSeeAndEnterTheRoomsOfTheirGuild()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(5);
        var (ann, bob, cid, eve, joe) = (players[0], players[1], players[2], players[3], players[4]);
        await server.GuildAsync(ann, bob, cid);
        await server.GuildAsync(eve);
        Assert.Equal(RoomsErrorCodes.KindClosed, await joe.AskAsync(hub => hub.Create(joe.NewRoom("r_rats", RoomKind.Guild)))); // in no guild
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats", RoomKind.Guild)));
        await server.UntilAsync(() => ann.Room is not null);
        var code = ann.Room!.Code;

        var seen = Assert.Single(await server.GuildRoomsAsync(bob));
        Assert.Equal((code, "st_rats", 1, 4), (seen.Code, seen.Stage, seen.Players, seen.MostPlayers));
        Assert.Equal((0, 0), ((await server.GuildRoomsAsync(eve)).Length, (await server.GuildRoomsAsync(ann)).Length)); // her own she knows
        foreach (var stranger in new[] { eve, joe }) Assert.Equal(RoomsErrorCodes.NoRoom, await stranger.AskAsync(hub => hub.Join(stranger.Code(code))));

        // Whoever has blocked her sees no room, and so does whoever she has blocked. Cid sees it, until such a one sits in it.
        await BlockAsync(server, bob, ann);
        Assert.Equal((0, 1), ((await server.GuildRoomsAsync(bob)).Length, (await server.GuildRoomsAsync(cid)).Length));
        Assert.Equal(RoomsErrorCodes.NoRoom, await bob.AskAsync(hub => hub.Join(bob.Code(code))));
        await ExecuteAsync(server.Server.Database, "DELETE FROM friend_blocks");
        await bob.DoAsync(hub => hub.Join(bob.Code(code)));
        await BlockAsync(server, bob, cid);
        Assert.Empty(await server.GuildRoomsAsync(cid));
        await ExecuteAsync(server.Server.Database, "DELETE FROM friend_blocks");
        Assert.Equal(2, Assert.Single(await server.GuildRoomsAsync(cid)).Players);

        // Not for somebody too young for it, and not while it is played.
        await server.AgeAsync(cid.Id, AgeBand.Child);
        Assert.Empty(await server.GuildRoomsAsync(cid));
        await server.AgeAsync(cid.Id, AgeBand.Adult);
        foreach (var player in new[] { ann, bob }) await player.ChooseAsync();
        await server.FightAsync(ann, bob);
        Assert.Empty(await server.GuildRoomsAsync(cid));
    }

    /// <summary>The host was thrown out of the guild while the room was open.</summary>
    [Fact]
    public async Task ARoomOfSomebodyWhoIsNoMemberAnyMoreIsNotOfTheGuild()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.GuildAsync(bob, ann);
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats", RoomKind.Guild)));
        await server.UntilAsync(() => ann.Room is not null);
        using (var phone = server.Server.Connect(bob.Account.Token))
        {
            var guilds = phone.Service<IGuildService>();
            var entry = (await guilds.GetGuild()).Guild!.Members.Single(member => member.Tag == ann.Tag).Id;
            await guilds.RemoveMember(new() { RequestId = Guid.NewGuid(), EntryId = entry });
        }
        Assert.Empty(await server.GuildRoomsAsync(bob));
        Assert.Equal(RoomsErrorCodes.NoRoom, await bob.AskAsync(hub => hub.Join(bob.Code(ann.Room!.Code))));
    }

    /// <summary>13.6: a raid won by members moves the goal of the guild on, once for each who did something in it.</summary>
    [Fact]
    public async Task AWinCountsForTheGuildOfWhoeverDidSomething()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        var (ann, bob, cid) = (players[0], players[1], players[2]);
        await server.GuildAsync(ann, bob);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        await server.PassAsync(200);
        await bob.TapAsync();
        await cid.TapAsync();
        await server.ToTheEndAsync(players);
        Assert.Equal((false, true, null), (await WonAsync(ann), await WonAsync(bob), await WonAsync(cid)));

        async Task<bool?> WonAsync(RoomPlayer player) =>
            await ScalarAsync<string>(server.Server.Database, "SELECT coalesce((SELECT (won_at IS NOT NULL)::text FROM guild_wins WHERE player_id = @me), '')", ("me", player.Id)) is { Length: > 0 } won ? won == "true" : null;
    }

    /// <summary>The page of a guild asks from inside a call. Without one nobody knows who looks, so nothing is shown.</summary>
    [Fact]
    public async Task WithoutAPlayerThereIsNoList()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var rooms = ActivatorUtilities.CreateInstance<RoomsOfGuild>(server.Server.Services, new HttpContextAccessor { HttpContext = null });
        Assert.Empty(await rooms.OpenAsync(Guid.NewGuid(), default));
    }

    private static Task BlockAsync(RoomServer server, RoomPlayer who, RoomPlayer whom) =>
        ExecuteAsync(server.Server.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", who.Id), ("whom", whom.Id));
}
