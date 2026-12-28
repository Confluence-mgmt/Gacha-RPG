namespace Game.Config.Validator;

/// <summary>
/// One hero against a wall, tick by tick and in the order of the sim (sim/README.md), but without chance: a critical hit counts for as much as it brings on average.
/// He uses what auto play uses. No fight of it is ever shown to anybody: it is the counting board of <see cref="PowerCounter"/>.
/// </summary>
internal sealed class PowerClock
{
    private const int Second = 30;
    /// <summary>Not looked at: everything is ready at once and the gauge is empty.</summary>
    private const int Before = 20 * Second;
    private const int Length = 1_200 * Second;
    private const double Whole = 10_000;

    /// <param name="Damage">A second, in shares of one blow of 100% with the standard attack at the standard defense.</param>
    /// <param name="Break">A second.</param>
    /// <param name="Used">The rows that he pressed.</param>
    /// <param name="IsLit">He comes into his state.</param>
    public sealed record Played(double Damage, double Break, IReadOnlySet<Skill> Used, bool IsLit);

    /// <summary>One line of a kit that is of use here, worked out once.</summary>
    /// <param name="Group">Of those that do not stack one counts in each group. The groups are those of the sim.</param>
    private sealed record Line(EffectKind Kind, Effect Effect, AppliedEffect Applied, double Size, double Chance, int Ticks, (EffectKind, Race?, EffectCondition?, bool, string?) Group);

    /// <summary>A line that runs. Until: the last tick in which it counts.</summary>
    private readonly record struct Running(Line Line, int Until, double Chance);

    private readonly GameConfig config;
    private readonly PowerCount count;
    private readonly Unit unit;
    private readonly DamageRules rules;
    private readonly Dictionary<Skill, List<Line>> lines = [];
    /// <summary>Always there, in the order in which they come. Those that ask for a stage come when it is reached, so after the others.</summary>
    private readonly List<Line> always = [];
    /// <summary>With a moment that comes again and again. Nobody knows how often, so they count as if it came all the time.</summary>
    private readonly List<Line> moments = [];
    private readonly List<Line> atStart = [];

    public PowerClock(GameConfig config, PowerCount count, Unit unit)
    {
        (this.config, this.count, this.unit, rules) = (config, count, unit, config.Combat.Damage);
        foreach (var skill in PowerCheck.KitOf(config, unit))
        {
            var mine = skill.Effects.Select(Of).OfType<Line>().ToList();
            lines[skill] = mine;
            if (skill.Kind != ActionKind.Passive) continue;
            // What comes once in a fight, and nobody knows when, has no part in what he does a second.
            if (skill.When != null) { if (!skill.OncePerFight) moments.AddRange(mine.Where(IsBonus)); }
            else foreach (var line in mine.Where(IsBonus)) (line.Effect.DurationMs == null ? always : atStart).Add(line);
        }
        always = [.. always.OrderBy(line => line.Applied.Stage ?? 0)];
    }

    /// <summary>What he does for himself, and nothing else.</summary>
    private Line? Of(AppliedEffect applied)
    {
        if (applied.Target != EffectTarget.Self || !config.Tables.EffectTable.TryFindById(applied.Effect, out var effect)) return null;
        if ((effect.OnlyElement is { } element && element != unit.Element) || (effect.OnlyRace is { } race && race != unit.Race)) return null;
        if (!IsBonus(effect.Kind) && effect.Kind is not (EffectKind.Stance or EffectKind.StanceUp or EffectKind.CooldownCut)) return null;
        var size = effect.Kind == EffectKind.SuperCritical ? 1 : (effect.AmountBp ?? 0) / Whole;
        if (effect.MostAtHealthBp != null || effect.Kind == EffectKind.Killer) size *= count.PartlyBp / Whole;
        // Everybody loses health at an even pace. Any other question that this board cannot ask is counted as if the answer were yes: what it asks for is in the column price.
        if (applied.OnlyIf is { Is: ConditionKind.EnemyHealthUnder, HealthBp: { } under }) size *= under / Whole;
        return new(effect.Kind, effect, applied, size, applied.ChanceBp / Whole, Ticks(effect.DurationMs ?? 0),
            (effect.Kind, effect.Race, applied.OnlyIf, effect.MostAtHealthBp != null, effect.Stacks ? effect.Id : null));
    }

    private static int Ticks(int ms) => (int)((long)ms * Second / 1_000);

    private static bool IsBonus(Line line) => IsBonus(line.Kind);

    /// <summary>What a hit reads of whoever strikes.</summary>
    public static bool IsBonus(EffectKind kind) => kind is EffectKind.AtkUp or EffectKind.IgnoreDef or EffectKind.DamageUp or EffectKind.PhysicalDamageUp or EffectKind.MagicDamageUp
        or EffectKind.ElementDamageUp or EffectKind.ArtsDamageUp or EffectKind.Killer or EffectKind.CriticalUp or EffectKind.CriticalDamageUp or EffectKind.SuperCritical;

    /// <summary>All ways to play him that make sense: always the same kind of Arts. Whoever has a state lights it, or leaves it for good.</summary>
    public IReadOnlyList<Played> Tries()
    {
        var most = unit.Tier switch { Tier.Ascended => config.Combat.Gauge.MaxAscended, Tier.Awakened => config.Combat.Gauge.MaxAwakened, _ => config.Combat.Gauge.Max };
        var arts = new[] { ActionKind.Arts, ActionKind.TrueArts, ActionKind.SuperArts }.Where(kind => Row(kind, false) != null && CostOf(kind) <= most).ToList();
        ActionKind? light = new[] { ActionKind.Skill }.Where(kind => Row(kind, false) != null).Concat(arts).Cast<ActionKind?>().FirstOrDefault(kind => Lights(Row(kind!.Value, false)!));
        var tries = arts.Cast<ActionKind?>().DefaultIfEmpty().Select(kind => Play(kind, light, most)).ToList();
        // A skill lights by itself. Arts are pressed or not.
        if (light is > ActionKind.Skill) tries.AddRange(arts.Where(kind => !Lights(Row(kind, false)!)).Cast<ActionKind?>().DefaultIfEmpty().Select(kind => Play(kind, null, most)));
        return tries;
    }

    private bool Lights(Skill row) => lines[row].Any(line => line.Kind == EffectKind.Stance && line.Applied.Stage == null);

    private Skill? Row(ActionKind kind, bool isLit)
    {
        var id = kind switch { ActionKind.Basic => unit.Basic, ActionKind.Skill => unit.Skill, ActionKind.Arts => unit.Arts, ActionKind.TrueArts => unit.TrueArts, _ => unit.SuperArts };
        if (id == null || !config.Tables.SkillTable.TryFindById(id, out var row)) return null;
        return isLit && row.InStance is { } other && config.Tables.SkillTable.TryFindById(other, out var lit) ? lit : row;
    }

    private int CostOf(ActionKind kind) => RulesOf(kind)?.GaugeCost ?? 0;

    private ActionRules? RulesOf(ActionKind kind)
    {
        var a = config.Combat.Actions;
        return kind switch { ActionKind.Basic => a.Basic, ActionKind.Skill => a.Skill, ActionKind.Arts => a.Arts, ActionKind.TrueArts => a.TrueArts, _ => a.SuperArts };
    }

    /// <param name="arts">The kind he saves for. Null: he has none.</param>
    /// <param name="light">The kind that brings him into his state. Null: he has none, or leaves it.</param>
    private Played Play(ActionKind? arts, ActionKind? light, int mostGauge)
    {
        double damage = 0, breaks = 0;
        long gauge = 0;
        int stage = 0, stageUntil = 0, skillReady = 0, basicReady = 0;
        Skill? now = null;
        int start = 0, effectsAt = 0, nextHit = 0;
        var isFirst = false;
        var noCritical = 1.0;
        var used = new HashSet<Skill>();
        var running = new List<Running>();
        foreach (var line in atStart) running.Add(new(line, line.Ticks, line.Chance));

        for (var tick = 1; tick <= Before + Length; tick++)
        {
            // What lights comes first, then the Arts he saves for, then the skill. A skill or Arts may break off a basic attack, and nothing else.
            if (now == null || now.Kind == ActionKind.Basic)
            {
                var lights = stage == 0 ? light : null;
                if (!Press(lights) && !Press(lights is > ActionKind.Skill ? null : arts)) Press(ActionKind.Skill);
            }
            if (now == null && Row(ActionKind.Basic, stage > 0) is { CooldownMs: > 0 } basic && basicReady <= tick)
            {
                basicReady = tick + Ticks(basic.CooldownMs);
                Begin(basic);
            }

            if (now != null)
            {
                var (row, elapsed) = (now, tick - start);
                if (elapsed == effectsAt) foreach (var line in lines[row]) if (line.Applied.OnlyIf?.Is != ConditionKind.Critical) Bring(line, 1);
                for (; nextHit < row.Hits.Count && row.Hits[nextHit].AtTick <= elapsed; nextHit++)
                {
                    if (row.PowerBp is not > 0) continue;
                    var (strength, chance) = Strength(row, tick, stage, running);
                    noCritical *= 1 - chance;
                    if (tick > Before) damage += row.PowerBp.Value / Whole * (row.Hits[nextHit].ShareBp / Whole) * strength;
                }
                if (elapsed == effectsAt)
                {
                    foreach (var line in lines[row]) if (line.Applied.OnlyIf?.Is == ConditionKind.Critical) Bring(line, 1 - noCritical);
                    if (tick > Before) breaks += PowerCounter.BreakOf(config, row);
                }
                if (elapsed >= row.DurationTicks && nextHit >= row.Hits.Count && elapsed >= effectsAt) now = null;
            }

            if (stage > 0 && stageUntil <= tick) stage = 0;
            if (tick % Second == 0) gauge = Math.Min(gauge + count.GaugeMilliPerSecond, mostGauge * 1_000L);

            bool Press(ActionKind? kind)
            {
                if (kind is not { } pressed || Row(pressed, stage > 0) is not { } row) return false;
                if (pressed == ActionKind.Skill ? row.CooldownMs <= 0 || skillReady > tick : gauge < CostOf(pressed) * 1_000L) return false;
                // Whoever leaves the state leaves the button that brings it. And in the state a light that does nothing else is no use.
                if (Lights(row) && (light == null || (stage > 0 && row.Hits.Count == 0 && lines[row].Count == row.Effects.Count && lines[row].All(line => line.Kind is EffectKind.Stance or EffectKind.StanceUp)))) return false;
                if (pressed == ActionKind.Skill) skillReady = tick + Ticks(row.CooldownMs);
                else gauge -= CostOf(pressed) * 1_000L;
                Begin(row);
                return true;
            }

            void Begin(Skill row)
            {
                (now, start, nextHit, noCritical, isFirst) = (row, tick, 0, 1, used.Add(row));
                effectsAt = row.Hits.Count > 0 ? row.Hits[^1].AtTick : RulesOf(row.Kind)?.EffectsAtTick ?? row.DurationTicks / 2;
            }

            void Bring(Line line, double share)
            {
                if ((line.Applied.Stage ?? 0) > stage || line.Effect.ThisAction) return;
                var chance = line.Chance * share;
                switch (line.Kind)
                {
                    case EffectKind.Stance:
                        if (stage == 0 && light != null) (stage, stageUntil) = (1, tick + line.Ticks);
                        break;
                    case EffectKind.StanceUp:
                        if (stage == 1) stage = 2;
                        break;
                    case EffectKind.CooldownCut:
                        skillReady = Math.Max(tick, skillReady - (int)(Ticks(line.Effect.CooldownMs ?? 0) * chance));
                        break;
                    default:
                        if (line.Applied.OnlyIf?.Is == ConditionKind.FirstUse && !isFirst) break;
                        running.RemoveAll(r => r.Until < tick || (chance >= 1 && !line.Effect.Stacks && r.Line.Group == line.Group));
                        running.Add(new(line, tick + line.Ticks, chance));
                        break;
                }
            }
        }
        return new(damage * Second / Length, breaks * Second / Length, used, light != null);
    }

    /// <summary>What one blow of this row is worth now, and how likely it is critical.</summary>
    private (double Strength, double Critical) Strength(Skill row, int tick, int stage, List<Running> running)
    {
        double attack = 0, dealt = 1, ignored = 0, chance = unit.CriticalChanceBp / Whole, more = 0, super = 0;
        void Add(EffectKind kind, Element? element, double value)
        {
            switch (kind)
            {
                case EffectKind.AtkUp: attack += value; break;
                case EffectKind.IgnoreDef: ignored += value; break;
                case EffectKind.CriticalUp: chance += value; break;
                case EffectKind.CriticalDamageUp: more += value; break;
                case EffectKind.SuperCritical: super += value; break;
                case EffectKind.DamageUp or EffectKind.Killer: dealt += value; break;
                case EffectKind.PhysicalDamageUp when row.DamageType == DamageType.Physical: dealt += value; break;
                case EffectKind.MagicDamageUp when row.DamageType == DamageType.Magic: dealt += value; break;
                case EffectKind.ElementDamageUp when row.Element == element: dealt += value; break;
                case EffectKind.ArtsDamageUp when PowerCounter.IsArts(row.Kind, rules): dealt += value; break;
            }
        }

        foreach (var line in lines[row]) if (line.Effect.ThisAction && (line.Applied.Stage ?? 0) <= stage) Add(line.Kind, line.Effect.Element, line.Size * line.Chance);
        foreach (var group in Groups(tick, stage, running)) Add(group.Kind, group.Element, group.Value);

        double Curve(double value) => value / (rules.AttackHalf + value);
        double Through(double defense) => rules.DefenseHalf / (rules.DefenseHalf + defense);
        chance = Math.Max(rules.CriticalChanceMinBp / Whole, Math.Min(rules.CriticalChanceMaxBp / Whole, chance));
        double Critical(int bp, bool grows) => !grows ? bp / Whole : rules.CriticalDamageUpAdds ? (bp / Whole) + more : bp / Whole * (1 + more);
        super = Math.Min(1, super);
        var critical = (super * Critical(rules.SuperCriticalBp, rules.CriticalDamageUpOnSuper ?? true)) + ((1 - super) * Critical(rules.CriticalBp, true));
        var through = Through(count.StandardDefense * (1 - Math.Min(1, ignored)));
        var hit = ((1 - chance) * through) + (chance * critical * (rules.CriticalIgnoresDefense ? 1 : through));
        return (Curve(unit.Stats90.Atk * (1 + attack)) / Curve(count.StandardAttack) * dealt * hit / Through(count.StandardDefense), chance);
    }

    /// <summary>
    /// Ruling R39. Of two without an end the later one took the place of the other, also when it is smaller. Of those with an end the newest counts. Of one with and
    /// one without an end the larger one. What stacks adds up to its most.
    /// </summary>
    private IEnumerable<(EffectKind Kind, Element? Element, double Value)> Groups(int tick, int stage, List<Running> running)
    {
        // An element is in no group of its own: two for different elements never meet, because a blow has one.
        var groups = new Dictionary<((EffectKind, Race?, EffectCondition?, bool, string?), Element?), (Line Line, double Layers, double Always, List<Running>? Timed)>();
        void Put(Line line, double layers, Running? timed)
        {
            var key = (line.Group, line.Effect.Element);
            var (_, had, forever, list) = groups.GetValueOrDefault(key, (line, 0, 0, null));
            if (timed is { } one) (list ??= []).Add(one);
            groups[key] = (line, had + layers, timed == null ? line.Size : forever, list);
        }
        foreach (var line in always) if ((line.Applied.Stage ?? 0) <= stage) Put(line, line.Chance, null);
        foreach (var line in running.Where(r => r.Until >= tick)) Put(line.Line, line.Chance, line);

        // As if it had come just now, all the time.
        foreach (var line in moments.Where(line => (line.Applied.Stage ?? 0) <= stage))
        {
            var key = (line.Group, line.Effect.Element);
            var (_, had, forever, list) = groups.GetValueOrDefault(key, (line, 0, 0, null));
            groups[key] = (line, had + (line.Effect.MaxStacks ?? PowerCheck.NoEnd), Math.Max(forever, line.Size), list);
        }

        foreach (var (key, (line, layers, forever, list)) in groups)
        {
            var value = forever;
            if (line.Effect.Stacks) value = line.Size * Math.Min(line.Effect.MaxStacks ?? PowerCheck.NoEnd, layers);
            else if (list != null)
            {
                double open = 1;
                value = 0;
                for (var i = list.Count - 1; i >= 0; i--)
                {
                    value += open * list[i].Chance * Math.Max(forever, list[i].Line.Size);
                    open *= 1 - list[i].Chance;
                }
                value += open * forever;
            }
            yield return (line.Kind, key.Item2, value);
        }
    }
}
