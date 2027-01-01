using System;
using Game.BattleView;
using Game.Config;
using ActionSlot = Game.Sim.ActionSlot;
using static Game.Impact.CutInShow;
using static Game.Impact.ImpactRows;

namespace Game.Impact
{
    /// <summary>
    /// A painted cut-in at each moment of it (ruling R88), each step above the last: Arts calm on a band, trueArts the whole picture in motion, superArts first
    /// close and then wide in a frame of its own. The ways are those of the film (tools/motion/play.py), the lengths those of the config. Nothing is ever half
    /// clear over the field: a painting comes and goes behind an edge. Numbers and reasons: README.md.
    /// </summary>
    public static class ShowcaseShow
    {
        // The painting is so much larger than what it fills, so that nobody sees where it ends when it moves.
        private const float Over = 1.08f;

        // Arts, from the foot of the field: the figure begins above the band and is cut by its foot, about at the belt.
        private const float ArtsTop = 806, ArtsSize = 950, ArtsFace = ArtsTop - (.19f * ArtsSize), BandSlope = 118;

        // Farther, and hair, face and coat would run over the same place one after the other: each is a change of light.
        private const float ComesFrom = 330;

        // At this share of the exit she is gone, and the band closes.
        private const float ArtsGoes = .7f;

        private const float SuperEdge = 50;
        private const int Trail = Showcase.MostLayers;

        /// <summary>So many ms after the strike each of them is open.</summary>
        public const float OpensIn = 130;

        private const int White = 0xffffff;

        /// <summary>
        /// The colors of one element, 0xRRGGBB. The first four lie over a painting: it is multiplied by them, so none can make it brighter. All Deep ones are about as dark, for the
        /// close look must not change the light of any place.
        /// </summary>
        private readonly struct Hue
        {
            public readonly int First, Deep, Aura, Warm, Ground, Shine;

            /// <param name="first">What comes first in the trueArts, before the own colors.</param>
            /// <param name="deep">All of the close look.</param>
            /// <param name="aura">The shape behind the hero.</param>
            /// <param name="warm">The moment in which the own colors come.</param>
            /// <param name="ground">The field at its edges, far darker than the element itself, so that the hero stands out.</param>
            /// <param name="shine">The light behind the hero and the lines in it.</param>
            public Hue(int first, int deep, int aura, int warm, int ground, int shine) => (First, Deep, Aura, Warm, Ground, Shine) = (first, deep, aura, warm, ground, shine);
        }

        private static readonly Hue Fire = new Hue(0xff2a14, 0xa01408, 0xff9440, 0xffc25e, 0x8c1408, 0xff5c20), Water = new Hue(0x1480ff, 0x0a48a8, 0x5cc8ff, 0xa8e0ff, 0x0a3a8c, 0x3aa8ff),
            Earth = new Hue(0x14a04c, 0x0a5a34, 0x70f090, 0xd0f0a0, 0x0a5030, 0x40c868), Light = new Hue(0xc07a08, 0x7a3a08, 0xffd860, 0xffe9a0, 0x7a3404, 0xf0a028), Night_ = new Hue(0x8a30ff, 0x5018a0, 0xc080ff, 0xd8b0ff, 0x341068, 0x9a50f0);

        /// <summary>The light that somebody of this element throws on others.</summary>
        internal static int LightOf(string tint) => ShadeOf(Between(HueOf(tint).Aura, White, .25f));

        private static Hue HueOf(string tint) => tint switch { "element_water" => Water, "element_earth" => Earth, "element_light" => Light, "element_dark" => Night_, _ => Fire };

        /// <summary>What must not be hidden in a fight together: the band needs so much room over it.</summary>
        public const float LeastBand = 130;
        private const float MostBand = 330;

        /// <param name="clear">In a fight together: nothing may lie lower than this. Null: alone, and the whole field is there for it.</param>
        public static void Draw(Piece[] over, ref WordPlace name, ref WordPlace levelWord, float ms, float length, ActionSlot level, CutInSteps steps, Showcase painting, string tint, string? panel, bool hasFigure, bool hasBand, bool isFollowed, bool isStill, bool isFollowing, float share, float? clear, FieldLayout layout)
        {
            Clear(over, ref name, ref levelWord);
            if (ms >= length) return;
            var at = new Moment
            {
                Ms = ms - steps.StrikeMs,
                // One that is short does everything in less time, or it would leave before it stands.
                Entry = Math.Max(1, steps.EntryMs * share),
                Colored = Math.Max(1, (steps.ColorMs - steps.StrikeMs) * share),
                // One that had no room to come step by step has none to go like that.
                Leaves = isFollowed || isStill ? 0 : Part((ms - length + steps.ExitMs) / Math.Max(1, steps.ExitMs)),
                IsStill = isStill,
                IsShort = share < 1,
                IsOpen = isStill || isFollowing,
            };
            at.Stays = Drift((at.Ms - at.Colored) / Math.Max(1, length - steps.ExitMs - steps.StrikeMs - at.Colored));
            if (clear is { } lowest)
            {
                Together(over, ref name, ref levelWord, at, level, painting, tint, panel, hasFigure, lowest, layout);
                return;
            }
            NameOf(over, ref name, ref levelWord, ms, steps, level, tint, SolidFor(at.Leaves), hasBand, layout);
            if (level == ActionSlot.Arts) Arts(over, ref name, ref levelWord, at, painting, tint, panel, hasFigure, layout);
            else if (level == ActionSlot.TrueArts) TrueArts(over, at, painting, tint, panel, hasFigure, layout);
            else SuperArts(over, ref name, at, painting, tint, panel, hasFigure, share, layout);
        }

        /// <summary>The same picture with so much of its light. The bar of the name is dark as it is.</summary>
        internal static void Calm(Piece[] over, float light)
        {
            var share = (float)Math.Pow(light, 1 / 2.2);
            for (var i = 0; i < CutInShow.BandAt; i++)
                if (over[i].Alpha > 0 && over[i].Shade != 0) over[i].Shade = ShadeOf(Between(0, over[i].Shade & White, share));
                else if (over[i].Tint == Bright) over[i].Alpha *= light;
        }

        /// <summary>Where it covers the field, for the guard.</summary>
        public static LightBox PlaceOf(ActionSlot level, float? clear, FieldLayout layout)
        {
            if (clear is { } lowest) return new LightBox(0, 0, layout.Width, Math.Max(1, FootOf(lowest)));
            if (level == ActionSlot.Arts) return LightBox.Around(layout.Width * .49f, layout.FieldHeight - ((ArtsTop + PanelFoot) / 2), ArtsSize * .8f, ArtsTop - PanelFoot);
            return new LightBox(0, 0, layout.Width, layout.FieldHeight);
        }

        /// <summary>Where the plate over the bar begins: what shall be seen stands over it.</summary>
        private static float PlateTop(float foot) => foot - BandMiddle - (BandHeight / 2) - Plate - 4;

        /// <summary>Behind the middle of the bar, which is solid: where a painting of the whole field ends.</summary>
        private static float EndsAt(float foot) => foot - BandMiddle;

        private static float FootOf(float clear) => clear < LeastBand ? 0 : Math.Min(MostBand, clear);

        // ---- Arts: this is me

        private static void Arts(Piece[] over, ref WordPlace name, ref WordPlace levelWord, in Moment at, Showcase painting, string tint, string? panel, bool hasFigure, FieldLayout layout)
        {
            float foot = layout.FieldHeight, middle = layout.Width / 2, bottom = foot - PanelFoot, top = foot - PanelTop;
            // The band opens from its middle like an eye. She fades on it while she goes on toward the enemy, and then it closes: its edge never cuts her head.
            var open = at.Ms < 0 ? 0 : (at.IsOpen ? 1 : Settle(at.Ms / 70)) * (1 - Ease((at.Leaves - ArtsGoes) / (1 - ArtsGoes)));
            float half = (bottom - top) / 2 * open, center = (top + bottom) / 2;
            var out_ = Ease(at.Leaves);
            Streaks(over, layout, at, top + 130, bottom - 20, panel == null ? 0 : at.Ms < 0 ? .5f * Part((at.Ms + 80) / 60) : at.Ms < at.Entry ? .8f : .35f, 1.2f, open, false, HueOf(tint).Warm);
            if (at.Ms < 0) return;
            // The bar of the name begins where the band ends: one piece, and no field between them. Also while she is not there yet or has gone before it: else the bar would jump.
            const float gap = PanelFoot - BandMiddle - (BandHeight / 2);
            (over[BandAt].Y, over[BandAt].Height) = (over[BandAt].Y - (gap / 2), over[BandAt].Height + gap);
            (levelWord.Y, over[PlateAt].Y, over[LineAt].Y) = (levelWord.Y - gap, over[PlateAt].Y - gap, over[LineAt].Y - gap);
            if (panel != null)
            {
                var hue = HueOf(tint);
                HitShow.Put(ref over[PanelAt], ImpactPicture.Panel, middle, center, layout.Width, half * 2, 0, 1, panel);
                if (panel == tint)
                {
                    over[PanelAt].Shade = ShadeOf(hue.Ground);
                    HitShow.Put(ref over[BackAt], ImpactPicture.PanelLines, middle, center, layout.Width, half * 2, 0, .75f, Bright);
                    over[BackAt].Shade = ShadeOf(hue.Shine);
                }
                // Two thin lines of light along its edges, the upper one as steep as the band is.
                var slope = BandSlope * open;
                var turn = -(float)(Math.Atan2(slope, layout.Width) * 180 / Math.PI);
                // The upper one runs behind her head.
                // Soft at its rim: a turned line with a hard one would have steps.
                HitShow.Put(ref over[BorderAt], ImpactPicture.Glow, middle, center - half + (slope / 2), layout.Width * 1.5f, 18, turn, .9f * Part(open * 4), "gold");
                over[BorderAt].Shade = ShadeOf(HueOf(tint).Warm);
                HitShow.Put(ref over[FrameAt], ImpactPicture.Square, middle, center + half, layout.Width, 6, 0, .9f * Part(open * 4), "gold");
                over[FrameAt].Shade = ShadeOf(HueOf(tint).Warm);
            }
            if (!hasFigure) return;
            // In the place of another one he is there at once: on his way the gate would hold him, half beside the glass.
            var comes = at.IsOpen ? 1 : Settle(at.Ms / at.Entry);
            var within = new LightBox(0, 0, layout.Width, at.Leaves > 0 ? center + half : bottom);
            // She tears away toward the enemy, drawn out behind, and is gone before the band closes. Farther in so short a time, and too many places would change their light.
            var there = 1 - Part(at.Leaves / ArtsGoes);
            // The heads of all of them are at one height: the face is what an Arts is about.
            var drift = .02f * layout.Width;
            var spot = painting.Sign == null ? new Spot(layout.Width * .5f, foot - ArtsFace, ArtsSize * painting.Near, painting)
                : Framed(painting, ArtsSize * painting.Near, foot - ArtsFace, layout.Width - (2 * drift), bottom - Plate, bottom, 1.03f).Aside(drift, 0);
            var from = spot.Nearer(1 + (.02f * at.Stays)).Aside((ComesFrom * (1 - comes)) - (drift * at.Stays) - (500 * out_), 0);
            // Her own colors drawn out behind her: red, green and blue shadows look like an error on a painting.
            var fast = (1 - comes) + (at.Leaves > 0 ? .5f : 0);
            Painting(over, from, painting, at.Stays, White, there, within);
            for (var i = 0; i < Trail && fast > .03f && painting.Figure is { } figure; i++)
                Copy(over, i, from.Aside((Trail - i) * 60 * fast, 0), figure, White, .3f * there * (1 + i) / (Trail + 1), within);
            Rim(over, from, painting, HueOf(tint).Aura, .6f * there * comes, within);
        }

        // ---- trueArts: now I do something

        private static void TrueArts(Piece[] over, in Moment at, Showcase painting, string tint, string? panel, bool hasFigure, FieldLayout layout)
        {
            float wide = layout.Width, foot = layout.FieldHeight;
            // An edge of fire runs over the field, and behind it is the picture. At the end the next edge takes it away again.
            // It has more than half in its first picture: that is the moment for which the guard was asked.
            var opens = at.IsOpen ? 1 : Mix(.52f, 1, Settle(at.Ms / OpensIn));
            var edge = at.Ms < 0 ? 0 : at.Leaves > 0 ? Ease(at.Leaves) : opens;
            var within = at.Ms < 0 ? default : at.Leaves > 0 ? new LightBox(0, 0, wide * (1 - edge), foot) : new LightBox(0, 0, wide * edge, foot);
            Streaks(over, layout, at, 40, foot - 40, at.Ms < at.Entry ? .9f : .55f, 2.6f, at.Ms < 0 ? 1 : 1 - at.Leaves, false, HueOf(tint).Warm);
            if (at.Ms < 0) return;
            if (within.Right <= 0) return;
            if (panel != null) HitShow.Put(ref over[PanelAt], ImpactPicture.Square, within.Right / 2, foot / 2, within.Right, foot, 0, 1, panel);
            // Darker behind her, so that she and her aura stand out.
            var hue = HueOf(tint);
            if (panel != null && panel != tint) HitShow.Put(ref over[BorderAt], ImpactPicture.Square, within.Right / 2, foot / 2, within.Right, foot, 0, .4f, Dark);
            // First a dark field and then a light in it is a change more, so much of its light is in the field from the start: all of it in a short one.
            if (panel != null && panel == tint) over[PanelAt].Shade = ShadeOf(Between(hue.Ground, hue.Shine, at.IsShort ? .5f : .35f));
            if (edge > 0 && edge < 1)
            {
                // A thin blade of light on the very line where the picture ends, and its glow round it. The glow is no brighter than the field: it runs over all of it.
                HitShow.Put(ref over[FrameAt], ImpactPicture.Glow, within.Right, foot / 2, 170, foot * 1.5f, 0, painting.Sign == null ? .95f : .7f, tint);
                HitShow.Put(ref over[BladeAt], ImpactPicture.Spark, within.Right, foot * .46f, foot * 1.35f, 64, 90, 1, Bright);
                over[BladeAt].Shade = ShadeOf(hue.Warm);
            }
            if (!hasFigure) return;
            // It comes far too large and in one color, and snaps to its place. Then it goes on growing: nothing in it stands.
            var comes = at.IsStill ? 1 : Settle(at.Ms / at.Colored);
            var near = 1 + ((painting.Sign == null ? .6f : .4f) * (1 - comes)) + ((painting.Sign == null ? .06f : .03f) * at.Stays) + ((painting.Sign == null ? .25f : 0) * Ease(at.Leaves));
            // The whole figure with all he has, and round it the brightest field of the three.
            var spot = (painting.Sign == null ? Whole(painting, 0, wide, foot) : Framed(painting, Over * Math.Min(Math.Max(wide, foot * .8f), foot * 1.05f) * painting.Near, foot * .3f, wide, PlateTop(foot), foot, 1.045f)).Nearer(near);
            // She ends at the bar of the name, like somebody behind a parapet: with the legs going on under it the bar would cut her.
            within = new LightBox(within.Left, within.Top, within.Right, EndsAt(foot));
            // The lines behind are slower than the hero and the sparks before are faster: so there is depth. They come when the edge has uncovered the field.
            if (panel == tint) Field(over, spot, hue, at, foot, edge < 1 ? 0 : Smooth((at.Ms - OpensIn) / 120), at.IsShort ? 0 : .5f, at.IsShort ? .35f : .7f);
            Rim(over, spot, painting, hue.Aura, .7f * comes, within);
            Painting(over, spot, painting, at.Stays, at.IsStill || at.IsShort ? White : Burning(hue, comes), 1, within);
            if (!(painting.Figure is { } figure)) return;
            // The aura: her own shape in the color of her element, again and again a little larger.
            Aura(over, spot, painting.Aura ?? figure, hue.Aura, 1200, painting.Aura == null ? .12f : .08f, (painting.Aura == null ? .5f : .35f) * comes, within, at.Ms);
        }

        /// <summary>Two copies behind her that grow and go, one in the middle of the way of the other: together they are always as strong, so nothing blinks.</summary>
        private static void Aura(Piece[] over, in Spot spot, ShowcaseLayer figure, int shade, float ms, float reach, float alpha, in LightBox within, float time)
        {
            for (var i = 0; i < 2; i++)
            {
                var beat = Fraction((time / ms) + (i * .5f));
                var there = (float)Math.Sin(beat * Math.PI);
                Copy(over, i, spot.Nearer(1.02f + (reach * beat)), figure, shade, alpha * there * there, within);
            }
        }

        // ---- superArts: this is my final form

        private static void SuperArts(Piece[] over, ref WordPlace name, in Moment at, Showcase painting, string tint, string? panel, bool hasFigure, float share, FieldLayout layout)
        {
            float middle = layout.Width / 2, foot = layout.FieldHeight;
            // A pane of its own between two burning lines. It opens from the middle and bursts at the end.
            var open = at.Ms < 0 ? 0 : at.IsOpen ? 1 : Settle(at.Ms / 80);
            var half = (middle - SuperEdge) * Mix(.6f, 1, open);
            var gone = 1 - Part((at.Leaves - .62f) / .38f);
            var isWide = at.IsStill || at.IsShort || at.Ms >= at.Colored;
            if (at.Ms < 0) return;
            var hue = HueOf(tint);
            // One who has a shape of light breaks out of the frame: it burns behind him, and what he holds lies over it.
            var breaksOut = painting.Sign != null;
            var within = breaksOut && isWide ? new LightBox(0, 0, layout.Width, foot) : new LightBox(middle - half, 0, middle + half, foot);
            if (panel != null) HitShow.Put(ref over[PanelAt], ImpactPicture.Square, middle, foot / 2, half * 2, foot, 0, 1, panel);
            if (panel != null && panel == tint) over[PanelAt].Shade = ShadeOf(hue.Ground);
            // When she stands there whole, all else is night, beside the pane too, and only she and the frame burn.
            if (panel != null) HitShow.Put(ref over[BorderAt], ImpactPicture.Square, middle, foot / 2, half * 2, foot, 0, isWide ? .8f : .94f, Dark);
            // The night of this element: darker than anybody who stands in it.
            if (panel != null) over[BorderAt].Shade = ShadeOf(Between(hue.Ground, 0, .8f));
            // Beside the pane it is night as well, always as dark: so the pane is a window and not a card that is too small. Only when it is open, for until then it would be dark where light comes next.
            for (var i = 0; i < 2 && panel != null && open >= 1; i++)
            {
                ref var beside = ref over[i == 0 ? BorderAt + 1 : BackAt + 2];
                HitShow.Put(ref beside, ImpactPicture.Square, i == 0 ? (middle - half) / 2 : layout.Width - ((middle - half) / 2), foot / 2, middle - half, foot, 0, .7f * gone, Dark);
                beside.Shade = over[BorderAt].Shade;
            }
            // A fire behind her breast lights the night, as wide as the pane. For one who breaks out it burns at his feet and its light goes up: he towers over it.
            if (panel != null && isWide)
            {
                HitShow.Put(ref over[BackAt], ImpactPicture.Glow, middle, foot * (breaksOut ? .95f : .45f), half * (breaksOut ? 2 : 1.6f), foot * (breaksOut ? 1.3f : .95f), 0, (breaksOut ? .7f : .42f) * gone, "gold");
                // As wide as the pane and no wider, for nothing cuts them off.
                HitShow.Put(ref over[BackAt + 1], ImpactPicture.Rays, middle, foot * (breaksOut ? 1 : .42f), half * 2, foot * ((breaksOut ? 2.2f : 1.5f) + (.12f * at.Stays)), 0, .4f * gone, "gold");
                (over[BackAt].Shade, over[BackAt + 1].Shade) = (ShadeOf(panel == tint ? hue.Shine : hue.Ground), ShadeOf(panel == tint ? hue.Shine : hue.Ground));
            }
            if (isWide) Streaks(over, layout, at, middle - half + 30, middle + half - 30, .85f, .8f, gone, true, hue.Warm);
            // It flickers less than what counts as a change of light: twice a second for so long would be too many.
            var burns = .92f + (.03f * (float)Math.Sin(at.Ms * .013f));
            for (var i = 0; i < 2 && panel != null; i++)
            {
                var frame = (breaksOut && isWide ? BackAt + 3 : FrameAt) + i;
                HitShow.Put(ref over[frame], ImpactPicture.Glow, middle + (((i * 2) - 1) * half), foot / 2, 80 + (60 * at.Leaves), foot * 1.5f, 0, burns * gone, "gold");
                HitShow.Put(ref over[frame + 2], ImpactPicture.Square, middle, i == 0 ? 5 : foot - 5, half * 2, 10, 0, burns * gone, "gold");
                // Between the two lights a hard edge, as above and below.
                HitShow.Put(ref over[frame + 4], ImpactPicture.Square, middle + (((i * 2) - 1) * (half - 3)), foot / 2, 8, foot, 0, burns * gone, "gold");
                over[frame].Shade = ShadeOf(hue.Shine);
                over[frame + 2].Shade = over[frame + 4].Shade = ShadeOf(hue.Aura);
            }
            // The bar of the name stays inside the frame. Where somebody breaks out of it, it is before all of that one.
            over[BandAt].Width = breaksOut && isWide ? layout.Width : half * 2;
            for (var i = 0; i < 2; i++) over[LineAt + i].Width = Math.Min(over[LineAt + i].Width, half * 2);
            over[PanelAt].Alpha *= gone;
            over[BorderAt].Alpha *= gone;
            name.Scale *= 1 + (.4f * Ease(at.Leaves));
            if (!hasFigure) return;
            var whole = painting.Sign == null ? Whole(painting, middle - half, middle + half, foot) : Framed(painting, Over * Math.Min(Math.Max(layout.Width, foot * .8f), foot * 1.05f) * painting.Near, foot * .24f, layout.Width, PlateTop(foot), foot, 1.035f);
            within = new LightBox(within.Left, within.Top, within.Right, EndsAt(foot));
            var seen = at.Colored * .26f; // who it is, at once: the whole painting stands still
            if (isWide)
            {
                var since = at.IsStill ? 1 : Part((at.Ms - (at.IsShort ? 0 : at.Colored)) / 100);
                var near = (1 + ((breaksOut ? .03f : .07f) * at.Stays)) * (1 + ((breaksOut ? .2f : .35f) * (1 - Settle(since)))) * (1 + (.4f * Ease(at.Leaves)));
                var spot = whole.Nearer(near);
                Painting(over, spot, painting, at.Stays, at.IsShort ? White : Between(hue.Warm, White, since), gone, within);
                Rim(over, spot, painting, hue.Warm, .8f * gone, within);
                if (painting.Figure is { } figure) Aura(over, spot, painting.Aura ?? figure, hue.Aura, 1800, painting.Aura == null ? .16f : .08f, (painting.Aura == null ? .5f : .2f) * gone, within, at.Ms);
                return;
            }
            if (at.Ms < seen)
            {
                var first = whole.Nearer(1.1f - (.05f * at.Ms / at.Colored));
                Rim(over, first, painting, hue.First, .5f, within);
                Painting(over, first, painting, 0, hue.Deep, 1, within);
                return;
            }
            // All of this is so dark and even that no place of it changes its light enough to count: so there is room for the jump that follows.
            // Close: the look runs along her weapon up to the face, all in one color.
            var goes = Smooth((at.Ms - seen) / (at.Colored - seen) * 1.15f);
            Rim(over, Close(goes), painting, hue.First, .5f, within);
            Painting(over, Close(goes), painting, 0, hue.Deep, 1, within);
            // As far as it moves in a picture, it is drawn out along its way: no flicker.
            for (var i = 0; i < Trail && painting.Figure is { } drawn; i++)
            {
                var before = Smooth(((at.Ms - seen) / (at.Colored - seen) * 1.15f) - ((Trail - i) * .035f));
                Copy(over, i, Close(before), drawn, hue.Deep, painting.Sign == null ? .5f : .28f, within);
            }

            Spot Close(float along)
            {
                // From the grip past the shoulder to the face, as places of the painting.
                float x, y;
                if ((painting.Look ?? painting.Sign) is { } at_) (x, y) = (Mix(at_.X - painting.FaceX, 0, along), Mix(at_.Y - painting.FaceY, .02f, along));
                else if (along < .5f) (x, y) = (Mix(-.27f, -.16f, along * 2), Mix(.2f, .1f, along * 2));
                else (x, y) = (Mix(-.16f, 0, (along * 2) - 1), Mix(.1f, .02f, (along * 2) - 1));
                var size = (painting.Sign == null ? whole.Size : Math.Min(whole.Size, foot * 1.2f)) * Mix(2.3f, 2.1f, along);
                return new Spot(middle - (x * size), (foot * .46f) - (y * size), size, painting);
            }
        }

        // ---- In a fight together nothing waits, so nothing may be hidden: a band over the heads

        private static void Together(Piece[] over, ref WordPlace name, ref WordPlace levelWord, in Moment at, ActionSlot level, Showcase painting, string tint, string? panel, bool hasFigure, float clear, FieldLayout layout)
        {
            var foot = FootOf(clear);
            if (at.Ms < 0 || foot <= 0) return;
            var open = (at.IsOpen ? 1 : Settle(at.Ms / 80)) * (1 - Ease((at.Leaves - .4f) / .6f));
            float wide = layout.Width, bottom = foot * open, out_ = Ease(at.Leaves / .6f);
            var comes = at.IsStill ? 1 : Settle(at.Ms / at.Entry);
            if (panel != null)
            {
                HitShow.Put(ref over[PanelAt], ImpactPicture.Square, wide / 2, bottom / 2, wide, bottom, 0, 1, panel);
                var hue = HueOf(tint);
                if (panel == tint) over[PanelAt].Shade = ShadeOf(Between(hue.Ground, hue.Shine, .25f));
                // Behind the words it is night, over whatever the hero holds there.
                HitShow.Put(ref over[ShineAt], ImpactPicture.Glow, wide * .7f, bottom * .46f, wide * .95f, bottom * 1.5f, 0, .85f * Part((open - .7f) * 5), Dark);
                over[ShineAt].Shade = ShadeOf(Between(hue.Ground, 0, .72f));
                HitShow.Put(ref over[FrameAt], ImpactPicture.Square, wide / 2, Math.Max(3, bottom - 3), wide, 6, 0, .9f * Part(open * 4), level == ActionSlot.Arts ? tint : "gold");
                over[FrameAt].Shade = ShadeOf(hue.Aura);
            }
            var size = foot * (level == ActionSlot.Arts ? 2.3f : level == ActionSlot.TrueArts ? 2.7f : 3.1f);
            // So near that all heads are as large as each other, whatever the step makes of it when the whole field is there.
            if (painting.Sign != null) size = foot * painting.Near * (level == ActionSlot.Arts ? 2.3f : level == ActionSlot.TrueArts ? 2f : 3);
            var within = new LightBox(0, 0, wide, bottom);
            if (hasFigure && out_ < 1)
            {
                var spot = new Spot((wide * .3f) + (ComesFrom * (1 - comes)) - (900 * out_) - (.02f * wide * at.Stays), foot * .5f, size * (1 + (.03f * at.Stays)), painting);
                Painting(over, spot, painting, at.Stays, White, 1, within);
            }
            var solid = Part(at.Ms / 60) * (1 - at.Leaves);
            (name.X, name.Y, name.Scale, name.Alpha) = ((wide * .68f) - (300 * (1 - comes)), foot * .58f, .85f, solid * Part((open - .7f) * 5));
            (levelWord.X, levelWord.Y, levelWord.Scale, levelWord.Alpha) = (wide * .68f, foot * .27f, 1, name.Alpha * comes);
        }

        // ---- What all of them need

        private struct Moment
        {
            /// <summary>Since the strike, in ms. Below 0: only lines rush by.</summary>
            public float Ms;
            public float Entry, Colored, Stays, Leaves;
            public bool IsStill;

            /// <summary>It comes in the own colors at once: first one color, then these, and then gone would be one change of light too many within a second.</summary>
            public bool IsShort;

            /// <summary>Its panel is all there from the first picture on: it takes the place of the one before, and the field must not blink between them.</summary>
            public bool IsOpen;
        }

        /// <summary>The painting, seen from its face.</summary>
        private readonly struct Spot
        {
            public readonly float FaceX, FaceY, Size;
            private readonly float _u, _v;

            public Spot(float faceX, float faceY, float size, Showcase painting) : this(faceX, faceY, size, painting.FaceX, painting.FaceY) { }

            private Spot(float faceX, float faceY, float size, float u, float v) => (FaceX, FaceY, Size, _u, _v) = (faceX, faceY, size, u, v);

            public float X => FaceX + ((.5f - _u) * Size);
            public float Y => FaceY + ((.5f - _v) * Size);
            public Spot Nearer(float times) => new Spot(FaceX, FaceY, Size * times, _u, _v);
            public Spot Aside(float x, float y) => new Spot(FaceX + x, FaceY + y, Size, _u, _v);
        }

        /// <summary>It fills this part of the field, also in its corners, and the face is where one looks first.</summary>
        private static Spot Whole(Showcase painting, float left, float right, float foot)
        {
            var size = Over * Math.Max(right - left, foot) * painting.Near;
            // What the hero holds far to one side draws the look a little there.
            var x = Between(((left + right) / 2) + (painting.Sign == null ? 0 : (painting.FaceX - .5f) * size * .3f), right - ((1 - painting.FaceX) * size), left + (painting.FaceX * size));
            var y = Between(foot * .27f, foot - ((1 - painting.FaceY) * size), painting.FaceY * size);
            return new Spot(x, y, size, painting);

            static float Between(float wanted, float least, float most) => Math.Min(most, Math.Max(least, wanted));
        }

        // Round the middle of a face and of what he fights with, so much of the painting belongs to it.
        private const float FaceHalf = .075f, SignHalf = .07f, SignAbove = .1f, SignBelow = .04f;

        /// <summary>
        /// The hero with his face and with what he fights with (Showcase.Sign) in one picture, as large as asked if both have room: on the glass, over <paramref name="low"/>, and the cut of
        /// the body not above <paramref name="foot"/>. Above the painting is only light, and its sides are clear, so it may be smaller than its place.
        /// </summary>
        /// <param name="grows">So many times as large he gets while he stands there, round his face.</param>
        private static Spot Framed(Showcase painting, float size, float faceY, float wide, float low, float foot, float grows)
        {
            var (signX, signY) = painting.Sign!.Value;
            float dx = signX - painting.FaceX, dy = signY - painting.FaceY;
            float left = Math.Max(FaceHalf, SignHalf - dx) * grows, right = Math.Max(FaceHalf, dx + SignHalf) * grows, up = Math.Max(FaceHalf, SignAbove - dy) * grows, down = Math.Max(FaceHalf, dy + SignBelow) * grows;
            var under = 1 - painting.FaceY;
            // A fist below the face comes over the bar only when he is large enough, for his cut must stay at the foot.
            if (under > down) size = Math.Max(size, (foot - low) / (under - down));
            size = Math.Min(size, Math.Min(wide / (left + right), low / (up + down)));
            // The two together in the middle.
            var x = (wide / 2) - ((right - left) / 2 * size);
            var y = Math.Min(low - (down * size), Math.Max(up * size, Math.Max(faceY, foot - (under * size))));
            return new Spot(x, y, size, painting);
        }

        /// <summary>Each layer goes a little farther than the one behind it, within what its drawing bears.</summary>
        private static void Painting(Piece[] over, in Spot spot, Showcase painting, float stays, int shade, float alpha, in LightBox within)
        {
            var way = 0f;
            for (var i = 0; i < painting.Layers.Count; i++)
            {
                var layer = painting.Layers[i];
                if (i > 0) way += layer.Moves * (stays - .5f);
                Put(ref over[PaintAt + i], spot.Aside(-way * spot.Size, 0), layer, shade, alpha, within);
            }
        }

        private static void Copy(Piece[] over, int place, in Spot spot, ShowcaseLayer layer, int shade, float alpha, in LightBox within)
        {
            Put(ref over[EchoAt + place], spot, layer, shade, alpha, within);
            over[EchoAt + place].IsGhost = true;
        }

        private static void Put(ref Piece piece, in Spot spot, ShowcaseLayer layer, int shade, float alpha, in LightBox within)
        {
            HitShow.Put(ref piece, ImpactPicture.Square, spot.X, spot.Y, spot.Size, spot.Size, 0, alpha, Bright);
            (piece.Shade, piece.Layer, piece.Within) = ((1 << 24) | shade, layer, within);
        }

        /// <summary>The light behind the head, and lines that run toward it. They come nearer slowly, slower than the hero does.</summary>
        private static void Field(Piece[] over, in Spot spot, in Hue hue, in Moment at, float foot, float there, float shine, float lines)
        {
            if (there <= 0) return;
            var size = foot * 2.3f * (1 + (.1f * at.Stays));
            HitShow.Put(ref over[BackAt], ImpactPicture.Glow, spot.FaceX, spot.FaceY + (foot * .12f), foot * 1.45f, foot * 1.35f, 0, shine * there, Bright);
            HitShow.Put(ref over[BackAt + 1], ImpactPicture.Rays, spot.FaceX, spot.FaceY + (foot * .08f), size, size, 3 * at.Stays, lines * there, Bright);
            (over[BackAt].Shade, over[BackAt + 1].Shade) = (ShadeOf(hue.Shine), ShadeOf(hue.Aura));
        }

        /// <summary>The light right behind the shape of the hero, for whoever has one. It stands still, so nothing in it blinks.</summary>
        private static void Rim(Piece[] over, in Spot spot, Showcase painting, int shade, float alpha, in LightBox within)
        {
            if (painting.Aura == null) return;
            // The light comes from above and behind, so its rim is wider there: an even one looks like a sticker.
            Put(ref over[RimAt], spot.Aside(spot.Size * .004f, spot.Size * -.007f), painting.Aura, shade, alpha, within);
            over[RimAt].IsGhost = true;
        }

        /// <summary>Lines that rush by toward the enemy, or splinters that rise and turn like embers over a fire.</summary>
        private static void Streaks(Piece[] over, FieldLayout layout, in Moment at, float from, float to, float alpha, float speed, float solid, bool isRising, int shade)
        {
            for (var i = 0; i < StreakCount; i++)
            {
                float share = Fraction(i * .618f), run = Fraction((i * .37f) + ((at.Ms + 1000) / 1000 * speed * (.7f + (.6f * share)))), longer = 260 + (420 * Fraction(i * .29f)), at_ = Mix(from, to, share);
                if (isRising) HitShow.Put(ref over[StreakAt + i], ImpactPicture.Shard, at_ + (22 * (float)Math.Sin((run * 9) + i)), layout.FieldHeight + 60 - (run * (layout.FieldHeight + 120)), 12 + (longer * .035f), 12 + (longer * .035f), run * 500, alpha * solid, "gold");
                else HitShow.Put(ref over[StreakAt + i], ImpactPicture.Spark, layout.Width + longer - (run * (layout.Width + (2 * longer))), at_, longer, 5 + (6 * share), 180, alpha * solid, Bright);
                // White ones over a field and its figures look like an error in the drawing.
                over[StreakAt + i].Shade = ShadeOf(shade);
            }
        }

        /// <summary>Red, then orange, then the colors of the painting.</summary>
        private static int Burning(in Hue hue, float share) => share < .5f ? Between(hue.First, hue.Aura, share * 2) : Between(hue.Aura, White, (share * 2) - 1);

        /// <summary>The bar of a name: its ground, the darker strip on it for the small word, and the lines along its two edges.</summary>
        internal static (int Band, int Strip, int Line) BarOf(string tint, ActionSlot level)
        {
            var hue = HueOf(tint);
            return (ShadeOf(hue.Ground), ShadeOf(Between(hue.Ground, 0, level == ActionSlot.Arts ? .62f : level == ActionSlot.TrueArts ? .5f : .35f)), ShadeOf(hue.Warm));
        }

        private static int ShadeOf(int shade) => (1 << 24) | shade;

        private static int Between(int from, int to, float share)
        {
            var all = 0;
            for (var i = 16; i >= 0; i -= 8) all |= (int)Mix((from >> i) & 255, (to >> i) & 255, Part(share)) << i;
            return all;
        }

        /// <summary>The slow way while the hero stands: it never stops, and it gets a little slower.</summary>
        private static float Drift(float share) => 1 - (float)Math.Pow(1 - Part(share), 1.5);

        private static float Ease(float share) => Part(share) * Part(share);

        private static float Smooth(float share)
        {
            share = Part(share);
            return share * share * (3 - (2 * share));
        }
    }
}
