namespace Game.Sim
{
    /// <summary>The Arts gauge and the yellow orbs. Folder Gauge. Amounts are 1/1000 of a gauge point.</summary>
    public interface IGauge : IBattleModule, IEtherStep, IGaugeGainStep
    {
        /// <summary>Gives gauge at once, up to the most the unit can hold.</summary>
        void Gain(BattleContext ctx, UnitState source, UnitState target, long amountMilli);

        /// <summary>Takes gauge for an action. False, and nothing taken, when there is not enough.</summary>
        bool TrySpend(BattleContext ctx, UnitState unit, long amountMilli);

        /// <summary>Gives back what <see cref="TrySpend"/> took, without any bonus.</summary>
        void GiveBack(BattleContext ctx, UnitState unit, long amountMilli);

        /// <summary>Starts a <see cref="EffectKind.GaugePerSecond"/> effect on a unit. The category rules decide who counts.
        /// It pays when Ticks.PaysSecond says so.</summary>
        void AddGenerator(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect);
    }
}
