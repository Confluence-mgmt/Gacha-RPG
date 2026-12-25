using System.Collections.Concurrent;
using Game.Server.Configs;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Rooms;

/// <summary>
/// Says every few seconds that the fights of this server are alive, and finishes what a server has left behind that is gone:
/// its fights are cancelled and the energy goes back, and whoever is owed a reward gets it. Every server does that, and each thing
/// happens once: <see cref="RoomEnder"/>.
/// </summary>
[WritingJob("Marks the fights of this server as alive, and removes old ones that are settled. Doing it twice changes nothing.")]
public sealed class RoomJob(NpgsqlDataSource database, IServiceScopeFactory scopes, RoomKeeper keeper, IOptions<RoomSettings> settings, ILogger<RoomJob> log) : BackgroundService
{
    private const int Bite = 1000;

    /// <summary>What went wrong again and again is said once, not every ten seconds.</summary>
    private readonly ConcurrentDictionary<(Guid, Guid), byte> _said = [];

    private DateTime _cleanedAt = DateTime.MinValue;

    public async Task RunOnceAsync(CancellationToken stop)
    {
        // First of all, and by itself: the others count on it.
        await SayAliveAsync(stop);
        keeper.LookForIdlePhones();

        await using var scope = scopes.CreateAsyncScope();
        var (store, ender) = (scope.ServiceProvider.GetRequiredService<RoomStore>(), scope.ServiceProvider.GetRequiredService<RoomEnder>());
        foreach (var (fight, payer) in await store.SilentAsync(TimeSpan.FromSeconds(settings.Value.SilentSeconds), stop))
            await TryAsync(fight, payer, async () =>
            {
                var saved = await ender.EndAsync(FightReport.Cancelled(fight, payer), stop);
                log.LogWarning("Room fight {Fight} was left behind by its server. It is {Result} now", fight, saved.Result);
            });
        // The server that ended the fight is at it by itself for the first moment.
        foreach (var (fight, player) in await store.OwedAsync(TimeSpan.FromSeconds(settings.Value.SilentSeconds), stop))
            await TryAsync(fight, player, async () =>
            {
                if (await ender.PayAsync(fight, player, stop) is { } reward) keeper.Show(player, reward);
            });

        if (DateTime.UtcNow - _cleanedAt < TimeSpan.FromHours(1)) return;
        _cleanedAt = DateTime.UtcNow;
        await CleanAsync(stop);
    }

    /// <summary>Fights that nobody asks about any more. What is still owed stays, however old.</summary>
    public async Task CleanAsync(CancellationToken stop)
    {
        while (await DeleteOldAsync(stop) == Bite) log.LogInformation("Deleted {Count} old room fights", Bite);
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.Value.JobSeconds));
        try
        {
            do
            {
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "The look after the fights of raid rooms failed. Next try in {Seconds} seconds", settings.Value.JobSeconds);
                }
            }
            while (await timer.WaitForNextTickAsync(stop));
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    private async Task TryAsync(Guid fight, Guid player, Func<Task> work)
    {
        try
        {
            await work();
            _said.TryRemove((fight, player), out _);
        }
        catch (ConfigGoneException e)
        {
            if (_said.TryAdd((fight, player), 0)) log.LogCritical(e, "Player {Player} is owed the reward of room fight {Fight}, and nobody can say any more what it is", player, fight);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            if (_said.TryAdd((fight, player), 0)) log.LogError(e, "Room fight {Fight} of player {Player} is not settled yet", fight, player);
        }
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
                    AND NOT EXISTS (SELECT FROM room_fighters WHERE fight_id = f.id AND state = 'owed') ORDER BY ended_at LIMIT @bite)
            """, connection, transaction);
        delete.Parameters.AddWithValue("days", settings.Value.KeepDays);
        delete.Parameters.AddWithValue("bite", Bite);
        var count = await delete.ExecuteNonQueryAsync(stop);
        await transaction.CommitAsync(stop);
        return count;
    }
}
