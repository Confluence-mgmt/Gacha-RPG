using System;

namespace Game.Sim
{
    /// <summary>Finds who an effect is for and hands it to the module that knows its kind.</summary>
    public sealed class EffectFlow : IEffects
    {
        public void Apply(BattleContext ctx, UnitState source, UnitState hitTarget, EffectConfig effect, UnitState? ally = null)
        {
            if (effect.Stage > source.Stance.Stage) return;
            switch (effect.Target)
            {
                case EffectTarget.HitTarget: Give(ctx, source, hitTarget, hitTarget, effect); break;
                case EffectTarget.Self: Give(ctx, source, source, hitTarget, effect); break;
                case EffectTarget.LowestHealthAlly:
                    UnitState? one = ally != null && CanGet(ally, effect) ? ally : LowestHealthAlly(ctx, source, effect);
                    if (one != null) Give(ctx, source, one, hitTarget, effect);
                    break;
                default:
                    foreach (UnitState unit in ctx.State.Units)
                        if (IsMeant(effect.Target, source, unit)) Give(ctx, source, unit, hitTarget, effect);
                    break;
            }
        }

        private static bool IsMeant(EffectTarget target, UnitState source, UnitState unit) => target switch
        {
            EffectTarget.HitTarget => false, // only whoever strikes knows him
            EffectTarget.Self => unit == source,
            EffectTarget.OtherAllies => unit.Side == source.Side && unit != source,
            EffectTarget.AllEnemies => unit.Side != source.Side,
            _ => unit.Side == source.Side,
        };

        /// <summary>Would anybody get it now? A call for one ally is for this very one, if there is one. Whom another one has called in this tick needs no second call.</summary>
        internal static bool Reaches(BattleContext ctx, UnitState source, EffectConfig effect, UnitState? ally)
        {
            if (effect.Stage > source.Stance.Stage) return false;
            if (ally != null && effect.Kind == EffectKind.Revive && effect.Target == EffectTarget.LowestHealthAlly) return CanGet(ally, effect);
            foreach (UnitState unit in ctx.State.Units)
                if (IsMeant(effect.Target, source, unit) && CanGet(unit, effect) && (effect.Kind != EffectKind.Revive || unit.ReviveHealth <= 0)
                    && !StanceFlow.IsForNothing(unit, effect) && ConditionFlow.Comes(source, unit, source, effect)
                    && (effect.Kind != EffectKind.ItemsReady || ItemClock.CanMakeReady(ctx, unit))) return true;
            return false;
        }

        private static void Give(BattleContext ctx, UnitState source, UnitState target, UnitState aimedAt, EffectConfig effect)
        {
            if (!CanGet(target, effect) || !ConditionFlow.Comes(source, target, aimedAt, effect)) return;
            ConditionFlow.Came(source, effect);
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
                case EffectKind.Stance: StanceFlow.Start(ctx, target, effect); break;
                case EffectKind.StanceUp: StanceFlow.Raise(ctx, target); break;
                case EffectKind.SpendHealth: SpendHealth(ctx, source, target, effect); break;
                case EffectKind.ItemsReady: ItemClock.MakeReady(ctx, target); break;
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
            if (!IsOfItsKind(unit, effect)) return false;
            return effect.Kind == EffectKind.Revive ? unit.Present && !unit.Targetable : unit.Targetable;
        }

        internal static bool IsOfItsKind(UnitState unit, EffectConfig effect) =>
            (!(effect.OnlyElement is { } element) || unit.Config.Element == element) && (!(effect.OnlyRace is { } race) || unit.Config.Race == race);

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

        /// <summary>It can only bring somebody back, and there is nobody, or somebody else is about to do it. Or it is only for a state that it would not change. Auto play waits then.</summary>
        internal static bool IsForNobody(BattleContext ctx, UnitState source, ActionConfig action)
        {
            if (StanceFlow.IsWasted(source, action)) return true;
            if (!action.OnlyRevives || FindsSomebody(ctx, source, action.Effects)) return false;
            foreach (HitConfig hit in action.Hits)
                if (FindsSomebody(ctx, source, hit.Effects)) return false;
            return true;
        }

        private static bool FindsSomebody(BattleContext ctx, UnitState source, EffectConfig[] effects)
        {
            foreach (EffectConfig effect in effects)
            {
                if (effect.Kind != EffectKind.Revive || effect.Stage > source.Stance.Stage) continue;
                int waiting = 0;
                foreach (UnitState unit in ctx.State.Units)
                    if (unit.Side == source.Side && CanGet(unit, effect) && !IsComingBack(ctx, unit)) waiting++;
                if (waiting > 0 && waiting > OnesChosenLater(ctx, source, effect)) return true;
            }

            return false;
        }

        /// <summary>Somebody's revive for exactly this one is on its way: for the whole team, or for the ally the player chose.</summary>
        private static bool IsComingBack(BattleContext ctx, UnitState fallen)
        {
            foreach (UnitState helper in ctx.State.Units)
            {
                if (helper.Side != fallen.Side) continue;
                for (int i = 0; ReviveUnderWay(helper, i, out EffectConfig? revive); i++)
                {
                    if (revive == null || !CanGet(fallen, revive)) continue;
                    if (revive.Target == EffectTarget.LowestHealthAlly && helper.Action.Ally != fallen.Index) continue;
                    return true; // also one for all others: whoever does something stands, so he is not the fallen one himself
                }
            }

            return false;
        }

        /// <summary>How many revives for one ally are on their way that choose him only when they land.</summary>
        private static int OnesChosenLater(BattleContext ctx, UnitState source, EffectConfig wanted)
        {
            int ones = 0;
            foreach (UnitState helper in ctx.State.Units)
            {
                if (helper.Side != source.Side) continue;
                for (int i = 0; ReviveUnderWay(helper, i, out EffectConfig? revive); i++)
                {
                    if (revive == null || revive.Target != EffectTarget.LowestHealthAlly) continue;
                    if (helper.Action.Ally != ActionState.NoTarget && CanGet(ctx.State.Units[helper.Action.Ally], revive)) continue;
                    foreach (UnitState unit in ctx.State.Units)
                    {
                        if (unit.Side != source.Side || !CanGet(unit, wanted) || !CanGet(unit, revive) || IsComingBack(ctx, unit)) continue;
                        ones++;
                        break;
                    }
                }
            }

            return ones;
        }

        /// <summary>
        /// Goes through the effects that a running action still has to bring, those of the action first. False: there are no more.
        /// Null: this one brings nobody back. Whoever is stunned has already lost his action.
        /// </summary>
        private static bool ReviveUnderWay(UnitState helper, int place, out EffectConfig? revive)
        {
            revive = null;
            ActionState action = helper.Action;
            if (action.Phase == ActionPhase.None || !helper.CanAct || !(helper.RunningAction is { } config)) return false;
            EffectConfig[] effects = config.Effects;
            for (int hit = 0; place >= effects.Length; hit++)
            {
                if (hit >= config.Hits.Length) return false;
                place -= effects.Length;
                effects = config.Hits[hit].Effects;
                if (hit < action.NextHit && place < effects.Length) return true;
            }

            if ((effects != config.Effects || !action.EffectsDone) && effects[place].Kind == EffectKind.Revive && effects[place].Stage <= helper.Stance.Stage) revive = effects[place];
            return true;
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
                // Another revive of this very tick has him already. The next one is for the next one.
                if (effect.Kind == EffectKind.Revive && unit.ReviveHealth > 0) continue;
                if (lowest == null || unit.Health * lowest.MaxHealth < lowest.Health * unit.MaxHealth) lowest = unit;
            }

            return lowest;
        }
    }
}
