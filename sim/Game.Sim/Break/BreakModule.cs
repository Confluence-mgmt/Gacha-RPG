namespace Game.Sim
{
    // PLACEHOLDER until T-015: nothing breaks, bosses have no big attack.
    public sealed class BreakModule : BattleModule, IBreak
    {
        public void AdvanceBossGauge(BattleContext ctx) { }

        public void AdvanceBreakTimers(BattleContext ctx) { }

        public void AddBreakDamage(BattleContext ctx, UnitState source, UnitState target, long amount) { }

        public bool AllowsDamage(BattleContext ctx, UnitState target, DamageType? type) => true;
    }
}
