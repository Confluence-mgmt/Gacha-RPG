using Game.Contracts;
using Game.Server.Data;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.PlayerNames;

/// <summary>All open reports of one name of one player.</summary>
/// <param name="First">The oldest of them. It stands for all.</param>
/// <param name="Reporters">Different players: nobody can report one name twice.</param>
/// <param name="IsOld">The player has another name by now, or none.</param>
public sealed record OpenNameReport(Guid First, Guid About, Guid Mark, string Name, int Reporters, IReadOnlyList<NamePlace> From, DateTimeOffset At, bool IsOld);

/// <summary>
/// name_reports, all its SQL but for the pages of the players. A row is written only under the locks of both players, and closed under that
/// of the one it is about.
/// </summary>
public static class NameReports
{
    /// <summary>What support did. Changed: the player had another name by then, and nobody judged the old one.</summary>
    public const string Taken = "taken", Fine = "fine", Changed = "changed";

    /// <summary>For the pages of support.</summary>
    public static string Words(NamePlace place) => place switch
    {
        NamePlace.Friends => "friends",
        NamePlace.Guild => "guild",
        NamePlace.Room => "raid room",
        NamePlace.Arena => "Arena",
        NamePlace.WeeklyRaid => "ranking of the Weekly Raid",
        NamePlace.ArenaRanking => "ranking of the Arena",
        _ => "?",
    };

    /// <summary>The same in SQL, for the column "place".</summary>
    internal static readonly string PlaceSql = $"CASE place {string.Join(" ", Enum.GetValues<NamePlace>().Where(place => place != NamePlace.None).Select(place => $"WHEN {(int)place} THEN '{Words(place)}'"))} END";

    public static async Task<bool> HasAsync(Change mine, Guid about, Guid mark)
    {
        await using var find = mine.Command("SELECT EXISTS (SELECT FROM name_reports WHERE by_id = @me AND about_id = @about AND mark = @mark)");
        find.Parameters.AddWithValue("about", about);
        find.Parameters.AddWithValue("mark", mark);
        return await find.ExecuteScalarAsync(mine.Cancel) is true;
    }

    public static async Task<long> CountAsync(Change mine, DateTimeOffset after)
    {
        await using var count = mine.Command("SELECT count(*) FROM name_reports WHERE by_id = @me AND reported_at > @after");
        count.Parameters.Add(Time("after", after));
        return (long)(await count.ExecuteScalarAsync(mine.Cancel))!;
    }

    /// <summary>
    /// If support has looked at this very name already and found it fine, the report is closed from the start: else a crowd could put the same
    /// name in front of support again and again.
    /// </summary>
    public static async Task AddAsync(Change mine, Guid about, Guid mark, string name, NamePlace from, DateTimeOffset now)
    {
        await using var save = mine.Command(
            """
            INSERT INTO name_reports (by_id, about_id, mark, name, place, reported_at, done_at, result)
            SELECT @me, @about, @mark, @name, @place, @now, CASE WHEN fine THEN @now END, CASE WHEN fine THEN 'fine' END
            FROM (SELECT EXISTS (SELECT FROM name_reports WHERE about_id = @about AND mark = @mark AND result = 'fine')) AS seen (fine)
            """);
        save.Parameters.AddWithValue("about", about);
        save.Parameters.AddWithValue("mark", mark);
        save.Parameters.AddWithValue("name", name);
        save.Parameters.AddWithValue("place", (short)from);
        save.Parameters.Add(Time("now", now));
        await save.ExecuteNonQueryAsync(mine.Cancel);
    }

    /// <summary>
    /// What the most players reported comes first, then the oldest. When there are more than fit, half of the places are for those that wait
    /// the longest: a crowd that reports harmless names can fill the first half, but whatever is reported comes up in its turn.
    /// The rest follows on further pages.
    /// </summary>
    public static async Task<IReadOnlyList<OpenNameReport>> OpenAsync(Func<string, NpgsqlCommand> command, int skip, int most, CancellationToken cancel)
    {
        await using var read = command(
            """
            WITH names AS (
                SELECT about_id, mark, count(*) AS reporters, min(reported_at) AS first FROM name_reports WHERE done_at IS NULL GROUP BY about_id, mark
            ), placed AS (
                SELECT *, row_number() OVER (ORDER BY reporters DESC, first, about_id, mark) AS by_count, row_number() OVER (ORDER BY first, about_id, mark) AS by_age,
                    CASE WHEN count(*) OVER () > @most THEN @most / 2 ELSE @most END AS loud
                FROM names
            ), shown AS (
                SELECT *, row_number() OVER (ORDER BY by_count > loud, CASE WHEN by_count > loud THEN by_age ELSE by_count END) AS at FROM placed ORDER BY at LIMIT @most OFFSET @skip
            )
            SELECT (array_agg(r.id ORDER BY r.number))[1], r.about_id, r.mark, min(r.name), count(*), array_agg(DISTINCT r.place), min(r.reported_at), bool_and(n.name IS NULL OR n.mark <> r.mark)
            FROM shown s JOIN name_reports r ON r.about_id = s.about_id AND r.mark = s.mark AND r.done_at IS NULL LEFT JOIN player_names n ON n.player_id = r.about_id
            GROUP BY s.at, r.about_id, r.mark ORDER BY s.at
            """);
        read.Parameters.AddWithValue("skip", skip);
        read.Parameters.AddWithValue("most", most);
        return await ReadAsync(read, cancel);
    }

    /// <summary>Names, not reports.</summary>
    public static async Task<long> CountOpenAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var count = command("SELECT count(*) FROM (SELECT FROM name_reports WHERE done_at IS NULL GROUP BY about_id, mark) AS names");
        return (long)(await count.ExecuteScalarAsync(cancel))!;
    }

    /// <summary>Found fine, and still the name of that player. The last first, and At is when that was.</summary>
    public static async Task<IReadOnlyList<OpenNameReport>> FineAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel)
    {
        await using var read = command(
            """
            SELECT (array_agg(r.id ORDER BY r.number))[1], r.about_id, r.mark, min(r.name), count(*), array_agg(DISTINCT r.place), min(r.done_at), false
            FROM name_reports r JOIN player_names n ON n.player_id = r.about_id AND n.mark = r.mark AND n.name IS NOT NULL WHERE r.result = 'fine'
            GROUP BY r.about_id, r.mark ORDER BY min(r.done_at) DESC, r.about_id LIMIT @most
            """);
        read.Parameters.AddWithValue("most", most);
        return await ReadAsync(read, cancel);
    }

    private static async Task<IReadOnlyList<OpenNameReport>> ReadAsync(NpgsqlCommand read, CancellationToken cancel)
    {
        var open = new List<OpenNameReport>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel))
            open.Add(new(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), row.GetString(3), (int)row.GetInt64(4), [.. row.GetFieldValue<short[]>(5).Select(place => (NamePlace)place)],
                row.GetFieldValue<DateTimeOffset>(6), row.GetBoolean(7)));
        return open;
    }

    /// <returns>Null: there never was such a report, or it went with an account.</returns>
    public static async Task<(Guid About, Guid Mark, bool IsOpen)?> FindAsync(Func<string, NpgsqlCommand> command, Guid report, CancellationToken cancel)
    {
        await using var find = command("SELECT about_id, mark, done_at IS NULL FROM name_reports WHERE id = @report");
        find.Parameters.AddWithValue("report", report);
        await using var row = await find.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? (row.GetGuid(0), row.GetGuid(1), row.GetBoolean(2)) : null;
    }

    /// <summary>All open ones about this name. When it was taken away, also those that were found fine before: that is not true any more.</summary>
    /// <returns>False: there was none.</returns>
    public static async Task<bool> CloseAsync(Func<string, NpgsqlCommand> command, Guid about, Guid mark, string result, DateTimeOffset now, CancellationToken cancel)
    {
        await using var close = command("UPDATE name_reports SET done_at = @now, result = @result WHERE about_id = @about AND mark = @mark AND (done_at IS NULL OR (@result = 'taken' AND result = 'fine'))");
        close.Parameters.AddWithValue("about", about);
        close.Parameters.AddWithValue("mark", mark);
        close.Parameters.AddWithValue("result", result);
        close.Parameters.Add(Time("now", now));
        return await close.ExecuteNonQueryAsync(cancel) > 0;
    }

    /// <summary>All about this name that were found fine, also those that came after that and were closed from the start.</summary>
    /// <returns>False: there was none.</returns>
    public static async Task<bool> ReopenAsync(Func<string, NpgsqlCommand> command, Guid about, Guid mark, CancellationToken cancel)
    {
        await using var open = command("UPDATE name_reports SET done_at = NULL, result = NULL WHERE about_id = @about AND mark = @mark AND result = 'fine'");
        open.Parameters.AddWithValue("about", about);
        open.Parameters.AddWithValue("mark", mark);
        return await open.ExecuteNonQueryAsync(cancel) > 0;
    }

    private static NpgsqlParameter Time(string name, DateTimeOffset time) => new(name, NpgsqlDbType.TimestampTz) { Value = time.UtcDateTime };
}
