using System.Collections.Concurrent;
using Newtonsoft.Json;

namespace Game.Config.Validator;

/// <summary>
/// Damage and break of a hero in points of docs/POWER_PLAN.md, part 2, from his kit alone. Damage is counted on a clock (<see cref="PowerClock"/>): basic attack,
/// skill and always the one kind of Arts that brings most, with a steady gauge. PowerTests.CountedAsFought holds it against the sim. What allies and enemies get from him is in
/// the column support. config/README.md says it for people.
/// </summary>
public sealed class PowerCounter(GameConfig config, BudgetRules rules)
{
    private const double Whole = 10_000;

    /// <param name="Left">The effects that neither of the two numbers has in it: whoever writes the other columns looks at these.</param>
    /// <param name="LeavesHisState">He has a state and does more damage without it.</param>
    public sealed record Result(int Damage, int Break, IReadOnlyList<(Skill Skill, Effect Effect)> Left, bool LeavesHisState);

    private readonly PowerCount count = rules.Count;

    /// <summary>A clock takes some 30 ms, and a check asks for the same hero more than once. Under all that the numbers are made from.</summary>
    private static readonly ConcurrentDictionary<string, Result> Known = [];
    private const int MostKnown = 1_000;
    private static readonly JsonSerializerSettings Short = new() { DefaultValueHandling = DefaultValueHandling.Ignore };

    public Result Of(Unit unit)
    {
        var kit = PowerCheck.KitOf(config, unit);
        var key = JsonConvert.SerializeObject(
            new
            {
                Unit = unit, // which ability is on which button too
                Rows = kit.Select(skill => skill with { Art = null }),
                Effects = kit.SelectMany(skill => skill.Effects).Select(a => EffectOf(config, a)),
                Count = count,
                config.Combat.Actions,
                config.Combat.Damage,
                config.Combat.Gauge,
            },
            Short);
        if (Known.TryGetValue(key, out var known)) return known;
        if (Known.Count >= MostKnown) Known.Clear();
        return Known[key] = Counted(unit, kit);
    }

    private Result Counted(Unit unit, IReadOnlyList<Skill> kit)
    {
        var tries = new PowerClock(config, count, unit).Tries();
        var best = tries.MaxBy(one => one.Damage)!;
        var passives = kit.Where(skill => skill.Kind == ActionKind.Passive).ToList();
        var (breaks, cracks) = Breaks(kit, tries);

        var buttons = kit.Where(skill => skill.Kind is ActionKind.Skill or ActionKind.Arts or ActionKind.TrueArts or ActionKind.SuperArts).ToList();
        var wide = buttons.Count > 0 && buttons.All(skill => skill.Hits.Count > 0 && skill.Area?.Type == AreaType.All);
        // It counts once for each boss, whoever brings it, and all the time.
        var cut = passives.SelectMany(p => p.Effects).Select(a => EffectOf(config, a)).Where(e => e?.Kind == EffectKind.BreakBarCut).Sum(e => (e!.AmountBp ?? 0) / 100.0);
        return new(
            Points((best.Damage * Whole / count.DamagePointBp) + (wide ? count.WidePoints : 0)),
            Points((breaks / count.BreakPoint) + (cut * count.BarCutPointMilli / 1000)),
            Left(unit, kit, best, cracks),
            !best.IsLit && tries.Any(one => one.IsLit));
    }

    /// <summary>
    /// Break a second, and the rows that bring it. As the plan reckons, each button at its own pace: that is how the ten numbers of docs/tickets/first-ten.md came about. With a
    /// state, or something that makes the skill come sooner, there is no such pace, so the clock says it.
    /// </summary>
    private (double, IReadOnlyCollection<Skill>) Breaks(IReadOnlyList<Skill> kit, IReadOnlyList<PowerClock.Played> tries)
    {
        var played = tries.MaxBy(one => one.Break)!;
        if (kit.SelectMany(skill => skill.Effects).Any(a => a.Target == EffectTarget.Self && EffectOf(config, a)?.Kind is EffectKind.Stance or EffectKind.CooldownCut)) return (played.Break, [.. played.Used]);

        double Pace(Skill skill)
        {
            var a = config.Combat.Actions;
            var cost = skill.Kind switch { ActionKind.Arts => a.Arts.GaugeCost, ActionKind.TrueArts => a.TrueArts.GaugeCost, ActionKind.SuperArts => a.SuperArts.GaugeCost, _ => 0 };
            var seconds = cost > 0 ? cost * 1000.0 / count.GaugeMilliPerSecond : skill.CooldownMs / 1000.0;
            return seconds > 0 ? BreakOf(config, skill) / seconds : 0;
        }
        var always = kit.Where(skill => skill.Kind is ActionKind.Basic or ActionKind.Skill).ToList();
        var arts = kit.Where(skill => skill.Kind is ActionKind.Arts or ActionKind.TrueArts or ActionKind.SuperArts).MaxBy(Pace);
        return (always.Sum(Pace) + (arts == null ? 0 : Pace(arts)), arts == null ? always : [.. always, arts]);
    }

    /// <summary>
    /// Everything in the kit that has no part in damage or break: for others, on a button that is not pressed, for blows that he does not have, or only once in a
    /// fight. The last kind has its few seconds in the count, but twenty minutes long that is nothing.
    /// </summary>
    private List<(Skill, Effect)> Left(Unit unit, IReadOnlyList<Skill> kit, PowerClock.Played best, IReadOnlyCollection<Skill> cracks)
    {
        var blows = best.Used.Where(skill => skill.PowerBp > 0).ToList();
        bool Counts(Skill skill, AppliedEffect a, Effect e)
        {
            var isPassive = skill.Kind == ActionKind.Passive;
            if (e.Kind == EffectKind.BreakDamage) return cracks.Contains(skill) && a.Target is EffectTarget.Hit or EffectTarget.Enemies;
            if (e.Kind == EffectKind.BreakBarCut) return isPassive;
            if (a.Target != EffectTarget.Self || (!isPassive && !best.Used.Contains(skill)) || (a.Stage != null && !best.IsLit)) return false;
            if ((e.OnlyElement ?? unit.Element) != unit.Element || (e.OnlyRace ?? unit.Race) != unit.Race) return false;
            if (a.OnlyIf?.Is == ConditionKind.FirstUse || (isPassive && (skill.OncePerFight || (skill.When == null && e.DurationMs != null)))) return false;
            return e.Kind switch
            {
                EffectKind.CooldownCut => !isPassive,
                EffectKind.Stance or EffectKind.StanceUp => !isPassive && best.IsLit,
                EffectKind.PhysicalDamageUp => blows.Any(blow => blow.DamageType == DamageType.Physical),
                EffectKind.MagicDamageUp => blows.Any(blow => blow.DamageType == DamageType.Magic),
                EffectKind.ElementDamageUp => blows.Any(blow => blow.Element == e.Element),
                EffectKind.ArtsDamageUp => blows.Any(blow => IsArts(blow.Kind, config.Combat.Damage)),
                _ => PowerClock.IsBonus(e.Kind),
            };
        }
        return [.. kit.SelectMany(skill => skill.Effects.Where(a => EffectOf(config, a) is { } e && !Counts(skill, a, e)).Select(a => (skill, EffectOf(config, a)!)))];
    }

    internal static bool IsArts(ActionKind kind, DamageRules d) => kind switch
    {
        ActionKind.Arts => d.ArtsDamageUpOn?.Contains(AutoArts.Arts) ?? true,
        ActionKind.TrueArts => d.ArtsDamageUpOn?.Contains(AutoArts.TrueArts) ?? true,
        ActionKind.SuperArts => d.ArtsDamageUpOn?.Contains(AutoArts.SuperArts) ?? true,
        _ => false,
    };

    /// <summary>One use of it, with what its effects add.</summary>
    internal static double BreakOf(GameConfig config, Skill skill) => skill.BreakValue + skill.Effects.Where(a => a.Target is EffectTarget.Hit or EffectTarget.Enemies)
        .Select(a => EffectOf(config, a) is { Kind: EffectKind.BreakDamage } effect ? (effect.BreakValue ?? 0) * a.ChanceBp / Whole : 0).Sum();

    private static Effect? EffectOf(GameConfig config, AppliedEffect applied) => config.Tables.EffectTable.TryFindById(applied.Effect, out var effect) ? effect : null;

    private static int Points(double value) => (int)Math.Min(1000, Math.Round(value, MidpointRounding.AwayFromZero));
}
