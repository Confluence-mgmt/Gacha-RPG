using System;

namespace Game.Sim
{
    /// <summary>One battle. The same config, setup, seed and inputs give the same battle on every device.</summary>
    public sealed class Battle
    {
        private readonly BattleContext _context;
        private readonly BattleSteps _steps;

        private Battle(BattleContext context, BattleSteps steps)
        {
            _context = context;
            _steps = steps;
        }

        /// <summary>For drawing and for reading. Nobody outside the sim changes it.</summary>
        public BattleState State => _context.State;

        /// <summary>The events of the last Step. Right after Create: those of the start.</summary>
        public EventLog Events => _context.Events;

        /// <param name="modules">Left out: the real ones. Tests put their own in.</param>
        /// <param name="steps">Left out: the real ones, made from <paramref name="modules"/>.</param>
        public static Battle Create(
            BattleConfig config, BattleSetup setup, ulong seed, BattleModules? modules = null, BattleSteps? steps = null)
        {
            modules ??= new BattleModules();
            var context = new BattleContext(config, setup, new BattleState(setup, seed), modules);
            var battle = new Battle(context, steps ?? new BattleSteps(modules));
            WaveFlow.StartBattle(context);
            battle._steps.Hash.HashState(context);
            return battle;
        }

        /// <summary>
        /// Plays one tick, 1/30 of a second. After the end of the battle it changes nothing, except after a defeat with a
        /// <see cref="InputAction.Continue"/>: then the same battle goes on in this tick.
        /// </summary>
        public void Step(ReadOnlySpan<BattleInput> inputs = default)
        {
            _context.BeginTick(inputs);
            bool goesOn = ContinueFlow.IsAsked(_context);
            if (State.Outcome != BattleOutcome.Running && !goesOn) return;
            State.Tick++;
            if (goesOn) ContinueFlow.Continue(_context);
            _steps.Run(_context);
        }

        /// <summary>A number that stands for the state after the last Step and after every Step before it.</summary>
        public ulong StateHash() => State.Hash;
    }
}
