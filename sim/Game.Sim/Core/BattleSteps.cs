namespace Game.Sim
{
    /// <summary>The 12 steps of a tick, in the order of section 4.3 of the spec. Only <see cref="Run"/> knows the order.</summary>
    public sealed class BattleSteps
    {
        public BattleSteps(BattleModules modules)
        {
            Inputs = new InputStep();
            Auto = modules.Auto;
            EnemyChoices = new EnemyStep();
            Movement = modules.Movement;
            Actions = new ActionStep();
            Damage = new ResolveStep();
            Ether = modules.Gauge;
            Timers = new TimerStep();
            GaugeGain = modules.Gauge;
            Deaths = new DeathStep();
            WaveEnd = new WaveStep();
            Hash = new HashStep();
        }

        public IInputStep Inputs { get; init; }
        public IAutoStep Auto { get; init; }
        public IEnemyStep EnemyChoices { get; init; }
        public IMovementStep Movement { get; init; }
        public IActionStep Actions { get; init; }
        public IDamageStep Damage { get; init; }
        public IEtherStep Ether { get; init; }
        public ITimerStep Timers { get; init; }
        public IGaugeGainStep GaugeGain { get; init; }
        public IDeathStep Deaths { get; init; }
        public IWaveStep WaveEnd { get; init; }
        public IHashStep Hash { get; init; }

        public void Run(BattleContext ctx)
        {
            Inputs.ApplyInputs(ctx);
            Auto.ApplyAutoRules(ctx);
            EnemyChoices.ChooseForEnemies(ctx);
            Movement.MoveUnits(ctx);
            Actions.AdvanceActions(ctx);
            Damage.ResolveHits(ctx);
            Ether.DropEther(ctx);
            Timers.AdvanceTimers(ctx);
            GaugeGain.GainPerSecond(ctx);
            Deaths.ResolveDeaths(ctx);
            WaveEnd.CheckWaveEnd(ctx);
            Hash.HashState(ctx);
        }
    }
}
