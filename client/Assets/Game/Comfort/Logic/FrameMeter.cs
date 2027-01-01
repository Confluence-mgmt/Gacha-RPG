#if UNITY_EDITOR || GAME_TEST_BUILD || !UNITY_5_3_OR_NEWER
using System;
using System.Globalization;

namespace Game.Comfort
{
    /// <summary>
    /// How much work each frame of one fight was, for the processor and for the graphics, in one line of the log: the middle one, and the one that only the worst hundredth
    /// reaches. Counted in tenths of a millisecond, so it makes no garbage however long the fight is. Only in a test build. Who feeds it: FrameWatch.
    /// </summary>
    public sealed class FrameMeter
    {
        /// <summary>Unity tells the times of a frame four frames later, and the one before the first still held the loading.</summary>
        public const int Late = 5;

        private readonly Times _processor = new Times(), _graphics = new Times();
        private int _skipped, _frames, _slow, _stuck;
        private double _all;

        /// <param name="frame">From one picture to the next, waiting included, in milliseconds.</param>
        /// <param name="processor">The work alone. 0 or less: nobody knows.</param>
        /// <param name="graphics">The same.</param>
        public void Add(double frame, double processor, double graphics)
        {
            if (_skipped < Late)
            {
                _skipped++;
                return;
            }
            _frames++;
            _all += frame;
            if (frame > 34) _slow++;
            if (frame > 50) _stuck++;
            _processor.Add(processor);
            _graphics.Add(graphics);
        }

        /// <summary>Of the fight that is over now, and the next one begins. Null: there was none.</summary>
        /// <param name="about">Which fight, which phone.</param>
        public string? Line(string about)
        {
            var line = _frames == 0 ? null : string.Format(CultureInfo.InvariantCulture, "frame meter: {0} | {1} frames in {2:0.0} s, over 34 ms {3:0.0}%, over 50 ms {4} | processor ms: {5} | graphics ms: {6}",
                about, _frames, _all / 1000, 100.0 * _slow / _frames, _stuck, _processor.Say(_frames), _graphics.Say(_frames));
            (_skipped, _frames, _slow, _stuck, _all) = (0, 0, 0, 0, 0);
            _processor.Clear();
            _graphics.Clear();
            return line;
        }

        private sealed class Times
        {
            private const int Steps = 2500; // a quarter of a second. What is longer is in the last one

            private readonly int[] _count = new int[Steps + 1];
            private int _told;
            private double _longest;

            public void Add(double milliseconds)
            {
                if (!(milliseconds > 0) || double.IsInfinity(milliseconds)) return;
                _told++;
                _longest = Math.Max(_longest, milliseconds);
                _count[(int)Math.Min(Steps, Math.Round(milliseconds * 10))]++;
            }

            public string Say(int frames) => _told == 0 ? "not told" : string.Format(CultureInfo.InvariantCulture, "middle {0:0.0}, worst 1% {1:0.0}, longest {2:0.0}{3}",
                Reached(.5), Reached(.99), _longest, _told == frames ? "" : $", told for {_told} of {frames}");

            /// <summary>So long or longer were all frames after this share of them.</summary>
            private double Reached(double share)
            {
                var rank = (int)(share * _told) + 1;
                for (int i = 0, passed = 0; i < Steps; i++)
                    if ((passed += _count[i]) >= rank) return i / 10.0;
                return _longest;
            }

            public void Clear()
            {
                Array.Clear(_count, 0, _count.Length);
                (_told, _longest) = (0, 0);
            }
        }
    }
}
#endif
