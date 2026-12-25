using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class TickOrderTests
    {
        [Fact]
        public void RunsInSpecOrder()
        {
            var recorder = new Recorder();
            BattleModules modules = Kit.Fakes();
            var steps = new BattleSteps(modules)
            {
                Inputs = recorder,
                Auto = recorder,
                EnemyChoices = recorder,
                Movement = recorder,
                Actions = recorder,
                Damage = recorder,
                Ether = recorder,
                Timers = recorder,
                GaugeGain = recorder,
                Deaths = recorder,
                WaveEnd = recorder,
                Hash = recorder,
            };
            Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { Kit.Unit }, Kit.Unit), 1, modules, steps);
            recorder.Calls.Clear();

            battle.Step();
            battle.Step();

            string[] spec =
            {
                "inputs", "auto rules", "enemy choices", "movement", "actions", "damage and break", "ether orbs",
                "status and buff timers", "gauge gain per second", "deaths and revives", "wave or battle end", "state hash",
            };
            Assert.Equal(spec.Concat(spec), recorder.Calls);
        }

        // Everybody hits in the same tick. The taps arrive in the wrong order on purpose.
        [Fact]
        public void TieBreak()
        {
            UnitConfig unit = Kit.Unit with { Actions = new[] { Kit.Action(ActionSlot.Skill) } };
            BattleSetup setup = Kit.Setup(new[] { unit, unit, unit, unit }, unit, unit, unit);
            BattleInput[] taps = { Tap(3), Tap(1), Tap(0), Tap(2) };

            Battle battle = Battle.Create(Kit.Config, setup, 5, Kit.Fakes());
            battle.Step(taps);
            BattleEvent[] hits = battle.Events.All(BattleEventType.Hit);
            Assert.Equal(new[] { 0, 1, 2, 3, 4, 5, 6 }, hits.Select(hit => hit.Source));
            Assert.Equal(
                new[] { Side.Players, Side.Players, Side.Players, Side.Players, Side.Enemies, Side.Enemies, Side.Enemies },
                hits.Select(hit => battle.State.Units[hit.Source].Side));

            Battle other = Battle.Create(Kit.Config, setup, 5, Kit.Fakes());
            Array.Reverse(taps);
            other.Step(taps);
            Assert.Equal(battle.StateHash(), other.StateHash());
        }

        private static BattleInput Tap(int unit) => new BattleInput(1, 0, unit, InputAction.Skill);

        private sealed class Recorder : IInputStep, IAutoStep, IEnemyStep, IMovementStep, IActionStep, IDamageStep, IEtherStep,
            ITimerStep, IGaugeGainStep, IDeathStep, IWaveStep, IHashStep
        {
            public List<string> Calls { get; } = new();

            public void ApplyInputs(BattleContext ctx) => Calls.Add("inputs");
            public void ApplyAutoRules(BattleContext ctx) => Calls.Add("auto rules");
            public void ChooseForEnemies(BattleContext ctx) => Calls.Add("enemy choices");
            public void MoveUnits(BattleContext ctx) => Calls.Add("movement");
            public void AdvanceActions(BattleContext ctx) => Calls.Add("actions");
            public void ResolveHits(BattleContext ctx) => Calls.Add("damage and break");
            public void DropEther(BattleContext ctx) => Calls.Add("ether orbs");
            public void AdvanceTimers(BattleContext ctx) => Calls.Add("status and buff timers");
            public void GainPerSecond(BattleContext ctx) => Calls.Add("gauge gain per second");
            public void ResolveDeaths(BattleContext ctx) => Calls.Add("deaths and revives");
            public void CheckWaveEnd(BattleContext ctx) => Calls.Add("wave or battle end");
            public void HashState(BattleContext ctx) => Calls.Add("state hash");
        }
    }
}
