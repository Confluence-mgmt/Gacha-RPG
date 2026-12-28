using System;

namespace Game.Sim
{
    /// <summary>
    /// The cooldowns of the three items of a unit. 35% faster means that 1.35 seconds of them pass in one. ReadyAt always says when the item is ready
    /// if nothing makes it faster from now on, so everybody who reads it may go on as before. The skill has no part in it.
    /// </summary>
    public static class ItemClock
    {
        /// <summary>How much faster this item cools down now, in basis points: what holds for all items and what holds for its kind, up to the most.</summary>
        public static long FasterBp(FlowRules rules, UnitState unit, ActionSlot slot)
        {
            if (rules.ItemSpeedUpMaxBp <= 0 || !(unit.Config.ActionIn(slot) is { } item)) return 0;
            long sum = unit.Stats[StatKind.ItemSpeedUp];
            if (item.ItemType != ItemType.None) sum += unit.Stats[StatKinds.ItemSpeedUp(item.ItemType)];
            return Math.Clamp(sum, 0, rules.ItemSpeedUpMaxBp);
        }

        /// <summary>
        /// The end of step 11, when everything that begins or ends in this tick has: what the next tick is worth more than one. So a buff of 20 seconds
        /// counts for exactly 600 ticks, in whatever step it came.
        /// </summary>
        internal static void Advance(BattleContext ctx)
        {
            if (ctx.Config.Flow.ItemSpeedUpMaxBp <= 0) return;
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.Present) continue;
                for (ActionSlot slot = ActionSlot.Equip1; slot <= ActionSlot.Equip3; slot++)
                {
                    if (IsWaiting(ctx, unit, slot)) Advance(unit.Action, slot, FasterBp(ctx.Config.Flow, unit, slot), ctx.Tick + 1);
                    else if (unit.Action.AheadBp(slot) != 0) unit.Action.SetReadyAt(slot, unit.Action.ReadyAt(slot)); // the part of a tick is of no use any more
                }
            }
        }

        /// <summary>Whole ticks come off ReadyAt, the rest is kept for the next one. Nothing is rounded away.</summary>
        private static void Advance(ActionState action, ActionSlot slot, long fasterBp, int next)
        {
            if (fasterBp == 0) return;
            long ahead = action.AheadBp(slot) + fasterBp;
            long readyAt = action.ReadyAt(slot) - (ahead / SimInfo.FullBp);
            if (readyAt > next) action.SetReadyAt(slot, (int)readyAt, (int)(ahead % SimInfo.FullBp));
            else action.SetReadyAt(slot, next);
        }

        /// <summary>Would <see cref="MakeReady"/> do anything now?</summary>
        internal static bool CanMakeReady(BattleContext ctx, UnitState unit) => !unit.Action.ItemsWereReadied
            && (IsWaiting(ctx, unit, ActionSlot.Equip1) || IsWaiting(ctx, unit, ActionSlot.Equip2) || IsWaiting(ctx, unit, ActionSlot.Equip3));

        /// <summary>From the next tick on. The one time in the fight is spent only when an item was waiting.</summary>
        internal static void MakeReady(BattleContext ctx, UnitState unit)
        {
            if (!CanMakeReady(ctx, unit)) return;
            unit.Action.ItemsWereReadied = true;
            for (ActionSlot slot = ActionSlot.Equip1; slot <= ActionSlot.Equip3; slot++)
                if (IsWaiting(ctx, unit, slot)) unit.Action.SetReadyAt(slot, ctx.Tick + 1);
        }

        /// <summary>It is not ready in the next tick. One that can be used once in a fight waits for nothing.</summary>
        private static bool IsWaiting(BattleContext ctx, UnitState unit, ActionSlot slot) =>
            unit.Action.ReadyAt(slot) > ctx.Tick + 1 && unit.Action.ReadyAt(slot) != SimInfo.Forever;
    }
}
