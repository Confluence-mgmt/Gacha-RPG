using System;
using System.Linq;

namespace Game.Sim.Tests
{
    /// <summary>
    /// Short ways to build a battle in a test. Everything is a record: change what matters with <c>with { }</c>.
    /// </summary>
    public static class Kit
    {
        public static BattleConfig Config => new BattleConfig
        {
            Movement = MovementTestRules.Spec,
            Damage = DamageTestRules.Spec,
            Gauge = GaugeTestRules.Spec,
            Break = BreakTestRules.Spec,
            Status = StatusTestRules.Spec,
            Auto = AutoTestRules.Spec,
            Flow = new FlowRules
            {
                TimeLimitTicks = 10 * 60 * SimInfo.TicksPerSecond,
                SkillsReadyAtWaveStart = true,
                SkillCancelsBasic = true,
                ContinueHealBp = SimInfo.FullBp,
                ContinueFailsBonusGoals = true,
            },
        };

        /// <summary>One hit of 100% on the first tick, free, always ready.</summary>
        public static ActionConfig Action(ActionSlot slot, int id = 0) => new ActionConfig
        {
            Id = id == 0 ? 100 + (int)slot : id,
            Slot = slot,
            DurationTicks = 10,
            Hits = new[] { new HitConfig { RateBp = SimInfo.FullBp } },
        };

        /// <summary>A unit that does nothing by itself. Give it actions with <c>with { Actions = ... }</c>.</summary>
        public static UnitConfig Unit => new UnitConfig { Id = 1, MaxHealth = 1_000, Attack = 5_000 };

        public static UnitConfig Boss => Unit with { Id = 2, IsBoss = true, MaxHealth = 100_000, Break = new BreakSpec { BarMax = 1_000 } };

        /// <summary>Player 0 with these units, against one wave.</summary>
        public static BattleSetup Setup(UnitConfig[] players, params UnitConfig[] enemies) => new BattleSetup
        {
            Players = players.Select((unit, i) => Place(unit, 2_000, i) with { UnitSlot = i }).ToArray(),
            Waves = new[] { Wave(enemies) },
        };

        public static WaveSetup Wave(params UnitConfig[] enemies) =>
            new WaveSetup { Enemies = enemies.Select((unit, i) => Place(unit, 18_000, i)).ToArray() };

        /// <summary>
        /// The state of a battle without a running battle, for testing one module: every unit of the first wave is Present,
        /// and the OnBattleStart and OnWaveStart of the modules were called. All other modules are fakes unless given.
        /// </summary>
        public static BattleContext Context(
            BattleModules? modules = null, BattleSetup? setup = null, BattleConfig? config = null, ulong seed = 1)
        {
            setup ??= Setup(new[] { Unit, Unit, Unit, Unit }, Boss);
            var ctx = new BattleContext(config ?? Config, setup, new BattleState(setup, seed), modules ?? Fakes());
            WaveFlow.StartBattle(ctx);
            ctx.Events.Clear();
            return ctx;
        }

        /// <summary>Only fakes. Swap in the real one under test: <c>Kit.Fakes(status: new StatusModule())</c>.</summary>
        public static BattleModules Fakes(
            IMovement? movement = null, IDamage? damage = null, IGauge? gauge = null, IBreak? breaks = null,
            IStatus? status = null, IAuto? auto = null, IActions? actions = null, IEffects? effects = null) => new BattleModules
            {
                Movement = movement ?? new FakeMovement(),
                Damage = damage ?? new FakeDamage(),
                Gauge = gauge ?? new FakeGauge(),
                Break = breaks ?? new FakeBreak(),
                Status = status ?? new FakeStatus(),
                Auto = auto ?? new FakeAuto(),
                Actions = actions ?? new ActionFlow(),
                Effects = effects ?? new EffectFlow(),
            };

        /// <summary>The next tick, as Battle.Step does it before step 1.</summary>
        public static void NextTick(this BattleContext ctx, params BattleInput[] inputs)
        {
            ctx.BeginTick(inputs);
            ctx.State.Tick++;
        }

        public static BattleEvent[] All(this EventLog events) => Enumerable.Range(0, events.Count).Select(i => events[i]).ToArray();

        public static BattleEvent[] All(this EventLog events, BattleEventType type) =>
            events.All().Where(e => e.Type == type).ToArray();

        private static UnitSetup Place(UnitConfig unit, int x, int slot) =>
            new UnitSetup { Unit = unit, StartX = x, StartY = (slot % 4) * 1_000 };
    }
}
