using Game.Server.Data;
using Game.Server.Social;
using Npgsql;

namespace Game.Server.Arena;

/// <summary>Who of the other players could be fought. It only reads. Whether somebody is fair is for the rules, here is only what keeps the search short.</summary>
public sealed class ArenaRivals(IPlayersWho who, PlayerFriends friends)
{
    /// <summary>So many are drawn for a list. More than on any list, because some fall out in the rules.</summary>
    internal const int Drawn = 60;

    /// <summary>Up to so many fair ones all of them are looked at. With more the search begins anywhere among all players.</summary>
    internal const int Few = 2_000;

    private const string Fields = "a.player_id, a.class, a.season, a.power, a.rating, a.seen_at, a.defense_copy, a.lost_count, a.lost_at";

    // Whoever blocks or is blocked stays out, and the same later at the start.
    private const string NotBlocked = "NOT EXISTS (SELECT FROM friend_blocks b WHERE (b.player_id, b.other_id) IN ((@me, a.player_id), (a.player_id, @me)))";

    /// <param name="power">Of the best team of the player.</param>
    public async Task<IReadOnlyList<Candidate>> DrawAsync(Change change, ArenaRules rules, ArenaState me, long power, DateTimeOffset now)
    {
        var master = me.Class == ArenaClass.Master;
        // Both ends one wider than the rule, which decides.
        var (low, high) = master
            ? ((long)me.Rating!.Value - rules.RatingRange, (long)me.Rating.Value + rules.RatingRange)
            : (Part(power, rules.LowestPowerBp) - 1, Part(power, rules.HighestPowerBp) + 1);
        var near = master ? "a.class = 2 AND a.power > 0 AND a.rating BETWEEN @low AND @high" : "a.power > 0 AND a.power BETWEEN @low AND @high";
        var fits = $"""
            a.season = @season AND {near} AND a.player_id <> ALL(@out) AND a.seen_at >= @idle
                AND (a.lost_count IS NULL OR a.lost_count < @most_lost OR a.lost_at <= @rested)
            """;

        // Few of them: all are looked at, and each has the same chance.
        var drawn = await ReadAsync(
            $"""
            WITH fair AS MATERIALIZED (SELECT {Fields} FROM arena_players a WHERE {fits} LIMIT @few), many AS (SELECT count(*) = @few AS yes FROM fair)
            SELECT {Fields} FROM fair a WHERE NOT (SELECT yes FROM many) AND {NotBlocked} ORDER BY random() LIMIT @drawn
            """);
        if (drawn.Count == 0)
        {
            // Many, or nobody. So many stand in the index of "shuffle" side by side that the first ones after any point are found soon.
            drawn = await ReadAsync(
                $"""
                WITH many AS MATERIALIZED (SELECT count(*) = @few AS yes FROM (SELECT FROM arena_players a WHERE {fits} LIMIT @few) f), start AS MATERIALIZED (SELECT (random() * 9e18)::bigint AS at)
                (SELECT {Fields} FROM arena_players a WHERE (SELECT yes FROM many) AND {fits} AND a.shuffle >= (SELECT at FROM start) AND {NotBlocked} ORDER BY a.season, a.shuffle LIMIT @drawn)
                UNION ALL
                (SELECT {Fields} FROM arena_players a WHERE (SELECT yes FROM many) AND {fits} AND a.shuffle < (SELECT at FROM start) AND {NotBlocked} ORDER BY a.season, a.shuffle LIMIT @drawn)
                LIMIT @drawn
                """);
        }
        var known = await who.ReadAsync(change.Command, [.. drawn.Select(one => one.Player)], change.Cancel);
        return [.. drawn.Where(one => !Leaves(known, one.Player))];

        async Task<IReadOnlyList<Candidate>> ReadAsync(string sql)
        {
            await using var read = change.Command(sql);
            read.Parameters.AddWithValue("season", me.Season);
            read.Parameters.AddWithValue("low", low);
            read.Parameters.AddWithValue("high", high);
            read.Parameters.AddWithValue("out", me.Met.Where(met => !met.With.IsHouse).Select(met => met.With.Player!.Value).Append(me.Player).ToArray());
            read.Parameters.AddWithValue("idle", now.AddDays(-rules.MostIdleDays).ToUniversalTime());
            read.Parameters.AddWithValue("most_lost", rules.MostLostDefenses);
            read.Parameters.AddWithValue("rested", now.AddMilliseconds(-rules.LostDefenseRestMs).ToUniversalTime());
            read.Parameters.AddWithValue("few", Few);
            read.Parameters.AddWithValue("drawn", Drawn);
            await using var row = await read.ExecuteReaderAsync(change.Cancel);
            var list = new List<Candidate>();
            while (await row.ReadAsync(change.Cancel)) list.Add(One(row));
            return list;
        }
    }

    /// <summary>
    /// Asked again at the start. The age of the two does not matter: they do not meet, cannot write to each other, and the list
    /// says nothing about who somebody is.
    /// </summary>
    public async Task<bool> MayMeetAsync(Change change, Guid other) =>
        !await friends.IsBlockedAsync(change.Command, change.PlayerId, other, change.Cancel)
        && !Leaves(await who.ReadAsync(change.Command, [other], change.Cancel), other);

    /// <summary>From the moment the deletion of the account was asked for.</summary>
    private static bool Leaves(IReadOnlyDictionary<Guid, Privacy.Who> known, Guid player) =>
        known.TryGetValue(player, out var one) && (one.Deletion.IsRunning || one.Deletion.IsDone);

    private static long Part(long power, int bp) => (long)Int128.Min(long.MaxValue / 2, (Int128)power * bp / ArenaRules.Whole);

    private static Candidate One(NpgsqlDataReader row) => new(
        row.GetGuid(0), (ArenaClass)row.GetInt16(1), row.GetInt32(2), row.GetInt64(3), row.IsDBNull(4) ? null : row.GetInt32(4), row.GetFieldValue<DateTimeOffset>(5), row.GetInt32(6),
        row.IsDBNull(7) ? null : new(row.GetInt32(7), row.GetFieldValue<DateTimeOffset>(8)));
}
