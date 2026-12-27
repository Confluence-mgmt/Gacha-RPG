using Game.Server.Data;
using Game.Server.Hosting;
using Npgsql;

namespace Game.Server.AccountChoice;

/// <summary>Clears away what nobody can choose from any more. So it is not kept that two accounts met on one phone.</summary>
[WritingJob("It only deletes rows that are over. Nobody gets anything by it.")]
public sealed class ChoicesJob(NpgsqlDataSource database, ILogger<ChoicesJob> log) : BackgroundService
{
    private static readonly TimeSpan TidyEvery = TimeSpan.FromMinutes(10);

    /// <returns>How many went. Rows that a change holds are left for the next time.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var delete = new NpgsqlCommand(
            "DELETE FROM account_choices WHERE login_id IN (SELECT login_id FROM account_choices WHERE ends_at <= now() FOR UPDATE SKIP LOCKED)", connection, transaction);
        var gone = await delete.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
        return gone;
    }

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var again = new PeriodicTimer(TidyEvery);
        try
        {
            while (await again.WaitForNextTickAsync(stop))
            {
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "Old choices between two accounts could not be cleared away. Next try in {Minutes} minutes", TidyEvery.TotalMinutes);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }
}
