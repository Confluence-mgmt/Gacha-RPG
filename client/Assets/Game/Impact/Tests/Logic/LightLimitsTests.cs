using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Effects;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Desk = Game.BattleOverlay.Tests.Desk;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>Effects never blind (ruling R87): whoever plays can make out the boss behind them at every moment.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class LightLimitsTests
    {
        private const float Scale = .16f;

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// The whole party strikes the boss with Arts of one element, as fast as a finger can. Measured on what the glass shows, pixel by pixel,
        /// and not on what the limits count: how much of the boss's outline still stands out against what is around it, and how much is nearly white.
        /// </summary>
        [Test]
        public void TheBossStandsOutAtTheWorstMoment([ValueSource(typeof(Attacks), nameof(Attacks.Elements))] Element element, [Values(2, 3)] int seed)
        {
            var fight = Attacks.AgainstTheBoss((ulong)seed, setup => Attacks.Endless(Attacks.All(setup, element)));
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
                with.Save(Attacks.Picture($"{element}-{seed}-worst.ppm"), false);
                without.Save(Attacks.Picture($"{element}-{seed}-worst-without.ppm"), false);
            }
            all.Sort();
            var what = $"{element}, seed {seed}: at the worst moment {worst.Contrast:0%} of the outline stands out ({worst.At:0.00} s), {all[all.Count / 20]:0%} in all but the worst twentieth, {all[all.Count / 2]:0%} in half of {all.Count} pictures; nearly white at most {white:0.0%} of the field, for {longest:0.00} s";
            TestContext.Out.WriteLine(what);
            Assert.Greater(all.Count, 40, what);
            // On 27 December 2026 the worst moments were 69% (earth, whose stones stand before him) to 89% (light), and 75% to 92% without the worst twentieth.
            Assert.Greater(worst.Contrast, .6f, what);
            Assert.Greater(all[all.Count / 20], .7f, what);
            Assert.Less(white, LightLimits.CoreShare, what);
            Assert.LessOrEqual(longest, LightLimits.CoreSeconds + (2 * Stage.Picture), "a core that is worth the name, a third of what it may have: " + what);
        }
#endif

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// Every score sheet there is, on three phones, alone and in the crowd, with its zoom, its dark, its flood and the dark enemy: by ruling R91 at least 60% of his outline stands out by lightness and
        /// color, and 45% by lightness alone. On a light ground his dark shape is for a moment just as light as the ground: there the rim is what shows him, a line brighter by 10 L* than both sides,
        /// and only for the lightness it counts. How much stands out without it is written beside it. Compared with the plain field without any of it, so what vanishes in the dark counts as gone.
        /// </summary>
        [Test]
        public void InEverySheetTheBossStandsOut([ValueSource(nameof(Sheets))] (Game.Motion.MotionAction Action, int Phone, bool IsCrowded) one) => StandsOut(one);
#endif

        /// <summary>One of these in Unity too, with the numbers that dotnet has for it: who takes the test above from Unity must know that both see the same.</summary>
        [Test]
        public void TheBossStandsOutAlikeEverywhere()
        {
            var (worst, gray, pictures) = StandsOut((Game.Motion.MotionAction.Arts, 0, false));
            TestContext.Out.WriteLine($"{worst:0.0000} {gray:0.0000} {pictures}");
            Assert.AreEqual(162, pictures);
            Assert.AreEqual(.755f, worst, .02);
            Assert.AreEqual(.947f, gray, .02); // .971 until T-264: the place shows through the dark behind him. No limit, only what both must see; the limit is .45
        }

        private static (float Worst, float Gray, int Pictures) StandsOut((Game.Motion.MotionAction Action, int Phone, bool IsCrowded) one)
        {
            var tap = SheetStage.Abilities.First(a => a.Action == one.Action).Tap;
            var stage = new SheetStage(one.IsCrowded ? "u01 u02 u04 u05" : "u01", one.Phone, isAwake: one.IsCrowded);
            Glass with = new Glass(stage.Fight, stage.Layout, Scale), without = new Glass(stage.Fight, stage.Layout, Scale);
            var boss = stage.Enemy.Unit.Index;
            stage.Rest(one.IsCrowded ? 2 : .5f);
            var strict = 1f;
            var (worst, gray, at, grayAt, white, whiteFor, longest, pictures) = (1f, 1f, 0.0, 0.0, 0f, 0f, 0f, 0);
            for (var i = 1; i < 4 && one.IsCrowded; i++) stage.Tap(i, i % 2 == 0 ? Game.Sim.InputAction.TrueArts : Game.Sim.InputAction.Arts);
            stage.Perform(0, tap, one.Action, play =>
            {
                if (one.IsCrowded && pictures % 80 == 40) for (var i = 1; i < 4; i++) stage.Tap(i, i % 2 == 0 ? Game.Sim.InputAction.TrueArts : Game.Sim.InputAction.Arts);
                pictures++;
                with.Draw(stage.Show, stage.Effects);
                without.Draw(stage.Show, null, true, isBare: true);
                var share = WhiteOf(with);
                (white, whiteFor) = (Math.Max(white, share), share > LightLimits.CoreShare / 3 ? whiteFor + Stage.Picture : 0);
                longest = Math.Max(longest, whiteFor);
                if (!(Outline(with, without, boss, 10, true) is { } contrast) || !(Outline(with, without, boss, 5, hasRim: true) is { } light)) return;
                strict = Math.Min(strict, Outline(with, without, boss, 5) ?? 1);
                if (contrast < worst) (worst, at) = (contrast, play.Seconds);
                if (light < gray) (gray, grayAt) = (light, play.Seconds);
            });
            var what = $"{one}: at the worst moment {worst:0%} of the outline stands out (second {at:0.00}), {gray:0%} by lightness alone (second {grayAt:0.00}, {strict:0%} without the rim), in {pictures} pictures, nearly white at most {white:0.0%} of the field, for {longest:0.00} s";
            TestContext.Out.WriteLine(what);
            Assert.Greater(pictures, 40, what);
            Assert.Greater(worst, .6f, what);
            Assert.GreaterOrEqual(gray, .45f, what);
            if (one.Action != Game.Motion.MotionAction.Skill) Assert.GreaterOrEqual(strict, .45f, "where the field is dark he needs no rim for it: " + what);
            Assert.LessOrEqual(white, LightLimits.CoreShare, what);
            Assert.LessOrEqual(longest, LightLimits.CoreSeconds + (2 * Stage.Picture), what);
            return (worst, gray, pictures);
        }

        private static IEnumerable<(Game.Motion.MotionAction, int, bool)> Sheets() =>
            SheetStage.Abilities.SelectMany(a => Enumerable.Range(0, 3).SelectMany(phone => new[] { true, false }.Select(isCrowded => (a.Action, phone, isCrowded))));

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
                brightest = Math.Max(brightest, show.Field[HitShow.ScreenAt].Alpha);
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
            Assert.LessOrEqual(above, .5f + Stage.Picture, "ruling R91: " + what);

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

        /// <summary>
        /// What the review of T-029 could break without a red test. Each with the glass as somebody has it who plays, and with the numbers of the
        /// rulings (R87, R91), not with the constants, so that a changed constant is seen too.
        /// </summary>
        [TestCase("the white of a cut-in")]
        [TestCase("the dark on the way")]
        [TestCase("the band on the way")]
        [TestCase("the dark behind an Arts")]
        [TestCase("the light on a target")]
        [TestCase("a show that stops")]
        [TestCase("a cut-in that leaves alone")]
        public void TheGapsOfT029(string gap)
        {
            switch (gap)
            {
                case "the white of a cut-in": TheWhiteOfACutInIsWeak(); break;
                case "the dark on the way": TheWayWaitsForTheGate(false); break;
                case "the band on the way": TheWayWaitsForTheGate(true); break;
                case "the dark behind an Arts": WhatIsRefusedStaysAsItWas(LightSheet.Dark); break;
                case "the light on a target": WhatIsRefusedStaysAsItWas(LightSheet.Target); break;
                case "a show that stops": AShowThatStopsLeavesNothing(); break;
                default: OnlyALoneCutInMayLeaveLate(); break;
            }
        }

        /// <summary>Over more than an eighth of the field no white hides more than 35% (R87), whichever cut-in brings it.</summary>
        private static void TheWhiteOfACutInIsWeak()
        {
            foreach (var level in new[] { ActionSlot.Arts, ActionSlot.SuperArts })
            {
                var stage = Stage.Quiet();
                var white = 0f;
                stage.Show.Call(0, level);
                for (var picture = 0; picture < 90; picture++)
                {
                    stage.Next();
                    foreach (var piece in stage.Show.Over.Where(p => p.Tint == "sign" && p.Picture is ImpactPicture.Square or ImpactPicture.Disc && p.Width * p.Height > .12f * stage.Layout.Width * stage.Layout.FieldHeight))
                        white = Math.Max(white, piece.Alpha);
                }
                Assert.That(white, Is.InRange(.3f, .35f), level + ": it comes, and it is weak");
            }
        }

        /// <summary>The gate says no: the dark on the way to the next battle, and the band of its line, stay as they are until there is room.</summary>
        private static void TheWayWaitsForTheGate(bool isBand)
        {
            var desk = new Desk(Fights.Start(1));
            var fight = desk.Fight;
            var way = desk.Group("Way");
            (bool, float) Now() => isBand ? (way.On, way.Alpha) : (true, fight.WayDark);
            desk.Until(() => fight.Moment.Kind == MomentKind.Between);
            Assert.AreEqual(0, fight.WayDark);
            Fill(fight, () => desk.Picture());
            var (waits, largest) = (0, 0f);
            for (var picture = 0; picture < 180 && fight.Moment.Kind == MomentKind.Between; picture++)
            {
                var (before, held) = (Now(), fight.Gate.Held);
                fight.Pass(Stage.Picture);
                var isRefused = fight.Gate.Held > held;
                held = fight.Gate.Held;
                desk.Overlay.Draw(Stage.Picture);
                if (isBand) isRefused = fight.Gate.Held > held;
                if (!isBand) largest = Math.Max(largest, fight.WayDark);
                else if (way.On) largest = Math.Max(largest, way.Alpha);
                if (!isRefused) continue;
                waits++;
                Assert.AreEqual(before, Now(), "refused in picture " + picture);
            }
            Assert.Greater(waits, 3, "the gate was full");
            Assert.Greater(largest, .9f, "and it comes when there is room");
        }

        /// <summary>What the gate refuses is on the glass as in the picture before: a dark does not come, and a light that may not go yet stays.</summary>
        private static void WhatIsRefusedStaysAsItWas(LightSheet sheet)
        {
            var stage = sheet == LightSheet.Dark ? Stage.Quiet() : WithAStar();
            if (sheet == LightSheet.Dark)
            {
                Fill(stage.Fight, stage.Next);
                Assert.AreEqual(0, stage.Dark, "it is still to come");
                stage.Show.Strike(StrikeKind.Arts, 0, stage.Enemy.Unit.Index, Element.Fire);
            }
            else
            {
                FillBehind(stage);
                Assert.Greater(Shown().Max(), .1f, "the star is there when the walls are gone");
            }
            var kept = 0;
            for (var picture = 0; picture < 60; picture++)
            {
                var before = Shown();
                var was = stage.Show.Kept[(int)sheet];
                stage.Next();
                if (stage.Show.Kept[(int)sheet] == was) continue;
                kept++;
                CollectionAssert.AreEqual(before, Shown(), "picture " + picture);
            }
            Assert.Greater(kept, 3, "the gate was full");

            float[] Shown() => stage.Show.Field.Where((p, i) => sheet == LightSheet.Dark ? i == 0 : p.Picture == ImpactPicture.Burst).Select(p => p.Alpha).ToArray();
        }

        /// <summary>The scene goes while the gate is full. Its light is gone from the glass, so the gate may not count it as there any more.</summary>
        private static void AShowThatStopsLeavesNothing()
        {
            var stage = WithAStar();
            FillBehind(stage);
            stage.Fight.Gate.Paint(LightSheet.Target);
            Assert.IsFalse(stage.Fight.Gate.Shows(), "the light may not go yet");
            stage.Show.Stop();
            stage.Fight.Gate.Paint(LightSheet.Target);
            Assert.IsTrue(stage.Fight.Gate.Shows(), "it is gone already");
        }

        /// <summary>The sixth change within a second is only for a cut-in that leaves for good and beside which nothing else shone.</summary>
        private static void OnlyALoneCutInMayLeaveLate()
        {
            foreach (var isAlone in new[] { true, false })
                foreach (var isLeaving in new[] { true, false })
                {
                    var gate = new LightGate();
                    if (!isAlone) Ask(LightSheet.Words, LightBox.Around(100, 100, 120, 120), 1, 1, false);
                    // White, nothing, white, and then twice less of it: five changes, and each may still come.
                    foreach (var (light, alpha) in new[] { (1, 1), (1, 0), (1, 1), (.3f, 1), (.6f, .5f) }) Assert.IsTrue(Ask(LightSheet.CutIn, LightBox.Everywhere, light, alpha, false));
                    Assert.AreEqual(isAlone && isLeaving, Ask(LightSheet.CutIn, LightBox.Everywhere, 0, 0, isLeaving), $"alone {isAlone}, leaving {isLeaving}");

                    bool Ask(LightSheet sheet, LightBox box, float light, float alpha, bool leaves)
                    {
                        gate.Paint(sheet).Lay(box, light, alpha);
                        var shows = gate.Shows(leaves);
                        gate.Pass(Stage.Picture);
                        return shows;
                    }
                }
        }

        /// <summary>A large star on the boss that burns for a while, and nothing else.</summary>
        private static Stage WithAStar()
        {
            var shipped = Fights.Config.Impact!;
            var stage = Stage.Quiet(shipped with { Strikes = shipped.Strikes with { Break = shipped.Strikes.Break with { ScreenBp = 0, EdgeBp = 0, FlashSize = 1000, FlashMs = 250, SparksMin = 0, SparksMax = 0, ShakeSize = 0, FreezeMs = 0 } } });
            stage.Rest(.2f);
            stage.Show.Strike(StrikeKind.Break, 0, stage.Enemy.Unit.Index, Element.Light);
            stage.Next();
            Assert.Greater(stage.Show.Field.Where(p => p.Picture == ImpactPicture.Burst).Max(p => p.Alpha), .1f);
            return stage;
        }

        /// <summary>Somebody whom the guard does not know makes the whole field black and light again until the gate lets nothing dark come any more. It is light then.</summary>
        private static void Fill(Fight fight, Action next)
        {
            for (var i = 0; i < 12; i++)
            {
                fight.Gate.Paint(LightSheet.Words).Lay(LightBox.Everywhere, 0, i % 2 == 0 ? 1 : 0);
                if (!fight.Gate.Shows()) return;
                next();
            }
            Assert.Fail("the gate is never full");
        }

        /// <summary>
        /// The same until nothing may even go any more. Two walls stand one before the other, and each that is taken away is one more change: after the
        /// last one the show can be seen, and there it has to stay.
        /// </summary>
        private static void FillBehind(Stage stage)
        {
            var gate = stage.Fight.Gate;
            void Wall(LightSheet sheet, float light, float alpha) => gate.Paint(sheet).Lay(LightBox.Everywhere, light, alpha);
            Wall(LightSheet.WayBand, 0, 1);
            Wall(LightSheet.Words, 1, 1);
            Assert.IsTrue(gate.Shows());
            stage.Next();
            foreach (var (sheet, alpha) in new[] { (LightSheet.Words, 0), (LightSheet.Words, 1), (LightSheet.Words, 0), (LightSheet.WayBand, 0) })
            {
                Wall(sheet, 1, alpha);
                Assert.IsTrue(gate.Shows(), $"{sheet} {alpha}");
                stage.Next();
            }
        }

        private static float WhiteOf(Glass glass)
        {
            // Green has the largest share of it. Where even red and blue at their brightest would not do, there is nothing to work out.
            const float least = LightLimits.NearlyWhite - .2849f;
            var white = 0;
            for (var y = 0; y < glass.Height; y++)
                for (var x = 0; x < glass.Width; x++)
                    if (glass.Light[(((y * glass.Width) + x) * 3) + 1] * .7152f >= least && glass.Gray(x, y) >= LightLimits.NearlyWhite) white++;
            return white / (float)(glass.Width * glass.Height);
        }

        /// <summary>The shader has it as a plain number.</summary>
        [Test]
        public void TheShaderHidesAsMuchAsTheLimitSays() =>
            StringAssert.Contains("min(" + LightLimits.HidesAtMost.ToString(".00", System.Globalization.CultureInfo.InvariantCulture) + ", shape.r * here.cover)",
                System.IO.File.ReadAllText(System.IO.Path.Combine(Fights.Project, "client/Assets/Art/Effects/Resources/Effects.shader")));

        /// <summary>And painted fire, which may hide more (ruling R103).</summary>
        [Test]
        public void TheShaderHidesAsMuchPaintedFireAsTheLimitSays()
        {
            var shader = System.IO.File.ReadAllText(System.IO.Path.Combine(Fights.Project, "client/Assets/Art/Effects/Resources/Effects.shader"));
            var most = EffectSheet.PaintedHidesAtMost.ToString(".00", System.Globalization.CultureInfo.InvariantCulture);
            StringAssert.Contains("there = min(" + most + ", lerp(here.painted.w, here.painted.z, rim));", shader);
            // Thin fire shines a little more than it hides, and as much as the limit counts.
            var still = EffectSheet.StillShines.ToString(".0", System.Globalization.CultureInfo.InvariantCulture);
            StringAssert.Contains($"color.rgb * (there * (1{still} - {still} * there)), there) * soft;", shader);
        }

        /// <summary>
        /// Of the places where the boss ends, and where one could see that without any effect: how many still differ from what is beside them, by
        /// enough for the eye. By lightness (CIE L*), or by lightness and color together (CIE Lab).
        /// </summary>
        private static float? Outline(Glass with, Glass without, int boss, float enough = 10, bool hasColor = false, bool hasRim = false)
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
                        if (Step(with, hasColor) >= enough || (hasRim && HasLine())) there++;

                        bool HasLine()
                        {
                            double LightAt(int far) => Lab(with, x + (right * far), y + (down * far)).Item1;
                            var sides = Math.Max(LightAt(-beside), LightAt(beside));
                            return Math.Max(LightAt(0), Math.Max(LightAt(1), LightAt(2))) >= sides + 10;
                        }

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
        internal static (double, double, double) Lab(Glass glass, int x, int y)
        {
            var at = ((y * glass.Width) + x) * 3;
            double red = Math.Min(1, glass.Light[at]), green = Math.Min(1, glass.Light[at + 1]), blue = Math.Min(1, glass.Light[at + 2]);
            double across = Bent(((.4124 * red) + (.3576 * green) + (.1805 * blue)) / .9505), up = Bent((.2126 * red) + (.7152 * green) + (.0722 * blue)), deep = Bent(((.0193 * red) + (.1192 * green) + (.9505 * blue)) / 1.089);
            return ((116 * up) - 16, 500 * (across - up), 200 * (up - deep));

            static double Bent(double value) => value > .008856 ? Math.Pow(value, 1 / 3.0) : (7.787 * value) + (16 / 116.0);
        }
    }
}
