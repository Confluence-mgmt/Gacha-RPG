using System.Collections.Immutable;

namespace Game.Server.Progress;

/// <summary>What opens later. It is saved by its name.</summary>
public enum Feature { DailyMissions, Shop, EquipmentUpgrade, Friends, Coop, GiantBosses, Arena, Awakening, Guilds, WeeklyRaid, Ascension }

public enum UnitNeed { AwakenedUnit, AscendedUnitAtCap }

/// <summary>One line of the table in 5.2, as /config has it. All that is not null is needed, at least one thing.</summary>
/// <param name="Stage">This stage is won.</param>
/// <param name="Chapter">All Normal stages of this chapter are won.</param>
/// <param name="Closed">Why nobody can have it yet, whatever else the row says. Null: it opens as the row says.</param>
public sealed record UnlockRow(Feature Feature, string? Stage = null, int? Chapter = null, int? Rank = null, UnitNeed? Unit = null, string? Closed = null);

/// <summary>
/// Which features are open for a player. What was open once stays open, unless its row is closed: then it is not in the game, and
/// what was written down waits for the day on which it is.
/// </summary>
public sealed class UnlockBook
{
    private readonly ImmutableArray<UnlockRow> rows;
    private readonly StageBook stages;

    /// <param name="rows">Each feature once, in the order of the screen.</param>
    /// <exception cref="ArgumentException">The rows make no sense.</exception>
    public UnlockBook(IReadOnlyList<UnlockRow> rows, StageBook stages)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(stages);
        Need(rows.All(row => row != null && Enum.IsDefined(row.Feature)), "a row is empty or for an unknown feature");
        foreach (var feature in Enum.GetValues<Feature>()) Need(rows.Count(row => row.Feature == feature) == 1, $"{feature} is not there exactly once");
        foreach (var row in rows)
        {
            Need((row.Stage, row.Chapter, row.Rank, row.Unit) != (null, null, null, null), $"{row.Feature} needs nothing");
            Need(row.Stage == null || stages.Find(row.Stage) != null, $"{row.Feature}: there is no stage {row.Stage}");
            Need(row.Chapter is not { } chapter || stages.HasChapter(chapter), $"{row.Feature}: there is no chapter {row.Chapter}");
            Need(row.Rank is null or >= 1, $"{row.Feature}: ranks count from 1");
            Need(row.Unit is not { } unit || Enum.IsDefined(unit), $"{row.Feature}: no such need for a unit");
        }
        this.rows = [.. rows];
        this.stages = stages;

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(rows));
        }
    }

    /// <summary>For the screen: what each feature needs.</summary>
    public IReadOnlyList<UnlockRow> Rows => rows;

    /// <summary>
    /// Only for showing: it writes nothing down, so what it calls open can close again. Before doing anything for a feature a
    /// service asks <see cref="ProgressBook.Use"/>.
    /// </summary>
    /// <returns>Null: it is open.</returns>
    public ProgressRefusal? Check(ProgressState state, PlayerFacts facts, Feature feature)
    {
        if (!Enum.IsDefined(feature)) throw new ArgumentOutOfRangeException(nameof(feature), feature, "no such feature");
        var its = rows.Single(row => row.Feature == feature);
        return its.Closed == null && (state.Features.Contains(feature) || Meets(its, state.Story, facts)) ? null : ProgressRefusal.FeatureLocked;
    }

    /// <summary>What was not written down as open yet.</summary>
    internal IReadOnlyList<Feature> Fresh(ProgressState state, PlayerFacts facts) =>
        [.. rows.Where(row => row.Closed == null && !state.Features.Contains(row.Feature) && Meets(row, state.Story, facts)).Select(row => row.Feature)];

    private bool Meets(UnlockRow row, StoryState story, PlayerFacts facts) =>
        (row.Stage == null || story.Won.Contains(row.Stage))
        && (row.Chapter is not { } chapter || stages.IsChapterWon(story, chapter))
        && (row.Rank is not { } rank || facts.Rank >= rank)
        && row.Unit switch
        {
            null => true,
            UnitNeed.AwakenedUnit => facts.HasAwakenedUnit,
            _ => facts.HasAscendedAtCap,
        };
}
