using System;

namespace Game.Effects
{
    /// <summary>Every shape there is. Each element has its own: Fire curls, Water arcs, Earth breaks, Light rays, Dark smears (spec 15.5).</summary>
    public enum EffectCell
    {
        // 256 x 256. A tongue and a spike stand on their lower end, an arc bulges to the right, a crack, a ray and a smear go from left to right.
        Tongue1, Tongue2, Tongue3, Tongue4, Swirl, Arc, Rings, Spike1, Spike2, Crack1, Crack2, Star, Ray, Halo, Smear1, Smear2, Smear3, Void, Flame, Wave, Crown,
        // 128 x 128
        Ember, Drop, Rock1, Rock2, Rock3, Rock4, Glint, Fleck, Shine,
    }

    /// <summary>
    /// All shapes in one picture, worked out pixel by pixel before a fight: stand-ins until somebody paints them (ruling R58). Two bytes a
    /// pixel. The first says how much is there, the second how white-hot it is. Whoever paints it anew keeps the places and changes nothing else.
    /// </summary>
    public static class EffectAtlas
    {
        public const int Width = 2048, Height = 768, Bytes = Width * Height * 2;

        private const int Large = 256, Small = 128, Across = Width / Large, FirstSmall = (int)EffectCell.Ember;

        /// <summary>Its lowest left pixel, and how wide and high it is.</summary>
        public static (int X, int Y, int Size) PlaceOf(EffectCell cell)
        {
            var at = (int)cell;
            if (at < FirstSmall) return (at % Across * Large, at / Across * Large, Large);
            var small = at - FirstSmall;
            at = FirstSmall + (small / 4);
            return ((at % Across * Large) + (small % 2 * Small), (at / Across * Large) + (small / 2 % 2 * Small), Small);
        }

        /// <summary>From the lower left, 0 to 1.</summary>
        internal static (float Left, float Bottom, float Right, float Top) Within(EffectCell cell)
        {
            var (x, y, size) = PlaceOf(cell);
            return (x / (float)Width, y / (float)Height, (x + size) / (float)Width, (y + size) / (float)Height);
        }

        /// <summary>The lowest row first, as Unity wants it. Takes a moment, so not on the main thread.</summary>
        public static byte[] Paint()
        {
            var bytes = new byte[Bytes];
            foreach (EffectCell cell in Enum.GetValues(typeof(EffectCell)))
            {
                var (left, bottom, size) = PlaceOf(cell);
                var shape = EffectShapes.Of(cell);
                for (var row = 0; row < size; row++)
                    for (var column = 0; column < size; column++)
                    {
                        // From -1 to 1, y upward. The rim stays empty, so that no neighbour shines in.
                        float x = ((column + .5f) / size * 2) - 1, y = ((row + .5f) / size * 2) - 1;
                        var rim = Math.Min(1, (1 - Math.Max(Math.Abs(x), Math.Abs(y))) * size / 12);
                        var (there, hot) = shape(x, y);
                        var at = (((bottom + row) * Width) + left + column) * 2;
                        bytes[at] = Byte(there * rim);
                        bytes[at + 1] = Byte(hot * rim);
                    }
            }
            return bytes;
        }

        private static byte Byte(float share) => (byte)((share > 0 ? Math.Min(1, share) : 0) * 255);
    }
}
