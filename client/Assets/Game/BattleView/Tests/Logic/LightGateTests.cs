using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime;
using NUnit.Framework;

namespace Game.BattleView.Tests
{
    /// <summary>
    /// The last gate of light (ruling R85), against light that somebody made up to get past it: strobes, slow and fast, many sheets in and against
    /// each other's beat, pictures that take long. What came through is measured by <see cref="Meter"/>, which knows nothing of the gate.
    /// </summary>
    public sealed class LightGateTests
    {
        private const float Wide = 1080, High = 1085, Large = 130_000;
        private static readonly int Sheets = Enum.GetValues(typeof(LightSheet)).Length;

        public enum Foe { Strobe, Beats, Noise, Ramps, Halves, OnlyDark }

        /// <summary>
        /// Never a fourth flash of a large area in a second, whatever comes: that is the limit. The gate aims one change lower, with places of 60 units.
        /// So the end of a third flash is printed too, but it is no limit: random edges between its places can make it a little larger.
        /// </summary>
        [Test, Combinatorial]
        public void NothingGetsPastIt([Values] Foe foe, [Values("steady", "stutters", "long pictures")] string how, [Values(0, 2)] int spare)
        {
            var (held, shown, worse) = (0, 0, 0);
            for (var seed = 1; seed <= 40; seed++)
            {
                var (wanted, came, no, yes) = Play(foe, how, seed, spare);
                (held, shown) = (held + no, shown + yes);
                var what = $"{foe}, {how}, seed {seed}: wanted {wanted.Largest(7) / 1000:0}k, came {came.Largest(7) / 1000:0}k, a third flash {came.Largest(6) / 1000:0}k";
                TestContext.Out.WriteLine(what);
                if (wanted.Largest(7) >= Large) worse++;
                Assert.Less(came.Largest(7), Large, what);
                if (wanted.Largest(2) >= Large) Assert.Greater(came.Largest(2), Large, "and it is no wall: " + what);
            }
            Assert.GreaterOrEqual(worse, 8, "of 40 lights that nobody held would be over the limit, so this asks for something");
            Assert.Greater(held, 0);
            Assert.Greater(shown, held / 10);
        }

        /// <returns>What was wanted and what came, both as an eye sees them, and how often the gate said no and yes.</returns>
        private static (Meter Wanted, Meter Came, int No, int Yes) Play(Foe foe, string how, int seed, int spare)
        {
            var random = new Random(seed);
            var gate = new LightGate();
            var grounds = new[] { 0, (float)random.NextDouble(), (float)random.NextDouble(), .5f, 1 };
            Meter wanted = new Meter(grounds), came = new Meter(grounds);
            var many = 1 + random.Next(Sheets); // all of them at once are often just a wall of light
            var lights = Enumerable.Range(0, Sheets).Select(i => new Strobe(foe, random, i < many)).ToArray();
            var shown = new Cover[Sheets];
            var (now, no, yes) = (0d, 0, 0);
            wanted.Look(-1, shown); // nothing is there yet
            came.Look(-1, shown);
            while (now < 6)
            {
                var wants = lights.Select(l => l.At(now)).ToArray();
                // Each one asks for himself, or some of them together.
                for (var i = 0; i < Sheets;)
                {
                    var last = Math.Min(Sheets, i + 1 + random.Next(3));
                    for (var k = i; k < last; k++) gate.Paint((LightSheet)k).Lay(wants[k].Box, wants[k].Light, wants[k].Alpha);
                    if (gate.Shows(spare: i % 2 == 0 ? spare : 0))
                    {
                        Array.Copy(wants, i, shown, i, last - i);
                        yes++;
                    }
                    else no++;
                    i = last;
                }
                wanted.Look(now, wants);
                came.Look(now, shown);
                var seconds = how == "steady" ? 1 / 60f : how == "stutters" ? (random.Next(12) == 0 ? (float)random.NextDouble() * .5f : 1 / 60f) : .05f + ((float)random.NextDouble() * .1f);
                gate.Pass(seconds);
                now += seconds;
            }
            return (wanted, came, no, yes);
        }

        /// <summary>Whoever asks for more room than he needs is held sooner, and never gets what the rule itself forbids.</summary>
        [Test]
        public void ASpareChangeIsAskedOnTopOfTheRule()
        {
            var (sooner, both) = (0, 0);
            for (var seed = 1; seed <= 30; seed++)
            {
                var random = new Random(seed);
                LightGate one = new LightGate(), other = new LightGate();
                for (var i = 0; i < 200; i++)
                {
                    // Both have seen the same, for what only one of them lets through is taken from neither.
                    var at = LightBox.Around(random.Next(1080), random.Next(1500), 300 + random.Next(900), 300 + random.Next(900));
                    var light = (float)random.NextDouble();
                    one.Paint(LightSheet.Target).Lay(at, light, 1);
                    other.Paint(LightSheet.Target).Lay(at, light, 1);
                    bool plain = one.Shows(), more = other.Shows(spare: 2);
                    Assert.IsTrue(plain || !more, $"seed {seed}, picture {i}");
                    if (plain && more) both++;
                    if (plain != more)
                    {
                        sooner++;
                        break; // from here on their glasses differ
                    }
                    one.Pass(1 / 60f);
                    other.Pass(1 / 60f);
                }
            }
            Assert.Greater(sooner, 5);
            Assert.Greater(both, 30);
        }

        /// <summary>What is held goes when there is room, and not before.</summary>
        [Test]
        public void WhatIsHeldComesWhenThereIsRoom()
        {
            var gate = new LightGate();
            var last = false;
            var (changes, first, since) = (0, 0f, 0f);
            for (var i = 0; i < 240; i++)
            {
                var wants = i / 6 % 2 == 0;
                if (Ask(gate, wants) && wants != last)
                {
                    last = wants;
                    if (++changes == 1) first = i / 60f;
                    if (changes == 5) since = (i / 60f) - first;
                }
                gate.Pass(1 / 60f);
            }
            Assert.That(since, Is.InRange(1f, 1.3f), "the fifth change, the third time that light comes, waited for the first to be a second old");
            Assert.That(changes, Is.InRange(12, 16), "about four in each second");
        }

        /// <summary>Nothing flashes that nobody sees: a pause, or another size of the glass, leaves everything as it was.</summary>
        [Test]
        public void APauseMakesRoom()
        {
            var gate = new LightGate();
            for (var i = 0; i < 8; i++)
            {
                Ask(gate, i % 2 == 0);
                gate.Pass(.05f);
            }
            Assert.IsFalse(Ask(gate, true));
            gate.Pass(float.NaN);
            gate.Pass(-5);
            Assert.IsFalse(Ask(gate, true), "no time went by");
            gate.Pass(30);
            Assert.IsTrue(Ask(gate, true));
        }

        /// <summary>A small light may flash as often as it likes: WCAG counts none that is smaller than a quarter of what the eye sees sharply.</summary>
        [Test]
        public void SmallLightIsFree()
        {
            var gate = new LightGate();
            for (var i = 0; i < 120; i++)
            {
                gate.Paint(LightSheet.Target).Lay(LightBox.Around(500, 500, 280, 280), 1, i % 2);
                Assert.IsTrue(gate.Shows(), "picture " + i);
                gate.Pass(1 / 60f);
            }
            Assert.IsFalse(Enumerable.Range(0, 60).All(i =>
            {
                gate.Paint(LightSheet.Target).Lay(LightBox.Around(500, 500, 400, 400), 1, i % 2);
                var shows = gate.Shows();
                gate.Pass(1 / 60f);
                return shows;
            }), "a larger one may not");
        }

        [Test]
        public void ItMakesNoGarbage()
        {
            // A collection in the background takes the rest of a thread's block of memory away, and the counter then calls that made: up to 8 KB of nothing,
            // now and then. So none runs beside this. Unity's Mono has no such thing.
            var isMono = Type.GetType("Mono.Runtime") != null;
            if (isMono)
            {
                PaintingAndPassing();
                return;
            }
            var mode = GCSettings.LatencyMode;
            GCSettings.LatencyMode = GCLatencyMode.Batch;
            GC.Collect(); // waits for one that an earlier test began, or it ends in here: SheetTests.NoGarbage
            try { PaintingAndPassing(); }
            finally { GCSettings.LatencyMode = mode; }
        }

        private static void PaintingAndPassing()
        {
            var gate = new LightGate();
            var made = 0L;
            for (var i = 0; i < 600; i++)
            {
                var before = GC.GetAllocatedBytesForCurrentThread();
                for (var s = 0; s < Sheets; s++) gate.Paint((LightSheet)s).Lay(LightBox.Everywhere, s % 2, (i + s) % 3 / 2f);
                gate.Shows();
                gate.Pass(1 / 60f);
                if (i > 100) made += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.AreEqual(0, made);
        }

        private static bool Ask(LightGate gate, bool isLit)
        {
            gate.Paint(LightSheet.Flash).Lay(LightBox.Everywhere, 1, isLit ? 1 : 0);
            return gate.Shows();
        }

        private struct Cover
        {
            public LightBox Box;
            public float Light, Alpha;
        }

        /// <summary>One light or dark that goes on and off in a beat of its own.</summary>
        private sealed class Strobe
        {
            private readonly Foe _foe;
            private readonly Random _random;
            private readonly double _beat, _shift;
            private readonly float _light, _most;
            private LightBox _box;
            private float _noise;

            public Strobe(Foe foe, Random random, bool isOn)
            {
                (_foe, _random) = (foe, random);
                _beat = foe == Foe.Strobe ? .1 : foe == Foe.OnlyDark ? .08 + (random.NextDouble() * .12) : .06 + (random.NextDouble() * .4);
                _shift = foe == Foe.Strobe ? random.Next(2) * .1 : random.NextDouble();
                _light = foe == Foe.OnlyDark ? 0 : random.Next(3) == 0 ? (float)random.NextDouble() : random.Next(2);
                _most = isOn ? .3f + ((float)random.NextDouble() * .7f) : 0;
                _box = LightBox.Everywhere;
                if (foe == Foe.Halves) _box = LightBox.Around((float)random.NextDouble() * Wide, (float)random.NextDouble() * High, 300 + (random.Next(600)), 300 + random.Next(600));
            }

            public Cover At(double now)
            {
                var part = ((now + _shift) / _beat) % 2;
                if (_foe == Foe.Noise && _random.Next(2) == 0) _noise = (float)_random.NextDouble();
                var alpha = _foe == Foe.Noise ? _noise : _foe == Foe.Ramps ? (float)Math.Abs(1 - part) : part < 1 ? 1 : 0;
                return new Cover { Box = _box, Light = _light, Alpha = alpha * _most };
            }
        }

        /// <summary>
        /// WCAG 2.3.1 to the letter, for each point of a grid that is finer than the gate's and lies elsewhere: a change is a tenth of the greatest
        /// brightness or more, with the darker side below .8, against the one before.
        /// </summary>
        private sealed class Meter
        {
            private const int Every = 47;
            private readonly float[] _grounds;
            private readonly double[] _changes; // the last eight of each eye
            private readonly int[] _count;
            private readonly (float Black, float Part)[] _before;
            private readonly float[] _lowest, _highest;
            private readonly int[] _way;
            private readonly Dictionary<int, int> _most = new Dictionary<int, int>();
            private readonly int _across = (int)(Wide / Every) + 1, _down = (int)(High / Every) + 1;

            public Meter(float[] grounds)
            {
                _grounds = grounds;
                var eyes = _across * _down * grounds.Length;
                (_changes, _count, _before) = (new double[eyes * 8], new int[eyes], Enumerable.Repeat((-1f, 0f), _across * _down).ToArray());
                (_lowest, _highest, _way) = (Enumerable.Repeat(9f, eyes).ToArray(), Enumerable.Repeat(-9f, eyes).ToArray(), new int[eyes]);
                foreach (var changes in new[] { 2, 6, 7 }) _most[changes] = 0;
            }

            /// <summary>The largest area in which so many changes came within one second, on any of the grounds.</summary>
            public float Largest(int changes) => _most[changes] * Every * Every;

            public void Look(double now, Cover[] covers)
            {
                var isNew = false;
                for (var i = 0; i < _across * _down; i++)
                {
                    float x = (i % _across * Every) + 11, y = (i / _across * Every) + 5, black = 0, part = 1;
                    foreach (var cover in covers)
                    {
                        if (cover.Alpha <= 0 || x < cover.Box.Left || x > cover.Box.Right || y < cover.Box.Top || y > cover.Box.Bottom) continue;
                        black += (cover.Light - black) * cover.Alpha;
                        part *= 1 - cover.Alpha;
                    }
                    if (_before[i] == (black, part)) continue; // the same light cannot turn
                    _before[i] = (black, part);
                    for (var g = 0; g < _grounds.Length; g++) isNew |= See((i * _grounds.Length) + g, black + (part * _grounds[g]), now);
                }
                if (!isNew) return;
                foreach (var most in _most.Keys.ToArray())
                    for (var g = 0; g < _grounds.Length; g++)
                    {
                        var many = 0;
                        for (var i = g; i < _count.Length; i += _grounds.Length)
                            if (_count[i] >= most && _changes[(i * 8) + ((_count[i] - most) % 8)] > now - 1) many++;
                        _most[most] = Math.Max(_most[most], many);
                    }
            }

            private bool See(int eye, float light, double now)
            {
                (_lowest[eye], _highest[eye]) = (Math.Min(_lowest[eye], light), Math.Max(_highest[eye], light));
                var isBrighter = _way[eye] <= 0 && light >= _lowest[eye] + .1f && _lowest[eye] < .8f;
                var isDarker = _way[eye] >= 0 && light <= _highest[eye] - .1f && light < .8f;
                if (!isBrighter && !isDarker) return false;
                (_way[eye], _lowest[eye], _highest[eye]) = (isBrighter ? 1 : -1, light, light);
                _changes[(eye * 8) + (_count[eye]++ % 8)] = now;
                return true;
            }
        }
    }
}
