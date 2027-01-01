using System;
using Game.Comfort;

namespace Game.Haptics
{
    /// <summary>
    /// Between what happens and the motor: one picture, one shake, the one that matters most, and never more than the limit. What comes too soon or while it is switched off is
    /// gone: a late shake fits nothing that is seen.
    /// </summary>
    public sealed class FeelGate
    {
        /// <summary>The limit (docs/POLISH_GUIDE.md, part 6: our guess, to be tried on a phone). From one shake to the next passes an even share of a second.</summary>
        public const int MostInASecond = 2;

        private const float Gap = 1f / MostInASecond;

        private readonly Func<bool> _isOn;
        private float _since = Gap;
        private Feel? _next;

        /// <param name="isOn">The switch in the options.</param>
        public FeelGate(Func<bool> isOn) => _isOn = isOn;

        public void Say(Feel feel)
        {
            if (_next == null || feel > _next) _next = feel;
        }

        /// <summary>Once for each picture, after everything in it has happened. False: nothing is felt.</summary>
        public bool Take(float seconds, out Feel feel)
        {
            _since += seconds;
            var next = _next;
            _next = null;
            feel = next ?? default;
            if (next == null || _since < Gap || !_isOn()) return false;
            _since = 0;
            return true;
        }
    }
}
