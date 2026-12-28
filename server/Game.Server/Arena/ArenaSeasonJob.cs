using Game.Server.Data;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.Arena;

/// <summary>
/// Every few minutes: ends fights that nobody finished. After the end of a season: keeps the table, pays everybody and takes them
/// into the next one. It can be killed anywhere and begin again days later, on any number of servers at once: what is done is
/// marked in the same change that does it (ArenaKeeper.SettleAsync), and a player who comes first does the same alone.
/// </summary>
[WritingJob("Changes players through ChangeHandler.RunForJobAsync. By itself it only writes the table of a season, once, and removes what nobody asks for.")]
public sealed class ArenaSeasonJob(
    NpgsqlDataSource database, ChangeHandler changes, IServiceScopeFactory scopes, TimeProvider clock, IOptions<ArenaSettings> settings, ILogger<ArenaSeasonJob> log) : BackgroundService
{
    private const int Page = 1_000, Bite = 2_000;

    // Days, with one to spare: however short fights are kept, the week that runs has its counts.
    private const int LongestWeek = 8;

    // Only so that two servers do not do the same work. Nothing depends on it. Its connection is held while the work opens others, which
    // nothing else may do. Why that is safe here: README.md, "Seasons".
    private const long OneServerKey = 0x4172656E61; // "Arena"

    // A fight that cannot be ended must not keep the reward from everybody.
    private static readonly TimeSpan WaitForFights = TimeSpan.FromHours(1);

    private DateTimeOffset _cleaned;
    private int _winsNeeded;

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(settings.Value.JobSeconds));
        try
        {
            while (await timer.WaitForNextTickAsync(stop))
            {
                try
                {
                    await RunOnceAsync(stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    log.LogError(e, "The job of the Arena failed. It goes on in {Seconds} seconds where it stopped", settings.Value.JobSeconds);
                }
            }
        }
        catch (OperationCanceledException) when (stop.IsCancellationRequested)
        {
            // The server is stopping.
        }
    }

    /// <returns>False: another server is at it, or the Arena is closed.</returns>
    public async Task<bool> RunOnceAsync(CancellationToken cancel)
    {
        ArenaTerms terms;
        await using (var scope = scopes.CreateAsyncScope())
        {
            if (scope.ServiceProvider.GetRequiredService<ArenaDoor>().Terms is not { } open) return false;
            terms = open;
        }
        await using var holder = await database.OpenConnectionAsync(cancel);
        await using (var take = new NpgsqlCommand("SELECT pg_try_advisory_lock(@key)", holder) { Parameters = { new("key", OneServerKey) } })
            if (await take.ExecuteScalarAsync(cancel) is not true) return false;
        try
        {
            await RunAsync(terms, cancel);
            return true;
        }
        finally
        {
            await using var give = new NpgsqlCommand("SELECT pg_advisory_unlock(@key)", holder) { Parameters = { new("key", OneServerKey) } };
            await give.ExecuteNonQueryAsync(CancellationToken.None);
        }
    }

    private async Task RunAsync(ArenaTerms terms, CancellationToken cancel)
    {
        var now = clock.GetUtcNow();
        await SettleAllAsync("SELECT DISTINCT player_id FROM arena_fights WHERE ended_at IS NULL AND deadline <= @now AND player_id > @after ORDER BY player_id LIMIT @page", [new("now", now.ToUniversalTime())], cancel);

        var calendar = new SeasonCalendar(terms.Rules.DayStartsAtUtcHour);
        var running = calendar.SeasonOf(now.AddSeconds(-settings.Value.SeasonGraceSeconds));
        foreach (var season in await SeasonsToEndAsync(running, cancel))
        {
            if (!await KeepTableAsync(new(terms.Rules), season, calendar.EndOf(season), cancel)) continue;
            // Who was away longer is on no list, and has nothing to get. They go on when they come back.
            var failed = await SettleAllAsync(
                "SELECT player_id FROM arena_players WHERE season = @season AND player_id > @after AND (season_fights > 0 OR seen_at >= @idle) ORDER BY player_id LIMIT @page",
                [new("season", season), new("idle", now.AddDays(-terms.Rules.MostIdleDays).ToUniversalTime())], cancel);
            if (failed == 0) await WriteAsync("UPDATE arena_seasons SET done_at = @now WHERE season = @season AND done_at IS NULL", cancel, new("season", season), new("now", clock.GetUtcNow().ToUniversalTime()));
            else log.LogError("{Failed} players of the Arena season {Season} could not be settled. The next run tries again", failed, season);
        }

        var book = new ArenaBook(terms.Rules);
        // At once when a new config asks for more wins or fewer.
        if (_winsNeeded != terms.Rules.SeasonMinWins || now - _cleaned >= TimeSpan.FromHours(1)) await RankAsync(book, terms.Rules.SeasonMinWins, calendar.SeasonOf(now), now, cancel);
        _winsNeeded = terms.Rules.SeasonMinWins;
        await KeepWeekAsync(book, calendar, now.AddSeconds(-settings.Value.SeasonGraceSeconds), cancel);

        if (now - _cleaned < TimeSpan.FromHours(1)) return;
        await CleanUpAsync(cancel);
        await RemoveOldTablesAsync(calendar, cancel);
        _cleaned = now;
    }

    /// <summary>Oldest first. Those that are done are left out, whoever still stands in one of them goes on alone.</summary>
    private async Task<List<int>> SeasonsToEndAsync(int running, CancellationToken cancel)
    {
        await using var read = database.CreateCommand(
            """
            SELECT s FROM generate_series(least((SELECT min(season) FROM arena_players), (SELECT min(season) FROM arena_seasons WHERE done_at IS NULL)), @running - 1) AS s
            WHERE NOT EXISTS (SELECT FROM arena_seasons WHERE season = s AND done_at IS NOT NULL) ORDER BY s
            """);
        read.Parameters.AddWithValue("running", running);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var seasons = new List<int>();
        while (await row.ReadAsync(cancel)) seasons.Add(row.GetInt32(0));
        return seasons;
    }

    /// <summary>
    /// The table of a season, once. No Master leaves the season before it is there (ArenaBook.EndSeason), and nobody fights in it
    /// any more, so whenever it is made it is the same.
    /// </summary>
    /// <returns>Whether it is there.</returns>
    private async Task<bool> KeepTableAsync(ArenaBook book, int season, DateTimeOffset end, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        // Whoever is being deleted now is either gone before the table is made, or goes out of it afterwards.
        await using (var alone = Command($"SELECT pg_advisory_xact_lock({ArenaStore.TableKey}, 0)")) await alone.ExecuteNonQueryAsync(cancel);
        // A second server waits, and then finds it done.
        await using (var mark = Command("INSERT INTO arena_seasons (season, made_at, masters) VALUES (@season, @now, 0) ON CONFLICT DO NOTHING"))
        {
            mark.Parameters.AddWithValue("now", clock.GetUtcNow().ToUniversalTime());
            if (await mark.ExecuteNonQueryAsync(cancel) == 0) return true;
        }
        await using (var open = Command("SELECT count(*) FROM arena_fights WHERE season = @season AND ended_at IS NULL"))
        {
            var left = (long)(await open.ExecuteScalarAsync(cancel))!;
            if (left > 0 && clock.GetUtcNow() < end + WaitForFights)
            {
                log.LogError("The table of the Arena season {Season} waits: {Left} fights are still open", season, left);
                return false;
            }
            if (left > 0) log.LogCritical("The table of the Arena season {Season} is made with {Left} fights still open. They could not be ended", season, left);
        }
        var masters = new List<TableEntry>();
        await using (var read = Command("SELECT player_id, rating, season_wins FROM arena_players WHERE season = @season AND class = @master"))
        {
            read.Parameters.AddWithValue("master", (short)ArenaClass.Master);
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) masters.Add(new(row.GetGuid(0), row.GetInt32(1), row.GetInt32(2)));
        }
        var table = book.Table(masters);
        // In bites, or many Masters take longer than one statement may. It is still one change: all of the table or none.
        foreach (var bite in table.Chunk(Bite))
        {
            await using var write = Command("INSERT INTO arena_tables (season, player_id, place, rating) SELECT @season, * FROM unnest(@players, @places, @ratings)");
            write.Parameters.AddWithValue("players", bite.Select(line => line.Player).ToArray());
            write.Parameters.AddWithValue("places", bite.Select(line => line.Place).ToArray());
            write.Parameters.AddWithValue("ratings", bite.Select(line => line.Rating).ToArray());
            await write.ExecuteNonQueryAsync(cancel);
        }
        await using (var count = Command("UPDATE arena_seasons SET masters = @count WHERE season = @season"))
        {
            count.Parameters.AddWithValue("count", table.Count);
            await count.ExecuteNonQueryAsync(cancel);
        }
        await transaction.CommitAsync(cancel);
        log.LogInformation("The Arena season {Season} is over, with {Masters} Masters in its table", season, table.Count);
        return true;

        NpgsqlCommand Command(string sql) => new(sql, connection, transaction) { Parameters = { new("season", season) } };
    }

    /// <summary>Settles every player that the query finds, page by page. One who fails does not stop the others.</summary>
    /// <returns>How many failed.</returns>
    private async Task<int> SettleAllAsync(string query, NpgsqlParameter[] values, CancellationToken cancel)
    {
        var (after, failed) = (Guid.Empty, 0);
        while (true)
        {
            var players = new List<Guid>();
            await using (var read = database.CreateCommand(query))
            {
                foreach (var value in values) read.Parameters.Add(value.Clone());
                read.Parameters.AddWithValue("after", after);
                read.Parameters.AddWithValue("page", Page);
                await using var row = await read.ExecuteReaderAsync(cancel);
                while (await row.ReadAsync(cancel)) players.Add(row.GetGuid(0));
            }
            await Parallel.ForEachAsync(players, new ParallelOptions { MaxDegreeOfParallelism = settings.Value.SettleAtOnce, CancellationToken = cancel }, async (player, stop) =>
            {
                try
                {
                    await SettleAsync(player, stop);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    Interlocked.Increment(ref failed);
                    log.LogError(e, "Player {Player} could not be settled in the Arena", player);
                }
            });
            if (players.Count < Page) return failed;
            after = players[^1];
        }
    }

    /// <summary>Not kept from running twice by its name: a second run finds nothing left to do, and one after a new fight must do it.</summary>
    private async Task SettleAsync(Guid player, CancellationToken stop)
    {
        await using var scope = scopes.CreateAsyncScope();
        var keeper = scope.ServiceProvider.GetRequiredService<ArenaKeeper>();
        await changes.RunForJobAsync($"Arena.Settle.{Guid.NewGuid()}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), player, async (change, request) =>
        {
            if (await keeper.HoldAsync(change) is not { } held) return false;
            await keeper.SettleAsync(change, request, held, seen: null);
            return true;
        }, stop);
    }

    /// <summary>
    /// Puts into the ranking whoever belongs there, and takes out who does not. Every fight does that for its own two, so this finds
    /// something only when the config asks for another number of wins than before.
    /// </summary>
    private async Task RankAsync(ArenaBook book, int wins, int season, DateTimeOffset now, CancellationToken cancel)
    {
        const string Wrong = "season = @season AND ranked <> (class = @master AND season_wins >= @wins)";
        var total = 0;
        int count;
        do
        {
            // Never waits for a fight that is ending: that one does it right by itself.
            total += count = await WriteAsync(
                $"UPDATE arena_players SET {ArenaStore.KeepWeek}, ranked = NOT ranked WHERE player_id IN (SELECT player_id FROM arena_players WHERE {Wrong} LIMIT @bite FOR NO KEY UPDATE SKIP LOCKED)",
                cancel, new("season", season), new("master", (short)ArenaClass.Master), new("wins", wins), new("bite", Bite),
                new("week", NpgsqlDbType.TimestampTz) { Value = (object?)book.WeekOf(season, now)?.ToUniversalTime() ?? DBNull.Value });
        }
        while (count == Bite);
        if (total > 0) log.LogInformation("{Total} Masters came into the ranking of the Arena or left it, because {Wins} wins are needed now", total, wins);
    }

    /// <summary>
    /// How many had which rating when this week began, once. However late it runs, it is as it was then: ArenaStore.KeepWeek. Only who has
    /// deleted the account since is missing.
    /// </summary>
    private async Task KeepWeekAsync(ArenaBook book, SeasonCalendar calendar, DateTimeOffset now, CancellationToken cancel)
    {
        var season = calendar.SeasonOf(now);
        if (book.WeekOf(season, now) is not { } week) return;
        // Once it is there the scan does not even begin.
        await WriteAsync(
            $"""
            INSERT INTO arena_weeks (starts_at, season, ratings, counts)
            SELECT @week, @season, coalesce(array_agg(began ORDER BY began DESC), ARRAY[]::integer[]), coalesce(array_agg(many ORDER BY began DESC), ARRAY[]::integer[]) FROM (
                SELECT began, count(*)::integer AS many FROM (SELECT {ArenaStore.WeekRating} AS began FROM arena_players
                    WHERE season = @season AND NOT EXISTS (SELECT FROM arena_weeks WHERE starts_at = @week)) AS p
                WHERE began IS NOT NULL GROUP BY began) AS r
            ON CONFLICT DO NOTHING
            """, cancel, new("week", week.ToUniversalTime()), new("season", season));
    }

    /// <summary>Fights that ended long ago, and copies that nobody can fight any more.</summary>
    public async Task CleanUpAsync(CancellationToken cancel)
    {
        await InBitesAsync(
            "DELETE FROM arena_fights WHERE id IN (SELECT id FROM arena_fights WHERE ended_at < @before ORDER BY ended_at LIMIT @bite FOR UPDATE SKIP LOCKED)", // never waits for somebody who is being deleted
            clock.GetUtcNow().AddDays(-settings.Value.KeepDays));
        // Only copies that were followed by a newer one an hour ago: nobody can be drawing a list with them now.
        await InBitesAsync(
            """
            DELETE FROM arena_defenses WHERE (player_id, copy) IN (
                SELECT d.player_id, d.copy FROM arena_defenses d
                WHERE EXISTS (SELECT FROM arena_defenses n WHERE n.player_id = d.player_id AND n.copy > d.copy AND n.saved_at < @before)
                    AND NOT EXISTS (SELECT FROM arena_offers o WHERE o.rival_id = d.player_id AND o.copy = d.copy)
                LIMIT @bite FOR UPDATE OF d SKIP LOCKED)
            """, clock.GetUtcNow().AddHours(-1));
        await InBitesAsync("DELETE FROM arena_weeks WHERE starts_at IN (SELECT starts_at FROM arena_weeks WHERE starts_at < @before LIMIT @bite)", clock.GetUtcNow().AddDays(-Math.Max(LongestWeek, settings.Value.KeepDays)));

        Task InBitesAsync(string sql, DateTimeOffset before) => AllAsync(sql, () => new("before", before.ToUniversalTime()), cancel);
    }

    /// <summary>
    /// The tables of old seasons and what they paid. A player is paid in the change that leads out of the season, so who still stands in it,
    /// whatever the reason, keeps the line. The row in arena_seasons stays for ever: it says that there was a table.
    /// </summary>
    private async Task RemoveOldTablesAsync(SeasonCalendar calendar, CancellationToken cancel)
    {
        var oldest = calendar.SeasonOf(clock.GetUtcNow().AddDays(-settings.Value.TablesKeepDays));
        foreach (var table in new[] { "arena_tables", "arena_paid" })
            await AllAsync(
                $"""
                DELETE FROM {table} WHERE (season, player_id) IN (
                    SELECT t.season, t.player_id FROM {table} t WHERE t.season < @oldest
                        AND NOT EXISTS (SELECT FROM arena_players p WHERE p.player_id = t.player_id AND p.season <= t.season)
                    LIMIT @bite FOR UPDATE OF t SKIP LOCKED)
                """, () => new("oldest", oldest), cancel);
    }

    private async Task AllAsync(string sql, Func<NpgsqlParameter> limit, CancellationToken cancel)
    {
        while (await WriteAsync(sql, cancel, limit(), new("bite", Bite)) == Bite) cancel.ThrowIfCancellationRequested();
    }

    private async Task<int> WriteAsync(string sql, CancellationToken cancel, params NpgsqlParameter[] values)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var transaction = await connection.BeginWriteAsync(cancel);
        await using var write = new NpgsqlCommand(sql, connection, transaction);
        write.Parameters.AddRange(values);
        var count = await write.ExecuteNonQueryAsync(cancel);
        await transaction.CommitAsync(cancel);
        return count;
    }
}
