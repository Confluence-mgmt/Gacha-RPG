using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Data;

/// <summary>Forgets request ids older than RequestDays, once an hour, in small bites.</summary>
public sealed class RequestCleanup(
    NpgsqlDataSource database, IOptions<ServerSettings> settings, ILogger<RequestCleanup> log) : BackgroundService
{
    private const int Bite = 5000;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var hourly = new PeriodicTimer(TimeSpan.FromHours(1));
        try
        {
            while (await hourly.WaitForNextTickAsync(stop))
            {
                try
                {
                    log.LogInformation("Forgot {Count} old request ids", await RunOnceAsync(stop));
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Cleaning up old request ids failed. Next try in an hour");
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
            DELETE FROM requests WHERE (player_id, request_id) IN (
                SELECT player_id, request_id FROM requests
                WHERE created_at < now() - make_interval(days => @days) ORDER BY created_at LIMIT @bite)
            """, connection, transaction);
        delete.Parameters.AddWithValue("days", settings.Value.RequestDays);
        delete.Parameters.AddWithValue("bite", Bite);
        var count = await delete.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
        return count;
    }
}
