using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using MagicOnion;

namespace Game.Server.Rooms;

internal sealed class RoomService(ChangeHandler changes, RoomStore store) : PlayerServiceBase<IRoomService>(changes), IRoomService
{
    public async UnaryResult<GetLastRoomFightReply> GetLastRoomFight() => new() { Last = await store.LastAsync(PlayerId, Cancel) };
}
