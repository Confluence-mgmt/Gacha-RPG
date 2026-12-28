using Game.Config;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Rooms;
using Game.Server.Social;
using Game.Server.WeeklyRaid;
using NpgsqlTypes;

namespace Game.Server.PlayerNames;

/// <summary>
/// Whose name it is that a player sees, from what the answer with the name carried. It finds only what this player can see there at this
/// moment, by the same rules as that answer. Everything else is "nobody", whatever the reason: a child, a block, an account that goes, a name
/// that was changed. So the call tells nothing that the list does not show.
/// </summary>
public sealed class NamePlaces(
    NameBook names, NameTermsNow terms, FriendStore store, SocialPeople people, GuildTerms guilds, GuildStore guild, ArenaNames arena, ArenaRankings masters,
    RaidRanking ranking, RaidBooks raids, RoomKeeper rooms, GameConfig config, TimeProvider clock)
{
    /// <param name="mine">The change of the player who looks.</param>
    /// <returns>Null: nobody with this number and this name is to be seen there. It can be the player too.</returns>
    public async Task<Guid?> FindAsync(Change mine, ReportNameRequest seen)
    {
        IReadOnlyCollection<Guid> there = seen.From switch
        {
            NamePlace.Friends => One(await FriendAsync(mine, seen.EntryId)),
            NamePlace.Guild => One(await GuildAsync(mine, seen.EntryId)),
            NamePlace.Room => await RoomAsync(mine, seen),
            NamePlace.Arena => [.. (await arena.ShownAsync(mine.Command, mine.PlayerId, [seen.EntryId], mine.Cancel)).Values],
            NamePlace.WeeklyRaid => await RaidAsync(mine, seen.Tag),
            NamePlace.ArenaRanking => await masters.ShownAsync(mine.Command, mine.PlayerId, seen.Tag, mine.Cancel),
            _ => throw RefusedException.BadRequest(),
        };
        var named = await names.ReadAsync(mine.Command, there.Where(one => FriendReplies.Tag(one) == seen.Tag), mine.Cancel);
        // Two of one name and one number: one in a million. The order only makes the second look find the same one.
        return named.Where(one => one.Value == seen.Name).Select(one => (Guid?)one.Key).Order().FirstOrDefault();

        static Guid[] One(Guid? found) => found is { } one ? [one] : [];
    }

    /// <summary>As FriendService.GetFriends shows them, and those of the results screen, which come without that page.</summary>
    private async Task<Guid?> FriendAsync(Change mine, Guid entry)
    {
        var (me, now) = (mine.PlayerId, await FriendStore.NowAsync(mine.Command, mine.Cancel));
        if (await store.MetAsync(mine, entry, now) is { } met) return met;
        var rows = await store.ReadAsync(mine.Command, [me], now, mine.Cancel);
        var known = await people.ReadAsync(mine.Command, [me, .. rows.Everybody()], now, mine.Cancel);
        if (known.Closed(me) != null) return null;
        if (rows.Friends.FirstOrDefault(row => row.Id == entry) is { } friend) return known.Open(me, friend.Other(me)) ? friend.Other(me) : null;
        if (rows.WaitingFor(me).FirstOrDefault(ask => ask.Id == entry) is { } waiting) return known.Open(me, waiting.From) ? waiting.From : null;
        // By code there is no name in the list: it would tell that the code belongs to somebody.
        if (rows.SentBy(me).FirstOrDefault(ask => ask.Id == entry) is { } sent) return sent.Code == null ? sent.To : null;
        return rows.Blocks.FirstOrDefault(row => row.Id == entry)?.Other;
    }

    /// <summary>As the page of the own guild shows them.</summary>
    private async Task<Guid?> GuildAsync(Change mine, Guid entry)
    {
        var (me, now) = (mine.PlayerId, await FriendStore.NowAsync(mine.Command, mine.Cancel));
        var found = await FindInGuildAsync(mine, entry, now.AddDays(-guilds.Guild.RequestDays));
        if (found is not { } one) return null;
        var known = await people.ReadAsync(mine.Command, [me, one.Player], now, mine.Cancel);
        if (known.GuildEnds(me) != null) return null;
        if (one.List == "member") return known.GuildEnds(one.Player) == null ? one.Player : null;
        if (!GuildHall.May(one.MyRole, GuildRight.Accept)) return null;
        if (one.List == "invited") return one.Player;
        var asks = await guild.PlayerAsync(mine.Command, one.Player, now, mine.Cancel);
        return asks.Guild == null && known.GuildClosed(one.Player) == null && !(asks.LeftAt?.AddHours(guilds.Guild.LeaveWaitHours) > now) ? one.Player : null;
    }

    private static async Task<(Guid Player, string List, GuildRole MyRole)?> FindInGuildAsync(Change mine, Guid entry, DateTimeOffset oldest)
    {
        await using var find = mine.Command(
            """
            SELECT x.player, x.list, me.role FROM guild_members me JOIN (
                SELECT guild_id, player_id, 'member' FROM guild_members WHERE entry_id = @entry
                UNION ALL SELECT guild_id, player_id, 'asking' FROM guild_requests WHERE id = @entry AND NOT hidden AND NOT taken
                UNION ALL SELECT guild_id, to_id, 'invited' FROM guild_invites WHERE id = @entry AND code IS NULL AND to_id IS NOT NULL AND invited_at > @oldest
            ) AS x (guild, player, list) ON x.guild = me.guild_id WHERE me.player_id = @me
            """);
        find.Parameters.AddWithValue("entry", entry);
        find.Parameters.Add(new("oldest", NpgsqlDbType.TimestampTz) { Value = oldest.UtcDateTime });
        await using var row = await find.ExecuteReaderAsync(mine.Cancel);
        return await row.ReadAsync(mine.Cancel) ? (row.GetGuid(0), row.GetString(1), (GuildRole)row.GetInt16(2)) : null;
    }

    /// <summary>Whoever sits in the same room, and the owner of a borrowed unit: of that one the room knows only the name and the number.</summary>
    private async Task<IReadOnlyCollection<Guid>> RoomAsync(Change mine, ReportNameRequest seen)
    {
        var (seats, owners) = rooms.PeopleWith(mine.PlayerId);
        if (!owners.Contains((seen.Tag, seen.Name)) || terms.Now?.Search(seen.Name) is not { } key) return seats;
        return [.. seats, .. await NameStore.WithAsync(mine.Command, key, seen.Tag, mine.Cancel)];
    }

    private async Task<IReadOnlyCollection<Guid>> RaidAsync(Change mine, int tag)
    {
        var (book, now) = (raids.Of(config), clock.GetUtcNow());
        var weeks = new[] { now, now.AddDays(-7) }.Select(at => book.WeekOf(at).Value).OfType<RaidWeek>().Distinct();
        return await ranking.ShownAsync(mine.Command, mine.PlayerId, [.. weeks], tag, mine.Cancel);
    }
}
