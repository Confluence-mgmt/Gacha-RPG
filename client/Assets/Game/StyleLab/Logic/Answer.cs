using System;

namespace Game.StyleLab
{
    /// <summary>
    /// What a button does while and after a finger is on it (design add-on 7.1), as numbers over time in milliseconds. The clips
    /// in docs/style use the same curves.
    /// </summary>
    public sealed class Answer
    {
        private readonly float _press;
        private readonly float _release;
        private readonly float _ring;
        private readonly float _bell;

        public Answer(StyleTokens tokens)
        {
            _press = tokens.Time("press");
            _release = tokens.Time("release");
            _ring = tokens.Time("ring");
            _bell = tokens.Time("swing");
        }

        public float RingTime => _ring;
        public float BellTime => _bell;

        /// <summary>Size while the finger is down: to 96% in 80 ms.</summary>
        public float Pressed(float since) => 1 - .04f * Out(since / _press);

        /// <summary>Back in 120 ms, a little over and then exact. from: the size at the moment of the release.</summary>
        public float Released(float since, float from)
        {
            var p = Math.Min(1f, Math.Max(0f, since / _release));
            return from + (1 - from) * p + .035f * (float)Math.Sin(p * Math.PI);
        }

        /// <summary>18% darker in the same 80 ms.</summary>
        public float Darkness(float since) => .18f * Out(since / _press);

        /// <summary>One ring: how far it is on its way (0 to 1) and how much of it still shows. Null when it is over.</summary>
        public (float Way, float Alpha)? Ring(float since)
        {
            var p = since / _ring;
            return p < 0 || p >= 1 ? ((float, float)?)null : (Out(p), (1 - p) * .95f);
        }

        /// <summary>The Play bell swings out within 900 ms. Degrees.</summary>
        public float Swing(float since)
        {
            var p = since / _bell;
            return p <= 0 || p >= 1 ? 0 : 9 * (float)(Math.Sin(p * Math.PI * 4.5) * Math.Pow(1 - p, 1.6));
        }

        private static float Out(float p) => 1 - (float)Math.Pow(1 - Math.Min(1f, Math.Max(0f, p)), 3);
    }
}
