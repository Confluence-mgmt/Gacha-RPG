using System.Threading.Channels;
using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Purchases;

/// <summary>
/// Tells the stores what became of each purchase: it arrived, or the money goes back. The change that booked it wrote the note, so this
/// begins only after that and goes on after a crash. Google takes back what it has not heard of in three days, so it tries until
/// it works, and long before that somebody is called.
/// </summary>
[WritingJob("It only notes that a store was told, which can happen twice without harm. It gives nothing and cannot reach the wallet.")]
internal sealed class ClosingJob(
    NpgsqlDataSource database, IServiceScopeFactory scopes, Stores stores, IOptions<PurchasesSettings> settings, TimeProvider clock, ILogger<ClosingJob> log) : BackgroundService
{
    /// <summary>With a store that is away, one after the other would wait for nothing. The next look goes on with the rest.</summary>
    private const int MostFailures = 5;

    private readonly Channel<bool> wake = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    /// <summary>Something was booked. Costs nothing, so whoever booked it does not wait for the store.</summary>
    public void Wake() => wake.Writer.TryWrite(true);

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            while (true)
            {
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (!stop.IsCancellationRequested)
                {
                    log.LogError(e, "The stores were not all told about their purchases. It goes on at the next look");
                }
                await PauseAsync(stop);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <returns>How many the stores know of now.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        TimeSpan alarm;
        await using (var scope = scopes.CreateAsyncScope())
            alarm = TimeSpan.FromHours(scope.ServiceProvider.GetRequiredService<GameConfig>().Money?.ClosingAlarmHours ?? 0);
        var (told, failed) = (0, 0);
        while (failed < MostFailures && await NextAsync(cancel) is { } next)
        {
            try
            {
                await stores.AskAsync(next.Key.Store, async (store, limit) =>
                {
                    await (next.MoneyBack ? store.GiveMoneyBackAsync(next.Key, next.Product, limit) : store.CloseAsync(next.Key, next.Product, limit));
                    return true;
                }, cancel);
            }
            catch (StoreAwayException e)
            {
                failed++;
                var late = clock.GetUtcNow() - next.PaidAt;
                log.Log(late >= alarm ? LogLevel.Critical : LogLevel.Warning, e,
                    "{Store} was not told that a purchase of {Player} {What}. It was paid {Hours} hours ago, and this was try {Tries}. Google takes a purchase back after three days",
                    next.Key.Store, next.Player, next.MoneyBack ? "must be paid back" : "arrived", (long)late.TotalHours, next.Tries);
                continue;
            }
            await DoneAsync(next.Key, cancel);
            told++;
        }
        return told;
    }

    /// <summary>The first that is due. The next try is set before the store is asked, so another server leaves it alone meanwhile.</summary>
    private async Task<Closing?> NextAsync(CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var take = new NpgsqlCommand(
            """
            UPDATE purchase_closings SET tries = tries + 1, next_at = @now + least(60, power(2, least(tries, 6))) * interval '1 minute'
            WHERE (store, sandbox, key) = (SELECT store, sandbox, key FROM purchase_closings WHERE next_at <= @now ORDER BY next_at LIMIT 1 FOR UPDATE SKIP LOCKED)
            RETURNING store, sandbox, key, player_id, product, money_back, paid_at, tries
            """, connection, transaction);
        take.Parameters.AddWithValue("now", clock.GetUtcNow().ToUniversalTime());
        Closing? next = null;
        await using (var row = await take.ExecuteReaderAsync(cancel))
            if (await row.ReadAsync(cancel))
                next = new(new((PurchaseStore)row.GetInt16(0), row.GetBoolean(1), row.GetString(2)), row.GetGuid(3), row.GetString(4), row.GetBoolean(5), row.GetFieldValue<DateTimeOffset>(6), row.GetInt32(7));
        await transaction.CommitAsync(cancel);
        return next;
    }

    private async Task DoneAsync(StoreKey key, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var delete = new NpgsqlCommand("DELETE FROM purchase_closings WHERE store = @store AND sandbox = @sandbox AND key = @key", connection, transaction);
        PurchaseRows.AddKey(delete, key);
        await delete.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
    }

    private async Task PauseAsync(CancellationToken stop)
    {
        using var time = new CancellationTokenSource(TimeSpan.FromSeconds(settings.Value.LookEverySeconds), clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, time.Token);
        try
        {
            await wake.Reader.ReadAsync(either.Token);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            // Nothing was booked meanwhile. There may be something to try again.
        }
    }

    private sealed record Closing(StoreKey Key, Guid Player, string Product, bool MoneyBack, DateTimeOffset PaidAt, int Tries);
}
