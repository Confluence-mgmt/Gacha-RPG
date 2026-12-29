using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;

namespace Game.Balance.Tests;

/// <summary>
/// T-237: growing makes a team stronger. The robot woke Pell, and the same team at the same giant won 9 of 20 fights on auto instead of 19: from then on it saved for True Arts and gave no Arts meanwhile.
/// </summary>
public sealed class WakingTests
{
    // The first giant, where people wake somebody: they come at level 70, with small items.
    private const string Place = "fire_giant_first";
    private const int Level = 70, Teams = 12, Fights = 25;

    // A share of 300 fights is off by at most 5.7 points, 95 of 100 times, and the difference of two by 8. The fights of both sides have the same seeds and the same three others.
    private const double Noise = 8;

    [Fact]
    public void WakingMakesNobodyWeaker()
    {
        var config = Kit.Config;
        var dice = new Random(237);
        var heroes = config.Story!.FirstSession.FreeSummon.Pool.Union(config.Tables.UnitTable.All.Where(unit => unit.Id != "u06" && unit.Tier == Tier.Awakened).Select(unit => unit.Id)).Order().ToList();
        Assert.Equal(10, heroes.Count);
        var weaker = new List<string>();
        foreach (var hero in heroes)
        {
            var others = Enumerable.Range(0, Teams).Select(_ => heroes.Where(id => id != hero).OrderBy(_ => dice.Next()).Take(3).ToArray()).ToList();
            var (asleep, awake) = (Wins(config, hero, others, Tier.Star5), Wins(config, hero, others, Tier.Awakened));
            if (awake < asleep - Noise) weaker.Add($"{hero}: {asleep:0}% asleep, {awake:0}% awake");
        }
        Assert.True(weaker.Count == 0, string.Join("\n", weaker));
    }

    /// <summary>In percent, on auto as a new hero comes. Only this one of the four is awake or not.</summary>
    private static double Wins(GameConfig config, string hero, IReadOnlyList<string[]> others, Tier tier)
    {
        var rules = RulesFromConfig.Make(config);
        var won = 0;
        Parallel.For(0, others.Count * Fights, i =>
        {
            var units = new Party(99, [.. others[i / Fights].Prepend(hero).Select(id => new Member(id, [.. config.Tables.UnitTable.FindById(id).Slots.Select(slot => Small(slot.Type))]))]).Make(config, Level, new());
            units[0] = units[0] with { Tier = tier };
            var battle = Battle.Create(rules, SetupFromConfig.Make(config, Place, units), (ulong)(i % Fights) + 1);
            while (battle.State.Outcome == BattleOutcome.Running) battle.Step();
            if (battle.State.Outcome == BattleOutcome.Victory) Interlocked.Increment(ref won);
        });
        return won * 100.0 / (others.Count * Fights);
    }

    private static string Small(SlotType type) => type switch
    {
        SlotType.Physical => "eq_worn_clapper_spear",
        SlotType.Magic => "eq_worn_storm_glass",
        SlotType.Defense => "eq_worn_warding_bell",
        SlotType.Heal => "eq_worn_mending_chime",
        _ => "eq_worn_tuning_fork",
    };
}
