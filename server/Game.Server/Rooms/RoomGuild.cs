using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Social;

namespace Game.Server.Rooms;

/// <summary>
/// The open rooms of a guild on this server, for its page. The page does not say who looks, and a room with somebody who blocks that
/// player must not be in it. So the player comes from the call itself.
/// </summary>
internal sealed class RoomsOfGuild(RoomKeeper keeper, IServiceScopeFactory scopes, IHttpContextAccessor http) : IGuildRooms
{
    /// <summary>As many as fit on the screen.</summary>
    private const int Most = 10;

    public async Task<IReadOnlyList<GuildRoomInfo>> OpenAsync(Guid guild, CancellationToken cancel)
    {
        if (http.HttpContext?.User is not { } user || SessionAuthentication.PlayerIdOrNull(user) is not { } viewer) return [];
        var open = keeper.RoomsFor(guild, viewer);
        if (open.Count == 0) return [];
        await using var scope = scopes.CreateAsyncScope();
        var door = scope.ServiceProvider.GetRequiredService<RoomDoor>();
        return [.. (await door.SeenAsync(viewer, guild, open, cancel)).Take(Most).Select(room => new GuildRoomInfo
        {
            Code = room.Code,
            Stage = door.StageOf(room.Raid)?.Id ?? "",
            Players = room.People.Count,
            MostPlayers = keeper.MostPlayers,
        })];
    }
}
