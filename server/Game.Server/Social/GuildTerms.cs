using System.ComponentModel.DataAnnotations;
using Game.Config;
using Game.Server.Daily;
using Game.Server.Privacy;
using Game.Server.Wallet;
using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

/// <summary>What /config will say about guilds. Who may have one at all is in <see cref="FriendTerms"/>.</summary>
public sealed record GuildTerms
{
    /// <summary>What the goal gives and the shop of T-060 takes.</summary>
    public const string Marks = "guild_mark";

    public required GuildRules Guild { get; init; }

    public required NameRules Names { get; init; }

    /// <summary>For the text of a guild.</summary>
    public required NameRules Texts { get; init; }

    public required ReportRules Reports { get; init; }

    /// <summary>So many guilds one search shows.</summary>
    public required int MostFound { get; init; }

    /// <summary>The words are made up and stand for rude ones. Real lists come with the config, for each language.</summary>
    private static readonly BadWord[] PlaceholderWords = [new("blorp", false), new("zibbel", false), new("wozz", true)];

    /// <summary>
    /// The one place to change when the config has these (T-055). 30 members, 3 officers, 30 days, three steps: spec 13.6 and 23.
    /// 14 days, 24 hours, 5 a day and 20, 50 and 100 wins: the ticket. The others are start values of ours.
    /// </summary>
    public static GuildTerms From(GameConfig config) => new()
    {
        Guild = new()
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
            GoalSteps = [new(20, [new(Marks, 50)]), new(50, [new(Marks, 100)]), new(100, [new(Marks, 150)])],
        },
        Names = new(3, 16, 48, "-'._", PlaceholderWords, []),
        Texts = new(0, 200, 600, "-'._,;:!?()&+/", PlaceholderWords, []),
        Reports = new(5, 7),
        MostFound = 20,
    };

    /// <exception cref="ArgumentException">The server must not start with these.</exception>
    internal void Check()
    {
        _ = new GuildHall(Guild);
        _ = new NameFilter(Names);
        _ = new NameFilter(Texts);
        // "Guild " and six digits is what a guild is called after a reset.
        Need(Names is { MinLetters: >= 1, MaxLetters: >= 12, MaxBytes: >= 12 and <= 200 } && Texts.MaxBytes <= 2_000, "a name or text of a guild does not fit into the database, or the made-up name does not fit the rules");
        Need(MostFound is >= 1 and <= 100 && Reports is { MostPerDay: >= 1, EditWaitDays: >= 0 and <= 3_650 }, "a limit for guilds is too low or endless");
        Need(Guild.MostMembers <= 200 && Guild.GoalSteps.Count <= 20, "a guild or its goal is too large for one screen");
    }

    /// <summary>What the goal gives and the config does not know. Then guilds stay closed.</summary>
    internal IEnumerable<string> Unknown(GameConfig config) =>
        Guild.GoalSteps.SelectMany(step => step.Gives).Select(gives => gives.Item).Distinct().Where(item => !WalletItems.IsKnown(config, item));

    /// <summary>Why guilds are closed for everybody, one line each. Empty: they are open.</summary>
    internal IEnumerable<string> ClosedBecause(GameConfig config, FriendTerms friends, IPlayersWho who)
    {
        if (who is NobodyKnown) yield return "nothing saves the age of a player yet";
        if (friends.Access.Ask(Feature.Guild, new(new(AgeBand.Adult), RegionState.None, DeletionState.None), DateTimeOffset.UnixEpoch).Refused == AccessRefusal.Closed)
            yield return "the table of features has no row for them";
        foreach (var item in Unknown(config)) yield return $"the config does not know {WalletItems.ForText(item)}, which the goal gives";
    }
}

/// <summary>The "Guilds" section of the settings: when the jobs run, no numbers of the game.</summary>
public sealed class GuildSettings
{
    /// <summary>How often wins are counted and rewards mailed. A page shows new wins at once, whoever counts them.</summary>
    [Range(1, 86_400)] public int GoalSeconds { get; set; } = 10;

    /// <summary>When leaders who are gone are replaced.</summary>
    [Range(0, 23)] public int LeaderHourUtc { get; set; } = 5;
}

/// <summary>Which day and week it is, by the calendar of the missions.</summary>
public sealed class GuildClock(DailyRules rules)
{
    private readonly GameCalendar calendar = new(rules.DayStartsAtUtcHour, rules.WeekStartsOn);

    public SocialTime At(DateTimeOffset time) => new(time, calendar.DayOf(time), calendar.WeekOf(time));

    public DateTimeOffset EndOf(DateOnly week) => calendar.StartOf(week.AddDays(7));
}
