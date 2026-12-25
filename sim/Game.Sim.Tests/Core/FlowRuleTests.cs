using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>One small test for each rule of the flow.</summary>
    public class FlowRuleTests
    {
        private static readonly EffectConfig Buff = new EffectConfig
        {
            Id = 5,
            Kind = EffectKind.StatBuff,
            Target = EffectTarget.Self,
            DurationTicks = SimInfo.Forever,
        };

        private static readonly ActionConfig Skill = Kit.Action(ActionSlot.Skill);
        private static readonly ActionConfig Basic = Kit.Action(ActionSlot.Basic);
        private static readonly ActionConfig Item = Kit.Action(ActionSlot.Equip1);

        // ---- Starting an action

        [Theory]
        [InlineData(StatusKind.Seal, ActionRefusal.Sealed, ActionRefusal.None)]
        [InlineData(StatusKind.Curse, ActionRefusal.None, ActionRefusal.Cursed)]
        [InlineData(StatusKind.Poison, ActionRefusal.None, ActionRefusal.None)]
        [InlineData(StatusKind.Faint, ActionRefusal.CannotAct, ActionRefusal.CannotAct)]
        public void SealStopsSkillsAndCurseStopsItems(StatusKind status, ActionRefusal skill, ActionRefusal item)
        {
            BattleContext ctx = Kit.Context(setup: Kit.Setup(new[] { With(Skill, Item) }, Kit.Boss));
            ctx.State.Units[0].Status.Set(status, true);
            Assert.Equal(skill, ctx.Modules.Actions.Check(ctx, ctx.State.Units[0], ActionSlot.Skill));
            Assert.Equal(item, ctx.Modules.Actions.Check(ctx, ctx.State.Units[0], ActionSlot.Equip1));
        }

        [Fact]
        public void CooldownRunsFromTheTap()
        {
            Battle battle = Fight(With(Skill with { CooldownTicks = 20, DurationTicks = 0 }));
            var ready = new List<int>();
            var refused = new List<int>();
            for (int tick = 1; tick <= 25; tick++)
            {
                if (tick == 21) battle.Step();
                else battle.Step(new[] { Tap(tick) });
                if (battle.Events.All(BattleEventType.InputRejected).Any(e => e.Kind == (int)ActionRefusal.OnCooldown)) refused.Add(tick);
                if (battle.Events.All(BattleEventType.CooldownReady).Length > 0) ready.Add(tick);
            }

            Assert.Equal(Enumerable.Range(2, 19).Concat(Enumerable.Range(23, 3)), refused);
            Assert.Equal(new[] { 21 }, ready);
        }

        [Fact]
        public void ACooldownOfForeverIsOnceOnly()
        {
            Battle battle = Fight(With(Item with { CooldownTicks = SimInfo.Forever, DurationTicks = 0 }));
            battle.Step(new[] { Tap(1, action: InputAction.Equip1) });
            Assert.Single(battle.Events.All(BattleEventType.ActionStarted));
            battle.Step(new[] { Tap(2, action: InputAction.Equip1) });
            Assert.Equal((int)ActionRefusal.OnCooldown, Assert.Single(battle.Events.All(BattleEventType.InputRejected)).Kind);
        }

        [Fact]
        public void SkillCancelsBasicButNotTheOtherWay()
        {
            Battle battle = Fight(With(Basic, Skill));
            battle.Step();
            Assert.Equal((ActionPhase.Performing, ActionSlot.Basic), (battle.State.Units[0].Action.Phase, battle.State.Units[0].Action.Slot));
            battle.Step(new[] { Tap(2) });
            BattleEvent cancelled = Assert.Single(battle.Events.All(BattleEventType.ActionCancelled));
            Assert.Equal((Basic.Id, (int)CancelReason.Replaced), (cancelled.ActionId, cancelled.Kind));
            Assert.Equal(ActionSlot.Skill, battle.State.Units[0].Action.Slot);
            Step(battle, 3);
            Assert.Equal(ActionSlot.Skill, battle.State.Units[0].Action.Slot);
        }

        [Fact]
        public void WaitsUntilInReach()
        {
            var movement = new FakeMovement { Reaches = false };
            Battle battle = Fight(With(Skill), Kit.Fakes(movement: movement));
            battle.Step(new[] { Tap(1) });
            Step(battle, 5);
            Assert.Equal(ActionPhase.Approaching, battle.State.Units[0].Action.Phase);
            Assert.Equal(100_000, battle.State.Units[1].Health);
            movement.Reaches = true;
            battle.Step();
            Assert.Equal((ActionPhase.Performing, 7), (battle.State.Units[0].Action.Phase, battle.State.Units[0].Action.StartTick));
            Assert.Single(battle.Events.All(BattleEventType.Hit));
        }

        // ---- While it runs

        [Fact]
        public void TakesANewTargetWhenTheOldOneFalls()
        {
            ActionConfig twice = Skill with { Hits = new[] { Skill.Hits[0], Skill.Hits[0] with { AtTick = 3 } } };
            UnitConfig weak = Kit.Unit with { MaxHealth = 100 };
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { With(twice) }, weak, Kit.Boss), 1, Kit.Fakes());
            battle.Step(new[] { Tap(1) });
            Assert.False(battle.State.Units[1].Alive);
            Step(battle, 2);
            battle.Step();
            Assert.Equal(2, Assert.Single(battle.Events.All(BattleEventType.Hit)).Target);
        }

        [Fact]
        public void EffectsComeAtTheirTickAndInStepSix()
        {
            var status = new FakeStatus();
            ActionConfig buffing = Skill with { Effects = new[] { Buff }, EffectsAtTick = 4, Hits = System.Array.Empty<HitConfig>() };
            Battle battle = Fight(With(buffing), Kit.Fakes(status: status));
            battle.Step(new[] { Tap(1) });
            Step(battle, 3);
            Assert.Empty(status.Applied);
            battle.Step();
            Assert.Single(status.Applied);
            Step(battle, 10);
            Assert.Single(status.Applied);

            // Step 5 only queues them. So a buff of a later unit cannot touch what an earlier one did in step 5.
            var late = new FakeStatus();
            BattleContext ctx = Kit.Context(Kit.Fakes(status: late), Kit.Setup(new[] { With(buffing with { EffectsAtTick = 0 }) }, Kit.Boss));
            ctx.NextTick();
            Assert.Equal(ActionRefusal.None, ctx.Modules.Actions.TryStart(ctx, ctx.State.Units[0], ActionSlot.Skill));
            new ActionStep().AdvanceActions(ctx);
            Assert.Empty(late.Applied);
            new ResolveStep().ResolveHits(ctx);
            Assert.Single(late.Applied);
        }

        [Fact]
        public void QueuedEffectsKeepTheOrderOfTheUnits()
        {
            var status = new FakeStatus();
            UnitConfig unit = With(Skill with { Effects = new[] { Buff }, Hits = new[] { Skill.Hits[0] with { Effects = new[] { Buff with { Id = 6, Target = EffectTarget.HitTarget } } } } });
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { unit, unit }, Kit.Boss), 1, Kit.Fakes(status: status));
            battle.Step(new[] { Tap(1, 1), Tap(1, 0) });
            Assert.Equal(new[] { (0, 5), (0, 6), (1, 5), (1, 6) }, status.Applied.Select(a => (a.Source, a.Effect.Id)));
        }

        // ---- Effects

        [Fact]
        public void ChanceIsRolledForEachTargetFromTheStatusStream()
        {
            var status = new FakeStatus();
            BattleContext ctx = Kit.Context(Kit.Fakes(status: status));
            UnitState source = ctx.State.Units[0];
            ulong Stream() => StateHasher.Of(ctx.Rng.Status);
            void Give(EffectConfig effect) => ctx.Modules.Effects.Apply(ctx, source, source, effect);

            ulong before = Stream();
            Give(Buff with { Target = EffectTarget.AllAllies });
            Assert.Equal((4, before), (status.Applied.Count, Stream())); // certain: no roll

            Give(Buff with { Kind = EffectKind.Ailment, Target = EffectTarget.AllAllies, ChanceBp = 1 });
            Assert.Equal((8, before), (status.Applied.Count, Stream())); // the status module rolls these itself

            status.Applied.Clear();
            Pcg32 expected = ctx.Rng.Status;
            var landed = new List<int>();
            for (int round = 0; round < 50; round++)
            {
                for (int unit = 0; unit < 4; unit++)
                    if (expected.Chance(5_000)) landed.Add(unit);
                Give(Buff with { Target = EffectTarget.AllAllies, ChanceBp = 5_000 });
            }

            Assert.Equal(landed, status.Applied.Select(applied => applied.Target));
            Assert.Equal(StateHasher.Of(expected), Stream());

            status.Applied.Clear();
            Give(Buff with { Target = EffectTarget.AllAllies, ChanceBp = 0 });
            Assert.Empty(status.Applied);
        }

        [Fact]
        public void LowestHealthIsRightForBossSizedNumbers()
        {
            var status = new FakeStatus();
            BattleContext ctx = Kit.Context(Kit.Fakes(status: status));
            for (int i = 0; i < 4; i++) (ctx.State.Units[i].MaxHealth, ctx.State.Units[i].Health) = (3_000_000_000 - i, 2_000_000_000 + i);
            ctx.State.Units[2].Health = 1_999_999_990;
            ctx.Modules.Effects.Apply(ctx, ctx.State.Units[0], ctx.State.Units[0], Buff with { Target = EffectTarget.LowestHealthAlly });
            Assert.Equal(2, Assert.Single(status.Applied).Target);
        }

        [Fact]
        public void CuttingTheCooldownOfAReadySkillSaysNothing()
        {
            BattleContext ctx = Kit.Context(setup: Kit.Setup(new[] { With(Skill with { CooldownTicks = 100 }) }, Kit.Boss));
            UnitState unit = ctx.State.Units[0];
            var cut = new EffectConfig { Kind = EffectKind.CooldownCut, Target = EffectTarget.Self, Amount = 30 };
            for (int i = 0; i < 10; i++) ctx.NextTick();
            unit.Action.SetReadyAt(ActionSlot.Skill, 4);
            ctx.Modules.Effects.Apply(ctx, unit, unit, cut);
            new TimerStep().AdvanceTimers(ctx);
            Assert.Empty(ctx.Events.All(BattleEventType.CooldownReady));

            unit.Action.SetReadyAt(ActionSlot.Skill, 25);
            ctx.Modules.Effects.Apply(ctx, unit, unit, cut);
            new TimerStep().AdvanceTimers(ctx);
            Assert.Single(ctx.Events.All(BattleEventType.CooldownReady));
            Assert.Equal(10, unit.Action.ReadyAt(ActionSlot.Skill));
        }

        // ---- Passives, waves, end

        [Fact]
        public void PassivesStartOnceAndAreNotGivenAgain()
        {
            var status = new FakeStatus();
            UnitConfig player = Kit.Unit with { Passives = new[] { Buff } };
            UnitConfig enemy = Kit.Unit with { Passives = new[] { Buff with { Id = 8 } } };
            BattleSetup setup = Kit.Setup(new[] { player, player }) with { Waves = new[] { Kit.Wave(enemy), Kit.Wave(enemy) } };
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes(status: status));
            Assert.Equal(new[] { (0, 5), (1, 5), (2, 8) }, status.Applied.Select(a => (a.Target, a.Effect.Id)));

            status.Applied.Clear();
            battle.State.Units[2].Health = 0;
            battle.Step();
            Assert.Equal((3, 8), status.Applied.Select(a => (a.Target, a.Effect.Id)).Single());

            // Down and up again: what lasts forever was never taken away, so it is not given a second time.
            status.Applied.Clear();
            battle.State.Units[0].Health = 0;
            battle.Step();
            battle.State.Units[0].ReviveHealth = 10;
            battle.Step();
            Assert.True(battle.State.Units[0].Targetable);
            Assert.Empty(status.Applied);
        }

        [Fact]
        public void SecondsAreCountedFromTheTickAUnitCame()
        {
            BattleSetup setup = Kit.Setup(new[] { Kit.Unit }) with { Waves = new[] { Kit.Wave(Kit.Unit), Kit.Wave(Kit.Unit) } };
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes());
            Step(battle, 6);
            battle.State.Units[1].Health = 0;
            battle.Step();
            UnitState player = battle.State.Units[0], second = battle.State.Units[2];
            Assert.Equal((0, 7), (player.SpawnTick, second.SpawnTick));
            Assert.Equal(new[] { 30, 60, 90 }, Enumerable.Range(0, 100).Where(player.IsSecond));
            Assert.Equal(new[] { 37, 67, 97 }, Enumerable.Range(0, 100).Where(second.IsSecond));
        }

        [Fact]
        public void BaseStatsAreInTheSheetFromTheStart()
        {
            UnitConfig unit = Kit.Unit with { BaseStats = new[] { new StatValue(StatKind.CriticalRate, 700), new StatValue(StatKind.CriticalRate, 300) } };
            BattleContext ctx = Kit.Context(setup: Kit.Setup(new[] { unit }, Kit.Boss));
            Assert.Equal(1_000, ctx.State.Units[0].Stats[StatKind.CriticalRate]);
            Assert.Equal(0, ctx.State.Units[0].Stats[StatKind.AttackUp]);
        }

        [Fact]
        public void TheTimeLimitIsADefeat()
        {
            BattleConfig config = Kit.Config with { Flow = new FlowRules { TimeLimitTicks = 5 } };
            Battle battle = Battle.Create(config, Kit.Setup(new[] { Kit.Unit }, Kit.Boss), 1, Kit.Fakes());
            Step(battle, 4);
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
            battle.Step();
            Assert.Equal(BattleOutcome.Defeat, battle.State.Outcome);
        }

        // ---- Order

        [Fact]
        public void StepEightDoesStatusBeforeBreak()
        {
            var calls = new List<string>();
            BattleContext ctx = Kit.Context(Kit.Fakes(
                status: new FakeStatus { OnTimers = () => calls.Add("status") }, breaks: new FakeBreak { OnTimers = () => calls.Add("break") }));
            new TimerStep().AdvanceTimers(ctx);
            Assert.Equal(new[] { "status", "break" }, calls);
        }

        [Fact]
        public void StepOneGoesBySlotAndRefusesOldInputs()
        {
            var actions = new FakeActions();
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { Kit.Unit, Kit.Unit, Kit.Unit }, Kit.Boss), 1, Kit.Fakes(actions: actions));
            battle.Step();
            battle.Step(new[] { Tap(2, 2), Tap(1, 1), Tap(2, 0), Tap(2, 1), Tap(3, 0) });
            Assert.Equal(new[] { 0, 1, 2 }, actions.Started.Where(s => s.Slot == ActionSlot.Skill).Select(s => s.Unit));
            BattleEvent[] rejected = battle.Events.All(BattleEventType.InputRejected);
            Assert.Equal(new[] { (0, (int)ActionRefusal.WrongTick), (1, (int)ActionRefusal.WrongTick) }, rejected.Select(e => (e.Source, e.Kind)));
        }

        [Fact]
        public void EnemySkillAtOneUnitGoesToTheTauntingOne()
        {
            int[] TargetsOf(AreaShape shape)
            {
                UnitConfig enemy = With(Skill with { Area = new AreaSpec { Shape = shape } });
                return Enumerable.Range(0, 40).Select(seed =>
                {
                    Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { Kit.Unit, Kit.Unit, Kit.Unit }, enemy), (ulong)seed, Kit.Fakes());
                    battle.State.Units[1].Status.IsTaunting = true;
                    battle.Step();
                    return battle.State.Units[3].Action.Target;
                }).Distinct().OrderBy(target => target).ToArray();
            }

            Assert.Equal(new[] { 1 }, TargetsOf(AreaShape.Single));
            Assert.Equal(new[] { 0, 1, 2 }, TargetsOf(AreaShape.Box));
        }

        private static UnitConfig With(params ActionConfig[] actions) => Kit.Unit with { Actions = actions };

        private static Battle Fight(UnitConfig player, BattleModules? modules = null) =>
            Battle.Create(Kit.Config, Kit.Setup(new[] { player }, Kit.Boss), 1, modules ?? Kit.Fakes());

        private static BattleInput Tap(int tick, int unit = 0, InputAction action = InputAction.Skill) => new BattleInput(tick, 0, unit, action);

        private static void Step(Battle battle, int ticks)
        {
            for (int i = 0; i < ticks; i++) battle.Step();
        }
    }
}
