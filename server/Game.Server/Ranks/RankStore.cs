using Game.Server.Data;
using Game.Server.Hosting;
using Npgsql;

namespace Game.Server.Ranks;

/// <summary>The only SQL that writes rank_xp. The rank itself is written by Daily/, together with the energy.</summary>
internal static class RankStore
{
    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    public static async Task<RankState> LoadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT p.rank, coalesce(x.xp, 0) FROM players p LEFT JOIN rank_xp x ON x.player_id = p.id WHERE p.id = @me");
        await using var row = await read.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? new(row.GetInt32(0), row.GetInt64(1)) : throw RefusedException.NotLoggedIn();
    }

    public static async Task SaveAsync(Change change, long xp)
    {
        await using var save = change.Command("INSERT INTO rank_xp (player_id, xp) VALUES (@me, @xp) ON CONFLICT (player_id) DO UPDATE SET xp = excluded.xp");
        save.Parameters.AddWithValue("xp", xp);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }
}
