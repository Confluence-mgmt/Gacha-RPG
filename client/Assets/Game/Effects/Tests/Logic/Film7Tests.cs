using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Element = Game.Sim.Element;

namespace Game.Effects.Tests
{
    /// <summary>Kaeda's abilities against film 7, which the owner calls perfect (ruling R103). The film is not here, only what was measured from it: film7.json.</summary>
    [Parallelizable(PaintedStage.AtOnce)]
    public sealed class Film7Tests
    {
        private static readonly Lazy<JObject> Film = new Lazy<JObject>(() => JObject.Parse(File.ReadAllText(PaintedStage.InRepo("client/Assets/Game/Effects/Tests/Logic/film7.json"))));

        private static IEnumerable<TestCaseData> Abilities()
        {
            yield return new TestCaseData(null, MotionAction.Basic);
            yield return new TestCaseData(InputAction.Skill, MotionAction.Skill);
            yield return new TestCaseData(InputAction.Arts, MotionAction.Arts);
            yield return new TestCaseData(InputAction.TrueArts, MotionAction.TrueArts);
            yield return new TestCaseData(InputAction.SuperArts, MotionAction.SuperArts);
        }

        /// <summary>A basic attack moves nobody and no camera.</summary>
        private static IEnumerable<TestCaseData> OnTheGround() => Abilities().Skip(1);

        /// <summary>
        /// Ruling R107, point 3: where film 7 breaks the flash rule (R85) the app does not follow it, and a hit that falls below 90% from this cause alone is accepted when it is measured. These two:
        /// before them so many places have had their three flashes that the last gate lets no more begin, and the blow comes 3 and 8 pictures later. Then it is as strong as in the film. The numbers
        /// are what was measured, a hair less: it may not get worse.
        /// </summary>
        private static readonly Dictionary<(MotionAction, double), (float Cover, float Light)> Late = new Dictionary<(MotionAction, double), (float, float)>
        {
            [(MotionAction.Arts, 2.17)] = (.84f, .9f),
            [(MotionAction.TrueArts, 1.72)] = (.76f, .55f),
        };

        /// <summary>
        /// In the .1 s from each hit on at least 90% of what the film covers and of its light, and 85% of both over the whole ability. A hit is compared with the film as
        /// the last gate lets it through, for the film itself flashes more often than three times in a second: up to eleven turns in half a second in one place.
        /// </summary>
        [TestCaseSource(nameof(Abilities))]
        public void AsStrongAsTheFilm(InputAction? tap, MotionAction action)
        {
            float[] cover = Of(action, "cover"), light = Of(action, "light"), gateCover = Of(action, "gateCover"), gateLight = Of(action, "gateLight");
            var stage = Stage(tap);
            var eye = new PaintedEye(PaintedStage.Book);
            var seen = new List<(double At, float Cover, float Light)>();
            var (hits, hidden) = (Array.Empty<double>(), 0f);
            stage.Perform(tap, action, play =>
            {
                hits = play.Sheet.Hits;
                eye.Look(stage.Effects, stage.Layout, stage.Fight.Gate.View);
                seen.Add((play.Seconds, eye.Cover.Average(), eye.Light.Average(l => Math.Min(1, l))));
                var giant = stage.Fight.PlaceSeen(stage.Layout, stage.Enemy);
                hidden = Math.Max(hidden, eye.Hides(giant.X, giant.FeetY, PaintedStage.GiantOfTheFilm, stage.Layout));
            });
            var whole = Shares(seen, cover, light);
            var weak = new List<string>();
            foreach (var hit in hits)
            {
                var now = seen.Where(s => s.At >= hit - .005 && s.At <= hit + .105).ToList();
                var (covers, shines) = Shares(now, gateCover, gateLight);
                var (rawCovers, rawShines) = Shares(now, cover, light);
                var line = $"{action} at {hit:0.00}: {covers:0.00} of what the film covers and {shines:0.00} of its light; without the gate {rawCovers:0.00} and {rawShines:0.00}";
                TestContext.Out.WriteLine(line);
                var (leastCover, leastLight) = Late.TryGetValue((action, hit), out var late) ? late : (.9f, .9f);
                if (covers < leastCover || shines < leastLight) weak.Add(line);
            }
            TestContext.Out.WriteLine($"{action} on the whole: {whole.Cover:0.00} and {whole.Light:0.00}; {hidden:0.000} of the giant is hidden");
            Assert.LessOrEqual(hidden, .3f, "the giant can be made out (R91)");
            Assert.IsEmpty(weak);
            Assert.GreaterOrEqual(whole.Cover, .85f);
            Assert.GreaterOrEqual(whole.Light, .85f);
        }

        /// <summary>Nothing of the film breaks the limits of the fire, so nothing of it would be weakened. How often it flashes is asked by the gate alone.</summary>
        [TestCaseSource(nameof(Abilities))]
        public void TheFilmPasses(InputAction? tap, MotionAction action)
        {
            _ = tap;
            float most = Of(action, "light").Max(), half = Of(action, "halfLight").Max(), white = Of(action, "white").Max();
            TestContext.Out.WriteLine($"{action}: light over the field {most:0.00}, over a half {half:0.00}, {white} places nearly white");
            Assert.LessOrEqual(most, FireLimits.OverTheField);
            Assert.LessOrEqual(half, FireLimits.OverAHalf);
            Assert.LessOrEqual(white, FireLimits.WhiteShare * LightGate.Places);
        }

        /// <summary>
        /// The film (tools/motion): the middle of the giant is at .335 of the width (links.py, BOSS), its soles are on GY + 12 and hers on GY + 18 (play.py). So she stands on
        /// the ground before its feet and not in the air beside its hand, as in her own row of the field.
        /// </summary>
        [TestCaseSource(nameof(OnTheGround))]
        public void HerPlace(InputAction? tap, MotionAction action)
        {
            var stage = Stage(tap);
            var (looked, began) = (0, 0d);
            stage.Perform(tap, action, play =>
            {
                if (began == 0) began = play.Seconds;
                if (play.Seconds < began + .25 || play.Seconds > play.Sheet.Hits[play.Sheet.Hits.Length - 1]) return;
                var shot = stage.Bodies.Of(0)!.Value;
                var giant = stage.Fight.PlaceSeen(stage.Layout, stage.Enemy);
                looked++;
                Assert.AreEqual(giant.FeetY + 6, shot.Ground, 2, $"on the ground before its feet at {play.Seconds:0.00}");
                // The camera of the sheet moves beside this and goes nearer, as in the film.
                var plain = stage.Fight.Place(stage.Layout, stage.Enemy);
                var (x, _) = stage.Show.Frame.OnGlass(plain.X, plain.FeetY);
                Assert.AreEqual(.335f * stage.Layout.Width, x, 3, $"the giant is where the film has it at {play.Seconds:0.00}");
            });
            Assert.Greater(looked, 30);
        }

        /// <summary>The stand-in of the boss is about half as high as the giant of the film. So the fire has the shape of that one before it (ruling R105).</summary>
        private static PaintedStage Stage(InputAction? tap)
        {
            var stage = new PaintedStage(new[] { Element.Fire }, isRested: tap != null);
            stage.Painted.Giant = PaintedStage.GiantOfTheFilm;
            return stage;
        }

        private static float[] Of(MotionAction action, string what) => Film.Value[action.ToString()]![what]!.Select(v => (float)v).ToArray();

        private static (float Cover, float Light) Shares(IReadOnlyCollection<(double At, float Cover, float Light)> seen, float[] cover, float[] light)
        {
            float There(float[] film) => Math.Max(1e-4f, seen.Sum(s => film[Math.Min(film.Length - 1, (int)Math.Round(s.At * 60))]));
            return (seen.Sum(s => s.Cover) / There(cover), seen.Sum(s => s.Light) / There(light));
        }
    }
}
