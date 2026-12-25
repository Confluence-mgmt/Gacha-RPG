using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using MagicOnion;
using Npgsql;

namespace Game.Server.Drops;

public sealed class DropService(NpgsqlDataSource database, ChangeHandler changes, GameConfig config, DropBook book)
    : PlayerServiceBase<IDropService>(changes), IDropService
{
    public async UnaryResult<StageDropsPage> GetStageDrops(GetStageDropsRequest request)
    {
        if (request.StageId is null) throw RefusedException.BadRequest();
        if (!config.Tables.StageTable.TryFindById(request.StageId, out var stage)) throw RefusedException.NotFound();

        await using var read = database.CreateCommand(DropStore.ReadCounter);
        read.Parameters.AddWithValue("me", PlayerId);
        read.Parameters.AddWithValue("stage", stage.Id);
        var counter = await DropStore.CounterAsync(read, Cancel);
        // Refused like one that does not exist, so that nobody finds out by guessing what is coming. Who has won there knows it.
        if (counter is null && !book.IsOut(config, stage)) throw RefusedException.NotFound();
        return DropReplies.Page(stage.Id, book.RulesOf(config, stage), counter ?? ClearCounter.None);
    }
}
