namespace Game.Sim
{
    // PLACEHOLDER until T-017: settings are kept, nobody acts by them.
    public sealed class AutoModule : BattleModule, IAuto
    {
        public void ApplyAutoRules(BattleContext ctx) { }

        public void SetMode(BattleContext ctx, UnitState unit, AutoSlot slot, AutoMode mode) => unit.Auto[slot] = mode;
    }
}
