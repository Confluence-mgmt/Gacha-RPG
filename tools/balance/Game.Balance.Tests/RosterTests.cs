using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using StatusKind = Game.Config.StatusKind;

namespace Game.Balance.Tests;

/// <summary>What all units together can do, whoever is in /config.</summary>
public sealed class RosterTests
{
    private const int Minutes3 = 3 * 60 * 30;

    private static bool Stuns(string? skill) => skill != null && Kit.Config.Tables.SkillTable.FindById(skill).Effects
        .Select(e => Kit.Config.Tables.EffectTable.FindById(e.Effect)).Any(e => e.Status is StatusKind.Paralysis or StatusKind.Freeze or StatusKind.Faint);

    /// <summary>
    /// Every team of four, each with an item that stuns in every slot that takes one, all of it on auto, for three minutes against a
    /// giant that never falls and hurts nobody. A boss that stands still is no fight.
    /// </summary>
    [Fact]
    public void StunShare()
    {
        var tables = Kit.Config.Tables;
        var items = tables.EquipmentTable.All.Where(e => Stuns(e.Skill)).ToList();
        var units = tables.UnitTable.All.ToList();
        Assert.NotEmpty(items);
        Assert.Contains(units, u => Stuns(u.TrueArts));
        Assert.True(units.Count >= 11);

        var shares = (from team in Teams(units) from arts in new[] { Sim.AutoArts.Arts, Sim.AutoArts.TrueArts, Sim.AutoArts.SuperArts } select (team, arts)).AsParallel().Select(one => Share(one.team, items, one.arts)).ToList();
        // Every four of so many, three ways each.
        var n = units.Count;
        Assert.Equal(3 * n * (n - 1) * (n - 2) * (n - 3) / 24, shares.Count);
        Assert.True(shares.Max() < 0.4, $"a team holds the boss {shares.Max():P0} of the time");
        // They did stun it, or this would prove nothing.
        Assert.True(shares.Max() > 0.05, $"only {shares.Max():P0}");
        Assert.Equal(4_000, Kit.Config.Combat.Difficulty!.Limits.StunShareBp);
    }

    private static IEnumerable<Unit[]> Teams(List<Unit> units) =>
        from a in Enumerable.Range(0, units.Count)
        from b in Enumerable.Range(a + 1, units.Count - a - 1)
        from c in Enumerable.Range(b + 1, units.Count - b - 1)
        from d in Enumerable.Range(c + 1, units.Count - c - 1)
        select new[] { units[a], units[b], units[c], units[d] };

    private static double Share(Unit[] team, List<Equipment> items, Sim.AutoArts arts)
    {
        var party = team.Select((unit, i) => new PlayerUnit
        {
            UnitId = unit.Id,
            MaxHealth = 1_000_000_000,
            Attack = unit.Stats90.Atk,
            Defense = unit.Stats90.Def,
            UnitSlot = i,
            Equipment = [.. unit.Slots.Select(s => items.FirstOrDefault(item => item.Type == s.Type && item.Stars <= s.Max)?.Id)],
            Auto = Fight.AutoOf(Style.Auto) with { Arts = arts },
        }).ToArray();
        var setup = SetupFromConfig.Make(Kit.Config, "fire_giant_advanced", party);
        var giant = setup.Waves[^1].Enemies[0];
        setup = setup with { Waves = [new() { Enemies = [giant with { Unit = giant.Unit with { MaxHealth = 1_000_000_000_000 } }] }] };
        var battle = Battle.Create(RulesFromConfig.Make(Kit.Config), setup, 1);
        var stunned = 0;
        for (var i = 0; i < Minutes3; i++)
        {
            battle.Step();
            if (battle.State.Units[^1].Status.IsStunned) stunned++;
        }

        Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
        return (double)stunned / Minutes3;
    }
}
