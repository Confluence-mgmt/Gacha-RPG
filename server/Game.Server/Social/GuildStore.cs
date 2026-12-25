using System.Text.Json;
using Game.Server.Hosting;
using Microsoft.Extensions.Options;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.Social;

public sealed record GuildMemberRow(Guid Player, Guid Guild, Guid Entry, GuildRole Role, DateTimeOffset JoinedAt, DateTimeOffset Seen, PlayerWeek? Week);

/// <param name="Player">Null: nobody has the code.</param>
/// <param name="Code">Null: from a list.</param>
public sealed record GuildInviteRow(Guid Id, Guid Guild, Guid? Player, string? Code, Guid By, DateTimeOffset At, bool Hidden, bool Dead);

public sealed record GuildRequestRow(Guid Id, Guid Guild, Guid Player, DateTimeOffset At, bool Hidden, bool Taken);

public sealed record GuildRemovalRow(Guid Guild, Guid Player, DateTimeOffset At, DateOnly Day);

public sealed record GuildWinRow(Guid Guild, Guid Player, Guid Fight, DateTimeOffset At);

/// <summary>One guild with everything in it, as it is saved.</summary>
public sealed record GuildRow(Guid Id, string Name, string About, bool Open, Guid Mark, DateTimeOffset EditFrom, GuildWeek? Goal)
{
    public IReadOnlyList<GuildMemberRow> Members { get; init; } = [];

    public IReadOnlyList<GuildInviteRow> Invites { get; init; } = [];

    public IReadOnlyList<GuildRequestRow> Requests { get; init; } = [];

    public IReadOnlyList<GuildRemovalRow> Removals { get; init; } = [];

    /// <summary>Won and not counted yet, the first one first.</summary>
    public IReadOnlyList<GuildWinRow> Wins { get; init; } = [];

    public IEnumerable<Guid> Everybody() => Members.Select(member => member.Player).Concat(Requests.Select(request => request.Player));
}

/// <summary>What the player has to do with guilds. Without a row all of it is empty.</summary>
public sealed record GuildPlayerRow(Guid Player, Guid? Guild, DateTimeOffset? LeftAt, PlayerWeek? Week, int RequestsSent, int InvitesWaiting);

/// <summary>
/// The only place with SQL that writes the tables of 0018_guilds.sql. Every call takes the maker of commands, so that a page, a
/// change of a player and a job read a guild in the same way.
/// </summary>
public sealed class GuildStore(GuildTerms terms, IOptions<ServerSettings> server)
{
    private const string WeekColumns = "week, wins, paid";

    /// <summary>Not from somebody whom the player blocked, also when the block came later.</summary>
    private const string Shown = "NOT i.hidden AND i.invited_at > @oldest AND NOT EXISTS (SELECT FROM friend_blocks b WHERE b.player_id = i.to_id AND b.other_id = i.by_id)";

    /// <summary>A raid that was lost, that is counted, or whose guild is closed. Never one that still waits to be counted.</summary>
    private const string NoUse = "(w.won_at IS NULL OR w.counted_at IS NOT NULL OR g.closed_at IS NOT NULL)";

    /// <summary>The last sign of a member, with @hours of a session. The last login is so long before the session ends. Whoever plays logs in every day.</summary>
    private static string SeenLast(string member, string book) =>
        $"greatest({member}.joined_at, {book}.seen_at, (SELECT max(l.session_expires_at) FROM logins l WHERE l.player_id = {member}.player_id) - make_interval(hours => @hours))";

    /// <summary>The one lock of a guild. After friend_books, never before.</summary>
    /// <returns>False: there is no such guild, or not any more.</returns>
    public static async Task<bool> LockAsync(Func<string, NpgsqlCommand> command, Guid guild, CancellationToken cancel) =>
        await OneAsync(command, "SELECT 1 FROM guilds WHERE id = @id AND closed_at IS NULL FOR NO KEY UPDATE", cancel, new NpgsqlParameter("id", guild)) != null;

    /// <summary>
    /// For an account that goes: its own lock, then all guilds that have a row with it, in their order. The only place that holds
    /// more than one, and whoever holds one waits for no second.
    /// </summary>
    /// <param name="command">With @me.</param>
    public static async Task LockAllOfAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await RunAsync(command, "SELECT 1 FROM friend_books WHERE player_id = @me FOR UPDATE", cancel);
        await RunAsync(command,
            """
            SELECT 1 FROM guilds WHERE id IN (
                SELECT guild_id FROM guild_members WHERE player_id = @me UNION SELECT guild_id FROM guild_invites WHERE @me IN (to_id, by_id)
                UNION SELECT guild_id FROM guild_requests WHERE player_id = @me UNION SELECT guild_id FROM guild_removals WHERE player_id = @me
                UNION SELECT guild_id FROM guild_wins WHERE player_id = @me UNION SELECT guild_id FROM guild_reports WHERE by_id = @me)
            ORDER BY id FOR NO KEY UPDATE
            """, cancel);
    }

    public static async Task<Guid?> GuildOfAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel) =>
        await OneAsync(command, "SELECT guild_id FROM guild_members WHERE player_id = @player", cancel, new NpgsqlParameter("player", player)) as Guid?;

    /// <summary>Whoever stands behind an entry of one of these lists.</summary>
    public static async Task<Guid?> AskingAsync(Func<string, NpgsqlCommand> command, Guid entry, CancellationToken cancel) =>
        await OneAsync(command, "SELECT player_id FROM guild_requests WHERE id = @id", cancel, new NpgsqlParameter("id", entry)) as Guid?;

    /// <summary>The guild of an invitation that this player can see.</summary>
    public async Task<Guid?> InvitingAsync(Func<string, NpgsqlCommand> command, Guid player, Guid entry, DateTimeOffset now, CancellationToken cancel) =>
        await OneAsync(command, $"SELECT guild_id FROM guild_invites i WHERE id = @id AND to_id = @player AND {Shown}", cancel,
            new NpgsqlParameter("id", entry), new NpgsqlParameter("player", player), Oldest(now)) as Guid?;

    /// <summary>The guild that this player asked. Nothing here says that it declined.</summary>
    public async Task<Guid?> AskedAsync(Func<string, NpgsqlCommand> command, Guid player, Guid entry, DateTimeOffset now, CancellationToken cancel) =>
        await OneAsync(command, "SELECT guild_id FROM guild_requests WHERE id = @id AND player_id = @player AND asked_at > @oldest AND NOT taken", cancel,
            new NpgsqlParameter("id", entry), new NpgsqlParameter("player", player), Oldest(now)) as Guid?;

    public async Task<GuildPlayerRow> PlayerAsync(Func<string, NpgsqlCommand> command, Guid? player, DateTimeOffset now, CancellationToken cancel) =>
        (await PlayersAsync(command, [player ?? Guid.Empty], now, cancel)).Single();

    /// <summary>One for each, also for an id that no player has: so that nobody can tell by the time.</summary>
    public async Task<IReadOnlyList<GuildPlayerRow>> PlayersAsync(Func<string, NpgsqlCommand> command, Guid[] players, DateTimeOffset now, CancellationToken cancel) =>
        await FriendStore.ListAsync(With(command(
            $"""
            SELECT p.id, m.guild_id, m.left_at, {WeekColumns},
                (SELECT count(*) FROM guild_requests r WHERE r.player_id = p.id AND r.asked_at > @oldest AND NOT r.taken),
                (SELECT count(*) FROM guild_invites i WHERE i.to_id = p.id AND {Shown})
            FROM unnest(@players) AS p (id) LEFT JOIN guild_members m ON m.player_id = p.id
            """), new("players", players), Oldest(now)),
            row => new GuildPlayerRow(row.GetGuid(0), row.IsDBNull(1) ? null : row.GetGuid(1), Time(row, 2), Week(row, 3), (int)row.GetInt64(6), (int)row.GetInt64(7)), cancel);

    /// <summary>These guilds, without those that are closed, in the order asked for.</summary>
    public async Task<IReadOnlyList<GuildRow>> ReadAsync(Func<string, NpgsqlCommand> command, Guid[] guilds, DateTimeOffset now, CancellationToken cancel)
    {
        var rows = await FriendStore.ListAsync(Of("SELECT id, name, about, open, mark, edit_from, week, wins, reached FROM guilds WHERE id = ANY(@guilds) AND closed_at IS NULL"),
            row => new GuildRow(row.GetGuid(0), row.GetString(1), row.GetString(2), row.GetBoolean(3), row.GetGuid(4), row.GetFieldValue<DateTimeOffset>(5),
                row.IsDBNull(6) ? null : new(row.GetFieldValue<DateOnly>(6), row.GetInt64(7), row.GetFieldValue<DateTimeOffset[]>(8))), cancel);
        var members = (await FriendStore.ListAsync(With(Of(
            $"""
            SELECT m.player_id, m.guild_id, m.entry_id, m.role, m.joined_at,
                {SeenLast("m", "b")}, {WeekColumns}
            FROM guild_members m LEFT JOIN friend_books b ON b.player_id = m.player_id WHERE m.guild_id = ANY(@guilds) ORDER BY m.joined_at, m.player_id
            """), new NpgsqlParameter("hours", server.Value.SessionHours)),
            row => new GuildMemberRow(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), (GuildRole)row.GetInt16(3), row.GetFieldValue<DateTimeOffset>(4), row.GetFieldValue<DateTimeOffset>(5), Week(row, 6)), cancel))
            .ToLookup(member => member.Guild);
        var invites = (await FriendStore.ListAsync(Of("SELECT id, guild_id, to_id, code, by_id, invited_at, hidden, dead FROM guild_invites WHERE guild_id = ANY(@guilds) ORDER BY invited_at, id"),
            row => new GuildInviteRow(row.GetGuid(0), row.GetGuid(1), row.IsDBNull(2) ? null : row.GetGuid(2), row.IsDBNull(3) ? null : row.GetString(3), row.GetGuid(4), row.GetFieldValue<DateTimeOffset>(5), row.GetBoolean(6), row.GetBoolean(7)), cancel))
            .ToLookup(invite => invite.Guild);
        var requests = (await FriendStore.ListAsync(Of("SELECT id, guild_id, player_id, asked_at, hidden, taken FROM guild_requests WHERE guild_id = ANY(@guilds) ORDER BY asked_at, id"),
            row => new GuildRequestRow(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), row.GetFieldValue<DateTimeOffset>(3), row.GetBoolean(4), row.GetBoolean(5)), cancel))
            .ToLookup(request => request.Guild);
        var removals = (await FriendStore.ListAsync(Of("SELECT guild_id, player_id, removed_at, day FROM guild_removals WHERE guild_id = ANY(@guilds) ORDER BY removed_at"),
            row => new GuildRemovalRow(row.GetGuid(0), row.GetGuid(1), row.GetFieldValue<DateTimeOffset>(2), row.GetFieldValue<DateOnly>(3)), cancel))
            .ToLookup(removal => removal.Guild);
        var wins = (await FriendStore.ListAsync(Of("SELECT guild_id, player_id, fight_id, won_at FROM guild_wins WHERE guild_id = ANY(@guilds) AND won_at IS NOT NULL AND counted_at IS NULL ORDER BY won_at, player_id, fight_id"),
            row => new GuildWinRow(row.GetGuid(0), row.GetGuid(1), row.GetGuid(2), row.GetFieldValue<DateTimeOffset>(3)), cancel))
            .ToLookup(win => win.Guild);
        return [.. rows.OrderBy(row => Array.IndexOf(guilds, row.Id)).Select(row => row with
        {
            Members = [.. members[row.Id]],
            Invites = [.. invites[row.Id]],
            Requests = [.. requests[row.Id]],
            Removals = [.. removals[row.Id]],
            Wins = [.. wins[row.Id]],
        })];

        NpgsqlCommand Of(string sql) => With(command(sql), new NpgsqlParameter("guilds", guilds));
    }

    /// <param name="key">What the names must begin with. Null: any open ones, from a place that is another one each time.</param>
    public async Task<Guid[]> FindAsync(Func<string, NpgsqlCommand> command, string? key, CancellationToken cancel) =>
        [.. await FriendStore.ListAsync(key != null
            ? With(command("SELECT guild_id FROM guild_names WHERE key LIKE @key || '%' ORDER BY key LIMIT @most"), new("key", key), new("most", terms.MostFound))
            : With(command(
                """
                SELECT g.id FROM generate_series(1, @places - 1) AS n (members), LATERAL (
                    (SELECT id, false AS later FROM guilds WHERE open AND closed_at IS NULL AND members = n.members AND id >= @from ORDER BY id LIMIT @most)
                    UNION ALL
                    (SELECT id, true FROM guilds WHERE open AND closed_at IS NULL AND members = n.members AND id < @from ORDER BY id LIMIT @most)) AS g
                ORDER BY g.later, g.id LIMIT @most
                """), new("from", Guid.NewGuid()), new("places", terms.Guild.MostMembers), new("most", terms.MostFound)), row => row.GetGuid(0), cancel)];

    /// <summary>The guilds that invited this player, and those that the player asked, the oldest first.</summary>
    public async Task<(IReadOnlyList<GuildInviteRow> Invites, IReadOnlyList<GuildRequestRow> Asked)> LettersAsync(Func<string, NpgsqlCommand> command, Guid player, DateTimeOffset now, CancellationToken cancel) =>
        (await FriendStore.ListAsync(With(command($"SELECT id, guild_id, by_id, invited_at FROM guild_invites i WHERE to_id = @player AND {Shown} ORDER BY invited_at, id"),
            new("player", player), Oldest(now)), row => new GuildInviteRow(row.GetGuid(0), row.GetGuid(1), player, null, row.GetGuid(2), row.GetFieldValue<DateTimeOffset>(3), false, false), cancel),
         await FriendStore.ListAsync(With(command("SELECT id, guild_id, asked_at FROM guild_requests WHERE player_id = @player AND asked_at > @oldest AND NOT taken ORDER BY asked_at, id"),
            new("player", player), Oldest(now)), row => new GuildRequestRow(row.GetGuid(0), row.GetGuid(1), player, row.GetFieldValue<DateTimeOffset>(2), false, false), cancel));

    public static async Task<bool> BlocksAsync(Func<string, NpgsqlCommand> command, Guid? who, Guid other, CancellationToken cancel) =>
        await OneAsync(command, "SELECT 1 FROM friend_blocks WHERE player_id = @who AND other_id = @other", cancel, new NpgsqlParameter("who", who ?? Guid.Empty), new NpgsqlParameter("other", other)) != null;

    /// <returns>Null: the name is taken.</returns>
    public static async Task<Guid?> FoundAsync(Func<string, NpgsqlCommand> command, NameAnswer name, string about, bool open, DateTimeOffset now, CancellationToken cancel)
    {
        var guild = (Guid)(await OneAsync(command, "INSERT INTO guilds (name, about, open, edit_from, made_at) VALUES (@name, @about, @open, @now, @now) RETURNING id", cancel,
            new("name", name.Name!), new("about", about), new("open", open), Now(now)))!;
        return await TakeNameAsync(command, guild, name.Key!, cancel) ? guild : null;
    }

    /// <summary>Waits for somebody who takes the same name at this moment. Whoever calls this has the lock of the guild.</summary>
    public static async Task<bool> TakeNameAsync(Func<string, NpgsqlCommand> command, Guid guild, string key, CancellationToken cancel)
    {
        await RunAsync(command, "INSERT INTO guild_names (key, guild_id) VALUES (@key, @guild) ON CONFLICT DO NOTHING", cancel, new("key", key), new("guild", guild));
        if (await OneAsync(command, "SELECT guild_id FROM guild_names WHERE key = @key", cancel, new NpgsqlParameter("key", key)) as Guid? != guild) return false;
        await RunAsync(command, "DELETE FROM guild_names WHERE guild_id = @guild AND key <> @key", cancel, new("key", key), new("guild", guild));
        return true;
    }

    public static Task EditAsync(Func<string, NpgsqlCommand> command, Guid guild, string name, string about, bool open, CancellationToken cancel) => RunAsync(command,
        "UPDATE guilds SET name = @name, about = @about, open = @open, mark = gen_random_uuid() WHERE id = @guild", cancel,
        new("name", name), new("about", about), new("open", open), new("guild", guild));

    /// <summary>The end of a guild: nobody finds it any more, its words are gone and the name is free.</summary>
    public static async Task CloseAsync(Func<string, NpgsqlCommand> command, Guid guild, DateTimeOffset now, CancellationToken cancel)
    {
        await RunAsync(command, "UPDATE guilds SET closed_at = @now, name = '-', about = '' WHERE id = @guild", cancel, new("guild", guild), Now(now));
        foreach (var table in new[] { "guild_names", "guild_invites", "guild_requests", "guild_removals" })
            await RunAsync(command, $"DELETE FROM {table} WHERE guild_id = @guild", cancel, new NpgsqlParameter("guild", guild));
    }

    public static Task SaveGoalAsync(Func<string, NpgsqlCommand> command, Guid guild, GuildWeek goal, CancellationToken cancel) => RunAsync(command,
        "UPDATE guilds SET week = @week, wins = @wins, reached = @reached WHERE id = @guild", cancel,
        new("week", goal.Week), new("wins", goal.Wins), new("reached", goal.Reached.Select(at => at.UtcDateTime).ToArray()), new("guild", guild));

    /// <param name="player">Of whom the row is free: no other guild has this player.</param>
    public static async Task SaveMemberAsync(Func<string, NpgsqlCommand> command, Guid guild, Guid player, GuildMember member, CancellationToken cancel)
    {
        var saved = await RunAsync(command,
            """
            INSERT INTO guild_members AS m (player_id, guild_id, entry_id, role, joined_at, week, wins, paid) VALUES (@player, @guild, gen_random_uuid(), @role, @joined, @week, @wins, @paid)
            ON CONFLICT (player_id) DO UPDATE SET guild_id = @guild, entry_id = coalesce(m.entry_id, excluded.entry_id), role = @role, joined_at = @joined, left_at = NULL,
                week = @week, wins = @wins, paid = @paid WHERE m.guild_id IS NULL OR m.guild_id = @guild
            """, cancel, [new("player", player), new("guild", guild), new("role", (short)member.Role), Now(member.JoinedAt, "joined"), .. OfWeek(member.Week)]);
        if (saved != 1) throw new InvalidOperationException("A player would be in two guilds");
    }

    public static Task SaveLeaverAsync(Func<string, NpgsqlCommand> command, Guid guild, Guid player, GuildLeaver gone, CancellationToken cancel) => RunAsync(command,
        "UPDATE guild_members SET guild_id = NULL, entry_id = NULL, role = 0, joined_at = NULL, left_at = @left, week = @week, wins = @wins, paid = @paid WHERE player_id = @player AND guild_id = @guild", cancel,
        [new("player", player), new("guild", guild), new("left", NpgsqlDbType.TimestampTz) { Value = (object?)gone.LeftAt?.UtcDateTime ?? DBNull.Value }, .. OfWeek(gone.Week)]);

    public static async Task<Guid> AddInviteAsync(Func<string, NpgsqlCommand> command, Guid guild, Guid? player, string? code, Guid by, GuildInvite invite, CancellationToken cancel) =>
        (Guid)(await OneAsync(command, "INSERT INTO guild_invites (guild_id, to_id, code, by_id, invited_at, hidden, dead) VALUES (@guild, @player, @code, @by, @now, @hidden, @dead) RETURNING id", cancel,
            new("guild", guild), new("player", NpgsqlDbType.Uuid) { Value = (object?)player ?? DBNull.Value }, new("code", NpgsqlDbType.Text) { Value = (object?)code ?? DBNull.Value },
            new("by", by), Now(invite.At), new("hidden", invite.Hidden), new("dead", invite.Dead)))!;

    public static Task SaveInviteAsync(Func<string, NpgsqlCommand> command, Guid id, GuildInvite invite, CancellationToken cancel) =>
        RunAsync(command, "UPDATE guild_invites SET hidden = @hidden, dead = @dead WHERE id = @id", cancel, new("hidden", invite.Hidden), new("dead", invite.Dead), new("id", id));

    public static Task DropInvitesAsync(Func<string, NpgsqlCommand> command, Guid[] ids, CancellationToken cancel) =>
        RunAsync(command, "DELETE FROM guild_invites WHERE id = ANY(@ids)", cancel, new NpgsqlParameter("ids", ids));

    public static Task AddRequestAsync(Func<string, NpgsqlCommand> command, Guid guild, Guid player, JoinRequest request, CancellationToken cancel) =>
        RunAsync(command, "INSERT INTO guild_requests (guild_id, player_id, asked_at, hidden, taken) VALUES (@guild, @player, @now, @hidden, @taken)", cancel,
            new("guild", guild), new("player", player), Now(request.At), new("hidden", request.Hidden), new("taken", request.Taken));

    public static Task SaveRequestAsync(Func<string, NpgsqlCommand> command, Guid id, JoinRequest request, CancellationToken cancel) =>
        RunAsync(command, "UPDATE guild_requests SET hidden = @hidden, taken = @taken WHERE id = @id", cancel, new("hidden", request.Hidden), new("taken", request.Taken), new("id", id));

    public static Task DropRequestsAsync(Func<string, NpgsqlCommand> command, Guid[] ids, CancellationToken cancel) =>
        RunAsync(command, "DELETE FROM guild_requests WHERE id = ANY(@ids)", cancel, new NpgsqlParameter("ids", ids));

    /// <summary>
    /// The player is in a guild now, and an old question must not pull them into another one later. Whoever calls this has the
    /// lock of the player, but not of those guilds. A row that is held is on its way out: without the player a guild only takes
    /// away what ran out. So nobody waits here.
    /// </summary>
    public static Task DropRequestsOfAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel) => RunAsync(command,
        "DELETE FROM guild_requests WHERE id IN (SELECT id FROM guild_requests WHERE player_id = @player FOR UPDATE SKIP LOCKED)", cancel, new NpgsqlParameter("player", player));

    /// <summary>Nobody sees what this player asked or was invited to any more. For the guilds it looks like a wait.</summary>
    public static async Task HideLettersAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel)
    {
        // In the order in which a step of a guild writes them, because this has no lock of those guilds.
        await RunAsync(command, "UPDATE guild_invites SET hidden = true, dead = true WHERE to_id = @player", cancel, new NpgsqlParameter("player", player));
        await RunAsync(command, "DELETE FROM guild_requests WHERE player_id = @player", cancel, new NpgsqlParameter("player", player));
    }

    public static Task AddRemovalAsync(Func<string, NpgsqlCommand> command, Guid guild, Guid player, Removal removal, CancellationToken cancel) =>
        RunAsync(command, "INSERT INTO guild_removals (guild_id, player_id, removed_at, day) VALUES (@guild, @player, @now, @day)", cancel,
            new("guild", guild), new("player", player), Now(removal.At), new("day", removal.Day));

    public static Task DropRemovalAsync(Func<string, NpgsqlCommand> command, GuildRemovalRow removal, CancellationToken cancel) =>
        RunAsync(command, "DELETE FROM guild_removals WHERE guild_id = @guild AND player_id = @player AND removed_at = @now", cancel,
            new("guild", removal.Guild), new("player", removal.Player), Now(removal.At));

    /// <summary>For whoever of these is in a guild. The old rows of the player who begins go away: no fight takes that long.</summary>
    public async Task BeginAsync(Func<string, NpgsqlCommand> command, Guid me, Guid[] players, Guid fight, DateTimeOffset now, CancellationToken cancel)
    {
        await RunAsync(command, $"DELETE FROM guild_wins w USING guilds g WHERE g.id = w.guild_id AND w.player_id = @me AND w.begun_at < @old AND {NoUse}", cancel,
            new("me", me), OldRaid(now));
        await RunAsync(command,
            """
            INSERT INTO guild_wins (player_id, fight_id, guild_id, begun_at)
            SELECT player_id, @fight, guild_id, @now FROM guild_members WHERE player_id = ANY(@players) AND guild_id IS NOT NULL ON CONFLICT DO NOTHING
            """, cancel, new("fight", fight), Now(now), new("players", players));
    }

    /// <returns>False: this player was in no guild when the fight began, or it was won before.</returns>
    public static async Task<bool> WonAsync(Func<string, NpgsqlCommand> command, Guid player, Guid fight, DateTimeOffset now, CancellationToken cancel) =>
        await RunAsync(command, "UPDATE guild_wins SET won_at = @now WHERE player_id = @player AND fight_id = @fight AND won_at IS NULL", cancel, new("player", player), new("fight", fight), Now(now)) == 1;

    public static Task CountedAsync(Func<string, NpgsqlCommand> command, IReadOnlyCollection<GuildWinRow> wins, DateTimeOffset now, CancellationToken cancel) => RunAsync(command,
        "UPDATE guild_wins SET counted_at = @now FROM unnest(@players, @fights) AS w (player, fight) WHERE player_id = w.player AND fight_id = w.fight AND counted_at IS NULL", cancel,
        Now(now), new("players", wins.Select(win => win.Player).ToArray()), new("fights", wins.Select(win => win.Fight).ToArray()));

    /// <summary>What is due. The job sends it.</summary>
    public static Task AddPayAsync(Func<string, NpgsqlCommand> command, Guid guild, Guid player, DateOnly week, GoalPay pay, DateTimeOffset now, CancellationToken cancel) => RunAsync(command,
        "INSERT INTO guild_pays (player_id, week, step, guild_id, gives, due_at) VALUES (@player, @week, @step, @guild, @gives, @now)", cancel,
        new("player", player), new("week", week), new("step", pay.Step), new("guild", guild), new("gives", NpgsqlDbType.Jsonb) { Value = JsonSerializer.Serialize(pay.Gives) }, Now(now));

    /// <summary>The next rewards that nobody has mailed, after this one.</summary>
    public static Task<IReadOnlyList<DuePay>> DueAsync(Func<string, NpgsqlCommand> command, DuePay after, int most, CancellationToken cancel) => FriendStore.ListAsync(With(command(
        "SELECT player_id, week, step FROM guild_pays WHERE mailed_at IS NULL AND (player_id, week, step) > (@player, @week, @step) ORDER BY player_id, week, step LIMIT @most"),
        new("player", after.Player), new("week", after.Week), new("step", after.Step), new("most", most)), row => new DuePay(row.GetGuid(0), row.GetFieldValue<DateOnly>(1), row.GetInt32(2)), cancel);

    /// <summary>Marks it as mailed, once.</summary>
    /// <returns>What to put into the mail. Empty: it was mailed before.</returns>
    public static async Task<IReadOnlyList<ItemAmount>> MailedAsync(Func<string, NpgsqlCommand> command, DuePay due, DateTimeOffset now, CancellationToken cancel) =>
        await OneAsync(command, "UPDATE guild_pays SET mailed_at = @now WHERE player_id = @player AND week = @week AND step = @step AND mailed_at IS NULL RETURNING gives::text", cancel,
            Now(now), new("player", due.Player), new("week", due.Week), new("step", due.Step)) is string gives ? JsonSerializer.Deserialize<ItemAmount[]>(gives)! : [];

    public static Task<IReadOnlyList<Guid>> GuildsWithWinsAsync(Func<string, NpgsqlCommand> command, Guid after, int most, CancellationToken cancel) => FriendStore.ListAsync(With(command(
        "SELECT DISTINCT guild_id FROM guild_wins w JOIN guilds g ON g.id = w.guild_id WHERE won_at IS NOT NULL AND counted_at IS NULL AND closed_at IS NULL AND guild_id > @after ORDER BY guild_id LIMIT @most"),
        new("after", after), new("most", most)), row => row.GetGuid(0), cancel);

    /// <summary>Everybody who is in a guild, bite by bite.</summary>
    public static Task<IReadOnlyList<(Guid Player, Guid Guild)>> MembersAsync(Func<string, NpgsqlCommand> command, Guid after, int most, CancellationToken cancel) => FriendStore.ListAsync(With(command(
        "SELECT player_id, guild_id FROM guild_members WHERE guild_id IS NOT NULL AND player_id > @after ORDER BY player_id LIMIT @most"), new("after", after), new("most", most)),
        row => (row.GetGuid(0), row.GetGuid(1)), cancel);

    /// <summary>Guilds whose leader is gone while somebody is there who can lead. The rules decide, this only leaves out all others.</summary>
    public Task<IReadOnlyList<Guid>> WithoutLeaderAsync(Func<string, NpgsqlCommand> command, Guid after, int most, DateTimeOffset now, CancellationToken cancel) => FriendStore.ListAsync(With(command(
        $"""
        SELECT m.guild_id FROM guild_members m LEFT JOIN friend_books b ON b.player_id = m.player_id
        WHERE m.role = 2 AND m.guild_id > @after AND {SeenLast("m", "b")} <= @gone AND EXISTS (
            SELECT FROM guild_members o LEFT JOIN friend_books c ON c.player_id = o.player_id WHERE o.guild_id = m.guild_id AND o.joined_at <= @old AND {SeenLast("o", "c")} > @gone)
        ORDER BY m.guild_id LIMIT @most
        """), new("after", after), new("most", most), new("hours", server.Value.SessionHours), Now(now.AddDays(-terms.Guild.LeaderGoneDays), "gone"), Now(now.AddDays(-terms.Guild.LeastDaysToLead), "old")),
        row => row.GetGuid(0), cancel);

    /// <summary>
    /// Takes away raids that nobody counts any more: no fight takes that long. <see cref="BeginAsync"/> does it for whoever begins
    /// one, this for all who only fight along. A row that is held is left for the next night.
    /// </summary>
    /// <returns>How many. As many as "most": there can be more.</returns>
    public Task<int> TidyWinsAsync(Func<string, NpgsqlCommand> command, int most, DateTimeOffset now, CancellationToken cancel) => RunAsync(command,
        $"""
        DELETE FROM guild_wins WHERE (player_id, fight_id) IN (
            SELECT w.player_id, w.fight_id FROM guild_wins w JOIN guilds g ON g.id = w.guild_id WHERE w.begun_at < @old AND {NoUse}
            ORDER BY w.begun_at LIMIT @most FOR UPDATE OF w SKIP LOCKED)
        """, cancel, OldRaid(now), new("most", most));

    /// <summary>The words as they are now. One report of one player for the same words.</summary>
    /// <returns>False: too many of this player today.</returns>
    public async Task<bool> ReportAsync(Func<string, NpgsqlCommand> command, GuildRow guild, Guid by, int reason, SocialTime now, CancellationToken cancel)
    {
        if (await OneAsync(command, "SELECT 1 FROM guild_reports WHERE by_id = @by AND guild_id = @guild AND mark = @mark", cancel, new("by", by), new("guild", guild.Id), new("mark", guild.Mark)) != null) return true;
        if ((long)(await OneAsync(command, "SELECT count(*) FROM guild_reports WHERE by_id = @by AND day = @day", cancel, new("by", by), new("day", now.Day)))! >= terms.Reports.MostPerDay) return false;
        await RunAsync(command, "INSERT INTO guild_reports (guild_id, mark, by_id, reason, name, about, reported_at, day) VALUES (@guild, @mark, @by, @reason, @name, @about, @now, @day)", cancel,
            new("guild", guild.Id), new("mark", guild.Mark), new("by", by), new("reason", (short)reason), new("name", guild.Name), new("about", guild.About), Now(now.Now), new("day", now.Day));
        return true;
    }

    /// <summary>The open ones, the oldest first.</summary>
    public static Task<IReadOnlyList<GuildReport>> ReportsAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel) => FriendStore.ListAsync(With(command(
        "SELECT id, guild_id, reason, name, about, reported_at, mark FROM guild_reports WHERE done_at IS NULL ORDER BY reported_at, id LIMIT @most"), new NpgsqlParameter("most", most)),
        row => new GuildReport(row.GetGuid(0), row.GetGuid(1), row.GetInt16(2), row.GetString(3), row.GetString(4), row.GetFieldValue<DateTimeOffset>(5), row.GetGuid(6)), cancel);

    public static async Task<bool> CloseReportAsync(Func<string, NpgsqlCommand> command, Guid report, DateTimeOffset now, CancellationToken cancel) =>
        await RunAsync(command, "UPDATE guild_reports SET done_at = @now WHERE id = @id AND done_at IS NULL", cancel, Now(now), new("id", report)) == 1;

    /// <summary>Name and text are gone, all reports of the guild are done, and it is written down who did it.</summary>
    public async Task ResetAsync(Func<string, NpgsqlCommand> command, GuildRow guild, string name, string admin, DateTimeOffset now, CancellationToken cancel)
    {
        await RunAsync(command, "INSERT INTO guild_resets (guild_id, name, about, by_admin, reset_at) VALUES (@guild, @name, @about, @admin, @now)", cancel,
            new("guild", guild.Id), new("name", guild.Name), new("about", guild.About), new("admin", admin), Now(now));
        await EditAsync(command, guild.Id, name, "", guild.Open, cancel);
        await RunAsync(command, "UPDATE guilds SET edit_from = @from WHERE id = @guild", cancel, Now(now.AddDays(terms.Reports.EditWaitDays), "from"), new("guild", guild.Id));
        await RunAsync(command, "UPDATE guild_reports SET done_at = @now WHERE guild_id = @guild AND done_at IS NULL", cancel, Now(now), new("guild", guild.Id));
    }

    private static async Task<object?> OneAsync(Func<string, NpgsqlCommand> command, string sql, CancellationToken cancel, params NpgsqlParameter[] values)
    {
        await using var one = With(command(sql), values);
        return await one.ExecuteScalarAsync(cancel);
    }

    private static async Task<int> RunAsync(Func<string, NpgsqlCommand> command, string sql, CancellationToken cancel, params NpgsqlParameter[] values)
    {
        await using var run = With(command(sql), values);
        return await run.ExecuteNonQueryAsync(cancel);
    }

    private static NpgsqlCommand With(NpgsqlCommand command, params NpgsqlParameter[] values)
    {
        // A change brings @me by itself.
        foreach (var value in values)
        {
            if (!command.Parameters.Contains(value.ParameterName)) command.Parameters.Add(value);
        }
        return command;
    }

    private NpgsqlParameter Oldest(DateTimeOffset now) => Now(now.AddDays(-terms.Guild.RequestDays), "oldest");

    private NpgsqlParameter OldRaid(DateTimeOffset now) => Now(now.AddDays(-server.Value.RequestDays), "old");

    private static NpgsqlParameter Now(DateTimeOffset time, string name = "now") => new(name, NpgsqlDbType.TimestampTz) { Value = time.UtcDateTime };

    private static NpgsqlParameter[] OfWeek(PlayerWeek? week) =>
        [new("week", NpgsqlDbType.Date) { Value = (object?)week?.Week ?? DBNull.Value }, new("wins", week?.Wins ?? 0), new("paid", (week?.Paid ?? []).ToArray())];

    private static PlayerWeek? Week(NpgsqlDataReader row, int at) => row.IsDBNull(at) ? null : new(row.GetFieldValue<DateOnly>(at), row.GetInt64(at + 1), row.GetFieldValue<int[]>(at + 2));

    private static DateTimeOffset? Time(NpgsqlDataReader row, int at) => row.IsDBNull(at) ? null : row.GetFieldValue<DateTimeOffset>(at);
}

public readonly record struct DuePay(Guid Player, DateOnly Week, int Step);

/// <param name="Reason">1 the name, 2 the text.</param>
public sealed record GuildReport(Guid Id, Guid Guild, int Reason, string Name, string About, DateTimeOffset At, Guid Mark);
