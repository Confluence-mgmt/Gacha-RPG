using Game.BattleOverlay;
using Game.BattleView;
using Game.Impact;
using Game.Menu.Tests;
using Game.Sim;
using NUnit.Framework;

namespace Game.FirstSession.Tests
{
    /// <summary>A lesson holds the time until its card is touched. Whatever else holds it meanwhile, a cut-in of somebody else, the pause or the keeping of the taps, that touch still counts, and the fight goes on.</summary>
    public sealed class LessonHoldsTests
    {
        private const float Picture = 1f / 30;

        /// <summary>His gauge falls before the order goes out, and that takes the Arts back. Until January 2027 a tap did it too, now a tap takes no Arts back (T-264). The lesson does not count as learned: it waits again, and then an Arts comes.</summary>
        [Test]
        public void AnArtsThatIsTakenBackIsTaughtAgain([Values(0, 1, 2, 5, 15)] int after)
        {
            var desk = new OpeningDesk();
            var (hands, lessons) = (desk.Overlay.Hands, desk.Lessons);
            var show = new ImpactShow(desk.Fight, PaperMenu.Config.Impact!, PaperMenu.Config.Combat.CutIn, new SeenCutIns(null, _ => { }), 0);
            show.Fit(desk.Field);
            hands.Called += (column, level, isSoon) => show.Swipe(hands.UnitOf(column), level, isSoon);
            hands.Dropped += column => show.Drop(hands.UnitOf(column));
            Next(() => lessons.Waits);
            desk.Tap(lessons.Column);
            Next(() => lessons.Waits && lessons.Now == Lesson.Arts);
            var hero = desk.Overlay.Mine[lessons.Column].Unit;
            hands.Flicked(lessons.Column);
            var pictures = 0;
            if (after > 0) Next(() => pictures++ == after);
            var gauge = hero.Gauge.Milli;
            hero.Gauge.Milli = 0;
            Next(() => hands.LevelOf(0) == 0); // his card, also when the next lesson has begun
            hero.Gauge.Milli = gauge;
            pictures = 0;
            Next(() => pictures++ == 1);
            Next(() => lessons.Waits);
            Assert.AreEqual(Lesson.Arts, lessons.Now, "once more");
            Assert.AreEqual(Hold.Reading, desk.Fight.Clock.Holds, "and not over his cut-in");
            hands.Flicked(lessons.Column);
            Next(() => hero.Action.Phase != ActionPhase.None && hero.Action.Slot is ActionSlot.Arts or ActionSlot.TrueArts or ActionSlot.SuperArts);
            Next(() => lessons.Waits);
            Assert.AreEqual(Lesson.Break, lessons.Now);

            void Next(System.Func<bool> isSo)
            {
                for (var t = 0f; t < 60; t += Picture)
                {
                    if (isSo()) return;
                    desk.Pass(Picture);
                    show.Draw(Picture);
                }
                Assert.Fail($"it never came: lesson {lessons.Now}, waits {lessons.Waits}, held by {desk.Fight.Clock.Holds}");
            }
        }

        [Test]
        public void TheTouchStillCounts([Values(Lesson.Skill, Lesson.Arts, Lesson.Break)] Lesson which, [Values(Hold.CutIn, Hold.Player, Hold.Saving)] Hold beside, [Values(false, true)] bool isOver)
        {
            var desk = new OpeningDesk();
            var (hands, lessons, clock) = (desk.Overlay.Hands, desk.Lessons, desk.Fight.Clock);
            var show = new ImpactShow(desk.Fight, PaperMenu.Config.Impact!, PaperMenu.Config.Combat.CutIn, new SeenCutIns(null, _ => { }), 0);
            show.Fit(desk.Field);
            hands.Called += (column, level, isSoon) => show.Swipe(hands.UnitOf(column), level, isSoon);
            hands.Dropped += column => show.Drop(hands.UnitOf(column));
            foreach (var lesson in new[] { Lesson.Skill, Lesson.Arts, Lesson.Break })
            {
                Until(() => lessons.Waits && lessons.Now == lesson, "the lesson " + lesson);
                if (lesson == which)
                {
                    Assert.AreEqual(Hold.Reading, clock.Holds);
                    if (beside != Hold.CutIn) clock.Set(beside, true);
                    else
                        for (var i = 0; i < desk.Overlay.Mine.Count; i++)
                        {
                            if (i == lessons.Column) continue;
                            desk.Overlay.Mine[i].Unit.Gauge.Milli = 300_000;
                            hands.Flicked(i);
                        }
                    for (var i = 0; i < 40; i++) Next();
                    if (beside != Hold.CutIn && !isOver) clock.Set(beside, false); // before his touch, or after it
                }
                if (lessons.Now == lesson) // another one's Arts may have broken the giant meanwhile
                {
                    if (lesson == Lesson.Skill) desk.Tap(lessons.Column);
                    else hands.Flicked(lessons.Column);
                }
                for (var i = 0; i < 20; i++) Next();
                if (beside != Hold.CutIn) clock.Set(beside, false);
                var tick = desk.Fight.State.Tick;
                Until(() => clock.Holds == Hold.None && desk.Fight.State.Tick > tick + 15, lesson + ": the fight goes on", 20);
                if (lesson == which) return;
            }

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
                Assert.Fail("it never came: " + what + ", held by " + clock.Holds + ", tick " + desk.Fight.State.Tick);
            }
        }
    }
}
