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
    NpgsqlDataSource database, IServiceScopeFactory scopes, RoomKeeper keeper, IOptions<RoomSettings> settings, RoomClock clock, TimeProvider time, ILogger<RoomJob> log) : BackgroundService
{
    private const int Bite = 1000;

    /// <summary>What failed is tried again after a minute, then ever more rarely, and each time is one line in the log.</summary>
    private readonly Retries<(string Step, Due Due)> _failed = new(time);

    private DateTime _cleanedAt = DateTime.MinValue;

    /// <summary>Both at once, for the tests.</summary>
    public async Task RunOnceAsync(CancellationToken stop)
    {
        await SayAliveAsync(stop);
        await LookAfterAsync(stop);
    }

    private async Task LookAfterAsync(CancellationToken stop)
    {
        keeper.LookForIdlePhones();

        await using var scope = scopes.CreateAsyncScope();
        var (store, ender) = (scope.ServiceProvider.GetRequiredService<RoomStore>(), scope.ServiceProvider.GetRequiredService<RoomEnder>());
        await EndOldSessionsAsync(store, stop);
        // The server that ended a fight is at it by itself for the first moment.
        var silent = TimeSpan.FromSeconds(settings.Value.SilentSeconds);
        await ForAllAsync("end", after => store.SilentAsync(silent, after, stop), async due =>
        {
            var saved = await ender.EndAsync(FightReport.Cancelled(due.Fight), stop);
            log.LogWarning("Room fight {Fight} was left behind by its server. It is {Result} now", due.Fight, saved.Result);
            await ender.GiveBackAsync(due.Fight, due.Player, stop);
        });
        await ForAllAsync("energy", after => store.OwedEnergyAsync(silent, after, stop), due => ender.GiveBackAsync(due.Fight, due.Player, stop));
        await ForAllAsync("reward", after => store.OwedAsync(silent, after, stop), async due =>
        {
            if (await ender.PayAsync(due.Fight, due.Player, stop) is { } reward) keeper.Show(due.Player, reward);
        });

        if (DateTime.UtcNow - _cleanedAt < TimeSpan.FromHours(1)) return;
        _cleanedAt = DateTime.UtcNow;
        await CleanAsync(stop);
    }

    /// <summary>
    /// Saves how a fight ended, if it has no end yet. In no change of a player: the host could make that one fail, and all others would
    /// wait for their rewards. For <see cref="RoomEnder"/>.
    /// </summary>
    internal async Task EndAsync(FightReport report, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        if (await RoomStore.EndAsync(sql => new(sql, connection, transaction), report, cancel)) await transaction.CommitAsync(cancel);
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
        Task.WhenAll(AgainAndAgainAsync("The sign of life of", SayAliveAsync, stop), AgainAndAgainAsync("The look after", LookAfterAsync, stop));

    private async Task AgainAndAgainAsync(string what, Func<CancellationToken, Task> work, CancellationToken stop)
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
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "{What} the fights of raid rooms failed. Next try in {Pause}", what, pause);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <summary>All that is due, bite by bite. One that fails holds up nobody: the next bite begins after it.</summary>
    private async Task ForAllAsync(string step, Func<Due, Task<IReadOnlyList<Due>>> next, Func<Due, Task> work)
    {
        for (var after = default(Due); ;)
        {
            var bite = await next(after);
            foreach (var due in bite)
                if (!_failed.Waits((step, due))) await TryAsync(step, due, work);
            if (bite.Count < Due.Bite) return;
            after = bite[^1];
        }
    }

    private async Task TryAsync(string step, Due due, Func<Due, Task> work)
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
        catch (Exception e) when (e is not OperationCanceledException)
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

    private async Task SayAliveAsync(CancellationToken stop)
    {
        var open = keeper.OpenFights;
        if (open.Count == 0) return;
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
}
