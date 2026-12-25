namespace Game.Sim
{
    // PLACEHOLDER until T-014: the gauge stays empty.
    public sealed class GaugeModule : BattleModule, IGauge
    {
        public void DropEther(BattleContext ctx) { }

        public void GainPerSecond(BattleContext ctx) { }

        public void Gain(BattleContext ctx, UnitState source, UnitState target, long amountMilli) { }

        public bool TrySpend(BattleContext ctx, UnitState unit, long amountMilli)
        {
            if (unit.Gauge.Milli < amountMilli) return false;
            unit.Gauge.Milli -= amountMilli;
            return true;
        }

        public void AddGenerator(BattleContext ctx, UnitState source, UnitState target, EffectConfig effect) { }
    }
}
