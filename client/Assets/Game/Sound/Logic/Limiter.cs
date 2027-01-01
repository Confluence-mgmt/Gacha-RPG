using System;

namespace Game.Audio
{
    /// <summary>
    /// The last thing before the speaker. When much comes together it is turned down for a moment, so that it never clips. It acts at once and lets go slowly. Runs on the thread of the
    /// sound, so it makes nothing and waits for nobody.
    /// </summary>
    public sealed class Limiter
    {
        /// <summary>One decibel under full is what the makers of phones and consoles ask for; between two numbers the wave goes nearly a decibel higher (Meter.TruePeak, with the whole first fight).</summary>
        public const float Ceiling = .8f;
        private const float BackSeconds = .12f;

        private float _gain = 1;

        /// <param name="data">All channels, one after the other.</param>
        public void Run(float[] data, int channels, int rate)
        {
            if (channels < 1 || rate < 1) return;
            var back = 1 - (float)Math.Exp(-1 / (BackSeconds * rate));
            for (var i = 0; i + channels <= data.Length; i += channels)
            {
                float most = 0;
                for (var c = 0; c < channels; c++) most = Math.Max(most, Math.Abs(data[i + c]));
                _gain += (1 - _gain) * back;
                if (most * _gain > Ceiling) _gain = Ceiling / most;
                if (_gain >= .9999f) continue;
                for (var c = 0; c < channels; c++) data[i + c] *= _gain;
            }
        }
    }
}
