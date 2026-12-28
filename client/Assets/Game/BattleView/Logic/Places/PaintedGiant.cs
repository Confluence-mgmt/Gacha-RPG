using System;

namespace Game.BattleView
{
    /// <summary>
    /// The giant we own stands in for every boss who has no drawings of his own (T-033). One picture, moved by code: he breathes, throws himself into his blow, is thrown back and goes down.
    /// He looks to the right, as an enemy stands on the left.
    /// </summary>
    public static class PaintedGiant
    {
        public const string Picture = "Places/giant";
        public const int PictureWide = 1080, PictureHigh = 1064;

        /// <summary>The ground between his feet, in shares of the picture from its lower left.</summary>
        public const float SoleX = .49f, SoleY = .018f;

        /// <summary>The dark right under each foot, from the ground between them: to the right, up and how wide, in shares of his width. Without it he looks pasted on.</summary>
        public static readonly (float X, float Up, float Wide)[] Feet = { (-.35f, .006f, .27f), (.24f, .042f, .30f) };
        public const float FootShadow = .5f, FootFlat = .22f;

        /// <summary>Units of the canvas: half the field, as design add-on 6.2 says of a boss, a little less, so that his arm does not hide whoever fights him.</summary>
        public const float Wide = 500, High = Wide * PictureHigh / PictureWide;

        private const float BreathTicks = 96, Heavy = .4f;

        public static bool StandsFor(Figure figure) => figure.IsGiant && figure.IsEnemy;

        /// <summary>Forward and Up in units of the canvas, Lean in degrees, forward is more. Wide and High: how he is stretched. Light: 1 is as painted.</summary>
        public static (float Forward, float Up, float Lean, float Wide, float High, float Light) MoveOf(Pose pose, float ticks, bool isHelpless)
        {
            var part = Math.Min(1, Math.Max(0, ticks / Poses.Ticks(pose)));
            // He cannot be laid down as a small one can: he sinks, and fades as everybody does.
            if (pose == Pose.Ko) return (-20 * part, 0, -9 * part, 1 + (.03f * part), 1 - (.14f * part), 1 - (.4f * part));
            if (isHelpless) return (-14, 0, -6, 1.015f, .95f, .72f);
            if (pose == Pose.Idle)
            {
                var breath = (float)Math.Sin(ticks / BreathTicks * 2 * Math.PI);
                return (0, 0, .5f * breath, 1 - (.004f * breath), 1 + (.012f * breath), 1);
            }
            var plain = PlainLooks.MotionOf(pose, ticks, false);
            // Short legs that carry a mountain: he never leaps, his weight goes into the blow.
            return (plain.Forward * 1.7f, plain.Up * .3f, plain.Lean * Heavy, 1, 1, 1);
        }
    }
}
