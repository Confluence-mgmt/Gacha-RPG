using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Social;
using MagicOnion;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Social;

/// <summary>Another feature with raids, the way README.md of Social/ says.</summary>
public interface ITestRaidService : IService<ITestRaidService>
{
    UnaryResult<bool> Begin(RaidRequest request);

    UnaryResult<bool> Won(RaidRequest request);
}

[MessagePackObject]
public sealed class RaidRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
    [Key(1)] public Guid Fight { get; set; }
    [Key(2)] public Guid[] Others { get; set; } = [];
}

public sealed class TestRaidService(ChangeHandler changes, PlayerGuild guild) : PlayerServiceBase<ITestRaidService>(changes), ITestRaidService
{
    public async UnaryResult<bool> Begin(RaidRequest request) => await ChangeAsync("Test.BeginRaid", request, async change =>
    {
        await guild.BeginAsync(change, request.Fight, request.Others);
        return true;
    });

    public async UnaryResult<bool> Won(RaidRequest request) => await ChangeAsync("Test.WonRaid", request, change => guild.WonAsync(change, request.Fight));
}

internal static class GuildSamples
{
    /// <summary>No number is one of the spec. The steps are of 1, 3, 4 and 7 wins, and a member needs two of their own.</summary>
    public static GuildTerms Odd { get; } = new()
    {
        Guild = SocialSamples.OddGuild with
        {
            GoalSteps = [new(1, [new("guild_mark", 9)]), new(3, [new("guild_mark", 11)]), new(4, [new("ma_1", 2)]), new(7, [new("guild_mark", 1), new("crystals", 8)])],
        },
        Names = new(4, 14, 40, "-", [new("blorp", false)], []),
        Texts = new(0, 31, 70, "-!", [new("wozz", true)], []),
        Reports = new(2, 6),
        MostFound = 3,
    };

    public static GuildKeeper Keeper(this TestServer server) => server.Services.GetServices<IHostedService>().OfType<GuildKeeper>().Single();

    public static GuildMail Mail(this TestServer server) => server.Services.GetServices<IHostedService>().OfType<GuildMail>().Single();

    /// <summary>As the servers have it, with the hour of the missions.</summary>
    public static async Task<SocialTime> NowAsync(this FriendServer server)
    {
        var now = await ScalarAsync<DateTime>(server.Database, "SELECT clock_timestamp()");
        await using var scope = server.Server.Services.CreateAsyncScope();
        return new GuildClock(scope.ServiceProvider.GetRequiredService<DailyRules>()).At(now);
    }

    /// <summary>A player who may be in a guild.</summary>
    public static Task<FriendPlayer> GuestAsync(this FriendServer server) => server.PlayerAsync(rank: 19);

    public static async Task<FriendPlayer[]> GuestsAsync(this FriendServer server, int count)
    {
        var players = new FriendPlayer[count];
        for (var i = 0; i < count; i++) players[i] = await server.GuestAsync();
        return players;
    }

    /// <summary>The first one leads, then come the officers, and everybody is there in this order.</summary>
    public static async Task<FriendPlayer[]> GuildAsync(this FriendServer server, int members, int officers = 0, bool open = false)
    {
        var all = await server.GuestsAsync(members);
        var guild = await all[0].FoundAsync(open: true);
        foreach (var player in all.Skip(1)) Assert.True((await player.JoinAsync(guild)).Joined);
        foreach (var player in all.Skip(1).Take(officers)) await all[0].MakeOfficerAsync(player);
        if (!open) await all[0].EditAsync(open: false);
        return all;
    }

    /// <summary>Everything of the guilds of these players, as if it had happened so much earlier. Not the week of the goal, and not their logins.
    /// With the locks of the server and in its order: without them it was in a deadlock with calls that run beside it.</summary>
    public static Task LongAgoAsync(this FriendServer server, TimeSpan time, params FriendPlayer[] players) => ExecuteAsync(server.Database,
        """
        SELECT FROM friend_books WHERE player_id = ANY(@all) ORDER BY player_id FOR UPDATE;
        SELECT FROM guilds WHERE id IN (SELECT guild_id FROM guild_members WHERE player_id = ANY(@all) UNION SELECT guild_id FROM guild_invites WHERE player_id = ANY(@all) OR by_id = ANY(@all)
            UNION SELECT guild_id FROM guild_requests WHERE player_id = ANY(@all) UNION SELECT guild_id FROM guild_removals WHERE player_id = ANY(@all)) ORDER BY id FOR NO KEY UPDATE;
        UPDATE guild_members SET joined_at = joined_at - @time, left_at = left_at - @time WHERE player_id = ANY(@all);
        UPDATE guild_invites SET invited_at = invited_at - @time WHERE player_id = ANY(@all) OR by_id = ANY(@all);
        UPDATE guild_requests SET asked_at = asked_at - @time WHERE player_id = ANY(@all);
        UPDATE guild_removals SET removed_at = removed_at - @time, day = day - extract(day FROM @time)::int WHERE player_id = ANY(@all);
        UPDATE guilds SET edit_from = edit_from - @time WHERE id IN (SELECT guild_id FROM guild_members WHERE player_id = ANY(@all));
        UPDATE friend_books SET seen_at = seen_at - @time WHERE player_id = ANY(@all)
        """, ("time", time), ("all", players.Select(player => player.Id).ToArray()));

    /// <summary>The last login of a player was so long ago.</summary>
    public static Task LastLoginAsync(this FriendServer server, FriendPlayer player, TimeSpan ago) => ExecuteAsync(server.Database,
        "UPDATE logins SET session_expires_at = now() + make_interval(hours => @hours) - @ago WHERE player_id = @me",
        ("me", player.Id), ("ago", ago), ("hours", server.Server.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerSettings>>().Value.SessionHours));

    /// <summary>All rows of guilds that have to do with these players, also what no phone is told.</summary>
    public static Task<string> GuildRowsAsync(this FriendServer server, params FriendPlayer[] players) => ScalarAsync<string>(server.Database,
        """
        WITH mine AS (SELECT guild_id AS id FROM guild_members WHERE player_id = ANY(@all))
        SELECT concat_ws(' / ',
            (SELECT string_agg(g::text, ' ' ORDER BY id) FROM guilds g WHERE id IN (SELECT id FROM mine)),
            (SELECT string_agg(n::text, ' ' ORDER BY key) FROM guild_names n WHERE guild_id IN (SELECT id FROM mine)),
            (SELECT string_agg(m::text, ' ' ORDER BY player_id) FROM guild_members m WHERE player_id = ANY(@all) OR guild_id IN (SELECT id FROM mine)),
            (SELECT string_agg(i::text, ' ' ORDER BY id) FROM guild_invites i WHERE player_id = ANY(@all) OR by_id = ANY(@all)),
            (SELECT string_agg(r::text, ' ' ORDER BY id) FROM guild_requests r WHERE player_id = ANY(@all)),
            (SELECT string_agg(r::text, ' ' ORDER BY removed_at) FROM guild_removals r WHERE player_id = ANY(@all)),
            (SELECT string_agg(w::text, ' ' ORDER BY fight_id, player_id) FROM guild_wins w WHERE player_id = ANY(@all)),
            (SELECT string_agg(p::text, ' ' ORDER BY player_id, week, step) FROM guild_pays p WHERE player_id = ANY(@all)),
            (SELECT string_agg(r::text, ' ' ORDER BY id) FROM guild_reports r WHERE by_id = ANY(@all)))
        """, ("all", players.Select(player => player.Id).ToArray()));

    /// <summary>What must never be, whoever did what: too many in a guild, too many officers, no leader, an open guild without anybody, a closed one with a name, a wrong number of members, a question of somebody who is in a guild.</summary>
    public static Task<long> WrongGuildsAsync(this FriendServer server) => ScalarAsync<long>(server.Database,
        """
        SELECT (SELECT count(*) FROM (SELECT guild_id FROM guild_members WHERE guild_id IS NOT NULL GROUP BY guild_id HAVING count(*) > 6 OR count(*) FILTER (WHERE role = 2) <> 1 OR count(*) FILTER (WHERE role = 1) > 1) x)
             + (SELECT count(*) FROM guilds g WHERE (closed_at IS NULL) <> EXISTS (SELECT FROM guild_members WHERE guild_id = g.id))
             + (SELECT count(*) FROM guilds g WHERE (closed_at IS NULL) <> EXISTS (SELECT FROM guild_names WHERE guild_id = g.id))
             + (SELECT count(*) FROM guilds g WHERE members <> (SELECT count(*) FROM guild_members WHERE guild_id = g.id))
             + (SELECT count(*) FROM guild_requests r JOIN guild_members m USING (player_id) WHERE m.guild_id IS NOT NULL)
             + (SELECT count(*) FROM (SELECT guild_id FROM guild_requests WHERE NOT hidden AND NOT taken GROUP BY guild_id HAVING count(*) > 2) x)
             + (SELECT count(*) FROM (SELECT guild_id FROM guild_invites WHERE NOT dead GROUP BY guild_id HAVING count(*) > 4) x)
        """);

    /// <summary>A name that no other test has. Eleven letters.</summary>
    public static string NewName() => $"Ka{Guid.NewGuid().GetHashCode() & 0x7FFFFFFF:D10}"[..12];
}

public sealed partial class FriendPlayer
{
    public IGuildService Guilds => first.Service<IGuildService>();

    public IGuildService GuildsOnSecondPhone => second.Service<IGuildService>();

    public async Task<GetGuildReply> GuildPageAsync() => await Guilds.GetGuild();

    /// <summary>Without the time, for two pages that must be the same.</summary>
    public async Task<GetGuildReply> TimelessPageAsync()
    {
        var page = await GuildPageAsync();
        page.NowMs = 0;
        return page;
    }

    /// <summary>The own guild. Fails without one.</summary>
    public async Task<GuildPage> HomeAsync() => (await GuildPageAsync()).Guild!;

    public async Task<GuildInfo> FoundAsync(string? name = null, string about = "", bool open = false)
    {
        await Guilds.FoundGuild(new() { RequestId = Guid.NewGuid(), Name = name ?? GuildSamples.NewName(), About = about, Open = open });
        return (await HomeAsync()).Info;
    }

    public async Task<JoinGuildReply> JoinAsync(GuildInfo guild) => await Guilds.JoinGuild(Join(guild));

    public static JoinGuildRequest Join(GuildInfo guild) => new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, Mark = guild.Mark };

    public async Task<InviteToGuildReply> InviteAsync(string code) => await Guilds.InviteToGuild(new() { RequestId = Guid.NewGuid(), Code = code, GuildId = (await HomeAsync()).Info.Id });

    public async Task<InviteToGuildReply> InvitePersonAsync(Guid person) => await Guilds.InviteToGuild(new() { RequestId = Guid.NewGuid(), PersonId = person, GuildId = (await HomeAsync()).Info.Id });

    public async Task<GuildDoneReply> DeclineInviteAsync(Guid entry) => await Guilds.DeclineGuildInvite(Of(entry));

    public async Task<GuildDoneReply> TakeBackRequestAsync(Guid entry) => await Guilds.TakeBackGuildRequest(Of(entry));

    public async Task<GuildDoneReply> AcceptMemberAsync(Guid entry) => await Guilds.AcceptMember(Of(entry));

    public async Task<GuildDoneReply> DeclineMemberAsync(Guid entry) => await Guilds.DeclineMember(Of(entry));

    public async Task<GuildDoneReply> RemoveAsync(FriendPlayer other) => await Guilds.RemoveMember(Of(await MemberAsync(other)));

    public async Task<GuildDoneReply> HandOverAsync(FriendPlayer other) => await Guilds.HandOverGuild(Of(await MemberAsync(other)));

    public async Task<GuildDoneReply> MakeOfficerAsync(FriendPlayer other, bool officer = true) =>
        await Guilds.SetOfficer(new() { RequestId = Guid.NewGuid(), EntryId = await MemberAsync(other), Officer = officer });

    /// <summary>With what the page shows, except what is given.</summary>
    public async Task<GuildDoneReply> EditAsync(string? name = null, string? about = null, bool? open = null)
    {
        var info = (await HomeAsync()).Info;
        return await Guilds.EditGuild(new() { RequestId = Guid.NewGuid(), GuildId = info.Id, Mark = info.Mark, Name = name ?? info.Name, About = about ?? info.About, Open = open ?? info.Open });
    }

    public async Task<GuildDoneReply> LeaveGuildAsync()
    {
        var page = await HomeAsync();
        return await Guilds.LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = page.Info.Id, SeenRole = page.MyRole, Closes = page.Members.Length == 1 });
    }

    public async Task<GuildDoneReply> ReportAsync(GuildInfo guild, GuildReportReason reason = GuildReportReason.Name) =>
        await Guilds.ReportGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, Mark = guild.Mark, Reason = reason });

    public async Task<GuildInfo[]> SearchAsync(string name) => (await Guilds.ListGuilds(new() { Search = name })).Guilds;

    /// <summary>The entry of the other one in the page of this player.</summary>
    public async Task<Guid> MemberAsync(FriendPlayer other) => (await HomeAsync()).Members.Single(member => member.Tag == other.Tag).Id;

    public async Task<Guid> BeginRaidAsync(params FriendPlayer[] others)
    {
        var fight = Guid.NewGuid();
        await first.Service<ITestRaidService>().Begin(new() { Fight = fight, Others = [.. others.Select(other => other.Id)] });
        return fight;
    }

    public async Task<bool> WonAsync(Guid fight) => await second.Service<ITestRaidService>().Won(new() { Fight = fight });

    public async Task WinAsync(int times = 1)
    {
        for (var i = 0; i < times; i++) Assert.True(await RaidAsync());
    }

    /// <summary>A whole raid. False when the player was thrown out of the guild before it began.</summary>
    public async Task<bool> RaidAsync() => await WonAsync(await BeginRaidAsync());

    public async Task LeaveAccountAsync()
    {
        await first.Service<ITestBattleService>().Leave(new());
        Is(Server.Privacy.AgeBand.Adult, deletion: new(DateTimeOffset.UtcNow.AddDays(9), DateTimeOffset.UtcNow.AddDays(10), false, false));
    }

    public static GuildEntryRequest Of(Guid entry) => new() { RequestId = Guid.NewGuid(), EntryId = entry };
}
