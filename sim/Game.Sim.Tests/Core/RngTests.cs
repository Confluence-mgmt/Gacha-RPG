using System;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class RngTests
    {
        // Source: the output of pcg32-demo with its fixed seed (42, 54), https://www.pcg-random.org/using-pcg-c-basic.html
        [Fact]
        public void MatchesReference()
        {
            var rng = new Pcg32(42, 54);
            uint[] expected = { 0xa15c02b7, 0x7b47f409, 0xba1d3330, 0x83d2f293, 0xbfa4784b, 0xcbed606e };
            foreach (uint value in expected) Assert.Equal(value, rng.NextUInt());

            // The demo goes on with 65 coins, then 33 dice, from the same generator, through its bounded function.
            string coins = string.Concat(Enumerable.Range(0, 65).Select(_ => rng.NextBelow(2) == 1 ? 'H' : 'T'));
            Assert.Equal("HHTTTHTHHHTHTTTHHHHHTTTHHHTHTHTHTTHTTTHHHHHHTTTTHHTTTTTHTTTTTTTHT", coins);
            string dice = string.Join(" ", Enumerable.Range(0, 33).Select(_ => rng.NextBelow(6) + 1));
            Assert.Equal("3 4 1 1 2 2 3 2 4 3 2 4 3 3 5 2 3 1 3 1 5 1 4 1 5 6 4 6 6 2 6 3 3", dice);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        public void DrawingFromOneStreamNeverMovesAnother(int drawn)
        {
            uint[][] untouched = Enumerable.Range(0, 4).Select(stream => Take(new RngStreams(99), stream, 50)).ToArray();
            var streams = new RngStreams(99);
            Take(streams, drawn, 1_000);
            for (int other = 0; other < 4; other++)
                if (other != drawn) Assert.Equal(untouched[other], Take(streams, other, 50));
        }

        // Worked out by a second program, in Python, from the pages of PCG and SplitMix64. When these change, every saved replay is worth nothing.
        [Fact]
        public void StreamsOfASeedNeverChange()
        {
            var streams = new RngStreams(20261225);
            uint[][] first = Enumerable.Range(0, 4).Select(stream => Take(streams, stream, 3)).ToArray();
            Assert.Equal(
                "1485437471 2568210125 3755091523 | 1444986116 1177291900 315267997 | 1855700583 3248585755 810249954 | 704606247 1491417771 1283569696",
                string.Join(" | ", first.Select(values => string.Join(" ", values))));
        }

        [Fact]
        public void StreamsAndSeedsDiffer()
        {
            uint[][] all = (from seed in Enumerable.Range(0, 50)
                            from stream in Enumerable.Range(0, 4)
                            select Take(new RngStreams((ulong)seed), stream, 4)).ToArray();
            Assert.Equal(200, all.Select(values => string.Join(",", values)).Distinct().Count());
        }

        [Fact]
        public void ChanceKeepsItsEnds()
        {
            var rng = new Pcg32(1, 1);
            for (int i = 0; i < 2_000; i++)
            {
                Assert.False(rng.Chance(0));
                Assert.True(rng.Chance(SimInfo.FullBp));
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => new Pcg32(1, 1).NextBelow(0));
        }

        private static uint[] Take(RngStreams streams, int stream, int count) => Enumerable.Range(0, count).Select(_ => stream switch
        {
            0 => streams.Crit.NextUInt(),
            1 => streams.Status.NextUInt(),
            2 => streams.Ether.NextUInt(),
            _ => streams.Enemy.NextUInt(),
        }).ToArray();
    }
}
