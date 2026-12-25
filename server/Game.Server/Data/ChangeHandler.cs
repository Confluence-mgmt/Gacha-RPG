using System.ComponentModel.DataAnnotations;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Game.Server.Hosting;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Data;

/// <summary>In the "Game" section of the settings, beside those of <see cref="ServerSettings"/>.</summary>
public sealed class ChangeSettings
{
    /// <summary>
    /// How far the clock of a server may be from the database's, ahead or behind (ruling R47). Further, and it changes nothing
    /// for any player. Ahead, it would open days, shops and banners too early and lock players out until then. Behind, it would
    /// open again what is over, and the hours between the two clocks would give energy twice.
    /// </summary>
    [Range(1, int.MaxValue)] public int MostSecondsApart { get; set; } = 60;
}

internal sealed class ChangeFeature : IFeature
{
    public void AddServices(IServiceCollection services) =>
        services.AddOptions<ChangeSettings>().BindConfiguration("Game").ValidateDataAnnotations().ValidateOnStart();
}

/// <summary>
/// The one way to change anything (law 5, must-hold 4). One transaction holds the player's lock, the change and the stored
/// answer, so either all of it happened or none of it. A repeat of a request id gets the first answer.
/// Until the lock is there and the request is known to be new, whoever hangs up ends the wait. From then on nobody but the
/// database can end the change: it runs to its end and its answer is stored. Else a player who sees something in the middle,
/// such as a gap in the ids, could undo a bad pull by hanging up. What hangs is ended by the limits in Database.cs.
/// Lock order and a recipe for new calls: server/README.md.
/// </summary>
public sealed class ChangeHandler(
    NpgsqlDataSource database, DatabasePlaces places, IOptions<ServerSettings> settings, IOptions<ChangeSettings> limits,
    TimeProvider clock, ILogger<ChangeHandler> log)
{
    private const int JobIdVersion = 8;

    private static readonly Key Mine = new();

    /// <param name="call">A fixed name, such as "Units.LevelUp". It is stored: never rename one that is live.</param>
    /// <param name="request">The object that came in, not a copy.</param>
    /// <param name="change">Does the work through the given context and returns the new state of what it changed.</param>
    /// <param name="cancel">Ends the wait for the player's lock, not a change that has begun.</param>
    public async Task<TAnswer> RunAsync<TRequest, TAnswer>(
        Guid playerId, string call, TRequest request, Func<Change, Task<TAnswer>> change, CancellationToken cancel)
        where TRequest : IChangeRequest
    {
        RefuseIdOfAJob(request.RequestId);
        using var place = await places.ForChangeAsync(playerId, cancel);
        return await RunCoreAsync(_ => Task.FromResult(playerId), call, request.RequestId, Wire.ReceivedHash(request), change, cancel);
    }

    /// <summary>
    /// How a background job gives a player something: once for each job, day and player, however many servers run it and
    /// however often. The request id is worked out from those three, so whoever comes second gets the first answer.
    /// Whoever knows the three can work the id out too. That is no use: it says that it is one of a job, and nobody else may use it.
    /// </summary>
    /// <param name="job">A fixed name, such as "Arena.SeasonReward". One change a day for each player and name.</param>
    /// <param name="day">What the reward is for, UTC. For a season its last day. Not "today" worked out anew by a late repeat.
    /// Refused when it is so long ago that the first answer may be forgotten.</param>
    /// <param name="change">Gets the change and the request to hand to PlayerWallet.</param>
    /// <param name="cancel">When the server stops. The reward that has begun is finished, the next one is not begun.</param>
    public async Task<TAnswer> RunForJobAsync<TAnswer>(
        string job, DateOnly day, Guid playerId, Func<Change, IChangeRequest, Task<TAnswer>> change, CancellationToken cancel)
    {
        var content = Encoding.UTF8.GetBytes($"{job}\n{day:yyyy-MM-dd}\n{playerId}");
        var request = new JobRequest(IdOfJob(content));
        using var place = await places.ForChangeAsync(playerId, cancel);
        return await RunCoreAsync(
            _ => Task.FromResult(playerId), "Job:" + job, request.RequestId, content, context =>
            {
                // Only here, where the clock is known to be right. A request is remembered for RequestDays, counted from when it
                // ran. One day less, because clocks differ.
                var age = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).DayNumber - day.DayNumber;
                return age < 0 || age >= Math.Max(1, settings.Value.RequestDays - 1)
                    ? throw new ArgumentOutOfRangeException(nameof(day), $"{job} for {day:yyyy-MM-dd}: a repeat would no longer be known, or the day has not come")
                    : change(context, request);
            }, cancel);
    }

    /// <summary>Whether it is the key that only this class can make.</summary>
    internal static bool Opens(object? key) => key is Key;

    /// <summary>For Login alone, which first has to find or make the player. Everybody else uses the one above.</summary>
    /// <param name="findPlayer">Runs first in the transaction. May take locks that come before the player's.</param>
    /// <param name="content">What a repeat must have in common with the first request. Only its hash is stored.</param>
    internal Task<TAnswer> RunForLoginAsync<TAnswer>(
        Func<Change, Task<Guid>> findPlayer, string call, Guid requestId, byte[] content,
        Func<Change, Task<TAnswer>> change, CancellationToken cancel)
    {
        RefuseIdOfAJob(requestId);
        return RunCoreAsync(findPlayer, call, requestId, content, change, cancel);
    }

    /// <summary>
    /// A UUID of version 8, "for vendor-specific use cases" (RFC 9562, 5.8): 122 bits of the hash, and the version and the variant in
    /// their places.
    /// </summary>
    private static Guid IdOfJob(byte[] content)
    {
        var id = SHA256.HashData(content).AsSpan(0, 16);
        id[6] = (byte)((id[6] & 0x0F) | (JobIdVersion << 4));
        id[8] = (byte)((id[8] & 0x3F) | 0x80);
        return new(id, bigEndian: true);
    }

    /// <summary>
    /// Only jobs have ids of version 8 (ruling R45). Else a phone could use up the id of a job beforehand, and the player, or the
    /// others who wait for that job, would not get what it brings. Apps make random ones, which are of version 4.
    /// </summary>
    private static void RefuseIdOfAJob(Guid requestId)
    {
        if (requestId.Version == JobIdVersion) throw RefusedException.BadRequest();
    }

    private async Task<TAnswer> RunCoreAsync<TAnswer>(
        Func<Change, Task<Guid>> findPlayer, string call, Guid requestId, byte[] content,
        Func<Change, Task<TAnswer>> change, CancellationToken cancel)
    {
        if (requestId == Guid.Empty) throw RefusedException.BadRequest();
        var fingerprint = SHA256.HashData([.. Encoding.UTF8.GetBytes(call), 0, .. content]);

        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel); // leaving without a commit undoes everything

        var playerId = await findPlayer(new Change(Mine, connection, transaction, Guid.Empty, cancel));
        // What the features get: a token that never ends, or one of them could undo the change after all.
        var context = new Change(Mine, connection, transaction, playerId, CancellationToken.None);

        // All changes of one player happen one after the other. "No key" lets others point at this player meanwhile.
        // The time is read outside, so after the wait: Postgres works out a list of columns before it waits for the row.
        DateTimeOffset now, databaseNow;
        await using (var takeLock = context.Command("SELECT clock_timestamp() FROM (SELECT FROM players WHERE id = @me FOR NO KEY UPDATE) AS me"))
        {
            if (await takeLock.ExecuteScalarAsync(cancel) is not DateTime read) throw RefusedException.NotLoggedIn();
            (now, databaseNow) = (clock.GetUtcNow(), read);
        }

        // A new statement after the wait for the lock, so it sees the answer of whoever had the lock before us.
        if (await FindFirstAnswer(context, requestId, fingerprint, cancel) is { } first)
            return MessagePackSerializer.Deserialize<TAnswer>(first, Wire.Options, CancellationToken.None);

        // One place for all: energy, banners, shops, seasons and login days would all go wrong with the clock (ruling R47).
        if ((now - databaseNow).Duration().TotalSeconds > limits.Value.MostSecondsApart)
        {
            log.LogCritical("The clock of this server is at {Now:O}, that of the database at {Database:O}. It changes nothing for any player until it is right", now, databaseNow);
            throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
        }

        // From here on nobody can hang up on it.
        var answer = await change(context);
        await context.EndAsync();

        await using (var remember = context.Command(
            """
            INSERT INTO requests (player_id, request_id, call, fingerprint, answer)
            VALUES (@me, @request, @call, @fingerprint, @answer)
            """))
        {
            remember.Parameters.AddWithValue("request", requestId);
            remember.Parameters.AddWithValue("call", call);
            remember.Parameters.AddWithValue("fingerprint", fingerprint);
            remember.Parameters.AddWithValue("answer", MessagePackSerializer.Serialize(answer, Wire.Options, CancellationToken.None));
            await remember.ExecuteNonQueryAsync(CancellationToken.None);
        }

        await transaction.CommitAsync(CancellationToken.None);
        return answer;
    }

    private static async Task<byte[]?> FindFirstAnswer(Change context, Guid requestId, byte[] fingerprint, CancellationToken cancel)
    {
        await using var find = context.Command(
            "SELECT fingerprint, answer FROM requests WHERE player_id = @me AND request_id = @request");
        find.Parameters.AddWithValue("request", requestId);
        await using var row = await find.ExecuteReaderAsync(cancel);
        if (!await row.ReadAsync(cancel)) return null;
        if (!row.GetFieldValue<byte[]>(0).AsSpan().SequenceEqual(fingerprint)) throw RefusedException.RequestIdReused();
        return row.GetFieldValue<byte[]>(1);
    }

    private sealed class Key;

    private sealed record JobRequest(Guid RequestId) : IChangeRequest;
}

/// <summary>What a change may use: the player whose lock is held, and commands inside the transaction. It cannot commit.</summary>
public sealed class Change
{
    private readonly NpgsqlConnection _connection;
    private readonly NpgsqlTransaction _transaction;
    private readonly Lock _gate = new();
    private ExceptionDispatchInfo? _failure;
    private TaskCompletionSource _allDone = new();
    private int _running;
    private bool _over;

    /// <param name="key">Only ChangeHandler has it: a change made elsewhere would have neither the player's lock nor a request id.</param>
    internal Change(object key, NpgsqlConnection connection, NpgsqlTransaction transaction, Guid playerId, CancellationToken cancel)
    {
        if (!ChangeHandler.Opens(key)) throw new InvalidOperationException("Only ChangeHandler makes a Change. A job uses RunForJobAsync");
        (_connection, _transaction, PlayerId, Cancel) = (connection, transaction, playerId, cancel);
    }

    public Guid PlayerId { get; }

    /// <summary>For every statement in the change. It never ends once the change has begun: use no other, such as that of the call.</summary>
    public CancellationToken Cancel { get; }

    /// <summary>A command in this transaction. @me is always the player. Values go in as parameters, never in the text.</summary>
    public NpgsqlCommand Command(string sql)
    {
        var command = new NpgsqlCommand(sql, _connection, _transaction);
        command.Parameters.AddWithValue("me", PlayerId);
        return command;
    }

    /// <summary>
    /// For work that a caller must neither forget to wait for nor go on without. If it fails, this change can never be
    /// committed, also when somebody catches the error.
    /// </summary>
    internal async Task<T> MustSucceedAsync<T>(Func<Task<T>> work)
    {
        lock (_gate)
        {
            if (_over) throw new InvalidOperationException("This change is over");
            if (_running++ == 0) _allDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        try
        {
            return await work();
        }
        catch (Exception e)
        {
            lock (_gate) _failure ??= ExceptionDispatchInfo.Capture(e);
            throw;
        }
        finally
        {
            lock (_gate)
                if (--_running == 0) _allDone.SetResult();
        }
    }

    /// <summary>The caller's part is done. Throws if anything in it failed or is still running.</summary>
    internal async Task EndAsync()
    {
        Task? left;
        lock (_gate) (_over, left) = (true, _running > 0 ? _allDone.Task : null);
        if (left is not null)
        {
            await left; // the connection must be free before the change can be undone
            throw new InvalidOperationException("The change ended while the wallet was still at work: a call of PlayerWallet is not awaited", _failure?.SourceException);
        }
        _failure?.Throw();
    }
}
