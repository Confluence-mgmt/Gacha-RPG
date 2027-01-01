using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using MagicOnion;

namespace Game.Server.Expedition;

[AsksNobody("a player alone with their own units, and nothing here costs money", nameof(GetExpedition), nameof(SendHeroes), nameof(OpenChest))]
public sealed class ExpeditionService(ChangeHandler changes) : PlayerServiceBase<IExpeditionService>(changes), IExpeditionService
{
    public UnaryResult<ExpeditionInfo> GetExpedition() => throw new NotImplementedException();

    [Switch]
    public UnaryResult<ExpeditionInfo> SendHeroes(SendHeroesRequest request) => throw new NotImplementedException();

    [Switch]
    public UnaryResult<OpenChestReply> OpenChest(OpenChestRequest request) => throw new NotImplementedException();
}
