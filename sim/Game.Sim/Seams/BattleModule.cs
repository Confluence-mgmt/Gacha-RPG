namespace Game.Sim
{
    /// <summary>Moments that every module is told about.</summary>
    public interface IBattleModule
    {
        /// <summary>Once, before the first wave. State.Units already holds the enemies of all waves: prepare them all.</summary>
        void OnBattleStart(BattleContext ctx);

        /// <summary>The enemies of State.Wave are Present now. Also called for the first wave.</summary>
        void OnWaveStart(BattleContext ctx);

        /// <summary>
        /// The unit fell, in step 10. End every effect on it, except those with EffectConfig.SurvivesDeath: they stay, do
        /// nothing while it is down, and work again from OnRevive on. Nobody gives them a second time.
        /// </summary>
        void OnDeath(BattleContext ctx, UnitState unit);

        /// <summary>The unit is back with its new health, in step 10. What survived its fall works again.</summary>
        void OnRevive(BattleContext ctx, UnitState unit);
    }

    /// <summary>Base of a module: override only the moments you need.</summary>
    public abstract class BattleModule : IBattleModule
    {
        public virtual void OnBattleStart(BattleContext ctx) { }
        public virtual void OnWaveStart(BattleContext ctx) { }
        public virtual void OnDeath(BattleContext ctx, UnitState unit) { }
        public virtual void OnRevive(BattleContext ctx, UnitState unit) { }
    }
}
