using System;
using static Game.Impact.ImpactRows;

namespace Game.Impact
{
    /// <summary>
    /// The pictures, worked out pixel by pixel, so that no picture file is needed. White and gray: the look gives the color. The figure is a
    /// stand-in, a person with a bell staff, until the art of T-029 and T-036 comes.
    /// </summary>
    public static class Painter
    {
        /// <summary>Red, green, blue and alpha of each pixel, the lowest row first, as Unity wants it.</summary>
        public static byte[] Paint(ImpactPicture picture)
        {
            var (width, height) = SizeOf(picture);
            var bytes = new byte[width * height * 4];
            for (var row = 0; row < height; row++)
                for (var column = 0; column < width; column++)
                {
                    // From -1 to 1, y upward.
                    float x = ((column + .5f) / width * 2) - 1, y = ((row + .5f) / height * 2) - 1;
                    var (gray, alpha) = At(picture, x, y);
                    var at = ((row * width) + column) * 4;
                    bytes[at] = bytes[at + 1] = bytes[at + 2] = (byte)(255 * Part(gray));
                    bytes[at + 3] = (byte)(255 * Part(alpha));
                }
            return bytes;
        }

        public static (int Width, int Height) SizeOf(ImpactPicture picture) => picture switch
        {
            ImpactPicture.Square => (4, 4),
            ImpactPicture.Spark => (128, 32),
            ImpactPicture.Shard => (32, 32),
            ImpactPicture.Glow => (64, 64),
            ImpactPicture.Edge => (128, 128),
            ImpactPicture.Burst => (256, 256),
            ImpactPicture.Disc => (256, 256),
            ImpactPicture.Panel => (256, 128),
            ImpactPicture.Rush => (32, RushRows),
            ImpactPicture.PanelLines => (128, 512),
            ImpactPicture.Rays => (512, 512),
            ImpactPicture.Bar => (256, 64),
            _ => (384, 384),
        };

        internal static (float Gray, float Alpha) At(ImpactPicture picture, float x, float y)
        {
            var far = (float)Math.Sqrt((x * x) + (y * y));
            switch (picture)
            {
                case ImpactPicture.Square: return (1, 1);
                case ImpactPicture.Glow: return (1, Smooth(1 - far));
                case ImpactPicture.Disc: return (1, Soft(.94f - far, .05f));
                case ImpactPicture.Spark:
                    // A line of light, its head on the right: thin at both ends, and soft to its sides, or a long one looks like a bar that was forgotten there.
                    var thick = .95f * (float)Math.Sqrt(Part((x + 1) / 1.5f)) * (x > .5f ? (float)Math.Sqrt(Part((.97f - x) / .47f)) : 1);
                    var aside = thick <= 0 ? 1 : Part(Math.Abs(y) / thick);
                    var tail = Part((x + 1) / 1.5f);
                    return (1, tail * tail * (1 - (aside * aside)) * (1 - (aside * aside)));
                case ImpactPicture.Shard: return (.75f + (.25f * y), Soft(Math.Min(Math.Min(.8f - x - (.5f * y), .85f + x - (.2f * y)), Math.Min(.8f - y + (.2f * x), .8f + y)), .08f));
                case ImpactPicture.Burst:
                    // Nine points of three lengths round a full middle.
                    var turn = Math.Atan2(y, x) / (2 * Math.PI) * 9;
                    var point = Math.Abs(turn - Math.Round(turn)) * 2;
                    var length = .62f + (.33f * (((int)Math.Round(turn) + 9) * 4 % 9 / 8f));
                    var reach = .2f + ((length - .2f) * (float)Math.Pow(1 - point, 2.2));
                    return (1, Soft(reach - far, .08f));
                case ImpactPicture.Edge: return (1, .7f * Smooth(((float)Math.Pow((x * x * x * x) + (y * y * y * y), .25) - .45f) / .75f)); // round in its corners and soft all the way: with four straight sides it was a box
                case ImpactPicture.Panel:
                    // Measured: at the left it begins at 296, at the right at 414, and ends at 783. So the slope is 118 of 487.
                    var top = 1 - (PanelSlope * (x + 1));
                    var light = 1 - (.45f * Math.Abs(y + .1f));
                    return (light, Soft(top - y, .012f) * Soft(y + 1, .012f));
                case ImpactPicture.FigureBack: return Back(x, y);
                case ImpactPicture.Rush: return (Lines(x, y), 1);
                case ImpactPicture.PanelLines: return (1, LinesOfPanel(x, y));
                case ImpactPicture.Rays: return (1, Ray(x, y, far));
                case ImpactPicture.Bar: return Bar(x, y);
                case ImpactPicture.FigureBody: return Body(x, y);
                default: return Front(x, y);
            }
        }

        /// <summary>So much of the light of a plain field the rushing lines have, on the whole and in each of their <see cref="ShowcaseLayer.Fine"/> bands: whoever lays them makes their color brighter by that.</summary>
        public const float RushMean = .42f;

        private const float PanelSlope = 118f / 487;
        private const int RushRows = 512, RushColumns = 5;
        private static readonly float[] Rows = RushingRows();

        /// <summary>
        /// Rows of light that hardly change across the field, soft from one to the next. Each band is brought to the same mean, so that the lines are no light more in any place of the gate.
        /// </summary>
        private static float[] RushingRows()
        {
            const int inABand = RushRows / ShowcaseLayer.Fine;
            var dice = new Dice(0x51A7E5);
            var rows = new float[RushRows * RushColumns];
            var raw = new float[RushRows];
            for (var column = 0; column < RushColumns; column++)
            {
                for (var i = 0; i < RushRows; i++) raw[i] = dice.Next();
                for (var band = 0; band < RushRows; band += inABand)
                {
                    float mean = 0, most = 0;
                    for (var i = band; i < band + inABand; i++)
                    {
                        // Wide ones and fine ones over each other, and a line goes on into the next column, only weaker.
                        float wide = (raw[i / 7 * 7] * (1 - (i % 7 / 7f))) + (raw[Math.Min(RushRows - 1, ((i / 7) + 1) * 7)] * (i % 7 / 7f)), fine = (raw[i] + raw[Math.Max(0, i - 1)]) / 2;
                        var light = (wide * .6f) + (fine * .4f);
                        light = .04f + (light * light);
                        if (column > 0) light = (light * .5f) + (rows[(i * RushColumns) + column - 1] * .5f);
                        rows[(i * RushColumns) + column] = light;
                        mean += light / inABand;
                    }
                    for (var i = band; i < band + inABand; i++) most = Math.Max(most, (rows[(i * RushColumns) + column] /= mean) - 1);
                    // None is brighter than white: then all of them are a little closer to the mean.
                    var room = Math.Min(1, ((1 / RushMean) - 1) / Math.Max(.01f, most));
                    for (var i = band; i < band + inABand; i++) rows[(i * RushColumns) + column] = RushMean * (1 + ((rows[(i * RushColumns) + column] - 1) * room));
                }
            }
            return rows;
        }

        private static (float Light, float There) Bar(float x, float y)
        {
            const int strokes = 16;
            var line = Math.Min(strokes - 1, (int)((y + 1) / 2 * strokes));
            // Lighter above than below, and each stroke of the brush a little other than the one beside it. It is solid: whoever stands behind it is not seen.
            return (1 - (.3f * (1 - y) / 2) - (.1f * Chance(line, 7)) - (.04f * (1 + (float)Math.Sin((x * 5) + (line * 1.7f)))), 1);
        }

        private static float Lines(float x, float y)
        {
            var row = Math.Min(RushRows - 1, Math.Max(0, (int)((y + 1) / 2 * RushRows)));
            float across = Part((x + 1) / 2) * (RushColumns - 1);
            var column = Math.Min(RushColumns - 2, (int)across);
            return (float)Math.Pow(Mix(Rows[(row * RushColumns) + column], Rows[(row * RushColumns) + column + 1], across - column), 1 / 2.2);
        }

        /// <summary>They follow the slope above and lie flat below, as the band does. Each comes from nothing on the right, where the hero comes from, and is strongest on the left.</summary>
        private static float LinesOfPanel(float x, float y)
        {
            var top = 1 - (PanelSlope * (x + 1));
            if (y >= top || y <= -1) return 0;
            const int lines = 34;
            float up = (y + 1) / (top + 1) * lines, within = Math.Abs(up - (float)Math.Floor(up) - .5f) * 2;
            var line = (int)up;
            float thick = .12f + (.6f * Chance(line, 1) * Chance(line, 2)), from = -1 + (1.2f * Chance(line, 3)), long_ = .5f + (1.3f * Chance(line, 4));
            var along = (x - from) / long_;
            if (along <= 0 || along >= 1) return 0;
            return Soft(thick * (float)Math.Sin(along * Math.PI) - within, .3f) * (.35f + (.65f * Chance(line, 5)));
        }

        /// <summary>Thin at its inner end and wide outside. None reaches the middle, where the face is.</summary>
        private static float Ray(float x, float y, float far)
        {
            const int rays = 84;
            var turn = (float)((Math.Atan2(y, x) / (2 * Math.PI)) + .5) * rays;
            var ray = Math.Min(rays - 1, (int)turn);
            var from = .2f + (.3f * Chance(ray, 6));
            if (far <= from) return 0;
            float wide = (.12f + (.36f * Chance(ray, 7))) * Part((far - from) / .5f), aside = Math.Abs(turn - ray - .5f);
            // The rim as wide everywhere on the glass, so none gets ragged outside.
            return Soft((wide - aside) * far * 2 * (float)Math.PI / rays, .006f) * Part((far - from) / .18f) * (.45f + (.55f * Chance(ray, 8)));
        }

        /// <summary>From 0, below 1, always the same for the same line.</summary>
        private static float Chance(int line, int what) => new Dice((uint)(((line + 1) * 0x9E3779B1L) ^ (what * 0x85EBCA6BL)) | 1).Next();

        /// <summary>A cloak in the wind, and long hair: both blow to the right, away from the enemy.</summary>
        private static (float, float) Back(float x, float y)
        {
            var wave = .06f * (float)Math.Sin((x * 7) + (y * 3));
            var cloak = Math.Min(Math.Min(.42f - (.55f * x) - y + wave, y + .9f - (.45f * Part(x)) + wave), Math.Min(x + .12f - (.18f * Part(.25f - y)), .9f - x));
            var hair = Capsule(x, y + wave, .02f, .6f, .62f, .46f, .17f, .02f);
            var second = Capsule(x, y - wave, .02f, .5f, .5f, .24f, .13f, .02f);
            var isHair = Math.Max(hair, second) > cloak;
            var fold = .5f + (.5f * (float)Math.Sin((x * 16) - (y * 5)));
            return (isHair ? .92f : .3f + (.16f * fold), Soft(Math.Max(cloak, Math.Max(hair, second)), .012f));
        }

        private static (float, float) Body(float x, float y)
        {
            var head = Ellipse(x, y, -.1f, .55f, .145f, .185f);
            // A cap of hair with a fringe that falls over the brow.
            var hair = Math.Min(Ellipse(x, y, -.06f, .6f, .2f, .215f), (1.5f * (x + .16f)) + (y - .6f) + (.02f * (float)Math.Sin(x * 60)));
            var neck = Capsule(x, y, -.06f, .42f, -.03f, .28f, .07f, .09f);
            var chest = Math.Max(Capsule(x, y, -.2f, .2f, .2f, .22f, .13f, .13f), Capsule(x, y, 0, .15f, .04f, -.3f, .24f, .17f));
            var coat = Math.Min(Math.Min(-.18f - y + .1f, y + .92f), .23f + (.32f * (-.2f - y)) - Math.Abs(x - .05f));
            var all = Math.Max(Math.Max(head, hair), Math.Max(neck, Math.Max(chest, coat)));
            var gray = hair > 0 ? .26f + (.1f * Part((float)Math.Sin((x * 45) + (y * 18)))) : head > 0 || (neck > 0 && chest < .02f) ? 1f : coat > chest ? .42f : .58f;
            // Light from the left, where the enemy is.
            gray *= 1 - (.3f * Part((x + .2f) * 1.6f));
            if (Math.Abs(x - .02f - (.1f * (y - .1f))) < .012f && y < .26f && y > -.85f) gray = .9f; // the seam of the coat
            if (Math.Abs(y + .2f) < .03f && chest > 0) gray = .95f; // the belt
            var eye = Ellipse(x, y, -.19f, .55f, .035f, .018f);
            if (eye > 0) gray = .1f;
            return (gray, Soft(all, .012f));
        }

        /// <summary>An arm that points the staff at the enemy, and the bell at its head.</summary>
        private static (float, float) Front(float x, float y)
        {
            var arm = Math.Max(Capsule(x, y, .2f, .2f, .02f, -.08f, .1f, .075f), Capsule(x, y, .02f, -.08f, -.3f, .02f, .075f, .055f));
            var hand = Ellipse(x, y, -.34f, .035f, .07f, .06f);
            var staff = Capsule(x, y, .62f, -.36f, -.66f, .18f, .022f, .022f);
            // The bell hangs at the end: narrow above, wide below, with a lip.
            float bx = x + .72f, by = y - .03f;
            var bell = Math.Min(Math.Min(.18f - by, by + .16f), .075f + (.42f * Part((.16f - by) / .32f) * .3f) - Math.Abs(bx));
            var lip = Capsule(x, y, -.88f, -.13f, -.56f, -.13f, .025f, .025f);
            var all = Math.Max(Math.Max(arm, hand), Math.Max(staff, Math.Max(bell, lip)));
            var gray = hand > 0 ? 1f : Math.Max(bell, lip) > 0 ? .95f - (.35f * Part((bx + .1f) * 3)) : staff > Math.Max(arm, 0) ? .8f : .5f + (.15f * Part(-x + .1f));
            return (gray, Soft(all, .012f));
        }

        // Each says how far inside a point is: above 0 it is in.
        private static float Ellipse(float x, float y, float atX, float atY, float wide, float high)
        {
            float dx = (x - atX) / wide, dy = (y - atY) / high;
            return (1 - (float)Math.Sqrt((dx * dx) + (dy * dy))) * Math.Min(wide, high);
        }

        private static float Capsule(float x, float y, float fromX, float fromY, float toX, float toY, float fromWide, float toWide)
        {
            float wayX = toX - fromX, wayY = toY - fromY;
            var along = Part((((x - fromX) * wayX) + ((y - fromY) * wayY)) / ((wayX * wayX) + (wayY * wayY)));
            float dx = x - fromX - (wayX * along), dy = y - fromY - (wayY * along);
            return Mix(fromWide, toWide, along) - (float)Math.Sqrt((dx * dx) + (dy * dy));
        }

        private static float Soft(float inside, float rim) => Part(.5f + (inside / rim));

        private static float Smooth(float share)
        {
            share = Part(share);
            return share * share * (3 - (2 * share));
        }
    }
}
