using System;
using Game.Sim;

namespace Game.BattleOverlay
{
    /// <summary>
    /// Would the sim take this input now? The same questions as in Game.Sim's ActionFlow.Check, so that a button can say it before the tap. It
    /// decides nothing: the sim asks again, and a test compares the two for every tick of a fight.
    /// </summary>
    public static class Readiness
    {
        private static readonly ActionSlot[] ArtsSlots = { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts };

        /// <param name="tick">The next one: the input is played in it.</param>
        public static ActionRefusal Of(UnitState unit, ActionSlot slot, int tick, bool skillCancelsBasic)
        {
            var action = unit.Config.ActionIn(slot);
            if (action == null) return ActionRefusal.NoSuchAction;
            if (!unit.Targetable) return ActionRefusal.UnitDown;
            if (!unit.CanAct) return ActionRefusal.CannotAct;
            if (slot == ActionSlot.Skill && unit.Status.Has(StatusKind.Seal)) return ActionRefusal.Sealed;
            if (slot >= ActionSlot.Equip1 && slot <= ActionSlot.Equip3 && unit.Status.Has(StatusKind.Curse)) return ActionRefusal.Cursed;
            var phase = unit.Action.Phase;
            if (phase != ActionPhase.None && unit.Action.Slot != ActionSlot.Basic) return ActionRefusal.Busy;
            if (slot == ActionSlot.Skill && phase == ActionPhase.Performing && !skillCancelsBasic) return ActionRefusal.Busy;
            if (tick < unit.Action.ReadyAt(slot)) return ActionRefusal.OnCooldown;
            return unit.Gauge.Milli < action.GaugeCostMilli ? ActionRefusal.NotEnoughGauge : ActionRefusal.None;
        }

        /// <summary>The ticks that an item still waits if it goes on as fast as now. Forever: it does not come back.</summary>
        public static float RestOf(UnitState unit, ActionSlot slot, FlowRules rules, float tick)
        {
            var readyAt = unit.Action.ReadyAt(slot);
            if (readyAt == SimInfo.Forever) return SimInfo.Forever;
            var left = readyAt - tick - (float)unit.Action.AheadBp(slot) / SimInfo.FullBp;
            return Math.Max(0, left) * SimInfo.FullBp / (SimInfo.FullBp + ItemClock.FasterBp(rules, unit, slot));
        }

        /// <summary>The slot of the Arts for one, two or three flicks.</summary>
        public static ActionSlot Arts(int level) => ArtsSlots[level - 1];

        /// <summary>How many flicks the gauge pays for: 0 to 3. A level that the unit does not know ends the row.</summary>
        public static int ArtsLevel(UnitState unit)
        {
            var level = 0;
            while (level < ArtsSlots.Length && unit.Config.ActionIn(ArtsSlots[level]) is { } arts && unit.Gauge.Milli >= arts.GaugeCostMilli) level++;
            return level;
        }

        /// <summary>The player may choose which ally gets it.</summary>
        public static bool IsForOneAlly(ActionConfig action) => IsFor(action, null);

        /// <summary>It does something for this ally now.</summary>
        public static bool IsFor(ActionConfig action, UnitState? ally)
        {
            foreach (var effect in action.Effects)
                if (IsFor(effect, ally)) return true;
            foreach (var hit in action.Hits)
                foreach (var effect in hit.Effects)
                    if (IsFor(effect, ally)) return true;
            return false;
        }

        private static bool IsFor(EffectConfig effect, UnitState? ally)
        {
            if (effect.Target != EffectTarget.LowestHealthAlly) return false;
            if (ally == null) return true;
            if (effect.OnlyElement is { } element && ally.Config.Element != element) return false;
            if (effect.OnlyRace is { } race && ally.Config.Race != race) return false;
            return effect.Kind == EffectKind.Revive ? ally.Present && !ally.Targetable : ally.Targetable;
        }
    }
}
