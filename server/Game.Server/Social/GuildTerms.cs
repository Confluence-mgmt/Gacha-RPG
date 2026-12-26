using System.ComponentModel.DataAnnotations;
using Game.Config;
using Game.Server.Daily;
using Game.Server.Privacy;
using Game.Server.Wallet;
using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

/// <summary>What /config says about guilds. Who may have one at all is in <see cref="FriendTerms"/>.</summary>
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

    /// <summary>All of it stands in social.json.</summary>
    /// <exception cref="InvalidOperationException">The version is from before these numbers.</exception>
    public static GuildTerms From(GameConfig config)
    {
        var social = FriendTerms.SocialOf(config);
        var guild = social.Guilds;
        BadWord[] bad = [.. social.BadWords.Select(word => new BadWord(word.Word, word.WholeOnly))];
        return new()
        {
            Guild = new()
            {
                MostMembers = guild.MostMembers,
                MostOfficers = guild.MostOfficers,
                LeaderGoneDays = guild.LeaderGoneDays,
                LeastDaysToLead = guild.LeastDaysToLead,
                MostInvites = guild.MostInvites,
                MostInvitesWaiting = guild.MostInvitesWaiting,
                MostRequests = guild.MostRequests,
                MostRequestsSent = guild.MostRequestsSent,
                RequestDays = guild.RequestDays,
                LeaveWaitHours = guild.LeaveWaitHours,
                MostRemovedPerDay = guild.MostRemovedPerDay,
                RemovedDays = guild.RemovedDays,
                GoalOwnWins = guild.GoalOwnWins,
                GoalSteps = [.. guild.GoalSteps.Select(step => new GoalStep(step.Wins, [.. step.Gives.Select(gives => new ItemAmount(gives.Id, gives.Count))]))],
            },
            Names = Rules(social.Names),
            Texts = Rules(social.Texts),
            Reports = new(guild.ReportsPerDay, guild.EditWaitDays),
            MostFound = guild.MostFound,
        };

        NameRules Rules(TextLimits text) => new(text.MinLetters, text.MaxLetters, text.MaxBytes, text.Marks, bad, social.AllowedWords);
    }

    /// <exception cref="ArgumentException">The server must not start with these.</exception>
    internal void Check()
    {
        _ = new GuildHall(Guild);
        _ = new NameFilter(Names, WordList.Shipped);
        _ = new NameFilter(Texts, WordList.Shipped, isText: true);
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
