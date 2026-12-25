namespace Game.Sim
{
    // PLACEHOLDER until T-013: every hit does 1.
    public sealed class DamageModule : BattleModule, IDamage
    {
        public DamageResult Calculate(
            BattleContext ctx, UnitState source, UnitState target, ActionConfig action, HitConfig hit) =>
            new DamageResult(1, target.Break.IsBroken ? HitFlags.TargetBroken : HitFlags.None);

        public long AttackPowerMilli(BattleContext ctx, UnitState unit) => SimInfo.Milli;
    }
}
