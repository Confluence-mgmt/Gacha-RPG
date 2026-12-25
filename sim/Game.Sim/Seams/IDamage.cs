namespace Game.Sim
{
    public readonly struct DamageResult
    {
        public DamageResult(long amount, HitFlags flags)
        {
            Amount = amount;
            Flags = flags;
        }

        /// <summary>Whole damage, at least 1, before cover, barrier and immunity.</summary>
        public long Amount { get; }

        /// <summary>Critical, SuperCritical, ElementStrong, ElementWeak, TargetBroken.</summary>
        public HitFlags Flags { get; }
    }

    /// <summary>The damage formula. Folder Damage. It changes no unit; it only draws from Rng.Crit.</summary>
    public interface IDamage : IBattleModule
    {
        /// <summary>
        /// One hit on one target. Reads Stats of both, Break.IsBroken of the target, the element and type of the ACTION, and
        /// Setup.ContentBp and Action.ArtsChainBp of the source, who is still in this action.
        /// </summary>
        DamageResult Calculate(BattleContext ctx, UnitState source, UnitState target, ActionConfig action, HitConfig hit);

        /// <summary>"attack" of the formula in 1/1000: what 100% of this unit's attack is worth now. For poison, burn, healing.</summary>
        long AttackPowerMilli(BattleContext ctx, UnitState unit);
    }
}
