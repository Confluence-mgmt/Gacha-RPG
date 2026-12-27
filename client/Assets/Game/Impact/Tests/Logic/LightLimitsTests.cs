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
                if (picture < 30 || effects.Under.Count + effects.Over.Count == 0) continue;
                with.Draw(show, effects);
                var share = Enumerable.Range(0, with.Width * with.Height).Count(i => with.Gray(i % with.Width, i / with.Width) >= LightLimits.NearlyWhite) / (float)(with.Width * with.Height);
                white = Math.Max(white, share);
                whiteFor = share > LightLimits.CoreShare / 3 ? whiteFor + Stage.Picture : 0;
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
            Assert.Greater(all.Count, 60, what);
            // What was seen on 27 December 2026 was 42% (dark, a hole in the middle of him for a moment) to 85% (earth). In all of these pictures he can be made out.
            Assert.Greater(worst.Contrast, .35f, what);
            Assert.Greater(all[all.Count / 20], .5f, what);
            Assert.Less(white, LightLimits.CoreShare, what);
            Assert.LessOrEqual(longest, LightLimits.CoreSeconds + (2 * Stage.Picture), "a core that is worth the name, a third of what it may have: " + what);
        }

        /// <summary>
        /// Of the places where the boss ends, and where one could see that without any effect: how many still are lighter or darker than what is
        /// beside them, by enough for the eye (CIE L*).
        /// </summary>
        private static float? Outline(Glass with, Glass without, int boss)
        {
            const float limit = 5;
            const int beside = 3;
            int all = 0, there = 0;
            for (var y = beside; y < with.Height - beside; y++)
                for (var x = beside; x < with.Width - beside; x++)
                {
                    if (without.Who[(y * with.Width) + x] != boss) continue;
                    foreach (var (right, down) in new[] { (1, 0), (-1, 0), (0, -1) })
                    {
                        // The step from him to nobody, and then a little away from it on both sides.
                        if (Who(x + right, y + down) != -1 || Who(x + (right * beside), y + (down * beside)) != -1 || Who(x - (right * 1), y - (down * 1)) != boss) continue;
                        if (Math.Abs(Step(without)) < limit) continue;
                        all++;
                        if (Math.Abs(Step(with)) >= limit) there++;

                        float Step(Glass glass) => Look(glass.Gray(x, y)) - Look(glass.Gray(x + (right * beside), y + (down * beside)));
                    }
                }
            return all < 20 ? (float?)null : there / (float)all;

            int Who(int x, int y) => without.Who[(y * with.Width) + x];
            float Look(float light) => light <= .008856f ? 903.3f * light : (116 * (float)Math.Pow(light, 1 / 3.0)) - 16;
        }
    }
}
