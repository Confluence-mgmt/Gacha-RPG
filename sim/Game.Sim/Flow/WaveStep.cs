namespace Game.Sim
{
    /// <summary>Step 11. The last wave down is a victory, even when the players fell in the same tick. Then the clock of the items.</summary>
    public sealed class WaveStep : IWaveStep
    {
        public void CheckWaveEnd(BattleContext ctx)
        {
            BattleState state = ctx.State;
            bool waveDown = AllDown(state, Side.Enemies);
            bool lastWave = state.Wave == state.WaveCount - 1;
            int limit = ctx.Config.Flow.TimeLimitTicks;

            if (waveDown && lastWave) End(ctx, BattleOutcome.Victory);
            else if (AllDown(state, Side.Players) || (limit > 0 && state.Tick - state.ClockStart >= limit)) End(ctx, BattleOutcome.Defeat);
            else if (waveDown)
            {
                ctx.Emit(new BattleEvent(BattleEventType.WaveCleared) { Kind = state.Wave });
                WaveFlow.StartWave(ctx, state.Wave + 1);
            }

            ItemClock.Advance(ctx);
        }

        private static void End(BattleContext ctx, BattleOutcome outcome)
        {
            ctx.State.Outcome = outcome;
            ctx.Emit(new BattleEvent(BattleEventType.BattleEnded) { Kind = (int)outcome });
        }

        private static bool AllDown(BattleState state, Side side)
        {
            foreach (UnitState unit in state.Units)
                if (unit.Present && unit.Alive && unit.Side == side) return false;
            return true;
        }
    }
}
