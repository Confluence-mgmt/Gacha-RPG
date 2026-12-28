using System;

namespace Game.Sim
{
    /// <summary>Step 10. First everybody at 0 falls, then everybody who was called back stands up, then come the moments of a fall.</summary>
    public sealed class DeathStep : IDeathStep
    {
        private readonly RefList<int> _fallen = new RefList<int>(8);

        public void ResolveDeaths(BattleContext ctx)
        {
            _fallen.Clear();
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.Present || !unit.Alive || unit.Health > 0) continue;
                unit.Alive = false;
                ctx.Modules.Actions.Cancel(ctx, unit, CancelReason.Down);
                StanceFlow.End(ctx, unit);
                ctx.Modules.OnDeath(ctx, unit);
                ctx.Emit(new BattleEvent(BattleEventType.UnitDied, BattleEvent.NoUnit, unit.Index));
                _fallen.Add(unit.Index);
            }

            StandUpCalled(ctx);
            if (_fallen.Count > 0) MomentFlow.AfterFalls(ctx, _fallen);
        }

        /// <summary>Everybody with ReviveHealth who is down.</summary>
        internal static void StandUpCalled(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
            {
                if (unit.ReviveHealth <= 0) continue;
                long health = Math.Min(unit.ReviveHealth, unit.MaxHealth);
                unit.ReviveHealth = 0;
                if (unit.Present && !unit.Alive) StandUp(ctx, unit, health);
            }
        }

        internal static void StandUp(BattleContext ctx, UnitState unit, long health)
        {
            unit.Alive = true;
            unit.Health = health;
            ctx.Modules.OnRevive(ctx, unit);
            ctx.Emit(new BattleEvent(BattleEventType.UnitRevived, BattleEvent.NoUnit, unit.Index) { Amount = health });
        }
    }
}
