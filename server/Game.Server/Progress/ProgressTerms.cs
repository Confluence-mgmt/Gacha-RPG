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

    /// <summary>
    /// The one place to change when the config has these (T-055). Until then the story is closed. The numbers: spec 5.1, 5.2 and 12.
    /// Only the starters are there today.
    /// </summary>
    public static ProgressTerms From(GameConfig config)
    {
        var days = DailyRules.From(config);
        return new()
        {
            Story = null,
            Unlocks = null,
            Starters = config.Tables.UnitTable.All.Where(unit => unit.Starter).Select(unit => unit.Id).ToArray() is { Length: > 0 } starters ? starters : null,
            FirstStages = null,
            LaterStages = null,
            FreeBanner = null,
            Redraws = null,
            Daily = null,
            Week = null,
            Calendar = new(days.DayStartsAtUtcHour, days.WeekStartsOn),
        };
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
