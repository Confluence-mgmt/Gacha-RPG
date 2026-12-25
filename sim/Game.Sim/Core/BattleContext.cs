using System;

namespace Game.Sim
{
    /// <summary>
    /// What every step and module gets: the state, the rules, the random streams, the events and the other modules.
    /// Everything that must survive to the next tick lives in <see cref="State"/>, nothing here.
    /// </summary>
    public sealed class BattleContext
    {
        public BattleContext(BattleConfig config, BattleSetup setup, BattleState state, BattleModules modules)
        {
            Config = config;
            Setup = setup;
            State = state;
            Modules = modules;
        }

        public BattleConfig Config { get; }
        public BattleSetup Setup { get; }
        public BattleState State { get; }
        public BattleModules Modules { get; }
        public EventLog Events { get; } = new EventLog();
        public RngStreams Rng => State.Rng;
        public int Tick => State.Tick;

        /// <summary>The inputs of this tick. Only step 1 reads them.</summary>
        public BattleInput[] Inputs { get; private set; } = Array.Empty<BattleInput>();
        public int InputCount { get; private set; }

        /// <summary>Hits and effects of actions whose moment came in this tick, by unit index. Step 5 writes, step 6 reads.</summary>
        public RefList<PendingHit> PendingHits { get; } = new RefList<PendingHit>(32);

        /// <summary>Hits that reached somebody in this tick, in order. Step 6 writes, step 7 reads.</summary>
        public RefList<LandedHit> LandedHits { get; } = new RefList<LandedHit>(32);

        public void Emit(in BattleEvent item) => Events.Add(new BattleEvent(item, State.Tick));

        internal void BeginTick(ReadOnlySpan<BattleInput> inputs)
        {
            Events.Clear();
            PendingHits.Clear();
            LandedHits.Clear();
            if (Inputs.Length < inputs.Length) Inputs = new BattleInput[inputs.Length];
            inputs.CopyTo(Inputs);
            InputCount = inputs.Length;
        }
    }
}
