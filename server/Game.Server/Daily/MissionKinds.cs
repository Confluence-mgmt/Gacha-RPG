namespace Game.Server.Daily;

/// <summary>
/// Everything that a mission can count. A feature reports it when it happened, whether a mission waits for it or not. A new
/// kind is a new line here, then the config may use it. Never rename one that is live.
/// </summary>
public static class MissionKinds
{
    /// <summary>A login reward was claimed: once each day. Daily/ reports it.</summary>
    public const string Login = "login";

    /// <summary>
    /// How many missions that are there once are claimed. Nobody reports it: MissionBook counts them, so a last mission can
    /// reward a whole list, also when it is added after the list was done. Only for a mission that is there once itself.
    /// </summary>
    public const string FirstClaimed = "first_claimed";

    /// <summary>A story or farming stage.</summary>
    public const string StageWon = "stage_won";

    /// <summary>A Giant Boss or a raid boss, alone or as host or guest of a room.</summary>
    public const string BossWon = "boss_won";

    /// <summary>A room, whatever was fought in it.</summary>
    public const string CoopWon = "coop_won";

    /// <summary>Won or lost.</summary>
    public const string ArenaPlayed = "arena_played";

    /// <summary>For each unit or piece of equipment that was summoned.</summary>
    public const string Summoned = "summoned";

    /// <summary>For each step of any growth: a level, a tier, a break.</summary>
    public const string UnitGrown = "unit_grown";

    public static IReadOnlySet<string> All { get; } =
        new HashSet<string>(StringComparer.Ordinal) { Login, FirstClaimed, StageWon, BossWon, CoopWon, ArenaPlayed, Summoned, UnitGrown };
}
