using System;

namespace Game.Audio
{
    /// <summary>
    /// The instruments of the menus, number by number: wood, a plucked tongue of metal as on a thumb piano, breath, rope, and a little room around them.
    /// No bells (ruling R74) and no bare tone, which would be a beep: everything begins with the soft knock of a finger and dies away at once.
    /// </summary>
    internal sealed class Synth
    {
        public const int Rate = 24_000;

        /// <summary>Nothing jumps: it swells for 2 ms, and the end goes out over 15.</summary>
        private const float Swell = .002f, End = .015f;

        private readonly float[] _wave;
        private uint _dice;

        public Synth(float seconds, uint seed) => (_wave, _dice) = (new float[(int)(seconds * Rate)], 0x9E3779B9u ^ (seed * 2654435761u));

        /// <summary>A block of wood under a fingertip. A free bar has its partials at 1, 2.76 and 5.4; a soft tip leaves little of the high ones.</summary>
        public Synth Wood(float at, float note, float loud, float dying = 42, float hard = .3f)
        {
            Partial(at, note, loud, dying, .06f);
            Partial(at, note * 2.76f, loud * hard, dying * 1.7f);
            Partial(at, note * 5.4f, loud * hard * .3f, dying * 2.6f);
            return Breath(at, .012f, loud * .35f, 1800, 900);
        }

        /// <summary>
        /// A tongue of metal over a hollow box. It is held at one end, so its next partial is 6.27 times as high and gone at once; the box answers with the
        /// octave. Two of them a hair apart, which makes it warm.
        /// </summary>
        public Synth Tongue(float at, float note, float loud, float dying = 7)
        {
            Partial(at, note, loud * .6f, dying);
            Partial(at, note * 1.003f, loud * .4f, dying * 1.15f);
            Partial(at, note * 2, loud * .16f, dying * 1.8f);
            Partial(at, note * 6.27f, loud * .07f, dying * 9);
            Partial(at, note * .5f, loud * .2f, dying * 3);
            return Breath(at, .01f, loud * .25f, 2400, 1200);
        }

        /// <summary>Air or cloth: noise through a door that moves from one height to another.</summary>
        public Synth Breath(float at, float seconds, float loud, float from, float to)
        {
            var (first, count) = ((int)(at * Rate), (int)(seconds * Rate));
            float low = 0, band = 0;
            for (var i = 0; i < count && first + i < _wave.Length; i++)
            {
                var share = i / (float)count;
                var f = 2 * (float)Math.Sin(Math.PI * (from + (to - from) * share) / Rate);
                low += f * band;
                band += f * (Between(-1, 1) - low - 1.1f * band);
                var shape = (float)Math.Sin(Math.PI * Math.Pow(share, .6));
                _wave[first + i] += loud * band * shape * shape;
            }
            return this;
        }

        /// <summary>A tone with its octave and fifth that comes slowly and climbs or falls.</summary>
        public Synth Swells(float at, float seconds, float loud, float from, float to, float peakAt = .5f)
        {
            var (first, count) = ((int)(at * Rate), (int)(seconds * Rate));
            double turn = 0;
            for (var i = 0; i < count && first + i < _wave.Length; i++)
            {
                var share = i / (float)count;
                turn += 2 * Math.PI * from * Math.Pow(to / from, share) / Rate;
                var shape = share < peakAt ? Math.Sin(Math.PI / 2 * share / peakAt) : Math.Cos(Math.PI / 2 * (share - peakAt) / (1 - peakAt));
                _wave[first + i] += loud * (float)((Math.Sin(turn) + .35 * Math.Sin(2 * turn) + .15 * Math.Sin(3 * turn)) * shape * shape);
            }
            return this;
        }

        /// <summary>It creaks: many small jerks, closer and closer.</summary>
        public Synth Rope(float at, float seconds, float loud)
        {
            var gap = seconds / 6;
            for (var t = at; t < at + seconds; t += gap, gap = Math.Max(.006f, gap * .82f)) Partial(t, Between(300, 620), loud, 130);
            return this;
        }

        /// <summary>Four ways through a small wooden room, each a little darker with every turn. share: how much of it.</summary>
        public Synth Room(float share, float stays = .62f)
        {
            var dry = (float[])_wave.Clone();
            foreach (var delay in new[] { 713, 787, 907, 1009 })
            {
                var line = new float[delay];
                float dark = 0;
                for (var i = 0; i < dry.Length; i++)
                {
                    var back = line[i % delay];
                    dark += .45f * (back - dark);
                    line[i % delay] = dry[i] + stays * dark;
                    _wave[i] += share * .25f * back;
                }
            }
            return this;
        }

        /// <param name="decibels">How loud it is on a phone, as <see cref="Loudness"/> measures it. So no sound jumps out of the row.</param>
        public float[] Done(float decibels)
        {
            var end = (int)(End * Rate);
            for (var i = 0; i < _wave.Length; i++) _wave[i] *= Math.Min(1, (_wave.Length - 1 - i) / (float)end);
            var by = (float)Math.Pow(10, (decibels - Loudness(_wave)) / 20);
            for (var i = 0; i < _wave.Length; i++) _wave[i] *= by;
            return _wave;
        }

        /// <summary>
        /// The loudest 50 ms, in decibels under the most there can be. Without what lies below 400 Hz, which the small speaker of a phone hardly plays.
        /// </summary>
        public static float Loudness(float[] wave)
        {
            const int window = Rate / 20, step = Rate / 100;
            var keep = (float)Math.Exp(-2 * Math.PI * 400 / Rate);
            var sums = new double[wave.Length + 1];
            float before = 0, high = 0;
            for (var i = 0; i < wave.Length; i++)
            {
                high = keep * (high + wave[i] - before);
                before = wave[i];
                sums[i + 1] = sums[i] + (double)high * high;
            }
            double most = 1e-12;
            for (var i = 0; i < wave.Length; i += step) most = Math.Max(most, sums[Math.Min(wave.Length, i + window)] - sums[i]);
            return (float)(10 * Math.Log10(most / window));
        }

        /// <param name="sinks">How much higher it begins, as wood does under a finger.</param>
        private void Partial(float at, float note, float loud, float dying, float sinks = 0)
        {
            if (note * 2.2f > Rate) return;
            var first = (int)(at * Rate);
            double turn = 0;
            for (var i = first; i < _wave.Length; i++)
            {
                var t = (i - first) / (float)Rate;
                if (dying * t > 9) return;
                var swell = t < Swell ? .5 - .5 * Math.Cos(Math.PI * t / Swell) : 1;
                _wave[i] += loud * (float)(swell * Math.Sin(turn) * Math.Exp(-dying * t));
                turn += 2 * Math.PI * note * (1 + sinks * Math.Exp(-90 * t)) / Rate;
            }
        }

        private float Between(float least, float most)
        {
            _dice ^= _dice << 13;
            _dice ^= _dice >> 17;
            _dice ^= _dice << 5;
            return least + (most - least) * (_dice / (float)uint.MaxValue);
        }
    }
}
