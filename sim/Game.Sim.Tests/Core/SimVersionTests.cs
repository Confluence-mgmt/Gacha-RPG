using System;
using System.Collections.Generic;
using System.Linq;
using Game.Sim.FromConfig;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>
    /// The number of the rules and the fights that come out of them belong together (T-074). Whoever changes how a fight goes and forgets the number lets old apps begin
    /// fights that the server plays in another way.
    /// It sees only what happens in the fights and the config below. A rule that none of them meets needs the number too, and best a fight in EdgeFight of its own.
    /// </summary>
    public class SimVersionTests
    {
        /// <summary>
        /// One line for each number that SimInfo.Version ever had, the newest last. A LINE NEVER CHANGES: other rules get a new number and a new line. Only what is new in the
        /// tests (one more fight or start) is added to the end of the last one.
        /// </summary>
        private static readonly Line[] Known =
        {
            new Line(1, 7458823816681730756UL, 9671726683765475054UL)
            {
                Edges = new (ulong, ulong)[]
                {
                    (1006716957008449504UL, 967848996803152655UL), // the time limit, and once more after a Continue
                    (4706179533904579229UL, 4076189136055857215UL), // no time limit at all
                    (4242259339452497021UL, 5788853565348802411UL), // the last wave falls in the last tick
                    (6754040711594209006UL, 7000906432915809795UL), // another wave falls in the last tick
                    (4789468990895475912UL, 6249309668238190917UL), // both teams fall in one tick, in the last wave
                    (16507538505019774318UL, 12771020895504968487UL), // both teams fall in one tick, before the last wave
                    (4247278232879727602UL, 2789249789184038154UL), // the last tick of the Arts Chain, and one tick later
                    (18357901978975915539UL, 10697202781841723047UL), // the most of the Arts Chain
                    (5956567893182096193UL, 10307932542174756588UL), // gauge from half of the health up
                    (16352155260750391482UL, 5103834905583956943UL), // zero defense
                    (3784625738200646347UL, 69420894099425767UL), // zero defense against a curve that starts at zero
                    (3858859451180408854UL, 16314586323444716379UL), // gauge at half of an odd health
                    (13453213059554950688UL, 1031068968720278736UL), // a Continue heals the survivors to the full
                    (2049816668356206842UL, 9621754494154065975UL), // a Continue heals the survivors to a share of their health
                    (541455913042189788UL, 15666405424208410626UL), // the skill is ready in the first tick of a wave
                    (1999343553432744945UL, 14927626378250412469UL), // the skill of a wave before is not ready
                },
                Sample = 14792218040752191374UL,
                Made = new ulong[]
                {
                    17128725722089587438UL, // a stage
                    17580474377270141346UL, // a stage with a share of the content
                    15670859217604285317UL, // items with their worth, places and settings of the config
                    3203607289652805000UL, // auto rules
                    5705625498333519199UL, // a unit with moments, revives and taunts
                    15806854382870134745UL, // a unit whose effects ask something
                    17717852635538612281UL, // a unit whose effects grow
                    5995315177240113077UL, // a unit with a state
                    4605473352943269546UL, // four tiers
                    18176462261774740334UL, // a config from before
                    12238955992335670548UL, // four tiers in a config from before
                    4928850817996658405UL, // the Weekly Raid
                    10307240146442484899UL, // the Weekly Raid with a rule
                    17835977113002528757UL, // the Arena
                    7679100145574024846UL, // the Arena from before T-070
                    4920495421693299606UL, // odd numbers, and walkers who hardly move
                    12213844427555896579UL, // abilities that only revive, and some that nearly do
                    16694836198640128696UL, // the Arena with odd numbers
                    12567757088967641855UL, // the Arena from before T-070 with three items and dear Arts
                },
            },
        };

        /// <param name="Starts">Which whole fights these are.</param>
        /// <param name="Ends">How they came out.</param>
        private sealed record Line(int Version, ulong Starts, ulong Ends)
        {
            /// <summary>The same two for each of EdgeFight.All.</summary>
            public (ulong Start, ulong End)[] Edges { get; init; } = Array.Empty<(ulong, ulong)>();

            /// <summary>Which SampleConfig.json it is, and each start that Game.Sim.FromConfig makes of it: SampleStarts.All.</summary>
            public ulong Sample { get; init; }
            public ulong[] Made { get; init; } = Array.Empty<ulong>();
        }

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
            var (version, starts, ends) = (Known[^1].Version, Known[^1].Starts, Known[^1].Ends);
            // First whether they are the same fights at all. Only then their end says something about the sim.
            Assert.True(starts == Now.Value.Starts, $"The fights of this test are others now, because a generator in this folder or BattleFingerprint has changed. Look on main whether the sim still "
                + $"plays the same (put only the test files there): if it does, write starts {Now.Value.Starts} and ends {Now.Value.Ends} into the last line, else into a new one.");
            Assert.True(ends == Now.Value.Ends, $"The same fights come out another way than with version {version}. Raise SimInfo.Version and add a line ({version + 1}, {Now.Value.Starts}UL, {Now.Value.Ends}UL). " + NeverChange);
        }

        /// <summary>Of each rule in EdgeFight.All, with a fight that stands on its border.</summary>
        [Fact]
        public void EachRuleIsNoticed()
        {
            (EdgeFight Fight, ulong Start, EdgeFight.Seen Seen)[] now = Fights().ToArray();
            (ulong Start, ulong End)[] known = Known[^1].Edges;
            string lines = "\n" + string.Join("\n", now.Select(edge => $"({edge.Start}UL, {edge.Seen.Hash}UL), // {edge.Fight.Rule}"));
            string starts = Others(now.Select(edge => edge.Fight.Rule), now.Select(edge => edge.Start), known.Select(edge => edge.Start));
            Assert.True(starts == "", $"These fights are others now, because EdgeFight, the rules in Kit or BattleFingerprint have changed: {starts}. Look on main whether the sim still plays the same "
                + $"(put only the test files there): if it does, these are the Edges of the last line, else of a new one.{lines}");
            string ends = Others(now.Select(edge => edge.Fight.Rule), now.Select(edge => edge.Seen.Hash), known.Select(edge => edge.End));
            Assert.True(ends == "", $"Another rule than with version {Known[^1].Version}: {ends}. Raise SimInfo.Version and add a line with these Edges. {NeverChange}{lines}");
            string blind = string.Join(", ", now.Where(edge => !edge.Fight.IsAtTheBorder(edge.Seen)).Select(edge => $"{edge.Fight.Rule} ({edge.Seen})"));
            Assert.True(blind == "", $"These fights do not stand at the border of their rule, so they would not notice when it moves: {blind}");
        }

        /// <summary>What Game.Sim.FromConfig makes of one config and the same units. A change there gives another fight to the same config_hash.</summary>
        [Fact]
        public void TheStartIsNoticed()
        {
            IReadOnlyList<(string Name, ulong Start)> now = SampleStarts.All();
            string lines = $"\nSample = {SampleStarts.Given}UL\n" + string.Join("\n", now.Select(made => $"{made.Start}UL, // {made.Name}"));
            Assert.True(Known[^1].Sample == SampleStarts.Given, "SampleConfig.json has changed. New numbers in /config do not belong there. If it had to: look on main whether Game.Sim.FromConfig still makes "
                + $"the same (put only the test files there). If it does, these are the Sample and Made of the last line, else of a new one.{lines}");
            string others = Others(now.Select(made => made.Name), now.Select(made => made.Start), Known[^1].Made);
            Assert.True(others == "", $"Game.Sim.FromConfig or BattleFingerprint makes another start of the same config than with version {Known[^1].Version}: {others}. Raise SimInfo.Version and add a line with "
                + $"these. {NeverChange}{lines}");
        }

        private const string NeverChange = "Never change a line that is there: apps with that number are on phones. What it costs the players: sim/README.md, \"A new version of the sim\".";

        private static IEnumerable<(EdgeFight Fight, ulong Start, EdgeFight.Seen Seen)> Fights() =>
            EdgeFight.All.Select(fight => (fight, fight.Start(), fight.Play()));

        /// <summary>The names of those whose number is not the known one, or that have none yet.</summary>
        private static string Others(IEnumerable<string> names, IEnumerable<ulong> now, IEnumerable<ulong> known)
        {
            ulong[] before = known.ToArray();
            (string Name, ulong Now)[] all = names.Zip(now).ToArray();
            string others = string.Join("; ", all.Where((one, i) => i >= before.Length || before[i] != one.Now).Select(one => one.Name));
            return before.Length > all.Length ? others + $"; {before.Length - all.Length} are gone" : others;
        }

        [Fact]
        public void EveryNumberHasItsLine()
        {
            Assert.Equal(SimInfo.Version, Known[^1].Version);
            Assert.Equal(Enumerable.Range(1, Known.Length), Known.Select(line => line.Version)); // one up each time. 0 is an app that says nothing
        }
    }
}
