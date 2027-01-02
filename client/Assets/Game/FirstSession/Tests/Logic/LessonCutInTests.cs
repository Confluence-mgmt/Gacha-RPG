using Game.BattleOverlay;
using Game.BattleView;
using Game.Impact;
using Game.Menu.Tests;
using Game.Sim;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>
    /// The lessons with the cut-ins that answer a swipe, joined as the Battle scene joins them. A swipe lets the cut-in hold the time at once, the lesson held it until it heard the order, and the
    /// order waits for the end of the cut-in: no new player would ever have come past his first Arts. Only Unity saw it (run of 5a811b34, 1 January 2027).
    /// </summary>
    public sealed class LessonCutInTests
    {
        private const float Picture = 1f / 30;

        public enum Way
        {
            /// <summary>One flick.</summary>
            Flick,
            /// <summary>Two, quickly one after the other: the second one raises it if the gauge pays for it.</summary>
            TwoFlicks,
            /// <summary>A mouse: pressed, at rest until the text opens, then pulled.</summary>
            RestThenPull,
            /// <summary>He only ever taps: the second touch does it for him.</summary>
            Taps,
        }

        [Test]
        public void TheFightGoesOn([Values] Way way, [Values(false, true)] bool isFast, [Values(0, 1, 2)] int glass)
        {
            var desk = new OpeningDesk(glass);
            var (hands, lessons) = (desk.Overlay.Hands, desk.Lessons);
            if (isFast) desk.Fight.Clock.NextSpeed();
            var show = new ImpactShow(desk.Fight, PaperMenu.Config.Impact!, PaperMenu.Config.Combat.CutIn, new SeenCutIns(null, _ => { }), 0);
            show.Fit(desk.Field);
            hands.Called += (column, level, isSoon) => show.Swipe(hands.UnitOf(column), level, isSoon);
            hands.Dropped += column => show.Drop(hands.UnitOf(column));

            foreach (var lesson in new[] { Lesson.Skill, Lesson.Arts, Lesson.Break })
            {
                Until(() => lessons.Waits && lessons.Now == lesson, "the lesson " + lesson);
                Assert.AreEqual(Hold.Reading, desk.Fight.Clock.Holds, lesson + ": no lesson comes over a cut-in, or over anything else that holds the fight");
                Assert.IsFalse(show.CutIn.IsOn, lesson + ": over a cut-in");
                var (hero, before) = (desk.Overlay.Mine[lessons.Column].Unit, desk.Fight.Inputs.Count);
                if (lesson == Lesson.Skill) desk.Tap(lessons.Column);
                else Do(lessons.Column);
                Until(() => desk.Fight.Inputs.Count > before, lesson + ": his order");
                Until(() => hero.Action.Phase != ActionPhase.None && hero.Action.Slot != ActionSlot.Basic, lesson + ": the hero begins");
                if (lesson == Lesson.Arts) Assert.That(hero.Action.Slot, Is.InRange(ActionSlot.Arts, ActionSlot.SuperArts));
                var tick = desk.Fight.State.Tick;
                Until(() => desk.Fight.State.Tick > tick + 30, lesson + ": the fight goes on", 15);
            }
            Until(() => lessons.Now == Lesson.Free, "he is free");

            void Next()
            {
                desk.Pass(Picture);
                show.Draw(Picture);
            }

            void Until(System.Func<bool> isSo, string what, float most = 60)
            {
                for (var t = 0f; t < most; t += Picture)
                {
                    if (isSo()) return;
                    Next();
                }
                Assert.Fail("it never came: " + what + ", held by " + desk.Fight.Clock.Holds + ", tick " + desk.Fight.State.Tick);
            }

            void Do(int column)
            {
                if (way is Way.Flick or Way.TwoFlicks)
                {
                    hands.Flicked(column);
                    if (way == Way.TwoFlicks)
                    {
                        Next();
                        hands.Flicked(column);
                    }
                    return;
                }
                foreach (var group in desk.Overlay.Sheet.Groups)
                {
                    if (group.Id != "Card " + (column + 1)) continue;
                    var (x, y) = (group.Box.MiddleX, group.Box.MiddleY);
                    for (var touch = 0; touch < (way == Way.Taps ? 2 : 1); touch++)
                    {
                        desk.Overlay.Gestures.Down(1, x, y);
                        for (var i = 0; i < (way == Way.RestThenPull ? 30 : 3); i++) Next();
                        for (var i = 1; way == Way.RestThenPull && i <= 6; i++)
                        {
                            desk.Overlay.Gestures.Move(1, x, y - (40 * i));
                            Next();
                        }
                        desk.Overlay.Gestures.Up(1, x, way == Way.RestThenPull ? y - 240 : y);
                        for (var i = 0; i < 8; i++) Next();
                    }
                    return;
                }
                Assert.Fail("no card " + (column + 1));
            }
        }
    }
}
