namespace Game.Sim
{
    // PLACEHOLDER until T-016: no effect does anything.
    public sealed class StatusModule : BattleModule, IStatus
    {
        public void AdvanceStatusTimers(BattleContext ctx) { }

        public void Apply(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect) { }

        public bool RollMiss(BattleContext ctx, UnitState source) => false;

        public UnitState RedirectHit(BattleContext ctx, UnitState target) => target;

        public long AbsorbWithBarrier(BattleContext ctx, UnitState target, long amount) => amount;
    }
}
