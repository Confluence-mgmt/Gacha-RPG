using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class AutoTests
    {
        private static AutoRule Rule(AutoCondition condition, long value, ActionSlot action) => AutoBench.Rule(condition, value, action);

        private static readonly EffectConfig StandUp = new EffectConfig { Id = 1, Kind = EffectKind.Revive, Target = EffectTarget.AllAllies, RateBp = 3_000 };

        /// <summary>One that can only bring somebody back waits until there is somebody, whatever slot it is in and whoever it is for.</summary>
        [Theory]
        [InlineData(AutoSlot.Arts, ActionSlot.TrueArts, EffectTarget.AllAllies)]
        [InlineData(AutoSlot.Arts, ActionSlot.TrueArts, EffectTarget.OtherAllies)]
        [InlineData(AutoSlot.Skill, ActionSlot.Skill, EffectTarget.AllAllies)]
        [InlineData(AutoSlot.Equip2, ActionSlot.Equip2, EffectTarget.LowestHealthAlly)]
        public void NoReviveForNobody(AutoSlot slot, ActionSlot action, EffectTarget target)
        {
            ActionConfig revive = Kit.Action(action) with { OnlyRevives = true, Hits = Array.Empty<HitConfig>(), Effects = new[] { StandUp with { Target = target }, new EffectConfig { Id = 2, Kind = EffectKind.SpendHealth, Target = EffectTarget.Self, RateBp = 100 } } };
            foreach (bool byRule in new[] { false, true })
            {
                var auto = new AutoSetup { Modes = AutoBench.Only(slot, AutoMode.On), Rules = byRule ? new[] { Rule(AutoCondition.EnemiesAtLeast, 1, action) } : Array.Empty<AutoRule>() };
                var bench = new AutoBench(auto, With(revive), new[] { Kit.Boss });
                Assert.Null(bench.Next());
                bench.Ally.Health = 0;
                Assert.Equal(action, bench.Next()?.Slot);
                // Another fallen one that the effect is not for does not count.
                bench = new AutoBench(auto, With(revive with { Effects = new[] { StandUp with { Target = target, OnlyRace = (Race)(((int)Kit.Unit.Race + 1) % 5) } } }), new[] { Kit.Boss });
                bench.Ally.Health = 0;
                Assert.Null(bench.Next());
            }
        }

        /// <summary>One that does something besides is used, and one that waits holds no other slot back.</summary>
        [Fact]
        public void AReviveThatDoesMoreIsUsed()
        {
            ActionConfig waits = Kit.Action(ActionSlot.TrueArts) with { OnlyRevives = true, Effects = new[] { StandUp } };
            ActionSlot? Acts(AutoMode[] modes, ActionConfig action) => new AutoBench(new AutoSetup { Modes = modes }, With(action), new[] { Kit.Boss }).Next()?.Slot;
            Assert.Equal(ActionSlot.TrueArts, Acts(AutoBench.AllOn, waits with { OnlyRevives = false }));
            Assert.Null(Acts(AutoBench.Only(AutoSlot.Arts, AutoMode.On), waits));
            Assert.Equal(ActionSlot.Skill, Acts(AutoBench.AllOn, waits));
        }

        private static UnitConfig With(ActionConfig action) =>
            AutoBench.Fighter with { Actions = AutoBench.Fighter.Actions.Select(one => one.Slot == action.Slot ? action : one).ToArray() };

        private static readonly EffectConfig Light = new EffectConfig { Id = 5, Kind = EffectKind.Stance, Target = EffectTarget.Self, DurationTicks = 100 };

        /// <summary>
        /// First the state, whatever Arts it saves for, because the kit lives from it. Once it burns, the chosen ones again. And never twice:
        /// one that does nothing but light it waits until it is out, in every slot, by a rule too.
        /// </summary>
        [Fact]
        public void LightsOnce()
        {
            ActionConfig ignite = Kit.Action(ActionSlot.TrueArts) with { Hits = Array.Empty<HitConfig>(), Effects = new[] { Light } };
            foreach (AutoArts chosen in Enum.GetValues<AutoArts>())
            {
                var bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn, Arts = chosen }, With(ignite), new[] { Kit.Boss });
                Assert.Equal(ActionSlot.TrueArts, bench.Next()?.Slot);
                // It saves for it, and does what is free meanwhile.
                bench.Actions.Answer = (_, slot) => slot == ActionSlot.TrueArts ? ActionRefusal.NotEnoughGauge : ActionRefusal.None;
                Assert.Equal(ActionSlot.Skill, bench.Next()?.Slot);
                bench.Actions.Answer = null;
                bench.Unit.Stance.Stage = 1;
                Assert.Equal(chosen switch { AutoArts.Arts => ActionSlot.Arts, AutoArts.TrueArts => ActionSlot.Skill, _ => ActionSlot.SuperArts }, bench.Next()?.Slot);
                bench.Unit.Stance.Stage = 0;
                Assert.Equal(ActionSlot.TrueArts, bench.Next()?.Slot);
            }

            // With another action in its place it goes on with that one, and one that also does damage is used as always.
            UnitConfig two = With(ignite);
            foreach (UnitConfig hero in new[] { two with { Actions = two.Actions.Append(Kit.Action(ActionSlot.TrueArts, 99) with { InStance = true }).ToArray() }, With(Kit.Action(ActionSlot.TrueArts) with { Effects = new[] { Light } }) })
            {
                var bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn, Arts = AutoArts.TrueArts }, hero, new[] { Kit.Boss });
                bench.Unit.Stance.Stage = 1;
                Assert.Equal(ActionSlot.TrueArts, bench.Next()?.Slot);
            }

            // By a rule, and in another slot. One that lifts waits for a state, and then until the next one.
            foreach (ActionSlot slot in new[] { ActionSlot.Skill, ActionSlot.Arts, ActionSlot.SuperArts })
                foreach (AutoRule[] rules in new[] { Array.Empty<AutoRule>(), new[] { Rule(AutoCondition.EnemiesAtLeast, 1, slot) } })
                    foreach (bool lifts in new[] { false, true })
                    {
                        ActionConfig only = ignite with { Slot = slot, Effects = new[] { Light with { Kind = lifts ? EffectKind.StanceUp : EffectKind.Stance } } };
                        var auto = new AutoSetup { Modes = AutoBench.Only(slot == ActionSlot.Skill ? AutoSlot.Skill : AutoSlot.Arts, AutoMode.On), Arts = AutoArts.Arts + (slot > ActionSlot.Skill ? slot - ActionSlot.Arts : 0), Rules = rules };
                        var bench = new AutoBench(auto, With(only), new[] { Kit.Boss });
                        for (int stage = 0; stage <= 2; stage++)
                        {
                            bench.Unit.Stance.Stage = stage;
                            Assert.Equal(stage == (lifts ? 1 : 0) ? slot : null, bench.Next()?.Slot);
                        }
                    }
        }

        /// <summary>A call that asks for the state finds nobody outside of it, and one that is on its way without the state helps nobody, so the others do not wait for it.</summary>
        [Fact]
        public void ACallThatAsksForTheState()
        {
            ActionConfig Call(int stage) => Kit.Action(ActionSlot.TrueArts) with { OnlyRevives = true, Hits = Array.Empty<HitConfig>(), Effects = new[] { StandUp with { Stage = stage } } };
            var auto = new AutoSetup { Modes = AutoBench.Only(AutoSlot.Arts, AutoMode.On) };
            var bench = new AutoBench(auto, With(Call(1)), new[] { Kit.Boss });
            bench.Ally.Health = 0;
            Assert.Null(bench.Next());
            bench.Unit.Stance.Stage = 1;
            Assert.Equal(ActionSlot.TrueArts, bench.Next()?.Slot);

            foreach (int stage in new[] { 0, 1 })
            {
                BattleSetup setup = Kit.Setup(new[] { With(Call(0)), With(Call(1)), Kit.Unit }, Kit.Boss);
                setup.Players[0] = setup.Players[0] with { Auto = auto };
                var actions = new FakeActions();
                BattleContext now = Kit.Context(Kit.Fakes(auto: new AutoModule(), actions: actions), setup);
                UnitState helper = now.State.Units[1];
                (helper.Action.Phase, helper.Action.Slot, helper.Stance.Stage) = (ActionPhase.Performing, ActionSlot.TrueArts, stage);
                now.State.Units[2].Health = 0;
                now.NextTick();
                now.Modules.Auto.ApplyAutoRules(now);
                Assert.Equal(1 - stage, actions.Started.Count(one => one.Unit == 0));
            }
        }

        /// <summary>A skill that lights it goes before the Arts. What the player has switched off stays off, and a rule of his decides for itself (R38).</summary>
        [Fact]
        public void ThePlayerStillDecides()
        {
            UnitConfig hero = With(Kit.Action(ActionSlot.Skill) with { Effects = new[] { Light } });
            Assert.Equal(ActionSlot.Skill, new AutoBench(new AutoSetup { Modes = AutoBench.AllOn }, hero, new[] { Kit.Boss }).Next()?.Slot);
            Assert.Equal(ActionSlot.TrueArts, new AutoBench(new AutoSetup { Modes = AutoBench.Only(AutoSlot.Arts, AutoMode.On) }, hero, new[] { Kit.Boss }).Next()?.Slot);

            hero = With(Kit.Action(ActionSlot.TrueArts) with { Effects = new[] { Light } });
            Assert.Null(new AutoBench(new AutoSetup { Modes = AutoBench.Only(AutoSlot.Arts, AutoMode.BossOnly) }, hero, new[] { Kit.Unit }).Next());
            var rules = new[] { Rule(AutoCondition.EnemiesAtLeast, 1, ActionSlot.SuperArts) };
            Assert.Equal(ActionSlot.SuperArts, new AutoBench(new AutoSetup { Modes = AutoBench.AllOn, Rules = rules }, hero, new[] { Kit.Boss }).Next()?.Slot);

            // One that can never pay for it does not save for it.
            hero = With(Kit.Action(ActionSlot.TrueArts) with { GaugeCostMilli = 200_000, Effects = new[] { Light } });
            var bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn }, hero, new[] { Kit.Boss });
            bench.Unit.Gauge.MaxMilli = 100_000;
            Assert.Equal(ActionSlot.Arts, bench.Next()?.Slot);
        }

        private static readonly AutoRule Always = Rule(AutoCondition.EnemiesAtLeast, 1, ActionSlot.Skill);

        [Theory]
        [InlineData(AutoSlot.Skill, ActionSlot.Skill)]
        [InlineData(AutoSlot.Arts, ActionSlot.TrueArts)]
        [InlineData(AutoSlot.Equip1, ActionSlot.Equip1)]
        [InlineData(AutoSlot.Equip2, ActionSlot.Equip2)]
        [InlineData(AutoSlot.Equip3, ActionSlot.Equip3)]
        public void Settings(AutoSlot slot, ActionSlot action)
        {
            ActionSlot? Acts(AutoMode mode, UnitConfig enemy) =>
                new AutoBench(new AutoSetup { Modes = AutoBench.Only(slot, mode) }, enemy).Next()?.Slot;

            Assert.Equal(action, Acts(AutoMode.On, Kit.Unit));
            Assert.Equal(action, Acts(AutoMode.On, Kit.Boss));
            Assert.Null(Acts(AutoMode.BossOnly, Kit.Unit));
            Assert.Equal(action, Acts(AutoMode.BossOnly, Kit.Boss));
            Assert.Null(Acts(AutoMode.Off, Kit.Unit));
            Assert.Null(Acts(AutoMode.Off, Kit.Boss));

            // For rules On and Boss only are the same, also without a boss (ruling R38). Off stops them.
            ActionSlot? ByRule(AutoMode mode, UnitConfig enemy) => new AutoBench(
                new AutoSetup { Modes = AutoBench.Only(slot, mode), Rules = new[] { Always with { Action = action } } }, enemy).Next()?.Slot;
            Assert.Equal(action, ByRule(AutoMode.On, Kit.Unit));
            Assert.Equal(action, ByRule(AutoMode.BossOnly, Kit.Unit));
            Assert.Equal(action, ByRule(AutoMode.BossOnly, Kit.Boss));
            Assert.Null(ByRule(AutoMode.Off, Kit.Boss));
        }

        [Fact]
        public void NewUnitsStartOnBossOnly()
        {
            var bench = new AutoBench(new AutoSetup { Modes = new[] { AutoMode.On } }, Kit.Boss);
            Assert.Equal(AutoMode.On, bench.Unit.Auto[AutoSlot.Skill]);
            for (AutoSlot slot = AutoSlot.Arts; slot <= AutoSlot.Equip3; slot++) Assert.Equal(AutoMode.BossOnly, bench.Unit.Auto[slot]);
            Assert.Null(new AutoBench(new AutoSetup(), Kit.Unit).Next());
            Assert.NotNull(new AutoBench(new AutoSetup(), Kit.Boss).Next());

            // The start is a number of the config, not of the code.
            BattleConfig off = Kit.Config with { Auto = AutoTestRules.Spec with { NewUnitMode = AutoMode.Off } };
            Assert.Equal(AutoMode.Off, Kit.Context(Kit.Fakes(auto: new AutoModule()), config: off).State.Units[0].Auto[AutoSlot.Arts]);
        }

        [Fact]
        public void BossOnlyWaitsForALivingBossAndAimsAtIt()
        {
            var bench = new AutoBench(new AutoSetup(), Kit.Unit, Kit.Boss);
            Assert.Equal((ActionSlot.TrueArts, (int?)bench.Enemy(1).Index), bench.Next());
            bench.Enemy(1).Health = 0;
            Assert.Null(bench.Next());
        }

        [Fact]
        public void WithoutRulesArtsComeFirst()
        {
            var bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn }, Kit.Unit);
            var refused = new List<ActionSlot>();
            bench.Actions.Answer = (_, slot) => refused.Contains(slot) ? ActionRefusal.NotEnoughGauge : ActionRefusal.None;
            foreach (ActionSlot slot in new[]
                { ActionSlot.TrueArts, ActionSlot.Skill, ActionSlot.Equip1, ActionSlot.Equip2, ActionSlot.Equip3 })
            {
                Assert.Equal(slot, bench.Next()?.Slot);
                refused.Add(slot);
            }

            Assert.Null(bench.Next());
        }

        [Fact]
        public void TopRuleWins()
        {
            AutoRule[] rules =
            {
                Rule(AutoCondition.EnemyBroken, 0, ActionSlot.Arts),
                Rule(AutoCondition.OwnHealthUnder, 5_000, ActionSlot.Equip1),
                Rule(AutoCondition.EnemiesAtLeast, 1, ActionSlot.Skill),
                Rule(AutoCondition.WaveIs, 1, ActionSlot.Equip2),
                Rule(AutoCondition.WaveIs, 1, ActionSlot.Equip3),
            };
            var bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn, Rules = rules }, Kit.Boss);
            Assert.Equal(ActionSlot.Skill, bench.Next()?.Slot);
            bench.Unit.Health = 1;
            Assert.Equal(ActionSlot.Equip1, bench.Next()?.Slot);
            bench.Enemy().Break.IsBroken = true;
            Assert.Equal(ActionSlot.Arts, bench.Next()?.Slot);

            // One that cannot start now leaves the turn to the next.
            bench.Actions.Answer = (_, slot) => slot == ActionSlot.Arts ? ActionRefusal.NotEnoughGauge : ActionRefusal.None;
            Assert.Equal(ActionSlot.Equip1, bench.Next()?.Slot);

            AutoSetup six = new AutoSetup { Rules = rules.Append(Always).ToArray() };
            Assert.Equal(AutoProblem.TooManyRules, AutoCheck.Find(AutoTestRules.Spec, six));
            Assert.Throws<ArgumentException>(() => new AutoBench(six, Kit.Boss));
            Assert.Equal(AutoProblem.None, AutoCheck.Find(AutoTestRules.Spec with { MaxRulesPerUnit = 6 }, six));
        }

        [Fact]
        public void ASlotWithARuleWaitsForItsRule()
        {
            // A rule for TrueArts while an enemy is Broken must not be undone by the cheaper Arts taking the gauge.
            AutoRule rule = Rule(AutoCondition.EnemyBroken, 0, ActionSlot.TrueArts);
            var bench = new AutoBench(new AutoSetup { Modes = AutoBench.Only(AutoSlot.Arts, AutoMode.On), Rules = new[] { rule } }, Kit.Boss);
            Assert.Null(bench.Next());
            bench.Enemy().Break.IsBroken = true;
            Assert.Equal(ActionSlot.TrueArts, bench.Next()?.Slot);

            // Slots without a rule go on as before.
            bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn, Rules = new[] { rule } }, Kit.Boss);
            Assert.Equal(ActionSlot.Skill, bench.Next()?.Slot);

            // A rule for an action the unit does not have holds nothing back.
            UnitConfig simple = Kit.Unit with { Actions = new[] { Kit.Action(ActionSlot.Arts) } };
            BattleSetup setup = Kit.Setup(new[] { simple }, Kit.Boss);
            setup.Players[0] = setup.Players[0] with { Auto = new AutoSetup { Rules = new[] { rule } } };
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes(auto: new AutoModule()));
            battle.Step();
            Assert.Equal((int)ActionSlot.Arts, Started(battle).Single().Kind);
        }

        [Fact]
        public void WrongSettingsAreRefused()
        {
            AutoProblem Find(AutoSetup setup) => AutoCheck.Find(AutoTestRules.Spec, setup);
            AutoProblem FindRule(AutoRule rule) => Find(new AutoSetup { Rules = new[] { rule } });
            Assert.Equal(AutoProblem.None, FindRule(Always));
            Assert.Equal(AutoProblem.BadAction, FindRule(Always with { Action = ActionSlot.Basic }));
            Assert.Equal(AutoProblem.BadAction, FindRule(Always with { Action = ActionSlot.BossAttack }));
            Assert.Equal(AutoProblem.BadCondition, FindRule(Always with { Condition = (AutoCondition)9 }));
            Assert.Equal(AutoProblem.BadCondition, FindRule(Always with { Condition = (AutoCondition)(-1) }));
            Assert.Equal(AutoProblem.BadMode, Find(new AutoSetup { Modes = new[] { (AutoMode)3 } }));
            Assert.Equal(AutoProblem.BadMode, Find(new AutoSetup { Modes = new[] { (AutoMode)(-1) } }));
            Assert.Equal(AutoProblem.BadArts, Find(new AutoSetup { Arts = (AutoArts)3 }));
            Assert.Equal(AutoProblem.BadArts, Find(new AutoSetup { Arts = (AutoArts)(-1) }));
            Assert.Equal(AutoProblem.TooManyModes, Find(new AutoSetup { Modes = new AutoMode[6] }));
        }

        [Fact]
        public void MissingPartsAreRefused()
        {
            Assert.Equal(AutoProblem.NoSettings, AutoCheck.Find(AutoTestRules.Spec, null));
            Assert.Equal(AutoProblem.NoRules, AutoCheck.Find(AutoTestRules.Spec, new AutoSetup { Rules = null! }));
            Assert.Equal(AutoProblem.NoModes, AutoCheck.Find(AutoTestRules.Spec, new AutoSetup { Modes = null! }));
            Assert.Equal(AutoProblem.EmptyRule, AutoCheck.Find(AutoTestRules.Spec, new AutoSetup { Rules = new[] { Always, null! } }));
        }

        [Theory]
        [InlineData(AutoCondition.EnemyBroken, 0, long.MaxValue)]
        [InlineData(AutoCondition.BossOrbsAtLeast, 0, long.MaxValue)]
        [InlineData(AutoCondition.OwnHealthUnder, 0, 10_000)]
        [InlineData(AutoCondition.AnyAllyHealthUnder, 0, 10_000)]
        [InlineData(AutoCondition.OwnGaugeAtLeast, 0, long.MaxValue)]
        [InlineData(AutoCondition.WaveIs, 1, long.MaxValue)]
        [InlineData(AutoCondition.EnemiesAtLeast, 0, long.MaxValue)]
        [InlineData(AutoCondition.OwnHealthAtLeast, 0, 10_000)]
        public void ValuesHaveARange(AutoCondition condition, long least, long most)
        {
            AutoProblem Find(long value) =>
                AutoCheck.Find(AutoTestRules.Spec, new AutoSetup { Rules = new[] { Rule(condition, value, ActionSlot.Skill) } });
            Assert.Equal(AutoProblem.None, Find(least));
            Assert.Equal(AutoProblem.None, Find(most));
            Assert.Equal(AutoProblem.BadValue, Find(least - 1));
            Assert.Equal(AutoProblem.BadValue, Find(long.MinValue));
            if (most < long.MaxValue)
            {
                Assert.Equal(AutoProblem.BadValue, Find(most + 1));
                Assert.Equal(AutoProblem.BadValue, Find(long.MaxValue));
            }
        }

        /// <summary>T-129: "own health at least", and "an enemy has this status, at this level or above". The action goes to that enemy.</summary>
        [Fact]
        public void NewConditions()
        {
            AutoBench Bench(AutoRule rule)
            {
                var bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn, Rules = new[] { rule } }, Kit.Unit, Kit.Boss, Kit.Unit);
                bench.Actions.Answer = (_, slot) => slot == ActionSlot.Skill ? ActionRefusal.None : ActionRefusal.OnCooldown;
                return bench;
            }

            AutoBench healthy = Bench(Rule(AutoCondition.OwnHealthAtLeast, 8_000, ActionSlot.Skill));
            healthy.Ally.Health = 1;
            foreach ((long health, bool acts) in new[] { (1_000L, true), (800, true), (799, false) })
            {
                healthy.Unit.Health = health;
                Assert.Equal(acts, healthy.Next() != null);
            }

            void Wound(AutoBench bench, UnitState unit, StatusKind kind, int level)
            {
                unit.Status.Set(kind, true);
                unit.Status.Running.Clear();
                unit.Status.Running.Add(new RunningEffect { Effect = new EffectConfig { Kind = EffectKind.Ailment, StatusKind = kind }, Until = SimInfo.Forever, Level = level });
            }

            AutoBench wounds = Bench(Rule(AutoCondition.EnemyHasStatus, AutoRule.StatusValue(StatusKind.Bleed, 3), ActionSlot.Skill));
            Assert.Null(wounds.Next());
            Wound(wounds, wounds.Enemy(1), StatusKind.Bleed, 2);
            Assert.Null(wounds.Next());
            Wound(wounds, wounds.Ally, StatusKind.Bleed, 3);
            Assert.Null(wounds.Next());
            Wound(wounds, wounds.Enemy(), StatusKind.Burn, 3);
            Assert.Null(wounds.Next());
            Wound(wounds, wounds.Enemy(1), StatusKind.Bleed, 3);
            Assert.Equal((ActionSlot.Skill, (int?)wounds.Enemy(1).Index), wounds.Next());
            wounds.Enemy(1).Health = 0;
            Assert.Null(wounds.Next());

            // The number is one a player's app may have stored: it never changes.
            Assert.Equal(902, AutoRule.StatusValue(StatusKind.Bleed, 2));
            AutoProblem Find(long value) => AutoCheck.Find(AutoTestRules.Spec, new AutoSetup { Rules = new[] { Rule(AutoCondition.EnemyHasStatus, value, ActionSlot.Skill) } });
            Assert.All(new long[] { 1, 99, 101, 901, 999 }, value => Assert.Equal(AutoProblem.None, Find(value)));
            Assert.All(new long[] { 0, -1, 100, 900, 1_000, 1_001, long.MinValue, long.MaxValue }, value => Assert.Equal(AutoProblem.BadValue, Find(value)));
        }

        [Theory]
        [MemberData(nameof(Conditions))]
        public void EachCondition(AutoCondition condition, long value, string almost, string holds)
        {
            var bench = new AutoBench(
                new AutoSetup { Modes = AutoBench.AllOn, Rules = new[] { Rule(condition, value, ActionSlot.Skill) } }, Kit.Unit, Kit.Boss);
            // Only the rule can speak: everything else is refused.
            bench.Actions.Answer = (_, slot) => slot == ActionSlot.Skill ? ActionRefusal.None : ActionRefusal.OnCooldown;
            Change(bench, almost);
            Assert.Null(bench.Next());
            Change(bench, holds);
            Assert.Equal(ActionSlot.Skill, bench.Next()?.Slot);
        }

        public static TheoryData<AutoCondition, long, string, string> Conditions => new()
        {
            { AutoCondition.EnemyBroken, 0, "", "enemy broken" },
            { AutoCondition.EnemyBroken, 0, "broken enemy down", "boss broken" },
            { AutoCondition.BossOrbsAtLeast, 3, "orbs 2", "orbs 3" },
            { AutoCondition.BossOrbsAtLeast, 3, "minion-orbs 3", "orbs 5" },
            { AutoCondition.OwnHealthUnder, 5_000, "own 500", "own 499" },
            { AutoCondition.OwnHealthUnder, 5_000, "ally 1", "own 499" },
            { AutoCondition.AnyAllyHealthUnder, 5_000, "ally 500", "ally 499" },
            { AutoCondition.AnyAllyHealthUnder, 5_000, "ally 0", "own 499" },
            { AutoCondition.OwnGaugeAtLeast, 100_000, "gauge 99999", "gauge 100000" },
            { AutoCondition.WaveIs, 2, "wave 1", "wave 2" },
            { AutoCondition.WaveIs, 2, "wave 3", "wave 2" },
            { AutoCondition.EnemiesAtLeast, 2, "enemy down", "enemy back" },
        };

        private static void Change(AutoBench bench, string what)
        {
            string[] words = what.Split(' ');
            int number = int.TryParse(words[^1], out int parsed) ? parsed : 0;
            switch (words[0], words[^1])
            {
                case ("enemy", "broken"): bench.Enemy().Break.IsBroken = true; break;
                case ("boss", "broken"): bench.Enemy(1).Break.IsBroken = true; break;
                case ("broken", _): (bench.Enemy().Break.IsBroken, bench.Enemy().Health) = (true, 0); break;
                case ("enemy", "down"): bench.Enemy().Health = 0; break;
                case ("enemy", "back"): bench.Enemy().Health = 1; break;
                case ("minion-orbs", _): bench.Enemy().Break.Orbs = number; break;
                case ("orbs", _): bench.Enemy(1).Break.Orbs = number; break;
                case ("own", _): bench.Unit.Health = number; break;
                case ("ally", _): bench.Ally.Health = number; break;
                case ("gauge", _): bench.Unit.Gauge.Milli = number; break;
                case ("wave", _): bench.Ctx.State.Wave = number - 1; break;
                default: Assert.Equal("", what); break;
            }
        }

        [Fact]
        public void TheActionGoesToTheEnemyOfTheCondition()
        {
            AutoRule broken = Rule(AutoCondition.EnemyBroken, 0, ActionSlot.Skill);
            var bench = new AutoBench(new AutoSetup { Modes = AutoBench.Only(AutoSlot.Skill, AutoMode.On), Rules = new[] { broken } }, Kit.Boss, Kit.Unit);
            bench.Enemy(1).Break.IsBroken = true;
            Assert.Equal((ActionSlot.Skill, (int?)bench.Enemy(1).Index), bench.Next());

            AutoRule orbs = Rule(AutoCondition.BossOrbsAtLeast, 3, ActionSlot.Skill);
            bench = new AutoBench(new AutoSetup { Modes = AutoBench.Only(AutoSlot.Skill, AutoMode.On), Rules = new[] { orbs } }, Kit.Boss, Kit.Boss);
            bench.Enemy(1).Break.Orbs = 3;
            Assert.Equal((ActionSlot.Skill, (int?)bench.Enemy(1).Index), bench.Next());

            // Nobody in particular: the boss, not the nearest.
            bench = new AutoBench(new AutoSetup { Modes = AutoBench.Only(AutoSlot.Skill, AutoMode.On), Rules = new[] { Always } }, Kit.Unit, Kit.Boss);
            Assert.Equal((ActionSlot.Skill, (int?)bench.Enemy(1).Index), bench.Next());

            // Nobody in particular, and no boss: the sim picks, as for a tap without a target.
            bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn }, Kit.Unit);
            Assert.Null(bench.Next()!.Value.Target);
        }

        [Fact]
        public void StunnedOrFallenUnitsDoNothing()
        {
            var bench = new AutoBench(new AutoSetup { Modes = AutoBench.AllOn, Rules = new[] { Always } }, Kit.Boss);
            bench.Unit.Status.Set(StatusKind.Freeze, true);
            Assert.Null(bench.Next());
            bench.Unit.Status.Set(StatusKind.Freeze, false);
            Assert.NotNull(bench.Next());
            bench.Unit.Health = 0;
            Assert.Null(bench.Next());
        }

        [Fact]
        public void ReplayIsEqual()
        {
            var autoActions = new int[ActionState.Slots];
            for (int number = 0; number < 400; number++)
            {
                // One half with the rough modules, where much happens, the other with the real ones, where Arts can be paid.
                bool real = number % 2 == 0;
                var random = new RandomBattle(number, real ? 900 : 300);
                BattleSetup setup = WithAuto(random.Setup, number);
                var log = new List<BattleInput>(random.Inputs);
                for (int i = 0; i < 4; i++) log.Add(BattleInput.SetAutoArts(50 + (i * 60), 0, (number + i) % 4, (AutoArts)((number + i) % 3)));
                (ulong Hash, BattleEvent[] Events)[] first = Play(setup, random.Seed, log, real, slot => autoActions[(int)slot]++);
                // The log alone, with new modules, gives every tick again: hash and events.
                (ulong Hash, BattleEvent[] Events)[] again = Play(WithAuto(new RandomBattle(number, random.Ticks).Setup, number), random.Seed, log, real);
                Assert.Equal(first.Select(tick => tick.Hash), again.Select(tick => tick.Hash));
                Assert.Equal(first.SelectMany(tick => tick.Events), again.SelectMany(tick => tick.Events));
            }

            Assert.True(autoActions.Sum() > 1_000 && autoActions[(int)ActionSlot.Arts] > 50, $"auto play did only {string.Join(' ', autoActions)}");
        }

        // Auto play has no powers of its own: whoever taps the same at the same ticks gets the same fight.
        [Fact]
        public void AutoActsLikeATap()
        {
            BattleSetup With(AutoMode mode)
            {
                BattleSetup setup = Kit.Setup(new[] { AutoBench.Fighter with { Actions = new[] { Kit.Action(ActionSlot.Skill) with { CooldownTicks = 40 } } } }, Kit.Boss);
                setup.Players[0] = setup.Players[0] with { Auto = new AutoSetup { Modes = AutoBench.Modes(mode) } };
                return setup;
            }

            Battle auto = Battle.Create(Kit.Config, With(AutoMode.On), 1, Kit.Fakes(auto: new AutoModule()));
            Battle taps = Battle.Create(Kit.Config, With(AutoMode.Off), 1, Kit.Fakes(auto: new AutoModule()));
            int started = 0;
            for (int tick = 1; tick <= 200; tick++)
            {
                auto.Step();
                int now = Started(auto).Length;
                started += now;
                if (now > 0) taps.Step(new[] { new BattleInput(tick, 0, 0, InputAction.Skill, 0) });
                else taps.Step();
                Assert.Equal(auto.Events.All(), taps.Events.All());
            }

            Assert.Equal(5, started);
        }

        [Fact]
        public void SwitchLive()
        {
            UnitConfig unit = Kit.Unit with { Actions = new[] { Kit.Action(ActionSlot.Skill) with { CooldownTicks = 20 } } };
            BattleSetup setup = Kit.Setup(new[] { unit }, Kit.Unit with { MaxHealth = 1_000_000 });
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes(auto: new AutoModule()));
            List<int> ticks = new();
            for (int tick = 1; tick <= 200; tick++)
            {
                AutoMode? mode = tick switch { 51 => AutoMode.On, 101 => AutoMode.Off, 151 => AutoMode.BossOnly, _ => null };
                if (mode == null) battle.Step();
                else battle.Step(new[] { BattleInput.SetAuto(tick, 0, 0, AutoSlot.Skill, mode.Value) });
                if (mode != null) Assert.Equal(mode, battle.State.Units[0].Auto[AutoSlot.Skill]);
                if (Started(battle).Length > 0) ticks.Add(tick);
            }

            // On from the very tick of the input, and silent again after Off.
            Assert.Equal(new[] { 51, 71, 91 }, ticks);
        }

        [Fact]
        public void ATapOfTheSameTickIsStronger()
        {
            UnitConfig unit = Kit.Unit with { Actions = new[] { Kit.Action(ActionSlot.Skill), Kit.Action(ActionSlot.Equip1) } };
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { unit }, Kit.Boss), 1, Kit.Fakes(auto: new AutoModule()));
            battle.Step(new[] { new BattleInput(1, 0, 0, InputAction.Equip1) });
            Assert.Equal((int)ActionSlot.Equip1, Started(battle).Single().Kind);
        }

        /// <summary>The chosen Arts and all lower ones are missing: the next higher ones, saved for as if they were the choice.</summary>
        [Theory]
        [InlineData(AutoArts.Arts, new[] { ActionSlot.TrueArts, ActionSlot.SuperArts }, ActionSlot.TrueArts)]
        [InlineData(AutoArts.Arts, new[] { ActionSlot.SuperArts }, ActionSlot.SuperArts)]
        [InlineData(AutoArts.TrueArts, new[] { ActionSlot.SuperArts }, ActionSlot.SuperArts)]
        [InlineData(AutoArts.TrueArts, new[] { ActionSlot.Arts, ActionSlot.SuperArts }, ActionSlot.Arts)]
        public void NothingLower(AutoArts choice, ActionSlot[] has, ActionSlot expected)
        {
            UnitConfig unit = Kit.Unit with
            {
                Tier = UnitTier.Ascended,
                Actions = has.Select(slot => Kit.Action(slot) with { GaugeCostMilli = 100_000 * (1 + slot - ActionSlot.Arts) }).ToArray(),
            };
            BattleSetup setup = Kit.Setup(new[] { unit }, Kit.Boss with { MaxHealth = 1_000_000_000 });
            setup.Players[0] = setup.Players[0] with { Auto = new AutoSetup { Arts = choice } };
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes(gauge: new GaugeModule(), auto: new AutoModule()));
            var started = new List<ActionSlot>();
            for (int i = 0; i < 1_000; i++)
            {
                UnitState state = battle.State.Units[0];
                state.Gauge.Milli = Math.Min(state.Gauge.MaxMilli, state.Gauge.Milli + 1_000);
                battle.Step();
                started.AddRange(Started(battle).Where(e => e.Source == 0).Select(e => (ActionSlot)e.Kind));
            }

            Assert.True(started.Count >= 3);
            Assert.All(started, slot => Assert.Equal(expected, slot));
        }

        private static BattleEvent[] Started(Battle battle) =>
            battle.Events.All(BattleEventType.ActionStarted).Where(e => e.Source == 0 && e.Kind != (int)ActionSlot.Basic).ToArray();

        // The busy modules with the real auto play: gauge, breaks and stuns come and go by themselves.
        private static (ulong Hash, BattleEvent[] Events)[] Play(BattleSetup setup, ulong seed, List<BattleInput> log, bool real, Action<ActionSlot>? onAutoAction = null)
        {
            BattleModules busy = BusyModules.Create();
            BattleModules modules = real ? new BattleModules() : new BattleModules
            {
                Movement = busy.Movement,
                Damage = busy.Damage,
                Gauge = busy.Gauge,
                Break = busy.Break,
                Status = busy.Status,
                Auto = new AutoModule(),
            };
            Battle battle = Battle.Create(Kit.Config, setup, seed, modules,
                new BattleSteps(modules) { Auto = new CountedAuto(modules.Auto, onAutoAction) });
            int ticks = real ? 900 : 300;
            return Enumerable.Range(1, ticks).Select(tick =>
            {
                battle.Step(log.Where(input => input.Tick == tick).ToArray());
                return (battle.StateHash(), battle.Events.All());
            }).ToArray();
        }

        /// <summary>Tells of every action that began in step 2.</summary>
        private sealed class CountedAuto : IAutoStep
        {
            private readonly IAutoStep _auto;
            private readonly Action<ActionSlot>? _onAction;

            public CountedAuto(IAutoStep auto, Action<ActionSlot>? onAction)
            {
                _auto = auto;
                _onAction = onAction;
            }

            public void ApplyAutoRules(BattleContext ctx)
            {
                int before = ctx.State.LastActionSerial;
                _auto.ApplyAutoRules(ctx);
                foreach (UnitState unit in ctx.State.Units)
                    if (unit.Action.Serial > before) _onAction?.Invoke(unit.Action.Slot);
            }
        }

        private static BattleSetup WithAuto(BattleSetup setup, int number)
        {
            var random = new Random(number);
            return setup with
            {
                Players = setup.Players.Select(player => player with
                {
                    Auto = new AutoSetup
                    {
                        Modes = Enumerable.Range(0, AutoState.Slots).Select(_ => (AutoMode)random.Next(3)).ToArray(),
                        Arts = random.Next(4) is var arts && arts == 3 ? null : (AutoArts)arts,
                        Rules = Enumerable.Range(0, random.Next(6)).Select(_ => RandomRule(random)).ToArray(),
                    },
                }).ToArray(),
            };
        }

        private static AutoRule RandomRule(Random random)
        {
            var condition = (AutoCondition)random.Next(7);
            long value = condition switch
            {
                AutoCondition.OwnHealthUnder or AutoCondition.AnyAllyHealthUnder => random.Next(1, 10_000),
                AutoCondition.OwnGaugeAtLeast => random.Next(1, 300_000),
                _ => random.Next(1, 4),
            };
            return Rule(condition, value, (ActionSlot)random.Next((int)ActionSlot.Skill, (int)ActionSlot.Equip3 + 1));
        }
    }
}
