namespace Game.Sim
{
    /// <summary>
    /// The modules of a battle. Each has a real one as default; a test swaps in its own:
    /// <c>new BattleModules { Status = new FakeStatus() }</c>. Modules keep nothing between ticks: state goes into
    /// <see cref="BattleState"/>, where it is hashed.
    /// </summary>
    public sealed class BattleModules
    {
        public IMovement Movement { get; init; } = new MovementModule();
        public IDamage Damage { get; init; } = new DamageModule();
        public IGauge Gauge { get; init; } = new GaugeModule();
        public IBreak Break { get; init; } = new BreakModule();
        public IStatus Status { get; init; } = new StatusModule();
        public IAuto Auto { get; init; } = new AutoModule();
        public IActions Actions { get; init; } = new ActionFlow();
        public IEffects Effects { get; init; } = new EffectFlow();

        // The hooks run in this order, always.
        public void OnBattleStart(BattleContext ctx)
        {
            Movement.OnBattleStart(ctx);
            Damage.OnBattleStart(ctx);
            Gauge.OnBattleStart(ctx);
            Break.OnBattleStart(ctx);
            Status.OnBattleStart(ctx);
            Auto.OnBattleStart(ctx);
        }

        public void OnWaveStart(BattleContext ctx)
        {
            Movement.OnWaveStart(ctx);
            Damage.OnWaveStart(ctx);
            Gauge.OnWaveStart(ctx);
            Break.OnWaveStart(ctx);
            Status.OnWaveStart(ctx);
            Auto.OnWaveStart(ctx);
        }

        public void OnDeath(BattleContext ctx, UnitState unit)
        {
            Movement.OnDeath(ctx, unit);
            Damage.OnDeath(ctx, unit);
            Gauge.OnDeath(ctx, unit);
            Break.OnDeath(ctx, unit);
            Status.OnDeath(ctx, unit);
            Auto.OnDeath(ctx, unit);
        }

        public void OnRevive(BattleContext ctx, UnitState unit)
        {
            Movement.OnRevive(ctx, unit);
            Damage.OnRevive(ctx, unit);
            Gauge.OnRevive(ctx, unit);
            Break.OnRevive(ctx, unit);
            Status.OnRevive(ctx, unit);
            Auto.OnRevive(ctx, unit);
        }
    }
}
