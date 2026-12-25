using System;

namespace Game.Sim
{
    /// <summary>Arts of different players soon after each other hit harder. Only time breaks a chain: no wave, no Continue, no fall.</summary>
    internal static class ArtsChainFlow
    {
        /// <summary>The unit begins to perform this very action. Two in one tick come here in the order of the units.</summary>
        public static void Begin(BattleContext ctx, UnitState unit, ActionConfig action)
        {
            FlowRules rules = ctx.Config.Flow;
            if (rules.ArtsChainTicks == 0 || rules.ArtsChainStepBp == 0 || unit.Side != Side.Players) return;
            if (action.Slot < ActionSlot.Arts || action.Slot > ActionSlot.SuperArts) return;

            BattleState state = ctx.State;
            int player = unit.Setup.PlayerSlot;
            bool inTime = state.ArtsChainTick > 0 && ctx.Tick - state.ArtsChainTick <= rules.ArtsChainTicks;
            // More of the same player: no link, and no more time for the others either.
            if (inTime && player == state.ArtsChainPlayer) return;
            state.ArtsChainPlayer = player;
            state.ArtsChainTick = ctx.Tick;
            state.ArtsChainLinks = inTime ? state.ArtsChainLinks + 1 : 0;
            if (!inTime) return;

            unit.Action.ArtsChainBp = (int)Math.Min(rules.ArtsChainMaxBp, (long)state.ArtsChainLinks * rules.ArtsChainStepBp);
            ctx.Emit(new BattleEvent(BattleEventType.ArtsChained, unit.Index, unit.Action.Target)
            {
                ActionId = action.Id,
                ActionSerial = unit.Action.Serial,
                Amount = state.ArtsChainLinks,
                Extra = unit.Action.ArtsChainBp,
            });
        }

        public static void CheckRules(FlowRules rules)
        {
            if (rules.ArtsChainTicks < 0 || rules.ArtsChainStepBp < 0 || rules.ArtsChainMaxBp < rules.ArtsChainStepBp)
                throw new ArgumentException("Arts Chain: no value may be under 0, and the step not above the limit.", nameof(rules));
        }
    }
}
