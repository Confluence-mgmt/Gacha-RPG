using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.App.Tests
{
    public sealed class MixTests
    {
        private static float Down(Mix mix, Bus bus) => -20 * (float)Math.Log10(mix.Loud(bus));

        private static void Pass(Mix mix, float milliseconds)
        {
            for (float t = 0; t < milliseconds; t += 1000 / 60f) mix.Tick(1000 / 60f);
        }

        /// <summary>Under an Arts the music and the ordinary blows step back, so that it stands alone. It is never turned down itself.</summary>
        [Test]
        public void AHeavyBlowStandsAlone()
        {
            var mix = new Mix();
            foreach (Bus bus in Enum.GetValues(typeof(Bus))) Assert.AreEqual(1, mix.Loud(bus));
            mix.Make(Room.HeavyBlow);
            Pass(mix, 50);
            Assert.That(Down(mix, Bus.Music), Is.InRange(6, 10));
            Assert.That(Down(mix, Bus.Blows), Is.InRange(6, 12));
            Assert.AreEqual(1, mix.Loud(Bus.Arts));
            Pass(mix, 2000);
            foreach (Bus bus in Enum.GetValues(typeof(Bus))) Assert.AreEqual(1, mix.Loud(bus), bus + " comes back");
        }

        [Test]
        public void ABreakMakesTheMostRoom()
        {
            float Of(Room room)
            {
                var mix = new Mix();
                mix.Make(room);
                Pass(mix, 50);
                return Down(mix, Bus.Music);
            }
            Assert.Greater(Of(Room.Break), Of(Room.HeavyBlow));
            Assert.Greater(Of(Room.HeavyBlow), Of(Room.CutIn));
        }

        /// <summary>It comes back slowly and without a step that is heard, and a second one that asks for less does not lift it.</summary>
        [Test]
        public void NothingJumps()
        {
            var mix = new Mix();
            mix.Make(Room.Break);
            Pass(mix, 50);
            var lowest = Down(mix, Bus.Music);
            mix.Make(Room.CutIn);
            mix.Tick(16);
            Assert.AreEqual(lowest, Down(mix, Bus.Music), .01f);
            var before = lowest;
            for (var i = 0; i < 200; i++)
            {
                mix.Tick(1000 / 60f);
                var now = Down(mix, Bus.Music);
                Assert.Less(Math.Abs(now - before), 1, "decibels from one picture to the next");
                before = now;
            }
            Assert.AreEqual(0, before);
            mix.Make(Room.Break);
            mix.Forget();
            Assert.AreEqual(1, mix.Loud(Bus.Music));
        }

        [Test]
        public void WhoMattersMoreHasAVoice()
        {
            var pool = new VoicePool(3);
            Assert.AreEqual(3, new[] { 1, 2, 3 }.Select(what => pool.Take(1, what, 0, 500)).Distinct().Count());
            var heavy = pool.Take(8, 4, 100, 500);
            Assert.GreaterOrEqual(heavy, 0, "a heavy blow takes the voice of a small one");
            pool.Take(8, 5, 200, 500);
            pool.Take(8, 6, 300, 500);
            Assert.AreEqual(-1, pool.Take(1, 7, 400, 500), "and no small one cuts it off");
            Assert.AreEqual(heavy, pool.Take(1, 7, 601, 500), "before it has ended");
        }

        [Test]
        public void TheSameTwiceAtOnceAndNotMore()
        {
            var pool = new VoicePool(12);
            Assert.AreEqual(2, Enumerable.Range(0, 6).Count(i => pool.Take(1, 9, i * 5, 300) >= 0));
            Assert.GreaterOrEqual(pool.Take(1, 9, VoicePool.SameMs + 10, 300), 0, "a little later it is a new blow");
        }

        [Test]
        public void NeverTheSameTwice()
        {
            var versions = new Versions();
            var dice = new Random(7);
            var heard = new List<int>();
            for (var i = 0; i < 400; i++) heard.Add(versions.Next(3, 4, (float)dice.NextDouble()));
            for (var i = 1; i < heard.Count; i++) Assert.AreNotEqual(heard[i - 1], heard[i]);
            for (var v = 0; v < 4; v++) Assert.That(heard.Count(h => h == v), Is.InRange(70, 130), "each about as often as the others");
            Assert.AreEqual(0, versions.Next(1, 1, .9f), "there is only one");
        }
    }
}
