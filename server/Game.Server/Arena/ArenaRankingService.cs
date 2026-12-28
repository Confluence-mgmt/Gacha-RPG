using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using MagicOnion;

namespace Game.Server.Arena;

[AsksNobody("everybody may see who stands where. Whoever may not meet this player, or may have no name, stands there without one", nameof(GetArenaRanking))]
public sealed class ArenaRankingService(ChangeHandler changes, ArenaRankings rankings) : PlayerServiceBase<IArenaRankingService>(changes), IArenaRankingService
{
    public async UnaryResult<ArenaRanking> GetArenaRanking(GetArenaRankingRequest request) =>
        await rankings.ReadAsync(PlayerId, request ?? throw RefusedException.BadRequest(), Cancel);
}
