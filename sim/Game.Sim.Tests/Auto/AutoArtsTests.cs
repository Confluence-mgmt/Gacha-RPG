using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>Which Arts auto play uses, and saving gauge for it (ruling R38). With the real gauge module.</summary>
    public class AutoArtsTests
    {
        private static readonly ActionSlot[] AllArts = { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts };

        private static AutoRule Rule(AutoCondition condition, long value, ActionSlot action) => AutoBench.Rule(condition, value, action);

        /// <summary>One unit against a boss that lives through it. The Arts cost 100, 200 and 300.</summary>
        private static Battle Fight(AutoSetup auto, UnitTier tier = UnitTier.Ascended, params ActionSlot[] arts)
        {
            UnitConfig unit = Kit.Unit with
            {
                Tier = tier,
                Actions = arts.Select(slot => Kit.Action(slot) with { GaugeCostMilli = 100_000 * (1 + slot - ActionSlot.Arts) })
                    .Append(Kit.Action(ActionSlot.Skill) with { CooldownTicks = 300 }).ToArray(),
            };
            BattleSetup setup = Kit.Setup(new[] { unit }, Kit.Boss with { MaxHealth = 1_000_000_000 });
            setup.Players[0] = setup.Players[0] with { Auto = auto };
            return Battle.Create(Kit.Config, setup, 1, Kit.Fakes(gauge: new GaugeModule(), auto: new AutoModule()));
        }

        /// <summary>One more point of gauge in each tick. Gives what the unit started, without the skill.</summary>
        private static List<ActionSlot> Play(Battle battle, int ticks, params BattleInput[] inputs)
        {
            var started = new List<ActionSlot>();
            UnitState unit = battle.State.Units[0];
            for (int i = 0; i < ticks; i++)
            {
                unit.Gauge.Milli = System.Math.Min(unit.Gauge.MaxMilli, unit.Gauge.Milli + 1_000);
                battle.Step(inputs.Where(input => input.Tick == battle.State.Tick + 1).ToArray());
                started.AddRange(battle.Events.All(BattleEventType.ActionStarted).Where(e => e.Source == 0).Select(e => (ActionSlot)e.Kind));
            }

            Assert.Contains(ActionSlot.Skill, started);
            return started.Where(slot => slot != ActionSlot.Skill).ToList();
        }

        [Fact]
        public void SavesForTrueArts()
        {
            List<ActionSlot> started = Play(Fight(new AutoSetup(), arts: AllArts), 2_000);
            Assert.InRange(started.Count, 9, 10);
            Assert.All(started, slot => Assert.Equal(ActionSlot.TrueArts, slot));
        }

        [Theory]
        [InlineData(AutoArts.Arts, ActionSlot.Arts)]
        [InlineData(AutoArts.TrueArts, ActionSlot.TrueArts)]
        [InlineData(AutoArts.SuperArts, ActionSlot.SuperArts)]
        public void EachChoice(AutoArts choice, ActionSlot expected)
        {
            List<ActionSlot> started = Play(Fight(new AutoSetup { Arts = choice }, arts: AllArts), 1_000);
            Assert.True(started.Count >= 3);
            Assert.All(started, slot => Assert.Equal(expected, slot));
        }

        [Theory]
        [InlineData(UnitTier.Ascended, new[] { ActionSlot.Arts, ActionSlot.TrueArts }, AutoArts.SuperArts, ActionSlot.TrueArts)]
        [InlineData(UnitTier.Ascended, new[] { ActionSlot.Arts }, AutoArts.SuperArts, ActionSlot.Arts)]
        [InlineData(UnitTier.Ascended, new[] { ActionSlot.Arts }, AutoArts.TrueArts, ActionSlot.Arts)]
        // An awakened one holds enough for all three (R79).
        [InlineData(UnitTier.Awakened, new[] { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts }, AutoArts.SuperArts, ActionSlot.SuperArts)]
        // It has them, but can never hold enough gauge.
        [InlineData(UnitTier.Base, new[] { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts }, AutoArts.SuperArts, ActionSlot.Arts)]
        public void AMissingChoiceTakesTheNextLower(UnitTier tier, ActionSlot[] has, AutoArts choice, ActionSlot expected)
        {
            List<ActionSlot> started = Play(Fight(new AutoSetup { Arts = choice }, tier, has), 1_000);
            Assert.NotEmpty(started);
            Assert.All(started, slot => Assert.Equal(expected, slot));
        }

        [Fact]
        public void TheStartComesFromTheConfig()
        {
            foreach (AutoArts arts in new[] { AutoArts.Arts, AutoArts.TrueArts, AutoArts.SuperArts })
            {
                BattleConfig config = Kit.Config with { Auto = AutoTestRules.Spec with { NewUnitArts = arts } };
                Assert.Equal(arts, Kit.Context(Kit.Fakes(auto: new AutoModule()), config: config).State.Units[0].Auto.Arts);
            }
        }

        [Fact]
        public void AMatchingArtsRuleSavesTheGauge()
        {
            var auto = new AutoSetup
            {
                Rules = new[] { Rule(AutoCondition.EnemyBroken, 0, ActionSlot.TrueArts), Rule(AutoCondition.EnemiesAtLeast, 1, ActionSlot.Arts) },
            };
            Battle battle = Fight(auto, arts: AllArts);
            Assert.All(Play(battle, 450), slot => Assert.Equal(ActionSlot.Arts, slot));
            battle.State.Units[1].Break.IsBroken = true;
            List<ActionSlot> whileBroken = Play(battle, 650);
            Assert.True(whileBroken.Count >= 3);
            Assert.All(whileBroken, slot => Assert.Equal(ActionSlot.TrueArts, slot));
            battle.State.Units[1].Break.IsBroken = false;
            Assert.All(Play(battle, 450), slot => Assert.Equal(ActionSlot.Arts, slot));
        }

        [Fact]
        public void OnlyMissingGaugeBlocksAndOnlyArts()
        {
            AutoRule[] rules =
            {
                Rule(AutoCondition.WaveIs, 1, ActionSlot.TrueArts), Rule(AutoCondition.WaveIs, 1, ActionSlot.Arts),
                Rule(AutoCondition.WaveIs, 1, ActionSlot.Equip2),
            };
            var bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn, Rules = rules }, Kit.Boss);
            void Refuse(ActionRefusal refusal) =>
                bench.Actions.Answer = (_, slot) => slot == ActionSlot.TrueArts ? refusal : ActionRefusal.None;

            Refuse(ActionRefusal.NotEnoughGauge);
            Assert.Equal(ActionSlot.Equip2, bench.Next()?.Slot);
            foreach (ActionRefusal other in new[] { ActionRefusal.OnCooldown, ActionRefusal.NoSuchAction, ActionRefusal.Sealed })
            {
                Refuse(other);
                Assert.Equal(ActionSlot.Arts, bench.Next()?.Slot);
            }

            // A skill or an item that costs gauge saves nothing: only Arts do.
            bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn, Rules = new[] { rules[2], rules[1] } }, Kit.Boss);
            bench.Actions.Answer = (_, slot) => slot == ActionSlot.Equip2 ? ActionRefusal.NotEnoughGauge : ActionRefusal.None;
            Assert.Equal(ActionSlot.Arts, bench.Next()?.Slot);
        }

        [Fact]
        public void ARuleThatCanNeverBePaidHoldsNothingBack()
        {
            var auto = new AutoSetup
            {
                Rules = new[] { Rule(AutoCondition.EnemiesAtLeast, 1, ActionSlot.SuperArts), Rule(AutoCondition.EnemiesAtLeast, 1, ActionSlot.Arts) },
            };
            Assert.Contains(ActionSlot.Arts, Play(Fight(auto, UnitTier.Base, AllArts), 400));
        }

        [Fact]
        public void SwitchedLive()
        {
            BattleInput[] inputs = { BattleInput.SetAutoArts(301, 0, 0, AutoArts.Arts), BattleInput.SetAutoArts(900, 0, 0, AutoArts.SuperArts) };
            Battle battle = Fight(new AutoSetup(), arts: AllArts);
            Assert.Equal(new[] { ActionSlot.TrueArts }, Play(battle, 300, inputs));
            List<ActionSlot> second = Play(battle, 599, inputs);
            Assert.True(second.Count >= 5);
            Assert.All(second, slot => Assert.Equal(ActionSlot.Arts, slot));
            battle.Step(inputs[1..]);
            Assert.Equal(AutoArts.SuperArts, battle.State.Units[0].Auto.Arts);
            Assert.Equal((int)AutoArts.SuperArts, battle.Events.All(BattleEventType.AutoArtsChanged).Single().Amount);
            List<ActionSlot> third = Play(battle, 1_000, inputs);
            Assert.True(third.Count >= 3);
            Assert.All(third, slot => Assert.Equal(ActionSlot.SuperArts, slot));

            // A number that means nothing changes nothing.
            foreach (int wrong in new[] { -1, 3 })
            {
                battle.Step(new[] { new BattleInput(battle.State.Tick + 1, 0, 0, InputAction.SetAutoArts, wrong) });
                Assert.Equal((int)ActionRefusal.BadValue, battle.Events.All(BattleEventType.InputRejected).Single().Kind);
                Assert.Equal(AutoArts.SuperArts, battle.State.Units[0].Auto.Arts);
            }
        }

        [Fact]
        public void BossOnlyWaitsForTheWaveOfTheBoss()
        {
            UnitConfig unit = Kit.Unit with { Actions = new[] { Kit.Action(ActionSlot.Basic), Kit.Action(ActionSlot.Skill) } };
            UnitConfig minion = Kit.Unit with { MaxHealth = 300 };
            BattleSetup setup = Kit.Setup(new[] { unit }) with { Waves = new[] { Kit.Wave(minion), Kit.Wave(minion), Kit.Wave(minion, Kit.Boss) } };
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes(auto: new AutoModule()));
            var skills = new List<(int Wave, int Target)>();
            for (int i = 0; i < 300; i++)
            {
                int wave = battle.State.Wave;
                battle.Step();
                foreach (BattleEvent e in battle.Events.All(BattleEventType.ActionStarted))
                    if (e.Kind == (int)ActionSlot.Skill) skills.Add((wave, e.Target));
            }

            Assert.Equal(2, battle.State.Wave);
            Assert.True(skills.Count > 5);
            Assert.All(skills, skill => Assert.Equal((2, 4), skill));
        }

        [Fact]
        public void TheFirstHashStandsForTheSettings()
        {
            AutoRule rule = Rule(AutoCondition.EnemiesAtLeast, 1, ActionSlot.Skill);
            AutoSetup[] setups =
            {
                new AutoSetup(),
                new AutoSetup { Modes = AutoBench.AllOff },
                new AutoSetup { Arts = AutoArts.Arts },
                new AutoSetup { Rules = new[] { rule } },
                new AutoSetup { Rules = new[] { rule, rule } },
                new AutoSetup { Rules = new[] { rule with { Value = 2 } } },
                new AutoSetup { Rules = new[] { rule with { Action = ActionSlot.Arts } } },
                new AutoSetup { Rules = new[] { rule with { Condition = AutoCondition.WaveIs } } },
                new AutoSetup { Rules = new[] { rule, rule with { Value = 2 } } },
                new AutoSetup { Rules = new[] { rule with { Value = 2 }, rule } },
            };
            ulong[] hashes = setups.Select(setup => Fight(setup, arts: AllArts).StateHash()).ToArray();
            Assert.Equal(hashes.Length, hashes.Distinct().Count());
            Assert.Equal(hashes, setups.Select(setup => Fight(setup, arts: AllArts).StateHash()));
        }
    }
}
