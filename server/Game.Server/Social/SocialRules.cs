namespace Game.Server.Social;

// Spec sections 13.5, 13.6, 5.2 and 18.4 as /config will have them. Every number comes from there, none has a default here.

public sealed record ItemAmount(string Item, long Count);

/// <summary>When something happens, as the caller says it. Nothing in this folder reads a clock.</summary>
/// <param name="Day">The game day, which does not begin at midnight.</param>
/// <param name="Week">Any one day that names the game week, always the same for one week and a later one for a later week.</param>
public sealed record SocialTime(DateTimeOffset Now, DateOnly Day, DateOnly Week);

/// <param name="FriendsStage">This stage must be won to have friends.</param>
/// <param name="GuildRank">This player rank is needed for a guild.</param>
public sealed record GateRules(int MinAge, string FriendsStage, int GuildRank);

public sealed record FriendRules
{
    public required int MostFriends { get; init; }

    /// <summary>Open requests one player can have sent.</summary>
    public required int MostSent { get; init; }

    /// <summary>Open requests that can wait for one player.</summary>
    public required int MostWaiting { get; init; }

    /// <summary>After this a request is gone. A declined one stays for the sender until then, so nobody can ask again and again.</summary>
    public required int RequestDays { get; init; }

    public required int MostBlocked { get; init; }
}

/// <param name="Each">For the first battle with each new person.</param>
/// <param name="MostTotal">Of the item, from all persons together, ever.</param>
public sealed record FirstBattleRules(ItemAmount Each, long MostTotal);

/// <param name="Wins">Of the whole guild in one week.</param>
/// <param name="Gives">To every member who took part.</param>
public sealed record GoalStep(long Wins, IReadOnlyList<ItemAmount> Gives);

public sealed record GuildRules
{
    public required int MostMembers { get; init; }

    public required int MostOfficers { get; init; }

    /// <summary>A leader who was not seen for so long is replaced.</summary>
    public required int LeaderGoneDays { get; init; }

    /// <summary>For so long somebody must be in the guild to replace a leader who is gone. Else a stranger could walk in and take it.</summary>
    public required int LeastDaysToLead { get; init; }

    /// <summary>Open invitations of one guild.</summary>
    public required int MostInvites { get; init; }

    /// <summary>Open invitations that can wait for one player.</summary>
    public required int MostInvitesWaiting { get; init; }

    /// <summary>Open requests to join that can wait for one guild.</summary>
    public required int MostRequests { get; init; }

    /// <summary>Open requests to join that one player can have sent.</summary>
    public required int MostRequestsSent { get; init; }

    /// <summary>After this an invitation or a request is gone.</summary>
    public required int RequestDays { get; init; }

    /// <summary>Whoever left a guild waits so long before the next. Not for somebody who was removed.</summary>
    public required int LeaveWaitHours { get; init; }

    /// <summary>All officers and the leader together. So one bad hand cannot empty a guild in an evening.</summary>
    public required int MostRemovedPerDay { get; init; }

    /// <summary>For so long somebody who was removed has to ask, also when the guild is open.</summary>
    public required int RemovedDays { get; init; }

    /// <summary>So many own raid wins for the guild in this week are "took part".</summary>
    public required int GoalOwnWins { get; init; }

    /// <summary>In rising order.</summary>
    public required IReadOnlyList<GoalStep> GoalSteps { get; init; }
}

/// <param name="MinLetters">Letters and digits only. 0: it may stay empty.</param>
/// <param name="MaxLetters">Everything, spaces too.</param>
/// <param name="MaxBytes">In UTF-8, as it was sent and as it is saved.</param>
/// <param name="Marks">Signs that are allowed beside letters, digits and spaces. The straight apostrophe stands for the curly ones too.</param>
/// <param name="AllowedWords">Harmless words with a bad one inside, like the names of some towns.</param>
public sealed record NameRules(int MinLetters, int MaxLetters, int MaxBytes, string Marks, IReadOnlyList<BadWord> BadWords, IReadOnlyList<string> AllowedWords);

/// <param name="WholeOnly">True for short words that are also a part of harmless ones.</param>
public sealed record BadWord(string Word, bool WholeOnly);

/// <summary>Reports of names and texts, and what happens to a name that was taken away.</summary>
/// <param name="MostPerDay">Of one player.</param>
/// <param name="EditWaitDays">After an admin took the name away, for so long nobody changes it.</param>
public sealed record ReportRules(int MostPerDay, int EditWaitDays);

internal static class SocialCheck
{
    public static void Need(bool good, string problem)
    {
        if (!good) throw new ArgumentException(problem);
    }

    public static bool Good(ItemAmount gives) => !string.IsNullOrWhiteSpace(gives.Item) && gives.Count >= 1;
}
