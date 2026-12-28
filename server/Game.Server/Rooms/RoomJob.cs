using Game.Contracts;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Social;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Rooms;

/// <summary>
/// Says every few seconds that the fights of this server are alive, and finishes what a server has left behind that is gone:
/// its fights are cancelled and the energy goes back, and whoever is owed a reward gets it. Every server does that, and each thing
/// happens once: <see cref="RoomEnder"/>.
/// </summary>
[WritingJob("Marks the fights of this server as alive, saves how a fight ended, which works once, and removes old ones that are settled. It gives nobody anything.")]
public sealed class RoomJob(
    NpgsqlDataSource database, IServiceScopeFactory scopes, RoomKeeper keeper, IOptions<RoomSettings> settings, RoomClock clock, TimeProvider time, IEnumerable<IRoomEnds> others, ILogger<RoomJob> log) : BackgroundService
{
    private const int Bite = 1000;

    /// <summary>What failed is tried again after a minute, then ever more rarely, and each time is one line in the log.</summary>
    private readonly Retries<(string Step, Due Due)> _failed = new(time);

    private DateTime _cleanedAt = DateTime.MinValue;

    /// <summary>Between which moments the signs of life of this server got through without a gap. Null: the last one did not.</summary>
    private volatile Well? _well;

    private TimeSpan Silent => TimeSpan.FromSeconds(settings.Value.SilentSeconds);

    /// <summary>
    /// After an outage of the database the fights of all servers look left behind, and only those that are back can say so. So this one
    /// judges the others only when it was well itself for as long as a server may be silent: by then every living one has spoken.
    /// </summary>
    private bool MayJudge => _well is { } well && clock.Now() - well.Since >= Silent.TotalMilliseconds && clock.Now() - well.Until <= LongestGapMs;

    private long LongestGapMs => 2_000L * settings.Value.JobSeconds;

    /// <summary>Both at once, as if this server had been well for long. For the tests.</summary>
    public async Task RunOnceAsync(CancellationToken stop)
    {
        await SayAliveAsync(stop);
        await LookAfterAsync(() => true, stop);
    }

    private async Task LookAfterAsync(Func<bool> mayJudge, CancellationToken stop)
    {
        keeper.LookForIdlePhones();

        await using var scope = scopes.CreateAsyncScope();
        var (store, ender) = (scope.ServiceProvider.GetRequiredService<RoomStore>(), scope.ServiceProvider.GetRequiredService<RoomEnder>());
        await EndOldSessionsAsync(store, stop);
        try
        {
            await keeper.NamesAsync(people => scope.ServiceProvider.GetRequiredService<RoomDoor>().NamesAsync(people, stop));
        }
        catch (Exception e) when (!stop.IsCancellationRequested)
        {
            log.LogError(e, "The names in the rooms could not be read. They stay as they are until the next round, and what is owed goes on");
        }
        // The server that ended a fight is at it by itself for the first moment.
        var silent = Silent;
        if (mayJudge()) await ForAllAsync("end", after => store.SilentAsync(silent, after, stop), async due =>
        {
            // Never one of its own, however old its row looks: whoever plays it knows best that it lives.
            if (!mayJudge() || keeper.Plays(due.Fight)) return;
            await EndAsync(FightReport.Cancelled(due.Fight), silent, stop);
            if (await store.FindAsync(due.Fight, stop) is not { Result: not null } saved) return; // its server has just spoken again
            log.LogWarning("Room fight {Fight} was left behind by its server. It is {Result} now", due.Fight, saved.Result);
            await ender.GiveBackAsync(due.Fight, due.Player, stop);
        }, stop);
        await ForAllAsync("energy", after => store.OwedEnergyAsync(silent, after, stop), due => ender.GiveBackAsync(due.Fight, due.Player, stop), stop);
        await ForAllAsync("reward", after => store.OwedAsync(silent, after, stop), async due =>
        {
            if (await ender.PayAsync(due.Fight, due.Player, stop) is { } reward) keeper.Show(due.Player, reward);
        }, stop);

        if (DateTime.UtcNow - _cleanedAt < TimeSpan.FromHours(1)) return;
        _cleanedAt = DateTime.UtcNow;
        await CleanAsync(stop);
    }

    /// <summary>
    /// Saves how a fight ended, if it has no end yet. In no change of a player: the host could make that one fail, and all others would
    /// wait for their rewards. For <see cref="RoomEnder"/>.
    /// </summary>
    /// <param name="silent">Only when its server has not said for so long that it is alive. Null: whoever asks has played it.</param>
    internal async Task EndAsync(FightReport report, TimeSpan? silent, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        if (!await RoomStore.EndAsync(Command, report, silent, cancel)) return;
        if (report.Result != RoomEnds.Cancelled)
            foreach (var other in others) await TellAsync(other);
        await transaction.CommitAsync(cancel);

        NpgsqlCommand Command(string sql) => new(sql, connection, transaction);

        async Task TellAsync(IRoomEnds other)
        {
            const string Before = "before_others";
            await transaction.SaveAsync(Before, cancel);
            try
            {
                await other.EndedAsync(Command, report.Fight, cancel);
            }
            catch (PostgresException e) when (connection.State == System.Data.ConnectionState.Open)
            {
                await transaction.RollbackAsync(Before, cancel); // without the connection it throws, and the whole end is tried again
                log.LogError(e, "The end of room fight {Fight} is saved without {What}", report.Fight, other.What);
            }
        }
    }

    /// <summary>Fights that nobody asks about any more. What is still owed stays, however old.</summary>
    public async Task CleanAsync(CancellationToken stop)
    {
        while (await DeleteOldAsync(stop) == Bite) log.LogInformation("Deleted {Count} old room fights", Bite);
    }

    /// <summary>
    /// The sign of life has a round of its own. After an outage so much can be owed that the other one takes minutes, and another
    /// server would cancel the live fights of this one meanwhile.
    /// </summary>
    protected override Task ExecuteAsync(CancellationToken stop) =>
        Task.WhenAll(AgainAndAgainAsync("The sign of life of", SayAliveAsync, stop), AgainAndAgainAsync("The look after", end => LookAfterAsync(() => MayJudge, end), stop));

    internal async Task AgainAndAgainAsync(string what, Func<CancellationToken, Task> work, CancellationToken stop)
    {
        var pause = TimeSpan.FromSeconds(settings.Value.JobSeconds);
        try
        {
            while (true)
            {
                await clock.Wait(pause, stop);
                try
                {
                    await work(stop);
                }
                catch (Exception e) when (!stop.IsCancellationRequested) // also a time limit of something inside, which looks like a stop
                {
                    log.LogError(e, "{What} the fights of raid rooms failed. Next try in {Pause}", what, pause);
                }
            }
        }
        catch (Exception) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <summary>All that is due, bite by bite. One that fails holds up nobody: the next bite begins after it.</summary>
    private async Task ForAllAsync(string step, Func<Due, Task<IReadOnlyList<Due>>> next, Func<Due, Task> work, CancellationToken stop)
    {
        for (var after = default(Due); ;)
        {
            var bite = await next(after);
            foreach (var due in bite)
                if (!_failed.Waits((step, due))) await TryAsync(step, due, work, stop);
            if (bite.Count < Due.Bite) return;
            after = bite[^1];
        }
    }

    private async Task TryAsync(string step, Due due, Func<Due, Task> work, CancellationToken stop)
    {
        try
        {
            await work(due);
            _failed.Worked((step, due));
        }
        catch (Exception e) when (Faults.IsPassing(e))
        {
            log.LogWarning(e, "The {Step} of room fight {Fight} for player {Player} comes with the next look: the database is busy or away", step, due.Fight, due.Player);
        }
        catch (Exception e) when (!stop.IsCancellationRequested)
        {
            var level = e is ConfigGoneException ? LogLevel.Critical : LogLevel.Error; // nobody can say any more what it gives
            log.Log(level, e, "The {Step} of room fight {Fight} for player {Player} failed and is still owed. Next try at {Next:u}", step, due.Fight, due.Player, _failed.Failed((step, due)));
        }
    }

    /// <summary>A session ends with the next login and after some hours, for a live connection as for a call. One question for all of them.</summary>
    private async Task EndOldSessionsAsync(RoomStore store, CancellationToken stop)
    {
        var phones = keeper.Phones.Where(phone => phone.Session.Count > 0).ToArray();
        if (phones.Length == 0) return;
        var live = await store.LiveSessionsAsync([.. phones.Select(phone => phone.Session.ToArray())], stop);
        foreach (var phone in phones)
            if (!live.Contains(Convert.ToHexString([.. phone.Session]))) phone.Close(ErrorCodes.NotLoggedIn);
    }

    /// <summary>Also without a fight: it is how this server knows that signs of life get through.</summary>
    private async Task SayAliveAsync(CancellationToken stop)
    {
        var before = _well; // it counts until this one is through: the other round looks at the same moment
        try
        {
            await MarkOpenFightsAsync(stop);
        }
        catch
        {
            _well = null;
            throw;
        }
        var now = clock.Now();
        var goesOn = before is not null && now - before.Until <= LongestGapMs;
        if (before is not null && !goesOn)
            log.LogWarning("The last sign of life of this server was {Gap} ms ago. It judges the fights of others only after {Silent} without such a gap", now - before.Until, Silent);
        _well = new(goesOn ? before!.Since : now, now);
    }

    private async Task MarkOpenFightsAsync(CancellationToken stop)
    {
        var open = keeper.OpenFights;
        await using var connection = await database.OpenConnectionAsync(stop);
        await using var transaction = await connection.BeginWriteAsync(stop);
        await using var say = new NpgsqlCommand("UPDATE room_fights SET alive_at = clock_timestamp() WHERE id = ANY(@open) AND ended_at IS NULL", connection, transaction);
        say.Parameters.AddWithValue("open", open.ToArray());
        await say.ExecuteNonQueryAsync(stop);
        await transaction.CommitAsync(stop);
    }

    private async Task<int> DeleteOldAsync(CancellationToken stop)
    {
        await using var connection = await database.OpenConnectionAsync(stop);
        await using var transaction = await connection.BeginWriteAsync(stop);
        await using var delete = new NpgsqlCommand(
            """
            DELETE FROM room_fights WHERE id IN (
                SELECT id FROM room_fights f WHERE ended_at < now() - make_interval(days => @days)
                    AND NOT EXISTS (SELECT FROM room_fighters WHERE fight_id = f.id AND state = 'owed')
                    AND (result = 'won' OR energy_back IS NOT NULL OR NOT EXISTS (SELECT FROM logins WHERE player_id = f.payer_id)) ORDER BY ended_at LIMIT @bite)
            """, connection, transaction);
        delete.Parameters.AddWithValue("days", settings.Value.KeepDays);
        delete.Parameters.AddWithValue("bite", Bite);
        var count = await delete.ExecuteNonQueryAsync(stop);
        await transaction.CommitAsync(stop);
        return count;
    }

    private sealed record Well(long Since, long Until);
}
