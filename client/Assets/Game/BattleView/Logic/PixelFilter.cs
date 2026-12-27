using System;

namespace Game.BattleView
{
    /// <summary>
    /// The usual way of pixel games to show art at a size that is no whole number: enlarge it by the next whole number, then bring that to size
    /// with a soft edge of less than one pixel of the glass. At whole numbers nothing is mixed. Shaders/Resources/Figures.shader does the
    /// same steps for each pixel of the glass, and FieldTests compares the two: change both.
    /// </summary>
    public static class PixelFilter
    {
        /// <summary>Which point of the art to read, with a way of one pixel of the art from middle to middle. Works across and down alike.</summary>
        /// <param name="pixel">Where the middle of a pixel of the glass lies in the art, in pixels of the art.</param>
        /// <param name="size">Pixels of the glass for one pixel of the art.</param>
        public static float Where(float pixel, float size)
        {
            var whole = (float)Math.Max(1, Math.Ceiling(size - .01f));
            var middle = (float)Math.Floor(pixel) + .5f;
            var aside = pixel - middle;
            var pure = .5f - .5f / whole;
            return middle + (aside - Math.Min(pure, Math.Max(-pure, aside))) * whole;
        }
    }
}
