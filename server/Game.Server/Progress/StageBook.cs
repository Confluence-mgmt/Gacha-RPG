using System.Collections.Immutable;
using Game.Server.Daily;

namespace Game.Server.Progress;

/// <summary>What the server counts in the battle that it played again.</summary>
public enum GoalCount
{
    /// <summary>How often units of the player fell, also when they were revived.</summary>
    Falls,
    /// <summary>The length of the battle at normal speed, in milliseconds.</summary>
    Time,
    /// <summary>The size of the team.</summary>
    Units,
}

/// <param name="Most">Met with so much or less.</param>
public sealed record GoalNeed(GoalCount Count, int Most);

/// <param name="Id">Within its stage. Never used again for another goal.</param>
/// <param name="Need">What a battle has to show. Who works out the battle reads it, the rules in here do not.</param>
public sealed record StageGoal(string Id, IReadOnlyList<ItemAmount> Gets, GoalNeed? Need = null);

/// <summary>A stage of the story as /config has it. Its id never changes, also when it moves.</summary>
/// <param name="HardOf">The Normal stage that this is the Hard one of. Null: this is a Normal one. It must be won before, directly or not. Whatever else a Hard one waits for stands in After.</param>
/// <param name="After">Open when all of these are won. Empty: open from the start.</param>
/// <param name="First">For the first win alone, whatever goals it met. Null: nothing but the goals.</param>
public sealed record StoryStage(string Id, int Chapter, string? HardOf, IReadOnlyList<string> After, IReadOnlyList<StageGoal> Goals, IReadOnlyList<ItemAmount>? First = null);

public sealed record DoneGoal(string Stage, string Goal);

/// <param name="Goals">Paid, so never again.</param>
/// <param name="Opened">Stages that were open once, so they stay open when the config changes.</param>
/// <param name="Chapters">Those that were won once, together with all before them. They stay won when a stage comes in or moves.</param>
public sealed record StoryState(ImmutableHashSet<string> Won, ImmutableHashSet<DoneGoal> Goals, ImmutableHashSet<string> Opened, ImmutableHashSet<int> Chapters)
{
    public static StoryState New { get; } = new([], [], [], []);
}

/// <param name="GoalsDone">Of the goals the stage has now.</param>
public sealed record StageLine(StoryStage Stage, bool Open, bool Won, IReadOnlyList<string> GoalsDone);

/// <param name="Gets">Each item once.</param>
public sealed record StoryChange(StoryState After, IReadOnlyList<ItemAmount> Gets);

/// <summary>Which stages of the story are open, and what their goals pay. No clock and no database in here.</summary>
public sealed class StageBook
{
    private readonly ImmutableArray<StoryStage> stages;
    private readonly Dictionary<string, StoryStage> byId = new(StringComparer.Ordinal);

    /// <param name="stages">In the order they are played: a stage comes after those that open it.</param>
    /// <exception cref="ArgumentException">The stages make no sense.</exception>
    public StageBook(IReadOnlyList<StoryStage> stages)
    {
        ArgumentNullException.ThrowIfNull(stages);
        var before = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal); // all that has to be won, directly or not
        foreach (var stage in stages)
        {
            Need(!string.IsNullOrWhiteSpace(stage?.Id), "a stage has no id");
            var id = stage!.Id;
            Need(!byId.ContainsKey(id), $"{id} is there twice");
            Need(stage.Chapter >= 1, $"{id}: chapters count from 1");
            Need(stage.After != null && stage.Goals != null, $"{id}: a list is missing");
            foreach (var other in stage.After!) Need(other != null && byId.ContainsKey(other), $"{id}: {other} does not come before it in the list");
            before[id] = [.. stage.After, .. stage.After.SelectMany(other => before[other])];
            if (stage.HardOf == null)
            {
                Need(stage.After.All(other => byId[other].HardOf == null), $"{id}: a Normal stage waits for a Hard one");
            }
            else
            {
                Need(byId.TryGetValue(stage.HardOf, out var normal) && normal.HardOf == null, $"{id}: {stage.HardOf} is no Normal stage before it");
                Need(before[id].Contains(stage.HardOf), $"{id} would open before {stage.HardOf} is won");
                Need(normal!.Chapter == stage.Chapter, $"{id} and {stage.HardOf} are in two chapters");
            }
            Need(stage.Goals!.All(goal => !string.IsNullOrWhiteSpace(goal?.Id) && Amounts.Good(goal!.Gets)), $"{id}: a goal has no id, or no reward or a broken one");
            Need(stage.Goals!.DistinctBy(goal => goal.Id, StringComparer.Ordinal).Count() == stage.Goals!.Count, $"{id} has a goal twice");
            Need(stage.First is null or [] || Amounts.Good(stage.First), $"{id}: a broken reward for the first win");
            byId[id] = stage with { After = [.. stage.After], First = [.. stage.First ?? []], Goals = [.. stage.Goals.Select(goal => goal with { Gets = [.. goal.Gets] })] };
        }
        this.stages = [.. stages.Select(stage => byId[stage.Id])];

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(stages));
        }
    }

    /// <summary>Null: there is no such stage.</summary>
    public StoryStage? Find(string id) => byId.GetValueOrDefault(id);

    public bool HasChapter(int chapter) => stages.Any(stage => stage.Chapter == chapter && stage.HardOf == null);

    /// <summary>All its Normal stages, as this config has them. The Hard ones are for later.</summary>
    public bool IsChapterWon(StoryState state, int chapter) =>
        HasChapter(chapter) && stages.All(stage => stage.Chapter != chapter || stage.HardOf != null || state.Won.Contains(stage.Id));

    /// <summary>The last one that is or was won together with all chapters before it. It never goes back. 0: none.</summary>
    public int LastChapterWon(StoryState state) => state.Chapters.Union(ChaptersInARow(state)).DefaultIfEmpty().Max();

    public bool IsOpen(StoryState state, string id) =>
        byId.TryGetValue(id, out var stage) && (state.Opened.Contains(id) || state.Won.Contains(id) || stage.After.All(state.Won.Contains));

    /// <summary>Writes down what is open now. <see cref="ProgressBook"/> does it after every change.</summary>
    public StoryState Settle(StoryState state) => state with
    {
        Opened = state.Opened.Union(stages.Where(stage => IsOpen(state, stage.Id)).Select(stage => stage.Id)),
        Chapters = state.Chapters.Union(ChaptersInARow(state)),
    };

    /// <summary>Pays the goals that are new, and the first win.</summary>
    /// <param name="goals">The goals that the checked battle met. Those paid before give nothing.</param>
    public ProgressAnswer<StoryChange> Win(StoryState state, string id, IEnumerable<string> goals)
    {
        if (Find(id) is not { } stage) return ProgressAnswer<StoryChange>.No(ProgressRefusal.UnknownStage);
        if (!IsOpen(state, id)) return ProgressAnswer<StoryChange>.No(ProgressRefusal.StageClosed);
        var met = goals.ToHashSet(StringComparer.Ordinal);
        if (met.FirstOrDefault(goal => stage.Goals.All(known => known.Id != goal)) is { } unknown)
            throw new ArgumentException($"{id} has no goal {unknown}", nameof(goals));
        StageGoal[] fresh = [.. stage.Goals.Where(goal => met.Contains(goal.Id) && !state.Goals.Contains(new(id, goal.Id)))];
        var after = state with { Won = state.Won.Add(id), Goals = state.Goals.Union(fresh.Select(goal => new DoneGoal(id, goal.Id))) };
        return ProgressAnswer<StoryChange>.Yes(new(after, Amounts.Merge([.. state.Won.Contains(id) ? [] : stage.First!, .. fresh.SelectMany(goal => goal.Gets)])));
    }

    /// <summary>For the map.</summary>
    public IReadOnlyList<StageLine> Look(StoryState state) =>
        [.. stages.Select(stage => new StageLine(stage, IsOpen(state, stage.Id), state.Won.Contains(stage.Id), [.. stage.Goals.Select(goal => goal.Id).Where(goal => state.Goals.Contains(new(stage.Id, goal)))]))];

    /// <summary>The first stage that is not won, Hard ones only after all Normal ones. All before it are won, so it is open. Null: all are won.</summary>
    public string? NextToWin(StoryState state) => stages.OrderBy(stage => stage.HardOf != null).FirstOrDefault(stage => !state.Won.Contains(stage.Id))?.Id;

    /// <summary>The first stage that was won and has a goal left. Null: none.</summary>
    public string? NextWithGoals(StoryState state) =>
        stages.FirstOrDefault(stage => state.Won.Contains(stage.Id) && stage.Goals.Any(goal => !state.Goals.Contains(new(stage.Id, goal.Id))))?.Id;

    private IEnumerable<int> ChaptersInARow(StoryState state) => stages.Select(stage => stage.Chapter).Distinct().Order().TakeWhile(chapter => state.Chapters.Contains(chapter) || IsChapterWon(state, chapter));
}
