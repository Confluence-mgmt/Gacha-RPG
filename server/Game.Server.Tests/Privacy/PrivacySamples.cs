using System.Globalization;
using Game.Server.Daily;
using Game.Server.Privacy;

namespace Game.Server.Tests.Privacy;

/// <summary>The numbers of the spec, made-up ones where it has none, and a second set in which every number is another one.</summary>
internal static class PrivacySamples
{
    public static readonly DateTimeOffset Now = T("2026-12-25 12:00");

    public static AgeLimits Ages { get; } = new() { YoungTeenFrom = 13, OldTeenFrom = 16, AdultFrom = 18, Oldest = 120 };

    public static AgeLimits OddAges { get; } = new() { YoungTeenFrom = 14, OldTeenFrom = 19, AdultFrom = 23, Oldest = 31 };

    /// <summary>Written out by hand, so that a new feature turns a test red.</summary>
    public static AccessRow[] Rows { get; } =
    [
        new(Feature.Linking, AgeBand.YoungTeen),
        new(Feature.Friends, AgeBand.YoungTeen),
        new(Feature.Guild, AgeBand.YoungTeen),
        new(Feature.CoopWithStrangers, AgeBand.YoungTeen),
        new(Feature.Purchase, AgeBand.OldTeen),
        new(Feature.PaidPull, AgeBand.OldTeen),
        new(Feature.ChatSigns, AgeBand.YoungTeen),
        new(Feature.NameChoice, AgeBand.YoungTeen),
    ];

    public static RegionRule[] Countries { get; } = [new("de", true), new("us", true), new("br", false), new("BE", false)];

    public static readonly TimeSpan Keep = TimeSpan.FromDays(3);

    public static RegionBook Regions { get; } = new(Countries, Keep);

    public static AccessTable Table { get; } = new(Rows, Regions);

    public static GameCalendar Calendar { get; } = new(4, DayOfWeek.Monday);

    public static RegionState Germany { get; } = In("DE");

    public static RegionState In(params string?[] signs) => Regions.See(RegionState.None, signs, Now);

    public static Who Player(AgeBand? band, RegionState? region = null, DeletionState? deletion = null) =>
        new(new(band), region ?? Germany, deletion ?? DeletionState.None);

    public static DeletionState Leaving { get; } = new(Now.AddDays(5), Now.AddDays(6), false, false);

    /// <summary>UTC, for example "2026-03-02 04:00".</summary>
    public static DateTimeOffset T(string utc) => DateTimeOffset.Parse(utc, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal);

    /// <summary>Refused for this reason and no other.</summary>
    public static void Refused(string problem, Action load) => Assert.Contains(problem, Assert.ThrowsAny<ArgumentException>(load).Message, StringComparison.Ordinal);

    public static T Yes<T>(PrivacyAnswer<T> answer)
        where T : class
    {
        Assert.Null(answer.Refused);
        return Assert.IsType<T>(answer.Change);
    }

    public static void No<T>(PrivacyRefusal reason, PrivacyAnswer<T> answer)
        where T : class
    {
        Assert.Equal(reason, answer.Refused);
        Assert.Null(answer.Change);
    }
}
