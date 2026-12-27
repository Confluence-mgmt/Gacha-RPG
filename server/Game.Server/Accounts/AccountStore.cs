using System.Buffers.Binary;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Accounts;

public sealed class AccountStore(NpgsqlDataSource database, ChangeHandler changes, DatabasePlaces places, IOptions<ServerSettings> settings)
{
    public async Task<LoginReply> LoginAsync(LoginRequest request, CancellationToken cancel)
    {
        if (!Secrets.IsUsable(request.DeviceSecret)) throw RefusedException.BadRequest();
        var secretHash = Secrets.Hash(request.DeviceSecret);
        var token = Secrets.SessionToken(request.DeviceSecret, request.RequestId);

        using var place = await places.ForLoginAsync(cancel);
        var reply = await changes.RunForLoginAsync(
            context => FindOrMakePlayer(context, secretHash), "Account.Login", request.RequestId, secretHash,
            context => StartSession(context, secretHash, Secrets.Hash(token)), cancel);

        reply.SessionToken = Secrets.ToText(token); // after the handler, so the stored answer does not hold it
        return reply;
    }

    /// <summary>Whose session this is, or null when it is unknown or over. The database's clock decides.</summary>
    public async Task<Guid?> FindSessionAsync(byte[] token, CancellationToken cancel)
    {
        using var place = await places.ForSessionLookupAsync(cancel);
        await using var find = database.CreateCommand(
            "SELECT player_id FROM logins WHERE session_hash = @hash AND session_expires_at > now()");
        find.Parameters.AddWithValue("hash", Secrets.Hash(token));
        return await find.ExecuteScalarAsync(cancel) as Guid?;
    }

    /// <summary>First logins with one new secret take turns, or both would make a player. There is no row to lock yet. Comes before the player's lock.</summary>
    internal static async Task TakeTurnAsync(Change context, byte[] secretHash)
    {
        await using var takeTurn = context.Command("SELECT pg_advisory_xact_lock(@key)");
        takeTurn.Parameters.AddWithValue("key", BinaryPrimitives.ReadInt64BigEndian(secretHash));
        await takeTurn.ExecuteNonQueryAsync(context.Cancel);
    }

    private static async Task<Guid> FindOrMakePlayer(Change context, byte[] secretHash)
    {
        await TakeTurnAsync(context, secretHash);

        await using (var find = context.Command("SELECT player_id FROM logins WHERE secret_hash = @secret"))
        {
            find.Parameters.AddWithValue("secret", secretHash);
            if (await find.ExecuteScalarAsync(context.Cancel) is Guid known) return known;
        }

        var playerId = Guid.CreateVersion7();
        await using var make = context.Command(
            """
            WITH player AS (INSERT INTO players (id) VALUES (@player) RETURNING id)
            INSERT INTO logins (player_id, secret_hash) SELECT id, @secret FROM player
            """);
        make.Parameters.AddWithValue("player", playerId);
        make.Parameters.AddWithValue("secret", secretHash);
        await make.ExecuteNonQueryAsync(context.Cancel);
        return playerId;
    }

    /// <summary>Under the player's lock. Refused when this secret does not open this account any more.</summary>
    internal async Task<LoginReply> StartSession(Change context, byte[] secretHash, byte[] tokenHash)
    {
        await using var start = context.Command(
            """
            UPDATE logins SET session_hash = @token, session_expires_at = now() + make_interval(hours => @hours)
            WHERE secret_hash = @secret AND player_id = @me RETURNING session_expires_at
            """);
        start.Parameters.AddWithValue("token", tokenHash);
        start.Parameters.AddWithValue("hours", settings.Value.SessionHours);
        start.Parameters.AddWithValue("secret", secretHash);
        var expires = (DateTime)(await start.ExecuteScalarAsync(context.Cancel) ?? throw RefusedException.NotLoggedIn());
        return new LoginReply
        {
            PlayerId = context.PlayerId,
            SessionExpiresAtMs = new DateTimeOffset(expires).ToUnixTimeMilliseconds(),
        };
    }
}
