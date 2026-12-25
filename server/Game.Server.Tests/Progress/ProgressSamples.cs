using System.Text.Json;
using Game.Server.Daily;
using Game.Server.Progress;
using Game.Server.Summon;

namespace Game.Server.Tests.Progress;

/// <summary>Sections 5.1, 5.2 and 12 until they are in /config, and a second game in which no number is the same.</summary>
internal static class ProgressSamples
{
    public const string Crystal = "crystals";

    public static GameCalendar Calendar { get; } = new(4, DayOfWeek.Monday);

    public static PlayerFacts Beginner { get; } = new(1);

    /// <summary>3 chapters of 10, all Normal ones and then all Hard ones. A Hard stage needs its chapter in Normal and the Hard one before it.</summary>
    public static StoryStage[] SpecStages { get; } =
    [
        .. from n in Enumerable.Range(0, 30) select new StoryStage(Normal(n), (n / 10) + 1, null, n == 0 ? [] : [Normal(n - 1)], Goals(3, 1)),
        .. from n in Enumerable.Range(0, 30) select new StoryStage(Hard(n), (n / 10) + 1, Normal(n), n == 0 ? [Normal(9)] : [Normal((n / 10 * 10) + 9), Hard(n - 1)], Goals(3, 1)),
    ];

    public static UnlockRow[] SpecUnlocks { get; } =
    [
        new(Feature.DailyMissions, Stage: "s1_3"), new(Feature.Shop, Stage: "s1_3"), new(Feature.EquipmentUpgrade, Stage: "s1_5"),
        new(Feature.Friends, Stage: "s1_10"), new(Feature.Coop, Stage: "s1_10"), new(Feature.GiantBosses, Chapter: 1), new(Feature.Arena, Rank: 10),
        new(Feature.Awakening, Chapter: 2), new(Feature.Guilds, Rank: 15), new(Feature.WeeklyRaid, Rank: 20, Unit: UnitNeed.AwakenedUnit),
        new(Feature.Ascension, Unit: UnitNeed.AscendedUnitAtCap),
    ];

    public static SummonRules FreeBanner { get; } = new()
    {
        Id = "free_test",
        Tiers = [new(PullTier.Star5, 540, ["u_five_1", "u_five_2", "u_five_3"]), new(PullTier.Ascended, 160, ["u_asc_1", "u_asc_2"]), new(PullTier.Star4, 9_300, ["u_four_1", "u_four_2"])],
        Featured = null,
        FeaturedShareBp = 0,
        SoftFrom = 0,
        SoftStepBp = 0,
        HardAt = null,
        MultiCount = 11,
        MultiFloor = PullTier.Star5,
        ChoiceAfter = null,
    };

    public static FirstSessionRules SpecSession { get; } = new(["u08", "u10", "u12"], new(FreeBanner, 10), ["s1_1"], ["s1_2", "s1_3"]);

    public static DailyStage[] SpecDaily { get; } =
        [new("d_xp", null), .. from what in new[] { "evo", "gear" } from element in Elements select new DailyStage($"d_{what}_{element}", element)];

    public static Dictionary<DayOfWeek, IReadOnlyList<string>> SpecWeek { get; } = new()
    {
        [DayOfWeek.Monday] = ["fire"],
        [DayOfWeek.Tuesday] = ["water"],
        [DayOfWeek.Wednesday] = ["earth"],
        [DayOfWeek.Thursday] = ["light"],
        [DayOfWeek.Friday] = ["dark"],
        [DayOfWeek.Saturday] = Elements,
        [DayOfWeek.Sunday] = Elements,
    };

    public static ProgressBook Spec { get; } = Book();

    /// <summary>One chapter 4 with a fork, two goals here and none there, two starters, a draw of three.</summary>
    public static StoryStage[] OddStages { get; } =
    [
        new("a", 4, null, [], [new("fast", [new("gold", 70), new("gem", 2)])]),
        new("b", 4, null, [], []),
        new("a_hard", 4, "a", ["b", "a"], [new("fast", [new("gem", 9)]), new("alone", [new("gem", 5), new("dust", 1)])]),
        new("c", 7, null, ["b"], []),
        new("d", 7, null, ["a", "c"], []),
    ];

    public static UnlockRow[] OddUnlocks { get; } =
        [.. Enum.GetValues<Feature>().Select(feature => new UnlockRow(feature, Rank: 3 + (int)feature)).Skip(2),
            new(Feature.Shop, Stage: "a", Chapter: 7, Rank: 2, Unit: UnitNeed.AscendedUnitAtCap), new(Feature.DailyMissions, Unit: UnitNeed.AwakenedUnit)];

    public static FirstSummonRules OddSummon { get; } = new(
        FreeBanner with { Id = "odd", Tiers = [new(PullTier.Ascended, 2_500, ["x"]), new(PullTier.Star3, 7_500, ["y", "z"])], MultiCount = 3, MultiFloor = PullTier.Ascended }, 2);

    public static ProgressBook Odd { get; } = Book(OddStages, OddUnlocks, new(["p", "q"], OddSummon, ["b", "c"], ["a"]), [new("m", "moon"), new("s", "sun")],
        Enum.GetValues<DayOfWeek>().ToDictionary(day => day, day => (IReadOnlyList<string>)(day == DayOfWeek.Thursday ? ["moon"] : ["sun"])), new(17, DayOfWeek.Thursday));

    private static string[] Elements => ["fire", "water", "earth", "light", "dark"];

    /// <summary>The game of the spec, with these parts in place of its own.</summary>
    public static ProgressBook Book(
        StoryStage[]? stages = null, UnlockRow[]? unlocks = null, FirstSessionRules? session = null, DailyStage[]? daily = null, Dictionary<DayOfWeek, IReadOnlyList<string>>? week = null, GameCalendar? calendar = null)
    {
        var book = new StageBook(stages ?? SpecStages);
        return new(book, new(daily ?? SpecDaily, week ?? SpecWeek, calendar ?? Calendar), new(unlocks ?? SpecUnlocks, book), new(session ?? SpecSession, book));
    }

    public static string Normal(int n) => $"s{(n / 10) + 1}_{(n % 10) + 1}";

    public static string Hard(int n) => $"h{(n / 10) + 1}_{(n % 10) + 1}";

    public static StageGoal[] Goals(int count, int crystals) => [.. Enumerable.Range(1, count).Select(i => new StageGoal($"goal{i}", [new(Crystal, crystals)]))];

    public static DateTimeOffset T(string utc) => DateTimeOffset.Parse(utc + "Z", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>A Monday.</summary>
    public static DateTimeOffset Noon { get; } = T("2026-03-02 12:00");

    /// <summary>Saved, the app killed, read again.</summary>
    public static ProgressState Saved(ProgressState state) => JsonSerializer.Deserialize<ProgressState>(JsonSerializer.Serialize(state))!;

    public static string Text(ProgressState state) => JsonSerializer.Serialize(new
    {
        state.Session,
        Won = state.Story.Won.Order(StringComparer.Ordinal),
        Goals = state.Story.Goals.Select(goal => $"{goal.Stage}/{goal.Goal}").Order(StringComparer.Ordinal),
        Opened = state.Story.Opened.Order(StringComparer.Ordinal),
        Chapters = state.Story.Chapters.Order(),
        Features = state.Features.Order(),
    });

    public static ProgressChange Good(ProgressAnswer<ProgressChange> answer)
    {
        Assert.Null(answer.Refused);
        return answer.Change!;
    }

    public static void Refused(ProgressRefusal reason, ProgressAnswer<ProgressChange> answer) => Assert.Equal((reason, null), (answer.Refused, answer.Change));

    /// <summary>For content that must not load: the reason counts, not only that it fails.</summary>
    public static void Broken(string reason, Action load) => Assert.Contains(reason, Assert.Throws<ArgumentException>(load).Message, StringComparison.Ordinal);

    /// <summary>A player who is through the first session of the spec.</summary>
    public static ProgressState Through(ProgressBook? book = null, PlayerFacts? facts = null)
    {
        book ??= Spec;
        facts ??= Beginner;
        var state = At(FirstStep.FirstStages, book, facts);
        state = Good(book.Win(state, facts, "s1_1", [], Noon)).After;
        state = book.Report(book.Report(state, facts, GrowthDeed.LeveledUp).After, facts, GrowthDeed.Equipped).After;
        state = Win(book, state, facts, "s1_2", "s1_3");
        return Good(book.Pass(state, facts, FirstStep.Home)).After;
    }

    /// <summary>At one of the steps up to the first stage.</summary>
    public static ProgressState At(FirstStep step, ProgressBook? book = null, PlayerFacts? facts = null)
    {
        book ??= Spec;
        facts ??= Beginner;
        var state = book.Settle(ProgressState.New, facts).After;
        while (state.Session.Next < step)
        {
            state = state.Session.Next switch
            {
                FirstStep.Starter => Good(book.ChooseStarter(state, facts, "u10")).After,
                FirstStep.FreeSummon => Good(book.Keep(Good(book.Draw(state, facts, 0, limit => limit - 1)).After, facts, 1)).After,
                var other => Good(book.Pass(state, facts, other)).After,
            };
        }
        return state;
    }

    public static ProgressState Win(ProgressBook book, ProgressState state, PlayerFacts facts, params string[] stages) =>
        stages.Aggregate(state, (now, stage) => Good(book.Win(now, facts, stage, [], Noon)).After);
}
