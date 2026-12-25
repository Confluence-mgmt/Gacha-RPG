using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Privacy;

/// <summary>
/// Deletes the accounts whose wait is over, and what else has to be forgotten after some days. Each account is a transaction of
/// its own under the player's lock: killed in the middle, nothing of that one happened and the next run does it. Two servers
/// never do one account twice, because the second finds it locked or gone.
/// </summary>
[WritingJob("It only removes, and an account that is gone is not looked at again. It gives nothing and cannot reach the wallet.")]
public sealed class DeletionJob(
    NpgsqlDataSource database, IServiceScopeFactory scopes, IOptions<PrivacySettings> settings, IOptions<ChangeSettings> limits, TimeProvider clock, ILogger<DeletionJob> log) : BackgroundService
{
    private const int Bite = 200;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var often = new PeriodicTimer(TimeSpan.FromMinutes(settings.Value.DeletionEveryMinutes), clock);
        try
        {
            do
            {
                try
                {
                    if (await RunOnceAsync(stop) is > 0 and var count) log.LogInformation("Deleted {Count} accounts", count);
                }
                catch (Exception e) when (!stop.IsCancellationRequested) // by who asked, not by its type: a feature may throw one of its own
                {
                    log.LogError(e, "Deleting accounts did not finish. It goes on at the next run");
                }
            }
            while (await often.WaitForNextTickAsync(stop));
        }
        catch (Exception) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <returns>How many accounts are gone now.</returns>
    public async Task<int> RunOnceAsync(CancellationToken cancel)
    {
        await using var scope = scopes.CreateAsyncScope(); // the config of now
        var get = scope.ServiceProvider;
        var now = await NowAsync(cancel);
        var (gone, after) = (0, (EndsAt: DateTimeOffset.MinValue, Player: Guid.Empty));
        while (await DueAsync(now, after, cancel) is { Count: > 0 } due)
        {
            foreach (var (_, player) in due)
            {
                try
                {
                    if (await DeleteAsync(get, player, now, cancel)) gone++;
                }
                catch (Exception e) when (!cancel.IsCancellationRequested)
                {
                    // Critical, because the law gives us a month: somebody has to look. A database that was away is gone by the next run.
                    log.Log(Faults.IsPassing(e) ? LogLevel.Warning : LogLevel.Critical, e, "The account {Player} could not be deleted. The others go on, and the next run tries again", player);
                }
            }
            after = due[^1];
        }
        await TidyAsync(get.GetRequiredService<PrivacyRules>().Terms, now, cancel);
        return gone;
    }

    /// <summary>
    /// One wrong hour would delete accounts too early. ChangeHandler looks at the clock for every change (ruling R47), and this
    /// is none.
    /// </summary>
    private async Task<DateTimeOffset> NowAsync(CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT clock_timestamp()");
        var databaseNow = new DateTimeOffset((DateTime)(await read.ExecuteScalarAsync(cancel))!);
        var now = clock.GetUtcNow();
        if ((now - databaseNow).Duration().TotalSeconds <= limits.Value.MostSecondsApart) return now;
        log.LogCritical("The clock of this server is at {Now:O}, that of the database at {Database:O}. No account is deleted until it is right", now, databaseNow);
        throw new InvalidOperationException("The clock of this server is wrong");
    }

    /// <summary>In pages, so that accounts that fail do not stand in the way of those behind them.</summary>
    private async Task<List<(DateTimeOffset EndsAt, Guid Player)>> DueAsync(DateTimeOffset now, (DateTimeOffset EndsAt, Guid Player) after, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            """
            SELECT ends_at, player_id FROM privacy_deletions
            WHERE gone_at IS NULL AND ends_at <= @now AND (ends_at, player_id) > (@ends, @player) ORDER BY ends_at, player_id LIMIT @bite
            """);
        read.Parameters.AddWithValue("now", now.ToUniversalTime());
        read.Parameters.AddWithValue("ends", after.EndsAt.ToUniversalTime());
        read.Parameters.AddWithValue("player", after.Player);
        read.Parameters.AddWithValue("bite", Bite);
        var due = new List<(DateTimeOffset, Guid)>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) due.Add((row.GetFieldValue<DateTimeOffset>(0), row.GetGuid(1)));
        return due;
    }

    private async Task<bool> DeleteAsync(IServiceProvider get, Guid player, DateTimeOffset now, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        // Somebody who is doing something right now, or another server that deletes this one: next time.
        await using (var takeLock = Command("SELECT 1 FROM players WHERE id = @me FOR NO KEY UPDATE SKIP LOCKED"))
            if (await takeLock.ExecuteScalarAsync(cancel) is null) return false;

        // Read again under the lock: it may have been taken back.
        var who = await get.GetRequiredService<PlayersWho>().ReadAsync(Command, player, cancel);
        var open = (await PrivacyStore.SpendingAsync(Command, cancel)).Purchases.Count(purchase => purchase.Step == PurchaseStep.Open);
        if (get.GetRequiredService<PrivacyRules>().Deletion.Finish(who.Deletion, open, now).Refused != null) return false;
        await get.GetRequiredService<AccountEraser>().EraseAsync(Command, now, cancel);
        await transaction.CommitAsync(CancellationToken.None);
        return true;

        NpgsqlCommand Command(string sql) => new(sql, connection, transaction) { Parameters = { new("me", player) } };
    }

    /// <summary>What may be kept for some days only. A value that the config does not have means: not yet.</summary>
    private async Task TidyAsync(PrivacyTerms terms, DateTimeOffset now, CancellationToken cancel)
    {
        await ChangeAsync("DELETE FROM", "privacy_countries", "last <= @before", terms.CountryCounts);
        await ChangeAsync("DELETE FROM", "privacy_exports", "made_at <= @before", terms.ExportEvery);
        await ChangeAsync("DELETE FROM", "privacy_devices", "kept_month <= (@before AT TIME ZONE 'UTC')", terms.DeviceRemembers);
        // Written in the change that deleted the account, the row has the same number of the transaction (xmin) as that one. A new
        // version of the row has another.
        await ChangeAsync("UPDATE", "privacy_devices", "is_new AND @before IS NOT NULL", TimeSpan.Zero, "SET is_new = false");

        // A row that somebody holds is left for the next run. To wait for it, holding others, could end in a deadlock.
        async Task ChangeAsync(string verb, string table, string which, TimeSpan? kept, string set = "")
        {
            if (kept == null) return;
            await using var connection = await database.OpenConnectionAsync(cancel);
            await using var transaction = await connection.BeginWriteAsync(cancel);
            await using var run = new NpgsqlCommand($"{verb} {table} {set} WHERE ctid = ANY(ARRAY(SELECT ctid FROM {table} WHERE {which} FOR UPDATE SKIP LOCKED))", connection, transaction);
            run.Parameters.AddWithValue("before", (now - kept.Value).ToUniversalTime());
            await run.ExecuteNonQueryAsync(cancel);
            await transaction.CommitAsync(cancel);
        }
    }
}
