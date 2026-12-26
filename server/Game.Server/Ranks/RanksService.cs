using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using MagicOnion;
using Npgsql;

namespace Game.Server.Ranks;

[AsksNobody("everybody may see their own rank", nameof(GetRank))]
public sealed class RanksService(NpgsqlDataSource database, ChangeHandler changes, RankBook book) : PlayerServiceBase<IRanksService>(changes), IRanksService
{
    public async UnaryResult<RankInfo> GetRank()
    {
        var me = PlayerId;
        var now = await RankStore.LoadAsync(sql =>
        {
            var command = database.CreateCommand(sql);
            command.Parameters.AddWithValue("me", me);
            return command;
        }, Cancel);
        return new() { Now = book.Show(now), LastRank = book.LastRank };
    }
}

internal static class RankShown
{
    public static RankProgress Show(this RankBook book, RankState state) => new() { Rank = state.Rank, Xp = state.Xp, Need = book.NeedOf(state.Rank) ?? 0 };
}
