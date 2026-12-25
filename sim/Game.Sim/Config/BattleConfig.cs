namespace Game.Sim
{
    /// <summary>
    /// The rules of combat, filled from /config by whoever starts the battle. No rule has a default other than 0: a
    /// number that is missing is missing, not guessed. Each module keeps its own rules in its own folder.
    /// </summary>
    public sealed record BattleConfig
    {
        public MovementRules Movement { get; init; } = new MovementRules();
        public DamageRules Damage { get; init; } = new DamageRules();
        public GaugeRules Gauge { get; init; } = new GaugeRules();
        public BreakRules Break { get; init; } = new BreakRules();
        public StatusRules Status { get; init; } = new StatusRules();
        public AutoRules Auto { get; init; } = new AutoRules();
        public FlowRules Flow { get; init; } = new FlowRules();
    }
}
