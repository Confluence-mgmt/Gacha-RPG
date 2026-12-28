namespace Game.Config.Validator;

/// <summary>
/// Damage and break of a hero in points of docs/POWER_PLAN.md, part 2, from his kit alone. It plays no fight: basic attack, skill and always the
/// one button that brings most, with a steady gauge. What allies and enemies get from him is in the column support. config/README.md says it for people.
/// </summary>
public sealed class PowerCounter(GameConfig config, BudgetRules rules)
{
    private const decimal Whole = 10_000;

    /// <summary>One ability as it is used in a fight: again after so many seconds.</summary>
    private sealed record Row(Skill Skill, decimal Seconds);

    /// <param name="Size">1 is all of what the bonus is a share of.</param>
    /// <param name="Share">The part of the time in which it is there. Above 1: so many layers.</param>
    /// <param name="Only">The one ability it is for. Null: all.</param>
    private sealed record Bonus(Effect Effect, EffectCondition? OnlyIf, decimal Size, decimal Share, Skill? Only);

    private readonly PowerCount count = rules.Count;
    private readonly MemoryDatabase tables = config.Tables;

    public (int Damage, int Break) Of(Unit unit)
    {
        var a = config.Combat.Actions;
        var basics = Rows(unit.Basic);
        var skills = Rows(unit.Skill);
        var arts = Rows(unit.Arts, a.Arts).Concat(Rows(unit.TrueArts, a.TrueArts)).Concat(Rows(unit.SuperArts, a.SuperArts)).DefaultIfEmpty().ToList();
        var passives = unit.Passives.Select(Find).OfType<Skill>().ToList();

        decimal damage = 0, breaks = 0;
        foreach (var basic in basics.DefaultIfEmpty())
            foreach (var skill in skills.DefaultIfEmpty())
                foreach (var one in arts)
                {
                    var used = new[] { basic, skill, one }.OfType<Row>().ToList();
                    var bonuses = passives.SelectMany(p => p.Effects.Select(e => Own(unit, p, e, null)))
                        .Concat(used.SelectMany(row => row.Skill.Effects.Select(e => Own(unit, row.Skill, e, row.Seconds)))).OfType<Bonus>().ToList();
                    damage = Math.Max(damage, used.Sum(row => DamagePerSecond(unit, row, bonuses)));
                    breaks = Math.Max(breaks, used.Sum(row => BreakOf(row.Skill) / row.Seconds));
                }

        var buttons = new[] { unit.Skill, unit.Arts, unit.TrueArts, unit.SuperArts }.Where(id => id != null).SelectMany(Both).ToList();
        var wide = buttons.Count > 0 && buttons.All(skill => skill.Hits.Count > 0 && skill.Area?.Type == AreaType.All);
        // It counts once for each boss, whoever brings it, and all the time.
        var cut = passives.SelectMany(p => p.Effects).Select(Known).Where(e => e?.Kind == EffectKind.BreakBarCut).Sum(e => (e!.AmountBp ?? 0) / 100m);
        return (Points((damage * Whole / count.DamagePointBp) + (wide ? count.WidePoints : 0)), Points((breaks / count.BreakPoint) + (cut * count.BarCutPointMilli / 1000m)));
    }

    /// <summary>In shares of the standard attack, against an enemy with the standard defense.</summary>
    private decimal DamagePerSecond(Unit unit, Row row, IReadOnlyList<Bonus> bonuses)
    {
        var (skill, d) = (row.Skill, config.Combat.Damage);
        if (skill.PowerBp is not > 0 || skill.Hits.Count == 0) return 0;
        decimal Sum(Func<Effect, bool> which) => Together(bonuses.Where(b => (b.Only == null || b.Only == skill) && which(b.Effect)));

        var attack = unit.Stats90.Atk * (1 + Sum(e => e.Kind == EffectKind.AtkUp)) / count.StandardAttack;
        var dealt = 1 + Sum(e => e.Kind == EffectKind.DamageUp)
            + Sum(e => e.Kind == (skill.DamageType == DamageType.Physical ? EffectKind.PhysicalDamageUp : EffectKind.MagicDamageUp))
            + Sum(e => e.Kind == EffectKind.ElementDamageUp && e.Element == skill.Element)
            + Sum(e => e.Kind == EffectKind.Killer)
            + (IsArts(skill.Kind, d) ? Sum(e => e.Kind == EffectKind.ArtsDamageUp) : 0);

        decimal Through(decimal defense) => d.DefenseHalf / (d.DefenseHalf + defense);
        var ignoring = Through(count.StandardDefense * (1 - Math.Min(1, Sum(e => e.Kind == EffectKind.IgnoreDef))));
        var chance = Math.Clamp((unit.CriticalChanceBp / Whole) + Sum(e => e.Kind == EffectKind.CriticalUp), d.CriticalChanceMinBp / Whole, d.CriticalChanceMaxBp / Whole);
        var more = Sum(e => e.Kind == EffectKind.CriticalDamageUp);
        decimal Critical(int bp, bool grows) => !grows ? bp / Whole : d.CriticalDamageUpAdds ? (bp / Whole) + more : bp / Whole * (1 + more);
        var super = Math.Min(1, Sum(e => e.Kind == EffectKind.SuperCritical));
        var critical = (super * Critical(d.SuperCriticalBp, d.CriticalDamageUpOnSuper ?? true)) + ((1 - super) * Critical(d.CriticalBp, true));
        var hit = ((1 - chance) * ignoring) + (chance * critical * (d.CriticalIgnoresDefense ? 1 : ignoring));
        return skill.PowerBp.Value / Whole / row.Seconds * attack * dealt * hit / Through(count.StandardDefense);
    }

    private static bool IsArts(ActionKind kind, DamageRules d) => kind switch
    {
        ActionKind.Arts => d.ArtsDamageUpOn?.Contains(AutoArts.Arts) ?? true,
        ActionKind.TrueArts => d.ArtsDamageUpOn?.Contains(AutoArts.TrueArts) ?? true,
        ActionKind.SuperArts => d.ArtsDamageUpOn?.Contains(AutoArts.SuperArts) ?? true,
        _ => false,
    };

    /// <summary>
    /// Of those that do not stack only the largest counts (ruling R39): the next one in the time that is left. The groups are those of the sim: a row
    /// that stacks, one that grows, one for a single ability and one with another question each add.
    /// </summary>
    private static decimal Together(IEnumerable<Bonus> bonuses)
    {
        var all = bonuses.ToList();
        var sum = all.Where(b => b.Effect.Stacks).Sum(b => b.Size * b.Share);
        foreach (var group in all.Where(b => !b.Effect.Stacks).GroupBy(b => (b.Effect.Kind, b.OnlyIf, b.Effect.MostAtHealthBp != null, b.Only)))
        {
            var left = 1m;
            foreach (var bonus in group.OrderByDescending(b => b.Size))
            {
                var there = Math.Min(left, bonus.Share);
                sum += bonus.Size * there;
                left -= there;
            }
        }
        return sum;
    }

    /// <summary>A bonus that the hero has himself. Null: it is none, or it is for others.</summary>
    /// <param name="seconds">How often it comes. Null: from a passive.</param>
    private Bonus? Own(Unit unit, Skill from, AppliedEffect applied, decimal? seconds)
    {
        if (applied.Target != EffectTarget.Self || Known(applied) is not { } effect) return null;
        if ((effect.OnlyElement is { } element && element != unit.Element) || (effect.OnlyRace is { } race && race != unit.Race)) return null;
        var size = effect.Kind == EffectKind.SuperCritical ? 1 : (effect.AmountBp ?? 0) / Whole;
        if (applied.Stage != null || effect.MostAtHealthBp != null || effect.Kind == EffectKind.Killer) size *= count.PartlyBp / Whole;
        // Everybody loses health at an even pace. Any other question is counted as if the answer were yes: what it asks for is in the column price.
        if (applied.OnlyIf is { Is: ConditionKind.EnemyHealthUnder, HealthBp: { } under }) size *= under / Whole;

        var most = effect.Stacks ? effect.MaxStacks ?? PowerCheck.NoEnd : 1;
        // Nobody knows how often a moment comes, so it is counted as if it were always there.
        var share = effect.ThisAction ? 1 : seconds == null ? (from.When == null ? 1 : most) : Math.Min(most, (effect.DurationMs ?? 0) / 1000m / seconds.Value);
        return new(effect, applied.OnlyIf, size, share * applied.ChanceBp / Whole, effect.ThisAction ? from : null);
    }

    private decimal BreakOf(Skill skill) => skill.BreakValue + skill.Effects.Where(a => a.Target is EffectTarget.Hit or EffectTarget.Enemies)
        .Select(a => Known(a) is { Kind: EffectKind.BreakDamage } effect ? (effect.BreakValue ?? 0) * a.ChanceBp / Whole : 0).Sum();

    private List<Row> Rows(string? id) => [.. Both(id).Where(skill => skill.CooldownMs > 0).Select(skill => new Row(skill, skill.CooldownMs / 1000m))];

    private IEnumerable<Row> Rows(string? id, ActionRules action) =>
        Both(id).Where(_ => action.GaugeCost > 0).Select(skill => new Row(skill, action.GaugeCost * 1000m / count.GaugeMilliPerSecond));

    /// <summary>The ability, and the one that takes its place in the state of the hero.</summary>
    private IEnumerable<Skill> Both(string? id) => new[] { Find(id), Find(Find(id)?.InStance) }.OfType<Skill>();

    private Skill? Find(string? id) => id != null && tables.SkillTable.TryFindById(id, out var skill) ? skill : null;

    private Effect? Known(AppliedEffect applied) => tables.EffectTable.TryFindById(applied.Effect, out var effect) ? effect : null;

    private static int Points(decimal value) => (int)Math.Min(1000, Math.Round(value, MidpointRounding.AwayFromZero));
}
