using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using NUnit.Framework;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>Effects never blind (ruling R87): whoever plays can make out the boss behind them at every moment.</summary>
    public sealed class LightLimitsTests
    {
        private const float Scale = .16f;

        /// <summary>
        /// The whole party strikes the boss with Arts of one element, as fast as a finger can. Measured on what the glass shows, pixel by pixel,
        /// and not on what the limits count: how much of the boss's outline still stands out against what is around it, and how much is nearly white.
        /// </summary>
        [TestCaseSource(typeof(Attacks), nameof(Attacks.Elements))]
        public void TheBossStandsOutAtTheWorstMoment(Element element)
        {
            var fight = Attacks.AgainstTheBoss(2, setup => Attacks.Endless(Attacks.All(setup, element)));
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(layout);
            Glass with = new Glass(fight, layout, Scale), without = new Glass(fight, layout, Scale);
            var boss = fight.Figures.First(f => f.IsGiant).Unit.Index;
            var tap = Attacks.Tapping(fight);
            var worst = (Contrast: 1f, At: 0f);
            var all = new List<float>();
            float white = 0, whiteFor = 0, longest = 0;
            for (var picture = 0; picture < 60 * 6; picture++)
            {
                tap();
                fight.Pass(Stage.Picture);
                show.Draw(Stage.Picture);
                while (show.TakeSound(out _)) { }
                // The light of the glass is painted pixel by pixel: every second picture, thirty in a second, is enough to meet each moment.
                if (picture < 30 || picture % 2 != 0 || effects.Under.Count + effects.Over.Count == 0) continue;
                with.Draw(show, effects);
                var share = WhiteOf(with);
                white = Math.Max(white, share);
                whiteFor = share > LightLimits.CoreShare / 3 ? whiteFor + (2 * Stage.Picture) : 0;
                longest = Math.Max(longest, whiteFor);
                without.Draw(show, effects, true);
                if (!(Outline(with, without, boss) is { } contrast)) continue;
                all.Add(contrast);
                if (contrast >= worst.Contrast) continue;
                worst = (contrast, picture * Stage.Picture);
                with.Save(Attacks.Picture(element + "-worst.ppm"), false);
                without.Save(Attacks.Picture(element + "-worst-without.ppm"), false);
            }
            all.Sort();
            var what = $"{element}: at the worst moment {worst.Contrast:0%} of the outline stands out ({worst.At:0.00} s), {all[all.Count / 20]:0%} in all but the worst twentieth, {all[all.Count / 2]:0%} in half of {all.Count} pictures; nearly white at most {white:0.0%} of the field, for {longest:0.00} s";
            TestContext.Out.WriteLine(what);
            Assert.Greater(all.Count, 40, what);
            // On 27 December 2026 the worst moments were 69% (earth, whose stones stand before him) to 89% (light), and 75% to 92% without the worst twentieth.
            Assert.Greater(worst.Contrast, .6f, what);
            Assert.Greater(all[all.Count / 20], .7f, what);
            Assert.Less(white, LightLimits.CoreShare, what);
            Assert.LessOrEqual(longest, LightLimits.CoreSeconds + (2 * Stage.Picture), "a core that is worth the name, a third of what it may have: " + what);
        }

        /// <summary>
        /// The shipped effects are weak enough by themselves. So here is a config that asks for everything at once: white over the whole field, and a
        /// star as large as the field for as long as it likes. The limits hold all the same.
        /// </summary>
        [Test]
        public void NoConfigCanBlind()
        {
            var fight = Attacks.AgainstTheBoss(2, setup => setup);
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var shipped = Fights.Config.Impact!;
            var wild = shipped with { Strikes = shipped.Strikes with { Break = shipped.Strikes.Break with { ScreenBp = 10_000, EdgeBp = 10_000, FlashSize = 1600, FlashMs = 600, ShakeSize = 0, FreezeMs = 0 } } };
            var show = new ImpactShow(fight, wild, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            show.Fit(layout);
            Glass with = new Glass(fight, layout, Scale), without = new Glass(fight, layout, Scale);
            var boss = fight.Figures.First(f => f.IsGiant).Unit.Index;
            var (worst, gray, white, whiteFor, longest, pictures, brightest) = (1f, 1f, 0f, 0f, 0f, 0, 0f);
            for (var picture = 0; picture < 60 * 5; picture++)
            {
                if (picture % 75 == 30) show.Strike(StrikeKind.Break, 0, boss, Element.Light);
                fight.Pass(Stage.Picture);
                show.Draw(Stage.Picture);
                while (show.TakeSound(out _)) { }
                if (!show.Field.Any(p => p.Alpha > 0 && p.Picture is ImpactPicture.Burst or ImpactPicture.Square or ImpactPicture.Edge)) continue;
                with.Draw(show, null);
                without.Draw(show, null, true);
                var share = WhiteOf(with);
                (white, whiteFor) = (Math.Max(white, share), share > .01f ? whiteFor + Stage.Picture : 0);
                longest = Math.Max(longest, whiteFor);
                brightest = Math.Max(brightest, show.Field.Where(p => p.Picture == ImpactPicture.Square && p.Tint != "night").Max(p => p.Alpha));
                if (!(Outline(with, without, boss, 10, true) is { } contrast) || !(Outline(with, without, boss, 5) is { } light)) continue;
                (worst, gray) = (Math.Min(worst, contrast), Math.Min(gray, light));
                pictures++;
            }
            var what = $"at the worst moment {worst:0%} of the outline stands out, {gray:0%} by lightness alone, in {pictures} pictures, nearly white at most {white:0.0%} of the field, for {longest:0.00} s, {brightest:0%} over the whole field";
            TestContext.Out.WriteLine(what);
            Assert.Greater(pictures, 60, what);
            Assert.Greater(brightest, .1f, "a light comes all the same: " + what);
            Assert.LessOrEqual(brightest, LightLimits.OverTheField + .001f, what);
            Assert.LessOrEqual(white, LightLimits.CoreShare, what);
            Assert.LessOrEqual(longest, LightLimits.CoreSeconds + Stage.Picture, what);
            // His red on the gray ground: by lightness alone an even veil of the 35% that R87 allows takes most of that step (the table is in the README).
            // So here his color counts too, as for the eye (ruling R91), and there is a floor for whoever sees none.
            Assert.Greater(worst, .6f, what);
            Assert.GreaterOrEqual(gray, .45f, what);
        }

        /// <summary>
        /// A star as large as the core may be, on the boss, that wants to burn for two seconds. After its moment it only glows, then it never lies
        /// over the whole boss, and it has an end. Measured on the glass: how much of what is behind it goes.
        /// </summary>
        [TestCase(300)]
        [TestCase(480)]
        [TestCase(700)]
        [TestCase(1000)]
        public void ACoreHasAnEnd(int size)
        {
            var fight = Attacks.AgainstTheBoss(2, setup => setup);
            var layout = new FieldLayout(1080, 1871, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var shipped = Fights.Config.Impact!;
            var wild = shipped with { Strikes = shipped.Strikes with { Break = shipped.Strikes.Break with { ScreenBp = 0, EdgeBp = 0, FlashSize = size, FlashMs = 2000, SparksMin = 0, SparksMax = 0, ShakeSize = 0, FreezeMs = 0 } } };
            var show = new ImpactShow(fight, wild, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off });
            show.Fit(layout);
            Glass with = new Glass(fight, layout, Scale), without = new Glass(fight, layout, Scale);
            var boss = fight.Figures.First(f => f.IsGiant).Unit.Index;
            for (var picture = 0; picture < 60; picture++) Next();
            fight.Clock.Set(Hold.Saving, true); // the fight stands still, so this star is the only one
            for (var picture = 0; picture < 60; picture++) Next();
            show.Strike(StrikeKind.Break, 0, boss, Element.Light);
            var (above, first, glows, covered) = (0f, 0f, 0f, 0f);
            for (var picture = 0; picture < 100; picture++)
            {
                Next();
                with.Draw(show, null);
                without.Draw(show, null, true);
                var covers = Enumerable.Range(0, with.Width * with.Height).Where(i => without.Who[i] == boss).Select(i => CoverAt(i % with.Width, i / with.Width)).OrderBy(c => c).ToArray();
                // Edges, sparks and splinters: the places of the limits are larger than a pixel. So not the very last one.
                var most = covers[covers.Length * 97 / 100];
                if (most > LightLimits.AroundTheCore + .06f) above += Stage.Picture;
                first = Math.Max(first, most);
                if (picture < 8) continue;
                glows = Math.Max(glows, most);
                covered = Math.Max(covered, covers.Count(c => c > LightLimits.AroundTheCore + .06f) / (float)covers.Length);
            }
            var what = $"{size}: at first {first:0%} covered, then {glows:0%}, on {covered:0%} of the boss; {above:0.00} s above {LightLimits.AroundTheCore:0%}";
            TestContext.Out.WriteLine(what);
            Assert.Greater(first, LightLimits.CoreGlows, "a moment is allowed: " + what);
            Assert.Less(glows, LightLimits.CoreGlows + .05f, what);
            Assert.Less(covered, .85f, what);
            Assert.LessOrEqual(above, LightLimits.CoreEnds + Stage.Picture, what);

            void Next()
            {
                fight.Pass(Stage.Picture);
                show.Draw(Stage.Picture);
                while (show.TakeSound(out _)) { }
            }

            // The star is white: how much of the way to white it is.
            float CoverAt(int x, int y) => (with.Gray(x, y) - without.Gray(x, y)) / (ImpactRows.LightOf("sign") - without.Gray(x, y));
        }

        /// <summary>Whether it is bright or not: what lies over the whole field hides no more than the limit says.</summary>
        [TestCase(0)]
        [TestCase(.3f)]
        [TestCase(1)]
        public void WhatHidesCountsLikeLight(float light)
        {
            var strength = new LightStrength();
            strength.Map.Lay(LightBox.Everywhere, light, .9f);
            Assert.AreEqual(.35f / .9f, strength.OverTheField(), .001f);
            Assert.AreEqual(.35f / .9f, strength.OnTheTargets(), .001f);
        }

        /// <summary>A core may be small enough for the field and still lie over a whole boss. After its moment a third of his box is free of it.</summary>
        [Test]
        public void ACoreNeverStaysOverAWholeBoss()
        {
            var strength = new LightStrength();
            var boss = LightBox.Around(500, 700, 240, 320);
            var core = LightBox.Around(500, 700, 300, 420);
            Assert.Less(300 * 420, LightLimits.CoreShare * 1080 * 1085);
            float Share()
            {
                strength.Map.Clear();
                strength.Map.Lay(core, 1, LightLimits.CoreGlows - .02f);
                return Math.Min(strength.OnTheTargets(), strength.OnABoss(boss));
            }
            for (var t = 0f; t < LightLimits.CoreSeconds - (2 * Stage.Picture); t += Stage.Picture)
            {
                Assert.AreEqual(1, Share(), "its moment");
                strength.Pass(Stage.Picture);
            }
            for (var i = 0; i < 3; i++) strength.Pass(Stage.Picture);
            Assert.LessOrEqual(Share() * (LightLimits.CoreGlows - .02f), LightLimits.AroundTheCore + .001f);
            // Half of him is free: then it may stay.
            core = LightBox.Around(620, 700, 240, 420);
            Assert.AreEqual(1, Share());
        }

        private static float WhiteOf(Glass glass) =>
            Enumerable.Range(0, glass.Width * glass.Height).Count(i => glass.Gray(i % glass.Width, i / glass.Width) >= LightLimits.NearlyWhite) / (float)(glass.Width * glass.Height);

        /// <summary>The shader has it as a plain number.</summary>
        [Test]
        public void TheShaderHidesAsMuchAsTheLimitSays() =>
            StringAssert.Contains("min(" + LightLimits.HidesAtMost.ToString(".00", System.Globalization.CultureInfo.InvariantCulture) + ", shape.r * here.cover)",
                System.IO.File.ReadAllText(System.IO.Path.Combine(Fights.Project, "client/Assets/Art/Effects/Resources/Effects.shader")));

        /// <summary>
        /// Of the places where the boss ends, and where one could see that without any effect: how many still differ from what is beside them, by
        /// enough for the eye. By lightness (CIE L*), or by lightness and color together (CIE Lab).
        /// </summary>
        private static float? Outline(Glass with, Glass without, int boss, float enough = 10, bool hasColor = false)
        {
            const float limit = 10;
            const int beside = 3;
            int all = 0, there = 0;
            for (var y = beside; y < with.Height - beside; y++)
                for (var x = beside; x < with.Width - beside; x++)
                {
                    if (without.Who[(y * with.Width) + x] != boss) continue;
                    foreach (var (right, down) in new[] { (1, 0), (-1, 0), (0, -1) })
                    {
                        // The step from him to nobody, and then a little away from it on both sides: his body, and not the thin dark line round it,
                        // which is nearly as dark as the ground also without any effect.
                        if (Who(x + right, y + down) != -1 || Who(x + (right * beside), y + (down * beside)) != -1 || Who(x - (right * beside), y - (down * beside)) != boss) continue;
                        if (Step(without, false) < limit) continue;
                        all++;
                        if (Step(with, hasColor) >= enough) there++;

                        double Step(Glass glass, bool isColor)
                        {
                            var (light, red, yellow) = Lab(glass, x - (right * beside), y - (down * beside));
                            var (light2, red2, yellow2) = Lab(glass, x + (right * beside), y + (down * beside));
                            return isColor ? Math.Sqrt(((light - light2) * (light - light2)) + ((red - red2) * (red - red2)) + ((yellow - yellow2) * (yellow - yellow2))) : Math.Abs(light - light2);
                        }
                    }
                }
            return all < 20 ? (float?)null : there / (float)all;

            int Who(int x, int y) => without.Who[(y * with.Width) + x];
        }

        /// <summary>Lightness, green to red, blue to yellow, from linear sRGB (IEC 61966-2-1, white D65).</summary>
        private static (double, double, double) Lab(Glass glass, int x, int y)
        {
            var at = ((y * glass.Width) + x) * 3;
            double red = Math.Min(1, glass.Light[at]), green = Math.Min(1, glass.Light[at + 1]), blue = Math.Min(1, glass.Light[at + 2]);
            double across = Bent(((.4124 * red) + (.3576 * green) + (.1805 * blue)) / .9505), up = Bent((.2126 * red) + (.7152 * green) + (.0722 * blue)), deep = Bent(((.0193 * red) + (.1192 * green) + (.9505 * blue)) / 1.089);
            return ((116 * up) - 16, 500 * (across - up), 200 * (up - deep));

            static double Bent(double value) => value > .008856 ? Math.Pow(value, 1 / 3.0) : (7.787 * value) + (16 / 116.0);
        }
    }
}
