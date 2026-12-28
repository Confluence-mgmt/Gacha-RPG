namespace Game.Sim
{
    /// <summary>Step 8. The states of the units, because passives go with them. Then status, because the end of a stun and a new one both matter to the boss gauge.</summary>
    public sealed class TimerStep : ITimerStep
    {
        public void AdvanceTimers(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
                if (unit.Present && unit.Stance.Stage > 0) StanceFlow.AdvanceTimer(ctx, unit);
            ctx.Modules.Status.AdvanceStatusTimers(ctx);
            ctx.Modules.Break.AdvanceBreakTimers(ctx);
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.Present || !unit.Action.IsAnyReadyIn(ctx.Tick)) continue;
                for (int slot = (int)ActionSlot.Skill; slot < ActionState.Slots; slot++)
                    if (unit.Action.ReadyAt((ActionSlot)slot) == ctx.Tick && HasCooldown(unit, (ActionSlot)slot))
                        ctx.Emit(new BattleEvent(BattleEventType.CooldownReady, unit.Index) { Kind = slot });
            }
        }

        // Arts cost gauge and are ready again in the tick they start. That is no end of a cooldown.
        private static bool HasCooldown(UnitState unit, ActionSlot slot) => unit.ActionIn(slot) is { CooldownTicks: > 0 };
    }
}
