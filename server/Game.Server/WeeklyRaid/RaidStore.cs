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
