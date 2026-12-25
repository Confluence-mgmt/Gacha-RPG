using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class DeterminismTests
    {
        private const int Battles = 1_000;

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void SameInputSameHash(bool busy)
        {
            for (int number = 0; number < Battles; number++)
                Assert.Equal(new RandomBattle(number).Play(Modules(busy)), new RandomBattle(number).Play(Modules(busy)));
        }

        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void DifferentInputDifferentHash(bool busy)
        {
            for (int number = 0; number < 50; number++)
            {
                var battle = new RandomBattle(number);
                ulong[] hashes = battle.Play(Modules(busy));

                // Another seed: different from the start.
                ulong[] otherSeed = battle.Play(Modules(busy), battle.Seed + 1);
                Assert.All(hashes.Zip(otherSeed), pair => Assert.NotEqual(pair.First, pair.Second));

                // One more tap, a skill on tick 1, when it is ready for everybody: equal before it, different from it on.
                var tap = new BattleInput(1, 0, 2, InputAction.Skill);
                List<BattleInput> without = battle.Inputs.Where(input => input.Tick > 1).ToList();
                ulong[] plain = battle.Play(Modules(busy), inputs: without);
                ulong[] tapped = battle.Play(Modules(busy), inputs: without.Prepend(tap).ToList());
                Assert.Equal(plain[0], tapped[0]);
                Assert.NotEqual(plain[1], tapped[1]);
                Assert.NotEqual(plain[^1], tapped[^1]);
            }
        }

        // The busy battles are only worth something if they really end, change waves and use every stream.
        [Fact]
        public void BusyBattlesAreBusy()
        {
            int victories = 0, defeats = 0, waves = 0;
            for (int number = 0; number < 100; number++)
            {
                var random = new RandomBattle(number);
                Battle battle = Battle.Create(Kit.Config, random.Setup, random.Seed, BusyModules.Create());
                var fresh = new RngStreams(random.Seed);
                for (int tick = 1; tick <= 3_000; tick++) battle.Step(random.Inputs.Where(input => input.Tick == tick).ToArray());
                if (battle.State.Outcome == BattleOutcome.Victory) victories++;
                if (battle.State.Outcome == BattleOutcome.Defeat) defeats++;
                waves += battle.State.Wave;
                Assert.NotEqual(StateHasher.Of(fresh.Crit), StateHasher.Of(battle.State.Rng.Crit));
                Assert.NotEqual(StateHasher.Of(fresh.Status), StateHasher.Of(battle.State.Rng.Status));
                Assert.NotEqual(StateHasher.Of(fresh.Ether), StateHasher.Of(battle.State.Rng.Ether));
                Assert.NotEqual(StateHasher.Of(fresh.Enemy), StateHasher.Of(battle.State.Rng.Enemy));
            }

            Assert.True(victories > 10 && defeats > 10 && waves > 10, $"{victories} won, {defeats} lost, {waves} waves");
        }

        private static BattleModules Modules(bool busy) => busy ? BusyModules.Create() : new BattleModules();
    }
}
