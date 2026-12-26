using System;
using Game.Sim;

namespace Game.BattleView
{
    /// <summary>The stand-ins for the art of T-034: simple bodies, in the frames that the pictures will have.</summary>
    public enum PlainShape { Person, Beast, Giant }

    /// <summary>A colour, 0 to 1 each. Plain, so that dotnet can test it.</summary>
    public readonly struct Tint
    {
        public Tint(float r, float g, float b)
        {
            R = r;
            G = g;
            B = b;
        }

        public float R { get; }
        public float G { get; }
        public float B { get; }

        public Tint Towards(Tint other, float share) =>
            new Tint(R + ((other.R - R) * share), G + ((other.G - G) * share), B + ((other.B - B) * share));
    }

    /// <summary>How a stand-in moves: added to where the figure stands, in pixels of its frame, before it is turned to its side.</summary>
    public readonly struct PlainMotion
    {
        public PlainMotion(float forward, float up, float lean, float flash)
        {
            Forward = forward;
            Up = up;
            Lean = lean;
            Flash = flash;
        }

        /// <summary>Towards the other side.</summary>
        public float Forward { get; }
        public float Up { get; }

        /// <summary>Degrees around the feet, forward.</summary>
        public float Lean { get; }

        /// <summary>0: its own colour, 1: white.</summary>
        public float Flash { get; }
    }

    public static class PlainLooks
    {
        // Quiet colours, darker than white, so that a flash can be seen.
        private static readonly Tint White = new Tint(1, 1, 1);
        private static readonly Tint[] ByElement =
        {
            new Tint(0.60f, 0.62f, 0.68f), new Tint(0.90f, 0.40f, 0.28f), new Tint(0.30f, 0.58f, 0.92f),
            new Tint(0.40f, 0.72f, 0.38f), new Tint(0.92f, 0.80f, 0.42f), new Tint(0.62f, 0.42f, 0.84f),
        };

        public static Tint Of(Element element) => ByElement[(int)element];

        public static Tint Flashed(Tint tint, float flash) => tint.Towards(White, flash);

        public static PlainShape ShapeOf(Figure figure) =>
            figure.IsGiant ? PlainShape.Giant : figure.IsEnemy && figure.Unit.Config.Race != Race.Demon ? PlainShape.Beast : PlainShape.Person;

        /// <param name="ticks">Since the pose began.</param>
        public static PlainMotion MotionOf(Pose pose, float ticks, bool helpless)
        {
            var part = Math.Min(1, Math.Max(0, ticks / Poses.Ticks(pose)));
            if (helpless && pose != Pose.Ko) return new PlainMotion(0, 0, -10, pose == Pose.Hit ? 1 - part : 0);
            return pose switch
            {
                Pose.Move => new PlainMotion(0, 8 * Math.Abs(Wave(ticks / Poses.Ticks(Pose.Move) * 2)), 6, 0),
                Pose.Basic1 => new PlainMotion(36 * Strike(part), 0, 12 * Strike(part), 0),
                Pose.Basic2 => new PlainMotion(36 * Strike(part), 0, 4 * Strike(part), 0),
                Pose.Basic3 => new PlainMotion(28 * Strike(part), 18 * Strike(part), 16 * Strike(part), 0),
                Pose.Skill => new PlainMotion(56 * Strike(part), 0, 18 * Strike(part), 0.25f * (1 - part)),
                Pose.Arts => new PlainMotion(60 * Strike(part), 40 * Strike(part), 20 * Strike(part), 0.5f * (1 - part)),
                Pose.TrueArts => new PlainMotion(70 * Strike(part), 60 * Strike(part), 24 * Strike(part), 0.7f * (1 - part)),
                Pose.SuperArts => new PlainMotion(80 * Strike(part), 80 * Strike(part), 28 * Strike(part), 0.85f * (1 - part)),
                Pose.Hit => new PlainMotion(-14 * (1 - part), 0, -8 * (1 - part), 0.8f * (1 - part)),
                Pose.Guard => new PlainMotion(-6, 0, -4, 0),
                Pose.Victory => new PlainMotion(0, 24 * Math.Abs(Wave(ticks / Poses.Ticks(Pose.Victory) * 2)), 0, 0),
                Pose.Ko => new PlainMotion(0, 0, -84 * part, 0),
                _ => new PlainMotion(0, 4 * Wave(ticks / Poses.Ticks(Pose.Idle)), 0, 0),
            };
        }

        /// <summary>
        /// One pixel of a stand-in: how light (0 to 1) and how solid. The frame is 1 wide and 1 high, y from the top. It looks to the
        /// left, as all pictures do, so a wrong mirror shows at once.
        /// </summary>
        public static (float Light, float Solid) Pixel(PlainShape shape, float x, float y, float pixel)
        {
            var body = Distance(shape, x, y);
            const float edge = 0.016f;
            var solid = Cover(body, pixel);
            var inside = Cover(body + edge, pixel);
            // Light comes from above. A dark edge keeps two figures apart.
            var light = 0.16f + (inside * (0.84f - (0.3f * y)));
            var (eyeX, eyeY, eye) = shape switch
            {
                PlainShape.Person => (0.455f, 0.325f, 0.016f),
                PlainShape.Beast => (0.255f, 0.565f, 0.016f),
                _ => (0.27f, 0.36f, 0.022f),
            };
            var seen = Cover(Circle(x, y, eyeX, eyeY, eye), pixel);
            return (light + ((0.08f - light) * seen), solid);
        }

        /// <summary>The whole picture for a texture: four bytes a pixel, red green blue alpha, the lowest row first. Takes a moment, so not on the main thread.</summary>
        public static byte[] Paint(PlainShape shape, int size)
        {
            var bytes = new byte[size * size * 4];
            for (var row = 0; row < size; row++)
                for (var column = 0; column < size; column++)
                {
                    var (light, solid) = Pixel(shape, (column + 0.5f) / size, 1 - ((row + 0.5f) / size), 1f / size);
                    var at = ((row * size) + column) * 4;
                    bytes[at] = bytes[at + 1] = bytes[at + 2] = (byte)(light * 255);
                    bytes[at + 3] = (byte)(solid * 255);
                }
            return bytes;
        }

        /// <summary>A white dot with a soft edge: shadows, light and hits.</summary>
        public static byte[] PaintDot(int size)
        {
            var bytes = new byte[size * size * 4];
            for (var i = 0; i < size * size; i++)
            {
                var far = Length((((i % size) + 0.5f) / size) - 0.5f, (((i / size) + 0.5f) / size) - 0.5f) * 2;
                bytes[i * 4] = bytes[(i * 4) + 1] = bytes[(i * 4) + 2] = 255;
                bytes[(i * 4) + 3] = (byte)(255 * Math.Min(1, Math.Max(0, (1 - far) * 2.5f)));
            }
            return bytes;
        }

        // Signed distances, below 0 is inside: https://iquilezles.org/articles/distfunctions2d (the ideas, circle and capsule).
        private static float Distance(PlainShape shape, float x, float y)
        {
            // Feet at 344 of 384 and the top at 84, so 260 high.
            switch (shape)
            {
                case PlainShape.Person:
                    return Min(
                        Circle(x, y, 0.49f, 0.33f, 0.111f),
                        Capsule(x, y, 0.5f, 0.53f, 0.5f, 0.66f, 0.11f),
                        Capsule(x, y, 0.45f, 0.72f, 0.44f, 0.856f, 0.04f),
                        Capsule(x, y, 0.55f, 0.72f, 0.57f, 0.856f, 0.04f),
                        Capsule(x, y, 0.45f, 0.53f, 0.31f, 0.58f, 0.034f),
                        Capsule(x, y, 0.31f, 0.65f, 0.25f, 0.36f, 0.018f));
                case PlainShape.Beast:
                    return Min(
                        Capsule(x, y, 0.38f, 0.65f, 0.63f, 0.63f, 0.125f),
                        Circle(x, y, 0.29f, 0.59f, 0.095f),
                        Capsule(x, y, 0.29f, 0.53f, 0.34f, 0.43f, 0.03f),
                        Capsule(x, y, 0.38f, 0.74f, 0.36f, 0.858f, 0.038f),
                        Capsule(x, y, 0.62f, 0.74f, 0.64f, 0.858f, 0.038f),
                        Capsule(x, y, 0.72f, 0.6f, 0.84f, 0.48f, 0.028f));
                default:
                    return Min(
                        Capsule(x, y, 0.5f, 0.46f, 0.55f, 0.62f, 0.21f),
                        Circle(x, y, 0.33f, 0.37f, 0.12f),
                        Capsule(x, y, 0.28f, 0.29f, 0.19f, 0.22f, 0.03f),
                        Capsule(x, y, 0.38f, 0.28f, 0.42f, 0.2f, 0.03f),
                        Capsule(x, y, 0.36f, 0.52f, 0.17f, 0.7f, 0.075f),
                        Capsule(x, y, 0.43f, 0.76f, 0.4f, 0.826f, 0.07f),
                        Capsule(x, y, 0.66f, 0.76f, 0.69f, 0.826f, 0.07f));
            }
        }

        private static float Cover(float distance, float pixel) => Math.Min(1, Math.Max(0, 0.5f - (distance / pixel)));

        private static float Circle(float x, float y, float cx, float cy, float r) => Length(x - cx, y - cy) - r;

        private static float Capsule(float x, float y, float ax, float ay, float bx, float by, float r)
        {
            float px = x - ax, py = y - ay, dx = bx - ax, dy = by - ay;
            var along = Math.Min(1, Math.Max(0, ((px * dx) + (py * dy)) / ((dx * dx) + (dy * dy))));
            return Length(px - (dx * along), py - (dy * along)) - r;
        }

        private static float Min(float a, float b, float c, float d, float e, float f = 9, float g = 9) =>
            Math.Min(Math.Min(Math.Min(a, b), Math.Min(c, d)), Math.Min(Math.Min(e, f), g));

        private static float Length(float x, float y) => (float)Math.Sqrt((x * x) + (y * y));

        /// <summary>Out fast, at the hit frame all the way, and back.</summary>
        private static float Strike(float part) => part < 0.4f ? part / 0.4f : 1 - ((part - 0.4f) / 0.6f);

        private static float Wave(float turns) => (float)Math.Sin(turns * 2 * Math.PI);
    }
}
