using System.ComponentModel.DataAnnotations;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Daily;

/// <summary>The "Daily" section of the settings.</summary>
public sealed class DailySettings
{
    /// <summary>
    /// How far the clock of a server may be from the database's (ruling R47). Further, and it saves nothing here. Ahead, it
    /// would lock players out until those days have come. Behind, it would open days again that are over, and the hours
    /// between the two clocks would give energy twice.
    /// </summary>
    [Range(1, int.MaxValue)] public int MostSecondsApart { get; set; } = 60;
}

/// <param name="Now">The time of the server at which this is true.</param>
/// <param name="Energy">Null: no row yet.</param>
/// <param name="Missions">Empty where nobody asked for them.</param>
public sealed record DailyState(DateTimeOffset Now, int Rank, DateTimeOffset MadeAt, EnergyState? Energy, LoginState Login, MissionState Missions);

/// <summary>The only SQL that writes the tables of 0007_daily.sql.</summary>
public sealed class DailyStore(TimeProvider clock, IOptions<DailySettings> settings, IOptions<ServerSettings> server, ILogger<DailyStore> log)
{
    private const string Player =
        """
        SELECT p.rank, p.created_at, clock_timestamp(), e.points, e.counted_at, e.regen_ms, e.cap, e.refill_day, e.refills, l.last_day, l.claimed, d.day, d.week
        FROM players p LEFT JOIN energy e ON e.player_id = p.id LEFT JOIN login_rewards l ON l.player_id = p.id LEFT JOIN mission_days d ON d.player_id = p.id
        WHERE p.id = @me
        """;

    private const string Missions = "SELECT mission, period, from_day, done, finished, claimed_at IS NOT NULL FROM missions WHERE player_id = @me";

    /// <summary>Under the player's lock. The time is taken now, not when the request came: it may have waited for the lock.</summary>
    public async Task<DailyState> LoadAsync(Change change, bool missions)
    {
        var (state, database) = await ReadAsync(change.Command, missions, change.Cancel);
        if ((state.Now - database).Duration().TotalSeconds <= settings.Value.MostSecondsApart) return state;
        log.LogCritical("The clock of this server is at {Now:O}, that of the database at {Database:O}. Nothing daily is saved until it is right", state.Now, database);
        throw new RefusedException(StatusCode.Unavailable, ErrorCodes.TryAgain);
    }

    /// <summary>Only to show it.</summary>
    /// <param name="command">In a transaction with one view for all its reads.</param>
    public async Task<DailyState> LookAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) =>
        (await ReadAsync(command, true, cancel)).State;

    public async Task SaveAsync(Change change, EnergyState energy)
    {
        await using var save = change.Command(
            """
            INSERT INTO energy (player_id, points, counted_at, regen_ms, cap, refill_day, refills) VALUES (@me, @points, @counted, @regen, @cap, @day, @refills)
            ON CONFLICT (player_id) DO UPDATE SET points = excluded.points, counted_at = excluded.counted_at, regen_ms = excluded.regen_ms,
                cap = excluded.cap, refill_day = excluded.refill_day, refills = excluded.refills
            """);
        save.Parameters.AddWithValue("points", energy.Points);
        save.Parameters.AddWithValue("counted", energy.CountedAt.ToUniversalTime());
        save.Parameters.AddWithValue("regen", energy.RegenMs);
        save.Parameters.AddWithValue("cap", energy.Cap);
        save.Parameters.AddWithValue("day", NpgsqlTypes.NpgsqlDbType.Date, (object?)energy.RefillDay ?? DBNull.Value);
        save.Parameters.AddWithValue("refills", energy.Refills);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    public async Task SaveAsync(Change change, LoginState login)
    {
        await using var save = change.Command(
            """
            INSERT INTO login_rewards (player_id, last_day, claimed) VALUES (@me, @day, @claimed)
            ON CONFLICT (player_id) DO UPDATE SET last_day = excluded.last_day, claimed = excluded.claimed
            """);
        save.Parameters.AddWithValue("day", login.LastDay!.Value);
        save.Parameters.AddWithValue("claimed", login.Claimed);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>Writes only what is different.</summary>
    /// <param name="request">For the rows that are claimed now. Null: nothing was claimed.</param>
    public async Task SaveAsync(Change change, MissionState before, MissionState after, DateTimeOffset now, IChangeRequest? request)
    {
        if ((before.Day, before.Week) != (after.Day, after.Week))
        {
            await using var days = change.Command(
                """
                INSERT INTO mission_days (player_id, day, week) VALUES (@me, @day, @week)
                ON CONFLICT (player_id) DO UPDATE SET day = excluded.day, week = excluded.week
                """);
            days.Parameters.AddWithValue("day", after.Day!.Value);
            days.Parameters.AddWithValue("week", after.Week!.Value);
            await days.ExecuteNonQueryAsync(change.Cancel);
        }

        var known = before.Rows.ToDictionary(Key);
        await WriteAsync("DELETE FROM missions m USING line l WHERE m.player_id = @me AND (m.mission, m.period, m.from_day) = (l.mission, l.period, l.from_day)",
            [.. before.Rows.ExceptBy(after.Rows.Select(Key), Key)]);
        await WriteAsync(
            """
            INSERT INTO missions (player_id, mission, period, from_day, done, finished) SELECT @me, * FROM line
            ON CONFLICT (player_id, mission, period, from_day) DO UPDATE SET done = excluded.done, finished = excluded.finished
            """,
            [.. after.Rows.Where(row => known.GetValueOrDefault(Key(row)) is not { } old || (old.Done, old.Finished) != (row.Done, row.Finished))]);
        // Not in the statement above: whoever changes the rules can never claim a row a second time.
        await WriteAsync(
            """
            UPDATE missions m SET claimed_at = @now, claimed_request = @request FROM line l
            WHERE m.player_id = @me AND (m.mission, m.period, m.from_day) = (l.mission, l.period, l.from_day) AND m.claimed_at IS NULL
            """,
            [.. after.Rows.Where(row => row.Claimed && known.GetValueOrDefault(Key(row)) is not { Claimed: true })]);

        async Task WriteAsync(string sql, MissionRow[] rows)
        {
            if (rows.Length == 0) return;
            await using var write = change.Command(
                $"WITH line AS (SELECT * FROM unnest(@missions, @periods, @days, @done, @finished) AS l (mission, period, from_day, done, finished)) {sql}");
            write.Parameters.AddWithValue("missions", rows.Select(row => row.Mission).ToArray());
            write.Parameters.AddWithValue("periods", rows.Select(row => (short)row.Period).ToArray());
            write.Parameters.AddWithValue("days", rows.Select(row => row.From).ToArray());
            write.Parameters.AddWithValue("done", rows.Select(row => row.Done).ToArray());
            write.Parameters.AddWithValue("finished", rows.Select(row => row.Finished).ToArray());
            write.Parameters.AddWithValue("now", now.ToUniversalTime());
            write.Parameters.AddWithValue("request", NpgsqlTypes.NpgsqlDbType.Uuid, (object?)request?.RequestId ?? DBNull.Value);
            if (await write.ExecuteNonQueryAsync(change.Cancel) != rows.Length)
                throw new InvalidOperationException("A mission that was just read under the player's lock is not as it was");
        }
    }

    /// <summary>
    /// A second payment for one fight breaks the key of the table, and with it the whole change. Payments that are older than
    /// any request id go: without its row a fight gives back nothing.
    /// </summary>
    public async Task NotePaidAsync(Change change, Guid fight, int paid, DateTimeOffset now)
    {
        await using var note = change.Command(
            """
            WITH old AS (DELETE FROM energy_payments WHERE player_id = @me AND paid_at < @old)
            INSERT INTO energy_payments (player_id, fight_id, paid, paid_at) VALUES (@me, @fight, @paid, @now)
            """);
        note.Parameters.AddWithValue("old", now.ToUniversalTime().AddDays(-server.Value.RequestDays));
        note.Parameters.AddWithValue("fight", fight);
        note.Parameters.AddWithValue("paid", paid);
        note.Parameters.AddWithValue("now", now.ToUniversalTime());
        await note.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>What to give back now. 0 when it was free or was given back before.</summary>
    public async Task<int> TakeBackAsync(Change change, Guid fight, DateTimeOffset now)
    {
        await using (var take = change.Command(
            "UPDATE energy_payments SET given_back_at = @now WHERE player_id = @me AND fight_id = @fight AND given_back_at IS NULL RETURNING paid"))
        {
            take.Parameters.AddWithValue("fight", fight);
            take.Parameters.AddWithValue("now", now.ToUniversalTime());
            if (await take.ExecuteScalarAsync(change.Cancel) is int paid) return paid;
        }
        await using var find = change.Command("SELECT 1 FROM energy_payments WHERE player_id = @me AND fight_id = @fight");
        find.Parameters.AddWithValue("fight", fight);
        return await find.ExecuteScalarAsync(change.Cancel) is null ? throw RefusedException.NotFound() : 0;
    }

    public static async Task SaveRankAsync(Change change, int rank)
    {
        await using var save = change.Command("UPDATE players SET rank = @rank WHERE id = @me");
        save.Parameters.AddWithValue("rank", rank);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    private static (string, MissionPeriod, DateOnly) Key(MissionRow row) => (row.Mission, row.Period, row.From);

    private async Task<(DailyState State, DateTimeOffset Database)> ReadAsync(Func<string, NpgsqlCommand> command, bool missions, CancellationToken cancel)
    {
        DailyState state;
        DateTimeOffset database;
        await using (var read = command(Player))
        await using (var row = await read.ExecuteReaderAsync(cancel))
        {
            if (!await row.ReadAsync(cancel)) throw RefusedException.NotLoggedIn();
            database = Time(2);
            state = new(
                clock.GetUtcNow(), row.GetInt32(0), Time(1),
                row.IsDBNull(3) ? null : new(row.GetInt32(3), Time(4), row.GetInt32(5), row.GetInt32(6), Day(7), row.GetInt32(8)),
                row.IsDBNull(9) ? new() : new(Day(9), row.GetInt32(10)),
                MissionState.Empty with { Day = Day(11), Week = Day(12) });

            DateTimeOffset Time(int i) => row.GetFieldValue<DateTimeOffset>(i);
            DateOnly? Day(int i) => row.IsDBNull(i) ? null : row.GetFieldValue<DateOnly>(i);
        }
        if (!missions) return (state, database);

        var rows = new List<MissionRow>();
        await using (var read = command(Missions))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel))
                rows.Add(new(row.GetString(0), (MissionPeriod)row.GetInt16(1), row.GetFieldValue<DateOnly>(2), row.GetInt32(3), row.GetBoolean(4), row.GetBoolean(5)));
        return (state with { Missions = state.Missions with { Rows = rows } }, database);
    }
}
