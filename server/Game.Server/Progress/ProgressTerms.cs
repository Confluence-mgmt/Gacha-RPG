using Game.Config;
using Game.Server.Daily;
using Game.Server.Summon;

namespace Game.Server.Progress;

/// <summary>What /config has to say about the story, the first session and the unlocks. Null: it does not say it yet.</summary>
public sealed record ProgressTerms
{
    /// <summary>In the order they are played. All of them are out: one that comes later comes with a later config.</summary>
    public required IReadOnlyList<StoryStage>? Story { get; init; }

    public required IReadOnlyList<UnlockRow>? Unlocks { get; init; }

    public required IReadOnlyList<string>? Starters { get; init; }

    /// <summary>To win before the player learns to make a unit stronger, and after it.</summary>
    public required IReadOnlyList<string>? FirstStages { get; init; }

    public required IReadOnlyList<string>? LaterStages { get; init; }

    public required SummonRules? FreeBanner { get; init; }

    public required int? Redraws { get; init; }

    public required IReadOnlyList<DailyStage>? Daily { get; init; }

    /// <summary>The elements of each day.</summary>
    public required IReadOnlyDictionary<DayOfWeek, IReadOnlyList<string>>? Week { get; init; }

    /// <summary>The one of energy and missions.</summary>
    public required GameCalendar Calendar { get; init; }

    /// <summary>All of it stands in stages.json, the starters in units.json. A version from before that has none of it, and the story is closed.</summary>
    public static ProgressTerms From(GameConfig config)
    {
        var days = DailyRules.From(config);
        var rules = config.Story;
        // The list is the order of play. The table is sorted by id, and there "s1_10" stands before "s1_2".
        Stage[] story = [.. config.Tables.StageTable.All.Where(stage => stage.Story is not null)
            .OrderBy(stage => stage.Story!.HardOf is not null).ThenBy(stage => stage.Story!.Chapter).ThenBy(stage => stage.Story!.Number)];
        Stage[] daily = [.. config.Tables.StageTable.All.Where(stage => stage.Daily is not null)];
        return new()
        {
            Story = story.Length == 0 ? null : [.. story.Select(stage => PlaceOf(stage.Id, stage.Story!))],
            Unlocks = rules is null ? null : [.. rules.Unlocks.Select(row => new UnlockRow(
                Enum.Parse<Feature>(row.Feature.ToString()), row.Stage, row.Chapter, row.Rank, row.Unit is { } unit ? Enum.Parse<UnitNeed>(unit.ToString()) : null, row.Closed))],
            Starters = config.Tables.UnitTable.All.Where(unit => unit.Starter).Select(unit => unit.Id).ToArray() is { Length: > 0 } starters ? starters : null,
            FirstStages = rules?.FirstSession.FirstStages,
            LaterStages = rules?.FirstSession.LaterStages,
            FreeBanner = rules is null ? null : BannerOf(config, rules.FirstSession.FreeSummon),
            Redraws = rules?.FirstSession.FreeSummon.Redraws,
            Daily = daily.Length == 0 ? null : [.. daily.Select(stage => new DailyStage(stage.Id, stage.Daily!.Element is { } element ? Word(element) : null))],
            Week = rules is null ? null : rules.Week.All().Select((elements, i) => (Day: (DayOfWeek)((i + 1) % 7), Elements: (IReadOnlyList<string>)[.. elements.Select(Word)]))
                .ToDictionary(day => day.Day, day => day.Elements),
            Calendar = new(days.DayStartsAtUtcHour, days.WeekStartsOn),
        };
    }

    private static StoryStage PlaceOf(string id, StoryPlace place) => new(id, place.Chapter, place.HardOf, place.After, [.. place.Goals.Select(goal => new StageGoal(
        goal.Id, Amounts(goal.Gets), new(CountOf(goal.Count), goal.Most)))], Amounts(place.First));

    private static ItemAmount[] Amounts(IReadOnlyList<Reward> gets) => [.. gets.Select(one => new ItemAmount(one.Id ?? "", one.Count))];

    private static GoalCount CountOf(BonusCount kind) => kind switch
    {
        BonusCount.Falls => GoalCount.Falls,
        BonusCount.TimeMs => GoalCount.Time,
        BonusCount.Units => GoalCount.Units,
        _ => throw new InvalidOperationException($"stages.json counts {kind} for a goal, and the server does not know it"),
    };

    /// <summary>As the app and the texts call it, in the way of the config.</summary>
    private static string Word(Element element) => element.ToString().ToLowerInvariant();

    /// <summary>Nothing is counted: no guarantee, no rise, no featured one.</summary>
    private static SummonRules BannerOf(GameConfig config, FreeSummon free)
    {
        (PullTier Tier, int Rate)[] rates = [(PullTier.Ascended, free.RatesBp.Ascended), (PullTier.Star5, free.RatesBp.Star5), (PullTier.Star4, free.RatesBp.Star4), (PullTier.Star3, free.RatesBp.Star3)];
        return new()
        {
            Id = free.Id,
            Tiers = [.. rates.Where(line => line.Rate > 0).Select(line => new TierLine(line.Tier, line.Rate, [.. free.Pool.Where(id => TierOf(id) == line.Tier)]))],
            Featured = null,
            FeaturedShareBp = 0,
            SoftFrom = 0,
            SoftStepBp = 0,
            HardAt = null,
            MultiCount = free.MultiCount,
            MultiFloor = Enum.Parse<PullTier>(free.MultiFloor.ToString()),
            ChoiceAfter = null,
        };

        PullTier? TierOf(string id) => config.Tables.UnitTable.TryFindById(id, out var unit) ? ProgressContent.PulledAs(unit.Tier) : null;
    }

    /// <summary>For the log, in the words of whoever writes the config. Empty: all is there.</summary>
    internal IReadOnlyList<string> Missing()
    {
        (object? There, string What)[] all =
        [
            (Story, "chapter, hardOf, after and goals of each stage of the story"),
            (Unlocks, "the table of what unlocks when"),
            (Starters, "units marked as starter"),
            (FirstStages, "the stages to win before the step of growing in the first session"),
            (LaterStages, "the stages to win after it"),
            (FreeBanner, "the banner of the free summon, without hardAt"),
            (Redraws, "how often the free summon can be drawn again"),
            (Daily, "the daily stages with their elements"),
            (Week, "the elements of each day of the week"),
        ];
        return [.. all.Where(one => one.There is null).Select(one => one.What)];
    }
}

/// <summary>The terms of any config: a battle keeps the config that it began with, which may no longer be the live one.</summary>
public sealed record ProgressTermsOf(Func<GameConfig, ProgressTerms> Config);
