using Game.Server.Social;

namespace Game.Server.Tests.Social;

/// <summary>The numbers of the spec, until they are in /config, and a second set in which every number is another one.</summary>
internal static class SocialSamples
{
    public static readonly DateTimeOffset Start = new(2026, 12, 21, 4, 0, 0, TimeSpan.Zero);

    public static GateRules SpecGates { get; } = new(13, "1-10", 15);

    public static GateRules OddGates { get; } = new(16, "2-3", 4);

    public static FriendRules SpecFriends { get; } = new() { MostFriends = 100, MostSent = 30, MostWaiting = 50, RequestDays = 14, MostBlocked = 200 };

    public static FriendRules OddFriends { get; } = new() { MostFriends = 2, MostSent = 4, MostWaiting = 3, RequestDays = 5, MostBlocked = 1 };

    public static GuildRules SpecGuild { get; } = new()
    {
        MostMembers = 30,
        MostOfficers = 3,
        LeaderGoneDays = 30,
        LeastDaysToLead = 7,
        MostInvites = 30,
        MostInvitesWaiting = 20,
        MostRequests = 50,
        MostRequestsSent = 5,
        RequestDays = 14,
        LeaveWaitHours = 24,
        MostRemovedPerDay = 5,
        RemovedDays = 7,
        GoalOwnWins = 1,
        GoalSteps = [new(20, [new("guild_mark", 50)]), new(50, [new("guild_mark", 100)]), new(100, [new("guild_mark", 150), new("crystal", 5)])],
    };

    /// <summary>Four steps of one to seven wins, and a member needs two of them.</summary>
    public static GuildRules OddGuild { get; } = new()
    {
        MostMembers = 6,
        MostOfficers = 1,
        LeaderGoneDays = 3,
        LeastDaysToLead = 2,
        MostInvites = 4,
        MostInvitesWaiting = 3,
        MostRequests = 2,
        MostRequestsSent = 7,
        RequestDays = 5,
        LeaveWaitHours = 9,
        MostRemovedPerDay = 2,
        RemovedDays = 4,
        GoalOwnWins = 2,
        GoalSteps = [new(1, [new("shell", 9)]), new(3, [new("shell", 11)]), new(4, [new("pearl", 2)]), new(7, [new("shell", 1), new("pearl", 8)])],
    };

    /// <summary>The words are made up: they stand for rude ones.</summary>
    public static NameRules SpecNames { get; } = new(3, 16, 48, "-'._", [new("blorp", false), new("morn", false), new("zibbel", false), new("wozz", true)], []);

    /// <summary>So many hours after a Monday 04:00 UTC, with the day and the week as the calendar gives them.</summary>
    public static SocialTime At(double hours)
    {
        var day = DateOnly.FromDateTime(Start.UtcDateTime).AddDays((int)Math.Floor(hours / 24));
        return new(Start.AddHours(hours), day, day.AddDays(-(((int)day.DayOfWeek + 6) % 7)));
    }

    public static SocialTime AtDay(double days) => At(days * 24);

    public static FriendState Alone(long player) => new(player, [], [], []);

    public static GuildSeeker Seeker(long player, long? guild = null, DateTimeOffset? leftAt = null, PlayerWeek? week = null, int sent = 0, int waiting = 0) =>
        new(player, guild, leftAt, week, sent, waiting);

    /// <summary>Player 1 leads, then come the officers, then the members. All joined long ago and were seen just now.</summary>
    public static Guild GuildOf(int officers, int members, bool open = false) => new(
        70, open,
        [
            .. Enumerable.Range(1, 1 + officers + members).Select(player => new GuildMember(
                player, player == 1 ? GuildRole.Leader : player <= 1 + officers ? GuildRole.Officer : GuildRole.Member, Start.AddDays(-100), Start)),
        ],
        [], [], [], null);

    public static Guild With(this Guild guild, long player, Func<GuildMember, GuildMember> change) =>
        guild with { Members = [.. guild.Members.Select(member => member.Player == player ? change(member) : member)] };

    public static GuildMember Of(this Guild guild, long player) => guild.Members.Single(member => member.Player == player);

    public static Guild Done(this GuildAnswer answer)
    {
        Assert.Null(answer.Refused);
        return answer.Change!.After!;
    }

    public static void Refused(this GuildAnswer answer, GuildRefusal reason) => Assert.Equal(new GuildAnswer(reason, null), answer);

    public static void Refused(this FriendAnswer answer, FriendRefusal reason) => Assert.Equal(new FriendAnswer(reason, null), answer);

    public static void Refused(this NameAnswer answer, NameRefusal reason) => Assert.Equal(new NameAnswer(reason, null, null), answer);
}
