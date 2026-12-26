using System;

namespace Game.UiKit.Tests
{
    /// <summary>Lays one picture over another, as the glass of a phone shows them. Red, green, blue, alpha, one byte each, as sRGB.</summary>
    public static class CapturePixels
    {
        private const int Fine = 1 << 14;
        private static readonly float[] Light = new float[256];
        private static readonly byte[] Shown = new byte[Fine + 1];

        static CapturePixels()
        {
            for (var i = 0; i < 256; i++)
            {
                var v = i / 255.0;
                Light[i] = (float)(v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4));
            }
            for (var i = 0; i <= Fine; i++)
            {
                var v = i / (double)Fine;
                Shown[i] = (byte)Math.Round(255 * (v <= .0031308 ? v * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - .055));
            }
        }

        /// <summary>Changes below. The colors of above are multiplied with their alpha already: that is what drawing on a clear ground leaves. Light adds up, not sRGB.</summary>
        public static void Over(byte[] below, byte[] above)
        {
            if (below.Length != above.Length || below.Length % 4 != 0) throw new ArgumentException($"{below.Length} and {above.Length} bytes do not fit");
            for (var i = 0; i < below.Length; i += 4)
            {
                var alpha = above[i + 3];
                if (alpha == 0 && above[i] == 0 && above[i + 1] == 0 && above[i + 2] == 0) continue;
                var rest = 1 - alpha / 255f;
                for (var c = i; c < i + 3; c++)
                    below[c] = alpha == 255 ? above[c] : Shown[(int)(Math.Min(1, Light[above[c]] + rest * Light[below[c]]) * Fine + .5f)];
            }
        }

        public static byte[] WithoutAlpha(byte[] pixels)
        {
            var plain = new byte[pixels.Length / 4 * 3];
            for (int from = 0, to = 0; from < pixels.Length; from += 4)
            {
                plain[to++] = pixels[from];
                plain[to++] = pixels[from + 1];
                plain[to++] = pixels[from + 2];
            }
            return plain;
        }
    }
}
