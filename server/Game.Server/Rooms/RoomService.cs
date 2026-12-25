using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using MagicOnion;

namespace Game.Server.Rooms;

[AsksNobody("everybody may see how the own last fight ended and what came back", nameof(GetLastRoomFight))]
public sealed class RoomService(ChangeHandler changes, RoomStore store) : PlayerServiceBase<IRoomService>(changes), IRoomService
{
    public async UnaryResult<GetLastRoomFightReply> GetLastRoomFight() => new() { Last = await store.LastAsync(PlayerId, Cancel) };
}
