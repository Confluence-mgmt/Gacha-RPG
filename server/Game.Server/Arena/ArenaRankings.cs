using System.Data;
using Game.Config;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Game.Server.Social;
using Npgsql;
using Feature = Game.Server.Privacy.Feature;

namespace Game.Server.Arena;

/// <summary>
/// The ranking as one player sees it. Reads only, with one connection, and all of an answer from one moment. A place is never left out: whoever may
/// not be shown to this player stands there without a name, and nobody learns whether that is a child, a block or an account that goes.
/// </summary>
public sealed class ArenaRankings(
    NpgsqlDataSource database, ArenaDoor door, RankingRoom room, RankingCounts counts, RankingMarks marks, GameConfig config, PlayersWho players, AccessTable access, NameBook names, TimeProvider clock)
{
    internal const int PageSize = 50, Neighbours = 5;

    /// <summary>So many places can be turned to. Up to here every place is counted anew for every answer.</summary>
    internal const int Most = PageSize * GetArenaRankingRequest.MostPages;

    /// <param name="Before">The rating with which the week began. Null: not in the ranking then.</param>
    private sealed record Line(Guid Player, int Rating, int Place, int? Before, string Portrait);

    /// <summary>The ranked Masters of the running season. The index arena_players_ranked has these columns and no others.</summary>
    private const string Running = "FROM arena_players WHERE season = @season AND ranked";

    private const string Table = "FROM arena_tables WHERE season = @season";

    public async Task<ArenaRanking> ReadAsync(Guid me, GetArenaRankingRequest asked, CancellationToken cancel)
    {
        if (asked.Page is < 0 or >= GetArenaRankingRequest.MostPages) throw RefusedException.BadRequest();
        var terms = door.Enter();
        var (book, calendar, now) = (new ArenaBook(terms.Rules), new SeasonCalendar(terms.Rules.DayStartsAtUtcHour), clock.GetUtcNow());
        var season = calendar.SeasonOf(now) - (asked.LastSeason ? 1 : 0);
        if (asked.Season != 0 && asked.Season != season) throw new RefusedException(Grpc.Core.StatusCode.FailedPrecondition, ArenaErrorCodes.RankingOver);

        var (year, month) = calendar.MonthOf(season);
        var answer = new ArenaRanking { Season = season, Year = year, Month = month, EndsAtMs = calendar.EndOf(season).ToUnixTimeMilliseconds(), WinsNeeded = terms.Rules.SeasonMinWins };
        using var place = await room.EnterAsync(cancel);
        await using var connection = await database.OpenConnectionAsync(cancel);
        // One picture for all that follows. Fights go on meanwhile, and nobody waits for anybody.
        await using var moment = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, cancel);
        NpgsqlCommand Command(string sql) => new(sql, connection, moment);

        RatingCounts? week = null;
        if (asked.LastSeason)
        {
            if (await MastersAsync(Command, season, cancel) is not { } masters)
            {
                // A season in which nobody was a Master, as the one before the Arena opened, never gets a table to wait for: nobody stood in it.
                answer.NotReady = await HasMastersAsync(Command, season, cancel);
                return answer;
            }
            answer.Masters = masters;
        }
        else
        {
            answer.Masters = (await counts.NowAsync(Command, season, cancel)).All;
            if (book.WeekOf(season, now) is { } start && (week = await counts.WeekAsync(Command, start, cancel)) != null) answer.MovesSinceMs = start.ToUnixTimeMilliseconds();
        }
        var began = book.WeekOf(season, now);
        IReadOnlyList<Line> page;
        if (asked.After is { Length: > 0 } sent)
        {
            if (await marks.OpenAsync(Command, sent, me, season, asked.LastSeason, cancel) is not { } mark || mark.Page + 1 != asked.Page) throw RefusedException.BadRequest();
            page = await AfterAsync(Command, asked.LastSeason, season, began, mark, cancel);
        }
        else page = await PageAsync(Command, asked.LastSeason, season, began, asked.Page * PageSize, cancel);
        var near = asked.Page == 0 ? await NearAsync(Command, asked.LastSeason, season, began, me, cancel) : [];

        var shown = await ShownAsync(Command, me, [.. page.Concat(near).Select(line => line.Player).Distinct()], cancel);
        var named = await names.ReadAsync(Command, shown, cancel);
        answer.More = page.Count > PageSize && asked.Page + 1 < GetArenaRankingRequest.MostPages;
        if (answer.More)
        {
            var end = page[PageSize - 1];
            answer.Next = await marks.CloseAsync(Command, new(asked.Page, asked.LastSeason ? end.Place : end.Rating, end.Player), me, season, asked.LastSeason, cancel);
        }
        answer.Places = [.. page.Take(PageSize).Select(Show)];
        answer.Near = [.. near.Select(Show)];
        answer.Me = Array.Find(answer.Near, line => line.IsMe);
        answer.Masters = Math.Max(answer.Masters, answer.Places.Concat(answer.Near).Select(line => line.Place).DefaultIfEmpty().Max());
        return answer;

        ArenaRankingPlace Show(Line line)
        {
            var known = shown.Contains(line.Player);
            return new()
            {
                Place = line.Place,
                Rating = line.Rating,
                IsMe = line.Player == me,
                Tag = known ? FriendReplies.Tag(line.Player) : 0,
                Name = named.GetValueOrDefault(line.Player, NameBook.None), // of those who are shown alone
                Portrait = known && config.Tables.UnitTable.TryFindById(line.Portrait, out _) ? line.Portrait : "",
                PlaceBefore = week != null && line.Before is { } before ? week.PlaceOf(before) : 0,
            };
        }
    }

    /// <summary>
    /// Those with this number whom the player may recognise in the ranking of this season or the last one, on any page: for a report of a name, which
    /// has nothing else from there.
    /// </summary>
    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task<IReadOnlyCollection<Guid>> ShownAsync(Func<string, NpgsqlCommand> command, Guid me, int tag, CancellationToken cancel)
    {
        if (door.Terms is not { } terms) return [];
        var running = new SeasonCalendar(terms.Rules.DayStartsAtUtcHour).SeasonOf(clock.GetUtcNow());
        var there = new HashSet<Guid>();
        await using (var read = command(
            $"""
            (SELECT player_id {Running} ORDER BY rating DESC, player_id DESC LIMIT @most)
            UNION ALL (SELECT player_id {Table.Replace("@season", "@season - 1", StringComparison.Ordinal)} ORDER BY place, player_id LIMIT @most)
            """))
        {
            read.Parameters.AddWithValue("season", running);
            read.Parameters.AddWithValue("most", Most);
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) there.Add(row.GetGuid(0));
        }
        foreach (var last in new[] { false, true }) there.UnionWith((await NearAsync(command, last, last ? running - 1 : running, null, me, cancel)).Select(line => line.Player));
        var others = there.Where(one => FriendReplies.Tag(one) == tag).ToArray();
        // Nobody can tell by the time whether somebody with this number stands there without a name.
        return [.. (await ShownAsync(command, me, others.Length > 0 ? others : [Guid.NewGuid()], cancel)).Where(one => there.Contains(one))];
    }

    /// <returns>Null: there is no table yet.</returns>
    private static async Task<int?> MastersAsync(Func<string, NpgsqlCommand> command, int season, CancellationToken cancel)
    {
        await using var read = command("SELECT masters FROM arena_seasons WHERE season = @season");
        read.Parameters.AddWithValue("season", season);
        return await read.ExecuteScalarAsync(cancel) as int?;
    }

    /// <summary>No Master leaves a season before its table is there. Each has a defense, because nobody fights without one, and so the index arena_players_by_rating has them all.</summary>
    private static async Task<bool> HasMastersAsync(Func<string, NpgsqlCommand> command, int season, CancellationToken cancel)
    {
        await using var read = command("SELECT EXISTS (SELECT FROM arena_players WHERE season = @season AND class = 2 AND power > 0)");
        read.Parameters.AddWithValue("season", season);
        return await read.ExecuteScalarAsync(cancel) is true;
    }

    /// <summary>One line more than a page has, to know whether there is another page.</summary>
    private static async Task<IReadOnlyList<Line>> PageAsync(Func<string, NpgsqlCommand> command, bool last, int season, DateTimeOffset? week, int skip, CancellationToken cancel)
    {
        await using var read = command(last
            ? $"""
              SELECT t.player_id, t.rating, t.place, NULL::integer, p.defense -> 0 ->> 'Kind'
              FROM (SELECT player_id, rating, place {Table} ORDER BY place, player_id OFFSET @skip LIMIT @most) t LEFT JOIN arena_players p USING (player_id)
              ORDER BY t.place, t.player_id
              """
            : $"""
              SELECT player_id, rating, t.place, {ArenaStore.WeekRating}, defense -> 0 ->> 'Kind'
              FROM (SELECT player_id, rank() OVER (ORDER BY rating DESC)::integer AS place {Running} ORDER BY rating DESC, player_id DESC OFFSET @skip LIMIT @most) t JOIN arena_players p USING (player_id)
              ORDER BY rating DESC, player_id DESC
              """);
        Fill(read, season, week);
        read.Parameters.AddWithValue("skip", skip);
        read.Parameters.AddWithValue("most", PageSize + 1);
        return await LinesAsync(read, cancel);
    }

    /// <summary>
    /// The same, from right behind this line on: keyset pagination, as the documentation of Postgres on LIMIT and use-the-index-luke.com advise
    /// it. The line itself need not be there any more.
    /// </summary>
    private async Task<IReadOnlyList<Line>> AfterAsync(Func<string, NpgsqlCommand> command, bool last, int season, DateTimeOffset? week, RankingMark mark, CancellationToken cancel)
    {
        await using var read = command(last
            ? $"""
              SELECT t.player_id, t.rating, t.place, NULL::integer, p.defense -> 0 ->> 'Kind'
              FROM (SELECT player_id, rating, place {Table} AND (place, player_id) > (@value, @player) ORDER BY place, player_id LIMIT @most) t LEFT JOIN arena_players p USING (player_id)
              ORDER BY t.place, t.player_id
              """
            // Whoever has the points of that last line shares the place with it. All others: so many stand above the page, and then as on it.
            : $"""
              SELECT player_id, rating, (CASE WHEN rating = @value THEN 1 + (SELECT count(*) FROM (SELECT {Running} AND rating > @value LIMIT @far) AS better)
                  ELSE t.on_page + (SELECT count(*) FROM (SELECT {Running} AND (rating, player_id) >= (@value, @player) LIMIT @far) AS above) END)::integer, {ArenaStore.WeekRating}, defense -> 0 ->> 'Kind'
              FROM (SELECT player_id, rank() OVER (ORDER BY rating DESC) AS on_page {Running} AND (rating, player_id) < (@value, @player) ORDER BY rating DESC, player_id DESC LIMIT @most) t
              JOIN arena_players p USING (player_id) ORDER BY rating DESC, player_id DESC
              """);
        // Many can have come above since the mark was made. Behind so many the numbers of some seconds ago do, as for the neighbours.
        const int Far = 2 * Most;
        Fill(read, season, week);
        read.Parameters.AddWithValue("value", mark.Value);
        read.Parameters.AddWithValue("player", mark.Player);
        read.Parameters.AddWithValue("most", PageSize + 1);
        if (!last) read.Parameters.AddWithValue("far", Far);
        var page = await LinesAsync(read, cancel);
        if (last || page.All(line => line.Place <= Far)) return page;
        var all = await counts.NowAsync(command, season, cancel);
        return [.. page.Select(line => line.Place <= Far ? line : line with { Place = Math.Max(Far + 1, all.PlaceOf(line.Rating)) })];
    }

    /// <summary>The player and the nearest above and below. Empty: the player is not in it.</summary>
    private async Task<IReadOnlyList<Line>> NearAsync(Func<string, NpgsqlCommand> command, bool last, int season, DateTimeOffset? week, Guid me, CancellationToken cancel)
    {
        if (last)
        {
            await using var kept = command(
                $"""
                WITH me AS (SELECT place, player_id {Table} AND player_id = @me), near AS (
                    SELECT place, player_id FROM me
                    UNION ALL (SELECT place, player_id {Table} AND (place, player_id) < (SELECT place, player_id FROM me) ORDER BY place DESC, player_id DESC LIMIT @most)
                    UNION ALL (SELECT place, player_id {Table} AND (place, player_id) > (SELECT place, player_id FROM me) ORDER BY place, player_id LIMIT @most))
                SELECT t.player_id, t.rating, t.place, NULL::integer, p.defense -> 0 ->> 'Kind'
                FROM near n JOIN arena_tables t ON t.season = @season AND t.player_id = n.player_id LEFT JOIN arena_players p ON p.player_id = t.player_id ORDER BY t.place, t.player_id
                """);
            Fill(kept, season, week);
            kept.Parameters.AddWithValue("me", me);
            kept.Parameters.AddWithValue("most", Neighbours);
            return await LinesAsync(kept, cancel);
        }

        await using var read = command(
            $"""
            WITH me AS (SELECT rating, player_id {Running} AND player_id = @me), near AS (
                SELECT player_id FROM me
                UNION ALL (SELECT player_id {Running} AND (rating, player_id) > (SELECT rating, player_id FROM me) ORDER BY rating, player_id LIMIT @most)
                UNION ALL (SELECT player_id {Running} AND (rating, player_id) < (SELECT rating, player_id FROM me) ORDER BY rating DESC, player_id DESC LIMIT @most))
            SELECT p.player_id, p.rating, (SELECT count(*)::integer FROM (SELECT {Running} AND rating > p.rating LIMIT @far) AS better), {ArenaStore.WeekRating}, p.defense -> 0 ->> 'Kind'
            FROM near JOIN arena_players p USING (player_id) ORDER BY p.rating DESC, p.player_id DESC
            """);
        Fill(read, season, week);
        read.Parameters.AddWithValue("me", me);
        read.Parameters.AddWithValue("most", Neighbours);
        read.Parameters.AddWithValue("far", Most);
        var near = await LinesAsync(read, cancel);
        if (near.Count == 0) return near;
        // Counted up to the last place that can be turned to. Behind it the numbers of some seconds ago do, but nobody comes out among those by them.
        var all = near[^1].Place >= Most ? await counts.NowAsync(command, season, cancel) : null;
        return [.. near.Select(line => line with { Place = line.Place < Most ? line.Place + 1 : Math.Max(Most + 1, all!.PlaceOf(line.Rating)) })];
    }

    private static void Fill(NpgsqlCommand read, int season, DateTimeOffset? week)
    {
        read.Parameters.AddWithValue("season", season);
        read.Parameters.Add(new("week", NpgsqlTypes.NpgsqlDbType.TimestampTz) { Value = (object?)week?.ToUniversalTime() ?? DBNull.Value });
    }

    private static async Task<IReadOnlyList<Line>> LinesAsync(NpgsqlCommand read, CancellationToken cancel)
    {
        await using var row = await read.ExecuteReaderAsync(cancel);
        var lines = new List<Line>();
        while (await row.ReadAsync(cancel))
            lines.Add(new(row.GetGuid(0), row.GetInt32(1), row.GetInt32(2), row.IsDBNull(3) ? null : row.GetInt32(3), row.IsDBNull(4) ? "" : row.GetString(4)));
        return lines;
    }

    /// <summary>
    /// The player, and of the others those who may have a public name and whom this player could meet in a room of strangers now, and none blocked the other.
    /// Asked anew for every answer, so whoever is deleted, blocked or a child by now is gone from the next one.
    /// </summary>
    private async Task<IReadOnlyCollection<Guid>> ShownAsync(Func<string, NpgsqlCommand> command, Guid me, Guid[] all, CancellationToken cancel)
    {
        var others = all.Where(one => one != me).ToArray();
        var shown = all.Where(one => one == me).ToHashSet();
        if (others.Length == 0) return shown;
        var apart = new HashSet<Guid>();
        await using (var read = command("SELECT other_id FROM friend_blocks WHERE player_id = @me AND other_id = ANY(@others) UNION ALL SELECT player_id FROM friend_blocks WHERE other_id = @me AND player_id = ANY(@others)"))
        {
            read.Parameters.AddWithValue("me", me);
            read.Parameters.AddWithValue("others", others);
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) apart.Add(row.GetGuid(0));
        }
        var (who, now) = (await players.ReadAsync(command, [me, .. others], cancel), clock.GetUtcNow());
        shown.UnionWith(others.Where(one => !apart.Contains(one)
            && access.AskWith(Feature.CoopWithStrangers, who[me], who[one], now).Allows(Feature.CoopWithStrangers)
            && access.Ask(Feature.NameChoice, who[one], now).Allows(Feature.NameChoice)));
        return shown;
    }
}
