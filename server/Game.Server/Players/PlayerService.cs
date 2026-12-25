using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using MagicOnion;
using Npgsql;

namespace Game.Server.Players;

public sealed class PlayerService(NpgsqlDataSource database, ChangeHandler changes, ServerConfig config)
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

    /// <summary>The one that this server runs with. Another server may already have a newer one that this one does not know.</summary>
    public UnaryResult<GetConfigVersionReply> GetConfigVersion() =>
        UnaryResult.FromResult(config.Number == 0 ? new GetConfigVersionReply() : new() { Version = config.Number, ContentHash = config.LiveHash.ToString() });
}
