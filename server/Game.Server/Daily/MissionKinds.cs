namespace Game.Server.Daily;

/// <summary>
/// Everything that a mission can count. A feature reports it when it happened, whether a mission waits for it or not. A new
/// kind is a new line here, then the config may use it. Never rename one that is live.
/// </summary>
public static class MissionKinds
{
    /// <summary>A login reward was claimed: once each day. Daily/ reports it.</summary>
    public const string Login = "login";

    /// <summary>A story or farming stage.</summary>
    public const string StageWon = "stage_won";

    /// <summary>A Giant Boss or a raid boss, alone or as host or guest of a room.</summary>
    public const string BossWon = "boss_won";

    /// <summary>A room, whatever was fought in it.</summary>
    public const string CoopWon = "coop_won";

    /// <summary>Won or lost.</summary>
    public const string ArenaPlayed = "arena_played";

    /// <summary>For each unit or piece of equipment that was drawn, so ten for a ten-pull, paid or free. Not the one that a player
    /// chooses at the end of a banner.</summary>
    public const string Summoned = "summoned";

    /// <summary>
    /// For each step in which a player made a unit or a piece of equipment stronger: a level, a tier, a break, a boost item. So
    /// ten for ten levels at once. Not levels from battles, and nothing for XP that is not enough for a level.
    /// </summary>
    public const string UnitGrown = "unit_grown";

    /// <summary>A unit has put on a piece of equipment that nobody was wearing. Not one that only moves from one unit to another, and not taking one off. The same piece counts again when it was off in between: nothing is written down about it.</summary>
    public const string ItemWorn = "item_worn";

    /// <summary>The steps of UnitGrown that were steps of a piece of equipment, counted once more on their own.</summary>
    public const string ItemGrown = "item_grown";

    public static IReadOnlySet<string> All { get; } =
        new HashSet<string>(StringComparer.Ordinal) { Login, StageWon, BossWon, CoopWon, ArenaPlayed, Summoned, UnitGrown, ItemWorn, ItemGrown };
}
