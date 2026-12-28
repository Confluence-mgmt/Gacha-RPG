using Game.Server.Data;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Purchases;

/// <summary>Frees the monthly limit of purchases that were started and never paid. Money that comes later is booked all the same.</summary>
internal sealed class StartsJob(
    NpgsqlDataSource database, IServiceScopeFactory scopes, ChangeHandler changes, IOptions<PurchasesSettings> settings, TimeProvider clock, ILogger<StartsJob> log) : BackgroundService
{
    private const int Bite = 500;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var often = new PeriodicTimer(TimeSpan.FromSeconds(settings.Value.LookEverySeconds), clock);
        try
        {
            while (await often.WaitForNextTickAsync(stop))
            {
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (!stop.IsCancellationRequested)
                {
                    log.LogError(e, "Old starts of purchases were not all freed. It goes on at the next look");
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <returns>How many starts were freed.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope(); // the config of now
        var starts = scope.ServiceProvider.GetRequiredService<PurchaseStarts>();
        var (freed, after) = (0, Guid.Empty);
        while (await OverAsync(starts.OverBefore(clock.GetUtcNow()), after, cancel) is { Count: > 0 } over)
        {
            foreach (var (player, start) in over)
            {
                try
                {
                    // Named after the start and the minute: a player can have another one on the same day, and two can wait for one start.
                    freed += await changes.RunForJobAsync($"Purchases.Free.{start}.{clock.GetUtcNow():HHmm}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), player, (change, _) => starts.FreeOldAsync(change), cancel);
                }
                catch (Exception e) when (!cancel.IsCancellationRequested)
                {
                    log.LogError(e, "An old start of {Player} was not freed. The others go on, this one is tried again", player);
                }
            }
            after = over[^1].Player;
        }
        return freed;
    }

    /// <summary>One start of each player: the change frees all of them. An account that is gone has no limit any more.</summary>
    private async Task<List<(Guid Player, Guid Start)>> OverAsync((DateTimeOffset Open, DateTimeOffset Waits) before, Guid after, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            """
            SELECT DISTINCT ON (player_id) player_id, id FROM (
                SELECT player_id, id FROM purchase_starts WHERE step IN (1, 2) AND CASE step WHEN 1 THEN started_at <= @open ELSE waits_since <= @waits END
                UNION ALL SELECT player_id, start_id FROM purchase_waits WHERE counts AND since <= @waits) s
            WHERE player_id > @after
                AND NOT EXISTS (SELECT FROM privacy_deletions d WHERE d.player_id = s.player_id AND d.gone_at IS NOT NULL)
            ORDER BY player_id, id LIMIT @bite
            """);
        read.Parameters.AddWithValue("open", before.Open.ToUniversalTime());
        read.Parameters.AddWithValue("waits", before.Waits.ToUniversalTime());
        read.Parameters.AddWithValue("after", after);
        read.Parameters.AddWithValue("bite", Bite);
        var over = new List<(Guid, Guid)>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) over.Add((row.GetGuid(0), row.GetGuid(1)));
        return over;
    }
}
