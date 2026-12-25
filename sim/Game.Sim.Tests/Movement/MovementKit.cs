using System.Linq;

namespace Game.Sim.Tests
{
    /// <summary>A field with units exactly where the test wants them.</summary>
    internal static class MovementKit
    {
        public static UnitConfig Styled(MovementStyle style, int speed = MovementTestRules.Walk) =>
            Kit.Unit with
            {
                Movement = new MovementSpec { Style = style, SpeedMilli = speed },
                Actions = new[] { Kit.Action(ActionSlot.Basic) },
            };

        public static UnitSetup At(int x, int y, UnitConfig? unit = null) =>
            new UnitSetup { Unit = unit ?? Styled(MovementStyle.Melee, 0), StartX = x, StartY = y };

        public static BattleContext Field(UnitSetup[] players, UnitSetup[] enemies, MovementRules? rules = null) => Kit.Context(
            Kit.Fakes(movement: new MovementModule()),
            new BattleSetup
            {
                Players = players.Select((unit, i) => unit with { UnitSlot = i }).ToArray(),
                Waves = new[] { new WaveSetup { Enemies = enemies } },
            },
            Kit.Config with { Movement = rules ?? MovementTestRules.Spec });

        /// <summary>Plays only step 4.</summary>
        public static void Move(this BattleContext ctx, int ticks = 1)
        {
            for (int i = 0; i < ticks; i++)
            {
                ctx.NextTick();
                ctx.Modules.Movement.MoveUnits(ctx);
            }
        }

        public static void Approach(this UnitState unit, UnitState target, ActionSlot slot = ActionSlot.Basic)
        {
            unit.Action.Phase = ActionPhase.Approaching;
            unit.Action.Slot = slot;
            unit.Action.Target = target.Index;
        }

        public static (int X, int Y) Place(this UnitState unit) => (unit.Movement.X, unit.Movement.Y);
    }
}
