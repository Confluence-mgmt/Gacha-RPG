using System;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>T-178: the short ways of a tick give what the long ways give.</summary>
    public class ShortWayTests
    {
        [Fact]
        public void InBlocksItIsTheSameHash()
        {
            var random = new Random(178);
            for (int round = 0; round < 200; round++)
            {
                long[] longs = Enumerable.Range(0, 70).Select(_ => random.Next(3) == 0 ? 0 : random.NextInt64(long.MinValue, long.MaxValue)).ToArray();
                int[] ints = Enumerable.Range(0, random.Next(30)).Select(_ => random.Next(int.MinValue, int.MaxValue)).ToArray();
                int count = random.Next(longs.Length);
                StateHasher one = default, blocks = default;
                foreach (long value in longs.Take(4).Concat(longs.Take(count)).Concat(ints.Select(value => (long)value))) one.Add(value);
                blocks.AddEach(longs[0], longs[1], longs[2], longs[3]);
                blocks.AddEach(longs, count);
                blocks.AddEach(ints);
                Assert.Equal(one.Value, blocks.Value);
            }
        }

        /// <summary>In the state and out of it, also for a slot that has nothing in it.</summary>
        [Fact]
        public void EverySlotHasTheActionOfTheConfig()
        {
            int others = 0;
            for (int number = 0; number < 100; number++)
            {
                foreach (UnitState unit in new BattleState(new WildBattle(number, 10).Setup, 1).Units)
                    for (ActionSlot slot = 0; (int)slot < ActionState.Slots; slot++)
                        foreach (bool inStance in new[] { false, true })
                        {
                            ActionConfig? action = unit.Config.ActionIn(slot, inStance);
                            Assert.Same(action, unit.Actions.In(slot, inStance));
                            if (inStance && action != null) others++;
                        }
            }

            Assert.True(others > 100, $"only {others} actions of a state were looked at");
        }

        /// <summary>Nobody makes a unit with two in one slot. If somebody does, the first one counts, as it always did.</summary>
        [Fact]
        public void OfTwoInOneSlotTheFirstCounts()
        {
            UnitConfig unit = Kit.Unit with { Actions = new[] { Kit.Action(ActionSlot.Skill, 1), Kit.Action(ActionSlot.Skill, 2), Kit.Action(ActionSlot.Skill, 3) with { InStance = true }, Kit.Action(ActionSlot.Skill, 4) with { InStance = true } } };
            var table = new ActionTable(unit);
            Assert.Equal((1, 3), (table.In(ActionSlot.Skill)!.Id, table.In(ActionSlot.Skill, true)!.Id));
            Assert.Equal((1, 3), (unit.ActionIn(ActionSlot.Skill)!.Id, unit.ActionIn(ActionSlot.Skill, true)!.Id));
        }

        [Fact]
        public void TheRootIsRoundedDown()
        {
            var random = new Random(178);
            for (long value = 0; value < 70_000; value++) Holds(value);
            // Around every square and every power of 2, and anywhere.
            for (int i = 0; i < 20_000; i++)
            {
                long root = random.NextInt64(1, 3_000_000_000);
                foreach (long near in new[] { -1, 0, 1 }) Holds((root * root) + near);
                Holds(random.NextInt64(long.MaxValue));
            }

            for (int bit = 0; bit < 63; bit++)
                foreach (long near in new[] { -1, 0, 1 }) Holds((1L << bit) + near);
            Holds(long.MaxValue);

            static void Holds(long value)
            {
                long root = MovementModule.Root(value);
                Assert.True(root * root <= value && (root + 1 > 3_037_000_499 || (root + 1) * (root + 1) > value), $"the root of {value} is not {root}");
            }
        }
    }
}
