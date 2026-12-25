using Xunit;
using static Game.Sim.Tests.MovementKit;

namespace Game.Sim.Tests
{
    public class TargetTests
    {
        [Fact]
        public void NearestThenSlot()
        {
            BattleContext ctx = Field(
                new[] { At(2_000, 2_000), At(9_000, 0) },
                new[] { At(12_000, 2_000), At(10_000, 3_000), At(10_000, 1_000), At(10_001, 2_000) });
            UnitState[] units = ctx.State.Units;
            UnitState? Pick(int index) => ctx.Modules.Movement.PickTarget(ctx, units[index]);

            Assert.Same(units[5], Pick(0)); // in the same row, so nearer than the two at 10,000
            units[5].Health = 0;
            Assert.Same(units[3], Pick(0)); // 3 and 4 are equally far: the lower slot
            Assert.Same(units[4], Pick(1)); // from row 0 the one in row 1 is nearer
            Assert.Same(units[1], Pick(2)); // enemies choose the same way

            units[3].Movement.X++;
            Assert.Same(units[4], Pick(0)); // 1/1000 is enough

            units[2].Status.IsTaunting = true;
            Assert.Same(units[2], Pick(0)); // taunt beats distance
            units[2].Present = false;
            units[3].Alive = false;
            units[4].Health = 0;
            Assert.Null(Pick(0));
        }

        [Fact]
        public void NearestTauntingOne()
        {
            BattleContext ctx = Field(new[] { At(2_000, 0) }, new[] { At(3_000, 0), At(9_000, 0), At(8_000, 0) });
            ctx.State.Units[2].Status.IsTaunting = ctx.State.Units[3].Status.IsTaunting = true;
            Assert.Same(ctx.State.Units[3], ctx.Modules.Movement.PickTarget(ctx, ctx.State.Units[0]));
        }

        [Fact]
        public void RowsDoNotCountWhenSwitchedOff()
        {
            BattleContext ctx = Field(
                new[] { At(2_000, 0) }, new[] { At(5_000, 4_000), At(5_001, 0) }, MovementTestRules.Spec with { DepthMatters = false });
            Assert.Same(ctx.State.Units[1], ctx.Modules.Movement.PickTarget(ctx, ctx.State.Units[0]));
        }
    }
}
