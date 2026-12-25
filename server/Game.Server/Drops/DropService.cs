using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using MagicOnion;
using Npgsql;

namespace Game.Server.Drops;

[AsksNobody("everybody may see what a stage can give, and it can only be won", nameof(GetStageDrops))]
public sealed class DropService(NpgsqlDataSource database, ChangeHandler changes, GameConfig config, DropBook book, IStageRelease release, TimeProvider clock)
    : PlayerServiceBase<IDropService>(changes), IDropService
{
    public async UnaryResult<StageDropsPage> GetStageDrops(GetStageDropsRequest request)
    {
        if (request.StageId is null) throw RefusedException.BadRequest();
        if (!config.Tables.StageTable.TryFindById(request.StageId, out var stage)) throw RefusedException.NotFound();
        // Refused like one that does not exist, so that nobody finds out by guessing what is coming.
        if (!(clock.GetUtcNow() >= release.OutFrom(config, stage))) throw RefusedException.NotFound();

        await using var read = database.CreateCommand(DropStore.ReadCounter);
        read.Parameters.AddWithValue("me", PlayerId);
        read.Parameters.AddWithValue("stage", stage.Id);
        var counter = await DropStore.CounterAsync(read, Cancel);
        return DropReplies.Page(config, stage, book.RulesOf(config, stage), book.TermsOf(config), counter ?? ClearCounter.None);
    }
}
