using Game.Contracts;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Social;
using Npgsql;
using Feature = Game.Server.Privacy.Feature;

namespace Game.Server.WeeklyRaid;

/// <summary>One player in the ranking of a week.</summary>
/// <param name="At">When it was reached. Of two with the same the earlier one stands first.</param>
public sealed record RaidRank(Guid Player, long Value, DateTimeOffset At);

/// <summary>At the end of a fight the week of each player gets the damage, if it is the best one. RaidStore has the how.</summary>
internal sealed class RaidDamage : IRoomEnds
{
    public string What => "the best damage of the Weekly Raid";

    public Task EndedAsync(Func<string, NpgsqlCommand> command, Guid fight, CancellationToken cancel) => RaidStore.KeepBestAsync(command, fight, cancel);
}

/// <summary>
/// The ranking as one player sees it. Reads only, with one connection. A place is never left out: whoever may not meet this player
/// stands there without a tag, and nobody learns whether that is a child, a block or an account that goes.
/// </summary>
public sealed class RaidRanking(NpgsqlDataSource database, PlayerFriends friends, PlayersWho players, AccessTable access, TimeProvider clock, NameBook names)
{
    private const int First = 100;

    public async Task<WeeklyRaidRanking> ReadAsync(Guid me, RaidWeek week, WeeklyRaidRankingBy by, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        NpgsqlCommand Command(string sql) => new(sql, connection);

        var top = await RaidStore.BestAsync(Command, by, week.Week, First, cancel);
        var mates = (await friends.FriendsAsync(Command, me, cancel)).Values.ToHashSet();
        var near = await RaidStore.OfAsync(Command, by, week.Week, [me, .. mates], cancel);
        var place = 0;
        if (near.FirstOrDefault(one => one.Player == me) is { } mine)
        {
            for (var i = 0; i < top.Count && place == 0; i++) place = top[i].Player == me ? i + 1 : 0;
            // Somebody may have passed since the first look, so it is never one of those that are shown.
            if (place == 0) place = Math.Max(top.Count, await RaidStore.BeforeAsync(Command, by, week.Week, mine, cancel)) + 1;
        }
        else mine = null;
        var shown = await ShownAsync(Command, me, mates, [.. top.Select(one => one.Player).Where(one => one != me && !mates.Contains(one))], cancel);
        var named = await names.ReadAsync(Command, shown, cancel);
        var leaders = await LeadersAsync(Command, shown, cancel);
        return new()
        {
            Boss = week.Boss,
            EndsAtMs = week.EndsAt.ToUnixTimeMilliseconds(),
            Top = [.. top.Select((one, i) => Show(one, i + 1))],
            Me = mine is null ? null : Show(mine, place),
            Friends = [.. near.Select((one, i) => Show(one, i + 1))],
        };

        WeeklyRaidPlace Show(RaidRank one, int at) => new()
        {
            Place = at,
            Tag = shown.Contains(one.Player) ? FriendReplies.Tag(one.Player) : 0,
            Value = one.Value,
            IsMe = one.Player == me,
            IsFriend = mates.Contains(one.Player),
            Name = named.GetValueOrDefault(one.Player, NameBook.None), // of those who are shown alone
            Leader = leaders.GetValueOrDefault(one.Player, ""), // the same
        };
    }

    /// <summary>Who stands first in the first team of each of these. Whoever has no team is not in it.</summary>
    private static async Task<Dictionary<Guid, string>> LeadersAsync(Func<string, NpgsqlCommand> command, IReadOnlyCollection<Guid> players, CancellationToken cancel)
    {
        var leaders = new Dictionary<Guid, string>();
        await using var read = command("SELECT DISTINCT ON (t.player_id) t.player_id, u.unit FROM teams t JOIN units u ON u.player_id = t.player_id AND u.id = t.unit_id WHERE t.player_id = ANY(@players) AND t.team = 1 ORDER BY t.player_id, t.place");
        read.Parameters.AddWithValue("players", players.ToArray());
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) leaders.Add(row.GetGuid(0), row.GetString(1));
        return leaders;
    }

    /// <summary>
    /// Those with this number whom the player may recognise in the rankings of these weeks: for a report of a name, which has nothing else
    /// from there. The player and the friends are always asked about.
    /// </summary>
    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task<IReadOnlyCollection<Guid>> ShownAsync(Func<string, NpgsqlCommand> command, Guid me, RaidWeek[] weeks, int tag, CancellationToken cancel)
    {
        var top = new HashSet<Guid>();
        foreach (var week in weeks)
            foreach (var by in Enum.GetValues<WeeklyRaidRankingBy>())
                top.UnionWith((await RaidStore.BestAsync(command, by, week.Week, First, cancel)).Select(one => one.Player));
        var mates = (await friends.FriendsAsync(command, me, cancel)).Values.ToHashSet();
        var others = top.Where(one => one != me && !mates.Contains(one) && FriendReplies.Tag(one) == tag).ToArray();
        // Nobody can tell by the time whether somebody with this number stands there without it.
        var shown = await ShownAsync(command, me, mates, others.Length > 0 ? others : [Guid.NewGuid()], cancel);
        return [.. shown.Where(one => FriendReplies.Tag(one) == tag)];
    }

    /// <summary>The player, the friends, and of the others those who could come together with this player in a room of strangers now.</summary>
    private async Task<HashSet<Guid>> ShownAsync(Func<string, NpgsqlCommand> command, Guid me, HashSet<Guid> mates, Guid[] others, CancellationToken cancel)
    {
        var shown = new HashSet<Guid>(mates) { me };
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
        shown.UnionWith(others.Where(one => !apart.Contains(one) && who.TryGetValue(me, out var mine) && who.TryGetValue(one, out var other)
            && access.AskWith(Feature.CoopWithStrangers, mine, other, now).Allows(Feature.CoopWithStrangers)));
        return shown;
    }
}
