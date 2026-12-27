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

        /// <summary>
        /// A boss arrives with a shorter bar: takes this share of the whole one, once in a fight for each boss, and leaves at least 1.
        /// Bonuses to break damage do not count.
        /// </summary>
        void CutBar(BattleContext ctx, UnitState source, UnitState target, long shareBp);

        /// <summary>
        /// False for a puzzle boss that does not take this damage now. A hit still does its break damage. Asked before every
        /// loss of health: by step 6 for hits, by the status module for damage over time.
        /// </summary>
        /// <param name="type">
        /// Null for damage over time, which is of no kind. A boss that takes damage only while Broken takes it only then; a boss
        /// that takes one kind of damage never takes it.
        /// </param>
        bool AllowsDamage(BattleContext ctx, UnitState target, DamageType? type);
    }
}
