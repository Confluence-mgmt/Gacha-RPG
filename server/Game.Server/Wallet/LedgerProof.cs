using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Wallet;

/// <summary>A balance that is not the sum of its ledger.</summary>
public sealed record WrongBalance(Guid Player, string Item, long Balance, decimal Ledger);

/// <summary>
/// Proves every night that each balance equals the sum of its ledger (spec 17.2), what is owed after a refund too, and that nobody
/// has crystals beside a debt. It only reads and repairs nothing.
/// </summary>
public sealed class LedgerProof(
    NpgsqlDataSource database, IOptions<ServerSettings> settings, ILogger<LedgerProof> log, TimeProvider clock) : BackgroundService
{
    private const int PlayersAtOnce = 200;
    private const int Enough = 100; // more than that is one big fault, not many small ones

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try
        {
            var wait = UntilNight(clock.GetUtcNow().UtcDateTime, settings.Value.LedgerProofHourUtc);
            while (true)
            {
                await Task.Delay(wait, clock, stop);
                try
                {
                    await RunOnceAsync(stop);
                    wait = UntilNight(clock.GetUtcNow().UtcDateTime, settings.Value.LedgerProofHourUtc);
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

    /// <summary>
    /// The wrong balances. Each one is in the log as critical as soon as it is found. If any player could not be checked, a
    /// last critical line says that the proof is incomplete.
    /// </summary>
    public async Task<IReadOnlyList<WrongBalance>> RunOnceAsync(CancellationToken cancel)
    {
        var wrong = new List<WrongBalance>();
        var (after, seen, unproven) = (Guid.Empty, 0, 0);
        try
        {
            while (await NextPlayersAsync(after, cancel) is { Length: > 0 } players)
            {
                if (wrong.Count >= Enough)
                {
                    log.LogCritical("The proof of the ledger is incomplete: it stopped after {Wrong} wrong balances", wrong.Count);
                    return wrong;
                }
                unproven += await CheckGroupAsync(players, wrong, cancel);
                (after, seen) = (players[^1], seen + players.Length);
            }
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogCritical(e, "The proof of the ledger is incomplete: it broke off after {Players} players", seen);
            throw;
        }
        if (unproven > 0) log.LogCritical("The proof of the ledger is incomplete: {Unproven} of {Players} players are not proved", unproven, seen);
        else log.LogInformation("Checked the ledger of all {Players} players, {Wrong} balances are wrong", seen, wrong.Count);
        return wrong;
    }

    /// <summary>Nothing that goes wrong in one group may leave the ones behind it unchecked.</summary>
    /// <returns>How many players could not be checked.</returns>
    private async Task<int> CheckGroupAsync(Guid[] players, List<WrongBalance> wrong, CancellationToken cancel)
    {
        try
        {
            Report(await CheckAsync(players, settings.Value.LedgerProofBiteSeconds, cancel), wrong);
            return 0;
        }
        catch (Exception e) when (e is not OperationCanceledException && !IsAboutTheRows(e))
        {
            log.LogCritical(e, "The ledgers of the players {First} to {Last} are not proved", players[0], players[^1]);
            return players.Length;
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogWarning(e, "The proof failed for {Players} players at once. Now one by one", players.Length);
        }

        var unproven = 0;
        foreach (var player in players)
        {
            try
            {
                Report(await CheckAsync([player], settings.Value.LedgerProofPlayerSeconds, cancel), wrong);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                log.LogCritical(e, "The ledger of player {Player} is not proved", player);
                unproven++;
            }
        }
        return unproven;
    }

    private void Report(List<WrongBalance> found, List<WrongBalance> wrong)
    {
        foreach (var w in found)
            log.LogCritical("Wrong balance: player {Player} has {Balance} {Item}, the ledger says {Ledger}", w.Player, w.Balance, WalletItems.ForText(w.Item), w.Ledger);
        wrong.AddRange(found);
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

    /// <summary>Then looking at each player alone helps. Not when the database is away or a table is locked: that hits all of them.</summary>
    private static bool IsAboutTheRows(Exception e) => e is PostgresException { SqlState: PostgresErrorCodes.QueryCanceled } || !Faults.IsPassing(e);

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
            UNION ALL
            SELECT player_id, 'crystals_owed', coalesce(o.amount, 0), coalesce(l.total, 0)
            FROM (SELECT * FROM crystals_owed WHERE player_id = ANY(@players)) o
            FULL JOIN (
                SELECT player_id, sum(change) AS total FROM crystals_owed_ledger WHERE player_id = ANY(@players) GROUP BY player_id
            ) l USING (player_id)
            WHERE coalesce(o.amount, 0) <> coalesce(l.total, 0)
            UNION ALL
            SELECT player_id, 'crystals_beside_a_debt', max(w.amount), 0
            FROM wallet w JOIN crystals_owed o USING (player_id)
            WHERE player_id = ANY(@players) AND w.item IN ('crystals_paid', 'crystals_free') AND w.amount > 0 AND o.amount > 0
            GROUP BY player_id
            """, connection, transaction);
        compare.CommandTimeout = seconds + 10; // the database ends it first
        compare.Parameters.AddWithValue("players", players);
        var wrong = new List<WrongBalance>();
        await using var row = await compare.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) wrong.Add(new(row.GetGuid(0), row.GetString(1), row.GetInt64(2), row.GetDecimal(3)));
        return wrong;
    }
}
