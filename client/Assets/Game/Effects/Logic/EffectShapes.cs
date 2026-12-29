using System;

namespace Game.Effects
{
    /// <summary>The shapes of the atlas, as mathematics: x to the right and y up, both from -1 to 1. Each says how much is there and how hot it is.</summary>
    internal static class EffectShapes
    {
        internal delegate (float There, float Hot) Shape(float x, float y);

        private const float Turn = 2 * (float)Math.PI;

        internal static Shape Of(EffectCell cell) => cell switch
        {
            EffectCell.Tongue1 => Tongue(0, 1),
            EffectCell.Tongue2 => Tongue(.25f, 1),
            EffectCell.Tongue3 => Tongue(.5f, 1),
            EffectCell.Tongue4 => Tongue(.75f, 1),
            EffectCell.Ember => Ember,
            EffectCell.Leaf => Leaf,
            EffectCell.Swirl => Swirl,
            EffectCell.Arc => Arc,
            EffectCell.Rings => Rings,
            EffectCell.Drop => Drop,
            EffectCell.Spike1 => Spike(0),
            EffectCell.Spike2 => Spike(1),
            EffectCell.Crack1 => Crack(11),
            EffectCell.Crack2 => Crack(29),
            EffectCell.Rock1 => Rock(1),
            EffectCell.Rock2 => Rock(2),
            EffectCell.Rock3 => Rock(3),
            EffectCell.Rock4 => Rock(4),
            EffectCell.Star => Star,
            EffectCell.Ray => Ray,
            EffectCell.Halo => Halo,
            EffectCell.Glint => Glint,
            EffectCell.Smear1 => Smear(3, .5f),
            EffectCell.Smear2 => Smear(17, .38f),
            EffectCell.Smear3 => Smear(41, .62f),
            EffectCell.Fleck => Smear(77, .5f),
            EffectCell.Void => Void,
            EffectCell.Flame => Flame(),
            EffectCell.Wave => Wave,
            EffectCell.Crown => Crown,
            _ => Shine,
        };

        // ---- Fire curls: a flame that rolls in at its tip, and smaller ones that lick away from it

        private static Shape Tongue(float phase, float curl)
        {
            var main = new Lick(0, -.6f, 88, 1.95f, .4f, 26, phase, 165 * curl);
            var left = new Lick(-.2f, -.6f, 106, 1.3f, .26f, 20, phase + .3f, 120 * curl);
            var right = new Lick(.24f, -.6f, 76, 1.05f, .24f, 20, phase + .6f, -130 * curl);
            return (x, y) =>
            {
                var (inside, wide, along) = main.At(x, y);
                for (var i = 0; i < 2; i++)
                {
                    var other = (i == 0 ? left : right).At(x, y);
                    // They grow out of one body: where two meet there is no corner.
                    var near = Part(.5f + ((other.Inside - inside) / .28f));
                    inside = Mix(inside, other.Inside, near) + (.14f * near * (1 - near));
                    (wide, along) = (Mix(wide, other.Wide, near), Mix(along, other.Along, near));
                }
                var deep = Part(inside / Math.Max(.03f, wide));
                return (Soft(inside, .03f) * (.62f + (.38f * deep)), Smooth((deep - .35f) / .6f) * (1 - (.65f * along)));
            };
        }

        /// <summary>A tall one: five pointed tips of uneven height out of one body, and what is hot in it fades on its way up.</summary>
        private static Shape Flame()
        {
            var licks = new[]
            {
                new Lick(.02f, -.98f, 92, 1.98f, .34f, 17, .1f, 62), new Lick(-.26f, -1, 101, 1.45f, .27f, 19, .45f, 74), new Lick(.3f, -1, 80, 1.62f, .25f, 18, .62f, -66),
                new Lick(-.5f, -1.02f, 108, .95f, .2f, 16, .2f, 58), new Lick(.55f, -1.02f, 74, 1, .19f, 18, .9f, -70),
            };
            return (x, y) =>
            {
                float inside = -9, wide = 1;
                foreach (var lick in licks)
                {
                    var one = lick.At(x, y);
                    if (inside < -8) (inside, wide) = (one.Inside, one.Wide);
                    var near = Part(.5f + ((one.Inside - inside) / .12f));
                    inside = Mix(inside, one.Inside, near) + (.06f * near * (1 - near));
                    wide = Mix(wide, one.Wide, near);
                }
                var deep = Part(inside / Math.Max(.03f, wide));
                var up = Part((y + 1) / 2);
                // Its foot fades, so that it never stands on a straight edge.
                var foot = Smooth(up * 5);
                return (Soft(inside, .025f) * (.5f + (.5f * deep)) * (1 - (.35f * up)) * foot, Smooth((deep - .15f - (.45f * up)) / .5f) * Part(1.15f - (1.1f * up)) * foot);
            };
        }

        /// <summary>A short streak: pointed below, round and hot above. Drawn as wide as high it is a dot.</summary>
        private static (float, float) Ember(float x, float y)
        {
            var along = Part((y + .85f) / 1.4f);
            var inside = (.3f * (float)Math.Sqrt(along)) - Far(x, Math.Max(0, y - .55f)) - (y < -.85f ? 1 : 0);
            return (Soft(inside, .1f), Soft(inside - .1f, .12f));
        }

        /// <summary>The mark of a blade: pointed above and below, bent a little, an edge round a white-hot middle.</summary>
        private static (float, float) Leaf(float x, float y)
        {
            var wide = 1 - (y * y);
            var inside = (.62f * wide) - Math.Abs(x + .15f - (.3f * wide));
            return (Soft(inside, .1f), Soft(inside - (.38f * wide), .08f) * Part(wide * 4));
        }

        /// <summary>Four flames that chase each other round a hot middle.</summary>
        private static (float, float) Swirl(float x, float y)
        {
            var far = Far(x, y);
            var turn = (float)Math.Atan2(y, x) + (2.6f * (float)Math.Log(far + .12f));
            var arm = .5f + (.5f * (float)Math.Cos(turn * 4));
            var inside = (arm * arm * .98f) + .34f - far;
            var there = Soft(inside, .12f) * Soft(.95f - far, .05f);
            return (there, there * Smooth((.62f - far) / .5f) * (.35f + (.65f * arm)));
        }

        // ---- Water arcs: smooth bows of one circle inside the other, and round drops

        private static (float, float) Arc(float x, float y)
        {
            const float middle = -.32f;
            float far = Far(x - middle, y), turn = (float)Math.Atan2(y, x - middle);
            var there = 0f;
            var hot = 0f;
            for (var i = 0; i < 4; i++)
            {
                // The outer one is thick and long, those inside follow it, thinner and shorter.
                var spans = i == 0 ? 1.3f : 1.12f - (.17f * i);
                var shift = -.1f * i;
                var part = Part(1 - Math.Abs((turn - shift) / spans));
                var wide = (i == 0 ? .19f : .05f - (.006f * i)) * Bow(part);
                var radius = (i == 0 ? .96f : .8f - (.17f * (i - 1))) - (i == 0 ? .08f * (1 - Bow(part)) : 0);
                var inside = wide - Math.Abs(far - radius);
                there = Math.Max(there, Soft(inside, .02f) * (i == 0 ? .68f : .85f) * (wide > 0 ? 1 : 0));
                // The crest: a thin bright line along the outer side.
                if (i == 0) hot = Soft((.032f * Bow(part)) - Math.Abs(far - radius - (wide * .55f)), .02f) * Part(part * 3);
            }
            for (var i = 0; i < 3; i++)
            {
                var drop = Soft((.055f - (.012f * i)) - Far(x - (.02f - (.17f * i)), Math.Abs(y) - (.86f + (.03f * i))), .02f);
                there = Math.Max(there, drop);
                hot = Math.Max(hot, drop * .5f);
            }
            return (there, hot);
        }

        /// <summary>From 0 to 1 as the edge of a circle does it, without a corner at its height.</summary>
        private static float Bow(float share) => (float)Math.Sqrt(Part(share) * (2 - Part(share)));

        private static (float, float) Rings(float x, float y)
        {
            float far = Far(x, y), turn = (float)Math.Atan2(y, x);
            float there = 0, hot = 0;
            for (var i = 0; i < 3; i++)
            {
                var radius = .9f - (.27f * i);
                // Each is open at another place, thick on one side and thin on the other.
                var bow = .5f + (.5f * (float)Math.Cos(turn - (i * 2.3f) - .6f));
                var wide = (.075f - (.014f * i)) * (float)Math.Sqrt(Part((bow - .06f) * 1.1f));
                var line = Soft(wide - Math.Abs(far - radius), .022f) * (wide > .008f ? 1 : 0);
                there = Math.Max(there, line * .85f);
                hot = Math.Max(hot, line * Smooth((bow - .55f) / .4f) * .8f);
            }
            return (there, hot);
        }

        private static (float, float) Drop(float x, float y)
        {
            // Round below, a point above.
            var up = Part((y + .1f) / .95f);
            var inside = y < -.1f ? .55f - Far(x, y + .1f) : (.55f * (float)Math.Pow(1 - up, 1.5f)) - Math.Abs(x);
            var light = Soft(.13f - Far(x + .2f, y + .18f), .08f);
            return (Soft(inside, .06f) * .85f, light);
        }

        /// <summary>One wave that breaks to the left: a thick body, a hollow under its lip, and torn foam along the crest.</summary>
        private static (float, float) Wave(float x, float y)
        {
            const float hollowX = -.42f, hollowY = -.12f;
            float away = Far(x - hollowX, (y - hollowY) * 1.05f), turn = (float)Math.Atan2(y - hollowY, x - hollowX);
            // The back rises slowly from the right. Over the hollow it becomes the lip, which gets thinner and falls down in front.
            var torn = .07f * (Noise(5, 1, (x * 7) + 20) - .5f) + (.05f * (Noise(6, 2, (x * 19) + 40) - .5f));
            var round = turn < -1.2f ? turn + Turn : turn;
            var thick = .36f * (float)Math.Pow(Part((3.5f - round) / 2), .8f);
            var crest = x > hollowX + .05f ? Mix(.74f, -.62f, (float)Math.Pow(Part((x - hollowX - .05f) / 1.37f), .85f)) + torn - y : y < hollowY ? (x > hollowX ? 9 : round < 3.5f ? .5f + thick + torn - away : -9) : round < 3.5f ? .5f + thick + torn - away : -9;
            // In front of the hollow lies only the foot of the wave.
            var hollow = away - .5f;
            var open = x < hollowX ? -(y + .62f + (.22f * (hollowX - x)) - (.07f * Part((hollowX - x) * 5) * Noise(8, 3, (x * 9) + 30))) : -9;
            var inside = Math.Max(Math.Min(crest, hollow), Math.Min(open, hollow));
            inside = Math.Min(inside, y + .97f);
            var there = Soft(inside, .02f);
            // The water runs round the hollow in long bows.
            var bow = Noise(12, 4, (away * 11) + 9) * (.75f + (.25f * (float)Math.Sin(turn * 3)));
            var foam = crest > 5 || crest < -.1f ? 0 : Smooth(1 - ((crest - (.05f + (.13f * Noise(13, 5, (x * 12) + 50)))) / .05f)) * (.35f + (.65f * Part(1.1f - x)));
            var rim = Math.Max(Soft(.018f - Math.Abs(hollow - .02f), .02f) * .55f, Soft(.03f - Math.Abs(open - .03f), .02f) * .7f * Part((hollowX - x) * 6));
            // What tears off it.
            var spray = 0f;
            for (uint i = 0; i < 16; i++)
            {
                float dropX = -.95f + (1.25f * Noise(21, i)), dropY = Math.Min(.93f, .74f - (1.1f * (dropX + .32f) * (dropX + .32f)) + .05f + (.2f * Noise(22, i)));
                spray = Math.Max(spray, Soft(.014f + (.03f * Noise(23, i)) - Far(x - dropX, y - dropY), .015f));
            }
            var far = Part((1 - Math.Abs(x)) * 6) * Smooth((y + .98f) * 2.6f);
            return (Math.Max(there * (.42f + (.4f * bow)), spray) * far, Math.Max(there * Math.Max(foam, Math.Max(rim, Smooth((bow - .72f) / .1f) * .3f)), spray * .9f) * far);
        }

        /// <summary>Water thrown up all round: narrow below, wide above, with torn points and a drop over some of them.</summary>
        private static (float, float) Crown(float x, float y)
        {
            float There(float shift, float low, float high, out float edge)
            {
                var up = Part((y + .85f) / 1.6f);
                var half = .5f + (.44f * (float)Math.Pow(up, 1.7f)) + (.16f * (float)Math.Pow(1 - up, 6));
                var side = x / half;
                // The points are of all widths and heights, and they lean outward.
                var at = ((float)Math.Asin(Math.Max(-1, Math.Min(1, side))) * 1.7f) + shift;
                at += .55f * (Noise(37, 6, at + shift + 20) - .5f);
                var which = (float)Math.Floor(at);
                var tooth = 1 - (2 * Math.Abs(at - which - .5f));
                var tip = low + ((high - low) * (.25f + (.75f * Noise(31, (uint)(which + 20 + (shift * 14))))) * (float)Math.Pow(tooth, .85f));
                var foot = y + .85f - (.1f * Noise(38, 7, (x * 9) + 30));
                var inside = Math.Min(Math.Min((1 - Math.Abs(side)) * half, tip - y), foot);
                edge = foot < .06f ? 0 : Soft(.035f - Math.Abs(inside - .03f), .03f);
                return Soft(inside, .025f);
            }
            var behind = There(.5f, -.1f, .85f, out var far);
            var front = There(0, -.6f, .6f, out var near);
            var rib = Noise(33, 2, (x / (.5f + (.4f * Part((y + .85f) / 1.6f))) * 13) + 30);
            var drops = 0f;
            for (uint i = 0; i < 5; i++) drops = Math.Max(drops, Soft(.05f + (.025f * Noise(35, i)) - Far(x + .76f - (.38f * i), y - .66f - (.2f * Noise(36, i))), .025f));
            return (Math.Max(drops, Math.Max(behind * .4f, front * (.55f + (.35f * rib)))), Math.Max(drops * .7f, Math.Max(behind * far * .5f * (1 - front), front * Math.Max(near, Smooth((rib - .7f) / .15f) * .35f))));
        }

        // ---- Earth breaks: edges, flat faces and splinters, nothing round

        private static readonly float[][] Spikes =
        {
            // x and y of the outline, from the lower left over the tip to the lower right, then the ridge from the tip down.
            new[] { -.5f, -.96f, -.42f, -.35f, -.26f, -.2f, -.12f, .94f, .06f, .46f, .14f, .5f, .4f, -.3f, .54f, -.42f, .6f, -.96f, .04f, -.1f, -.08f, -.96f },
            new[] { -.62f, -.96f, -.5f, -.1f, -.38f, .06f, -.3f, -.12f, .02f, .7f, .12f, .92f, .3f, .1f, .42f, .16f, .52f, -.96f, .02f, .1f, .1f, -.96f },
        };

        private static Shape Spike(int kind)
        {
            var points = Spikes[kind];
            var outline = new float[18];
            Array.Copy(points, outline, 18);
            var tip = kind == 0 ? 6 : 10;
            float tipX = points[tip], tipY = points[tip + 1];
            return (x, y) =>
            {
                var inside = Inside(outline, x, y);
                // The ridge breaks once on its way down. Left of it lies the light.
                float kneeX = points[18], kneeY = points[19], footX = points[20], footY = points[21];
                var ridge = y > kneeY ? Mix(kneeX, tipX, (y - kneeY) / (tipY - kneeY)) : Mix(footX, kneeX, (y - footY) / (kneeY - footY));
                var isLit = x < ridge;
                var step = isLit && y < -.45f + (.5f * x) ? .8f : !isLit && y < -.2f - (.7f * x) ? .1f : isLit ? 1 : .2f;
                var edge = Math.Max(Soft(.012f - Math.Abs(x - ridge), .02f), Soft(.014f - Math.Abs(inside - .02f), .02f) * (isLit ? 1 : .3f));
                return (Soft(inside, .02f) * step, Soft(inside, .02f) * edge * .8f);
            };
        }

        private static Shape Rock(uint seed)
        {
            var corners = 5 + (int)(seed % 3);
            var outline = new float[corners * 2];
            for (var i = 0; i < corners; i++)
            {
                var turn = (i + (.55f * Noise(seed, (uint)i))) / corners * Turn;
                var far = .55f + (.38f * Noise(seed + 50, (uint)i));
                (outline[i * 2], outline[(i * 2) + 1]) = (far * (float)Math.Cos(turn), far * (float)Math.Sin(turn));
            }
            float topX = .3f * (Noise(seed, 90) - .5f), topY = .12f + (.2f * Noise(seed, 91));
            return (x, y) =>
            {
                var inside = Inside(outline, x, y);
                // Each side is one flat face from the top to its edge, and those on the upper left are light.
                var turn = (float)Math.Atan2(y - topY, x - topX);
                float light = .4f, line = 9;
                for (var i = 0; i < corners; i++)
                {
                    float ax = outline[i * 2] - topX, ay = outline[(i * 2) + 1] - topY, bx = outline[(i + 1) % corners * 2] - topX, by = outline[((i + 1) % corners * 2) + 1] - topY;
                    line = Math.Min(line, FromLine(x - topX, y - topY, ax, ay));
                    float from = (float)Math.Atan2(ay, ax), width = Around((float)Math.Atan2(by, bx) - from);
                    if (Around(turn - from) <= width) light = .38f + (.31f * (1 + (float)Math.Cos(from + (width / 2) - 2.2f)));
                }
                return (Soft(inside, .04f) * light, Soft(inside, .04f) * Soft(.02f - line, .04f) * .7f);
            };
        }

        /// <summary>A line that breaks at every step, thick where it began, and its branches break too.</summary>
        private static Shape Crack(uint seed)
        {
            var lines = new float[13][];
            var count = 0;
            float x0 = -.95f, y0 = 0;
            for (uint i = 0; i < 7; i++)
            {
                var x1 = x0 + .2f + (.13f * Noise(seed, i));
                var y1 = (i % 2 == 0 ? 1 : -1) * (.05f + (.2f * Noise(seed + 7, i)));
                var wide = .13f * (1 - (i / 8.5f));
                lines[count++] = new[] { x0, y0, x1, y1, wide, wide * .8f };
                if (i > 0 && i < 6)
                {
                    var side = y1 > y0 ? 1 : -1;
                    var bent = .32f * Noise(seed + 3, i);
                    lines[count++] = new[] { x1, y1, x1 + .16f + bent, y1 + (side * (.26f + (.3f * Noise(seed + 9, i)))), wide * .7f, .02f };
                }
                (x0, y0) = (x1, y1);
            }
            Array.Resize(ref lines, count);
            return (x, y) =>
            {
                float inside = -1, wide = 1;
                foreach (var l in lines)
                {
                    float wayX = l[2] - l[0], wayY = l[3] - l[1];
                    var along = Part((((x - l[0]) * wayX) + ((y - l[1]) * wayY)) / ((wayX * wayX) + (wayY * wayY)));
                    var thick = Mix(l[4], l[5], along);
                    // Measured in steps, not round: the ends stay sharp.
                    var away = thick - (Math.Abs(x - l[0] - (wayX * along)) * .5f) - Math.Abs(y - l[1] - (wayY * along));
                    if (away > inside) (inside, wide) = (away, thick);
                }
                // Black inside, and light only along the break.
                return (Soft(inside, .02f), Soft(.022f - Math.Abs(inside - .02f), .022f));
            };
        }

        // ---- Light rays: straight, thin, from one point, and one true circle

        private static (float, float) Star(float x, float y)
        {
            float slantX = (x + y) * .7071f, slantY = (x - y) * .7071f;
            var far = Far(x, y);
            var there = Math.Max(Thorn(x, y, .97f, .1f), Math.Max(Thorn(y, x, .97f, .1f), Math.Max(Thorn(slantX, slantY, .6f, .07f), Thorn(slantY, slantX, .6f, .07f))));
            there = Math.Max(there, .4f * Smooth(1 - (far / .55f)));
            return (there, Math.Max(Smooth((there - .4f) / .5f) * Part(1.2f - far), Smooth(1 - (far / .22f))));
        }

        private static float Thorn(float along, float beside, float length, float wide)
        {
            var left = Part(1 - (Math.Abs(along) / length));
            return Part((wide * left * left) - Math.Abs(beside) + .006f) / Math.Max(.012f, wide * left * left);
        }

        /// <summary>It begins at the left, and a straight edge keeps it narrow all the way.</summary>
        private static (float, float) Ray(float x, float y)
        {
            var along = (x + 1) / 2;
            var wide = .34f + (.5f * along);
            var beside = Math.Abs(y) / wide;
            var fades = Part(along * 9) * (float)Math.Pow(Part((1 - along) * 1.05f), .8f);
            return (Part((1 - beside) * 16) * fades * .72f, Smooth(1 - (beside * 3.4f)) * fades);
        }

        private static (float, float) Halo(float x, float y)
        {
            float far = Far(x, y), turn = (float)Math.Atan2(y, x) / Turn * 24;
            var line = Soft(.022f - Math.Abs(far - .72f), .018f);
            var inner = Soft(.009f - Math.Abs(far - .62f), .016f) * .7f;
            // Short straight rays stand round it, long and short in turns.
            var nearest = (float)Math.Round(turn);
            var beside = Math.Abs(turn - nearest) / 24 * Turn * far;
            var length = ((int)Math.Abs(nearest) % 2) == 0 ? .2f : .1f;
            var ray = far > .77f ? Soft((.022f * Part(1 - ((far - .77f) / length))) - beside, .012f) * (far < .77f + length ? 1 : 0) : 0;
            return (Math.Max(line, Math.Max(inner, ray)), line * .8f);
        }

        private static (float, float) Glint(float x, float y)
        {
            var there = Math.Max(Thorn(x, y, .6f, .12f), Thorn(y, x, .95f, .12f));
            return (there, Smooth((there - .3f) / .6f));
        }

        // ---- Dark smears: a dry brush pulled over the picture. What it covers is gone, and only its torn rim shines

        private static Shape Smear(uint seed, float high) => (x, y) =>
        {
            const int Hairs = 26;
            // It is full near the right, where it ends in a point, and runs out in single hairs to the left.
            var along = (1 - x) / 2;
            var bent = y - (.16f * (float)Math.Sin((x * 2.1f) + seed));
            var tall = high * (float)Math.Pow(Part(along * 2.6f), .8f) * (1 - (.35f * along));
            var hair = ((bent / high) + 1) / 2 * Hairs;
            var which = (uint)Math.Max(0, Math.Floor(hair) + 4);
            var ends = .42f + (.55f * Noise(seed, which)) - (.25f * Math.Abs(bent / high));
            var paint = Noise(seed, which, along * 11);
            // The longer it is pulled, the drier it gets.
            var wet = ((ends - along) * 5) + ((paint - .35f) * (.6f + (2.4f * along)));
            var inside = Math.Min(tall - Math.Abs(bent) + (.07f * (Noise(seed + 5, 0, (x * 9) + 40) - .5f)), Math.Min(wet * .09f, .12f));
            var there = Soft(inside, .035f);
            var side = Soft(.035f - Math.Abs(inside - .02f), .04f);
            var streak = Smooth((Noise(seed + 2, which, along * 3) - .72f) / .2f) * (.3f + (.7f * along));
            return (there, there * Math.Max(side * .75f, streak * .55f));
        };

        /// <summary>A hole with claws, all of them bent the same way as if it turned. Nothing shines in it but its thin rim, where the brush ran dry.</summary>
        private static (float, float) Void(float x, float y)
        {
            float far = Far(x, y), turn = (float)Math.Atan2(y, x) / Turn;
            var bent = (turn + (.2f * far * far) + 2) % 1;
            float claw = Round(7, bent, 19), thorn = Round(17, bent, 31);
            var reach = .48f + (.56f * claw * claw * claw * claw) + (.12f * thorn * thorn);
            var inside = Math.Min(Math.Min(reach, .97f) - far, .3f);
            var hair = Noise(9, 3, (bent * 74) + 5);
            // Outside the brush is dry: gaps between its hairs.
            var dry = Part((far - .42f) * 2.2f);
            inside -= dry * .16f * Part((hair - .45f) * 3);
            var there = Soft(inside, .025f);
            return (there, there * Math.Max(Soft(.016f - Math.Abs(inside - .018f), .022f), Smooth((hair - .74f) / .14f) * .4f * dry));
        }

        private static (float, float) Shine(float x, float y)
        {
            var light = Smooth(1 - Far(x, y));
            return (light * light, 0);
        }

        // ---- Tools

        /// <summary>A line that bends more and more and gets thinner, in small straight steps.</summary>
        private readonly struct Lick
        {
            private const int Steps = 30;
            private readonly float[] _x, _y, _wide;

            /// <param name="turn">Where it goes, in degrees, and how far it swings to both sides of that.</param>
            /// <param name="curl">How far its tip rolls in.</param>
            public Lick(float x, float y, float turn, float length, float wide, float swing, float phase, float curl)
            {
                (_x, _y, _wide) = (new float[Steps + 1], new float[Steps + 1], new float[Steps + 1]);
                for (var i = 0; i <= Steps; i++)
                {
                    var along = i / (float)Steps;
                    (_x[i], _y[i], _wide[i]) = (x, y, wide * (float)Math.Pow(1 - along, 1.25f) * (.8f + (1.1f * along)));
                    var now = (turn + (swing * (float)Math.Sin((along + phase) * Turn)) + (curl * (float)Math.Pow(along, 3))) * Turn / 360;
                    var step = length / Steps;
                    (x, y) = (x + (step * (float)Math.Cos(now)), y + (step * (float)Math.Sin(now)));
                }
            }

            public (float Inside, float Wide, float Along) At(float x, float y)
            {
                (float Inside, float Wide, float Along) best = (-9, 1, 0);
                for (var i = 0; i < Steps; i++)
                {
                    float wayX = _x[i + 1] - _x[i], wayY = _y[i + 1] - _y[i];
                    var along = Part((((x - _x[i]) * wayX) + ((y - _y[i]) * wayY)) / ((wayX * wayX) + (wayY * wayY)));
                    var wide = Mix(_wide[i], _wide[i + 1], along);
                    var inside = wide - Far(x - _x[i] - (wayX * along), y - _y[i] - (wayY * along));
                    if (inside > best.Inside) best = (inside, wide, (i + along) / Steps);
                }
                return best;
            }
        }

        /// <summary>How far inside a point is of a shape with straight sides, below 0 outside.</summary>
        private static float Inside(float[] outline, float x, float y)
        {
            var isIn = false;
            var near = 9f;
            for (int i = 0, k = outline.Length - 2; i < outline.Length; k = i, i += 2)
            {
                float ax = outline[i], ay = outline[i + 1], bx = outline[k], by = outline[k + 1];
                if ((ay > y) != (by > y) && x < ((bx - ax) * (y - ay) / (by - ay)) + ax) isIn = !isIn;
                near = Math.Min(near, FromLine(x - ax, y - ay, bx - ax, by - ay));
            }
            return isIn ? near : -near;
        }

        private static float FromLine(float x, float y, float wayX, float wayY)
        {
            var along = Part(((x * wayX) + (y * wayY)) / ((wayX * wayX) + (wayY * wayY)));
            return Far(x - (wayX * along), y - (wayY * along));
        }

        private static float Around(float turn)
        {
            while (turn < 0) turn += Turn;
            return turn % Turn;
        }

        /// <summary>0 to 1, always the same for the same numbers.</summary>
        internal static float Noise(uint seed, uint at)
        {
            // The last steps of MurmurHash3, A. Appleby, public domain
            var h = (seed * 0x9E3779B9) ^ (at * 0x85EBCA6B);
            h = (h ^ (h >> 16)) * 0x85EBCA6B;
            h = (h ^ (h >> 13)) * 0xC2B2AE35;
            return ((h ^ (h >> 16)) >> 8) / 16777216f;
        }

        /// <summary>Goes softly from one value to the next.</summary>
        private static float Noise(uint seed, uint row, float at)
        {
            var whole = (float)Math.Floor(at);
            var first = (row * 977) + (uint)(int)(whole + 100);
            return Mix(Noise(seed, first), Noise(seed, first + 1), Smooth(at - whole));
        }

        /// <summary>The same round a circle, so that its end meets its beginning.</summary>
        private static float Round(int parts, float turn, uint seed)
        {
            var at = turn * parts * 2;
            var whole = (int)at;
            float Value(int i) => (i % (parts * 2)) is var k && k % 2 == 0 ? .55f + (.45f * Noise(seed, (uint)k)) : .3f * Noise(seed, (uint)k);
            return Mix(Value(whole), Value(whole + 1), Smooth(at - whole));
        }

        private static float Far(float x, float y) => (float)Math.Sqrt((x * x) + (y * y));
        private static float Mix(float from, float to, float share) => from + ((to - from) * share);
        internal static float Part(float share) => share > 0 ? Math.Min(1, share) : 0;
        private static float Soft(float inside, float rim) => Part(.5f + (inside / rim));

        internal static float Smooth(float share)
        {
            share = Part(share);
            return share * share * (3 - (2 * share));
        }
    }
}
