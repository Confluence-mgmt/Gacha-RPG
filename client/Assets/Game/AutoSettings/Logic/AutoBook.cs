using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using ActionSlot = Game.Sim.ActionSlot;
using AutoArts = Game.Sim.AutoArts;
using AutoCondition = Game.Sim.AutoCondition;
using AutoRule = Game.Sim.AutoRule;
using GameConfig = Game.Config.GameConfig;
using StatusKind = Game.Sim.StatusKind;

namespace Game.AutoSettings
{
    /// <summary>What one hero can do, and which choices a rule has. All out of the config, so nothing stands there to choose that no fight has.</summary>
    public sealed class AutoBook
    {
        private readonly GameConfig _config;
        private readonly Unit? _unit;
        private readonly Tier _tier;
        private readonly string?[] _items;

        /// <param name="items">What the hero wears, by slot, null where nothing is.</param>
        public AutoBook(GameConfig config, Unit? unit, int tier, string?[] items) => (_config, _unit, _tier, _items) = (config, unit, (Tier)tier, items);

        public int MostRules => _config.Combat.Auto.MaxRulesPerUnit;

        /// <summary>Those that the config offers, in its order. An ailment is only there when a hero or an item can bring one.</summary>
        public IReadOnlyList<AutoCondition> Conditions => _config.Combat.Auto.Conditions.Select(AutoFromConfig.ConditionOf).Where(c => Values(c).Count > 0).ToArray();

        /// <summary>The Arts that this hero has now.</summary>
        public IReadOnlyList<AutoArts> Arts => new[] { AutoArts.Arts, AutoArts.TrueArts, AutoArts.SuperArts }.Where(a => Can(ActionSlot.Arts + (int)a)).ToArray();

        /// <summary>What a rule can use now, in the order of the page.</summary>
        public IReadOnlyList<ActionSlot> Actions => Enumerable.Range((int)ActionSlot.Skill, ActionSlot.Equip3 - ActionSlot.Skill + 1).Select(a => (ActionSlot)a).Where(Can).ToArray();

        /// <summary>As in the fight: the chosen ones, or the next lower ones that the hero has, or the next higher ones.</summary>
        public AutoArts ArtsNow(AutoArts chosen)
        {
            var there = Arts;
            return there.Any(a => a <= chosen) ? there.Last(a => a <= chosen) : there.Count > 0 ? there[0] : AutoArts.Arts;
        }

        public bool Can(ActionSlot action) => action switch
        {
            ActionSlot.Skill => _unit?.Skill != null,
            ActionSlot.Arts => _unit?.Arts != null,
            ActionSlot.TrueArts => _unit?.TrueArts != null && _tier >= Tier.Awakened,
            ActionSlot.SuperArts => _unit?.SuperArts != null && _tier >= Tier.Awakened,
            ActionSlot.Equip1 => Item(0) != null,
            ActionSlot.Equip2 => Item(1) != null,
            ActionSlot.Equip3 => Item(2) != null,
            _ => false,
        };

        /// <summary>What is in this place, by its id in the config. Null: nothing.</summary>
        public string? Item(int at) => at < _items.Length ? _items[at] : null;

        /// <summary>The place that a setting is for. All three kinds of Arts share one.</summary>
        public static AutoSlot SlotOf(ActionSlot action) => action switch
        {
            ActionSlot.Skill => AutoSlot.Skill,
            ActionSlot.Equip1 => AutoSlot.Equip1,
            ActionSlot.Equip2 => AutoSlot.Equip2,
            ActionSlot.Equip3 => AutoSlot.Equip3,
            _ => AutoSlot.Arts,
        };

        /// <summary>False: a newer config does not allow this rule any more. The server takes nothing that has it.</summary>
        public static bool Allows(GameConfig config, AutoRule rule) => AutoCheck.Find(RulesFromConfig.Make(config).Auto, new AutoSetup { Rules = new[] { rule } }) == AutoProblem.None;

        /// <summary>This place is used by rules only. A rule for something the hero cannot do holds nothing back, as in the fight.</summary>
        public bool HasRule(AutoPlan plan, AutoSlot slot) => plan.Rules.Any(r => SlotOf(r.Action) == slot && Can(r.Action) && Allows(_config, r));

        /// <summary>
        /// What can be chosen for the number of a condition. One value: there is nothing to choose. For an ailment one for each kind, at its lowest level.
        /// </summary>
        public IReadOnlyList<long> Values(AutoCondition condition) => condition switch
        {
            AutoCondition.EnemyBroken => new long[] { 0 },
            AutoCondition.OwnHealthUnder or AutoCondition.OwnHealthAtLeast or AutoCondition.AnyAllyHealthUnder => Steps(1, 9, SimInfo.FullBp / 10),
            AutoCondition.OwnGaugeAtLeast => MostGauge is var most && most > 100 ? Steps(1, most / 50, 50 * SimInfo.Milli) : Steps(1, most / 25, 25 * SimInfo.Milli),
            AutoCondition.BossOrbsAtLeast => Steps(1, _config.Bosses?.OrbsToCast ?? 0, 1),
            AutoCondition.WaveIs => Steps(1, Stages.Select(s => s.Waves.Count).DefaultIfEmpty(1).Max(), 1),
            AutoCondition.EnemiesAtLeast => Steps(2, Stages.SelectMany(s => s.Waves).Select(w => w.Enemies.Count).DefaultIfEmpty(1).Max(), 1),
            AutoCondition.EnemyHasStatus => Ailments().Select(kind => AutoRule.StatusValue(kind, 1)).ToArray(),
            _ => Array.Empty<long>(),
        };

        /// <summary>What a rule begins with: a number that makes sense in most fights, so that nobody has to choose one.</summary>
        public long FirstValue(AutoCondition condition)
        {
            var values = Values(condition);
            var wanted = condition switch
            {
                AutoCondition.OwnHealthUnder or AutoCondition.AnyAllyHealthUnder => SimInfo.FullBp / 2,
                AutoCondition.OwnHealthAtLeast => SimInfo.FullBp * 8 / 10,
                AutoCondition.OwnGaugeAtLeast => 100 * SimInfo.Milli,
                AutoCondition.EnemiesAtLeast => 2,
                AutoCondition.BossOrbsAtLeast or AutoCondition.WaveIs => values[values.Count - 1],
                _ => values[0],
            };
            return values.Contains(wanted) ? wanted : values[0];
        }

        private IEnumerable<Stage> Stages => _config.Tables.StageTable.All;

        private int MostGauge => _config.Combat.Gauge is var gauge && _tier >= Tier.Ascended ? gauge.MaxAscended : _tier == Tier.Awakened ? gauge.MaxAwakened : gauge.Max;

        /// <summary>Those that heroes and items bring over an enemy. What only enemies do is on nobody that a rule looks at.</summary>
        private IEnumerable<StatusKind> Ailments() => _config.Tables.SkillTable.All.Where(s => s.Kind != ActionKind.Enemy).SelectMany(s => s.Effects)
            .Where(e => e.Target == Game.Config.EffectTarget.Hit || e.Target == Game.Config.EffectTarget.Enemies)
            .Select(e => _config.Tables.EffectTable.TryFindById(e.Effect, out var effect) && effect.Kind == Game.Config.EffectKind.Status ? effect.Status : null)
            .Where(s => s != null).Select(s => (StatusKind)Enum.Parse(typeof(StatusKind), s!.Value.ToString())).Distinct().OrderBy(s => s);

        private static long[] Steps(int from, int to, long each) => Enumerable.Range(from, Math.Max(0, to - from + 1)).Select(i => i * each).ToArray();
    }
}
