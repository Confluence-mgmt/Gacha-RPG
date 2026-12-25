using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class TicksTests
    {
        [Fact]
        public void TenSecondsPayTenTimes()
        {
            int until = Ticks.After(7, 300);
            int[] paid = Enumerable.Range(0, 1_000).Where(tick => Ticks.PaysSecond(tick, 7, until)).ToArray();
            Assert.Equal(Enumerable.Range(1, 10).Select(second => 7 + (30 * second)), paid);
            Assert.Equal(new[] { 37 }, Enumerable.Range(0, 1_000).Where(tick => Ticks.PaysSecond(tick, 7, Ticks.After(7, 59))));
        }

        [Fact]
        public void ForeverStaysForever()
        {
            Assert.Equal(SimInfo.Forever, Ticks.After(5, SimInfo.Forever));
            Assert.Equal(SimInfo.Forever, Ticks.After(SimInfo.Forever, SimInfo.Forever));
            Assert.Equal(15, Ticks.After(5, 10));
            Assert.True(Ticks.PaysSecond(35, 5, Ticks.After(5, SimInfo.Forever)));
        }
    }
}
