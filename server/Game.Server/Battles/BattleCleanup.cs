using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Battles;

/// <summary>Deletes battles that ended more than KeepDays ago, once an hour, in small bites. No seed is lost with them: one is used for a day.</summary>
[WritingJob("Removes old rows that nobody asks for any more. Doing it twice changes nothing.")]
public sealed class BattleCleanup(NpgsqlDataSource database, IOptions<BattleSettings> settings, ILogger<BattleCleanup> log) : BackgroundService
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
                    log.LogInformation("Deleted {Count} old battles", await RunOnceAsync(stop));
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Deleting old battles failed. Next try in an hour");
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
            DELETE FROM battles WHERE id IN (
                SELECT id FROM battles WHERE ended_at < now() - make_interval(days => @days) ORDER BY ended_at LIMIT @bite)
            """, connection, transaction);
        delete.Parameters.AddWithValue("days", settings.Value.KeepDays);
        delete.Parameters.AddWithValue("bite", Bite);
        var count = await delete.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
        return count;
    }
}
