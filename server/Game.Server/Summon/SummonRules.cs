namespace Game.Server.Summon;

/// <summary>
/// What a pull can give, the best last. Awakened is missing on purpose: it is grown, such a unit is pulled as Star5.
/// Hero is the featured one alone. It comes with 5 stars and is shown as such, but it is what the counter is for (ruling R83).
/// </summary>
public enum PullTier { Star3, Star4, Star5, Ascended, Hero }

/// <param name="ChanceBp">Before any rise. 10,000 is always, 1 is 0.01%. A tier that cannot come is left out, not 0.</param>
/// <param name="Pool">Ids of units or equipment, each equally likely. In the best tier: without the featured one.</param>
public sealed record TierLine(PullTier Tier, int ChanceBp, IReadOnlyList<string> Pool);

/// <summary>One banner as /config has it, with the same names. Every number comes from there, none has a default here.</summary>
public sealed record SummonRules
{
    public required string Id { get; init; }

    /// <summary>In any order. The best one is what the counter is for.</summary>
    public required IReadOnlyList<TierLine> Tiers { get; init; }

    /// <summary>Null: the best tier is its pool and nothing else.</summary>
    public required string? Featured { get; init; }

    /// <summary>How often the best tier is the featured one. When it is not, the next one is for sure.</summary>
    public required int FeaturedShareBp { get; init; }

    /// <summary>The first pull with a higher chance, counted from 1 after the last best one.</summary>
    public required int SoftFrom { get; init; }

    /// <summary>Added on that pull and again on every later one. 0: no rise.</summary>
    public required int SoftStepBp { get; init; }

    /// <summary>This pull is the best tier for sure. Null: no guarantee, as on the standard banner.</summary>
    public required int? HardAt { get; init; }

    /// <summary>How many pulls a 10+1 is: 11.</summary>
    public required int MultiCount { get; init; }

    /// <summary>The last pull of a 10+1 is at least this.</summary>
    public required PullTier MultiFloor { get; init; }

    /// <summary>After so many pulls the player picks one from the pool, once. Null: no choice.</summary>
    public required int? ChoiceAfter { get; init; }
}

/// <summary>What is kept for a player and a carry group. It goes on to the next banner of the group and never runs out.</summary>
/// <param name="SinceBest">Pulls since the last one of the best tier.</param>
/// <param name="FeaturedSure">The last best one was not the featured one, so the next is.</param>
/// <param name="Pulls">All pulls, for the choice.</param>
/// <remarks>
/// Whether the free choice was taken is not in here: it exists once per account, not once per carry group. The service needs one
/// record per account for it, with a unique key, written in the same change that gives the unit.
/// </remarks>
public sealed record SummonCounters(int SinceBest, bool FeaturedSure, int Pulls)
{
    public static SummonCounters New { get; } = new(0, false, 0);
}

/// <param name="Before">The counters this one pull was rolled with, for the record in the table of pulls.</param>
public sealed record Pulled(string Id, PullTier Tier, bool Featured, SummonCounters Before);

/// <param name="Results">In the order they were rolled.</param>
public sealed record SummonResult(IReadOnlyList<Pulled> Results, SummonCounters After);
