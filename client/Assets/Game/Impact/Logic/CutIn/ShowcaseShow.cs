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
        private const float ArtsTop = 806, ArtsSize = 950, BandSlope = 118;

        // Farther, and hair, face and coat would run over the same place one after the other: each is a change of light.
        private const float ComesFrom = 330;

        private const float SuperEdge = 50;
        private const int Trail = Showcase.MostLayers;

        /// <summary>So many ms after the strike each of them is open.</summary>
        public const float OpensIn = 130;

        // Colors that lie over a painting, 0xRRGGBB: it is multiplied by them, so none can make it brighter.
        private const int White = 0xffffff, Red = 0xff2a14, Deep = 0xa01408, Orange = 0xff9440, Warm = 0xffc25e;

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
                IsOpen = isStill || isFollowing,
            };
            at.Stays = Part((at.Ms - at.Colored) / Math.Max(1, length - steps.ExitMs - steps.StrikeMs - at.Colored));
            if (clear is { } lowest)
            {
                Together(over, ref name, ref levelWord, at, level, painting, tint, panel, hasFigure, lowest, layout);
                return;
            }
            NameOf(over, ref name, ref levelWord, ms, steps, level, tint, 1 - at.Leaves, hasBand, layout);
            if (level == ActionSlot.Arts) Arts(over, ref name, at, painting, panel, hasFigure, layout);
            else if (level == ActionSlot.TrueArts) TrueArts(over, at, painting, tint, panel, hasFigure, layout);
            else SuperArts(over, ref name, at, painting, panel, hasFigure, share, layout);
        }

        /// <summary>Where it covers the field, for the guard.</summary>
        public static LightBox PlaceOf(ActionSlot level, float? clear, FieldLayout layout)
        {
            if (clear is { } lowest) return new LightBox(0, 0, layout.Width, Math.Max(1, FootOf(lowest)));
            if (level == ActionSlot.Arts) return LightBox.Around(layout.Width * .49f, layout.FieldHeight - ((ArtsTop + PanelFoot) / 2), ArtsSize * .8f, ArtsTop - PanelFoot);
            return new LightBox(0, 0, layout.Width, layout.FieldHeight);
        }

        private static float FootOf(float clear) => clear < LeastBand ? 0 : Math.Min(MostBand, clear);

        // ---- Arts: this is me

        private static void Arts(Piece[] over, ref WordPlace name, in Moment at, Showcase painting, string? panel, bool hasFigure, FieldLayout layout)
        {
            float foot = layout.FieldHeight, middle = layout.Width / 2, bottom = foot - PanelFoot, top = foot - PanelTop;
            // The band opens from its middle like an eye. She fades on it while she goes on toward the enemy, and then it closes: its edge never cuts her head.
            var open = at.Ms < 0 ? 0 : (at.IsOpen ? 1 : Settle(at.Ms / 70)) * (1 - Ease((at.Leaves - .5f) / .5f));
            float half = (bottom - top) / 2 * open, center = (top + bottom) / 2;
            var out_ = Ease(at.Leaves);
            Streaks(over, layout, at, top + 130, bottom - 20, panel == null ? .25f : at.Ms < at.Entry ? .8f : .35f, 1.2f, open, false);
            if (at.Ms < 0) return;
            if (panel != null)
            {
                HitShow.Put(ref over[PanelAt], ImpactPicture.Panel, middle, center, layout.Width, half * 2, 0, 1, panel);
                // Two thin lines of light along its edges, the upper one as steep as the band is.
                var slope = BandSlope * open;
                var turn = -(float)(Math.Atan2(slope, layout.Width) * 180 / Math.PI);
                // The upper one runs behind her head.
                HitShow.Put(ref over[BorderAt], ImpactPicture.Square, middle, center - half + (slope / 2), layout.Width * 1.02f, 6, turn, .9f * Part(open * 4), "gold");
                HitShow.Put(ref over[FrameAt], ImpactPicture.Square, middle, center + half, layout.Width, 6, 0, .9f * Part(open * 4), "gold");
            }
            if (!hasFigure) return;
            var comes = at.IsStill ? 1 : Settle(at.Ms / at.Entry);
            var within = new LightBox(0, 0, layout.Width, at.Leaves > 0 ? center + half : bottom);
            var there = 1 - Part(at.Leaves / .5f);
            var x = (layout.Width * .5f) - (.02f * layout.Width * at.Stays);
            var size = ArtsSize * (1 + (.02f * at.Stays));
            var from = new Spot(x + (ComesFrom * (1 - comes)) - (500 * out_), foot - ArtsTop + (painting.FaceY * ArtsSize), size, painting);
            // Her own colors drawn out behind her: red, green and blue shadows look like an error on a painting.
            var fast = (1 - comes) + (at.Leaves > 0 ? .5f : 0);
            Painting(over, from, painting, at.Stays, White, there, within);
            for (var i = 0; i < Trail && fast > .03f && painting.Figure is { } figure; i++)
                Copy(over, i, from.Aside((Trail - i) * 60 * fast, 0), figure, White, .3f * there * (1 + i) / (Trail + 1), within);
            if (at.Leaves > 0) name.X += 1100 * out_;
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
            Streaks(over, layout, at, 40, foot - 40, at.Ms < at.Entry ? .9f : .55f, 2.6f, at.Ms < 0 ? 1 : 1 - at.Leaves, false);
            if (at.Ms < 0) return;
            if (within.Right <= 0) return;
            if (panel != null) HitShow.Put(ref over[PanelAt], ImpactPicture.Square, within.Right / 2, foot / 2, within.Right, foot, 0, 1, panel);
            // Darker behind her, so that she and her aura stand out.
            if (panel != null) HitShow.Put(ref over[BorderAt], ImpactPicture.Square, within.Right / 2, foot / 2, within.Right, foot, 0, .4f, Dark);
            if (edge > 0 && edge < 1) HitShow.Put(ref over[FrameAt], ImpactPicture.Glow, within.Right, foot / 2, 170, foot * 1.5f, 0, .95f, tint);
            if (!hasFigure) return;
            // It comes far too large and in one color, and snaps to its place. Then it goes on growing: nothing in it stands.
            var comes = at.IsStill ? 1 : Settle(at.Ms / at.Colored);
            var near = 1 + (.6f * (1 - comes)) + (.06f * at.Stays) + (.25f * Ease(at.Leaves));
            var spot = Whole(painting, 0, wide, foot).Nearer(near);
            Painting(over, spot, painting, at.Stays, at.IsStill ? White : Burning(comes), 1, within);
            if (!(painting.Figure is { } figure)) return;
            // The aura: her own shape in the color of her element, again and again a little larger.
            Aura(over, spot, figure, Orange, 1200, .12f, .5f * comes, within, at.Ms);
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

        private static void SuperArts(Piece[] over, ref WordPlace name, in Moment at, Showcase painting, string? panel, bool hasFigure, float share, FieldLayout layout)
        {
            float middle = layout.Width / 2, foot = layout.FieldHeight;
            // A pane of its own between two burning lines. It opens from the middle and bursts at the end.
            var open = at.Ms < 0 ? 0 : at.IsOpen ? 1 : Settle(at.Ms / 80);
            var half = (middle - SuperEdge) * Mix(.6f, 1, open);
            var gone = 1 - Part((at.Leaves - .62f) / .38f);
            var isWide = at.IsStill || at.Ms >= at.Colored;
            if (at.Ms < 0) return;
            var within = new LightBox(middle - half, 0, middle + half, foot);
            if (panel != null) HitShow.Put(ref over[PanelAt], ImpactPicture.Square, middle, foot / 2, half * 2, foot, 0, 1, panel);
            // When she stands there whole, all else is night, and only she and the frame burn.
            if (panel != null) HitShow.Put(ref over[BorderAt], ImpactPicture.Square, middle, foot / 2, half * 2, foot, 0, isWide ? .72f : .85f, Dark);
            // A fire behind her breast lights the night, as wide as the pane.
            if (panel != null && isWide) HitShow.Put(ref over[BorderAt + 1], ImpactPicture.Glow, middle, foot * .5f, half * 2, foot * 1.1f, 0, .6f * gone, "gold");
            if (isWide) Streaks(over, layout, at, middle - half + 30, middle + half - 30, .85f, .8f, gone, true);
            // It flickers less than what counts as a change of light: twice a second for so long would be too many.
            var burns = .92f + (.03f * (float)Math.Sin(at.Ms * .013f));
            for (var i = 0; i < 2 && panel != null; i++)
            {
                HitShow.Put(ref over[FrameAt + i], ImpactPicture.Glow, middle + (((i * 2) - 1) * half), foot / 2, 80 + (60 * at.Leaves), foot * 1.5f, 0, burns * gone, "gold");
                HitShow.Put(ref over[FrameAt + 2 + i], ImpactPicture.Square, middle, i == 0 ? 5 : foot - 5, half * 2, 10, 0, burns * gone, "gold");
            }
            // The bar of the name stays inside the frame.
            over[BandAt].Width = half * 2;
            for (var i = 0; i < 2; i++) over[LineAt + i].Width = Math.Min(over[LineAt + i].Width, half * 2);
            over[PanelAt].Alpha *= gone;
            over[BorderAt].Alpha *= gone;
            name.Scale *= 1 + (.4f * Ease(at.Leaves));
            if (!hasFigure) return;
            var whole = Whole(painting, middle - half, middle + half, foot);
            var seen = at.Colored * .26f; // who it is, at once: the whole painting stands still
            if (isWide)
            {
                var since = at.IsStill ? 1 : Part((at.Ms - at.Colored) / 100);
                var near = (1 + (.07f * at.Stays)) * (1 + (.35f * (1 - Settle(since)))) * (1 + (.4f * Ease(at.Leaves)));
                var spot = whole.Nearer(near);
                Painting(over, spot, painting, at.Stays, Between(Warm, White, since), gone, within);
                if (painting.Figure is { } figure) Aura(over, spot, figure, Orange, 1800, .16f, .5f * gone, within, at.Ms);
                return;
            }
            // A short one has no time for it, and the eyes would have to bear it all within a second.
            if (at.Ms < seen || share < 1)
            {
                Painting(over, whole.Nearer(1.1f - (.05f * at.Ms / at.Colored)), painting, 0, Deep, 1, within);
                return;
            }
            // All of this is so dark and even that no place of it changes its light enough to count: so there is room for the jump that follows.
            // Close: the look runs along her weapon up to the face, all in one color.
            var goes = Smooth((at.Ms - seen) / (at.Colored - seen) * 1.15f);
            Painting(over, Close(goes), painting, 0, Deep, 1, within);
            // As far as it moves in a picture, it is drawn out along its way: no flicker.
            for (var i = 0; i < Trail && painting.Figure is { } drawn; i++)
            {
                var before = Smooth(((at.Ms - seen) / (at.Colored - seen) * 1.15f) - ((Trail - i) * .035f));
                Copy(over, i, Close(before), drawn, Deep, .5f, within);
            }

            Spot Close(float along)
            {
                // From the grip past the shoulder to the face, as places of the painting.
                float x, y;
                if (along < .5f) (x, y) = (Mix(-.27f, -.16f, along * 2), Mix(.2f, .1f, along * 2));
                else (x, y) = (Mix(-.16f, 0, (along * 2) - 1), Mix(.1f, .02f, (along * 2) - 1));
                var size = whole.Size * Mix(2.3f, 2.1f, along);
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
                HitShow.Put(ref over[FrameAt], ImpactPicture.Square, wide / 2, Math.Max(3, bottom - 3), wide, 6, 0, .9f * Part(open * 4), level == ActionSlot.Arts ? tint : "gold");
            }
            var size = foot * (level == ActionSlot.Arts ? 2.3f : level == ActionSlot.TrueArts ? 2.7f : 3.1f);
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
            var size = Over * Math.Max(right - left, foot);
            var x = Between((left + right) / 2, right - ((1 - painting.FaceX) * size), left + (painting.FaceX * size));
            var y = Between(foot * .27f, foot - ((1 - painting.FaceY) * size), painting.FaceY * size);
            return new Spot(x, y, size, painting);

            static float Between(float wanted, float least, float most) => Math.Min(most, Math.Max(least, wanted));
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

        /// <summary>Lines that rush by toward the enemy, or rise like sparks over a fire.</summary>
        private static void Streaks(Piece[] over, FieldLayout layout, in Moment at, float from, float to, float alpha, float speed, float solid, bool isRising)
        {
            for (var i = 0; i < StreakCount; i++)
            {
                float share = Fraction(i * .618f), run = Fraction((i * .37f) + ((at.Ms + 1000) / 1000 * speed * (.7f + (.6f * share)))), longer = 260 + (420 * Fraction(i * .29f)), at_ = Mix(from, to, share);
                if (isRising) HitShow.Put(ref over[StreakAt + i], ImpactPicture.Spark, at_, layout.FieldHeight + 200 - (run * (layout.FieldHeight + 400)), 90 + (longer * .2f), 7 + (8 * share), 90, alpha * solid, "gold");
                else HitShow.Put(ref over[StreakAt + i], ImpactPicture.Spark, layout.Width + longer - (run * (layout.Width + (2 * longer))), at_, longer, 8 + (10 * share), 180, alpha * solid, at.Ms < at.Entry ? Bright : "gold");
            }
        }

        /// <summary>Red, then orange, then the colors of the painting.</summary>
        private static int Burning(float share) => share < .5f ? Between(Red, Orange, share * 2) : Between(Orange, White, (share * 2) - 1);

        private static int Between(int from, int to, float share)
        {
            var all = 0;
            for (var i = 16; i >= 0; i -= 8) all |= (int)Mix((from >> i) & 255, (to >> i) & 255, Part(share)) << i;
            return all;
        }

        private static float Ease(float share) => Part(share) * Part(share);

        private static float Smooth(float share)
        {
            share = Part(share);
            return share * share * (3 - (2 * share));
        }
    }
}
