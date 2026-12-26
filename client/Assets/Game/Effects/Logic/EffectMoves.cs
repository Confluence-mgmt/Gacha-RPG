using System;
using Game.BattleView;
using Game.Sim;
using static Game.Effects.EffectShapes;

namespace Game.Effects
{
    /// <summary>
    /// How each layer of each element looks at each moment of it: seven for each of the five. The shape says which element it is, the color only
    /// says it again. All of them change size and place, so none simply fades in.
    /// </summary>
    internal static class EffectMoves
    {
        private const float Floor = .32f, Pi = (float)Math.PI;

        /// <param name="t">How much of it has passed, 0 to 1.</param>
        public static void Draw(EffectPen pen, EffectLayer layer, float t, in EffectPlace at, FieldLayout layout)
        {
            switch (pen.Element)
            {
                case Element.Fire: Fire(pen, layer, t, at, layout); break;
                case Element.Water: Water(pen, layer, t, at, layout); break;
                case Element.Earth: Earth(pen, layer, t, at, layout); break;
                case Element.Light: Light(pen, layer, t, at, layout); break;
                case Element.Dark: Dark(pen, layer, t, at, layout); break;
            }
        }

        // ---- Fire curls

        private static void Fire(EffectPen pen, EffectLayer layer, float t, in EffectPlace at, FieldLayout layout)
        {
            float own = Size(at.High) * at.Scale, its = Size(at.ToHigh) * at.Scale;
            switch (layer)
            {
                case EffectLayer.Charge:
                    // A ring of flames runs round him and closes, each one a little later than the one before.
                    OnTheFloor(pen, at.X, at.Feet, own * 1.7f, .55f * Rise(t, 3) * Fall(t, .8f));
                    for (var i = 0; i < 7; i++)
                    {
                        var turn = ((i / 7f) + (t * .8f)) * 2 * Pi;
                        pen.IsUnder = Math.Sin(turn) > 0;
                        var high = own * (.5f + (.35f * t)) * Rise(t - (i * .05f), 5);
                        pen.Up(Tongue(t, i), at.X + (Cos(turn) * own * .46f * (1 - (.3f * t))), at.Feet + 8 - (Sin(turn) * own * .15f), 90 + (Cos(turn) * 12), high, high * .8f, .8f * Fall(t, .82f), .7f, i % 2 == 0);
                    }
                    pen.IsUnder = false;
                    Embers(pen, at.X, at.Feet, own * .7f, t, 6, .9f * Fall(t, .8f));
                    break;
                case EffectLayer.Travel:
                    {
                        // A ball of flames that drags its curls behind it.
                        var (x, y, way) = OnTheWay(at, t * t * (1.6f - (.6f * t)), 46);
                        Glow(pen, x, y, own * 1.5f, .55f);
                        for (var i = 0; i < 5; i++)
                        {
                            var long_ = own * (1.05f - (.16f * i)) * Rise(t, 5);
                            pen.Up(Tongue(t, i), x, y, way + 180 + ((i - 2) * 17), long_, long_ * .75f, .85f, .7f, i % 2 == 0);
                        }
                        pen.Put(EffectCell.Swirl, x, y, own * .55f, own * .55f, t * 900, 1, 1);
                        Trail(pen, EffectCell.Ember, at, t, 5, own * .24f, 46);
                        break;
                    }
                case EffectLayer.Slash:
                    for (var i = 0; i < 6; i++)
                    {
                        // One after the other along a bow round him.
                        var turn = (at.Way > 0 ? 130 - (i * 44) : 50 + (i * 44)) * Pi / 180;
                        var grown = Rise(t - (i * .09f), 4) * Fall(t, .7f);
                        pen.Up(Tongue(t, i), at.ToX - (Cos(turn) * -its * .3f), at.ToY - (Sin(turn) * its * .3f), turn * 180 / Pi, its * .7f * grown, its * .55f * grown, .9f, .8f, at.Way > 0);
                    }
                    break;
                case EffectLayer.Impact:
                    {
                        // It bursts open into curls.
                        Glow(pen, at.ToX, at.ToY, its * 2.1f, .4f * Fall(t, .1f));
                        for (var i = 0; i < 9; i++)
                        {
                            var high = its * (.7f + (.4f * pen.Dice(i))) * (.35f + (.65f * Settle(t * 1.8f)));
                            var way = (i * 40) + (14 * pen.Dice(i + 20)) + (t * 34);
                            // They stand round him, so that he stays in sight in the middle.
                            var far = its * (.12f + (.2f * Settle(t * 1.8f)));
                            pen.Up(Tongue(t, i), at.ToX + (Cos(way * Pi / 180) * far), at.ToY - (Sin(way * Pi / 180) * far), way, high, high * .72f, .8f * Fall(t, .4f), .75f, i % 2 == 0);
                        }
                        pen.Put(EffectCell.Swirl, at.ToX, at.ToY, its * .7f * (1 + t), its * .7f * (1 + t), t * 500, Fall(t, .15f), 1);
                        Embers(pen, at.ToX, at.ToY + (its * .3f), its * 1.2f, t, 9, Fall(t, .5f));
                        break;
                    }
                case EffectLayer.Glow:
                    for (var i = 0; i < 4; i++)
                    {
                        var high = its * (.62f - (.12f * i)) * (1 - (.75f * t)) * Rise(t, 9);
                        pen.Up(Tongue(t, i), at.ToX + (((i % 2 * 2) - 1) * its * (.1f + (.11f * i))), at.ToFeet + 10, 90, high, high * .8f, .75f * Fall(t, .55f), .6f, i % 2 == 0);
                    }
                    Embers(pen, at.ToX, at.ToFeet, its, t, 7, Fall(t, .6f));
                    break;
                case EffectLayer.Floor:
                    OnTheFloor(pen, at.ToX, at.ToFeet, its * 2.4f, .8f * Fall(t, .2f));
                    pen.IsUnder = true;
                    for (var i = 0; i < 9; i++)
                    {
                        var turn = i / 9f * 2 * Pi;
                        var far = its * (.35f + (.5f * Settle(t * 1.6f)));
                        var high = its * .34f * Fall(t, .3f) * (.7f + (.6f * pen.Dice(i)));
                        pen.Up(Tongue(t, i), at.ToX + (Cos(turn) * far), at.ToFeet + 6 - (Sin(turn) * far * Floor), 90, high, high * .8f, .8f * Fall(t, .5f), .6f, i % 2 == 0);
                    }
                    break;
                case EffectLayer.Screen:
                    Glow(pen, at.ToX, at.ToY, 1500, .6f * Fall(t, 0) * Fall(t, 0));
                    for (var i = 0; i < 6; i++)
                    {
                        // A wall of them from below, tall at the edges.
                        var high = layout.FieldHeight * (.4f + (.07f * Math.Abs(i - 2.5f)) + (.08f * pen.Dice(i)));
                        pen.Up(Tongue(0, i), layout.Width * (i + .5f) / 6, layout.FieldHeight + 30, 90, high, high * .85f, .75f * Goes(pen, t, i), .7f, i < 3);
                    }
                    break;
            }
        }

        private static EffectCell Tongue(float t, int which) => EffectCell.Tongue1 + (((int)(t * 3) + which) % 4);

        /// <summary>They rise and turn, and none goes straight.</summary>
        private static void Embers(EffectPen pen, float x, float feet, float wide, float t, int count, float light)
        {
            for (var i = 0; i < count; i++)
            {
                var up = (t * (.8f + (.7f * pen.Dice(i + 40)))) + (.25f * pen.Dice(i + 50));
                var sway = Sin((up * 5) + i) * wide * .14f;
                var size = wide * (.13f + (.1f * pen.Dice(i + 60))) * (1.1f - Part(up * .8f));
                pen.Put(EffectCell.Ember, x + ((pen.Dice(i + 70) - .5f) * wide * 1.1f) + sway, feet - (up * wide * 1.1f), size, size, (up * 260 * ((i % 2 * 2) - 1)), light, 1, 0, i % 2 == 0);
            }
        }

        // ---- Water arcs

        private static void Water(EffectPen pen, EffectLayer layer, float t, in EffectPlace at, FieldLayout layout)
        {
            float own = Size(at.High) * at.Scale, its = Size(at.ToHigh) * at.Scale;
            switch (layer)
            {
                case EffectLayer.Charge:
                    OnTheFloor(pen, at.X, at.Feet, own * 1.6f, .45f * Rise(t, 3) * Fall(t, .8f));
                    pen.Flat = .36f;
                    for (var i = 0; i < 3; i++)
                    {
                        // Bows that run round him, the higher the smaller.
                        var wide = own * (1.35f - (.22f * i)) * (1.15f - (.3f * t)) * Rise(t - (i * .1f), 5);
                        var y = at.Feet - (own * (.12f + (.34f * i)));
                        pen.IsUnder = true;
                        pen.Put(EffectCell.Rings, at.X, y, wide, wide, (t * 420) + (i * 120), .85f * Fall(t, .82f), .7f);
                        pen.IsUnder = false;
                        pen.Put(EffectCell.Arc1, at.X, y, wide, wide, 270 + (Sin((t * 9) + i) * 40), .7f * Fall(t, .82f), .7f);
                    }
                    pen.Flat = 1;
                    Drops(pen, at.X, at.Feet - (own * .4f), own * .5f, 1 - t, 6, Fall(t, .85f));
                    break;
                case EffectLayer.Travel:
                    // Three crescents, one behind the other.
                    for (var i = 2; i >= 0; i--)
                    {
                        var part = Part((t * 1.3f) - (i * .13f));
                        var (x, y, way) = OnTheWay(at, part, 20);
                        var size = own * (1.05f - (.2f * i)) * Rise(part, 6);
                        pen.Put(i % 2 == 0 ? EffectCell.Arc1 : EffectCell.Arc2, x, y, size, size, way, part > 0 ? .95f - (.2f * i) : 0, .9f);
                    }
                    Trail(pen, EffectCell.Drop, at, t, 5, own * .16f, 20);
                    break;
                case EffectLayer.Slash:
                    for (var i = 0; i < 2; i++)
                    {
                        // Large bows that sweep past him.
                        var size = its * (1.7f - (.4f * i)) * (.7f + (.3f * Settle(t * 3)));
                        var way = (at.Way > 0 ? 0 : 180) + ((at.Way > 0 ? -1 : 1) * Between(-55, 50, Settle((t * 1.6f) - (i * .15f))));
                        pen.Put(EffectCell.Arc1 + i, at.ToX, at.ToY, size, size, way, .95f * Rise(t - (i * .12f), 8) * Fall(t, .55f), .9f);
                    }
                    break;
                case EffectLayer.Impact:
                    {
                        Glow(pen, at.ToX, at.ToY, its * 1.9f, .35f * Fall(t, .1f));
                        var wide = its * (.7f + (1.15f * Settle(t * 1.5f)));
                        pen.Put(EffectCell.Rings, at.ToX, at.ToY, wide, wide, 40 + (t * 160), .8f * Fall(t, .4f), .7f);
                        for (var i = 0; i < 5; i++)
                        {
                            // A crown of waves that opens upward and to both sides.
                            var way = 18 + (i * 36);
                            var far = its * (.2f + (.45f * Settle(t * 1.7f)));
                            var size = its * (.62f + (.2f * pen.Dice(i))) * (.5f + (.5f * Settle(t * 2.4f)));
                            pen.Put(i % 2 == 0 ? EffectCell.Arc1 : EffectCell.Arc2, at.ToX + (Cos(way * Pi / 180) * far), at.ToY - (Sin(way * Pi / 180) * far), size, size, way, .75f * Fall(t, .45f), .7f);
                        }
                        Splash(pen, EffectCell.Drop, at.ToX, at.ToY, its, t, 11, .17f, true);
                        break;
                    }
                case EffectLayer.Glow:
                    for (var i = 0; i < 2; i++)
                    {
                        var part = Part((t * 1.5f) - (i * .35f));
                        var wide = its * (.5f + (.75f * part));
                        pen.Put(EffectCell.Rings, at.ToX, at.ToY, wide, wide, 200 - (part * 120), part > 0 ? .6f * Fall(part, .2f) : 0, .5f);
                    }
                    Drops(pen, at.ToX, at.ToY, its * .6f, t, 6, Fall(t, .6f));
                    break;
                case EffectLayer.Floor:
                    OnTheFloor(pen, at.ToX, at.ToFeet, its * 2.2f, .6f * Fall(t, .2f));
                    pen.IsUnder = true;
                    pen.Flat = Floor;
                    for (var i = 0; i < 3; i++)
                    {
                        var part = Part((t * 1.5f) - (i * .2f));
                        var wide = its * (.6f + (1.8f * Settle(part)));
                        pen.Put(EffectCell.Rings, at.ToX, at.ToFeet, wide, wide, (i * 130) + (t * 60), part > 0 ? .9f * Fall(part, .3f) : 0, .7f);
                    }
                    break;
                case EffectLayer.Screen:
                    Glow(pen, at.ToX, at.ToY, 1500, .5f * Fall(t, 0) * Fall(t, 0));
                    for (var i = 0; i < 4; i++)
                    {
                        // Waves along the foot of the field, and one large bow over all of it.
                        var wide = layout.Width * (.5f + (.06f * i));
                        pen.Put(i % 2 == 0 ? EffectCell.Arc1 : EffectCell.Arc2, layout.Width * ((i + .5f) / 4), layout.FieldHeight - (60 * (i % 2)), wide, wide, 90 - (at.Way * 14), .75f * Goes(pen, t, i), .7f);
                    }
                    pen.Put(EffectCell.Arc1, layout.Width / 2, layout.FieldHeight * .5f, layout.FieldHeight * .95f, layout.FieldHeight * .95f, at.Way > 0 ? 14 : 166, .6f * Fall(t, 0), .8f);
                    break;
            }
        }

        /// <summary>They fall, faster and faster.</summary>
        private static void Drops(EffectPen pen, float x, float y, float wide, float t, int count, float light)
        {
            for (var i = 0; i < count; i++)
            {
                var size = wide * (.2f + (.14f * pen.Dice(i + 40)));
                pen.Put(EffectCell.Drop, x + ((pen.Dice(i + 50) - .5f) * 2 * wide), y - (wide * .7f * pen.Dice(i + 60)) + (t * t * wide * 1.7f), size, size * 1.25f, 0, light, 1);
            }
        }

        // ---- Earth breaks

        private static void Earth(EffectPen pen, EffectLayer layer, float t, in EffectPlace at, FieldLayout layout)
        {
            float own = Size(at.High) * at.Scale, its = Size(at.ToHigh) * at.Scale;
            switch (layer)
            {
                case EffectLayer.Charge:
                    Cracks(pen, at.X, at.Feet, own * .85f * (.4f + (.6f * Jump(t))), 5, .8f * Fall(t, .85f));
                    for (var i = 0; i < 7; i++)
                    {
                        // Pieces of the ground come loose and hang around him.
                        var turn = ((i / 7f) + (t * .12f)) * 2 * Pi;
                        pen.IsUnder = Math.Sin(turn) > 0;
                        var size = own * (.2f + (.17f * pen.Dice(i)));
                        var up = Settle((t * 1.5f) - (i * .06f)) * own * (.25f + (.6f * pen.Dice(i + 10)));
                        pen.Put(Rock(i), at.X + (Cos(turn) * own * .56f), at.Feet - up - (Sin(turn) * own * .14f), size, size, (t * 90 * ((i % 2 * 2) - 1)) + (i * 50), Rise(t - (i * .04f), 9) * Fall(t, .88f), Edge, Solid);
                    }
                    pen.IsUnder = false;
                    break;
                case EffectLayer.Travel:
                    // The ground breaks open, nearer and nearer to him.
                    for (var i = 0; i < 6; i++)
                    {
                        var part = (i + .8f) / 6.2f;
                        var since = t - (part * .75f);
                        var high = own * (.5f + (.09f * i)) * Jump(since * 7) * Fall(since, .35f);
                        float x = Between(at.X, at.ToX, part), y = Between(at.Feet, at.ToFeet, part) + ((i % 2) * 16);
                        pen.Up(EffectCell.Spike1 + (i % 2), x, y, 90 - (at.Way * 16), high, own * .46f, 1, Edge, at.Way < 0, Solid);
                    }
                    break;
                case EffectLayer.Slash:
                    for (var i = 0; i < 3; i++)
                    {
                        var high = its * (.75f + (.25f * i)) * Jump((t - (i * .14f)) * 7) * Fall(t, .7f);
                        pen.Up(EffectCell.Spike1 + (i % 2), at.ToX + (at.Way * its * ((i * .34f) - .5f)), at.ToFeet + 12, 90 - (at.Way * 24), high, its * .55f, 1, Edge, at.Way < 0, Solid);
                    }
                    break;
                case EffectLayer.Impact:
                    {
                        Glow(pen, at.ToX, at.ToY, its * 1.7f, .3f * Fall(t, .1f));
                        for (var k = 0; k < 5; k++)
                        {
                            var i = k < 2 ? k - 2 : k < 4 ? 4 - k : 0; // the outer ones first, the middle one before all
                            var high = its * (1.35f - (.24f * Math.Abs(i))) * Jump(t * 9) * Fall(t, .55f);
                            pen.Up(EffectCell.Spike1 + (k % 2), at.ToX + (i * its * .2f), at.ToFeet + 14, 90 - (i * 21), high, its * .52f, 1, Edge, i < 0, Solid);
                        }
                        for (var i = 0; i < 9; i++) Fly(pen, Rock(i), at.ToX, at.ToFeet - (its * .35f), its, t, i, 9, .3f, cover: Solid);
                        break;
                    }
                case EffectLayer.Glow:
                    for (var i = 0; i < 6; i++)
                    {
                        // What flew up comes down, bounces once and lies there.
                        var size = its * (.18f + (.14f * pen.Dice(i)));
                        var fall = Part((t * 2.6f) - (.5f * pen.Dice(i + 10)));
                        var up = fall < 1 ? (1 - (fall * fall)) * its * .8f : Part(Sin(Part((t * 2.6f) - 1 - (.5f * pen.Dice(i + 10))) * Pi)) * its * .1f;
                        pen.Put(Rock(i), at.ToX + (((i / 5f) - .5f) * its * 1.7f), at.ToFeet - up - (size * .3f), size, size, (i * 70) + (Part(fall) * 160), Rise(t, 12) * Fall(t, .75f), Edge, Solid);
                    }
                    break;
                case EffectLayer.Floor:
                    OnTheFloor(pen, at.ToX, at.ToFeet, its * 2, .5f * Fall(t, .2f));
                    Cracks(pen, at.ToX, at.ToFeet, its * 1.45f * (.6f + (.4f * Jump(t * 6))), 8, Fall(t, .5f));
                    break;
                case EffectLayer.Screen:
                    // The picture itself cracks, from him to every edge.
                    Glow(pen, at.ToX, at.ToY, 1400, .4f * Fall(t, 0) * Fall(t, 0));
                    for (var i = 0; i < 7; i++)
                        pen.Along(EffectCell.Crack1 + (i % 2), at.ToX, at.ToY, (i * 51.4f) + (18 * pen.Dice(i)), layout.Width * (.75f + (.25f * pen.Dice(i + 9))), 330, .8f * Goes(pen, t, i), .5f, 0, i % 3 == 0);
                    break;
            }
        }

        // Stone is no light: it hides what is behind it, and only its edges shine a little.
        private const float Edge = .35f, Solid = 1.6f;

        private static EffectCell Rock(int which) => EffectCell.Rock1 + (which % 4);

        private static void Cracks(EffectPen pen, float x, float feet, float length, int count, float light)
        {
            (pen.IsUnder, pen.Flat) = (true, Floor);
            for (var i = 0; i < count; i++)
                pen.Along(EffectCell.Crack1 + (i % 2), x, feet, (i * 360f / count) + (22 * pen.Dice(i + 30)), length * (.75f + (.35f * pen.Dice(i + 35))), length * .7f, light, .3f);
            (pen.IsUnder, pen.Flat) = (false, 1);
        }

        // ---- Light rays

        private static void Light(EffectPen pen, EffectLayer layer, float t, in EffectPlace at, FieldLayout layout)
        {
            float own = Size(at.High) * at.Scale, its = Size(at.ToHigh) * at.Scale;
            switch (layer)
            {
                case EffectLayer.Charge:
                    OnTheFloor(pen, at.X, at.Feet, own * 1.6f, .5f * Rise(t, 3) * Fall(t, .8f));
                    for (var i = 0; i < 3; i++)
                    {
                        // Beams from above come nearer to each other until they are one.
                        var apart = (i - 1) * own * .4f * (1 - (.75f * t));
                        pen.IsUnder = i % 2 == 0;
                        pen.Along(EffectCell.Ray, at.X + (apart * 1.7f), at.Feet - (own * 1.9f), 270 - ((i - 1) * 10 * (1 - t)), own * 2.1f, own * .26f, .5f * Rise(t - (i * .06f), 5) * Fall(t, .82f), .6f);
                    }
                    pen.IsUnder = false;
                    pen.Flat = .34f;
                    pen.Put(EffectCell.Halo, at.X, at.Feet - (own * 1.12f), own * (.95f - (.25f * t)), own * (.95f - (.25f * t)), t * 60, .95f * Rise(t, 4) * Fall(t, .85f), 1);
                    pen.Flat = 1;
                    pen.Put(EffectCell.Star, at.HandX, at.HandY, own * .9f * t, own * .9f * t, 0, Fall(t, .9f), 1);
                    break;
                case EffectLayer.Travel:
                    {
                        // One straight beam. It is there at once, and only gets thinner.
                        var (_, _, way) = OnTheWay(at, 1, 0);
                        var far = Far(at.ToX - at.HandX, at.ToY - at.HandY);
                        var long_ = far * Settle(t * 2.4f) * 1.12f;
                        pen.Along(EffectCell.Ray, at.HandX, at.HandY, way, long_, own * .42f * (1 - (.5f * t)), .9f, 1);
                        pen.Along(EffectCell.Ray, at.HandX, at.HandY, way, long_, own * .16f, 1, 1);
                        pen.Put(EffectCell.Star, at.HandX, at.HandY, own * .8f, own * .8f, 0, Fall(t, .3f), 1);
                        var (x, y, _) = OnTheWay(at, Settle(t * 2.4f), 0);
                        pen.Put(EffectCell.Star, x, y, own * .95f, own * .95f, 0, 1, 1);
                        break;
                    }
                case EffectLayer.Slash:
                    for (var i = 0; i < 2; i++)
                    {
                        // Two straight cuts across him.
                        var way = i == 0 ? 38 : 142;
                        var turn = way * Pi / 180;
                        var long_ = its * 2 * Settle((t - (i * .2f)) * 4);
                        pen.Along(EffectCell.Ray, at.ToX - (Cos(turn) * its), at.ToY + (Sin(turn) * its), way, long_, its * .22f * Fall(t, .3f), long_ > 0 ? 1 : 0, 1);
                    }
                    break;
                case EffectLayer.Impact:
                    {
                        Glow(pen, at.ToX, at.ToY, its * 1.8f, .3f * Fall(t, .1f));
                        pen.Along(EffectCell.Ray, at.ToX, at.ToFeet - (its * 3), 270, its * 3.1f, its * .6f * Fall(t, .25f), .5f, .5f);
                        for (var i = 0; i < 12; i++)
                        {
                            var long_ = its * (i % 2 == 0 ? 1.2f : .8f) * (.55f + (.45f * Settle(t * 2.5f)));
                            var turn = (15 + (i * 30)) * Pi / 180;
                            pen.Along(EffectCell.Ray, at.ToX + (Cos(turn) * its * .22f), at.ToY - (Sin(turn) * its * .22f), 15 + (i * 30), long_, its * .17f * Fall(t, .3f), .75f, .8f);
                        }
                        var wide = its * (.6f + (1.2f * Settle(t * 1.6f)));
                        pen.Put(EffectCell.Halo, at.ToX, at.ToY, wide, wide, t * 12, Fall(t, .35f), 1);
                        pen.Put(EffectCell.Star, at.ToX, at.ToY, its * 2 * (1 - (.4f * t)), its * 2 * (1 - (.4f * t)), 0, Fall(t, .3f), 1);
                        Glints(pen, at.ToX, at.ToY, its, t, 7, Fall(t, .6f));
                        break;
                    }
                case EffectLayer.Glow:
                    for (var i = 0; i < 4; i++)
                        pen.Along(EffectCell.Ray, at.ToX + ((i - 1.5f) * its * .32f), at.ToFeet + 6, 90, its * (1.2f + (.5f * pen.Dice(i))), its * .16f * Fall(t, .1f), .5f * Rise(t, 9), .5f);
                    Glints(pen, at.ToX, at.ToY, its * .9f, t, 8, Fall(t, .7f));
                    break;
                case EffectLayer.Floor:
                    OnTheFloor(pen, at.ToX, at.ToFeet, its * 2.6f, .85f * Fall(t, .2f));
                    (pen.IsUnder, pen.Flat) = (true, Floor);
                    for (var i = 0; i < 2; i++)
                    {
                        var wide = its * (i == 0 ? 2.1f : 1.3f) * (.6f + (.4f * Settle(t * 2.5f)));
                        pen.Put(EffectCell.Halo, at.ToX, at.ToFeet, wide, wide, i == 0 ? t * 30 : 7 - (t * 30), Fall(t, .4f), 1);
                    }
                    break;
                case EffectLayer.Screen:
                    Glow(pen, at.ToX, at.ToY, 1500, .6f * Fall(t, 0) * Fall(t, 0));
                    for (var i = 0; i < 14; i++)
                        pen.Along(EffectCell.Ray, at.ToX, at.ToY, (i * 25.7f) + (9 * pen.Dice(i)), layout.Width * (i % 2 == 0 ? 1.15f : .8f), i % 2 == 0 ? 190 : 110, .6f * Goes(pen, t, i), .7f);
                    break;
            }
        }

        private static void Glints(EffectPen pen, float x, float y, float wide, float t, int count, float light)
        {
            for (var i = 0; i < count; i++)
            {
                // Each shines up once at its own time.
                var shines = Part(1 - (Math.Abs(t - (.15f + (.65f * pen.Dice(i + 40)))) * 4.5f));
                var size = wide * .36f * shines;
                pen.Put(EffectCell.Glint, x + ((pen.Dice(i + 50) - .5f) * 2 * wide), y - ((pen.Dice(i + 60) - .5f) * 1.7f * wide) - (t * 30), size, size, 0, light, 1);
            }
        }

        // ---- Dark smears

        private const float Dim = .5f, Black = .88f;

        private static void Dark(EffectPen pen, EffectLayer layer, float t, in EffectPlace at, FieldLayout layout)
        {
            float own = Size(at.High) * at.Scale, its = Size(at.ToHigh) * at.Scale;
            switch (layer)
            {
                case EffectLayer.Charge:
                    Puddle(pen, at.X, at.Feet, own * 1.5f * Settle(t * 2), t, Fall(t, .85f));
                    for (var i = 0; i < 6; i++)
                    {
                        // Strokes that are drawn into him, round and round.
                        var way = (i * 60) - (t * 240);
                        var turn = way * Pi / 180;
                        var far = own * (.95f - (.68f * t * t));
                        pen.IsUnder = i % 2 == 0;
                        pen.Put(Smear(i), at.X + (Cos(turn) * far), at.Feet - (own * .5f) - (Sin(turn) * far * .8f), own * .85f, own * .3f, way - 118, Dim * Rise(t - (i * .03f), 5) * Fall(t, .85f), 1.2f, Black * 2, i % 2 == 0);
                    }
                    pen.IsUnder = false;
                    break;
                case EffectLayer.Travel:
                    {
                        // One stroke from him to the other, thick at its head.
                        var (x, y, way) = OnTheWay(at, Settle(t * 1.6f), 0);
                        var long_ = Far(x - at.HandX, y - at.HandY) + (own * .3f);
                        pen.Along(EffectCell.Smear2, at.HandX, at.HandY + (own * .12f), way, long_ * .9f, own * .45f, Dim, 1.2f, Black * 2, true);
                        pen.Along(EffectCell.Smear1, at.HandX, at.HandY, way, long_, own * .72f, Dim, 1.4f, Black * 2, at.Way < 0);
                        break;
                    }
                case EffectLayer.Slash:
                    Stroke(pen, 0, at.ToX, at.ToY, at.Way > 0 ? -38 : 218, its * 2.1f, its * .62f, t * 2.6f, Fall(t, .6f));
                    break;
                case EffectLayer.Impact:
                    {
                        // Three strokes, one over the other, and what sprays off them.
                        var wide = its * (1 + (.5f * Settle(t * 2)));
                        pen.Put(EffectCell.Blot, at.ToX, at.ToY, wide * 1.15f, wide * 1.15f, 25 + (t * 14), Dim * Fall(t, .55f), 1.6f, Black * 2);
                        Stroke(pen, 1, at.ToX, at.ToY - (its * .05f), at.Way > 0 ? 28 : 152, its * 2.3f, its * .55f, t * 5, Fall(t, .5f));
                        Stroke(pen, 0, at.ToX, at.ToY + (its * .05f), at.Way > 0 ? -34 : 214, its * 2.4f, its * .62f, (t * 5) - .35f, Fall(t, .5f));
                        Stroke(pen, 2, at.ToX, at.ToY, 262, its * 1.9f, its * .42f, (t * 5) - .7f, Fall(t, .5f));
                        for (var i = 0; i < 8; i++)
                        {
                            var way = (i * 45) + (30 * pen.Dice(i));
                            var far = its * (.45f + (.75f * Settle(t * 1.5f) * (.6f + (.6f * pen.Dice(i + 10)))));
                            pen.Along(EffectCell.Fleck, at.ToX + (Cos(way * Pi / 180) * far), at.ToY - (Sin(way * Pi / 180) * far), way, its * .4f, its * .16f, Dim * Fall(t, .45f), 1.6f, Black * 2);
                        }
                        break;
                    }
                case EffectLayer.Glow:
                    for (var i = 0; i < 4; i++)
                    {
                        // It runs down.
                        var long_ = its * (.55f + (.35f * pen.Dice(i))) * (.4f + (.6f * Settle(t * 1.5f)));
                        pen.Along(Smear(i), at.ToX + ((i - 1.5f) * its * .3f), at.ToFeet - (its * .95f) + (t * its * .25f), 270, long_, its * .24f, Dim * .9f * Rise(t, 8) * Fall(t, .55f), 1.1f, Black * 2, i % 2 == 0);
                    }
                    break;
                case EffectLayer.Floor:
                    Puddle(pen, at.ToX, at.ToFeet, its * 2.3f * (.5f + (.5f * Settle(t * 3))), t, Fall(t, .55f));
                    break;
                case EffectLayer.Screen:
                    // Someone wipes over the picture from both sides.
                    for (var i = 0; i < 5; i++)
                    {
                        var isLeft = i % 2 == 0;
                        var long_ = layout.Width * (.62f + (.3f * pen.Dice(i)));
                        pen.Along(Smear(i), isLeft ? -60 : layout.Width + 60, layout.FieldHeight * ((i + .6f) / 5.2f), (isLeft ? 0 : 180) + ((pen.Dice(i + 5) - .5f) * 24), long_, 300, Dim * Goes(pen, t, i), 1.6f, 1.7f, i > 2);
                    }
                    break;
            }
        }

        private static EffectCell Smear(int which) => EffectCell.Smear1 + (which % 3);

        /// <summary>Through this place, pulled as far as t says.</summary>
        private static void Stroke(EffectPen pen, int which, float x, float y, float way, float length, float wide, float t, float light)
        {
            if (t <= 0) return;
            var turn = way * Pi / 180;
            pen.Along(Smear(which), x - (Cos(turn) * length / 2), y + (Sin(turn) * length / 2), way, length * (.25f + (.75f * Settle(t))), wide, Dim * light, 1.6f, Black * 2, which == 1);
        }

        private static void Puddle(EffectPen pen, float x, float feet, float wide, float t, float light)
        {
            (pen.IsUnder, pen.Flat) = (true, Floor);
            pen.Put(EffectCell.Blot, x, feet, wide, wide, t * 40, Dim * light, 1.4f, Black * 2);
            pen.Along(EffectCell.Smear2, x - (wide * .55f), feet, 8, wide * 1.1f, wide * .5f, Dim * light, 1.2f, Black * 2);
            (pen.IsUnder, pen.Flat) = (false, 1);
        }

        /// <summary>
        /// For what lies over the whole field: each piece goes at its own time, and none moves. So no place gets brighter again, and all of it is
        /// one flash and never two.
        /// </summary>
        private static float Goes(EffectPen pen, float t, int which) => 1 - Smooth((t - (.25f * pen.Dice(which + 100))) / .75f);

        // ---- For all of them

        private static void Glow(EffectPen pen, float x, float y, float wide, float light) => pen.Put(EffectCell.Shine, x, y, wide, wide, 0, light, 0);

        private static void OnTheFloor(EffectPen pen, float x, float feet, float wide, float light)
        {
            (pen.IsUnder, pen.Flat) = (true, Floor);
            pen.Put(EffectCell.Shine, x, feet, wide, wide, 0, light, 0);
            (pen.IsUnder, pen.Flat) = (false, 1);
        }

        /// <summary>From the hand to the middle of the other, in a bow so many units high.</summary>
        /// <returns>The place, and which way it goes there, in degrees.</returns>
        private static (float X, float Y, float Way) OnTheWay(in EffectPlace at, float part, float bow)
        {
            float wayX = at.ToX - at.HandX, wayY = at.ToY - at.HandY;
            return (at.HandX + (wayX * part), at.HandY + (wayY * part) - (Sin(part * Pi) * bow), (float)Math.Atan2(-wayY + (Cos(part * Pi) * Pi * bow), wayX) * 180 / Pi);
        }

        /// <summary>What it loses on its way.</summary>
        private static void Trail(EffectPen pen, EffectCell cell, in EffectPlace at, float t, int count, float size, float bow)
        {
            for (var i = 0; i < count; i++)
            {
                var part = t - .1f - (i * .1f);
                if (part <= 0) return;
                var (x, y, way) = OnTheWay(at, part, bow);
                pen.Put(cell, x, y + ((pen.Dice(i) - .5f) * size * 4) + (i * i * 2), size * (1 - (i * .12f)), size * (1 - (i * .12f)), way + 90 + (i * 40), .9f - (.15f * i), .8f);
            }
        }

        private static void Splash(EffectPen pen, EffectCell cell, float x, float y, float wide, float t, int count, float size, bool follows)
        {
            for (var i = 0; i < count; i++) Fly(pen, cell, x, y, wide, t, i, count, size, follows);
        }

        /// <summary>Thrown up, and down again.</summary>
        private static void Fly(EffectPen pen, EffectCell cell, float x, float y, float wide, float t, int i, int count, float size, bool follows = false, float cover = 0)
        {
            float right = ((i + .5f) / count * 2) - 1, up = 1.5f + (1.1f * pen.Dice(i + 80));
            right *= 1.15f + (.35f * pen.Dice(i + 85));
            var large = wide * size * (.7f + (.7f * pen.Dice(i + 90)));
            float moves = up - (4.4f * t);
            var turn = follows ? ((float)Math.Atan2(moves, right) * 180 / Pi) - 90 : (i * 47) + (t * 320 * ((i % 2 * 2) - 1));
            pen.Put(cell, x + (right * t * wide), y - (((up * t) - (2.2f * t * t)) * wide), large, large, turn, Fall(t, .65f), cover > 0 ? Edge : .9f, cover);
        }

        /// <summary>The effect is as large as the figure, but a giant does not fill the field with it.</summary>
        private static float Size(float high) => Math.Min(high, 240);

        private static float Sin(float turn) => (float)Math.Sin(turn);
        private static float Cos(float turn) => (float)Math.Cos(turn);
        private static float Far(float x, float y) => (float)Math.Sqrt((x * x) + (y * y));
        private static float Between(float from, float to, float share) => from + ((to - from) * share);

        /// <summary>From 0 to 1, so many times faster than the whole.</summary>
        private static float Rise(float t, float faster) => Smooth(t * faster);

        /// <summary>1 until then, and 0 at the end.</summary>
        private static float Fall(float t, float from) => 1 - Part((t - from) / (1 - from));

        /// <summary>Fast at first, and it settles.</summary>
        private static float Settle(float t)
        {
            var left = 1 - Part(t);
            return 1 - (left * left * left);
        }

        /// <summary>Up at once and a little too far, then back: hard things do not float.</summary>
        private static float Jump(float t) => t <= 0 ? 0 : t < .5f ? t * 2.3f : t < 1 ? 1.15f - ((t - .5f) * .3f) : 1;
    }
}
