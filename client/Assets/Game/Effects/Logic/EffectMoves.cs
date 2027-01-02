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
        /// <summary>Whoever is taller, a giant, gets effects no larger than this one.</summary>
        internal const float FullHeight = 240;

        private const float Floor = .32f, Pi = (float)Math.PI;

        /// <param name="t">How much of it has passed, 0 to 1.</param>
        public static void Draw(EffectPen pen, EffectLayer layer, float t, in EffectPlace at, FieldLayout layout)
        {
            if (layer == EffectLayer.Spray) Spray(pen, t, at);
            else switch (pen.Element)
                {
                    case Element.Fire: Fire(pen, layer, t, at, layout); break;
                    case Element.Water: Water(pen, layer, t, at, layout); break;
                    case Element.Earth: Earth(pen, layer, t, at, layout); break;
                    case Element.Light: Light(pen, layer, t, at, layout); break;
                    case Element.Dark: Dark(pen, layer, t, at, layout); break;
                }
        }

        // ---- The large shape of an Arts

        /// <summary>In ms: as large as it gets within two pictures, then it stays so, then it goes. See T-258.</summary>
        public const float GreatGrows = 66, GreatStays = 170, GreatGoes = 300;

        private const float GreatLight = .62f;

        /// <summary>What an Arts throws over the field when it strikes: one shape that is as wide as it is meant to be. It lies behind everybody, so the one who is struck stands out before it. One piece or two, for it is large.</summary>
        /// <param name="ms">How long it has been there.</param>
        /// <param name="wide">In units of the canvas.</param>
        public static void Great(EffectPen pen, float ms, float wide, in EffectPlace at)
        {
            var goes = Part((ms - GreatGrows - GreatStays) / GreatGoes);
            var light = GreatLight * (1 - (goes * goes));
            var full = wide * (.55f + (.45f * Settle(ms / GreatGrows)) + (.06f * goes));
            pen.IsUnder = true;
            switch (pen.Element)
            {
                case Element.Fire:
                    // Two walls of flame, one on each side of him. Behind him it stays dark: fire right behind somebody red, and nobody sees him any more (ruling R87).
                    for (var i = 0; i < 2; i++)
                        pen.Up(EffectCell.Tongue1 + (i * 2), at.ToX + ((i == 0 ? -.34f : .34f) * full), at.ToFeet + 20, 90 + ((i == 0 ? 12 : -12) * (1 + goes)), full * (.62f + (.2f * goes)), full * .42f, light, .5f, i == 0, .5f);
                    break;
                case Element.Water:
                    // Rings that run away from him over the ground, and one tall bow on the side that the blow goes to.
                    pen.Put(EffectCell.Rings, at.ToX, at.ToFeet, full * 1.1f, full * .34f, 0, light, .45f);
                    pen.Put(EffectCell.Arc, at.ToX + (at.Way * .16f * full), at.ToY, full * .9f, full * .9f, at.Way > 0 ? 12 : 168, light * .8f, .6f);
                    break;
                case Element.Earth:
                    // Spikes as tall as the field leans away on both sides of him.
                    for (var i = 0; i < 2; i++)
                        pen.Up(EffectCell.Spike1 + i, at.ToX + ((i == 0 ? -.2f : .2f) * full), at.ToFeet + 10, 90 + (i == 0 ? 24 : -24), full * .62f * (1 - (.3f * goes)), full * .6f, light, .5f, i == 0, .5f);
                    break;
                case Element.Light:
                    pen.Put(EffectCell.Halo, at.ToX, at.ToY, full, full, ms * .05f, light, .6f);
                    pen.Put(EffectCell.Ray, at.ToX, at.ToY, full * 1.05f, full * .2f * (1 - (.6f * goes)), at.Way * 42, light, .7f);
                    break;
                case Element.Dark:
                    // Two claws that close on him from above and from below.
                    for (var i = 0; i < 2; i++) pen.Put(EffectCell.Smear1 + i, at.ToX, at.ToY + ((i == 0 ? -.3f : .3f) * full * (1 - (.25f * goes))), full, full * .36f, (i * 180) + (at.Way * (16 + (14 * goes))), light, .5f, .6f, i > 0);
                    break;
            }
            pen.IsUnder = false;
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
                        // Those before him only reach his hips and are fainter, so he stays in sight.
                        var high = own * (pen.IsUnder ? .5f + (.35f * t) : .34f + (.12f * t)) * Rise(t - (i * .05f), 5);
                        pen.Up(Tongue(t, i), at.X + (Cos(turn) * own * .46f * (1 - (.3f * t))), at.Feet + 8 - (Sin(turn) * own * .15f), 90 + (Cos(turn) * 12), high, high * .8f, (pen.IsUnder ? .8f : .5f) * Fall(t, .82f), .7f, i % 2 == 0);
                    }
                    pen.IsUnder = false;
                    Embers(pen, at.X, at.Feet, own * .7f, t, 6, .9f * Fall(t, .8f));
                    break;
                case EffectLayer.Travel:
                    {
                        // A ball of flames that drags its curls behind it.
                        var flown = t * t * (1.6f - (.6f * t));
                        var (x, y, way) = OnTheWay(at, flown, 46);
                        own *= .4f + (.6f * Math.Min(1, flown * 2)); // small in his hand, or he would be gone behind it
                        Glow(pen, x, y, own * 1.5f, .55f);
                        for (var i = 0; i < 5; i++)
                        {
                            var long_ = own * (1.05f - (.16f * i)) * Rise(t, 5);
                            pen.Up(Tongue(t, i), x, y, way + 180 + ((i - 2) * 17), long_, long_ * .75f, .85f, .7f, i % 2 == 0);
                        }
                        pen.Put(EffectCell.Swirl, x, y, own * .55f, own * .55f, t * 300, 1, 1);
                        Trail(pen, EffectCell.Ember, at, t, 6, own * .16f, 46);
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
                    // It goes up in flames: they stand on the ground round him, uneven, and lean away from the blow. Beside a giant and not on his edge.
                    var apart = Math.Max(1, Math.Min(Widest, at.ToHigh / FullHeight));
                    Glow(pen, at.ToX, at.ToY, its * 2.1f, .4f * Fall(t, .1f));
                    for (var i = 0; i < 7; i++)
                    {
                        var side = Spread[i];
                        pen.IsUnder = i < 3;
                        var high = (i < 3 ? Math.Min(at.ToHigh * at.Scale, 400) * .8f : its) * (1.75f - (.75f * Math.Abs(side)) + (.4f * pen.Dice(i))) * (.4f + (.6f * Settle((t * 2.4f) - (.12f * pen.Dice(i + 9)))));
                        var x = at.ToX + (side * its * .62f * (i < 3 ? 1 : apart));
                        if (i < 3) pen.Up(EffectCell.Flame, x, at.ToFeet + 12 - (its * .5f * t), 90 - (side * 16), high, high * .62f, .2f * Fall(t, .45f), Behind, i % 2 == 0);
                        else pen.Up(Tongue(0, i), x, at.ToFeet + 16 - (its * .7f * t), 90 - (side * 26), high * .66f, high * .48f, .8f * Fall(t, .2f), .8f, side < 0);
                    }
                    pen.IsUnder = false;
                    Embers(pen, at.ToX, at.ToFeet - (its * .3f), its * 1.3f, t, 12, Fall(t, .5f));
                    break;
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
                    for (var i = 0; i < 5; i++)
                    {
                        // A wall of them from below, no two alike and tall at the edges. Their feet are far below the field.
                        var high = layout.FieldHeight * Walls[i];
                        pen.Up(EffectCell.Flame, layout.Width * (Walls[i + 5] + (.05f * pen.Dice(i))), layout.FieldHeight + (high * .15f), 90 - (at.Way * 5), high, high * (.62f + (.16f * pen.Dice(i + 8))), .7f * Goes(pen, t, i), .8f, i % 2 == 0);
                    }
                    break;
            }
        }

        /// <summary>
        /// How white the flames and the crown of water behind him are: deep in color and faint. With white hearts they were as bright as he is, and his outline was
        /// gone in them. And the ones before a giant stand up to so many times further apart.
        /// </summary>
        private const float Behind = .15f, Widest = 1.8f;

        /// <summary>From left to right, but never in even steps. The first three stand behind him.</summary>
        private static readonly float[] Spread = { -.38f, .5f, .06f, -.95f, .98f, -.62f, .3f };

        /// <summary>How high each large flame is, as a part of the field, and then where it stands.</summary>
        private static readonly float[] Walls = { .74f, .36f, .47f, .3f, .62f, .02f, .27f, .5f, .7f, .93f };

        private static EffectCell Tongue(float t, int which) => EffectCell.Tongue1 + (((int)(t * 2) + which) % 4);

        /// <summary>They rise, and none goes straight.</summary>
        private static void Embers(EffectPen pen, float x, float feet, float wide, float t, int count, float light)
        {
            for (var i = 0; i < count; i++)
            {
                var up = (t * (.8f + (.7f * pen.Dice(i + 40)))) + (.25f * pen.Dice(i + 50));
                var sway = Sin((up * 5) + i) * wide * .14f;
                // Dots and short streaks in turns.
                var size = wide * (.05f + (.05f * pen.Dice(i + 60))) * (1.1f - Part(up * .8f));
                pen.Put(EffectCell.Ember, x + ((pen.Dice(i + 70) - .5f) * wide * 1.1f) + sway, feet - (up * wide * 1.1f), size * 1.5f, size * (i % 3 == 0 ? 1.5f : 4), Cos((up * 5) + i) * -24, light, 1);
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
                        pen.Put(EffectCell.Rings, at.X, y, wide, wide, (t * 130) + (i * 120), .7f * Fall(t, .82f), .7f);
                        pen.IsUnder = false;
                        pen.Put(EffectCell.Arc, at.X, y, wide, wide, 270 + (Sin((t * 9) + i) * 40), .7f * Fall(t, .82f), .7f);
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
                        pen.Put(EffectCell.Arc, x, y, size, size, way, part > 0 ? .95f - (.2f * i) : 0, .9f);
                    }
                    Trail(pen, EffectCell.Drop, at, t, 5, own * .16f, 20);
                    break;
                case EffectLayer.Slash:
                    for (var i = 0; i < 2; i++)
                    {
                        // Large bows that sweep past him.
                        var size = its * (1.7f - (.4f * i)) * (.7f + (.3f * Settle(t * 3)));
                        var way = (at.Way > 0 ? 0 : 180) + ((at.Way > 0 ? -1 : 1) * Between(-55, 50, Settle((t * 1.6f) - (i * .15f))));
                        pen.Put(EffectCell.Arc, at.ToX, at.ToY, size, size, way, .95f * Rise(t - (i * .12f), 8) * Fall(t, .55f), .9f);
                    }
                    break;
                case EffectLayer.Impact:
                    {
                        // It is thrown up round him like a crown, opens and sinks.
                        Glow(pen, at.ToX, at.ToY, its * 1.9f, .35f * Fall(t, .1f));
                        var tall = Math.Min(at.ToHigh * at.Scale, 380);
                        var wide = tall * (1.1f + (.3f * Settle(t * 1.8f)));
                        var high = tall * 1.25f * (.6f + (.4f * Settle(t * 3.2f))) * (1 - (.45f * t * t));
                        pen.IsUnder = true;
                        pen.Up(EffectCell.Crown, at.ToX, at.ToFeet + (its * .1f), 90, high * 1.25f, wide * 1.15f, .5f * Fall(t, .5f), Behind, true, .5f);
                        pen.IsUnder = false;
                        pen.Up(EffectCell.Crown, at.ToX, at.ToFeet + (its * .18f), 90, high * .72f, wide, .9f * Fall(t, .5f), .6f, false, .5f);
                        Splash(pen, EffectCell.Drop, at.ToX, at.ToFeet - (its * .5f), its * 1.2f, t, 5, .24f, true);
                        break;
                    }
                case EffectLayer.Glow:
                    for (var i = 0; i < 2; i++)
                    {
                        var part = Part((t * 1.5f) - (i * .35f));
                        var wide = its * (.5f + (.75f * part));
                        (pen.IsUnder, pen.Flat) = (true, Floor);
                        pen.Put(EffectCell.Rings, at.ToX, at.ToFeet, wide * 1.5f, wide * 1.5f, 200 - (part * 120), part > 0 ? .6f * Fall(part, .2f) : 0, .5f);
                        (pen.IsUnder, pen.Flat) = (false, 1);
                    }
                    Drops(pen, at.ToX, at.ToY, its * .75f, t, 4, Fall(t, .6f));
                    break;
                case EffectLayer.Floor:
                    OnTheFloor(pen, at.ToX, at.ToFeet, its * 2.2f, .6f * Fall(t, .2f));
                    pen.IsUnder = true;
                    pen.Flat = Floor;
                    for (var i = 0; i < 2; i++)
                    {
                        var part = Part((t * 1.5f) - (i * .3f));
                        var wide = its * (.6f + (1.8f * Settle(part)));
                        pen.Put(EffectCell.Rings, at.ToX, at.ToFeet, wide, wide, (i * 130) + (t * 20), part > 0 ? .9f * Fall(part, .3f) : 0, .7f);
                    }
                    break;
                case EffectLayer.Screen:
                    Glow(pen, at.ToX, at.ToY, 1500, .5f * Fall(t, 0) * Fall(t, 0));
                    {
                        // One wave out of the depth of the field, behind the figures. He stands in the hollow under its crest, and its back falls behind him over his horns (T-264).
                        var wide = layout.Width * 1.15f;
                        pen.IsUnder = true;
                        pen.Put(EffectCell.Wave, at.ToX - (at.Way * wide * .2f), at.ToY - (wide * .1f), wide, wide * .82f, 0, .95f * Goes(pen, t, 0), .85f, .85f, at.Way > 0);
                        pen.IsUnder = false;
                    }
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
                        for (var k = 0; k < 6; k++)
                        {
                            // Taller than he is. The tallest ones stand behind him, so he stays in sight.
                            pen.IsUnder = k < 3;
                            var high = (k < 3 ? Math.Min(at.ToHigh * at.Scale, 460) * Peaks[k] : its * Peaks[k]) * Jump((t * 9) - (k * .12f)) * Fall(t, .6f);
                            pen.Up(EffectCell.Spike1 + (k % 2), at.ToX + (Peaks[k + 6] * its), at.ToFeet + (k < 3 ? -6 : 18), 90 - (Peaks[k + 6] * 24), high, Math.Min(high * .75f, its * 1.05f), 1.5f, Edge * 1.4f, Peaks[k + 6] < 0, Solid);
                        }
                        pen.IsUnder = false;
                        for (var i = 0; i < 9; i++) Fly(pen, Rock(i), at.ToX, at.ToFeet - (its * .35f), its, t, i, 9, .3f, cover: Solid);
                        break;
                    }
                case EffectLayer.Glow:
                    for (var i = 0; i < 6; i++)
                    {
                        // What flew up comes down, bounces once and lies there, flat on the ground.
                        var size = its * (.3f + (.2f * pen.Dice(i)));
                        var fall = Part((t * 5) - (.6f * pen.Dice(i + 10)));
                        var up = fall < 1 ? (1 - (fall * fall)) * its * .8f : Part(Sin(Part((t * 5) - 1 - (.6f * pen.Dice(i + 10))) * Pi)) * its * .08f;
                        var side = ((i + (.6f * pen.Dice(i + 20))) / 5.5f) - .55f;
                        pen.IsUnder = i % 3 == 1;
                        pen.Put(Rock(i), at.ToX + (side * its * 2.5f), at.ToFeet + (pen.IsUnder ? -8 : 14 + (24 * pen.Dice(i + 30))) - up - (size * .28f), size, size * .8f, (i * 70) + (Part(fall) * 160), 1.1f * Rise(t, 12) * Fall(t, .8f), Edge, Solid);
                    }
                    break;
                case EffectLayer.Floor:
                    OnTheFloor(pen, at.ToX, at.ToFeet, its * 2, .5f * Fall(t, .2f));
                    Cracks(pen, at.ToX, at.ToFeet, its * 1.45f * (.6f + (.4f * Jump(t * 6))), 8, Fall(t, .5f));
                    break;
                case EffectLayer.Screen:
                    // The ground of the whole field breaks, from where he stands.
                    Glow(pen, at.ToX, at.ToY, 1400, .4f * Fall(t, 0) * Fall(t, 0));
                    (pen.IsUnder, pen.Flat) = (true, Floor);
                    for (var i = 0; i < 6; i++)
                        pen.Along(EffectCell.Crack1 + (i % 2), at.ToX, at.ToFeet, (i * 60) + (34 * pen.Dice(i)), layout.Width * (.65f + (.45f * pen.Dice(i + 9))), 560, Chasm * Goes(pen, t, i), Lit, Deep, i % 3 == 0);
                    (pen.IsUnder, pen.Flat) = (false, 1);
                    break;
            }
        }

        // Stone is no light: it hides what is behind it, and only its edges shine a little.
        private const float Edge = .35f, Solid = 1.6f;

        // A crack is dark inside, and only its edge has light.
        private const float Chasm = .16f, Lit = 2.6f, Deep = 7;

        /// <summary>How high each spike is, and then how far beside him it stands.</summary>
        private static readonly float[] Peaks = { 1.4f, 1.25f, 1.15f, 1.05f, .8f, 1.1f, .3f, -.62f, .95f, -.8f, .38f, 1.02f };

        private static EffectCell Rock(int which) => EffectCell.Rock1 + (which % 4);

        private static void Cracks(EffectPen pen, float x, float feet, float length, int count, float light)
        {
            (pen.IsUnder, pen.Flat) = (true, Floor);
            for (var i = 0; i < count; i++)
                pen.Along(EffectCell.Crack1 + (i % 2), x, feet, (i * 360f / count) + (22 * pen.Dice(i + 30)), length * (.75f + (.35f * pen.Dice(i + 35))), length * .7f, Chasm * light, Lit, Deep);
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
                        var apart = (i - 1) * own * .4f * (1 - (.4f * t));
                        pen.IsUnder = i % 2 == 0;
                        pen.Along(EffectCell.Ray, at.X + (apart * 1.7f), at.Feet - (own * 1.9f), 270 - ((i - 1) * 10 * (1 - t)), own * 2.1f, own * .26f, .5f * Rise(t - (i * .06f), 5) * Fall(t, .82f), .4f);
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
                        pen.Along(EffectCell.Ray, at.ToX, at.ToFeet - (its * 3), 270, its * 3.1f, its * .5f * Fall(t, .25f), .5f, .4f);
                        for (var i = 0; i < 15; i++)
                        {
                            // A few long and wide ones, and many as thin as a needle. They begin beside him, so his pose stays in sight.
                            var isWide = i % 5 == 0;
                            var long_ = its * (isWide ? 1.7f : .7f + (.5f * pen.Dice(i))) * (.8f + (.2f * Settle(t * 2.5f)));
                            var way = 18 + (i * 24) + (12 * pen.Dice(i + 20));
                            var turn = way * Pi / 180;
                            pen.Along(EffectCell.Ray, at.ToX + (Cos(turn) * its * .34f), at.ToY - (Sin(turn) * its * .34f), way, long_, its * (isWide ? .3f : .07f) * Fall(t, .3f), .85f, .9f);
                        }
                        var wide = its * (1 + (.7f * Settle(t * 1.6f)));
                        pen.Put(EffectCell.Halo, at.ToX, at.ToY, wide, wide, 0, Fall(t, .35f), 1);
                        pen.Put(EffectCell.Star, at.ToX, at.ToY, its * 1.5f * (1 - (.5f * t)), its * 1.5f * (1 - (.5f * t)), 0, .8f * Fall(t, .05f) * Fall(t, .05f), 1);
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
                        pen.Put(EffectCell.Halo, at.ToX, at.ToFeet, wide, wide, i * 7, Fall(t, .4f), 1);
                    }
                    break;
                case EffectLayer.Screen:
                    Glow(pen, at.ToX, at.ToY, 1500, .6f * Fall(t, 0) * Fall(t, 0));
                    for (var i = 0; i < 18; i++)
                    {
                        // Four shafts, and thin ones between them.
                        var isWide = i < 4;
                        var way = isWide ? Shafts[i] + (10 * pen.Dice(i)) : ((i - 4) * 25.7f) + (18 * pen.Dice(i));
                        // They begin beside him, or all of them together would be one white spot.
                        var from = its * (isWide ? .3f : .55f);
                        pen.Along(EffectCell.Ray, at.ToX + (Cos(way * Pi / 180) * from), at.ToY - (Sin(way * Pi / 180) * from), way, layout.Width * (isWide ? 1.35f : .5f + (.6f * pen.Dice(i + 30))), isWide ? 300 : 26 + (34 * pen.Dice(i + 60)), (isWide ? .62f : .8f) * Goes(pen, t, i), isWide ? .35f : .8f);
                    }
                    break;
            }
        }

        private static readonly float[] Shafts = { 40, 112, 200, 292 };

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

        // Nearly nothing shines in a hole. Its rim does.
        private const float Hole = .12f, Rim = 6.5f;

        /// <summary>From where the strokes come: round him, and then over the field, there measured from where the party stands. Never in even steps.</summary>
        private static readonly float[] Pulled = { 12, 58, 97, 158, 196, 251, 309, 62, 88, 131, 178, 232, 283 };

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
                        // A light, and in the next moment a hole in it. It swallows him, draws the strokes in, and closes on itself.
                        Glow(pen, at.ToX, at.ToY, its * 3.4f, 1.7f * Fall(t, 0) * Fall(t, 0));
                        for (var i = 0; i < 7; i++)
                        {
                            var way = Pulled[i] + (12 * pen.Dice(i));
                            var turn = way * Pi / 180;
                            var part = Part((t * 1.35f) - (.2f * pen.Dice(i + 10)));
                            var far = its * (1.5f + (.6f * pen.Dice(i + 20))) * (1 - (part * part * .75f));
                            pen.Along(Smear(i), at.ToX + (Cos(turn) * far), at.ToY - (Sin(turn) * far), way + 180, far, its * (.24f + (.3f * pen.Dice(i + 30))), Hole * Fall(t, .7f), Rim, Black * 8, i % 2 == 0);
                        }
                        var wide = its * 1.95f * (.72f + (.28f * Settle(t * 7))) * (1 - Smooth((t - .3f) / .62f));
                        pen.Put(EffectCell.Void, at.ToX, at.ToY, wide, wide, 25 - (t * 80), Hole, Rim, Black * 9);
                        break;
                    }
                case EffectLayer.Glow:
                    for (var i = 0; i < 5; i++)
                    {
                        // It drips off him, each drop at its own time and with its own length, and runs dry above.
                        var part = Part((t * 1.7f) - (.5f * pen.Dice(i + 5)));
                        var long_ = its * (.35f + (.6f * pen.Dice(i))) * Settle(part * 2) * (1 - (.5f * part));
                        var x = at.ToX + ((((i + (.8f * pen.Dice(i + 15))) / 5) - .5f) * its * 1.15f);
                        var low = at.ToFeet - (its * (.85f - (.3f * pen.Dice(i + 25)))) + (part * part * its * .8f) + long_;
                        pen.Along(Smear(i), x, low - long_, 270, long_, its * (.12f + (.1f * pen.Dice(i + 35))), Hole * Fall(part, .75f), Rim, Black * 8, i % 2 == 0);
                    }
                    for (var i = 0; i < 5; i++)
                    {
                        // What is left of it comes loose and goes up.
                        var size = its * (.34f - (.24f * t)) * (.6f + (.6f * pen.Dice(i + 40)));
                        pen.Put(EffectCell.Fleck, at.ToX + ((pen.Dice(i + 45) - .5f) * its * 1.5f) + (Sin((t * 5) + i) * 16), at.ToY + (its * .3f) - (t * its * (.7f + (.8f * pen.Dice(i + 50)))), size, size * .5f, 60 + (60 * pen.Dice(i + 55)), Hole * Rise(t, 7) * Fall(t, .5f), Rim, Black * 8);
                    }
                    break;
                case EffectLayer.Floor:
                    Puddle(pen, at.ToX, at.ToFeet, its * 2.3f * (.5f + (.5f * Settle(t * 3))), t, Fall(t, .55f));
                    break;
                case EffectLayer.Screen:
                    // Everything is pulled to him. No stroke comes from where the party stands.
                    Glow(pen, at.ToX, at.ToY, 1500, .9f * Fall(t, 0) * Fall(t, 0) * Fall(t, 0));
                    var from = (float)Math.Atan2(at.ToFeet - at.Feet, at.X - at.ToX) * 180 / Pi;
                    for (var i = 0; i < 6; i++)
                    {
                        var way = from + Pulled[i + 7] + (14 * pen.Dice(i));
                        var turn = way * Pi / 180;
                        var long_ = layout.Width * (.5f + (.35f * pen.Dice(i + 5)));
                        var near = its * .3f;
                        pen.Along(Smear(i), at.ToX + (Cos(turn) * (long_ + near)), at.ToY - (Sin(turn) * (long_ + near)), way + 180, long_, 150 + (170 * pen.Dice(i + 11)), Hole * 1.4f * Goes(pen, t, i), Rim, Black * 6, i % 2 == 0);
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
            pen.Put(EffectCell.Void, x, feet, wide, wide, -t * 60, Hole * light, Rim * .7f, Black * 9);
            (pen.IsUnder, pen.Flat) = (false, 1);
        }

        /// <summary>
        /// For what lies over the whole field: each piece goes at its own time, and none moves. So no place gets brighter again, and all of it is
        /// one flash and never two.
        /// </summary>
        private static float Goes(EffectPen pen, float t, int which) => 1 - Smooth((t - (.25f * pen.Dice(which + 100))) / .75f);

        // ---- For all of them

        /// <summary>What flies off at a hit without an effect of its own: a few pieces that only this element has.</summary>
        private static void Spray(EffectPen pen, float t, in EffectPlace at)
        {
            var its = Size(at.ToHigh);
            for (var i = 0; i < 6; i++)
            {
                float way = (i * 60) + (50 * pen.Dice(i)), turn = way * Pi / 180, far = its * (.2f + (.55f * Settle(t * 1.4f) * (.5f + (.5f * pen.Dice(i + 10)))));
                float x = at.ToX + (Cos(turn) * far), y = at.ToY - (Sin(turn) * far), size = its * (.12f + (.09f * pen.Dice(i + 20))) * (1 - (.5f * t)), light = Fall(t, .4f);
                switch (pen.Element)
                {
                    case Element.Fire: pen.Put(EffectCell.Ember, x, y - (its * .3f * t), size * .7f, size * (i % 2 == 0 ? .7f : 1.7f), 0, light, .8f); break;
                    case Element.Water: pen.Put(EffectCell.Drop, x, y + (its * .5f * t * t), size, size * 1.2f, 0, light, .8f); break;
                    case Element.Earth: pen.Put(Rock(i), x, y + (its * .5f * t * t), size * 1.2f, size * 1.2f, way + (t * 200), light, Edge, Solid); break;
                    case Element.Light: pen.Put(EffectCell.Glint, x, y, size * 1.5f, size * 1.5f, 0, light, .8f); break;
                    case Element.Dark: pen.Along(EffectCell.Fleck, x, y, way + 180, size * 2.4f, size * .9f, Hole * light, Rim, Black * 8); break;
                }
            }
        }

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
        private static float Size(float high) => Math.Min(high, FullHeight);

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
