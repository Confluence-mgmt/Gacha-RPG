using NUnit.Framework;

namespace Game.Comfort.Tests
{
    public sealed class FrameMeterTests
    {
        /// <summary>One fight, one line, with the middle and the worst of a hundred, each for the processor and the graphics.</summary>
        [Test]
        public void WritesOneLine()
        {
            var meter = new FrameMeter();
            Rest(meter);
            for (var i = 0; i < 1000; i++)
            {
                var isBad = i % 50 == 0; // 20 of 1,000, so the worst 1% begins among them
                meter.Add(isBad ? 40 : 16.7, isBad ? 31.04 : 6.04, isBad ? 22.04 : 8.04);
            }
            var line = meter.Line("a stage, a phone");
            Assert.AreEqual("frame meter: a stage, a phone | 1000 frames in 17.2 s, over 34 ms 2.0%, over 50 ms 0 | processor ms: middle 6.0, worst 1% 31.0, longest 31.0 | graphics ms: middle 8.0, worst 1% 22.0, longest 22.0", line);
            StringAssert.DoesNotContain("\n", line!);
            Assert.IsNull(meter.Line("again"), "once for each fight");
        }

        [Test]
        public void TheWorstHundredth()
        {
            var meter = new FrameMeter();
            Rest(meter);
            for (var i = 0; i < 99; i++) meter.Add(10, 5, 5);
            meter.Add(300, 290, 5);
            StringAssert.Contains("over 50 ms 1 | processor ms: middle 5.0, worst 1% 290.0, longest 290.0 |", meter.Line("")!, "one of a hundred is the worst 1%");
        }

        /// <summary>Many phones do not say what the graphics took. Unity gives 0 then, and a 0 would look like a good phone.</summary>
        [Test]
        public void WhatIsNotToldIsNotCounted()
        {
            var meter = new FrameMeter();
            Rest(meter);
            for (var i = 0; i < 10; i++) meter.Add(16, 4, i < 5 ? 0 : 9);
            StringAssert.EndsWith("graphics ms: middle 9.0, worst 1% 9.0, longest 9.0, told for 5 of 10", meter.Line("")!);
            Rest(meter);
            meter.Add(16, 4, 0);
            StringAssert.EndsWith("graphics ms: not told", meter.Line("")!);
        }

        /// <summary>The first frames still hold the loading: Unity tells the times four frames late.</summary>
        [Test]
        public void TheLoadingIsNotTheFight()
        {
            var meter = new FrameMeter();
            Assert.IsNull(meter.Line("nobody fought"));
            for (var i = 0; i < FrameMeter.Late; i++) meter.Add(900, 900, 900);
            Assert.IsNull(meter.Line("nor here"));
            Rest(meter);
            meter.Add(10, 5, 5);
            StringAssert.Contains(" 1 frames ", meter.Line("")!);
        }

        /// <summary>A wrong number must not end the fight, and is not counted.</summary>
        [Test]
        public void ABrokenNumber()
        {
            var meter = new FrameMeter();
            Rest(meter);
            meter.Add(1e9, double.PositiveInfinity, double.NaN);
            meter.Add(10, 1e9, -3);
            StringAssert.Contains("longest 1000000000.0, told for 1 of 2 | graphics ms: not told", meter.Line("")!);
        }

        private static void Rest(FrameMeter meter)
        {
            for (var i = 0; i < FrameMeter.Late; i++) meter.Add(900, 900, 900);
        }
    }
}
