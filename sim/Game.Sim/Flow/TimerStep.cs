namespace Game.Sim
{
    /// <summary>Step 8. Status first, because the end of a stun and a new one both matter to the boss gauge.</summary>
    public sealed class TimerStep : ITimerStep
    {
        public void AdvanceTimers(BattleContext ctx)
        {
            ctx.Modules.Status.AdvanceStatusTimers(ctx);
            ctx.Modules.Break.AdvanceBreakTimers(ctx);
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.Present) continue;
                for (int slot = (int)ActionSlot.Skill; slot < ActionState.Slots; slot++)
                    if (unit.Action.ReadyAt((ActionSlot)slot) == ctx.Tick)
                        ctx.Emit(new BattleEvent(BattleEventType.CooldownReady, unit.Index) { Kind = slot });
            }
        }
    }
}
