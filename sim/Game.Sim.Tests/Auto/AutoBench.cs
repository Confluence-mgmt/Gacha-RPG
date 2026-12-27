using System.Linq;

namespace Game.Sim.Tests
{
    /// <summary>Four players with every action, only the first with settings, against one enemy or more. Asks who acts, starts nothing.</summary>
    internal sealed class AutoBench
    {
        public static readonly AutoMode[] AllOff = Modes(AutoMode.Off);
        public static readonly AutoMode[] AllOn = Modes(AutoMode.On);

        public AutoBench(AutoSetup auto, params UnitConfig[] enemies) : this(auto, Fighter, enemies)
        {
        }

        /// <param name="first">The one with settings.</param>
        public AutoBench(AutoSetup auto, UnitConfig first, UnitConfig[] enemies)
        {
            BattleSetup setup = Kit.Setup(new[] { first, Fighter, Fighter, Fighter }, enemies);
            for (int i = 0; i < 4; i++)
                setup.Players[i] = setup.Players[i] with { Auto = i == 0 ? auto : new AutoSetup { Modes = AllOff } };
            Ctx = Kit.Context(Kit.Fakes(auto: new AutoModule(), actions: Actions), setup);
        }

        public static UnitConfig Fighter => Kit.Unit with
        {
            Actions = Enumerable.Range((int)ActionSlot.Basic, 8).Select(slot => Kit.Action((ActionSlot)slot)).ToArray(),
        };

        public BattleContext Ctx { get; }
        public FakeActions Actions { get; } = new FakeActions();
        public UnitState Unit => Ctx.State.Units[0];
        public UnitState Ally => Ctx.State.Units[1];
        public UnitState Enemy(int slot = 0) => Ctx.State.Units[4 + slot];

        /// <summary>What the first unit starts in the next tick, and the index of the target.</summary>
        public (ActionSlot Slot, int? Target)? Next()
        {
            Actions.Started.Clear();
            Ctx.NextTick();
            Ctx.Modules.Auto.ApplyAutoRules(Ctx);
            return Actions.Started.Count == 0 ? null : (Actions.Started.Single().Slot, Actions.Started.Single().Target);
        }

        public static AutoMode[] Modes(AutoMode mode) => Enumerable.Repeat(mode, AutoState.Slots).ToArray();

        /// <summary>Everything on Off but one slot.</summary>
        public static AutoMode[] Only(AutoSlot slot, AutoMode mode)
        {
            AutoMode[] modes = Modes(AutoMode.Off);
            modes[(int)slot] = mode;
            return modes;
        }

        public static AutoRule Rule(AutoCondition condition, long value, ActionSlot action) =>
            new AutoRule { Condition = condition, Value = value, Action = action };
    }
}
