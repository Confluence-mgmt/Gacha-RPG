using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Effects;
using Game.FirstSession;
using Game.FirstSession.Tests;
using Game.Impact;
using Game.Impact.Tests;
using Game.Menu.Tests;
using Game.Motion;
using NUnit.Framework;
using Fights = Game.BattleOverlay.Tests.Fights;

namespace Game.Client.Tests
{
    /// <summary>T-266, 1: the first fight with all its light, as the Battle scene puts it together. The lesson of the Arts stood still with the fire of the skill over the giant.</summary>
    public sealed class CleanLessonTests
    {
        internal sealed class Scene
        {
            public Scene(int glass = 0)
            {
                Desk = new OpeningDesk(glass);
                var fight = Desk.Fight;
                var config = PaperMenu.Config;
                Motion = new MotionShow(fight, config, SheetStage.SheetsOf, text => throw new InvalidOperationException(text));
                Bodies = new BodyShow(fight, Motion, SheetStage.SheetsOf);
                Bodies.Fit(Desk.Field, 1);
                Effects = Attacks.Of(fight);
                Effects.Painted = new PaintedShow(fight, Motion, Bodies, Game.Effects.Tests.PaintedStage.Book);
                Show = new ImpactShow(fight, config.Impact!, config.Combat.CutIn, new SeenCutIns(null, _ => { }), effects: Effects);
                Show.Follow(Motion, Bodies);
                Show.Fit(Desk.Field);
            }

            public OpeningDesk Desk { get; }
            public MotionShow Motion { get; }
            public BodyShow Bodies { get; }
            public EffectShow Effects { get; }
            public ImpactShow Show { get; }

            public void Pass(float seconds = 1f / 30)
            {
                Desk.Fight.Pass(seconds);
                Show.Draw(seconds);
                Desk.Overlay.Draw(seconds);
                Desk.Lessons.Pass(seconds);
            }

            /// <summary>What shines or is written over the field now.</summary>
            public IEnumerable<string> Flies()
            {
                for (var i = ImpactShow.BehindTheFigures; i < Show.Field.Length; i++)
                    if (Show.Field[i].Alpha > 0) yield return "a piece of light: " + Show.Field[i].Picture + " " + i;
                foreach (var (name, sheet) in new[] { ("under", Effects.Under), ("over", Effects.Over) })
                    if (sheet.Count > 0) yield return sheet.Count + " lights " + name + " the figures";
                foreach (var group in Desk.Overlay.Sheet.Groups)
                    if (group.On && group.Alpha > 0 && (group.Id.StartsWith("Hits/", StringComparison.Ordinal) || group.Id.StartsWith("Used ", StringComparison.Ordinal) || group.Id.StartsWith("Gift", StringComparison.Ordinal))) yield return group.Id;
            }
        }

        [Test]
        public void TheGiantIsSeen([Values(0, 1, 2)] int glass)
        {
            var scene = new Scene(glass);
            var desk = scene.Desk;
            foreach (var lesson in new[] { Lesson.Skill, Lesson.Arts, Lesson.Break })
            {
                var since = 0f;
                while (!desk.Lessons.Waits)
                {
                    scene.Pass();
                    Assert.Less(since += 1f / 30, 40, lesson + " never comes");
                }
                Assert.AreEqual(lesson, desk.Lessons.Now);
                for (var i = 0; i < 60; i++)
                {
                    CollectionAssert.IsEmpty(scene.Flies().ToArray(), $"{lesson}, {i} pictures after the time stood still");
                    scene.Pass();
                }
                if (lesson == Lesson.Arts) desk.Overlay.Hands.Flicked(desk.Lessons.Column);
                else desk.Tap(desk.Lessons.Column);
                scene.Pass();
            }
        }

        /// <summary>He rests his finger on a card while the field is being cleared: the time stands, nothing can fly away, and those seconds do not count. Else the lesson would come with all the fire.</summary>
        [Test]
        public void ReadingACardDoesNotEndTheClearing()
        {
            var scene = new Scene();
            var (fight, lessons) = (scene.Desk.Fight, scene.Desk.Lessons);
            while (!lessons.Waits) scene.Pass();
            scene.Desk.Tap(lessons.Column);
            while (!(fight.Clock.RunsOut && fight.HasFlying)) scene.Pass();
            fight.Clock.Set(Hold.Reading, true);
            for (var t = 0f; t < 2 * OpeningLessons.LongestClear; t += 1f / 30)
            {
                scene.Pass();
                Assert.IsFalse(lessons.Waits, "with the field still full");
            }
            fight.Clock.Set(Hold.Reading, false);
            for (var t = 0f; !lessons.Waits; t += 1f / 30)
            {
                scene.Pass();
                Assert.Less(t, OpeningLessons.LongestClear + .5f);
            }
            CollectionAssert.IsEmpty(scene.Flies().ToArray());
        }

        /// <summary>Each kind of thing says by itself that it flies. Numbers mostly outlast the fire, so the lesson alone would not show that the fire was forgotten.</summary>
        [Test]
        public void FireAloneIsSomethingThatFlies()
        {
            var scene = new Scene();
            var alone = 0;
            for (var i = 0; i < 30 * 25; i++)
            {
                scene.Pass();
                if (scene.Desk.Lessons.Waits)
                {
                    if (scene.Desk.Lessons.Now == Lesson.Arts) scene.Desk.Overlay.Hands.Flicked(scene.Desk.Lessons.Column);
                    else scene.Desk.Tap(scene.Desk.Lessons.Column);
                }
                var flies = scene.Flies().ToArray();
                if (flies.Length == 0 || flies.Any(f => f.StartsWith("Hits/", StringComparison.Ordinal) || f.StartsWith("Used ", StringComparison.Ordinal) || f.StartsWith("Gift", StringComparison.Ordinal))) continue;
                alone++;
                Assert.IsTrue(scene.Desk.Fight.HasFlying, string.Join(", ", flies));
            }
            Assert.Greater(alone, 0, "there are pictures with light and no word");
        }

        /// <summary>
        /// The lesson of the Arts half a second after the time stood still, and a later moment in which a cut-in holds the numbers: to look at, in client/Build/places (not in git), for
        /// Art/Places/Paint~/fights.mjs. FIGHT_PICTURES=1 writes them.
        /// </summary>
        [Test]
        public void Pictures([Values(0, 1, 2)] int glass)
        {
            if (Environment.GetEnvironmentVariable("FIGHT_PICTURES") != "1") Assert.Pass("nobody wants to look at them");
            var scene = new Scene(glass);
            var desk = scene.Desk;
            var name = PaperMenu.Glasses[glass].Name;
            foreach (var lesson in new[] { Lesson.Skill, Lesson.Arts, Lesson.Break })
            {
                while (!desk.Lessons.Waits) scene.Pass();
                for (var i = 0; i < 15; i++) scene.Pass();
                if (lesson == Lesson.Arts) Save("lesson-" + name);
                if (lesson == Lesson.Arts) desk.Overlay.Hands.Flicked(desk.Lessons.Column);
                else desk.Tap(desk.Lessons.Column);
                scene.Pass();
            }
            // Three blows of an Arts at once, and a tenth of a second later a cut-in stops the time. Set up by hand, so that it is the same moment before and after T-266.
            while (desk.Lessons.Now != Lesson.Free || desk.Fight.Clock.IsHeld || desk.Overlay.Numbers.Shown.Any()) scene.Pass();
            var giant = desk.Fight.Figures.Single(f => f.IsGiant).Unit.Index;
            foreach (var (sum, flags) in new[] { (126_644L, Sim.HitFlags.Critical), (45_193L, Sim.HitFlags.None), (7_845L, Sim.HitFlags.None) }) desk.Overlay.Numbers.Show(NumberKind.Dealt, giant, sum, flags, desk.Fight.Clock.Time);
            for (var i = 0; i < 4; i++) scene.Pass();
            desk.Fight.Clock.Set(Hold.CutIn, true);
            for (var i = 0; i < 30; i++) scene.Pass();
            Save("numbers-" + name);

            void Save(string file)
            {
                var place = new PaintedGlass(Place.Dusk, true) { Fight = desk.Fight };
                var fire = new StagePictures.WithFire(place, scene.Show, scene.Effects, scene.Bodies, desk.Fight.Figures[0], new Drawings(CameraPictures.Read));
                var seen = new Glass(desk.Fight, desk.Field, 1) { Painted = fire };
                fire.Draw(seen);
                file = System.IO.Path.Combine(PaperMenu.Repo, "client/Build/places", file);
                seen.Save(file + ".ppm", false);
                var pieces = desk.Overlay.Sheet.Painted().Select(p => PlaceTests.Json(p.Item1, p.Item2, p.Item3, p.Item4));
                if (desk.Lessons.Layout() is { } layout) pieces = pieces.Concat(UiKit.Composer.Pieces(layout, new UiKit.Placing(desk.Glass, layout), OpeningDesk.Look).Select(p => PlaceTests.Json(p, 1, 0, 1)));
                PlaceTests.Write(file, desk.Glass, new Newtonsoft.Json.Linq.JArray(pieces));
            }
        }

    }
}
