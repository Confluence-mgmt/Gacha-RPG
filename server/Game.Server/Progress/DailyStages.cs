using System.Collections.Immutable;
using Game.Server.Daily;

namespace Game.Server.Progress;

/// <param name="Element">Open on the days of this element. Null: every day.</param>
public sealed record DailyStage(string Id, string? Element);

/// <param name="Until">The next day begins, other stages open.</param>
public sealed record DailyLook(IReadOnlyList<DailyStage> Open, DateTimeOffset Until);

/// <summary>The stages that change with the day of the week. The day is that of <see cref="GameCalendar"/>.</summary>
public sealed class DailyStages
{
    private readonly GameCalendar calendar;
    private readonly ImmutableArray<DailyStage> stages;
    private readonly ImmutableDictionary<DayOfWeek, ImmutableHashSet<string>> week;

    /// <param name="stages">In the order of the screen.</param>
    /// <param name="week">The elements of each day of the week.</param>
    /// <exception cref="ArgumentException">They make no sense.</exception>
    public DailyStages(IReadOnlyList<DailyStage> stages, IReadOnlyDictionary<DayOfWeek, IReadOnlyList<string>> week, GameCalendar calendar)
    {
        ArgumentNullException.ThrowIfNull(stages);
        ArgumentNullException.ThrowIfNull(week);
        ArgumentNullException.ThrowIfNull(calendar);
        Need(stages.All(stage => !string.IsNullOrWhiteSpace(stage?.Id)), "a daily stage has no id");
        Need(stages.DistinctBy(stage => stage.Id, StringComparer.Ordinal).Count() == stages.Count, "a daily stage is there twice");
        Need(Enum.GetValues<DayOfWeek>().All(day => week.GetValueOrDefault(day) != null) && week.Count == Enum.GetValues<DayOfWeek>().Length, "the week does not have its seven days");
        this.week = week.ToImmutableDictionary(day => day.Key, day => day.Value.ToImmutableHashSet(StringComparer.Ordinal));
        this.stages = [.. stages];
        this.calendar = calendar;
        var elements = this.week.Values.SelectMany(day => day).ToHashSet(StringComparer.Ordinal);
        Need(stages.All(stage => stage.Element == null || elements.Contains(stage.Element)), "a daily stage has an element that no day has");
        Need(elements.All(element => stages.Any(stage => stage.Element == element)), "a day has an element that no daily stage has");
        Need(this.week.Keys.All(day => OpenOn(day).Any()), "on one day no daily stage is open");

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(stages));
        }
    }

    internal IEnumerable<string> Ids => stages.Select(stage => stage.Id);

    public bool Has(string id) => stages.Any(stage => stage.Id == id);

    public bool IsOpen(string id, DateTimeOffset now) => OpenOn(calendar.DayOf(now).DayOfWeek).Any(stage => stage.Id == id);

    /// <summary>For the screen. There is always at least one.</summary>
    public DailyLook Look(DateTimeOffset now)
    {
        var day = calendar.DayOf(now);
        return new([.. OpenOn(day.DayOfWeek)], calendar.StartOf(day.AddDays(1)));
    }

    private IEnumerable<DailyStage> OpenOn(DayOfWeek day) => stages.Where(stage => stage.Element == null || week[day].Contains(stage.Element));
}
