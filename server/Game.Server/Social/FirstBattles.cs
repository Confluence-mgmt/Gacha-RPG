using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

/// <param name="Paid">The players, not their codes, for whom something was given. Never taken out again, whatever happens to the friendship.</param>
/// <param name="Total">All that was given so far.</param>
public sealed record MetPlayers(long Player, IReadOnlySet<long> Paid, long Total);

/// <param name="Gives">Empty: nobody new, or the most was reached.</param>
public sealed record MetChange(MetPlayers After, IReadOnlyList<ItemAmount> Gives);

/// <summary>Something small for the first battle with each new person.</summary>
public sealed class FirstBattles
{
    private readonly FirstBattleRules rules;

    /// <exception cref="ArgumentException">The rules are nonsense.</exception>
    public FirstBattles(FirstBattleRules rules)
    {
        Need(Good(rules.Each) && rules.MostTotal >= 0, "the first battle gives nothing, or its limit is below zero");
        this.rules = rules;
    }

    /// <summary>Call it once for each player of a battle that was fought to its end.</summary>
    /// <param name="others">Those who really played, the player not among them. A borrowed unit is nobody.</param>
    public MetChange After(MetPlayers met, IReadOnlyCollection<long> others)
    {
        Need(!others.Contains(met.Player) && met.Total >= 0, "a player met itself, or a sum is broken");
        var paid = met.Paid.ToHashSet();
        var total = met.Total;
        foreach (var other in others.Order())
        {
            // Whoever comes after the last one is not written down: the list stays short.
            if (total >= rules.MostTotal) break;
            if (paid.Add(other)) total += Math.Min(rules.Each.Count, rules.MostTotal - total);
        }
        return total == met.Total ? new(met, []) : new(met with { Paid = paid, Total = total }, [new(rules.Each.Item, total - met.Total)]);
    }
}
