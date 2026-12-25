using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using MagicOnion;
using Npgsql;

namespace Game.Server.Players;

public sealed class PlayerService(NpgsqlDataSource database, ChangeHandler changes)
    : PlayerServiceBase<IPlayerService>(changes), IPlayerService
{
    public async UnaryResult<GetStateReply> GetState()
    {
        await using var read = database.CreateCommand("SELECT rank, now() FROM players WHERE id = @me");
        read.Parameters.AddWithValue("me", PlayerId);
        await using var row = await read.ExecuteReaderAsync(Cancel);
        if (!await row.ReadAsync(Cancel)) throw RefusedException.NotLoggedIn();
        return new GetStateReply
        {
            PlayerId = PlayerId,
            PlayerRank = row.GetInt32(0),
            ServerTimeMs = new DateTimeOffset(row.GetDateTime(1)).ToUnixTimeMilliseconds(),
        };
    }

    public async UnaryResult<GetConfigVersionReply> GetConfigVersion()
    {
        await using var read = database.CreateCommand(
            "SELECT version, encode(content_hash, 'hex') FROM config_versions ORDER BY version DESC LIMIT 1");
        await using var row = await read.ExecuteReaderAsync(Cancel);
        return await row.ReadAsync(Cancel)
            ? new GetConfigVersionReply { Version = row.GetInt32(0), ContentHash = row.GetString(1) }
            : new GetConfigVersionReply();
    }
}
