using System.Collections.Immutable;
using Game.Server.Daily;

namespace Game.Server.Progress;

public enum ProgressRefusal
{
    /// <summary>This step of the first session is over.</summary>
    StepDone,
    /// <summary>Steps of the first session before this one are still open.</summary>
    StepNotYet,
    /// <summary>This step ends by what it is about, not by saying that it is over.</summary>
    StepNeedsItsDeed,
    UnknownStarter,
    /// <summary>The starter is chosen, for ever.</summary>
    StarterChosen,
    /// <summary>The free summon is over: one result is kept.</summary>
    AlreadyKept,
    NothingDrawn,
    /// <summary>The phone shows another draw than the last one. Show the last one and ask again.</summary>
    OldDraw,
    NoRedrawLeft,
    /// <summary>The last draw holds a unit that is not in the game any more. Another draw costs nothing.</summary>
    DrawLost,
    UnknownStage,
    /// <summary>A stage before it is not won.</summary>
    StageClosed,
    /// <summary>A daily stage of another day.</summary>
    NotToday,
    FeatureLocked,
}

/// <param name="Refused">Null: it can be done.</param>
/// <param name="Change">What to save and to give. Null when refused: then nothing.</param>
public sealed record ProgressAnswer<T>(ProgressRefusal? Refused, T? Change)
    where T : class
{
    internal static ProgressAnswer<T> Yes(T change) => new(null, change);

    internal static ProgressAnswer<T> No(ProgressRefusal reason) => new(reason, null);
}

/// <summary>All that is saved for a player in here. Save it whole, in the change that gives what came with it.</summary>
/// <param name="Features">What was open once. It never closes again, whatever the config says later.</param>
public sealed record ProgressState(FirstSessionState Session, StoryState Story, ImmutableHashSet<Feature> Features)
{
    public static ProgressState New { get; } = new(FirstSessionState.New, StoryState.New, []);
}

/// <summary>What other features know about the player. Read it under the lock of the player.</summary>
/// <param name="Rank">With the XP of the battle that is reported right now.</param>
/// <param name="HasAwakenedUnit">Owns a unit that was awakened, also one that has ascended since.</param>
/// <param name="HasAscendedAtCap">Owns a unit that was summoned as Ascended and is at its level cap.</param>
public sealed record PlayerFacts(int Rank, bool HasAwakenedUnit = false, bool HasAscendedAtCap = false);

/// <param name="Gets">Each item once.</param>
/// <param name="Units">Ids of units that enter the box, each entry one unit.</param>
/// <param name="Opened">Features that are open from now on, for the message on the screen.</param>
public sealed record ProgressChange(ProgressState After, IReadOnlyList<ItemAmount> Gets, IReadOnlyList<string> Units, IReadOnlyList<Feature> Opened);
