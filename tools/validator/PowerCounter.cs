namespace Game.Config.Validator;

/// <summary>
/// Damage and break of a hero in points of docs/POWER_PLAN.md, part 2, from his kit alone. It plays no fight: basic attack, skill and always the
/// one button that brings most, with a steady gauge. PowerTests.CountedAsFought holds it against the sim. What allies and enemies get from him is in the
/// column support. config/README.md says it for people.
/// </summary>
public sealed class PowerCounter(GameConfig config, BudgetRules rules)
{
    private const decimal Whole = 10_000;
    private const decimal Ticks = 30;

    /// <param name="Left">The effects that neither of the two numbers has in it: whoever writes the other columns looks at these.</param>
    public sealed record Result(int Damage, int Break, IReadOnlyList<(Skill Skill, Effect Effect)> Left);

    /// <summary>One ability as it is used in a fight: again after so many seconds.</summary>
    private sealed record Row(Skill Skill, decimal Seconds);

    /// <param name="Size">1 is all of what the bonus is a share of.</param>
    /// <param name="From">Every so many seconds. Null: it is always there. 0: with a moment, and nobody knows how often.</param>
    private sealed record Bonus(Effect Effect, EffectCondition? OnlyIf, decimal Size, decimal Chance, decimal? From, Skill Source)
    {
        public decimal Seconds => (Effect.DurationMs ?? 0) / 1000m;
        /// <summary>The one ability it is for. Null: all.</summary>
        public Skill? Only => Effect.ThisAction ? Source : null;
    }

    private readonly PowerCount count = rules.Count;
    private readonly MemoryDatabase tables = config.Tables;

    public Result Of(Unit unit)
    {
        var a = config.Combat.Actions;
        var arts = Rows(unit.Arts, a.Arts).Concat(Rows(unit.TrueArts, a.TrueArts)).Concat(Rows(unit.SuperArts, a.SuperArts)).DefaultIfEmpty().ToList();
        var passives = unit.Passives.Select(Find).OfType<Skill>().ToList();

        decimal damage = 0, breaks = 0;
        List<Row> strikes = [], cracks = [];
        foreach (var basic in Both(unit.Basic).DefaultIfEmpty())
            foreach (var skill in Both(unit.Skill).DefaultIfEmpty())
                foreach (var one in arts)
                {
                    var used = Used(basic, skill, one);
                    var bonuses = passives.SelectMany(p => p.Effects.Select(e => Own(unit, p, e, null)))
                        .Concat(used.SelectMany(row => row.Skill.Effects.Select(e => Own(unit, row.Skill, e, row.Seconds)))).OfType<Bonus>().ToList();
                    var brought = used.Sum(row => DamagePerSecond(unit, row, bonuses));
                    if (brought > damage) (damage, strikes) = (brought, used);
                    var broken = used.Sum(row => BreakOf(row.Skill) / row.Seconds);
                    if (broken > breaks) (breaks, cracks) = (broken, used);
                }

        var buttons = new[] { unit.Skill, unit.Arts, unit.TrueArts, unit.SuperArts }.Where(id => id != null).SelectMany(Both).ToList();
        var wide = buttons.Count > 0 && buttons.All(skill => skill.Hits.Count > 0 && skill.Area?.Type == AreaType.All);
        // It counts once for each boss, whoever brings it, and all the time.
        var cut = passives.SelectMany(p => p.Effects).Select(Known).Where(e => e?.Kind == EffectKind.BreakBarCut).Sum(e => (e!.AmountBp ?? 0) / 100m);
        return new(
            Points((damage * Whole / count.DamagePointBp) + (wide ? count.WidePoints : 0)),
            Points((breaks / count.BreakPoint) + (cut * count.BarCutPointMilli / 1000m)),
            Left(unit, passives, strikes, cracks));
    }

    /// <summary>The three rows with their pace. What takes time off the skill makes it come sooner, and while another ability runs there is no basic attack.</summary>
    private List<Row> Used(Skill? basic, Skill? skill, Row? arts)
    {
        var used = new List<Row>();
        decimal busy = 0;
        if (arts != null)
        {
            used.Add(arts);
            busy += arts.Skill.DurationTicks / Ticks / arts.Seconds;
        }
        if (skill is { CooldownMs: > 0 })
        {
            var often = arts == null ? 0 : Cut(arts.Skill) / arts.Seconds;
            // Never quicker than one after the other.
            var seconds = Math.Max((skill.CooldownMs / 1000m - Cut(skill)) / (1 + often), Math.Max(1, skill.DurationTicks) / Ticks);
            used.Add(new(skill, seconds));
            busy += skill.DurationTicks / Ticks / seconds;
        }
        if (basic is { CooldownMs: > 0 } && busy < 1) used.Add(new(basic, basic.CooldownMs / 1000m / (1 - busy)));
        return used;
    }

    /// <summary>In seconds, off his own skill, by one use.</summary>
    private decimal Cut(Skill skill) => skill.Effects.Where(a => a.Target == EffectTarget.Self)
        .Select(a => Known(a) is { Kind: EffectKind.CooldownCut } effect ? (effect.CooldownMs ?? 0) / 1000m * a.ChanceBp / Whole : 0).Sum();

    /// <summary>In shares of one blow with the standard attack, against an enemy with the standard defense.</summary>
    private decimal DamagePerSecond(Unit unit, Row row, IReadOnlyList<Bonus> bonuses)
    {
        if (row.Skill.PowerBp is not > 0 || row.Skill.Hits.Count == 0) return 0;
        // What an ability brings for the hero himself comes with its last hit, and that hit has it already.
        var last = row.Skill.Hits[^1].ShareBp / Whole;
        var strength = ((1 - last) * Strength(unit, row.Skill, bonuses, false)) + (last * Strength(unit, row.Skill, bonuses, true));
        return row.Skill.PowerBp.Value / Whole / row.Seconds * strength;
    }

    private decimal Strength(Unit unit, Skill skill, IReadOnlyList<Bonus> bonuses, bool isLast)
    {
        var d = config.Combat.Damage;
        decimal Sum(Func<Effect, bool> which) => Together([.. bonuses.Where(b => (b.Only == null || b.Only == skill) && which(b.Effect))], isLast ? skill : null);

        // The curve of the damage formula: twice the attack is far from twice the damage.
        decimal Curve(decimal attack) => attack / (d.AttackHalf + attack);
        var attack = Curve(unit.Stats90.Atk * (1 + Sum(e => e.Kind == EffectKind.AtkUp))) / Curve(count.StandardAttack);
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
        return attack * dealt * hit / Through(count.StandardDefense);
    }

    private static bool IsArts(ActionKind kind, DamageRules d) => kind switch
    {
        ActionKind.Arts => d.ArtsDamageUpOn?.Contains(AutoArts.Arts) ?? true,
        ActionKind.TrueArts => d.ArtsDamageUpOn?.Contains(AutoArts.TrueArts) ?? true,
        ActionKind.SuperArts => d.ArtsDamageUpOn?.Contains(AutoArts.SuperArts) ?? true,
        _ => false,
    };

    /// <summary>
    /// What they come to on average. Those that stack and those for a single ability add up. Of the others one counts in each group, and the groups are those of
    /// the sim: one that grows and one with another question stand apart (rulings R39, T-129, T-133).
    /// </summary>
    /// <param name="now">The ability whose own bonuses have just come. Null: at any moment.</param>
    private static decimal Together(IReadOnlyList<Bonus> bonuses, Skill? now)
    {
        var sum = bonuses.Where(b => b.Only != null).Sum(b => b.Size * b.Chance)
            + bonuses.Where(b => b.Only == null && b.Effect.Stacks).Sum(b => b.Size * Layers(b, b.Source == now));
        foreach (var group in bonuses.Where(b => b.Only == null && !b.Effect.Stacks).GroupBy(b => (b.Effect.Kind, b.Effect.Race, b.OnlyIf, b.Effect.MostAtHealthBp != null)))
        {
            // Of two that are always there the later one took the place of the other, also when it is the smaller one.
            var always = group.LastOrDefault(b => b.From == null)?.Size ?? 0;
            var held = Held([.. group.Where(b => b.From != null)], always);
            foreach (var fresh in group.Where(b => b.From > 0 && b.Seconds > 0 && b.Source == now)) held = (fresh.Chance * Math.Max(always, fresh.Size)) + ((1 - fresh.Chance) * held);
            sum += held;
        }
        return sum;
    }

    private static decimal Layers(Bonus bonus, bool isFresh)
    {
        var most = bonus.Effect.MaxStacks ?? PowerCheck.NoEnd;
        // Nobody knows how often a moment comes, so it is counted as if it came all the time. One that is always there comes once.
        if (bonus.From is not { } every) return 1;
        if (every == 0) return most;
        var layers = bonus.Seconds / every;
        return Math.Min(most, (isFresh ? Math.Ceiling(layers) : layers) * bonus.Chance);
    }

    /// <summary>
    /// Ruling R39 along a clock: among those with a time the newest takes the place of the older one, also a weaker one. Against one that is always there the
    /// larger one counts. Played for forty rounds of the slowest one, without what comes before the first of all.
    /// </summary>
    private static decimal Held(IReadOnlyList<Bonus> timed, decimal always)
    {
        // A moment is counted as if it were always there.
        foreach (var moment in timed.Where(b => b.From == 0)) always = Math.Max(always, moment.Size);
        timed = [.. timed.Where(b => b.From > 0 && b.Seconds > 0)];
        if (timed.Count == 0) return always;
        var (slowest, longest) = (timed.Max(b => b.From!.Value), timed.Max(b => b.Seconds));
        var (from, end) = (slowest + longest, (41 * slowest) + longest);
        var comes = timed.SelectMany((b, place) => Enumerable.Range(1, (int)(end / b.From!.Value)).Select(k => (At: k * b.From!.Value, Place: place, Bonus: b)))
            .OrderBy(c => c.At).ThenBy(c => c.Place).ToList();
        var times = comes.Select(c => c.At).Concat(comes.Select(c => c.At + c.Bonus.Seconds)).Where(t => t > from && t < end).Append(from).Append(end).Distinct().Order().ToList();
        decimal sum = 0;
        var last = 0;
        for (var i = 0; i + 1 < times.Count; i++)
        {
            while (last < comes.Count && comes[last].At <= times[i]) last++;
            decimal value = 0, open = 1;
            for (var c = last - 1; c >= 0 && open > 0 && comes[c].At + longest > times[i]; c--)
            {
                if (comes[c].At + comes[c].Bonus.Seconds <= times[i]) continue;
                value += open * comes[c].Bonus.Chance * Math.Max(always, comes[c].Bonus.Size);
                open *= 1 - comes[c].Bonus.Chance;
            }
            sum += (value + (open * always)) * (times[i + 1] - times[i]);
        }
        return sum / (end - from);
    }

    /// <summary>A bonus that the hero has himself. Null: it is none, or it is for others.</summary>
    /// <param name="seconds">How often it comes. Null: from a passive.</param>
    private Bonus? Own(Unit unit, Skill from, AppliedEffect applied, decimal? seconds)
    {
        if (applied.Target != EffectTarget.Self || Known(applied) is not { } effect || !IsBonus(effect.Kind)) return null;
        if ((effect.OnlyElement is { } element && element != unit.Element) || (effect.OnlyRace is { } race && race != unit.Race)) return null;
        var size = effect.Kind == EffectKind.SuperCritical ? 1 : (effect.AmountBp ?? 0) / Whole;
        if (applied.Stage != null || effect.MostAtHealthBp != null || effect.Kind == EffectKind.Killer) size *= count.PartlyBp / Whole;
        // Everybody loses health at an even pace. Any other question is counted as if the answer were yes: what it asks for is in the column price.
        if (applied.OnlyIf is { Is: ConditionKind.EnemyHealthUnder, HealthBp: { } under }) size *= under / Whole;
        return new(effect, applied.OnlyIf, size, applied.ChanceBp / Whole, seconds ?? (from.When == null || from.OncePerFight ? null : 0), from);
    }

    /// <summary>What a hit reads of whoever strikes.</summary>
    private static bool IsBonus(EffectKind kind) => kind is EffectKind.AtkUp or EffectKind.IgnoreDef or EffectKind.DamageUp or EffectKind.PhysicalDamageUp or EffectKind.MagicDamageUp
        or EffectKind.ElementDamageUp or EffectKind.ArtsDamageUp or EffectKind.Killer or EffectKind.CriticalUp or EffectKind.CriticalDamageUp or EffectKind.SuperCritical;

    /// <summary>Everything in the kit that has no part in damage or break, also a bonus on a button that is not pressed or for hits that he does not have.</summary>
    private List<(Skill, Effect)> Left(Unit unit, IReadOnlyList<Skill> passives, IReadOnlyList<Row> strikes, IReadOnlyList<Row> cracks)
    {
        var blows = strikes.Select(row => row.Skill).Where(skill => skill.PowerBp > 0).ToList();
        bool Counts(Skill skill, AppliedEffect a, Effect e) => e.Kind switch
        {
            EffectKind.BreakDamage => cracks.Any(row => row.Skill == skill) && a.Target is EffectTarget.Hit or EffectTarget.Enemies,
            EffectKind.BreakBarCut => passives.Contains(skill),
            EffectKind.CooldownCut => strikes.Any(row => row.Skill == skill) && a.Target == EffectTarget.Self,
            _ => (passives.Contains(skill) || strikes.Any(row => row.Skill == skill)) && Own(unit, skill, a, 1) != null && blows.Any(blow => e.Kind switch
            {
                EffectKind.PhysicalDamageUp => blow.DamageType == DamageType.Physical,
                EffectKind.MagicDamageUp => blow.DamageType == DamageType.Magic,
                EffectKind.ElementDamageUp => blow.Element == e.Element,
                EffectKind.ArtsDamageUp => IsArts(blow.Kind, config.Combat.Damage),
                _ => true,
            }),
        };
        return [.. PowerCheck.KitOf(config, unit).SelectMany(skill => skill.Effects.Where(a => Known(a) is { } e && !Counts(skill, a, e)).Select(a => (skill, Known(a)!)))];
    }

    private decimal BreakOf(Skill skill) => skill.BreakValue + skill.Effects.Where(a => a.Target is EffectTarget.Hit or EffectTarget.Enemies)
        .Select(a => Known(a) is { Kind: EffectKind.BreakDamage } effect ? (effect.BreakValue ?? 0) * a.ChanceBp / Whole : 0).Sum();

    private IEnumerable<Row> Rows(string? id, ActionRules action) =>
        Both(id).Where(_ => action.GaugeCost > 0).Select(skill => new Row(skill, action.GaugeCost * 1000m / count.GaugeMilliPerSecond));

    /// <summary>The ability, and the one that takes its place in the state of the hero.</summary>
    private IEnumerable<Skill> Both(string? id) => new[] { Find(id), Find(Find(id)?.InStance) }.OfType<Skill>();

    private Skill? Find(string? id) => id != null && tables.SkillTable.TryFindById(id, out var skill) ? skill : null;

    private Effect? Known(AppliedEffect applied) => tables.EffectTable.TryFindById(applied.Effect, out var effect) ? effect : null;

    private static int Points(decimal value) => (int)Math.Min(1000, Math.Round(value, MidpointRounding.AwayFromZero));
}
