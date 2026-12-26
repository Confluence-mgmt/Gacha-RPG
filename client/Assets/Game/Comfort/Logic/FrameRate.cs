using System;

namespace Game.Comfort
{
    /// <summary>What Application.targetFrameRate gets. Left alone, Unity draws 30 frames on every phone.</summary>
    public static class FrameRate
    {
        public const int Normal = 60;
        public const int Saver = 30;

        /// <summary>
        /// A phone can only show frames that fit evenly into its screen's rate, and Unity goes down to the next that does: 60 on a
        /// 90 Hz screen would be 45. So without the saver it is the lowest fitting rate that is not under 60.
        /// Source: Unity's manual, Application.targetFrameRate.
        /// </summary>
        /// <param name="screenHertz">0 when nobody knows.</param>
        public static int For(bool batterySaver, double screenHertz)
        {
            if (batterySaver) return Saver;
            // 59.94 is a 60 Hz screen.
            var hertz = (int)Math.Round(screenHertz);
            return hertz < Normal ? Normal : (int)Math.Ceiling(hertz / (double)(hertz / Normal));
        }
    }
}
