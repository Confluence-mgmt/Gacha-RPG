using System;
using Game.BattleView;
using Game.Config;
using ActionSlot = Game.Sim.ActionSlot;
using static Game.Impact.ImpactRows;

namespace Game.Impact
{
    /// <summary>How a cut-in looks at each moment of it. What was measured, and what is ours: README.md.</summary>
    public static class CutInShow
    {
        public const int Pieces = FirstShard + HitShow.Shards, FirstShard = PlateAt + 1;

        // Between the panel and whoever stands before it: the light of the field and its standing lines.
        public const int PanelAt = 0, BorderAt = 1, BackAt = 3, BackCount = 9, StreakAt = BackAt + BackCount, StreakCount = 14;
        private const int FirstGhost = StreakAt + StreakCount, Ghosts = 3, FirstLayer = FirstGhost + Ghosts, Layers = 3;
        /// <summary>Of a painting: the light right round its shape.</summary>
        public const int RimAt = FirstLayer + Layers;
        // Of a painting (ShowcaseShow): what shines behind it, its layers, and the light round it.
        public const int EchoAt = RimAt + 1, PaintAt = EchoAt + Showcase.MostLayers, FrameAt = PaintAt + Showcase.MostLayers, FrameCount = 6;
        /// <summary>The blade of light on the line where the picture of a trueArts ends.</summary>
        public const int BladeAt = FrameAt + FrameCount;
        public const int WhiteAt = BladeAt + 1;
        /// <summary>In the band, behind the name.</summary>
        internal const int BandAt = WhiteAt + 1, ShineAt = BandAt + 1, LineAt = ShineAt + 1, PlateAt = LineAt + 2;
        // From the foot of the field, as the recording has them at 1085.
        public const float PanelTop = 789, PanelFoot = 302;
        internal const float BandMiddle = 227, BandHeight = 116;
        private const float ArtsMiddle = 631, ArtsHeight = 658, WideMiddle = 560, DiscMiddle = 538, DiscSize = 628;
        internal const float Solid = .9f;
        private const float LandsAt = .6f, Gives = .07f;
        internal const float Plate = 48;

        // How much of its picture the figure fills.
        private const float FigureWide = .5f;
        internal const string Dark = "night", Bright = "sign";

        private static readonly string[] GhostTints = { "element_fire", "element_earth", "element_water" };
        private static readonly ImpactPicture[] Figures = { ImpactPicture.FigureBack, ImpactPicture.FigureBody, ImpactPicture.FigureFront };
        // Each layer has its own way: what is nearer goes farther in the same time.
        private static readonly float[] Ways = { .6f, 1, 1.6f };

        /// <param name="ms">Since it began.</param>
        /// <param name="length">How long this one is, short or not.</param>
        /// <param name="panel">The color of the panel, as the guard allows it. Null: there is no room for one, and only the figure comes, if hasFigure.</param>
        /// <param name="hasFigure">There is room for the figure, with a panel or without.</param>
        /// <param name="hasBand">The guard has room for the dark band behind the name.</param>
        /// <param name="isFollowed">Another one follows at once, so it does not fade.</param>
        /// <param name="isLit">The guard has room for the white light in the middle.</param>
        /// <param name="isStill">The figure stands there at once, in its own colors. For one that follows others too fast.</param>
        /// <param name="isWhole">Else only the name, for an Arts of somebody else.</param>
        public static void Draw(Piece[] over, ref WordPlace name, ref WordPlace levelWord, float ms, float length, ActionSlot level, CutInSteps steps, string tint, string? panel, bool hasFigure, bool hasBand, bool isFollowed, bool isLit, bool isStill, bool isWhole, FieldLayout layout)
        {
            Clear(over, ref name, ref levelWord);
            if (ms >= length) return;
            float foot = layout.FieldHeight, middle = layout.Width / 2, stands = steps.StrikeMs + steps.EntryMs, leavesAt = length - steps.ExitMs;
            var leaves = isFollowed ? 0 : Part((ms - leavesAt) / Math.Max(1, steps.ExitMs));
            NameOf(over, ref name, ref levelWord, ms, steps, level, tint, SolidFor(leaves), hasBand, layout);
            if (!isWhole) return;

            var isWide = level != ActionSlot.Arts;
            var isSuper = level == ActionSlot.SuperArts;
            var comes = isStill ? 1 : Settle((ms - steps.StrikeMs) / steps.EntryMs);
            var stays = Part((ms - stands) / Math.Max(1, leavesAt - stands));
            float top = isWide ? 0 : foot - PanelTop, bottom = isWide ? foot : foot - PanelFoot;
            var width = isSuper ? Mix(720, 980, comes) + (60 * stays) + (200 * leaves) : layout.Width;
            if (ms >= steps.StrikeMs && panel != null)
            {
                HitShow.Put(ref over[PanelAt], isWide ? ImpactPicture.Square : ImpactPicture.Panel, middle, (top + bottom) / 2, width, bottom - top, 0, Solid * (1 - leaves), panel);
                for (var i = 0; i < 2 && isSuper; i++)
                    HitShow.Put(ref over[BorderAt + i], ImpactPicture.Glow, middle + ((i * 2 - 1) * width / 2), foot / 2, 70, foot * 1.4f, 0, 1 - leaves, "gold");
            }
            for (var i = 0; i < StreakCount; i++)
            {
                // Lines that rush by toward the enemy, from the first moment on. Fewer while it stands.
                float share = Fraction(i * .618f), run = Fraction((i * .37f) + (ms / 1000 * (1.6f + share)));
                var isThere = ms < stands || ms > leavesAt || i % 2 == 0;
                if (!isThere) continue;
                var long_ = 320 + (420 * Fraction(i * .29f));
                // In the panel of an Arts they keep under its slope.
                var from = top + (isWide ? 40 : 130);
                HitShow.Put(ref over[StreakAt + i], ImpactPicture.Spark, layout.Width + long_ - (run * (layout.Width + (2 * long_))), Mix(from, bottom - 20, share), long_, 5 + (6 * share), 180,
                    (panel == null && ms >= steps.StrikeMs ? 0 : ms < steps.StrikeMs ? .5f : ms < stands ? .9f : .45f) * Part(ms / 30) * (1 - leaves), tint);
            }
            if (ms >= steps.StrikeMs && hasFigure) Figure(over, ms, comes, stays, leaves, steps, isWide, isSuper, isStill, tint, layout);

            var lit = (ms - steps.FlashAtMs) / Math.Max(1, steps.FlashMs);
            if (!isLit || !(lit >= 0 && lit < 1)) return;
            if (steps.FlashAtMs == 0) HitShow.Put(ref over[WhiteAt], ImpactPicture.Square, middle, foot / 2, layout.Width, foot, 0, .95f, Bright);
            else
            {
                var size = DiscSize * (1 + (3 * lit * lit));
                HitShow.Put(ref over[WhiteAt], ImpactPicture.Disc, middle, foot - DiscMiddle, size, size, 0, .95f * (1 - Part((lit * 2) - 1)) * (1 - leaves), Bright);
            }
        }

        /// <summary>The same cut-in with less that covers the field: first without its light, then without its panel too, and then without its figure and its band.</summary>
        public static void Bare(Piece[] over, int step)
        {
            over[WhiteAt].Alpha = 0;
            if (step == 0) return;
            over[PanelAt].Alpha = over[BorderAt].Alpha = over[BorderAt + 1].Alpha = 0;
            for (var i = 0; i < FrameCount; i++) over[FrameAt + i].Alpha = 0;
            for (var i = 0; i < BackCount; i++) over[BackAt + i].Alpha = 0;
            if (step == 1) return;
            for (var i = FirstGhost; i < FrameAt; i++) over[i].Alpha = 0;
            over[BandAt].Alpha = over[ShineAt].Alpha = over[PlateAt].Alpha = 0;
        }

        /// <summary>Without the bar of the name and its lines.</summary>
        internal static void NoName(Piece[] over)
        {
            for (var i = BandAt; i <= PlateAt; i++) over[i].Alpha = 0;
        }

        /// <summary>No white over the whole field here either (see LightLimits).</summary>
        public static void StayWeak(Piece[] over, FieldLayout layout)
        {
            ref var white = ref over[WhiteAt];
            if (white.Width * white.Height > LightLimits.CoreShare * layout.Width * layout.FieldHeight) white.Alpha = Math.Min(white.Alpha, LightLimits.OverTheField);
        }

        public static void Clear(Piece[] over, ref WordPlace name, ref WordPlace levelWord)
        {
            for (var i = 0; i < FirstShard; i++) over[i].Alpha = 0;
            name.Alpha = levelWord.Alpha = 0;
        }

        /// <summary>How many of its pictures cover the field.</summary>
        public static int Covering(Piece[] over) => (over[PanelAt].Alpha > 0 ? 1 : 0) + (over[WhiteAt].Alpha > 0 ? 1 : 0);

        /// <summary>The panel is there: it lies over a large part of the field.</summary>
        public static bool HasPanel(Piece[] over) => over[PanelAt].Alpha > 0;
        /// <summary>That of an Arts opens and closes like an eye, and keeps its strength all the while: a slit covers nobody. The others are as high as the field.</summary>
        public static bool IsPanelOpen(Piece[] over, ActionSlot level) => level != ActionSlot.Arts || over[PanelAt].Height > (PanelTop - PanelFoot) * .95f;
        public static bool HasBand(Piece[] over) => over[BandAt].Alpha > 0;
        public static bool HasFigure(Piece[] over) => over[FirstLayer + 1].Alpha > 0 || over[PaintAt].Alpha > 0;

        /// <summary>Whether this place of the list is for a layer of a painting, and only for one.</summary>
        internal static bool IsPainting(int piece) => piece >= RimAt && piece < FrameAt;

        /// <summary>Where the band of the name is.</summary>
        public static LightBox BandOf(FieldLayout layout) => LightBox.Around(layout.Width / 2, layout.FieldHeight - BandMiddle, layout.Width, BandHeight);

        /// <summary>Where the figure is, without what is clear around it.</summary>
        public static LightBox FigureOf(ActionSlot level, FieldLayout layout)
        {
            var isWide = level != ActionSlot.Arts;
            var tall = level == ActionSlot.SuperArts ? 900 : isWide ? 1000 : ArtsHeight;
            return LightBox.Around(layout.Width / 2, layout.FieldHeight - (isWide ? WideMiddle : ArtsMiddle), tall * FigureWide, tall);
        }

        /// <summary>It fades already, so to have it whole again would be new light.</summary>
        public static bool IsPanelLeaving(Piece[] over) => over[PanelAt].Alpha < Solid;

        /// <summary>The white light in its middle covers nearly everything and gets weaker.</summary>
        public static bool IsLightLeaving(Piece[] over) => over[WhiteAt].Alpha > 0 && over[WhiteAt].Alpha < Solid;

        private static void Figure(Piece[] over, float ms, float comes, float stays, float leaves, CutInSteps steps, bool isWide, bool isSuper, bool isStill, string tint, FieldLayout layout)
        {
            var colored = isStill ? 1 : Part((ms - steps.StrikeMs) / Math.Max(1, steps.ColorMs - steps.StrikeMs));
            var tall = isSuper ? 900 : isWide ? 1000 : ArtsHeight;
            var y = layout.FieldHeight - (isWide ? WideMiddle : ArtsMiddle);
            var scale = Mix(steps.ComesAtBp / 10_000f, 1, comes) * (1 + (steps.GrowsBp / 10_000f * stays)) * (isSuper ? 1 + (.3f * leaves) : 1);
            // From the side of the party, on the right, and away to the enemy.
            var far = isSuper ? 200 : isWide ? 300 : 620;
            for (var i = 0; i < Layers; i++)
            {
                var x = (layout.Width / 2) + (far * Ways[i] * (1 - comes)) - (24 * Ways[i] * stays) - (isSuper ? 0 : 560 * Ways[i] * leaves * leaves);
                var size = tall * scale * (1 + (.012f * i * stays));
                HitShow.Put(ref over[FirstLayer + i], Figures[i], x, y, size, size, 0, (.35f + (.65f * colored)) * (1 - leaves), i == 1 ? Bright : i == 0 ? tint : "lost");
            }
            var apart = Math.Max(1 - colored, isSuper ? 0 : leaves);
            if (apart <= 0) return;
            for (var i = 0; i < Ghosts; i++)
            {
                ref var ghost = ref over[FirstGhost + i];
                ref var body = ref over[FirstLayer + 1];
                HitShow.Put(ref ghost, ImpactPicture.FigureBody, body.X + ((i + 1) * 60 * apart), body.Y, body.Width, body.Height, 0, .6f * apart * (1 - leaves), GhostTints[i]);
                ghost.IsGhost = true;
            }
        }

        /// <summary>
        /// The name falls into its bar: large at first, then a little too small, for it lands with weight, and in its place when nameMs is over. In that moment the two lines of the bar
        /// are thick. The bar is one solid piece over the whole glass in the color of the attack, with a darker strip for the small word, and nothing of the fight shows through it.
        /// </summary>
        internal static void NameOf(Piece[] over, ref WordPlace name, ref WordPlace levelWord, float ms, CutInSteps steps, ActionSlot level, string tint, float solid, bool hasBand, FieldLayout layout)
        {
            var y = layout.FieldHeight - BandMiddle;
            var middle = layout.Width / 2;
            var comes = Settle((ms - steps.StrikeMs) / Math.Max(1, steps.NameMs - steps.StrikeMs));
            var alpha = Part((ms - (steps.StrikeMs / 2f)) / 30) * solid;
            if (alpha <= 0) return;
            var bar = ShowcaseShow.BarOf(tint, level);
            var lands = (ms - steps.StrikeMs) / Math.Max(1, steps.NameMs - steps.StrikeMs);
            var blow = (float)Math.Sin(Part((lands - LandsAt) / (1 - LandsAt)) * Math.PI);
            var strip = y - (BandHeight / 2) - (Plate / 2);
            if (hasBand)
            {
                HitShow.Put(ref over[BandAt], ImpactPicture.Bar, middle, y, layout.Width, BandHeight, 0, alpha, tint);
                HitShow.Put(ref over[PlateAt], ImpactPicture.Bar, middle, strip, layout.Width, Plate, 0, alpha, tint);
                HitShow.Put(ref over[ShineAt], ImpactPicture.Glow, middle, y, layout.Width * .9f * comes, BandHeight, 0, .3f * alpha, tint);
                (over[BandAt].Shade, over[PlateAt].Shade) = (bar.Band, bar.Strip);
            }
            for (var i = 0; i < 2; i++)
            {
                HitShow.Put(ref over[LineAt + i], ImpactPicture.Bar, middle, i == 0 ? strip - (Plate / 2) : y + (BandHeight / 2), layout.Width, 5 + (7 * blow), 0, alpha, tint);
                over[LineAt + i].Shade = bar.Line;
            }
            // So large that it weighs, and the longest one still begins on the glass.
            const float large = .42f;
            // Each step says its name louder than the last.
            var rests = level == ActionSlot.Arts ? 1.12f : level == ActionSlot.TrueArts ? 1.28f : 1.45f;
            // It gets faster until it lands, and the bar gives way under it.
            var falls = Part(lands / LandsAt);
            (name.X, name.Y, name.Scale, name.Alpha) = (middle, y, rests * (1 + (large * (1 - (falls * falls))) - (Gives * blow)), alpha);
            (levelWord.X, levelWord.Y, levelWord.Scale, levelWord.Alpha) = (middle, strip + 1, level == ActionSlot.Arts ? 1 : level == ActionSlot.TrueArts ? 1.2f : 1.4f, alpha * Part((comes - .8f) / .2f));
        }

        /// <summary>The bar and its words stay whole until the picture over them has gone, and then go quickly: a name that is half there over figures and sparks nobody reads.</summary>
        internal static float SolidFor(float leaves) => 1 - Part((leaves - .75f) / .25f);

        internal static float Fraction(float value) => value - (float)Math.Floor(value);
    }
}
