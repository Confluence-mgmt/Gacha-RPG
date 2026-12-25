using System.Collections.Immutable;

namespace Game.Server.Progress;

/// <summary>The steps of 5.1 in their order. The first one there, the guest account, is over before anything is saved. Saved by name.</summary>
public enum FirstStep { AgeQuestion, OpeningFight, StoryScene, Starter, FreeSummon, FirstStages, Grow, LaterStages, Home, Finished }

public enum GrowthDeed { LeveledUp, Equipped }

/// <param name="Starters">The player chooses one, once.</param>
/// <param name="FirstStages">To win before the player learns to make a unit stronger: stage 1-1.</param>
/// <param name="LaterStages">To win after it: stages 1-2 and 1-3.</param>
public sealed record FirstSessionRules(IReadOnlyList<string> Starters, FirstSummonRules Summon, IReadOnlyList<string> FirstStages, IReadOnlyList<string> LaterStages);

/// <param name="Next">The step the player is at. It never goes back, also when the config changes.</param>
/// <param name="Starter">Null: not chosen yet.</param>
/// <param name="LeveledUp">Also true when it was done before its step.</param>
public sealed record FirstSessionState(FirstStep Next, string? Starter, FirstSummonState Summon, bool LeveledUp, bool Equipped)
{
    public static FirstSessionState New { get; } = new(FirstStep.AgeQuestion, null, FirstSummonState.New, false, false);
}

/// <param name="Units">For the box.</param>
public sealed record FirstSessionChange(FirstSessionState After, IReadOnlyList<string> Units);

/// <summary>The first session, step by step. What is saved says where to go on, however long the app was closed.</summary>
public sealed class FirstSession
{
    private readonly ImmutableArray<string> starters;
    private readonly ImmutableArray<string> firstStages;
    private readonly ImmutableArray<string> laterStages;

    /// <exception cref="ArgumentException">The rules make no sense.</exception>
    public FirstSession(FirstSessionRules rules, StageBook stages)
    {
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(stages);
        Need(rules.Starters.Count >= 2 && !rules.Starters.Any(string.IsNullOrWhiteSpace), "no choice of starters, or an empty one");
        Need(rules.Starters.Distinct(StringComparer.Ordinal).Count() == rules.Starters.Count, "a starter is there twice");
        Need(rules.FirstStages.Count > 0 && rules.LaterStages.Count > 0, "a step has no stages");
        // Otherwise a new player could stand before a closed stage for ever.
        var won = StoryState.New;
        foreach (var id in rules.FirstStages.Concat(rules.LaterStages))
        {
            Need(!won.Won.Contains(id), $"{id} is there twice");
            Need(stages.IsOpen(won, id), $"{id} is not there, or not open when it is its turn");
            won = won with { Won = won.Won.Add(id) };
        }
        starters = [.. rules.Starters];
        firstStages = [.. rules.FirstStages];
        laterStages = [.. rules.LaterStages];
        Summon = new(rules.Summon);

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(rules));
        }
    }

    public FirstSummon Summon { get; }

    public IReadOnlyList<string> Starters => starters;

    /// <summary>The player has seen a step that gives nothing: the age question, the first fight, the scene, Home.</summary>
    public ProgressAnswer<FirstSessionChange> Pass(FirstSessionState state, FirstStep step)
    {
        Check(state);
        if (step is not (FirstStep.AgeQuestion or FirstStep.OpeningFight or FirstStep.StoryScene or FirstStep.Home)) return No(ProgressRefusal.StepNeedsItsDeed);
        return Order(state, step) is { } reason ? No(reason) : Yes(state with { Next = step + 1 });
    }

    public ProgressAnswer<FirstSessionChange> ChooseStarter(FirstSessionState state, string id)
    {
        Check(state);
        if (state.Starter != null) return No(ProgressRefusal.StarterChosen);
        if (Order(state, FirstStep.Starter) is { } reason) return No(reason);
        return starters.Contains(id, StringComparer.Ordinal) ? Yes(state with { Next = FirstStep.FreeSummon, Starter = id }, [id]) : No(ProgressRefusal.UnknownStarter);
    }

    /// <summary>See <see cref="FirstSummon.Draw"/>.</summary>
    public ProgressAnswer<FirstSessionChange> Draw(FirstSessionState state, int seen, Func<int, int> below, int config = 0, bool known = true)
    {
        Check(state);
        if (state.Next < FirstStep.FreeSummon) return No(ProgressRefusal.StepNotYet);
        var answer = Summon.Draw(state.Summon, seen, below, config, known);
        return answer.Change is { } drawn ? Yes(state with { Summon = drawn.After }) : No(answer.Refused!.Value);
    }

    /// <summary>See <see cref="FirstSummon.Keep"/>.</summary>
    public ProgressAnswer<FirstSessionChange> Keep(FirstSessionState state, int seen, int config = 0, bool known = true)
    {
        Check(state);
        if (state.Next < FirstStep.FreeSummon) return No(ProgressRefusal.StepNotYet);
        var answer = Summon.Keep(state.Summon, seen, config, known);
        return answer.Change is { } kept ? Yes(state with { Next = FirstStep.FirstStages, Summon = kept.After }, kept.Units) : No(answer.Refused!.Value);
    }

    /// <summary>Whether this stage is too early in the first session: any before a draw is kept, others than the first ones before the growth. Whether the stage itself is open is another question.</summary>
    public bool IsTooEarly(FirstSessionState state, StoryState story, string stage) =>
        state.Next < FirstStep.FirstStages || (state.Next < FirstStep.LaterStages && !firstStages.Contains(stage, StringComparer.Ordinal) && !story.Won.Contains(stage));

    /// <summary>Goes on over every step whose deed is done.</summary>
    public FirstSessionState Settle(FirstSessionState state, StoryState story)
    {
        Check(state);
        var next = state.Next;
        if (next == FirstStep.FirstStages && firstStages.All(story.Won.Contains)) next = FirstStep.Grow;
        if (next == FirstStep.Grow && state.LeveledUp && state.Equipped) next = FirstStep.LaterStages;
        if (next == FirstStep.LaterStages && laterStages.All(story.Won.Contains)) next = FirstStep.Home;
        return state with { Next = next };
    }

    /// <summary>The stage to play in this step. Null: the step is no battle of the story.</summary>
    internal string? StageToPlay(FirstSessionState state, StageBook stages, StoryState story)
    {
        // A config that changed in between can put a new stage of the step before in the way: then that one.
        var candidates = state.Next switch
        {
            FirstStep.FirstStages => firstStages,
            FirstStep.LaterStages => laterStages.AddRange(firstStages),
            _ => [],
        };
        return candidates.FirstOrDefault(id => !story.Won.Contains(id) && stages.IsOpen(story, id));
    }

    private static ProgressRefusal? Order(FirstSessionState state, FirstStep step) =>
        state.Next == step ? null : state.Next > step ? ProgressRefusal.StepDone : ProgressRefusal.StepNotYet;

    private static void Check(FirstSessionState state)
    {
        var good = Enum.IsDefined(state.Next)
            && state.Starter != null == state.Next > FirstStep.Starter
            && state.Summon.Kept == state.Next > FirstStep.FreeSummon
            && (state.Summon.Number == 0 || state.Next >= FirstStep.FreeSummon);
        if (!good) throw new ArgumentException($"step {state.Next} with starter {state.Starter}, draw {state.Summon.Number}, kept: {state.Summon.Kept}, cannot be", nameof(state));
    }

    private static ProgressAnswer<FirstSessionChange> Yes(FirstSessionState after, IReadOnlyList<string>? units = null) => ProgressAnswer<FirstSessionChange>.Yes(new(after, units ?? []));

    private static ProgressAnswer<FirstSessionChange> No(ProgressRefusal reason) => ProgressAnswer<FirstSessionChange>.No(reason);
}
