using System;

namespace Game.App
{
    /// <summary>A part of the screen, in shares of it: 0 is left or bottom, 1 is right or top.</summary>
    public readonly struct ScreenShare
    {
        public ScreenShare(float left, float bottom, float right, float top)
        {
            Left = left;
            Bottom = bottom;
            Right = right;
            Top = top;
        }

        public float Left { get; }
        public float Bottom { get; }
        public float Right { get; }
        public float Top { get; }
    }

    public static class SafeAreaMath
    {
        public static readonly ScreenShare Whole = new ScreenShare(0, 0, 1, 1);

        /// <summary>
        /// Where content may go. Pixels from the bottom left, as UnityEngine.Screen.safeArea gives them. During a turn or a
        /// start a phone can report nonsense for a moment: then it is the whole screen, never an empty one.
        /// </summary>
        public static ScreenShare Share(float x, float y, float width, float height, float screenWidth, float screenHeight)
        {
            if (!(screenWidth > 0) || !(screenHeight > 0)) return Whole;
            var left = Clamp(x / screenWidth);
            var bottom = Clamp(y / screenHeight);
            var right = Clamp((x + width) / screenWidth);
            var top = Clamp((y + height) / screenHeight);
            return right > left && top > bottom ? new ScreenShare(left, bottom, right, top) : Whole;
        }

        private static float Clamp(float value) => Math.Min(1f, Math.Max(0f, value));
    }
}
