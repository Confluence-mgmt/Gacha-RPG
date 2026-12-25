using System.Linq;
using Xunit;
using static Game.Sim.Tests.MovementKit;

namespace Game.Sim.Tests
{
    public class AreaTests
    {
        private static readonly AreaSpec Single = new AreaSpec();
        private static readonly AreaSpec Line = new AreaSpec { Shape = AreaShape.Line };
        private static readonly AreaSpec Box = new AreaSpec { Shape = AreaShape.Box, WidthMilli = 4_000, DepthMilli = 2_000 };
        private static readonly AreaSpec All = new AreaSpec { Shape = AreaShape.All };

        // The target is slot 0 at (10,000, 1,000). The player in slot 1 stands in the middle of it all and is never hit.
        private static BattleContext Enemies(MovementRules? rules = null, params (int X, int Y)[] others) => Field(
            new[] { At(2_000, 1_000), At(10_000, 1_000) },
            others.Select(place => At(place.X, place.Y)).Prepend(At(10_000, 1_000)).ToArray(), rules);

        private static int[] Hit(BattleContext ctx, AreaSpec area)
        {
            var result = new RefList<int>();
            ctx.Modules.Movement.CollectTargets(ctx, ctx.State.Units[0], ctx.State.Units[2], area, result);
            return Enumerable.Range(0, result.Count).Select(i => ctx.State.Units[result[i]].Slot).ToArray();
        }

        [Fact]
        public void EachArea()
        {
            BattleContext line = Enemies(null, (0, 1_500), (20_000, 500), (10_000, 1_501), (10_000, 499), (10_000, 1_000));
            Assert.Equal(new[] { 0 }, Hit(line, Single)); // not even the one in the same spot
            Assert.Equal(new[] { 0, 1, 2, 5 }, Hit(line, Line)); // the whole width, half a unit to each side, other rows missed
            Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, Hit(line, All));

            Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, Hit(line, Line with { DepthMilli = 2_000 })); // a line that says how deep it is

            BattleContext box = Enemies(null, (8_000, 0), (12_000, 2_000), (7_999, 1_000), (12_001, 1_000), (10_000, 2_001));
            Assert.Equal(new[] { 0, 1, 2 }, Hit(box, Box));
        }

        [Fact]
        public void OnlyThoseWhoStand()
        {
            BattleContext ctx = Enemies(null, (9_000, 1_000), (11_000, 1_000), (12_000, 1_000));
            ctx.State.Units[3].Health = 0;
            ctx.State.Units[4].Present = false;
            foreach (AreaSpec area in new[] { Line, Box, All }) Assert.Equal(new[] { 0, 3 }, Hit(ctx, area));
        }

        [Fact]
        public void FloatIsNotHitByGroundAreas()
        {
            BattleContext Fight(bool ignores) => Field(
                new[] { At(2_000, 1_000), At(2_000, 0) },
                new[] { At(10_000, 1_000, Styled(MovementStyle.Float)), At(10_000, 1_000, Styled(MovementStyle.Ranged)) },
                MovementTestRules.Spec with { FloatIgnoresGroundAreas = ignores });

            foreach (AreaSpec area in new[] { Line, Box, All })
            {
                Assert.Equal(new[] { 0, 1 }, Hit(Fight(true), area));
                Assert.Equal(new[] { 1 }, Hit(Fight(true), area with { IsGround = true }));
                Assert.Equal(new[] { 0, 1 }, Hit(Fight(false), area with { IsGround = true }));
            }

            Assert.Empty(Hit(Fight(true), Single with { IsGround = true }));
        }

        [Fact]
        public void DepthRuleIsConfig()
        {
            (int, int)[] others = { (0, 4_000), (12_000, 4_000), (12_001, 1_000) };
            BattleContext on = Enemies(null, others);
            BattleContext off = Enemies(MovementTestRules.Spec with { DepthMatters = false }, others);

            Assert.Equal(new[] { 0, 3 }, Hit(on, Line));
            Assert.Equal(new[] { 0, 1, 2, 3 }, Hit(off, Line));
            Assert.Equal(new[] { 0 }, Hit(on, Box));
            Assert.Equal(new[] { 0, 2 }, Hit(off, Box)); // the width still counts
            Assert.Equal(new[] { 0 }, Hit(off, Single));
        }
    }
}
