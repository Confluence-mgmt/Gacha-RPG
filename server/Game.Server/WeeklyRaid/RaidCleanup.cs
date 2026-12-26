using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Rooms;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.WeeklyRaid;

/// <summary>
/// Deletes entries of fights as old as Rooms:KeepDays, once an hour, in small bites: those of the rooms go then too. What a room still
/// owes somebody stays, because only the entry says for which week it counts. Weeks and frames stay for as long as the account.
/// </summary>
[WritingJob("Removes old rows that nobody asks for any more. Doing it twice changes nothing.")]
public sealed class RaidCleanup(NpgsqlDataSource database, IOptions<RoomSettings> settings, ILogger<RaidCleanup> log) : BackgroundService
{
    private const int Bite = 2000;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var hourly = new PeriodicTimer(TimeSpan.FromHours(1));
        try
        {
            while (await hourly.WaitForNextTickAsync(stop))
            {
                try
                {
                    log.LogInformation("Deleted {Count} old entries of the Weekly Raid", await RunOnceAsync(stop));
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Deleting old entries of the Weekly Raid failed. Next try in an hour");
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        int total = 0, count;
        do total += count = await DeleteBiteAsync(cancel);
        while (count == Bite);
        return total;
    }

    private async Task<int> DeleteBiteAsync(CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var delete = new NpgsqlCommand(
            """
            DELETE FROM weekly_raid_fights WHERE (fight_id, player_id) IN (
                SELECT fight_id, player_id FROM weekly_raid_fights e WHERE begun_at < now() - make_interval(days => @days)
                    AND NOT EXISTS (SELECT FROM room_fighters r WHERE r.fight_id = e.fight_id AND r.player_id = e.player_id AND r.state IN ('fighting', 'owed'))
                ORDER BY begun_at LIMIT @bite FOR UPDATE OF e SKIP LOCKED)
            """, connection, transaction); // never waits for somebody who is being paid or deleted
        delete.Parameters.AddWithValue("days", settings.Value.KeepDays);
        delete.Parameters.AddWithValue("bite", Bite);
        var count = await delete.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
        return count;
    }
}
