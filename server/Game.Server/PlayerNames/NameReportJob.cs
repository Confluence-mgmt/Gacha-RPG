using Game.Server.Data;
using Game.Server.Hosting;
using Npgsql;

namespace Game.Server.PlayerNames;

/// <summary>Deletes reports that support closed so many days ago as player_names.json says. Open ones stay until somebody has looked at them.</summary>
[WritingJob("Removes old rows that nobody asks for any more. Doing it twice changes nothing.")]
public sealed class NameReportJob(NpgsqlDataSource database, IServiceScopeFactory scopes, TimeProvider clock, ILogger<NameReportJob> log) : BackgroundService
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
                    log.LogInformation("Deleted {Count} old reports of names", await RunOnceAsync(stop));
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Deleting old reports of names failed. Next try in an hour");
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
        int days;
        await using (var scope = scopes.CreateAsyncScope())
        {
            if (scope.ServiceProvider.GetRequiredService<NameTermsNow>().Now?.Reports is not { } rules) return 0;
            days = rules.KeepDays;
        }
        int total = 0, count;
        do total += count = await DeleteBiteAsync(clock.GetUtcNow().AddDays(-days), cancel);
        while (count == Bite);
        return total;
    }

    private async Task<int> DeleteBiteAsync(DateTimeOffset before, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var delete = new NpgsqlCommand(
            "DELETE FROM name_reports WHERE id IN (SELECT id FROM name_reports WHERE done_at < @before ORDER BY done_at LIMIT @bite FOR UPDATE SKIP LOCKED)", connection, transaction);
        delete.Parameters.AddWithValue("before", before.UtcDateTime);
        delete.Parameters.AddWithValue("bite", Bite);
        var count = await delete.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
        return count;
    }
}
