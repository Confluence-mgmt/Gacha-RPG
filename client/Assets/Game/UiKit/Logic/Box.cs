using System;

namespace Game.UiKit
{
    /// <summary>x and y are the top left corner, y grows downwards, one unit is one unit of the 1080 wide canvas.</summary>
    public readonly struct Box : IEquatable<Box>
    {
        public Box(float x, float y, float width, float height)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
        }

        public float X { get; }
        public float Y { get; }
        public float Width { get; }
        public float Height { get; }
        public float Right => X + Width;
        public float Bottom => Y + Height;
        public float MiddleX => X + Width / 2;
        public float MiddleY => Y + Height / 2;

        /// <summary>A part of this box, from its own top left corner.</summary>
        public Box Part(float x, float y, float width, float height) => new Box(X + x, Y + y, width, height);

        public Box Grown(float by) => new Box(X - by, Y - by, Width + 2 * by, Height + 2 * by);
        public Box Moved(float x, float y) => new Box(X + x, Y + y, Width, Height);

        /// <summary>The same middle, at least this big.</summary>
        public Box AtLeast(float width, float height)
        {
            var w = Math.Max(Width, width);
            var h = Math.Max(Height, height);
            return new Box(MiddleX - w / 2, MiddleY - h / 2, w, h);
        }

        /// <summary>What both have in common, or null.</summary>
        public Box? Within(Box other)
        {
            float x = Math.Max(X, other.X), y = Math.Max(Y, other.Y), right = Math.Min(Right, other.Right), bottom = Math.Min(Bottom, other.Bottom);
            return right > x && bottom > y ? new Box(x, y, right - x, bottom - y) : (Box?)null;
        }

        public bool Holds(float x, float y) => x >= X && x <= Right && y >= Y && y <= Bottom;
        public bool Equals(Box other) => X == other.X && Y == other.Y && Width == other.Width && Height == other.Height;
        public override bool Equals(object? obj) => obj is Box other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y, Width, Height);
        public override string ToString() => FormattableString.Invariant($"[{X}, {Y}, {Width}, {Height}]");
    }
}
