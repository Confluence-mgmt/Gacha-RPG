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
    }
}
