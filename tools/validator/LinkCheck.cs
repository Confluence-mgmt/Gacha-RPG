using System.Reflection;
using Game.Sim.FromConfig;

namespace Game.Config.Validator;

/// <summary>On a method of <see cref="LinkCheck"/>: it is run. No other line is needed.</summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class CheckAttribute : Attribute;

/// <summary>What a schema cannot see: links between files, sums, and rows that do not make sense together.</summary>
/// <param name="now">Only for what is over: it is no longer compared with the numbers of today.</param>
internal sealed partial class LinkCheck(GameConfig config, bool finalArt, DateTimeOffset now)
{
    private const int Whole = 10_000;
    /// <summary>So many places the sim has: Skill and EnemySkill2 to 4.</summary>
    private const int SkillsOfAnEnemy = 4;
    private readonly MemoryDatabase tables = config.Tables;
    private readonly List<ConfigProblem> problems = [];

    /// <summary>The checks with a file of their own, by their names. A new one needs no line here, only its [Check].</summary>
    internal static IReadOnlyList<MethodInfo> Found { get; } =
    [
        .. typeof(LinkCheck).GetMethods(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly)
            .Where(method => method.IsDefined(typeof(CheckAttribute))).OrderBy(method => method.Name, StringComparer.Ordinal),
    ];

    public IReadOnlyList<ConfigProblem> Run()
    {
        Rules();
        foreach (var effect in tables.StatusEffectTable.All) CheckStatus(effect);
        foreach (var unit in tables.UnitTable.All) CheckUnit(unit);
        foreach (var skill in tables.SkillTable.All) CheckSkill(skill);
        foreach (var effect in tables.EffectTable.All) CheckEffect(effect);
        foreach (var item in tables.EquipmentTable.All)
        {
            NeedSkill("equipment", item.Id, "skill", item.Skill, ActionKind.Equipment);
            // Anybody with the right slot may wear it, ranged units too.
            CheckReach("equipment", item.Id, Movement.Ranged, new[] { item.Skill });
        }
        Enemies();
        foreach (var stage in tables.StageTable.All) CheckStage(stage);
        foreach (var banner in tables.BannerTable.All) CheckBanner(banner);
        foreach (var drop in tables.DropTable.All) CheckDrop(drop);
        foreach (var check in Found) check.CreateDelegate<Action>(this)();
        Earnable();
        Fights();
        return problems;
    }

    /// <summary>
    /// What a battle would refuse, asked of the code that makes the battle, so that no rule stands here a second time. Rows that a check above
    /// has named already are left out: a row that points at nothing cannot be built either.
    /// </summary>
    private void Fights()
    {
        var known = problems.Select(p => (p.File, p.Id)).ToHashSet();
        foreach (var (making, problem) in SetupFromConfig.Refusals(config))
        {
            var (file, id) = Place(problem.Where) ?? Place(making) ?? ("combat", problem.Where);
            // "No such row": the checks above name the row that points there, not everything that is made with it.
            if (known.Contains((file, id)) || (problem.Where.StartsWith('"') && known.Count > 0)) continue;
            var found = new ConfigProblem(file, id, $"no battle can be made with it: {problem.Reason}{(file == "effects" ? On(id) : "")}");
            // One bad effect stops every unit that has it.
            if (!problems.Contains(found)) problems.Add(found);
        }
    }

    /// <summary>"effect ef_1" is the row ef_1 of effects.json.</summary>
    private static (string File, string Id)? Place(string text) => text.Split(' ', 2) switch
    {
        ["effect", var id] => ("effects", id),
        ["skill", var id] => ("skills", id),
        ["unit", var id] => ("units", id),
        ["item", var id] => ("equipment", id),
        ["enemy", var id] => ("enemies", id),
        ["boss", var id] => ("bosses", id),
        ["stage", var id] => ("stages", id),
        [var path] when path.IndexOf('.') is > 0 and var dot => (path[..dot], path[(dot + 1)..]),
        _ => null,
    };

    private void Bad(string file, string id, string reason) => problems.Add(new(file, id, reason));

    private void Need(string file, string id, bool found, string what)
    {
        if (!found) Bad(file, id, $"points at {what}, which does not exist");
    }

    private void NeedSkill(string file, string id, string key, string skillId, ActionKind kind)
    {
        if (!tables.SkillTable.TryFindById(skillId, out var skill)) Need(file, id, false, $"{key} \"{skillId}\"");
        else if (skill.Kind != kind) Bad(file, id, $"{key} \"{skillId}\" is of the kind {skill.Kind}, it must be {kind}");
    }

    private void Rules()
    {
        var c = config.Combat;
        void Order(string key, int min, int max) { if (min > max) Bad("combat", key, $"min {min} is above max {max}"); }
        void Range(string key, IntRange? r) { if (r != null) Order(key, r.Min, r.Max); }

        Order("battle.waves", c.Battle.WavesMin, c.Battle.WavesMax);
        if (c.Battle.WavesUsual < c.Battle.WavesMin || c.Battle.WavesUsual > c.Battle.WavesMax) Bad("combat", "battle.wavesUsual", "is outside wavesMin to wavesMax");
        Range("actions.healBp", c.Actions.HealBp);
        Range("actions.healPerSecondBp", c.Actions.HealPerSecondBp);
        Order("movement.rangedHold", c.Movement.RangedHoldMinMilli, c.Movement.RangedHoldMaxMilli);
        if (c.Battle.PartyPlaces is { } places)
        {
            if (places.Count != c.Battle.UnitsPerParty) Bad("combat", "battle.partyPlaces", $"has {places.Count} places for {c.Battle.UnitsPerParty} units");
            foreach (var place in places.Where(p => p.XMilli > c.Movement.FieldWidthMilli || p.DepthMilli > c.Movement.FieldDepthMilli))
                Bad("combat", "battle.partyPlaces", $"has a place outside the field, at {place.XMilli}, {place.DepthMilli}");
        }
        Order("damage.criticalChance", c.Damage.CriticalChanceMinBp, c.Damage.CriticalChanceMaxBp);
        foreach (var (key, action) in new[]
        {
            ("skill", c.Actions.Skill), ("arts", c.Actions.Arts), ("trueArts", c.Actions.TrueArts),
            ("superArts", c.Actions.SuperArts), ("equipment", c.Actions.Equipment),
        })
        {
            Range($"actions.{key}.powerBp", action.PowerBp);
            Range($"actions.{key}.cooldownMs", action.CooldownMs);
            Range($"actions.{key}.breakValue", action.BreakValue);
            Range($"actions.{key}.durationTicks", action.DurationTicks);
            Range($"actions.{key}.hits", action.Hits);
        }
        Range("actions.basic.durationTicks", c.Actions.Basic?.DurationTicks);
        Range("actions.basic.hits", c.Actions.Basic?.Hits);
        Range("gauge.targetMilliPerSecond.newTeam", c.Gauge.TargetMilliPerSecond.NewTeam);
        Range("gauge.targetMilliPerSecond.endOfStory", c.Gauge.TargetMilliPerSecond.EndOfStory);
        Range("gauge.targetMilliPerSecond.raidReady", c.Gauge.TargetMilliPerSecond.RaidReady);
        if (c.Difficulty is { } difficulty)
        {
            foreach (var target in difficulty.Targets) Order($"difficulty.targets.{target.Kind}.hitBp", target.HitMinBp, target.HitMaxBp);
            foreach (var twice in difficulty.Targets.GroupBy(t => t.Kind).Where(g => g.Count() > 1)) Bad("combat", "difficulty.targets", $"names {twice.Key} {twice.Count()} times");
            foreach (var twice in difficulty.Points.GroupBy(p => p.Level).Where(g => g.Count() > 1)) Bad("combat", "difficulty.points", $"names level {twice.Key} {twice.Count()} times");
        }
        // An action that costs more than the gauge holds could never be used.
        if (c.Actions.Arts.GaugeCost > c.Gauge.Max) Bad("combat", "actions.arts.gaugeCost", "is above gauge.max");
        if (c.Actions.TrueArts.GaugeCost > c.Gauge.MaxAwakened) Bad("combat", "actions.trueArts.gaugeCost", "is above gauge.maxAwakened");
        if (c.Actions.SuperArts.GaugeCost > c.Gauge.MaxAwakened) Bad("combat", "actions.superArts.gaugeCost", "is above gauge.maxAwakened");
        if (c.Gauge.MaxAscended < c.Gauge.MaxAwakened) Bad("combat", "gauge.maxAscended", "is below gauge.maxAwakened");
    }

    private void CheckUnit(Unit u)
    {
        if (u.Stars != (u.Tier == Tier.Star4 ? 4 : 5)) Bad("units", u.Id, $"{u.Stars} stars do not fit the tier {u.Tier}");
        if (u.Basic != null) NeedSkill("units", u.Id, "basic", u.Basic, ActionKind.Basic);
        NeedSkill("units", u.Id, "skill", u.Skill, ActionKind.Skill);
        NeedSkill("units", u.Id, "arts", u.Arts, ActionKind.Arts);
        if (u.TrueArts != null) NeedSkill("units", u.Id, "trueArts", u.TrueArts, ActionKind.TrueArts);
        if (u.SuperArts != null) NeedSkill("units", u.Id, "superArts", u.SuperArts, ActionKind.SuperArts);
        if (u.Tier >= Tier.Awakened && (u.TrueArts == null || u.SuperArts == null)) Bad("units", u.Id, "an awakened unit needs trueArts and superArts");
        if (u.Tier < Tier.Awakened && u.SuperArts != null) Bad("units", u.Id, "only a unit that awakens may have superArts");
        if (u.Tier == Tier.Ascended && AscensionIsClosed) Bad("units", u.Id, "is Ascended, but \"ascension\" in stages.json is closed");
        foreach (var passive in u.Passives) NeedSkill("units", u.Id, "passive", passive, ActionKind.Passive);
        if (u.Tier < Tier.Awakened && u.Passives.Count > config.Combat.Battle.PassivesBeforeAwakening)
            Bad("units", u.Id, $"has {u.Passives.Count} passives, but only {config.Combat.Battle.PassivesBeforeAwakening} work before awakening, and it never awakens");
        CheckReach("units", u.Id, u.Movement, ActionsOf(u));
        CheckGauge(u);
        foreach (var slot in u.Slots.Where(s => s.Start > s.Max)) Bad("units", u.Id, $"slot {slot.Type} starts at {slot.Start}, above its max {slot.Max}");
    }

    /// <summary>With those that take the place of another while the unit is in its state.</summary>
    private IEnumerable<string?> ActionsOf(Unit u) => new[] { u.Basic, u.Skill, u.Arts, u.TrueArts, u.SuperArts }.SelectMany(id => new[] { id, Find(id)?.InStance });

    /// <summary>Ranged and floating ones keep their distance. With a shorter reach they would run to the enemy and back for each action.</summary>
    private void CheckReach(string file, string id, Movement style, IEnumerable<string?> actions)
    {
        if (style is not (Movement.Ranged or Movement.Float)) return;
        var least = config.Combat.Movement.RangedHoldMinMilli;
        foreach (var action in actions)
            if (action != null && tables.SkillTable.TryFindById(action, out var skill) && skill.ReachMilli < least)
                Bad(file, id, $"is {style} and keeps {least} away, but \"{action}\" reaches only {skill.ReachMilli}: it would run back and forth. Give it a reachMilli of {least} or more, or none");
    }

    /// <summary>The category on the effects is what counts in battle. The one on the unit is for menus and must say the same.</summary>
    private void CheckGauge(Unit u)
    {
        var found = new SortedSet<GaugeCategory>();
        foreach (var id in ActionsOf(u).Concat(u.Passives))
        {
            if (id == null || !tables.SkillTable.TryFindById(id, out var skill)) continue;
            foreach (var applied in skill.Effects)
                if (tables.EffectTable.TryFindById(applied.Effect, out var e) && e is { Kind: EffectKind.GaugePerSecond, Category: { } category }) found.Add(category);
        }
        if (u.Gauge is { } said ? !found.SetEquals([said]) : found.Count > 0)
            Bad("units", u.Id, $"gauge says {u.Gauge?.ToString() ?? "none"}, its effects say {(found.Count == 0 ? "none" : string.Join(", ", found))}");
    }

    private void CheckStatus(StatusEffect e)
    {
        void Needs(bool there, string key) { if (!there) Bad("status", Id(e.Id), $"{key} is missing"); }
        void Blocks(Blocked what) { if (!e.Blocks.Contains(what)) Bad("status", Id(e.Id), $"it must block {what}"); }

        // Only bleed stays until it is cleansed.
        if (e.Id != StatusKind.Bleed) Needs(e.DurationMs != null, "durationMs");
        switch (e.Id)
        {
            case StatusKind.Poison:
                Needs(e.MaxHealthPerSecondBp != null, "maxHealthPerSecondBp");
                Needs(e.BossCasterAttackPerSecondBp != null, "bossCasterAttackPerSecondBp");
                break;
            case StatusKind.Burn: Needs(e.CasterAttackPerSecondBp != null, "casterAttackPerSecondBp"); break;
            case StatusKind.Paralysis or StatusKind.Freeze or StatusKind.Faint: Blocks(Blocked.Act); break;
            case StatusKind.Seal: Blocks(Blocked.Skill); break;
            case StatusKind.Curse: Blocks(Blocked.Equipment); break;
            case StatusKind.Blind: Needs(e.MissBp != null, "missBp"); break;
            case StatusKind.Disease: Needs(e.HealingReceivedBp != null, "healingReceivedBp"); break;
            case StatusKind.Bleed: Needs(e.DamageTakenByLevelBp != null, "damageTakenByLevelBp"); break;
            default: throw new InvalidOperationException($"no rule says what {e.Id} needs");
        }

        static string Id(StatusKind kind) => kind.ToString().ToLowerInvariant();
    }

    private void CheckSkill(Skill s)
    {
        foreach (var e in s.Effects) Need("skills", s.Id, tables.EffectTable.TryFindById(e.Effect, out _), $"effect \"{e.Effect}\"");
        if (s.InStance != null) NeedSkill("skills", s.Id, "inStance", s.InStance, s.Kind);
        if (s.Kind == ActionKind.Passive)
        {
            if (s.PowerBp > 0 || s.Hits.Count > 0) Bad("skills", s.Id, "a passive cannot hit");
            return;
        }

        if (s.Art == null || (s.Art.Id == null && !s.Art.Placeholder)) Bad("skills", s.Id, "the action has no art. Until it is made: \"art\": { \"placeholder\": true }");
        else if (s.Art.Id != null && s.Art.Placeholder) Bad("skills", s.Id, "art has an id and is a placeholder. It can only be one");
        else if (finalArt && s.Art.Placeholder) Bad("skills", s.Id, "the art is still a placeholder");

        if (s.HealthShareBp != null && (s.Kind != ActionKind.Enemy || s.Hits.Count == 0)) Bad("skills", s.Id, "healthShareBp is for the hits of enemies only");
        if (s.DurationTicks == 0) Bad("skills", s.Id, "durationTicks is missing");
        if (s.PowerBp > 0 && s.Hits.Count == 0) Bad("skills", s.Id, "it has power but no hits");
        if (s.Hits.Count > 0)
        {
            var sum = s.Hits.Sum(h => (long)h.ShareBp);
            if (sum != Whole) Bad("skills", s.Id, $"the shares of its hits add up to {sum}, not {Whole}");
            // Said, not guessed: a row that forgot them would hit as neutral, physical or for nothing.
            if (s.Element == null) Bad("skills", s.Id, "it has hits, but element is missing");
            if (s.DamageType == null) Bad("skills", s.Id, "it has hits, but damageType is missing");
            if (s.PowerBp == null) Bad("skills", s.Id, "it has hits, but powerBp is missing (0 is allowed)");
            if (s.Area == null) Bad("skills", s.Id, "it has hits but no area");
            if (s.Hits.Any(h => h.AtTick >= s.DurationTicks)) Bad("skills", s.Id, "a hit comes after the action has ended");
        }
        if (s.Area is { Type: AreaType.Box, WidthMilli: 0 } or { Type: AreaType.Box, DepthMilli: 0 }) Bad("skills", s.Id, "a box area needs widthMilli and depthMilli");

        var a = config.Combat.Actions;
        var limits = s.Kind switch
        {
            ActionKind.Skill => a.Skill,
            ActionKind.Arts => a.Arts,
            ActionKind.TrueArts => a.TrueArts,
            ActionKind.SuperArts => a.SuperArts,
            ActionKind.Equipment => a.Equipment,
            _ => null,
        };
        // No damage and no break are always allowed: a healer's skill has neither.
        if (s.PowerBp is > 0 and var power) Within(s.Id, "powerBp", power, limits?.PowerBp);
        if (s.BreakValue > 0) Within(s.Id, "breakValue", s.BreakValue, limits?.BreakValue);
        Within(s.Id, "cooldownMs", s.CooldownMs, limits?.CooldownMs);
        CheckTimes(s, s.Kind == ActionKind.Basic ? a.Basic : limits);
    }

    /// <summary>Ruling R92. Items and enemies have no such spans.</summary>
    private void CheckTimes(Skill s, ActionRules? limits)
    {
        Within(s.Id, "durationTicks", s.DurationTicks, limits?.DurationTicks);
        if (s.Hits.Count > 0) Within(s.Id, "the number of hits", s.Hits.Count, limits?.Hits);
        else if (limits?.EffectsAtTick is { } tick)
        {
            if (tick >= s.DurationTicks) Bad("skills", s.Id, $"it ends before tick {tick}, at which one without hits brings its effects (combat.json, effectsAtTick)");
        }
        // What begins a state may do without a blow: the blow is in the one that takes its place.
        else if (limits?.Hits != null && !s.Effects.Any(a => tables.EffectTable.TryFindById(a.Effect, out var e) && e.Kind == EffectKind.Stance)) Bad("skills", s.Id, $"it has no hits, and {s.Kind} always has");
        if (s.Hits.Zip(s.Hits.Skip(1)).Any(two => two.First.AtTick >= two.Second.AtTick)) Bad("skills", s.Id, "its hits do not stand in the order of their ticks");
    }

    private void Within(string id, string key, int value, IntRange? range)
    {
        if (range != null && (value < range.Min || value > range.Max))
            Bad("skills", id, $"{key} {value} is outside {range.Min} to {range.Max}, the span in combat.json");
    }

    private void CheckEffect(Effect e)
    {
        void Needs(bool there, string key) { if (!there) Bad("effects", e.Id, $"{key} is missing, {e.Kind} needs it"); }
        void Only(bool there, string key, EffectKind kind) { if (there && e.Kind != kind) Bad("effects", e.Id, $"{key} is for {kind} only, {e.Kind} does not read it"); }
        Only(e.CooldownMs != null, "cooldownMs", EffectKind.CooldownCut);
        Only(e.EquipmentType != null, "equipmentType", EffectKind.EquipmentSpeedUp);
        Only(e.BreakValue != null, "breakValue", EffectKind.BreakDamage);
        Only(e.RaidAmountBp != null, "raidAmountBp", EffectKind.BreakBarCut);
        if (e.DamageType != null && e.Kind is not (EffectKind.ResistanceUp or EffectKind.ResistanceDown)) Bad("effects", e.Id, $"damageType is for a resistance only, {e.Kind} does not read it");
        if (e.DamageType != null && e.Element != null) Bad("effects", e.Id, "names an element and a damageType, only one of them can hold");
        if (e.DurationMs != null && e.Kind is EffectKind.Revive or EffectKind.CooldownCut or EffectKind.BreakDamage or EffectKind.BreakBarCut or EffectKind.StanceUp or EffectKind.EquipmentReady)
            Bad("effects", e.Id, $"{e.Kind} happens at once, durationMs says nothing");
        switch (e.Kind)
        {
            case EffectKind.Status:
                Needs(e.Status != null, "status");
                if (e.Status == StatusKind.Bleed)
                {
                    Needs(e.Level != null, "level");
                    var levels = tables.StatusEffectTable.FindById(StatusKind.Bleed).DamageTakenByLevelBp?.Count ?? 0;
                    if (e.Level > levels) Bad("effects", e.Id, $"level {e.Level} is above the {levels} levels in status.json");
                }
                break;
            case EffectKind.Cleanse or EffectKind.Cover or EffectKind.Taunt or EffectKind.SuperCritical or EffectKind.StanceUp or EffectKind.EquipmentReady: break;
            case EffectKind.Stance: Needs(e.DurationMs != null, "durationMs"); break;
            case EffectKind.CooldownCut: Needs(e.CooldownMs != null, "cooldownMs"); break;
            case EffectKind.BreakDamage:
                Needs(e.BreakValue != null, "breakValue");
                CheckBreak(e);
                break;
            case EffectKind.GaugeGift: Needs(e.Gauge != null, "gauge"); break;
            case EffectKind.GaugePerSecond:
                Needs(e.GaugeMilliPerSecond != null, "gaugeMilliPerSecond");
                Needs(e.Category != null, "category");
                break;
            default:
                Needs(e.AmountBp != null, "amountBp");
                if (e.Kind == EffectKind.Heal) CheckHeal(e);
                // A part of a whole. More than that is a slip of the pen.
                if (e.Kind is EffectKind.Revive or EffectKind.SpendHealth or EffectKind.BreakBarCut && Math.Max(e.AmountBp ?? 0, e.RaidAmountBp ?? 0) > Whole) Bad("effects", e.Id, $"more than all of it: {Whole} is the whole");
                if (e.Kind == EffectKind.BreakBarCut) Needs(e.RaidAmountBp != null, "raidAmountBp");
                if (e.Kind == EffectKind.EquipmentSpeedUp && config.Combat.Actions.EquipmentSpeedUpMaxBp is var most && !(e.AmountBp <= most))
                    Bad("effects", e.Id, most == null ? "combat.actions.equipmentSpeedUpMaxBp is missing, so it would do nothing" : $"amountBp {e.AmountBp} is above {most}, the most that all of them together give (combat.actions.equipmentSpeedUpMaxBp)");
                if (e.Kind == EffectKind.ElementDamageUp) Needs(e.Element != null, "element");
                if (e.Kind == EffectKind.Killer)
                {
                    Needs(e.Race != null, "race");
                    if (e.Element != null) Bad("effects", e.Id, "a killer is against a race, never against an element");
                }
                if (e.Kind == EffectKind.StatusResistanceUp) Needs(e.Status != null, "status");
                break;
        }
    }

    /// <summary>The spans in combat.json hold for the break of an ability itself, not for what its effects add.</summary>
    private void CheckBreak(Effect e)
    {
        if (tables.BossTable.Count == 0) return;
        var bar = tables.BossTable.All.Min(boss => boss.BreakBar);
        if (e.BreakValue >= bar) BadEffect(e.Id, $"breakValue {e.BreakValue} alone empties the smallest break bar of a boss. At most {bar - 1} is allowed");
    }

    /// <summary>One at once has a span, one that comes each second another. Without a time it is at once, but on a passive each second for ever.</summary>
    private void CheckHeal(Effect e)
    {
        if (e.DurationMs < 1000) BadEffect(e.Id, $"a heal for {e.DurationMs} ms ends before its first second, so it never pays");
        if (e.AmountBp is not { } heal) return;
        // True: on a passive that is always there, so for ever. One with a moment gives it at once.
        var always = tables.SkillTable.All.Where(s => s.Effects.Any(a => a.Effect == e.Id)).Select(s => s.Kind == ActionKind.Passive && s.When == null).ToHashSet();
        if ((e.DurationMs != null || always.Contains(true)) && config.Combat.Actions.HealPerSecondBp is { } each && (heal < each.Min || heal > each.Max))
            BadEffect(e.Id, $"a heal of {heal} each second is outside {each.Min} to {each.Max}, combat.actions.healPerSecondBp");
        if (config.Combat.Actions.HealBp is not { } span) return;
        if (e.DurationMs is { } time)
        {
            var all = (long)heal * (time / 1000);
            if (all > span.Max) BadEffect(e.Id, $"a heal of {heal} each second for {time} ms is {all} in all, more than the {span.Max} of combat.actions.healBp");
        }
        else if (!always.SetEquals([true]) && (heal < span.Min || heal > span.Max)) BadEffect(e.Id, $"a heal of {heal} is outside {span.Min} to {span.Max}, combat.actions.healBp");
    }

    private void Enemies()
    {
        foreach (var enemy in tables.EnemyTable.All)
        {
            foreach (var skill in enemy.Skills) NeedSkill("enemies", enemy.Id, "skill", skill, ActionKind.Enemy);
            var known = enemy.Skills.Select(id => tables.SkillTable.TryFindById(id, out var skill) ? skill : null).OfType<Skill>().ToList();
            var always = known.Count(s => s.CooldownMs == 0);
            if (always > 1) Bad("enemies", enemy.Id, $"has {always} skills without cooldownMs. Only its basic attack may have none");
            if (known.Count - always > SkillsOfAnEnemy) Bad("enemies", enemy.Id, $"has {known.Count - always} skills with cooldownMs, {SkillsOfAnEnemy} are the most");
            if (2L * enemy.HalfWidthMilli > config.Combat.Movement.FieldWidthMilli)
                Bad("enemies", enemy.Id, $"its body is {2L * enemy.HalfWidthMilli} wide, and the field only {config.Combat.Movement.FieldWidthMilli}. halfWidthMilli is half of it");
            CheckReach("enemies", enemy.Id, enemy.Movement, enemy.Skills);
            if (enemy.Kind is { } kind && config.Combat.Difficulty?.Targets.Any(t => t.Kind == kind) != true) Bad("enemies", enemy.Id, $"combat.difficulty.targets has no row for {kind}");
            if (enemy.Level is { } level && config.Combat.Difficulty?.Points.Any(p => p.Level == level) != true) Bad("enemies", enemy.Id, $"combat.difficulty.points has no row for level {level}");
        }
        foreach (var boss in tables.BossTable.All)
        {
            Need("bosses", boss.Id, tables.EnemyTable.TryFindById(boss.Enemy, out _), $"enemy \"{boss.Enemy}\"");
            NeedSkill("bosses", boss.Id, "bigAttack", boss.BigAttack, ActionKind.Enemy);
        }
    }

    private void CheckStage(Stage stage)
    {
        var battle = config.Combat.Battle;
        var field = config.Combat.Movement;
        if (stage.Waves.Count < battle.WavesMin || stage.Waves.Count > battle.WavesMax)
            Bad("stages", stage.Id, $"has {stage.Waves.Count} waves, combat.json allows {battle.WavesMin} to {battle.WavesMax}");
        foreach (var spawn in stage.Waves.SelectMany(w => w.Enemies))
        {
            if ((spawn.Enemy == null) == (spawn.Boss == null)) Bad("stages", stage.Id, "each place in a wave needs either enemy or boss");
            if (spawn.Enemy != null) Need("stages", stage.Id, tables.EnemyTable.TryFindById(spawn.Enemy, out _), $"enemy \"{spawn.Enemy}\"");
            if (spawn.Boss != null) Need("stages", stage.Id, tables.BossTable.TryFindById(spawn.Boss, out _), $"boss \"{spawn.Boss}\"");
            if (spawn.XMilli > field.FieldWidthMilli || spawn.DepthMilli > field.FieldDepthMilli) Bad("stages", stage.Id, $"places an enemy outside the field, at {spawn.XMilli}, {spawn.DepthMilli}");
        }
        // An area lies around the middle of its target. Beside a body as wide as that nobody else would be in it.
        foreach (var wave in stage.Waves.Where(w => w.Enemies.Count > 1))
            foreach (var giant in wave.Enemies.Select(Who).Where(e => e?.Kind is EnemyKind.GiantBossAdvanced or EnemyKind.GiantBossPro or EnemyKind.GiantBossAwakened or EnemyKind.WeeklyRaid))
                Bad("stages", stage.Id, $"{giant!.Id} has company in its wave. A {giant.Kind} stands alone");
        foreach (var drop in stage.Drops) Need("stages", stage.Id, tables.DropTable.TryFindById(drop, out _), $"drop \"{drop}\"");
    }

    private Enemy? Who(Spawn spawn)
    {
        var id = spawn.Boss != null && tables.BossTable.TryFindById(spawn.Boss, out var boss) ? boss.Enemy : spawn.Enemy;
        return id != null && tables.EnemyTable.TryFindById(id, out var enemy) ? enemy : null;
    }

    private void CheckBanner(Banner b)
    {
        var kind = b.Kind == BannerKind.Equipment ? RewardKind.Equipment : RewardKind.Unit;
        var sum = (long)b.RatesBp.Hero + b.RatesBp.Ascended + b.RatesBp.Star5 + b.RatesBp.Star4 + b.RatesBp.Star3;
        if (sum != Whole) Bad("banners", b.Id, $"the rates add up to {sum}, not {Whole}");
        if (b.Featured != null) Need("banners", b.Id, Exists(kind, b.Featured), $"{Name(kind)} \"{b.Featured}\"");
        if (b.Kind == BannerKind.Limited && b.Featured == null) Bad("banners", b.Id, "a limited banner needs featured");
        foreach (var id in b.Pool) Need("banners", b.Id, Exists(kind, id), $"{Name(kind)} \"{id}\"");
        if (b.SoftFrom > b.HardAt) Bad("banners", b.Id, $"softFrom {b.SoftFrom} comes after hardAt {b.HardAt}");
    }

    private void CheckDrop(Drop d)
    {
        var sum = d.Entries.Sum(e => (long)e.ChanceBp);
        if (sum != Whole) Bad("drops", d.Id, $"the chances add up to {sum}, not {Whole}");
        foreach (var entry in d.Entries) CheckReward("drops", d.Id, entry.Reward);
    }

    private void CheckReward(string file, string id, Reward r)
    {
        if (r.Kind == RewardKind.Nothing)
        {
            if (r.Id != null || r.Count != 0) Bad(file, id, "a reward of nothing has no id and the count 0");
            return;
        }
        if (r.Id == null) Bad(file, id, $"a reward of the kind {Name(r.Kind)} needs an id");
        else Need(file, id, Exists(r.Kind, r.Id), $"{Name(r.Kind)} \"{r.Id}\"");
        if (r.Count == 0) Bad(file, id, $"gives 0 of {Name(r.Kind)} \"{r.Id}\"");
    }

    private static string Name(RewardKind kind) => kind.ToString().ToLowerInvariant();

    private bool Exists(RewardKind kind, string id) => kind switch
    {
        RewardKind.Unit => tables.UnitTable.TryFindById(id, out _),
        RewardKind.Equipment => tables.EquipmentTable.TryFindById(id, out _),
        RewardKind.Material => tables.MaterialTable.TryFindById(id, out _),
        RewardKind.Currency => tables.CurrencyTable.TryFindById(id, out _),
        _ => false,
    };

    private void Earnable()
    {
        var sources = new HashSet<(RewardKind, string)>();
        void Give(IEnumerable<Reward> rewards) { foreach (var r in rewards) if (r.Id != null) sources.Add((r.Kind, r.Id)); }

        foreach (var b in OpenBanners)
        {
            var kind = b.Kind == BannerKind.Equipment ? RewardKind.Equipment : RewardKind.Unit;
            // A featured share of 0 means that the banner never gives it.
            if (b.Featured != null && b.FeaturedShareBp > 0) sources.Add((kind, b.Featured));
            foreach (var id in PoolOf(b).Where(id => RateOf(b, kind, id) > 0)) sources.Add((kind, id));
        }
        // Only drops that a stage really gives.
        var used = tables.StageTable.All.SelectMany(s => s.LuckTable is { } luck ? s.Drops.Append(luck) : s.Drops).ToHashSet(StringComparer.Ordinal);
        foreach (var drop in tables.DropTable.All.Where(d => used.Contains(d.Id))) Give(drop.Entries.Select(e => e.Reward));
        foreach (var stage in tables.StageTable.All) Give((stage.Story?.Goals ?? []).SelectMany(goal => goal.Gets));
        // The free summon of the first session. What has no chance is refused in its own check.
        foreach (var id in config.Story?.FirstSession.FreeSummon.Pool ?? []) sources.Add((RewardKind.Unit, id));
        Give(DailyRewards.Where(line => !line.Retired).SelectMany(line => line.Rewards));
        Give(config.Expedition!.Places.SelectMany(place => place.Rewards));
        var social = config.Social!;
        Give(social.Guilds.GoalSteps.SelectMany(step => step.Gives).Append(social.Friends.FirstBattle).Select(cost => new Reward { Kind = cost.Kind, Id = cost.Id, Count = cost.Count }));
        // While it runs, every win gives it.
        foreach (var e in OpenEvents.Where(e => e.Currency != null)) sources.Add((RewardKind.Currency, e.Currency!));
        Give(ArenaGives.SelectMany(line => line.Gives).Concat(RaidGives).Select(cost => new Reward { Kind = cost.Kind, Id = cost.Id, Count = cost.Count }));
        if (config.Growth is { } growth && tables.UnitTable.All.Any(u => u.Starter || sources.Contains((RewardKind.Unit, u.Id)))) sources.Add((RewardKind.Currency, growth.DupeToken));
        // A recipe or a line of a shop gives nothing as long as nobody can pay it. One recipe may need what another one makes.
        bool more;
        do
        {
            more = false;
            foreach (var recipe in tables.CraftRecipeTable.All.Where(r => r.Costs.All(cost => Items(cost).All(item => sources.Contains((cost.Kind, item))))))
                more |= sources.Add((RewardKind.Equipment, recipe.Makes));
            foreach (var gain in ShopLines.Where(line => line.Price.All(cost => sources.Contains((cost.Kind, cost.Id)))).SelectMany(line => line.Gives).Where(gain => gain.Id != null))
                more |= sources.Add((gain.Kind, gain.Id!));
        }
        while (more);

        void Check(string file, RewardKind kind, string id, string? unearnable)
        {
            if (unearnable == null && !sources.Contains((kind, id)))
                Bad(file, id, "nobody can earn it: no banner, stage drop, bonus goal, shop, login, mission, goal of guilds, first battle with somebody, event, the arena, the Weekly Raid or recipe gives it. If that is meant, say why in \"unearnable\"");
        }
        foreach (var u in tables.UnitTable.All.Where(u => !u.Starter)) Check("units", RewardKind.Unit, u.Id, u.Unearnable);
        // Section 9.3: two caps for Luck. Whoever is only won or bought is farmed.
        var summoned = OpenBanners.Where(b => b.Kind != BannerKind.Equipment).SelectMany(b => b.Featured is { } best ? PoolOf(b).Append(best) : PoolOf(b)).Concat(config.Story?.FirstSession.FreeSummon.Pool ?? []).ToHashSet(StringComparer.Ordinal);
        foreach (var u in tables.UnitTable.All.Where(u => !u.Starter && !u.Farmed && u.Unearnable == null && sources.Contains((RewardKind.Unit, u.Id)) && !summoned.Contains(u.Id)))
            Bad("units", u.Id, "comes from no banner, no free summon and is no starter, so it is farmed. Say so with \"farmed\": true, or it gets the Luck cap of a summoned one");
        foreach (var e in tables.EquipmentTable.All) Check("equipment", RewardKind.Equipment, e.Id, e.Unearnable);
        foreach (var m in tables.MaterialTable.All) Check("growth", RewardKind.Material, m.Id, m.Unearnable);
        foreach (var c in tables.CurrencyTable.All) Check("shop", RewardKind.Currency, c.Id, c.Unearnable);
    }

    /// <summary>Awakened is grown, not pulled: such a unit comes as 5 stars.</summary>
    private static Tier PulledAs(Unit unit) => unit.Tier == Tier.Awakened ? Tier.Star5 : unit.Tier;

    private int RateOf(Banner b, RewardKind kind, string id) => !Exists(kind, id) ? 0
        : TierOf(kind, id) switch { Tier.Ascended => b.RatesBp.Ascended, Tier.Star5 => b.RatesBp.Star5, Tier.Star4 => b.RatesBp.Star4, _ => b.RatesBp.Star3 };
}
