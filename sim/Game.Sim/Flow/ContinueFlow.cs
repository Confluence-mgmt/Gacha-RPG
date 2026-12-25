using System;

namespace Game.Sim
{
    /// <summary>Going on after a defeat, in the tick after it. The wave, the enemies and everybody's gauge stay as they were.</summary>
    internal static class ContinueFlow
    {
        /// <summary>Read before the tick goes up: an input of a player who is in this battle, for the next tick, after a defeat.</summary>
        public static bool IsAsked(BattleContext ctx)
        {
            if (ctx.State.Outcome != BattleOutcome.Defeat) return false;
            for (int i = 0; i < ctx.InputCount; i++)
                if (ctx.Inputs[i].Action == InputAction.Continue && ctx.Inputs[i].Tick == ctx.Tick + 1 && IsPlaying(ctx, ctx.Inputs[i].PlayerSlot))
                    return true;
            return false;
        }

        /// <summary>Did the battle go on in this very tick?</summary>
        public static bool IsNow(BattleState state) => state.Continues > 0 && state.ClockStart == state.Tick;

        public static bool IsPlaying(BattleContext ctx, int playerSlot)
        {
            for (int i = 0; i < ctx.State.PlayerCount; i++)
                if (ctx.State.Units[i].Setup.PlayerSlot == playerSlot) return true;
            return false;
        }

        public static void Continue(BattleContext ctx)
        {
            BattleState state = ctx.State;
            FlowRules rules = ctx.Config.Flow;
            state.Outcome = BattleOutcome.Running;
            state.Continues++;
            state.BonusGoalsFailed |= rules.ContinueFailsBonusGoals;
            state.ClockStart = state.Tick;
            ctx.Emit(new BattleEvent(BattleEventType.BattleContinued) { Amount = state.Continues });
            for (int i = 0; i < state.PlayerCount; i++)
            {
                UnitState unit = state.Units[i];
                long health = Math.Clamp(EffectFlow.ShareOf(unit.MaxHealth, rules.ContinueHealBp), 1, unit.MaxHealth);
                if (!unit.Alive) DeathStep.StandUp(ctx, unit, health);
                else if (unit.Health < health)
                {
                    // Only after a battle that was lost by time.
                    long healed = health - unit.Health;
                    unit.Health = health;
                    ctx.Emit(new BattleEvent(BattleEventType.Healed, BattleEvent.NoUnit, unit.Index) { Amount = healed, Extra = healed });
                }
            }
        }
    }
}
