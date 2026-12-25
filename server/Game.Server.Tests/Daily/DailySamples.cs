using System.Globalization;
using Game.Server.Daily;

namespace Game.Server.Tests.Daily;

/// <summary>The numbers of the spec, made-up ones where it has none, and a second set in which every number is another one.</summary>
internal static class DailySamples
{
    public const string Crystal = "crystal";
    public const string Battle = "battle_won";
    public const string Login = "login";

    public static readonly string[] Kinds = [Battle, Login];

    public static GameCalendar Calendar { get; } = new(4, DayOfWeek.Monday);

    public static GameCalendar OddCalendar { get; } = new(17, DayOfWeek.Thursday);

    public static EnergyRules Energy { get; } = new()
    {
        RegenMs = 180_000,
        CapAtRankOne = 60,
        CapPerRank = 1,
        HighestCap = 160,
        RefillPoints = 60,
        RefillPrice = [new(Crystal, 3)],
        RefillsPerDay = 3,
        FreeStoryDays = 7,
    };

    public static EnergyRules OddEnergy { get; } = new()
    {
        RegenMs = 700,
        CapAtRankOne = 11,
        CapPerRank = 4,
        HighestCap = 20,
        RefillPoints = 5,
        RefillPrice = [new("coin", 9), new("shell", 2), new("coin", 1)],
        RefillsPerDay = 2,
        FreeStoryDays = 3,
    };

    /// <summary>8 a week for ever, and once a track of 7 days that ends in 30.</summary>
    public static LoginTrack[] Tracks { get; } =
    [
        new("start", false, [.. Enumerable.Range(1, 7).Select(day => (ItemAmount[])[day == 7 ? new(Crystal, 30) : new("gold", 100 * day)])]),
        new("week", true, [.. Enumerable.Range(1, 7).Select(day => (ItemAmount[])[new(Crystal, day == 7 ? 2 : 1)])]),
    ];

    /// <summary>One crystal a day, 5 a week.</summary>
    public static Mission[] Missions { get; } =
    [
        new("day_win", MissionPeriod.Daily, Battle, 3, [new(Crystal, 1)]),
        new("day_login", MissionPeriod.Daily, Login, 1, [new("gold", 500)]),
        new("week_win", MissionPeriod.Weekly, Battle, 20, [new(Crystal, 3), new("gold", 50)]),
        new("week_login", MissionPeriod.Weekly, Login, 5, [new(Crystal, 2)]),
    ];

    public static EnergyBook SpecEnergy { get; } = new(Energy, Calendar);

    public static EnergyBook OddBook { get; } = new(OddEnergy, OddCalendar);

    public static LoginBook SpecLogin { get; } = new(Tracks, Calendar);

    public static MissionBook SpecMission { get; } = new(Missions, Kinds, 1, Calendar);

    public static readonly IReadOnlySet<CountedEvent> None = new HashSet<CountedEvent>();

    /// <summary>UTC, for example "2026-03-02 04:00".</summary>
    public static DateTimeOffset T(string utc) => DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    public static DateOnly D(string day) => DateOnly.Parse(day, CultureInfo.InvariantCulture);

    public static long Rich(string item) => long.MaxValue;
}
