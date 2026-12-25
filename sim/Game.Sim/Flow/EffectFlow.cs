using System;

namespace Game.Sim
{
    /// <summary>Finds who an effect is for and hands it to the module that knows its kind.</summary>
    public sealed class EffectFlow : IEffects
    {
        public void Apply(BattleContext ctx, UnitState source, UnitState hitTarget, EffectConfig effect)
        {
            switch (effect.Target)
            {
                case EffectTarget.HitTarget: Give(ctx, source, hitTarget, effect); break;
                case EffectTarget.Self: Give(ctx, source, source, effect); break;
                case EffectTarget.LowestHealthAlly:
                    UnitState? lowest = LowestHealthAlly(ctx, source);
                    if (lowest != null) Give(ctx, source, lowest, effect);
                    break;
                default:
                    foreach (UnitState unit in ctx.State.Units)
                    {
                        bool ally = unit.Side == source.Side;
                        bool chosen = effect.Target == EffectTarget.AllEnemies ? !ally : ally;
                        if (effect.Target == EffectTarget.OtherAllies && unit == source) chosen = false;
                        if (chosen) Give(ctx, source, unit, effect);
                    }

                    break;
            }
        }

        private static void Give(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect)
        {
            // Everything needs a target that stands, except bringing one back.
            if (effect.Kind == EffectKind.Revive ? !target.Present || target.Targetable : !target.Targetable) return;
            if (effect.Kind != EffectKind.Ailment && effect.ChanceBp < SimInfo.FullBp && !ctx.Rng.Status.Chance(effect.ChanceBp)) return;
            BattleModules modules = ctx.Modules;
            switch (effect.Kind)
            {
                case EffectKind.GaugeGift: modules.Gauge.Gain(ctx, source, target, effect.Amount); break;
                case EffectKind.GaugePerSecond: modules.Gauge.AddGenerator(ctx, source, target, effect); break;
                case EffectKind.Push: modules.Movement.Push(ctx, source, target, effect.Amount); break;
                case EffectKind.BreakDamage: modules.Break.AddBreakDamage(ctx, source, target, effect.Amount); break;
                case EffectKind.Revive: target.ReviveHealth = Math.Max(1, ShareOf(target.MaxHealth, effect.RateBp)); break;
                case EffectKind.SpendHealth: SpendHealth(ctx, source, target, effect); break;
                case EffectKind.CooldownCut:
                    int readyAt = target.Action.ReadyAt(ActionSlot.Skill);
                    if (readyAt > ctx.Tick && readyAt != SimInfo.Forever)
                        target.Action.SetReadyAt(ActionSlot.Skill, (int)Math.Max(ctx.Tick, readyAt - effect.Amount));
                    break;
                default: modules.Status.Apply(ctx, source, target, effect); break;
            }
        }

        private static void SpendHealth(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect)
        {
            long amount = effect.Amount;
            if (effect.Basis == AmountBasis.TargetMaxHealth) amount += ShareOf(target.MaxHealth, effect.RateBp);
            if (effect.Basis == AmountBasis.SourceMaxHealth) amount += ShareOf(source.MaxHealth, effect.RateBp);
            if (effect.Basis == AmountBasis.SourceAttack)
                amount += ShareOf(ctx.Modules.Damage.AttackPowerMilli(ctx, source), effect.RateBp) / SimInfo.Milli;
            long lost = target.LoseHealth(Math.Min(amount, target.Health - 1));
            ctx.Emit(new BattleEvent(BattleEventType.HealthSpent, source.Index, target.Index) { Amount = lost });
        }

        private static long ShareOf(long whole, long bp) => whole * bp / SimInfo.FullBp;

        /// <summary>By share of health, not by points. Compared by multiplying across, so nothing is rounded. Right up to 3 billion health.</summary>
        private static UnitState? LowestHealthAlly(BattleContext ctx, UnitState source)
        {
            UnitState? lowest = null;
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.Targetable || unit.Side != source.Side) continue;
                if (lowest == null || unit.Health * lowest.MaxHealth < lowest.Health * unit.MaxHealth) lowest = unit;
            }

            return lowest;
        }
    }
}
