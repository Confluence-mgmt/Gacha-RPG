using System;

namespace Game.Effects
{
    /// <summary>The shape of somebody large, as a small grid: so what burns before him is thinned where he is, and not in a box round him (ruling R105).</summary>
    public sealed class FoeOutline
    {
        public const int Side = 24;

        /// <summary>His box, from the middle of his feet, in units of the canvas. Down is more.</summary>
        public readonly float Left, Right, Top, Bottom;

        private readonly float[] _fills;

        /// <param name="fills">How much of each of the 24 x 24 places of the box he fills, 0 to 1, from the upper left on.</param>
        public FoeOutline(float left, float right, float top, float bottom, float[] fills)
        {
            if (fills.Length != Side * Side || !(right > left) || !(bottom > top)) throw new ArgumentException("an outline has 24 x 24 places in a box");
            (Left, Right, Top, Bottom, _fills) = (left, right, top, bottom, fills);
        }

        /// <summary>How much of him is here, from his feet: soft from one place to the next.</summary>
        public float At(float x, float y)
        {
            float across = ((x - Left) / (Right - Left) * Side) - .5f, down = ((y - Top) / (Bottom - Top) * Side) - .5f;
            int column = (int)Math.Floor(across), row = (int)Math.Floor(down);
            float right = across - column, low = down - row;
            return (((One(column, row) * (1 - right)) + (One(column + 1, row) * right)) * (1 - low)) + (((One(column, row + 1) * (1 - right)) + (One(column + 1, row + 1) * right)) * low);
        }

        private float One(int column, int row) => column < 0 || row < 0 || column >= Side || row >= Side ? 0 : _fills[(row * Side) + column];
    }
}
