using System;

namespace Game.Effects
{
    /// <summary>Every shape there is. Each element has its own: Fire curls, Water arcs, Earth breaks, Light rays, Dark smears (spec 15.5).</summary>
    public enum EffectCell
    {
        // 256 x 256. A tongue and a spike stand on their lower end, an arc bulges to the right, a crack, a ray and a smear go from left to right.
        Tongue1, Tongue2, Tongue3, Tongue4, Swirl, Arc, Rings, Spike1, Spike2, Crack1, Crack2, Star, Ray, Halo, Smear1, Smear2, Smear3, Void, Flame, Wave, Crown,
        // 128 x 128
        Ember, Drop, Rock1, Rock2, Rock3, Rock4, Glint, Fleck, Shine, Leaf,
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
        public static (float Left, float Bottom, float Right, float Top) Within(EffectCell cell)
        {
            var (x, y, size) = PlaceOf(cell);
            return (x / (float)Width, y / (float)Height, (x + size) / (float)Width, (y + size) / (float)Height);
        }

        /// <summary>So many parts of a shape, across and down, for <see cref="CoarseOf"/>.</summary>
        public const int Fine = 16, CoarseMean = Fine * Fine * 2;

        /// <summary>
        /// The same shape in a few parts, for whoever asks how much light it brings and not how it looks: how much is there and how hot, the lowest row
        /// first. The last two numbers are those of the whole shape.
        /// </summary>
        public static float[] CoarseOf(EffectCell cell) => cell == Whole ? Coarse.Whole : Coarse.All[(int)cell];

        /// <summary>All of it is there. A piece of a painted picture is measured by it. It has no place in the atlas and is never drawn from it.</summary>
        public const EffectCell Whole = (EffectCell)99;

        private static class Coarse
        {
            public static readonly float[] Whole = Array.ConvertAll(new float[CoarseMean + 2], _ => 1f);
            public static readonly float[][] All = Array.ConvertAll((EffectCell[])Enum.GetValues(typeof(EffectCell)), Make);

            private static float[] Make(EffectCell cell)
            {
                const int looks = 4;
                var parts = new float[CoarseMean + 2];
                var shape = EffectShapes.Of(cell);
                for (var i = 0; i < Fine * Fine * looks * looks; i++)
                {
                    int column = i % (Fine * looks), row = i / (Fine * looks);
                    float x = ((column + .5f) / (Fine * looks) * 2) - 1, y = ((row + .5f) / (Fine * looks) * 2) - 1;
                    var (there, hot) = shape(x, y);
                    var at = ((row / looks * Fine) + (column / looks)) * 2;
                    parts[at] += Math.Min(1, Math.Max(0, there)) / looks / looks;
                    parts[at + 1] += Math.Min(1, Math.Max(0, hot)) / looks / looks;
                }
                for (var i = 0; i < CoarseMean; i++) parts[CoarseMean + (i % 2)] += parts[i] / Fine / Fine;
                return parts;
            }
        }

        /// <summary>The lowest row first, as Unity wants it. Takes a moment, so not on the main thread.</summary>
        public static byte[] Paint()
        {
            CoarseOf(EffectCell.Shine); // these too, and not when the first effect burns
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
                        var rim = Math.Min(1, (1 - Math.Max(Math.Abs(x), Math.Abs(y))) / .1875f); // over a tenth of it: a shape that reaches its frame must not end in a line there (T-264)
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
