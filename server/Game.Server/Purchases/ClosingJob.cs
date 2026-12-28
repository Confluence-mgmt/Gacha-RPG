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
public sealed class ClosingJob(
    NpgsqlDataSource database, IServiceScopeFactory scopes, Stores stores, IOptions<PurchasesSettings> settings, TimeProvider clock, ILogger<ClosingJob> log) : BackgroundService
{
    /// <summary>In one look at one store. With one that is away, one after the other would wait for nothing. The next look goes on with the rest.</summary>
    private const int MostFailures = 5;

    private static readonly TimeSpan AlarmAgain = TimeSpan.FromHours(1);

    /// <summary>Due for so long and nobody came. One that is being told for the first time right now is not late, however old the payment is.</summary>
    private static readonly TimeSpan NobodyCame = TimeSpan.FromMinutes(5);

    /// <summary>What a store should know by now, tried or not. With <see cref="AddLate"/>.</summary>
    internal const string Late = "paid_at <= @paid AND (tries > 1 OR next_at <= @booked)";

    // Each store has a line of its own: one that is broken or slow keeps no other waiting.
    private readonly Dictionary<PurchaseStore, Channel<bool>> wake = Enum.GetValues<PurchaseStore>().Where(store => store != PurchaseStore.None)
        .ToDictionary(store => store, _ => Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite }));

    private readonly Lock gate = new();
    private readonly Dictionary<PurchaseStore, DateTimeOffset> rang = [];

    /// <summary>Something was booked. Costs nothing, so whoever booked it does not wait for the store.</summary>
    public void Wake()
    {
        foreach (var one in wake.Values) one.Writer.TryWrite(true);
    }

    protected override Task ExecuteAsync(CancellationToken stop) => Task.WhenAll(
        [.. wake.Select(one => LookAgainAsync(() => TellAsync(one.Key, stop), one.Value, stop)), LookAgainAsync(() => AlarmAsync(stop), null, stop)]);

    private async Task LookAgainAsync(Func<Task> look, Channel<bool>? woken, CancellationToken stop)
    {
        try
        {
            while (true)
            {
                try
                {
                    await look();
                }
                catch (Exception e) when (!stop.IsCancellationRequested)
                {
                    log.LogError(e, "The stores were not all told about their purchases. It goes on at the next look");
                }
                await PauseAsync(woken, stop);
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <summary>One look at every store, and at the alarm.</summary>
    /// <returns>How many the stores know of now.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        var told = await Task.WhenAll(wake.Keys.Select(store => TellAsync(store, cancel)));
        await AlarmAsync(cancel);
        return told.Sum();
    }

    /// <summary>
    /// Somebody is called for what a store does not know of long after the payment, whether it was tried or not: a failure is no condition, or
    /// what nobody comes to would be silent. One line for each store, and again each hour until all is told.
    /// </summary>
    public async Task AlarmAsync(CancellationToken cancel)
    {
        TimeSpan alarm;
        await using (var scope = scopes.CreateAsyncScope())
            alarm = TimeSpan.FromHours(scope.ServiceProvider.GetRequiredService<GameConfig>().Money?.ClosingAlarmHours ?? 0);
        var now = clock.GetUtcNow();
        await using var read = database.CreateCommand(
            $"""
            SELECT DISTINCT ON (store) store, count(*) OVER (PARTITION BY store), player_id, paid_at, tries FROM purchase_closings
            WHERE {Late} ORDER BY store, paid_at
            """);
        AddLate(read, alarm, now);
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
        {
            var store = (PurchaseStore)row.GetInt16(0);
            lock (gate)
            {
                if (rang.TryGetValue(store, out var last) && now >= last && now - last < AlarmAgain) continue; // a clock that was put back must not silence it
                rang[store] = now;
                log.LogCritical(
                    "{Store} was not told of {Count} purchases for too long. The oldest, of {Player}, was paid {Hours} hours ago and tried {Tries} times. Google takes a purchase back after three days",
                    store, row.GetInt64(1), row.GetGuid(2), (long)(now - row.GetFieldValue<DateTimeOffset>(3)).TotalHours, row.GetInt32(4));
            }
        }
    }

    internal static void AddLate(NpgsqlCommand read, TimeSpan alarm, DateTimeOffset now)
    {
        read.Parameters.AddWithValue("paid", (now - alarm).ToUniversalTime());
        read.Parameters.AddWithValue("booked", (now - NobodyCame).ToUniversalTime());
    }

    private async Task<int> TellAsync(PurchaseStore name, CancellationToken cancel)
    {
        // Asked for first, so that each store is a part of its own for the watch of the tests (OneConnection.BeginPart): the others run beside it.
        await using var scope = scopes.CreateAsyncScope();
        _ = scope.ServiceProvider.GetRequiredService<GameConfig>();
        // One that has the settings of this store tells it. Taking a turn here would only put that off.
        if (stores.Find(name) == null) return 0;
        var (told, failed) = (0, 0);
        while (failed < MostFailures && await NextAsync(name, cancel) is { } next)
        {
            try
            {
                await stores.AskAsync(name, async (store, limit) =>
                {
                    await (next.MoneyBack ? store.GiveMoneyBackAsync(next.Key, next.Product, limit) : store.CloseAsync(next.Key, next.Product, limit));
                    return true;
                }, cancel);
            }
            catch (StoreAwayException e)
            {
                failed++;
                log.LogWarning(e, "{Store} was not told that a purchase of {Player} {What}. It was paid {Hours} hours ago, and this was try {Tries}",
                    name, next.Player, next.MoneyBack ? "must be paid back" : "arrived", (long)(clock.GetUtcNow() - next.PaidAt).TotalHours, next.Tries);
                continue;
            }
            await DoneAsync(next.Key, cancel);
            told++;
        }
        return told;
    }

    /// <summary>
    /// The first that is due, and what failed least often before the rest: those that can never be told would else keep the new ones waiting. The next try is set before the store is asked, so another server leaves it alone meanwhile.
    /// </summary>
    private async Task<Closing?> NextAsync(PurchaseStore store, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var take = new NpgsqlCommand(
            """
            UPDATE purchase_closings SET tries = tries + 1, next_at = @now + least(60, power(2, least(tries, 6))) * interval '1 minute'
            WHERE (store, sandbox, key) = (SELECT store, sandbox, key FROM purchase_closings WHERE store = @store AND next_at <= @now ORDER BY tries, next_at LIMIT 1 FOR UPDATE SKIP LOCKED)
            RETURNING store, sandbox, key, player_id, product, money_back, paid_at, tries
            """, connection, transaction);
        take.Parameters.AddWithValue("store", (short)store);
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

    private async Task PauseAsync(Channel<bool>? woken, CancellationToken stop)
    {
        using var time = new CancellationTokenSource(TimeSpan.FromSeconds(settings.Value.LookEverySeconds), clock);
        using var either = CancellationTokenSource.CreateLinkedTokenSource(stop, time.Token);
        try
        {
            if (woken == null) await Task.Delay(Timeout.Infinite, either.Token);
            else await woken.Reader.ReadAsync(either.Token);
        }
        catch (OperationCanceledException) when (!stop.IsCancellationRequested)
        {
            // Nothing was booked meanwhile. There may be something to try again.
        }
    }

    private sealed record Closing(StoreKey Key, Guid Player, string Product, bool MoneyBack, DateTimeOffset PaidAt, int Tries);
}
