using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Wallet;

/// <summary>A balance that is not the sum of its ledger.</summary>
public sealed record WrongBalance(Guid Player, string Item, long Balance, decimal Ledger);

/// <summary>Proves every night that each balance equals the sum of its ledger (spec 17.2). It only reads and repairs nothing.</summary>
public sealed class LedgerProof(NpgsqlDataSource database, IOptions<ServerSettings> settings, ILogger<LedgerProof> log) : BackgroundService
{
    private const int PlayersAtOnce = 200;
    private const int Enough = 100; // more than that is one big fault, not many small ones

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            var wait = UntilNight(DateTime.UtcNow, settings.Value.LedgerProofHourUtc);
            while (true)
            {
                await Task.Delay(wait, stop);
                try
                {
                    await RunOnceAsync(stop);
                    wait = UntilNight(DateTime.UtcNow, settings.Value.LedgerProofHourUtc);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "The proof of the ledger did not finish. Next try in an hour");
                    wait = TimeSpan.FromHours(1);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    internal static TimeSpan UntilNight(DateTime now, int hour)
    {
        var next = now.Date.AddHours(hour);
        return (next > now ? next : next.AddDays(1)) - now;
    }

    /// <summary>The wrong balances. Each one is also in the log as critical. Stops early when there are a hundred or more.</summary>
    public async Task<IReadOnlyList<WrongBalance>> RunOnceAsync(CancellationToken cancel)
    {
        var wrong = new List<WrongBalance>();
        var (after, proved) = (Guid.Empty, 0);
        while (wrong.Count < Enough && await NextPlayersAsync(after, cancel) is { Length: > 0 } players)
        {
            wrong.AddRange(await CheckBiteAsync(players, cancel));
            (after, proved) = (players[^1], proved + players.Length);
        }
        foreach (var w in wrong)
            log.LogCritical("Wrong balance: player {Player} has {Balance} {Item}, the ledger says {Ledger}", w.Player, w.Balance, WalletItems.ForText(w.Item), w.Ledger);
        log.LogInformation("Went through the ledger of {Players} players, {Wrong} balances are wrong", proved, wrong.Count);
        return wrong;
    }

    private async Task<Guid[]> NextPlayersAsync(Guid after, CancellationToken cancel)
    {
        await using var next = database.CreateCommand("SELECT id FROM players WHERE id > @after ORDER BY id LIMIT @count");
        next.Parameters.AddWithValue("after", after);
        next.Parameters.AddWithValue("count", PlayersAtOnce);
        var players = new List<Guid>();
        await using var row = await next.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) players.Add(row.GetGuid(0));
        return [.. players];
    }

    /// <summary>One player whose sum fails or takes too long must not leave everybody behind him unchecked.</summary>
    private async Task<List<WrongBalance>> CheckBiteAsync(Guid[] players, CancellationToken cancel)
    {
        try
        {
            return await CheckAsync(players, settings.Value.LedgerProofBiteSeconds, cancel);
        }
        catch (PostgresException e) when (IsAboutTheRows(e))
        {
            log.LogWarning(e, "The proof failed for {Players} players at once. Now one by one", players.Length);
        }

        var wrong = new List<WrongBalance>();
        foreach (var player in players)
        {
            try
            {
                wrong.AddRange(await CheckAsync([player], settings.Value.LedgerProofPlayerSeconds, cancel));
            }
            catch (PostgresException e) when (IsAboutTheRows(e))
            {
                log.LogCritical(e, "The ledger of player {Player} is not proved", player);
            }
        }
        return wrong;
    }

    /// <summary>Not when the database is away or a table is locked: that would hit every player. Then all of it is tried again later.</summary>
    private static bool IsAboutTheRows(PostgresException e) => e.SqlState == PostgresErrorCodes.QueryCanceled || !Faults.IsPassing(e);

    private async Task<List<WrongBalance>> CheckAsync(Guid[] players, int seconds, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginTransactionAsync(cancel); // read-only, as every connection is
        await using (var limit = new NpgsqlCommand("SELECT set_config('statement_timeout', @limit, true)", connection, transaction))
        {
            limit.Parameters.AddWithValue("limit", $"{seconds}s");
            await limit.ExecuteNonQueryAsync(cancel);
        }

        // One statement sees one moment, so a change that happens meanwhile is in both sums or in neither.
        await using var compare = new NpgsqlCommand(
            """
            SELECT player_id, item, coalesce(w.amount, 0), coalesce(l.total, 0)
            FROM (SELECT * FROM wallet WHERE player_id = ANY(@players)) w
            FULL JOIN (
                SELECT player_id, item, sum(change) AS total FROM wallet_ledger WHERE player_id = ANY(@players) GROUP BY player_id, item
            ) l USING (player_id, item)
            WHERE coalesce(w.amount, 0) <> coalesce(l.total, 0)
            """, connection, transaction);
        compare.CommandTimeout = seconds + 10; // the database ends it first
        compare.Parameters.AddWithValue("players", players);
        var wrong = new List<WrongBalance>();
        await using var row = await compare.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) wrong.Add(new(row.GetGuid(0), row.GetString(1), row.GetInt64(2), row.GetDecimal(3)));
        return wrong;
    }
}
