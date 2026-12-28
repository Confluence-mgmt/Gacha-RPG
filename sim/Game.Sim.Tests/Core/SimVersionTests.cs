using System;
using System.Linq;
using Game.Sim.FromConfig;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>
    /// The number of the rules and the fights that come out of them belong together (T-074). Whoever changes how a fight goes and forgets the number lets old apps begin
    /// fights that the server plays in another way.
    /// It sees only what happens in the fights below. A rule that none of them meets needs the number too.
    /// </summary>
    public class SimVersionTests
    {
        /// <summary>
        /// One line for each number that SimInfo.Version ever had, the newest last. A LINE NEVER CHANGES: other rules get a new number and a new line. Starts says which fights
        /// these are, and Ends how they came out.
        /// </summary>
        private static readonly (int Version, ulong Starts, ulong Ends)[] Known =
        {
            (1, 7458823816681730756UL, 9671726683765475054UL),
        };

        /// <summary>Whole fights: those of GoldenTests, one of two teams, and wild ones with everything there is today.</summary>
        private static readonly Lazy<(ulong Starts, ulong Ends)> Now = new(() =>
        {
            var (starts, ends) = (new StateHasher(), new StateHasher());
            for (ulong seed = 1; seed <= 3; seed++)
            {
                Battle battle = FightKit.Start(seed: seed);
                starts.Add(unchecked((long)BattleFingerprint.Of(Kit.Config, FightKit.Setup(), seed)));
                battle.Play();
                ends.Add(unchecked((long)battle.StateHash()));
            }

            foreach (bool old in new[] { true, false })
                for (int number = 100; number < 160; number++)
                {
                    var wild = new WildBattle(number, 400, old);
                    starts.Add(unchecked((long)BattleFingerprint.Of(old ? WildBattle.Config : WildBattle.ConfigWithItems, wild.Setup, wild.Seed)));
                    Battle? last = null;
                    wild.Play(battle => last = battle);
                    ends.Add(unchecked((long)last!.StateHash()));
                }

            return (starts.Value, ends.Value);
        });

        [Fact]
        public void OtherFightsNeedAnotherNumber()
        {
            var (version, starts, ends) = Known[^1];
            // First whether they are the same fights at all. Only then their end says something about the sim.
            Assert.True(starts == Now.Value.Starts, $"The fights of this test are others now, because a generator in this folder or BattleFingerprint has changed. Look on main whether the sim still "
                + $"plays the same (put only the test files there): if it does, write starts {Now.Value.Starts} and ends {Now.Value.Ends} into the last line, else into a new one.");
            Assert.True(ends == Now.Value.Ends, $"The same fights come out another way than with version {version}. Raise SimInfo.Version and add a line ({version + 1}, {Now.Value.Starts}UL, {Now.Value.Ends}UL). "
                + "Never change a line that is there: apps with that number are on phones. What it costs the players: sim/README.md, \"A new version of the sim\".");
        }

        [Fact]
        public void EveryNumberHasItsLine()
        {
            Assert.Equal(SimInfo.Version, Known[^1].Version);
            Assert.Equal(Enumerable.Range(1, Known.Length), Known.Select(line => line.Version)); // one up each time. 0 is an app that says nothing
        }
    }
}
