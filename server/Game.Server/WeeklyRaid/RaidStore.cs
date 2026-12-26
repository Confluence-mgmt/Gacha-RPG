using Game.Contracts;
using Game.Server.Data;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.WeeklyRaid;

/// <summary>The only SQL for the tables of 0014_weekly_raid.sql, but for the housekeeping in RaidCleanup. All of a player is under the player's lock.</summary>
internal static class RaidStore
{
    /// <summary>One entry for each player of the fight, in the change of the host. They are new, so nobody waits for them.</summary>
    public static async Task BeginAsync(Change change, RaidBegin begin)
    {
        await using var write = change.Command("INSERT INTO weekly_raid_fights (fight_id, player_id, week, raid, rules) SELECT @fight, player, @week, @raid, @rules FROM unnest(@players) AS player ORDER BY player");
        write.Parameters.AddWithValue("fight", begin.Entries[0].Fight);
        write.Parameters.AddWithValue("players", begin.Entries.Select(entry => entry.Player).ToArray());
        write.Parameters.AddWithValue("week", begin.Week);
        write.Parameters.AddWithValue("raid", begin.Entries[0].Raid);
        write.Parameters.AddWithValue("rules", begin.Rules.Select(rule => rule.Id).ToArray());
        await write.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>Marks the fight as paid for the player of the change, and gives what was written down when it began.</summary>
    /// <returns>Null: there is none, or it was paid before.</returns>
    public static async Task<RaidEntry?> SettleAsync(Change change, Guid fight)
    {
        await using var write = change.Command("UPDATE weekly_raid_fights SET paid_at = clock_timestamp() WHERE fight_id = @fight AND player_id = @me AND paid_at IS NULL RETURNING week, raid");
        write.Parameters.AddWithValue("fight", fight);
        await using var row = await write.ExecuteReaderAsync(change.Cancel);
        return await row.ReadAsync(change.Cancel) ? new(fight, change.PlayerId, row.GetFieldValue<DateOnly>(0), row.GetString(1), IsSettled: false) : null;
    }

    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    public static async Task<RaidState> LoadAsync(Func<string, NpgsqlCommand> command, Guid player, DateOnly week, CancellationToken cancel)
    {
        await using var read = command(
            """
            SELECT coalesce(w.wins, 0), coalesce(w.crystals, 0), ARRAY(SELECT frame FROM weekly_raid_frames WHERE player_id = @me ORDER BY got_at, frame)
            FROM (SELECT) AS one LEFT JOIN weekly_raid_weeks w ON w.player_id = @me AND w.week = @week
            """);
        read.Parameters.AddWithValue("week", week);
        await using var row = await read.ExecuteReaderAsync(cancel);
        await row.ReadAsync(cancel);
        return new(player, week, row.GetInt32(0), row.GetInt64(1), row.GetFieldValue<string[]>(2).ToHashSet(StringComparer.Ordinal));
    }

    /// <param name="wonAt">When the fight ended. A win that is paid late does not make the last one later.</param>
    public static async Task SaveAsync(Change change, RaidState state, string? newFrame, DateTimeOffset wonAt)
    {
        await using (var save = change.Command(
            """
            INSERT INTO weekly_raid_weeks AS old (player_id, week, wins, crystals, last_win_at) VALUES (@me, @week, @wins, @crystals, @at)
            ON CONFLICT (player_id, week) DO UPDATE SET wins = excluded.wins, crystals = excluded.crystals, last_win_at = greatest(old.last_win_at, excluded.last_win_at)
            """))
        {
            save.Parameters.AddWithValue("week", state.Week);
            save.Parameters.AddWithValue("wins", state.Wins);
            save.Parameters.AddWithValue("crystals", state.Crystals);
            save.Parameters.AddWithValue("at", wonAt.ToUniversalTime());
            await save.ExecuteNonQueryAsync(change.Cancel);
        }
        if (newFrame is null) return;
        await using var add = change.Command("INSERT INTO weekly_raid_frames (player_id, frame) VALUES (@me, @frame)");
        add.Parameters.AddWithValue("frame", newFrame);
        await add.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>
    /// For the ranking: the best damage of everybody in this fight, in the week in which it began. In the transaction of the end, under
    /// nobody's lock: the rows go in the order of the players, and whoever pays an older win at this moment holds one of them for a moment.
    /// It looks at all fights of that week, so it also finds one that was missed before, and a second time changes nothing.
    /// </summary>
    public static async Task KeepBestAsync(Func<string, NpgsqlCommand> command, Guid fight, CancellationToken cancel)
    {
        await using var write = command(
            """
            INSERT INTO weekly_raid_weeks AS old (player_id, week, wins, crystals, best_damage, best_damage_at)
            SELECT me.player_id, me.week, 0, 0, best.damage, best.ended_at
            FROM room_fighters here JOIN weekly_raid_fights me ON me.player_id = here.player_id AND me.fight_id = here.fight_id, LATERAL (
                SELECT p.damage, f.ended_at FROM weekly_raid_fights e JOIN room_fighters p ON p.fight_id = e.fight_id AND p.player_id = e.player_id JOIN room_fights f ON f.id = e.fight_id
                WHERE e.player_id = me.player_id AND e.week = me.week AND p.damage > 0 ORDER BY p.damage DESC, f.ended_at LIMIT 1) AS best
            WHERE here.fight_id = @fight AND EXISTS (SELECT FROM logins WHERE player_id = me.player_id)
            ORDER BY me.player_id
            ON CONFLICT (player_id, week) DO UPDATE SET best_damage = excluded.best_damage, best_damage_at = excluded.best_damage_at
            WHERE excluded.best_damage > coalesce(old.best_damage, 0)
            """);
        write.Parameters.AddWithValue("fight", fight);
        await write.ExecuteNonQueryAsync(cancel);
    }

    /// <summary>The first ones of a week.</summary>
    public static async Task<IReadOnlyList<RaidRank>> BestAsync(
        Func<string, NpgsqlCommand> command, WeeklyRaidRankingBy by, DateOnly week, int most, CancellationToken cancel)
    {
        var (value, at) = ColumnsOf(by);
        // With the name of the table: a bare "wins" in ORDER BY would be the wins::bigint of the list, which no index has.
        await using var read = command(
            $"SELECT w.player_id, w.{value}::bigint, w.{at} FROM weekly_raid_weeks w WHERE w.week = @week AND w.{value} > 0 ORDER BY w.{value} DESC, w.{at}, w.player_id LIMIT @most");
        read.Parameters.AddWithValue("week", week);
        read.Parameters.AddWithValue("most", most);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var found = new List<RaidRank>();
        while (await row.ReadAsync(cancel)) found.Add(new(row.GetGuid(0), row.GetInt64(1), row.GetFieldValue<DateTimeOffset>(2)));
        return found;
    }

    /// <summary>These few in a week, in the same order. Whoever has nothing is missing.</summary>
    public static async Task<IReadOnlyList<RaidRank>> OfAsync(Func<string, NpgsqlCommand> command, WeeklyRaidRankingBy by, DateOnly week, IReadOnlyCollection<Guid> players, CancellationToken cancel)
    {
        var (value, at) = ColumnsOf(by);
        // Nothing but the primary key in the condition. With "> 0" the indexes of the ranking would come into question too, and on a Monday,
        // before Postgres has counted anew, it takes the week for empty and walks all of it.
        await using var read = command($"SELECT player_id, {value}::bigint, {at} FROM weekly_raid_weeks WHERE week = @week AND player_id = ANY(@players)");
        read.Parameters.AddWithValue("week", week);
        read.Parameters.AddWithValue("players", players.ToArray());
        await using var row = await read.ExecuteReaderAsync(cancel);
        var found = new List<RaidRank>();
        while (await row.ReadAsync(cancel))
            if (!row.IsDBNull(1) && row.GetInt64(1) > 0) found.Add(new(row.GetGuid(0), row.GetInt64(1), row.GetFieldValue<DateTimeOffset>(2)));
        return [.. found.OrderByDescending(one => one.Value).ThenBy(one => one.At).ThenBy(one => one.Player)];
    }

    /// <summary>How many of that week stand before this one, in the same order.</summary>
    public static async Task<int> BeforeAsync(Func<string, NpgsqlCommand> command, WeeklyRaidRankingBy by, DateOnly week, RaidRank one, CancellationToken cancel)
    {
        var (value, at) = ColumnsOf(by);
        await using var read = command(
            $"""
            SELECT ((SELECT count(*) FROM weekly_raid_weeks WHERE week = @week AND {value} > @value)
                + (SELECT count(*) FROM weekly_raid_weeks WHERE week = @week AND {value} = @value AND {value} > 0 AND ({at}, player_id) < (@at, @one)))::integer
            """);
        read.Parameters.AddWithValue("week", week);
        read.Parameters.AddWithValue("value", one.Value);
        read.Parameters.AddWithValue("at", one.At);
        read.Parameters.AddWithValue("one", one.Player);
        return (int)(await read.ExecuteScalarAsync(cancel))!;
    }

    private static (string Value, string At) ColumnsOf(WeeklyRaidRankingBy by) => by switch
    {
        WeeklyRaidRankingBy.Damage => ("best_damage", "best_damage_at"),
        WeeklyRaidRankingBy.Wins => ("wins", "last_win_at"),
        _ => throw new ArgumentOutOfRangeException(nameof(by), by, "nothing to rank by"),
    };

    /// <summary>A raid that somebody has begun in this week, although it is none of these. Null: none.</summary>
    public static async Task<string?> OtherOfWeekAsync(NpgsqlDataSource database, DateOnly week, DateTimeOffset start, IEnumerable<string> raids, CancellationToken cancel)
    {
        await using var read = database.CreateCommand("SELECT raid FROM weekly_raid_fights WHERE begun_at >= @start AND week = @week AND raid <> ALL(@raids) LIMIT 1");
        read.Parameters.AddWithValue("start", start.ToUniversalTime());
        read.Parameters.AddWithValue("week", week);
        read.Parameters.Add(new("raids", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = raids.ToArray() });
        return (string?)await read.ExecuteScalarAsync(cancel);
    }
}
