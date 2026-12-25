using Game.Server.Wallet;

namespace Game.Server.WeeklyRaid;

/// <summary>What is saved of one player for one week, and the frames for ever.</summary>
/// <param name="Week">The day on which it began. A fight counts for the week in which it began, however late it ends.</param>
/// <param name="Wins">With reward. The first ones of a week give everything.</param>
/// <param name="Crystals">Given in this week, over all levels.</param>
/// <param name="Frames">Of all weeks.</param>
public sealed record RaidState(Guid Player, DateOnly Week, int Wins, long Crystals, IReadOnlySet<string> Frames)
{
    public static RaidState New(Guid player, DateOnly week) => new(player, week, 0, 0, new HashSet<string>());
}

/// <summary>The raid of a week, for the screen.</summary>
/// <param name="EndsAt">From this moment on it is the next week.</param>
/// <param name="Levels">From the easiest on.</param>
/// <param name="Rules">What is different about the boss in this week.</param>
public sealed record RaidWeek(DateOnly Week, DateTimeOffset EndsAt, string Boss, IReadOnlyList<RaidLevel> Levels, IReadOnlyList<RaidRule> Rules);

/// <summary>Somebody who wants to fight.</summary>
/// <param name="IsUnlocked">What <see cref="RaidBook.IsUnlocked"/> or the feature with the unlocks says now. Never anything from a phone.</param>
/// <param name="Guild">The one this player is in now. Null: none.</param>
public sealed record RaidSeat(Guid Player, bool IsUnlocked, Guid? Guild);

/// <summary>What is saved of a fight for one of its players. Fixed when it begins, but for the last.</summary>
/// <param name="Raid">The id in raids.json: boss and level.</param>
/// <param name="Guild">In which the player was when it began.</param>
/// <param name="IsSettled">Everything for it was given. Nothing comes a second time.</param>
public sealed record RaidEntry(Guid Fight, Guid Player, DateOnly Week, string Raid, Guid? Guild, bool IsSettled);

/// <param name="Rules">For <see cref="RaidSetup.With"/>, and for the phones: they need the same.</param>
/// <param name="Entries">One for each seat, in the same order.</param>
public sealed record RaidBegin(DateOnly Week, IReadOnlyList<RaidRule> Rules, IReadOnlyList<RaidEntry> Entries);

/// <summary>Cancelled: by a fault of ours, or because the server stopped.</summary>
public enum RaidOutcome { Won, Lost, Cancelled }

/// <summary>What the server saw of one player.</summary>
/// <param name="Left">On purpose. A lost connection is not that, and changes nothing about the reward.</param>
/// <param name="Acted">At least one tap counted.</param>
/// <param name="IdleWinsToday">Won fights in any room before this one, on the same game day, in which this player did nothing.</param>
public sealed record RaidReport(RaidOutcome Outcome, bool Left, bool Acted, int IdleWinsToday);

/// <param name="After">What to save.</param>
/// <param name="Entry">What to save.</param>
/// <param name="IsFull">False after a win: the full rewards of the week are used up. The screen says so.</param>
/// <param name="IsHalved">The player did nothing, and that too often today. The screen says so, and rank XP and unit XP are halved too.</param>
/// <param name="Gives">Each item once. Empty when there is no reward.</param>
/// <param name="Frame">Null: none, or the player has it already.</param>
/// <param name="CountsFor">The guild for whose goal this win counts. Null: none.</param>
public sealed record RaidEnd(RaidState After, RaidEntry Entry, bool IsFull, bool IsHalved, IReadOnlyList<Amount> Gives, string? Frame, Guid? CountsFor);

public enum RaidRefusal
{
    /// <summary>The config does not say everything yet.</summary>
    Closed,
    /// <summary>The list in the config has not begun.</summary>
    NoRaidNow,
    /// <summary>No level of any boss.</summary>
    UnknownRaid,
    /// <summary>Another boss than the one of this week. For example a room that stayed together over the change.</summary>
    OtherWeek,
    /// <summary>One of the players has not unlocked it.</summary>
    Locked,
    /// <summary>Everything for this fight was given before.</summary>
    AlreadySettled,
}

/// <param name="Refused">Null: it can be done.</param>
/// <param name="Value">Null when refused: then nothing changes.</param>
/// <param name="Who">Only for <see cref="RaidRefusal.Locked"/>: the first player who may not.</param>
public sealed record RaidAnswer<T>(RaidRefusal? Refused, T? Value, Guid? Who = null)
    where T : class;
