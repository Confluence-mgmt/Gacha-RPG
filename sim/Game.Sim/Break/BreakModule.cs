using System;

namespace Game.Sim
{
    /// <summary>The break bar, Broken, the orbs of a boss with its big attack, and which damage a puzzle boss takes.</summary>
    public sealed class BreakModule : BattleModule, IBreak
    {
        public override void OnBattleStart(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units) Reset(ctx, unit);
        }

        public override void OnWaveStart(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
                if (unit.Present && unit.Side == Side.Enemies) Reset(ctx, unit);
        }

        // Silent: UnitDied tells the screen that all of this is over.
        public override void OnDeath(BattleContext ctx, UnitState unit) => Reset(ctx, unit);

        public override void OnRevive(BattleContext ctx, UnitState unit) => Reset(ctx, unit);

        public void AdvanceBossGauge(BattleContext ctx)
        {
            BreakRules rules = ctx.Config.Break;
            foreach (UnitState unit in ctx.State.Units)
            {
                BreakState state = unit.Break;
                if (!unit.Targetable || !HasGauge(ctx, unit) || IsGaugeStopped(ctx, unit) || ctx.Tick < state.NextOrbTick) continue;

                if (state.Orbs < rules.OrbsToCast)
                {
                    state.Orbs++;
                    ctx.Emit(new BattleEvent(BattleEventType.BossOrbFilled, BattleEvent.NoUnit, unit.Index) { Amount = state.Orbs });
                    bool full = state.Orbs == rules.OrbsToCast;
                    state.NextOrbTick = Ticks.After(ctx.Tick, full ? rules.WarningTicks : OrbTicks(ctx, unit));
                    if (full)
                        ctx.Emit(new BattleEvent(BattleEventType.BossWarning, BattleEvent.NoUnit, unit.Index) { Amount = rules.WarningTicks });
                }
                else if (StartBigAttack(ctx, unit) == ActionRefusal.None)
                {
                    EmptyOrbs(ctx, unit);
                }

                // Refused, for example because it is stunned by something that does not stop the gauge: it tries again in the next tick.
            }
        }

        public void AdvanceBreakTimers(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.Targetable) continue;
                BreakState state = unit.Break;
                if (state.IsBroken && ctx.Tick >= state.BrokenUntil)
                {
                    state.IsBroken = false;
                    state.Bar = state.BarMax;
                    ctx.Emit(new BattleEvent(BattleEventType.BreakRecovered, BattleEvent.NoUnit, unit.Index));
                }

                // Also in the tick in which the stop ends, so that the first orb takes its whole time from there.
                bool stopped = IsGaugeStopped(ctx, unit);
                if (stopped || state.GaugeStopped) EmptyOrbs(ctx, unit);
                state.GaugeStopped = stopped;
            }
        }

        public void AddBreakDamage(BattleContext ctx, UnitState source, UnitState target, long amount)
        {
            BreakState state = target.Break;
            if (!target.Targetable || state.BarMax <= 0 || state.IsBroken) return;
            long dealt = amount * (SimInfo.FullBp + source.Stats[StatKind.BreakDamageUp]) / SimInfo.FullBp;
            long full = dealt * (SimInfo.FullBp + target.Stats[StatKind.BreakDamageTakenUp]) / SimInfo.FullBp;
            long taken = Math.Min(full, state.Bar);
            if (taken <= 0) return;
            state.Bar -= taken;
            ctx.Emit(new BattleEvent(BattleEventType.BreakDamaged, source.Index, target.Index) { Amount = taken, Extra = state.Bar });
            if (state.Bar > 0) return;

            int length = ctx.Config.Break.BrokenTicks;
            state.IsBroken = true;
            state.BrokenUntil = Ticks.After(ctx.Tick, length);
            ctx.Emit(new BattleEvent(BattleEventType.Broken, source.Index, target.Index) { Amount = length });
        }

        public void CutBar(BattleContext ctx, UnitState source, UnitState target, long shareBp)
        {
            BreakState state = target.Break;
            if (!target.Targetable || state.BarMax <= 0 || state.IsBroken || state.WasCut) return;
            long taken = Math.Min(state.BarMax * shareBp / SimInfo.FullBp, state.Bar - 1);
            if (taken <= 0) return;
            state.WasCut = true;
            state.Bar -= taken;
            ctx.Emit(new BattleEvent(BattleEventType.BreakDamaged, source.Index, target.Index) { Amount = taken, Extra = state.Bar });
        }

        public bool AllowsDamage(BattleContext ctx, UnitState target, DamageType? type)
        {
            BreakSpec spec = target.Config.Break;
            if (spec.DamageOnlyWhileBroken && !target.Break.IsBroken) return false;
            return spec.DamageOnlyFrom == null || spec.DamageOnlyFrom == type;
        }

        /// <summary>The warning is a promise, so a skill that still runs after it gives way.</summary>
        private static ActionRefusal StartBigAttack(BattleContext ctx, UnitState boss)
        {
            IActions actions = ctx.Modules.Actions;
            if (actions.Check(ctx, boss, ActionSlot.BossAttack) == ActionRefusal.Busy) actions.Cancel(ctx, boss, CancelReason.Replaced);
            return actions.TryStart(ctx, boss, ActionSlot.BossAttack);
        }

        private static void Reset(BattleContext ctx, UnitState unit)
        {
            BreakState state = unit.Break;
            state.BarMax = unit.Config.Break.BarMax;
            state.Bar = state.BarMax;
            state.IsBroken = false;
            state.BrokenUntil = 0;
            state.Orbs = 0;
            state.GaugeStopped = false;
            state.NextOrbTick = Ticks.After(ctx.Tick, OrbTicks(ctx, unit));
        }

        /// <summary>The next orb takes its whole time again, even when none was full yet.</summary>
        private static void EmptyOrbs(BattleContext ctx, UnitState unit)
        {
            BreakState state = unit.Break;
            state.NextOrbTick = Ticks.After(ctx.Tick, OrbTicks(ctx, unit));
            if (state.Orbs == 0) return;
            state.Orbs = 0;
            ctx.Emit(new BattleEvent(BattleEventType.BossOrbsEmptied, BattleEvent.NoUnit, unit.Index));
        }

        private static bool HasGauge(BattleContext ctx, UnitState unit) =>
            unit.Config.IsBoss && ctx.Config.Break.OrbsToCast > 0 && unit.Actions.In(ActionSlot.BossAttack) != null;

        private static int OrbTicks(BattleContext ctx, UnitState unit) =>
            unit.Config.Break.OrbTicks > 0 ? unit.Config.Break.OrbTicks : ctx.Config.Break.OrbTicks;

        private static bool IsGaugeStopped(BattleContext ctx, UnitState unit)
        {
            BreakRules rules = ctx.Config.Break;
            if (rules.BrokenCancelsCast && unit.Break.IsBroken) return true;
            if (!unit.Status.HasAilment) return false;
            foreach (StatusKind kind in rules.CastCancelledBy)
                if (unit.Status.Has(kind)) return true;
            return false;
        }
    }
}
