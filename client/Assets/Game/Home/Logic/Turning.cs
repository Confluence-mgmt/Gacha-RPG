using System;

namespace Game.Home
{
    /// <summary>
    /// Several things of which one stands, and that change places softly. Where it is now is a number without a step: 2.4 is less than half way from
    /// the third to the fourth. So a swipe while it moves goes on from there, and nothing ever jumps.
    /// </summary>
    public sealed class Turning
    {
        private readonly float _lasts;
        private float _from, _since;

        /// <param name="lasts">One change, in milliseconds.</param>
        public Turning(float lasts) => _lasts = lasts;

        /// <summary>Where it is, and where it goes. Both go on below 0 and over the last one: see Of.</summary>
        public float At { get; private set; }
        public int To { get; private set; }

        public bool Moves => At != To;

        /// <summary>way: 1 the next one, -1 the one before.</summary>
        public void Turn(int way)
        {
            // Never further than one from what is seen: many swipes do not make it run.
            var next = To + Math.Sign(way);
            if (Math.Abs(next - At) >= 2) return;
            (To, _from, _since) = (next, At, 0);
        }

        /// <summary>True: something moved.</summary>
        public bool Tick(float milliseconds)
        {
            if (!Moves) return false;
            _since += milliseconds;
            var share = Math.Min(1, _since / _lasts);
            At = share >= 1 ? To : _from + (To - _from) * share * share * (3 - 2 * share); // slow, fast, slow
            return true;
        }

        /// <summary>Which of so many a place in the row is, round and round.</summary>
        public static int Of(int at, int count) => ((at % count) + count) % count;
    }
}
