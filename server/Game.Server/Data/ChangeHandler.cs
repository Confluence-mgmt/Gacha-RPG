using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Runtime.CompilerServices;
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
    /// Never less than a change may take: the answer with the time of the database can be that late.
    /// </summary>
    [Range(LongestChange + 10, int.MaxValue)] public int MostSecondsApart { get; set; } = 60;

    /// <summary>
    /// How long a whole change may take, from asking for a connection to the commit. Then it is undone, whoever still waits
    /// for it. Longer than any limit for a single statement in Database.cs, so that those speak first.
    /// </summary>
    [Range(1, LongestChange)] public int MostChangeSeconds { get; set; } = 20;

    /// <summary>
    /// A server that stops gives what runs 30 seconds (.NET's ShutdownTimeout). A change ends within that, also one whose code
    /// ignores its token: that takes up to 9 seconds more, see <see cref="ChangeHandler"/>.
    /// </summary>
    private const int LongestChange = 20;
}

internal sealed class ChangeFeature : IFeature
{
    public void AddServices(IServiceCollection services) =>
        services.AddSingleton<WrongClock>().AddOptions<ChangeSettings>().BindConfiguration("Game").ValidateDataAnnotations().ValidateOnStart();
}

/// <summary>
/// The one way to change anything (law 5, must-hold 4). One transaction holds the player's lock, the change and the stored
/// answer, so either all of it happened or none of it. A repeat of a request id gets the first answer.
/// Until the lock is there and the request is known to be new, whoever hangs up ends the wait. From then on nobody outside
/// can end the change: it runs to its end and its answer is stored. Else a player who sees something in the middle, such as
/// a gap in the ids, could undo a bad pull by hanging up. What hangs is ended by the limits in Database.cs and by the
/// deadline of the server, which no call can move.
/// Lock order and a recipe for new calls: server/README.md.
/// </summary>
public sealed class ChangeHandler(
    NpgsqlDataSource database, DatabasePlaces places, IOptions<ServerSettings> settings, IOptions<ChangeSettings> limits,
    WrongClock wrongClock, TimeProvider clock, ILogger<ChangeHandler> log)
{
    /// <summary>For code that heeds its token: Npgsql asks the database to stop and waits 2 seconds for that (Cancellation Timeout).</summary>
    private static readonly TimeSpan TimeToStop = TimeSpan.FromSeconds(4);

    /// <summary>For code that does not: to take its connection away. That goes on afterwards, but nobody waits longer for it.</summary>
    private static readonly TimeSpan TimeToTakeAway = TimeSpan.FromSeconds(5);

    private const int JobIdVersion = 8;

    private static readonly Key Mine = new();

    private TimeSpan Most => TimeSpan.FromSeconds(limits.Value.MostChangeSeconds);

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
    /// For the few things that are about two players. Both locks come in one statement, in the order of the ids, so two changes that cross
    /// never wait for each other in a circle. The request and its answer belong to the player who asks.
    /// </summary>
    /// <param name="findOther">Runs before the locks, with @me: the player who asks. It may take locks that come before those of players. What
    /// it finds can be another one by the time the locks are there, so ask again in the change. Null, or the same player: there is no other.</param>
    /// <param name="change">Gets the change of the player who asks and that of the other one, both in the same transaction.</param>
    public async Task<TAnswer> RunWithOtherAsync<TRequest, TAnswer>(
        Guid playerId, string call, TRequest request, Func<Change, Task<Guid?>> findOther, Func<Change, Change?, Task<TAnswer>> change, CancellationToken cancel)
        where TRequest : IChangeRequest
    {
        RefuseIdOfAJob(request.RequestId);
        using var place = await places.ForChangeAsync(playerId, cancel);
        return await RunCoreAsync(
            playerId, async context => new(playerId, await findOther(context) is { } other && other != playerId ? other : null),
            call, request.RequestId, Wire.ReceivedHash(request), change, cancel);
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

    private Task<TAnswer> RunCoreAsync<TAnswer>(
        Func<Change, Task<Guid>> findPlayer, string call, Guid requestId, byte[] content, Func<Change, Task<TAnswer>> change, CancellationToken cancel) =>
        RunCoreAsync(Guid.Empty, async context => new(await findPlayer(context), null), call, requestId, content, (mine, _) => change(mine), cancel);

    /// <param name="asks">What @me is while the players are looked for. Empty: that is still to be found out.</param>
    private async Task<TAnswer> RunCoreAsync<TAnswer>(
        Guid asks, Func<Change, Task<Players>> findPlayers, string call, Guid requestId, byte[] content,
        Func<Change, Change?, Task<TAnswer>> change, CancellationToken cancel)
    {
        var (most, begun) = (Most, clock.GetTimestamp());
        using var deadline = new CancellationTokenSource(most, clock);
        using var giveUp = new CancellationTokenSource(most + TimeToStop, clock);
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancel, deadline.Token);
        var abandoned = new StrongBox<bool>();
        try
        {
            return await RunInTimeAsync(asks, findPlayers, call, requestId, content, change, waiting.Token, deadline.Token, giveUp.Token, abandoned);
        }
        catch (OperationCanceledException) when (deadline.IsCancellationRequested || clock.GetElapsedTime(begun) >= most)
        {
            log.LogError("{Call} was not done after {Seconds} seconds and is undone", call, limits.Value.MostChangeSeconds);
            throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
        }
    }

    /// <param name="cancel">Whoever waits for the answer hung up, or the deadline has passed.</param>
    /// <param name="deadline">Only the deadline.</param>
    /// <param name="giveUp">A little later: the code of the change did not stop at the deadline.</param>
    /// <param name="abandoned">True once we go on without that code. Then there is no commit any more.</param>
    private async Task<TAnswer> RunInTimeAsync<TAnswer>(
        Guid asks, Func<Change, Task<Players>> findPlayers, string call, Guid requestId, byte[] content,
        Func<Change, Change?, Task<TAnswer>> change, CancellationToken cancel, CancellationToken deadline, CancellationToken giveUp, StrongBox<bool> abandoned)
    {
        if (requestId == Guid.Empty) throw RefusedException.BadRequest();
        var fingerprint = SHA256.HashData([.. Encoding.UTF8.GetBytes(call), 0, .. content]);

        var connection = await database.OpenConnectionAsync(cancel);
        await using var leaveConnection = new Unless(abandoned, connection);
        var transaction = await connection.BeginWriteAsync(cancel);
        await using var leaveTransaction = new Unless(abandoned, transaction); // leaving without a commit undoes everything

        var (playerId, otherId) = await findPlayers(new Change(Mine, connection, transaction, asks, cancel));
        // What the features get: a token that only the server ends, or a phone could undo the change after all.
        var context = new Change(Mine, connection, transaction, playerId, deadline);
        var otherContext = otherId is { } other ? new Change(Mine, connection, transaction, other, deadline) : null;

        // All changes of one player happen one after the other. "No key" lets others point at this player meanwhile.
        // The time is read outside, so after the wait: Postgres works out a list of columns before it waits for the row.
        DateTimeOffset now, databaseNow;
        var asked = clock.GetTimestamp();
        await using (var takeLock = context.Command(otherId is null
            ? "SELECT clock_timestamp() FROM (SELECT FROM players WHERE id = @me FOR NO KEY UPDATE) AS me"
            : """
              SELECT clock_timestamp() FROM (
                  SELECT count(*) AS held FROM (SELECT FROM players WHERE id IN (@me, @other) ORDER BY id FOR NO KEY UPDATE) AS one) AS two
              WHERE held = 2
              """))
        {
            if (otherId is { } second) takeLock.Parameters.AddWithValue("other", second);
            if (await takeLock.ExecuteScalarAsync(cancel) is not DateTime read) throw RefusedException.NotLoggedIn();
            (now, databaseNow) = (clock.GetUtcNow(), read);
        }

        // A new statement after the wait for the lock, so it sees the answer of whoever had the lock before us.
        if (await FindFirstAnswer(context, requestId, fingerprint, cancel) is { } first)
            return MessagePackSerializer.Deserialize<TAnswer>(first, Wire.Options, CancellationToken.None);

        // One place for all: energy, banners, shops, seasons and login days would all go wrong with the clock (ruling R47).
        if ((now - databaseNow).Duration().TotalSeconds > limits.Value.MostSecondsApart)
        {
            // An answer that was on its way for so long says nothing about the clock. A busy server may see its deadline late.
            if (clock.GetElapsedTime(asked) >= Most) throw new OperationCanceledException();
            wrongClock.Refused(now, databaseNow);
            throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
        }

        var session = connection.ProcessID;
        // From here on nobody can hang up on it. On a thread of its own, or code that never lets go of it would hold us too.
        var work = Task.Run(async () =>
        {
            var done = await change(context, otherContext);
            await Task.WhenAll(context.EndAsync(), otherContext?.EndAsync() ?? Task.CompletedTask);
            return done;
        }, CancellationToken.None);
        TAnswer answer;
        try
        {
            answer = await work.WaitAsync(giveUp);
        }
        catch (OperationCanceledException) when (!work.IsCompleted)
        {
            abandoned.Value = true;
            log.LogCritical("The code of {Call} does not stop. Its connection is taken away. Whatever else it holds stays until it ends", call);
            await Task.WhenAny(TakeAwayAsync(connection, session, databaseNow, call), Task.Delay(TimeToTakeAway));
            throw;
        }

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
            await remember.ExecuteNonQueryAsync(deadline);
        }

        // Without the deadline: whoever stops waiting for a commit does not know whether it happened.
        await transaction.CommitAsync(CancellationToken.None);
        return answer;
    }

    /// <summary>
    /// Takes the connection from code that does not let go of it. Npgsql cannot close one while a statement runs, and the code may
    /// start one at any moment. So Postgres ends the session first: that undoes the change and frees the player, and whoever uses
    /// the connection next breaks it. If there is no way to Postgres now, it is tried again until there is one.
    /// </summary>
    private async Task TakeAwayAsync(NpgsqlConnection connection, int session, DateTimeOffset seen, string call)
    {
        for (var tries = 0; !Gone(); tries++)
        {
            try
            {
                await connection.EndSessionAsync(session, seen);
                break;
            }
            catch (Exception e)
            {
                if (tries == 0) log.LogError(e, "The session of {Call} could not be ended. It is tried again every second", call);
                await Task.Delay(TimeSpan.FromSeconds(1));
            }
        }
        try
        {
            // Once is enough. If a statement runs, it finds the session gone and breaks the connection.
            if (!connection.FullState.HasFlag(ConnectionState.Executing)) await connection.CloseAsync();
        }
        catch (Exception)
        {
            // It broke just now, or the code was quicker and breaks it.
        }

        bool Gone() => connection.FullState is ConnectionState.Broken or ConnectionState.Closed;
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

    /// <param name="Asks">Whose request it is.</param>
    private readonly record struct Players(Guid Asks, Guid? Other);

    private sealed class Key;

    /// <summary>What <see cref="TakeAwayAsync"/> closes must not be closed here too: that can hang while the code still uses it.</summary>
    private sealed class Unless(StrongBox<bool> abandoned, IAsyncDisposable what) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => abandoned.Value ? default : what.DisposeAsync();
    }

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

    /// <summary>
    /// For every statement in the change and whatever else may take long. Once the change has begun, it ends only at the
    /// deadline of the server: use no other, such as that of the call.
    /// </summary>
    public CancellationToken Cancel { get; }

    /// <summary>A command in this transaction. @me is always the player. Values go in as parameters, never in the text.</summary>
    public NpgsqlCommand Command(string sql)
    {
        Cancel.ThrowIfCancellationRequested(); // so code that forgets its token ends here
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
