using System;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>
    /// Whole fights with the numbers they had before T-070, every tick of them. A change of the sim that is not about these fights must leave them alone: replays that are
    /// kept, and battles that are open while the server gets the new version, would come out another way. Red because the sim is meant to play them differently: say so in the pull
    /// request, and raise SimInfo.Version: SimVersionTests. sim/README.md, "A new version of the sim", says what becomes of the open battles.
    /// </summary>
    public class GoldenTests
    {
        /// <summary>With numbers of this folder alone: three waves and a boss.</summary>
        [Theory]
        [InlineData(1, 17480286320745888852UL)]
        [InlineData(2, 8362923466153511272UL)]
        [InlineData(3, 13610554449171927073UL)]
        public void AWholeFight(int seed, ulong before)
        {
            Battle battle = FightKit.Start(seed: (ulong)seed);
            battle.Play();
            Assert.True(before == battle.StateHash(), $"fight {seed}: {battle.StateHash()}");
        }

        /// <summary>Everything there is, in 60 fights, but only what was there before T-128: their generator does not change any more.</summary>
        [Fact]
        public void WildFights()
        {
            var all = new StateHasher();
            for (int number = 100; number < 160; number++)
            {
                Battle? last = null;
                new WildBattle(number, 400, old: true).Play(battle => last = battle);
                all.Add(unchecked((long)last!.StateHash()));
            }

            Assert.True(9171583127028217594UL == all.Value, $"wild: {all.Value}");
        }
    }
}
