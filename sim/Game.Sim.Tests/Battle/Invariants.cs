using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>What must hold after every tick of every fight, whatever happens in it. Written for speed: it runs a million times.</summary>
    internal static class Invariants
    {
        public static void Check(Battle battle, string name)
        {
            MovementRules field = Field;
            BattleState state = battle.State;
            foreach (UnitState unit in state.Units)
            {
                string? wrong = Find(state, unit, field);
                if (wrong != null) Assert.Fail($"{name}, tick {state.Tick}, unit {unit.Index}: {wrong}");
            }
        }

        private static readonly MovementRules Field = MovementTestRules.Spec;

        private static string? Find(BattleState state, UnitState unit, MovementRules field)
        {
            if (unit.Health < 0 || unit.Health > unit.MaxHealth) return $"health {unit.Health} of {unit.MaxHealth}";
            if (unit.Alive != (unit.Health > 0)) return $"alive {unit.Alive} with {unit.Health} health";
            if (unit.Action.HealedByDamageBp < 0 || unit.Action.HealedByDamageBp > unit.MaxHealth * 500) return $"its action gave {unit.Action.HealedByDamageBp} back";
            if (unit.ReviveHealth != 0) return "a revive was left over";
            if (unit.Gauge.Milli < 0 || unit.Gauge.Milli > unit.Gauge.MaxMilli) return $"gauge {unit.Gauge.Milli}";
            if (unit.Break.Bar < 0 || unit.Break.Bar > unit.Break.BarMax) return $"break bar {unit.Break.Bar}";
            if (unit.Break.IsBroken && (!unit.Alive || unit.Break.Bar != 0)) return $"broken with {unit.Break.Bar} on the bar";
            if (unit.Movement.X < 0 || unit.Movement.X > field.FieldWidthMilli || unit.Movement.Y < 0 || unit.Movement.Y > field.FieldDepthMilli)
                return $"outside the field, {unit.Movement.X}, {unit.Movement.Y}";
            if (!unit.Present) return null;
            return Items(state, unit) ?? Stance(state, unit) ?? (unit.Alive ? null : Fallen(unit)) ?? Effects(state, unit) ?? Stats(unit) ?? Generators(unit.Gauge.Generators);
        }

        /// <summary>No state without an end, none on one who has fallen, and nothing of it left when it is over.</summary>
        private static string? Stance(BattleState state, UnitState unit)
        {
            int stage = unit.Stance.Stage;
            if (stage < 0 || stage > StanceState.Most || (stage == 0) != (unit.Stance.Until == 0)) return $"stage {stage} until {unit.Stance.Until}";
            if (stage > 0 && unit.Stance.Until < state.Tick) return "its state should have ended";
            if (stage > 0 && !unit.Alive) return "it has fallen and is still in its state";
            for (int i = 0; i < unit.Status.Running.Count; i++)
                if (unit.Status.Running[i] is var run && run.Source == unit.Index && run.Effect.SurvivesDeath && run.Effect.Kind != EffectKind.Ailment && run.Effect.Stage > stage) return $"{run.Effect.Kind} is there without its state";
            for (int i = 0; i < unit.Gauge.Generators.Count; i++)
                if (unit.Gauge.Generators[i] is var spring && spring.Source == unit.Index && spring.Until == SimInfo.Forever && spring.Effect.Stage > stage) return "a generator is there without its state";
            return null;
        }

        /// <summary>Only an item that waits is ahead, and never by a whole tick.</summary>
        private static string? Items(BattleState state, UnitState unit)
        {
            for (ActionSlot slot = 0; (int)slot < ActionState.Slots; slot++)
            {
                int ahead = unit.Action.AheadBp(slot);
                if (ahead == 0) continue;
                if (slot < ActionSlot.Equip1 || slot > ActionSlot.Equip3) return $"{slot} is made faster";
                if (ahead < 0 || ahead >= SimInfo.FullBp || unit.Action.ReadyAt(slot) <= state.Tick + 1) return $"{slot} is ahead by {ahead}, ready at {unit.Action.ReadyAt(slot)}";
            }

            return null;
        }

        private static string? Fallen(UnitState unit)
        {
            if (unit.Action.Phase != ActionPhase.None) return "acts while it is down";
            if (unit.Status.IsTaunting || unit.Status.HasAilment || unit.Status.Barrier != 0) return "an effect works while it is down";
            for (int i = 0; i < unit.Status.Running.Count; i++)
                if (!unit.Status.Running[i].IsForever) return $"a timed {unit.Status.Running[i].Effect.Kind} outlived the fall";
            for (int i = 0; i < unit.Gauge.Generators.Count; i++)
                if (unit.Gauge.Generators[i].Until != SimInfo.Forever) return "a timed generator outlived the fall";
            return null;
        }

        private static string? Effects(BattleState state, UnitState unit)
        {
            RefList<RunningEffect> list = unit.Status.Running;
            for (int i = 0; i < list.Count; i++)
            {
                ref RunningEffect run = ref list[i];
                // What was given for no time at all in this tick is still there until the next step 8.
                if (run.Until < state.Tick) return $"{run.Effect.Kind} should have ended in tick {run.Until}";
                if (run.IsForever && run.Effect.Kind != EffectKind.Ailment && !state.Units[run.Source].Present)
                    return $"{run.Effect.Kind} of an enemy of an earlier wave";
                if (run.Effect.MostAtHealthBp > 0 && (run.Amount < 0 || run.Amount > run.Effect.RateBp)) return $"{run.Effect.StatKind} has grown to {run.Amount} of {run.Effect.RateBp}";
                if (run.Effect.CanStack && run.Effect.MaxStacks > 0 && Layers(list, run.Effect) > run.Effect.MaxStacks) return $"more than {run.Effect.MaxStacks} layers of {run.Effect.Id}";
                if (run.Waits && run.Off) return $"{run.Effect.Kind} waits and is off";
                if (run.Waits && !HasOneThatCounts(list, run.Effect)) return $"{run.Effect.Kind} waits for nobody";
            }

            return null;
        }

        /// <summary>Those that would count as one row in the fight. A row in the config has one number of layers, these made-up ones may have several.</summary>
        private static int Layers(RefList<RunningEffect> list, EffectConfig of)
        {
            int layers = 0;
            for (int i = 0; i < list.Count; i++)
            {
                EffectConfig effect = list[i].Effect;
                if (effect.CanStack && effect.MaxStacks == of.MaxStacks && effect.Kind == of.Kind && effect.StatKind == of.StatKind && effect.StackGroup == of.StackGroup
                    && effect.MostAtHealthBp > 0 == of.MostAtHealthBp > 0 && Equals(effect.OnlyIf, of.OnlyIf) && (effect.Kind != EffectKind.Barrier || list[i].Left > 0)) layers++;
            }

            return layers;
        }

        private static bool HasOneThatCounts(RefList<RunningEffect> list, EffectConfig of)
        {
            for (int i = 0; i < list.Count; i++)
            {
                EffectConfig effect = list[i].Effect;
                if (!list[i].Waits && !list[i].Off && Equals(effect.OnlyIf, of.OnlyIf) && effect.Kind == of.Kind && effect.StatKind == of.StatKind && effect.StackGroup == of.StackGroup
                    && effect.MostAtHealthBp > 0 == of.MostAtHealthBp > 0) return true;
            }

            return false;
        }

        /// <summary>The sheet is the base plus the buffs that count, whoever wrote to it last.</summary>
        private static string? Stats(UnitState unit)
        {
            System.Span<long> sums = stackalloc long[StatKinds.Count];
            foreach (StatValue stat in unit.Config.BaseStats) sums[(int)stat.Kind] += stat.Bp;
            RefList<RunningEffect> list = unit.Status.Running;
            long against = 0;
            for (int i = 0; i < list.Count && unit.Alive; i++)
            {
                if (list[i].Effect.Kind != EffectKind.StatBuff || list[i].Waits || list[i].Off) continue;
                // Those that count only against some enemies are in no sheet.
                if (list[i].Effect.OnlyIf?.Kind is ConditionKind.EnemyBroken or ConditionKind.EnemyHealthUnder or ConditionKind.EnemyHasStatus
                    && list[i].Effect.Target is not (EffectTarget.HitTarget or EffectTarget.AllEnemies)) against |= 1L << (int)list[i].Effect.StatKind;
                else sums[(int)list[i].Effect.StatKind] += list[i].Effect.MostAtHealthBp > 0 ? list[i].Amount : list[i].Effect.RateBp;
            }

            if (against != unit.Status.Against) return $"the kinds {unit.Status.Against:x} count against some enemies, it should be {against:x}";
            for (int kind = 0; kind < sums.Length; kind++)
            {
                // Bleed adds to this one by its level.
                if (kind == (int)StatKind.DamageTakenUp && unit.Status.Has(StatusKind.Bleed)) continue;
                if (sums[kind] != unit.Stats[(StatKind)kind]) return $"{(StatKind)kind} is {unit.Stats[(StatKind)kind]}, its buffs make {sums[kind]}";
            }

            return null;
        }

        private static string? Generators(RefList<Generator> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (list[i].Effect.GaugeCategory == GaugeCategory.Independent) continue;
                int count = 0;
                for (int j = 0; j < list.Count; j++)
                    if (list[j].Counts && list[j].Effect.GaugeCategory == list[i].Effect.GaugeCategory) count++;
                if (count != 1) return $"{count} generators of {list[i].Effect.GaugeCategory} count";
            }

            return null;
        }
    }
}
