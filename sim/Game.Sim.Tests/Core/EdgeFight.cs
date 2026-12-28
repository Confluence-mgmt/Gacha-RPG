using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim.FromConfig;

namespace Game.Sim.Tests
{
    /// <summary>
    /// Small fights for SimVersionTests, each of them right at the border of a rule: the last tick that counts and the first that does not (T-199). The whole fights beside
    /// them hardly ever stand on such a border, and did not notice when it moved.
    /// </summary>
    internal sealed record EdgeFight(string Rule, BattleConfig Config, BattleSetup Setup, int Ticks, params BattleInput[] Inputs)
    {
        /// <summary>Is the fight still at its border? It says so itself, or a change of its numbers would make it blind.</summary>
        public Func<Seen, bool> IsAtTheBorder { get; init; } = _ => false;

        /// <summary>New ones go to the end: SimVersionTests knows them by their place.</summary>
        public static IReadOnlyList<EdgeFight> All { get; } = new[]
        {
            // ---- The end of a fight
            new EdgeFight("the time limit, and once more after a Continue", With(new FlowRules { TimeLimitTicks = 60, ContinueHealBp = SimInfo.FullBp }), Kit.Setup(new[] { Still }, Still), 130, BattleInput.Continue(61, 0))
            {
                IsAtTheBorder = seen => seen.Defeats.SequenceEqual(new[] { 60, 121 }),
            },
            new EdgeFight("no time limit at all", With(new FlowRules()), Kit.Setup(new[] { Still }, Still), 130) { IsAtTheBorder = seen => seen.Outcome == BattleOutcome.Running },
            new EdgeFight("the last wave falls in the last tick", With(new FlowRules { TimeLimitTicks = 10 }), Kit.Setup(new[] { Striker }, Still), 20) { IsAtTheBorder = seen => seen.Is(BattleOutcome.Victory, 10) },
            new EdgeFight("another wave falls in the last tick", With(new FlowRules { TimeLimitTicks = 10 }), TwoWaves(Striker, Still), 20) { IsAtTheBorder = seen => seen.Is(BattleOutcome.Defeat, 10) },
            new EdgeFight("both teams fall in one tick, in the last wave", Kit.Config, Kit.Setup(new[] { Striker }, Striker), 20) { IsAtTheBorder = seen => seen.Is(BattleOutcome.Victory, 10) },
            new EdgeFight("both teams fall in one tick, before the last wave", Kit.Config, TwoWaves(Striker, Striker), 20) { IsAtTheBorder = seen => seen.Is(BattleOutcome.Defeat, 10) },

            // ---- The Arts Chain
            new EdgeFight("the last tick of the Arts Chain, and one tick later", Chain, Three, 280, Arts(1, 0), Arts(91, 1), Arts(182, 2), Arts(272, 0))
            {
                IsAtTheBorder = seen => seen.Links.SequenceEqual(new[] { (91, 1_000L), (272, 1_000L) }),
            },
            new EdgeFight("the most of the Arts Chain", Chain, Three, 20, Arts(1, 0), Arts(2, 1), Arts(3, 2), Arts(4, 0), Arts(5, 1))
            {
                IsAtTheBorder = seen => seen.Links.SequenceEqual(new[] { (2, 1_000L), (3, 2_000L), (4, 2_500L), (5, 2_500L) }),
            },

            // ---- Half of the health
            new EdgeFight("gauge from half of the health up", Kit.Config, Kit.Setup(new[] { Pays(1_000, 4_990), Pays(1_000, 5_000), Pays(1_000, 5_010), Pays(1_001, 5_000) }, Still with { MaxHealth = 1_000 }), 100,
                Skill(1, 0), Skill(1, 1), Skill(1, 2), Skill(1, 3))
            {
                // 501, 500 and 499 of 1,000, and 501 of 1,001.
                IsAtTheBorder = seen => seen.Health.SequenceEqual(new long[] { 501, 500, 499, 501 }) && seen.Gauge.SequenceEqual(new long[] { 3_000, 3_000, 0, 3_000 }),
            },

            // ---- No defense
            new EdgeFight("zero defense", Kit.Config, Kit.Setup(new[] { Hitter(), Hitter(new StatValue(StatKind.IgnoreDefense, SimInfo.FullBp)) }, Armor(0), Armor(1), Armor(700), Armor(700, 9_999), Armor(700, 10_000), Armor(700, 15_000)), 5)
            {
                IsAtTheBorder = seen => seen.Hits.Take(6).SequenceEqual(new long[] { 41_176, 41_168, 36_115, 41_176, 41_176, 41_176 }) && seen.Hits.Skip(6).All(hit => hit == 41_176),
            },
            // Where every defense stops everything. Only the one who has none is hit.
            new EdgeFight("zero defense against a curve that starts at zero", Kit.Config with { Damage = Kit.Config.Damage with { DefenseHalf = 0 } }, Kit.Setup(new[] { Hitter() }, Armor(0), Armor(1)), 5)
            {
                IsAtTheBorder = seen => seen.Hits.SequenceEqual(new long[] { 41_176, 1 }),
            },

            // ---- Half of an odd health
            new EdgeFight("gauge at half of an odd health", Kit.Config, Kit.Setup(new[] { Pays(1_001, 5_005), Pays(1_001, 5_000) }, Still with { MaxHealth = 1_000 }), 100, Skill(1, 0), Skill(1, 1))
            {
                // 500 of 1,001 is less than half, by half a point.
                IsAtTheBorder = seen => seen.Health.SequenceEqual(new long[] { 500, 501 }) && seen.Gauge.SequenceEqual(new long[] { 0, 3_000 }),
            },

            // ---- A Continue after a loss by time, when everybody still stands
            new EdgeFight("a Continue heals the survivors to the full", With(new FlowRules { TimeLimitTicks = 60, ContinueHealBp = SimInfo.FullBp }), Hurt(5_000, 10), 65, Skill(1, 0), Skill(1, 1), BattleInput.Continue(61, 0))
            {
                IsAtTheBorder = seen => seen.Defeats.SequenceEqual(new[] { 60 }) && seen.Health.SequenceEqual(new long[] { 1_001, 1_001 }) && seen.Heals.SequenceEqual(new long[] { 500, 1 }),
            },
            // To 500 of 1,001. Whoever has more keeps it.
            new EdgeFight("a Continue heals the survivors to a share of their health", With(new FlowRules { TimeLimitTicks = 60, ContinueHealBp = 5_000 }), Hurt(5_015, 5_005, 5_000), 65, Skill(1, 0), Skill(1, 1), Skill(1, 2),
                BattleInput.Continue(61, 0))
            {
                IsAtTheBorder = seen => seen.Defeats.SequenceEqual(new[] { 60 }) && seen.Health.SequenceEqual(new long[] { 500, 500, 501 }) && seen.Heals.SequenceEqual(new long[] { 1 }),
            },

            // ---- The skill at the start of a wave. The first use ends the first wave in tick 1, the second one the fight in tick 2.
            new EdgeFight("the skill is ready in the first tick of a wave", With(new FlowRules { SkillsReadyAtWaveStart = true }), TwoWaves(Sweeper, Still), 5, Skill(1, 0), Skill(2, 0))
            {
                IsAtTheBorder = seen => seen.Is(BattleOutcome.Victory, 2),
            },
            new EdgeFight("the skill of a wave before is not ready", With(new FlowRules()), TwoWaves(Sweeper, Still), 65, Skill(1, 0), Skill(2, 0), Skill(60, 0), Skill(61, 0))
            {
                IsAtTheBorder = seen => seen.Is(BattleOutcome.Victory, 61),
            },
        };

        /// <summary>Which fight it is: what it begins with, and every tap.</summary>
        public ulong Start()
        {
            var hash = new StateHasher();
            hash.Add(unchecked((long)BattleFingerprint.Of(Config, Setup, 1)));
            hash.Add(Ticks);
            foreach (BattleInput input in Inputs)
                foreach (int part in new[] { input.Tick, input.PlayerSlot, input.UnitSlot, (int)input.Action, input.TargetSlot }) hash.Add(part);
            return hash.Value;
        }

        /// <summary>What was seen of it, and the number that stands for every tick.</summary>
        public Seen Play()
        {
            Battle battle = Battle.Create(Config, Setup, 1);
            var (defeats, links, hits, heals) = (new List<int>(), new List<(int, long)>(), new List<long>(), new List<long>());
            for (int tick = 1; tick <= Ticks; tick++)
            {
                bool ran = battle.State.Outcome == BattleOutcome.Running;
                BattleInput[] inputs = Inputs.Where(input => input.Tick == tick).ToArray();
                if (!ran && inputs.Length == 0) continue;
                battle.Step(inputs);
                if (battle.State.Outcome == BattleOutcome.Defeat) defeats.Add(tick);
                links.AddRange(battle.Events.All(BattleEventType.ArtsChained).Select(e => (tick, e.Extra)));
                hits.AddRange(battle.Events.All(BattleEventType.Hit).Select(e => e.Amount));
                heals.AddRange(battle.Events.All(BattleEventType.Healed).Select(e => e.Amount));
            }

            UnitState[] mine = battle.State.Units.Take(battle.State.PlayerCount).ToArray();
            return new Seen(battle.StateHash(), battle.State.Outcome, battle.State.Tick, defeats, links, hits, heals, mine.Select(unit => unit.Health).ToArray(), mine.Select(unit => unit.Gauge.Milli).ToArray());
        }

        public sealed record Seen(ulong Hash, BattleOutcome Outcome, int Tick, IReadOnlyList<int> Defeats, IReadOnlyList<(int Tick, long Bp)> Links, IReadOnlyList<long> Hits, IReadOnlyList<long> Heals, long[] Health, long[] Gauge)
        {
            public bool Is(BattleOutcome outcome, int tick) => (Outcome, Tick) == (outcome, tick);

            public override string ToString() =>
                $"{Outcome} in tick {Tick}, defeats [{string.Join(", ", Defeats)}], links [{string.Join(", ", Links)}], hits [{string.Join(", ", Hits)}], heals [{string.Join(", ", Heals)}], health [{string.Join(", ", Health)}], gauge [{string.Join(", ", Gauge)}]";
        }

        // ---- Who fights

        private static AreaSpec Everybody => new AreaSpec { Shape = AreaShape.All };

        /// <summary>Does nothing, and falls at the first hit.</summary>
        private static UnitConfig Still => Kit.Unit with { MaxHealth = 1 };

        /// <summary>Hits everybody in tick 10.</summary>
        private static UnitConfig Striker => Still with { Actions = new[] { Kit.Action(ActionSlot.Basic) with { Area = Everybody, CooldownTicks = 600, Hits = new[] { new HitConfig { AtTick = 9, RateBp = SimInfo.FullBp } } } } };

        /// <summary>Hits everybody in tick 1, a hundred times as hard, so that one part in ten thousand of it is seen.</summary>
        private static UnitConfig Hitter(params StatValue[] stats) => Kit.Unit with
        {
            BaseStats = stats,
            Actions = new[] { Kit.Action(ActionSlot.Basic) with { Area = Everybody, CooldownTicks = 600, Hits = new[] { new HitConfig { RateBp = 100 * SimInfo.FullBp } } } },
        };

        private static UnitConfig Armor(long defense, long lessBp = 0) =>
            Kit.Unit with { MaxHealth = 1_000_000, Defense = defense, BaseStats = lessBp == 0 ? Array.Empty<StatValue>() : new[] { new StatValue(StatKind.DefenseDown, lessBp) } };

        /// <summary>Pays this share of the health with its skill, once, and gains a point of gauge each second while half of it is left.</summary>
        private static UnitConfig Pays(long health, long bp) => Kit.Unit with
        {
            MaxHealth = health,
            Passives = new[] { new EffectConfig { Id = 1, Kind = EffectKind.GaugePerSecond, Target = EffectTarget.Self, GaugeCategory = GaugeCategory.Hp50, Amount = 1_000, DurationTicks = SimInfo.Forever } },
            Actions = new[]
            {
                new ActionConfig { Id = 1, Slot = ActionSlot.Skill, CooldownTicks = 600, Effects = new[] { new EffectConfig { Id = 2, Kind = EffectKind.SpendHealth, Target = EffectTarget.Self, RateBp = bp, Basis = AmountBasis.TargetMaxHealth } } },
            },
        };

        /// <summary>Units of 1,001 health that pay these shares of it, against one that does nothing.</summary>
        private static BattleSetup Hurt(params long[] bp) => Kit.Setup(bp.Select(share => Pays(1_001, share)).ToArray(), Still);

        /// <summary>Its skill hits everybody at once, is over in the same tick, and comes back after 60.</summary>
        private static UnitConfig Sweeper => Still with { Actions = new[] { Kit.Action(ActionSlot.Skill) with { Area = Everybody, DurationTicks = 0, CooldownTicks = 60 } } };

        private static BattleSetup TwoWaves(UnitConfig player, UnitConfig enemy) => Kit.Setup(new[] { player }, enemy) with { Waves = new[] { Kit.Wave(enemy), Kit.Wave(enemy) } };

        /// <summary>One unit for each of three players, with Arts that cost nothing and are over at once.</summary>
        private static BattleSetup Three
        {
            get
            {
                UnitConfig unit = Kit.Unit with { Actions = new[] { Kit.Action(ActionSlot.Arts) with { DurationTicks = 0, Area = Everybody } } };
                BattleSetup setup = Kit.Setup(new[] { unit, unit, unit }, Kit.Unit with { MaxHealth = 1_000_000 });
                return setup with { Players = setup.Players.Select((one, i) => one with { PlayerSlot = i, UnitSlot = 0 }).ToArray() };
            }
        }

        // The most is no whole number of links.
        private static BattleConfig Chain => With(Kit.Config.Flow with { ArtsChainTicks = 90, ArtsChainStepBp = 1_000, ArtsChainMaxBp = 2_500 });

        private static BattleConfig With(FlowRules flow) => Kit.Config with { Flow = flow };

        private static BattleInput Arts(int tick, int player) => new BattleInput(tick, player, 0, InputAction.Arts);

        private static BattleInput Skill(int tick, int unit) => new BattleInput(tick, 0, unit, InputAction.Skill);
    }
}
