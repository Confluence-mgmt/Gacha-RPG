using System;

namespace Game.Motion
{
    /// <summary>
    /// Which pixel of the drawing is seen where, when it is stretched or coat and hair hang behind. Whole pixels are doubled or left out, so that none
    /// is larger than another (R75). Play/Resources/MotionBody.shader does the same for each pixel of the glass, and BodyTests compares the two: change both.
    /// </summary>
    public static class BodyPixels
    {
        /// <param name="column">Of the picture on the glass, in pixels of the art from the soles. 0 is the first to the right of them.</param>
        /// <param name="row">0 is the first above them.</param>
        public static (int Column, int Row) From(int column, int row, int frame, int rows, int columns, int sway)
        {
            var (x, y) = ((int)Math.Floor((column + .5) * frame / columns), (int)Math.Floor((row + .5) * frame / rows));
            return (x - (int)Behind(x, y, sway), y);
        }

        /// <summary>
        /// By how many pixels what lies behind the body hangs back, most at its end. The two heights are those of the hair and the coat of u01, as in
        /// the film. Whoever has no such thing there says "stiff" in his sheets.
        /// </summary>
        private static float Behind(float x, float y, float sway)
        {
            var hair = Clamp((103 - y) / 10) * Clamp((y - 59) / 12);
            var coat = Clamp((45 - y) / 8) * Clamp((y - 9) / 8);
            var end = Clamp((x - 6) / 22);
            return Round(sway * end * Max(hair * .75f, coat));
        }

        private static float Clamp(float share) => Math.Min(1, Math.Max(0, share));
        private static float Round(float value) => (float)Math.Round(value);
        private static float Max(float a, float b) => Math.Max(a, b);
    }
}
