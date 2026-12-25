using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>What must hold after every tick of every fight, whatever happens in it.</summary>
    internal static class Invariants
    {
        public static void Check(Battle battle, string name)
        {
            BattleState state = battle.State;
            MovementRules field = MovementTestRules.Spec;
            foreach (UnitState unit in state.Units)
            {
                string where = $"{name}, tick {state.Tick}, unit {unit.Index}";
                Assert.True(unit.Health >= 0 && unit.Health <= unit.MaxHealth, $"{where}: health {unit.Health} of {unit.MaxHealth}");
                Assert.True(unit.Alive == (unit.Health > 0), $"{where}: alive {unit.Alive} with {unit.Health} health");
                Assert.True(unit.ReviveHealth == 0, $"{where}: a revive was left over");
                Assert.True(unit.Gauge.Milli >= 0 && unit.Gauge.Milli <= unit.Gauge.MaxMilli, $"{where}: gauge {unit.Gauge.Milli}");
                Assert.True(unit.Break.Bar >= 0 && unit.Break.Bar <= unit.Break.BarMax, $"{where}: break bar {unit.Break.Bar}");
                Assert.True(!unit.Break.IsBroken || (unit.Alive && unit.Break.Bar == 0), $"{where}: broken with {unit.Break.Bar} on the bar");
                Assert.InRange(unit.Movement.X, 0, field.FieldWidthMilli);
                Assert.InRange(unit.Movement.Y, 0, field.FieldDepthMilli);
                if (!unit.Alive) CheckFallen(unit, where);
                if (unit.Present) CheckEffects(state, unit, where);
            }
        }

        private static void CheckFallen(UnitState unit, string where)
        {
            Assert.True(unit.Action.Phase == ActionPhase.None, $"{where}: acts while it is down");
            Assert.True(!unit.Status.IsTaunting && !unit.Status.HasAilment && unit.Status.Barrier == 0, $"{where}: an effect works while it is down");
            for (int i = 0; i < unit.Status.Running.Count; i++) Assert.True(unit.Status.Running[i].IsForever, $"{where}: a timed effect outlived the fall");
            for (int i = 0; i < unit.Gauge.Generators.Count; i++)
                Assert.True(unit.Gauge.Generators[i].Until == SimInfo.Forever, $"{where}: a timed generator outlived the fall");
        }

        private static void CheckEffects(BattleState state, UnitState unit, string where)
        {
            var sums = new long[StatKinds.Count];
            foreach (StatValue stat in unit.Config.BaseStats) sums[(int)stat.Kind] += stat.Bp;
            RefList<RunningEffect> list = unit.Status.Running;
            for (int i = 0; i < list.Count; i++)
            {
                RunningEffect run = list[i];
                // An effect that runs out in this tick ended in step 8, and what was given after that has time left.
                Assert.True(run.Until > state.Tick || !unit.Alive, $"{where}: {run.Effect.Kind} should have ended in tick {run.Until}");
                bool gone = run.IsForever && run.Effect.Kind != EffectKind.Ailment && !state.Units[run.Source].Present;
                Assert.False(gone, $"{where}: {run.Effect.Kind} of an enemy of an earlier wave");
                if (run.Effect.Kind == EffectKind.StatBuff && !run.Waits && unit.Alive) sums[(int)run.Effect.StatKind] += run.Effect.RateBp;
                if (run.Waits) Assert.True(HasOneThatCounts(list, run.Effect), $"{where}: {run.Effect.Kind} waits for nobody");
            }

            for (int kind = 0; kind < StatKinds.Count; kind++)
            {
                // Bleed adds to this one by its level.
                if (kind == (int)StatKind.DamageTakenUp && unit.Status.Has(StatusKind.Bleed)) continue;
                Assert.True(sums[kind] == unit.Stats[(StatKind)kind], $"{where}: {(StatKind)kind} is {unit.Stats[(StatKind)kind]}, its buffs make {sums[kind]}");
            }

            foreach (IGrouping<GaugeCategory, Generator> group in Items(unit.Gauge.Generators).GroupBy(g => g.Effect.GaugeCategory))
                if (group.Key != GaugeCategory.Independent) Assert.True(group.Count(g => g.Counts) == 1, $"{where}: generators of {group.Key} that count");
        }

        private static bool HasOneThatCounts(RefList<RunningEffect> list, EffectConfig of) => Items(list).Any(run =>
            !run.Waits && run.Effect.Kind == of.Kind && run.Effect.StatKind == of.StatKind && run.Effect.StackGroup == of.StackGroup);

        private static IEnumerable<T> Items<T>(RefList<T> list) where T : struct => Enumerable.Range(0, list.Count).Select(i => list[i]);
    }
}
