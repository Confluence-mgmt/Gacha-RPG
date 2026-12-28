using Game.Contracts;
using Game.Server.Social;

namespace Game.Server.Rooms;

/// <summary>The open rooms of friends on this server, for the list of friends.</summary>
internal sealed class RoomsOfFriends(RoomKeeper keeper, IServiceScopeFactory scopes) : IFriendRooms
{
    public async Task<IReadOnlyDictionary<Guid, FriendRoomInfo>> OpenAsync(Guid viewer, IReadOnlyCollection<Guid> friends, CancellationToken cancel)
    {
        var open = keeper.RoomsOf(friends, viewer);
        if (open.Count == 0) return new Dictionary<Guid, FriendRoomInfo>();
        await using var scope = scopes.CreateAsyncScope();
        var door = scope.ServiceProvider.GetRequiredService<RoomDoor>();
        return (await door.SeenByFriendAsync(viewer, open, cancel)).ToDictionary(room => room.Host, room => new FriendRoomInfo
        {
            Stage = door.StageOf(room.Raid)!.Id,
            Players = room.People.Count,
            MostPlayers = keeper.MostPlayers,
        });
    }
}
