using System;

namespace Game.Sim
{
    /// <summary>Finds who an effect is for and hands it to the module that knows its kind.</summary>
    public sealed class EffectFlow : IEffects
    {
        public void Apply(BattleContext ctx, UnitState source, UnitState hitTarget, EffectConfig effect, UnitState? ally = null)
        {
            switch (effect.Target)
            {
                case EffectTarget.HitTarget: Give(ctx, source, hitTarget, effect); break;
                case EffectTarget.Self: Give(ctx, source, source, effect); break;
                case EffectTarget.LowestHealthAlly:
                    UnitState? one = ally != null && CanGet(ally, effect) ? ally : LowestHealthAlly(ctx, source, effect);
                    if (one != null) Give(ctx, source, one, effect);
                    break;
                default:
                    foreach (UnitState unit in ctx.State.Units)
                    {
                        bool sameSide = unit.Side == source.Side;
                        bool chosen = effect.Target == EffectTarget.AllEnemies ? !sameSide : sameSide;
                        if (effect.Target == EffectTarget.OtherAllies && unit == source) chosen = false;
                        if (chosen) Give(ctx, source, unit, effect);
                    }

                    break;
            }
        }

        private static void Give(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect)
        {
            if (!CanGet(target, effect)) return;
            if (effect.Kind != EffectKind.Ailment && effect.ChanceBp < SimInfo.FullBp && !ctx.Rng.Status.Chance(effect.ChanceBp)) return;
            BattleModules modules = ctx.Modules;
            switch (effect.Kind)
            {
                case EffectKind.GaugeGift: modules.Gauge.Gain(ctx, source, target, effect.Amount); break;
                case EffectKind.GaugePerSecond: modules.Gauge.AddGenerator(ctx, source, target, effect); break;
                case EffectKind.Push: modules.Movement.Push(ctx, source, target, effect.Amount); break;
                case EffectKind.BreakDamage: modules.Break.AddBreakDamage(ctx, source, target, effect.Amount); break;
                case EffectKind.BreakBarCut: modules.Break.CutBar(ctx, source, target, effect.RateBp); break;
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

        /// <summary>The element and the race it names (ruling R33). And everything needs a target that stands, except bringing one back.</summary>
        private static bool CanGet(UnitState unit, EffectConfig effect)
        {
            if (effect.OnlyElement is { } element && unit.Config.Element != element) return false;
            if (effect.OnlyRace is { } race && unit.Config.Race != race) return false;
            return effect.Kind == EffectKind.Revive ? unit.Present && !unit.Targetable : unit.Targetable;
        }

        /// <summary>Does this action do something for one ally, so that the player may choose who?</summary>
        internal static bool IsForOneAlly(ActionConfig action) => IsForOneAlly(action, null);

        /// <summary>Is this ally one that it can do something for?</summary>
        internal static bool IsFor(ActionConfig action, UnitState ally) => IsForOneAlly(action, ally);

        private static bool IsForOneAlly(ActionConfig action, UnitState? ally)
        {
            foreach (EffectConfig effect in action.Effects)
                if (effect.Target == EffectTarget.LowestHealthAlly && (ally == null || CanGet(ally, effect))) return true;
            foreach (HitConfig hit in action.Hits)
                foreach (EffectConfig effect in hit.Effects)
                    if (effect.Target == EffectTarget.LowestHealthAlly && (ally == null || CanGet(ally, effect))) return true;
            return false;
        }

        /// <summary>
        /// It can only bring somebody back, and there is nobody. Auto play waits then. What it costs is no reason to use it, anything
        /// else that it does is one.
        /// </summary>
        internal static bool IsForNobody(BattleContext ctx, UnitState source, ActionConfig action)
        {
            bool revives = false;
            foreach (HitConfig hit in action.Hits)
                if (hit.RateBp > 0 || hit.BreakDamage > 0 || IsOfUse(ctx, source, hit.Effects, ref revives)) return false;
            return !IsOfUse(ctx, source, action.Effects, ref revives) && revives;
        }

        private static bool IsOfUse(BattleContext ctx, UnitState source, EffectConfig[] effects, ref bool revives)
        {
            foreach (EffectConfig effect in effects)
            {
                if (effect.Kind == EffectKind.SpendHealth) continue;
                if (effect.Kind != EffectKind.Revive) return true;
                revives = true;
                foreach (UnitState unit in ctx.State.Units)
                    if (unit.Side == source.Side && CanGet(unit, effect)) return true;
            }

            return false;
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

        internal static long ShareOf(long whole, long bp) => whole * bp / SimInfo.FullBp;

        /// <summary>By share of health, not by points. Compared by multiplying across, so nothing is rounded. Right up to 3 billion health.</summary>
        private static UnitState? LowestHealthAlly(BattleContext ctx, UnitState source, EffectConfig effect)
        {
            UnitState? lowest = null;
            foreach (UnitState unit in ctx.State.Units)
            {
                if (unit.Side != source.Side || !CanGet(unit, effect)) continue;
                if (lowest == null || unit.Health * lowest.MaxHealth < lowest.Health * unit.MaxHealth) lowest = unit;
            }

            return lowest;
        }
    }
}
