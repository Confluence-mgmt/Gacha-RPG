using System.Collections.Immutable;
using Game.Config;
using Game.Server.Progress;

namespace Game.Server.Ranks;

/// <param name="Xp">Since this rank began.</param>
public sealed record RankState(int Rank, long Xp);

/// <summary>How XP becomes ranks (ruling R56). No clock and no database.</summary>
public sealed class RankBook
{
    /// <summary>All of a reward, in basis points.</summary>
    public const int Whole = 10_000;

    private readonly int xpPerEnergy;
    private readonly ImmutableArray<long> needs;

    /// <exception cref="ArgumentException">The table makes no sense.</exception>
    public RankBook(PlayerRankRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.Problems() is [var problem, ..]) throw new ArgumentException(problem, nameof(rules));
        (xpPerEnergy, needs) = (rules.XpPerEnergy, [.. rules.Needs()]);
    }

    public int LastRank => needs.Length + 1;

    /// <summary>The XP from this rank to the next. Null at the last one, and above it: a config with fewer ranks takes none away.</summary>
    public long? NeedOf(int rank) => rank < 1 ? throw new ArgumentOutOfRangeException(nameof(rank), rank, "ranks count from 1") : rank < LastRank ? needs[rank - 1] : null;

    /// <summary>Rounded down (ruling R50).</summary>
    public long XpFor(int energy, int shareBp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(energy);
        ArgumentOutOfRangeException.ThrowIfNegative(shareBp);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(shareBp, Whole);
        return (long)energy * xpPerEnergy * shareBp / Whole;
    }

    /// <summary>All ranks that it is enough for, at once. The rest stays, also at the last rank: if there are more some day, it counts.</summary>
    public RankState Earn(RankState now, long xp)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(xp);
        var after = now with { Xp = checked(now.Xp + xp) };
        while (NeedOf(after.Rank) is { } need && after.Xp >= need) after = new(after.Rank + 1, after.Xp - need);
        return after;
    }

    /// <exception cref="InvalidOperationException">One of them waits for a rank that nobody can reach.</exception>
    public void NeedRanksOf(IEnumerable<UnlockRow> unlocks)
    {
        foreach (var row in unlocks)
            if (row.Rank > LastRank) throw new InvalidOperationException($"{row.Feature} opens at rank {row.Rank}, but player_ranks.json ends at rank {LastRank}");
    }
}
