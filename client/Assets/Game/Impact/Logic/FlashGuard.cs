namespace Game.Impact
{
    /// <summary>
    /// Never more than so many flashes in any one second (spec 15.5; WCAG 2.3.1 says three). Whatever wants to flash asks here first, and does
    /// without if there were too many. On a real clock: eyes do not care whether the fight runs at 2x.
    /// </summary>
    public sealed class FlashGuard
    {
        // A little more than a second, so that no rounding of picture times makes four.
        private const double Second = 1.02;

        private readonly double[] _times;
        private int _next;

        public FlashGuard(int perSecond)
        {
            _times = new double[perSecond];
            Forget();
        }

        /// <param name="most">Only if there were fewer than so many: what counts less leaves room for what counts more.</param>
        public bool Ask(double now, int most)
        {
            var count = 0;
            foreach (var time in _times)
                if (now - time < Second) count++;
            if (count >= most || count >= _times.Length) return false;
            _times[_next] = now; // the oldest one, for they come in order
            _next = (_next + 1) % _times.Length;
            return true;
        }

        private void Forget()
        {
            for (var i = 0; i < _times.Length; i++) _times[i] = double.NegativeInfinity;
        }
    }
}
