namespace Game.Sim
{
    /// <summary>
    /// Status effects, buffs, barriers, cover, taunt and healing. Folder Status. It alone writes UnitState.Stats: after
    /// every change the sheet holds the unit's BaseStats plus all running buffs.
    /// </summary>
    public interface IStatus : IBattleModule
    {
        /// <summary>Part of step 8, first. Damage and healing over time (Ticks.PaysSecond), then the end of what ran out. Damage over
        /// time asks IBreak.AllowsDamage with null before it takes health.</summary>
        void AdvanceStatusTimers(BattleContext ctx);

        /// <summary>
        /// Ailment, StatBuff, Barrier, Cover, Taunt, Heal and Cleanse. For an ailment it rolls ChanceBp
        /// minus resistance on Rng.Status, and from 10,000 up it rolls nothing. For all others the flow has rolled already.
        /// </summary>
        void Apply(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect);

        /// <summary>Does this hit go wide because the source is blind? Draws from Rng.Status only when it is.</summary>
        bool RollMiss(BattleContext ctx, UnitState source);

        /// <summary>Who takes a hit that was meant for this unit: its defender, or itself.</summary>
        UnitState RedirectHit(BattleContext ctx, UnitState target);

        /// <summary>Lets the barriers take what they can. Returns the damage that goes through.</summary>
        long AbsorbWithBarrier(BattleContext ctx, UnitState target, long amount);

        /// <summary>
        /// Heals the unit for what its hits of this tick have done, all together, up to StatusRules.HealByDamageMaxBp for the whole action. Once for a unit in a
        /// tick, when all hits have landed: who is at 0 health by then gets nothing.
        /// </summary>
        /// <param name="shareBp">The share of the damage that comes back, in 1/10,000 of a point.</param>
        void HealByDamage(BattleContext ctx, UnitState unit, long shareBp);
    }
}
