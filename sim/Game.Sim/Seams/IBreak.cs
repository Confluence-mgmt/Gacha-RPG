namespace Game.Sim
{
    /// <summary>The break bar and the boss's five orbs. Folder Break.</summary>
    public interface IBreak : IBattleModule
    {
        /// <summary>
        /// Part of step 3, before enemies choose. Fills orbs, warns, and starts the big attack through
        /// <c>ctx.Modules.Actions.TryStart(boss, ActionSlot.BossAttack)</c>.
        /// </summary>
        void AdvanceBossGauge(BattleContext ctx);

        /// <summary>
        /// Part of step 8, after the status timers. Ends Broken, refills the bar, and empties the orbs of a boss whose
        /// Status.IsStunned became true in this tick.
        /// </summary>
        void AdvanceBreakTimers(BattleContext ctx);

        /// <summary>Takes from the bar. At 0 the unit is Broken. Does nothing to a unit without a bar or already Broken.</summary>
        void AddBreakDamage(BattleContext ctx, UnitState source, UnitState target, long amount);

        /// <summary>False for a puzzle boss that does not take this kind of damage now. The hit still does break damage.</summary>
        bool AllowsDamage(BattleContext ctx, UnitState target, DamageType type);
    }
}
