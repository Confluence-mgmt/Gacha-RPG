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
        /// Ruling R107, point 3: where film 7 breaks the flash rule (R85) the app does not follow it, and what falls below 90% of a hit or 85% of the whole from this cause is accepted when it is
        /// measured. The blow comes closed and red, and gets as pale as in the film within the next .1 s. The numbers are what was measured, a hair less: it may not get worse. With the rule
        /// lifted for a trial the light was 1.44 (Arts, 2.17) and .89 (TrueArts, 1.72), and of the whole .92 (TrueArts) and .94 (SuperArts). The Skill came only to .88 and .73: its blow
        /// also stands at the limit of the light over a half of the field, and begins with the hit, not .05 s before it.
        /// </summary>
        private static readonly Dictionary<(MotionAction, double), float> Late = new Dictionary<(MotionAction, double), float>
        {
            [(MotionAction.Skill, 1.45)] = .56f,
            [(MotionAction.Arts, 2.17)] = .78f,
            [(MotionAction.TrueArts, 1.72)] = .8f,
        };

        private static readonly Dictionary<MotionAction, float> LessOfTheWhole = new Dictionary<MotionAction, float>
        {
            [MotionAction.Skill] = .57f,
            [MotionAction.TrueArts] = .78f,
            [MotionAction.SuperArts] = .81f,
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
                if (covers < .9f || shines < (Late.TryGetValue((action, hit), out var late) ? late : .9f)) weak.Add(line);
            }
            TestContext.Out.WriteLine($"{action} on the whole: {whole.Cover:0.00} and {whole.Light:0.00}; {hidden:0.000} of the giant is hidden");
            Assert.LessOrEqual(hidden, .3f, "the giant can be made out (R91)");
            Assert.IsEmpty(weak);
            Assert.GreaterOrEqual(whole.Cover, .85f);
            Assert.GreaterOrEqual(whole.Light, LessOfTheWhole.TryGetValue(action, out var least) ? least : .85f);
        }

        /// <summary>
        /// The body of a blow is closed as in the film, and no bundle of threads: of all that is covered in the .12 s from its hit on, so much lies in places where hardly anything shows through.
        /// The film hides more of the giant with the first pale body of a cut than R91 lets us, so .6 of its share is asked.
        /// </summary>
        [TestCaseSource(nameof(Abilities))]
        public void ItsBodyIsClosed(InputAction? tap, MotionAction action)
        {
            float[] cover = Of(action, "cover"), closed = Of(action, "closed");
            var stage = Stage(tap);
            var eye = new PaintedEye(PaintedStage.Book);
            var seen = new List<(double At, float Cover, float Closed)>();
            var hits = Array.Empty<double>();
            stage.Perform(tap, action, play =>
            {
                hits = play.Sheet.Hits;
                eye.Look(stage.Effects, stage.Layout, stage.Fight.Gate.View);
                seen.Add((play.Seconds, eye.Cover.Average(), eye.Cover.Average(c => c >= .7f ? c : 0)));
            });
            var open = new List<string>();
            foreach (var hit in hits)
            {
                var now = seen.Where(s => s.At >= hit - .005 && s.At <= hit + .125).ToList();
                int At(double at) => Math.Min(cover.Length - 1, (int)Math.Round(at * 60));
                float here = now.Sum(s => s.Closed) / Math.Max(1e-4f, now.Sum(s => s.Cover)), film = now.Sum(s => closed[At(s.At)]) / Math.Max(1e-4f, now.Sum(s => cover[At(s.At)]));
                var line = $"{action} at {hit:0.00}: {here:0.00} of the fire is closed, in the film {film:0.00}";
                TestContext.Out.WriteLine(line);
                if (here < .6f * film) open.Add(line);
            }
            Assert.IsNotEmpty(hits);
            Assert.IsEmpty(open);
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
