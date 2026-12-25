using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Game.Server.Hosting;
using MessagePack;
using Npgsql;

namespace Game.Server.Data;

/// <summary>
/// The one way to change anything (law 5, must-hold 4). One transaction holds the player's lock, the change and the stored
/// answer, so either all of it happened or none of it. A repeat of a request id gets the first answer.
/// Lock order and a recipe for new calls: server/README.md.
/// </summary>
public sealed class ChangeHandler(NpgsqlDataSource database, DatabasePlaces places)
{
    /// <param name="call">A fixed name, such as "Units.LevelUp". It is stored: never rename one that is live.</param>
    /// <param name="request">The object that came in, not a copy.</param>
    /// <param name="change">Does the work through the given context and returns the new state of what it changed.</param>
    public async Task<TAnswer> RunAsync<TRequest, TAnswer>(
        Guid playerId, string call, TRequest request, Func<Change, Task<TAnswer>> change, CancellationToken cancel)
        where TRequest : IChangeRequest
    {
        using var place = await places.ForChangeAsync(playerId, cancel);
        return await RunAsync(_ => Task.FromResult(playerId), call, request.RequestId, Wire.ReceivedHash(request), change, cancel);
    }

    /// <summary>For Login alone, which first has to find or make the player. Everybody else uses the one above.</summary>
    /// <param name="findPlayer">Runs first in the transaction. May take locks that come before the player's.</param>
    /// <param name="content">What a repeat must have in common with the first request. Only its hash is stored.</param>
    internal async Task<TAnswer> RunAsync<TAnswer>(
        Func<Change, Task<Guid>> findPlayer, string call, Guid requestId, byte[] content,
        Func<Change, Task<TAnswer>> change, CancellationToken cancel)
    {
        if (requestId == Guid.Empty) throw RefusedException.BadRequest();
        var fingerprint = SHA256.HashData([.. Encoding.UTF8.GetBytes(call), 0, .. content]);

        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel); // leaving without a commit undoes everything

        var playerId = await findPlayer(new Change(connection, transaction, Guid.Empty, cancel));
        var context = new Change(connection, transaction, playerId, cancel);

        // All changes of one player happen one after the other. "No key" lets others point at this player meanwhile.
        await using (var takeLock = context.Command("SELECT 1 FROM players WHERE id = @me FOR NO KEY UPDATE"))
            if (await takeLock.ExecuteScalarAsync(cancel) is null) throw RefusedException.NotLoggedIn();

        // A new statement after the wait for the lock, so it sees the answer of whoever had the lock before us.
        if (await FindFirstAnswer(context, requestId, fingerprint) is { } first)
            return MessagePackSerializer.Deserialize<TAnswer>(first, Wire.Options, cancel);

        var answer = await change(context);
        context.ThrowIfFailed();

        await using (var remember = context.Command(
            """
            INSERT INTO requests (player_id, request_id, call, fingerprint, answer)
            VALUES (@me, @request, @call, @fingerprint, @answer)
            """))
        {
            remember.Parameters.AddWithValue("request", requestId);
            remember.Parameters.AddWithValue("call", call);
            remember.Parameters.AddWithValue("fingerprint", fingerprint);
            remember.Parameters.AddWithValue("answer", MessagePackSerializer.Serialize(answer, Wire.Options, cancel));
            await remember.ExecuteNonQueryAsync(cancel);
        }

        // Not cancellable: from here on it is the database's word that counts.
        await transaction.CommitAsync(CancellationToken.None);
        return answer;
    }

    private static async Task<byte[]?> FindFirstAnswer(Change context, Guid requestId, byte[] fingerprint)
    {
        await using var find = context.Command(
            "SELECT fingerprint, answer FROM requests WHERE player_id = @me AND request_id = @request");
        find.Parameters.AddWithValue("request", requestId);
        await using var row = await find.ExecuteReaderAsync(context.Cancel);
        if (!await row.ReadAsync(context.Cancel)) return null;
        if (!row.GetFieldValue<byte[]>(0).AsSpan().SequenceEqual(fingerprint)) throw RefusedException.RequestIdReused();
        return row.GetFieldValue<byte[]>(1);
    }
}

/// <summary>What a change may use: the player whose lock is held, and commands inside the transaction. It cannot commit.</summary>
public sealed class Change
{
    private readonly NpgsqlConnection _connection;
    private readonly NpgsqlTransaction _transaction;
    private ExceptionDispatchInfo? _failure;

    internal Change(NpgsqlConnection connection, NpgsqlTransaction transaction, Guid playerId, CancellationToken cancel) =>
        (_connection, _transaction, PlayerId, Cancel) = (connection, transaction, playerId, cancel);

    public Guid PlayerId { get; }

    public CancellationToken Cancel { get; }

    /// <summary>A command in this transaction. @me is always the player. Values go in as parameters, never in the text.</summary>
    public NpgsqlCommand Command(string sql)
    {
        var command = new NpgsqlCommand(sql, _connection, _transaction);
        command.Parameters.AddWithValue("me", PlayerId);
        return command;
    }

    /// <summary>From here on this change can never be committed, also when somebody catches the error. The first one counts.</summary>
    internal void Fail(Exception why) => _failure ??= ExceptionDispatchInfo.Capture(why);

    internal void ThrowIfFailed() => _failure?.Throw();
}
