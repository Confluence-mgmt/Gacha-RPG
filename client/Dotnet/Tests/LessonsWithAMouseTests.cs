using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.FirstSession;
using Game.FirstSession.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-255: the lessons of the first fight for a mouse in a window of BlueStacks, for a slow computer and for somebody who touches everything. Each of them gets through, whatever he does with the one
    /// card that is bright.
    /// </summary>
    public sealed class LessonsWithAMouseTests
    {
        private sealed class Player
        {
            public readonly OpeningDesk Desk;
            private readonly float _picture;

            public Player(Glass glass, float picture) => (Desk, _picture) = (new OpeningDesk(glass), picture);

            public void Pass(float seconds)
            {
                for (var t = 0f; t < seconds; t += _picture) Desk.Pass(_picture);
            }

            /// <summary>Down in the middle of the bright card, so long still, so far up in so many seconds, and up.</summary>
            public void Pull(float still, float up, float seconds)
            {
                var card = Desk.Overlay.Sheet.Groups.Single(g => g.Id == "Card " + (Desk.Lessons.Column + 1)).Box;
                var (x, y, hands) = (card.MiddleX, card.MiddleY, Desk.Overlay.Gestures);
                hands.Down(1, x, y);
                Pass(still);
                for (var t = 0f; t < seconds; t += _picture)
                {
                    hands.Move(1, x, y - up * Math.Min(1, t / seconds));
                    Desk.Pass(_picture);
                }
                hands.Up(1, x, y - up);
                Pass(.5f);
            }
        }

        private static readonly Dictionary<string, Action<Player>> Ways = new Dictionary<string, Action<Player>>
        {
            ["a click"] = p => p.Pull(.05f, 0, 0),
            ["a click that slips"] = p => p.Pull(.05f, 30, .1f),
            ["a long click"] = p => p.Pull(.7f, 0, 0),
            ["a short pull"] = p => p.Pull(.05f, 50, .2f),
            ["a slow pull"] = p => p.Pull(.6f, 200, 1.2f),
            ["a good pull"] = p => p.Pull(.05f, 200, .2f),
        };

        public static IEnumerable<TestCaseData> Each() =>
            from way in Ways.Keys from rate in new[] { 60, 30, 8 } select new TestCaseData(way, rate).SetArgDisplayNames(way + " at " + rate + " pictures");

        [TestCaseSource(nameof(Each))]
        public void HeGetsThrough(string way, int pictures)
        {
            foreach (var twice in new[] { false, true })
            {
                var player = new Player(NewPlayerWalk.Glasses[0].Glass, 1f / pictures);
                if (twice) player.Desk.Fight.Clock.NextSpeed();
                var calls = 0;
                player.Desk.Overlay.Hands.Swiped += _ => calls++;
                var tries = 0;
                for (var t = 0f; player.Desk.Lessons.Now != Lesson.Free; t += .25f)
                {
                    Assert.Less(t, 90, way + (twice ? " at 2x" : "") + ": stuck in " + player.Desk.Lessons.Now + ", waits: " + player.Desk.Lessons.Waits);
                    var lesson = player.Desk.Lessons.Now;
                    if (!player.Desk.Lessons.Waits) player.Pass(.25f);
                    else
                    {
                        Assert.Less(tries++, 12, way + (twice ? " at 2x" : "") + ": nothing that he does helps in " + lesson);
                        Ways[way](player);
                        player.Pass(.3f);
                    }
                    if (player.Desk.Lessons.Now != lesson) tries = 0;
                }
                Assert.Greater(calls, 0, way + ": his Arts is answered by its sound, however he touched the card");
            }
        }

        /// <summary>
        /// The founder's first Arts, on 1 January 2027: pressed, rested, pulled. It counts with the first touch. Until then only the second one did, and a text lay over the fight in between.
        /// </summary>
        [Test]
        public void ARestBeforeThePullIsASwipe([Values(.45f, .6f, 1f)] float still, [Values(200, 400)] float up, [Values(.2f, 1.2f)] float seconds)
        {
            var player = new Player(NewPlayerWalk.Glasses[0].Glass, 1f / 30);
            while (player.Desk.Lessons.Now != Lesson.Arts || !player.Desk.Lessons.Waits)
            {
                if (player.Desk.Lessons.Waits) player.Pull(.05f, 0, 0);
                player.Pass(.05f);
            }
            player.Pull(still, up, seconds);
            Assert.IsFalse(player.Desk.Lessons.Waits && player.Desk.Lessons.Now == Lesson.Arts);
            Assert.AreEqual(PlaceKind.None, player.Desk.Overlay.Hands.Reading.Kind);
        }

        /// <summary>The first touch that is no swipe is refused, as in every fight, and the second one counts. A slow pull is a swipe since T-258: see above.</summary>
        [Test]
        public void TheSecondTouchCounts([Values("a short pull", "a click that slips", "a long click")] string way)
        {
            var player = new Player(NewPlayerWalk.Glasses[0].Glass, 1f / 30);
            foreach (var lesson in new[] { Lesson.Skill, Lesson.Arts, Lesson.Break })
            {
                while (!player.Desk.Lessons.Waits) player.Pass(.05f);
                Assert.AreEqual(lesson, player.Desk.Lessons.Now);
                Ways[way](player);
                Assert.IsTrue(player.Desk.Lessons.Waits && player.Desk.Lessons.Now == lesson, lesson + " by the first touch");
                Ways[way](player);
                Assert.IsFalse(player.Desk.Lessons.Waits && player.Desk.Lessons.Now == lesson, lesson + " is not over after the second");
            }
        }

        /// <summary>The moment of a lesson never comes: after half a minute of the fight the cards are his.</summary>
        [Test]
        public void NobodyWaitsForALessonForEver()
        {
            var desk = new OpeningDesk();
            var file = OpeningFile.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(Game.Menu.Tests.PaperMenu.Repo, OpeningFile.Path)).Replace("\"firstLessonMs\": 2000", "\"firstLessonMs\": 600000"));
            Assert.AreEqual(600_000, file.FirstLessonMs);
            var lessons = new OpeningLessons(desk.Overlay, file, Game.Menu.Tests.PaperMenu.Words);
            void Until(float seconds)
            {
                while (desk.Fight.State.Tick < seconds * 30)
                {
                    desk.Fight.Pass(1f / 30);
                    desk.Overlay.Draw(1f / 30);
                    lessons.Pass(1f / 30);
                }
            }
            Until(29);
            Assert.AreEqual(Lesson.Skill, lessons.Now);
            Assert.IsNotNull(lessons.Layout());
            Until(33);
            Assert.AreEqual(Lesson.Free, lessons.Now);
            Assert.IsNull(lessons.Layout());
        }

        /// <summary>Who rests on the card lets the fight go on for a tick each time. Nobody can rest until the lesson cannot be done any more.</summary>
        [Test]
        public void HeRestsOnTheCardForEver([Values(Lesson.Skill, Lesson.Arts, Lesson.Break)] Lesson at)
        {
            var player = new Player(NewPlayerWalk.Glasses[0].Glass, 1f / 30);
            while (player.Desk.Lessons.Now != at || !player.Desk.Lessons.Waits)
            {
                if (player.Desk.Lessons.Waits) player.Pull(.05f, player.Desk.Lessons.Now == Lesson.Arts ? 200 : 0, .2f);
                else player.Pass(.1f);
            }
            var hands = player.Desk.Overlay.Hands;
            for (var i = 0; i < 1500 && player.Desk.Lessons.Now == at; i++)
            {
                hands.Reads(new TouchPlace(PlaceKind.Card, player.Desk.Lessons.Column));
                player.Pass(.03f);
                hands.ReadIt();
                player.Pass(.03f);
            }
            for (var i = 0; i < 400 && player.Desk.Lessons.Now != Lesson.Free; i++)
            {
                if (player.Desk.Lessons.Waits) player.Pull(.05f, player.Desk.Lessons.Now == Lesson.Arts ? 200 : 0, .2f);
                player.Pass(.25f);
            }
            Assert.AreEqual(Lesson.Free, player.Desk.Lessons.Now);
        }

        /// <summary>The lesson says what to do with this card. A finger that rests on it opened a box that said "Nothing works on this unit now." for half a second, over the very giant he shall strike.</summary>
        [Test]
        public void NoBoxContradictsTheLesson([Values(Lesson.Skill, Lesson.Arts, Lesson.Break)] Lesson at)
        {
            var player = new Player(NewPlayerWalk.Glasses[0].Glass, 1f / 30);
            while (player.Desk.Lessons.Now != at || !player.Desk.Lessons.Waits)
            {
                if (player.Desk.Lessons.Waits) player.Pull(.05f, player.Desk.Lessons.Now == Lesson.Arts ? 200 : 0, .2f);
                else player.Pass(.1f);
            }
            var (overlay, place) = (player.Desk.Overlay, new TouchPlace(PlaceKind.Card, player.Desk.Lessons.Column));
            overlay.Hands.Reads(place);
            for (var i = 0; i < 20; i++)
            {
                player.Pass(.03f);
                Assert.IsEmpty(overlay.Sheet.Groups.Where(g => g.Id == "Reading"), "picture " + i);
            }
            overlay.Hands.ReadIt();

            // Once he is free the same finger reads as ever.
            for (var i = 0; i < 400 && player.Desk.Lessons.Now != Lesson.Free; i++)
            {
                if (player.Desk.Lessons.Waits) player.Pull(.05f, player.Desk.Lessons.Now == Lesson.Arts ? 200 : 0, .2f);
                player.Pass(.25f);
            }
            overlay.Hands.Reads(place);
            player.Pass(.05f);
            Assert.AreEqual(1, overlay.Sheet.Groups.Count(g => g.Id == "Reading"));
        }

        /// <summary>The page behind Menu is never under the dark of a lesson, also when the window gets another size while it stands there: then each screen is built anew, and nobody says which one comes last.</summary>
        [Test]
        public void NothingLiesOverThePause()
        {
            var player = new Player(NewPlayerWalk.Glasses[0].Glass, 1f / 30);
            player.Pass(.5f);
            player.Desk.Fight.Clock.Set(Hold.Player, true);
            player.Pass(.1f);
            Assert.IsNull(player.Desk.Lessons.Layout(), "between two lessons");
            player.Desk.Fight.Clock.Set(Hold.Player, false);
            while (!player.Desk.Lessons.Waits) player.Pass(.1f);
            player.Desk.Fight.Clock.Set(Hold.Player, true);
            player.Pass(.1f);
            Assert.IsNull(player.Desk.Lessons.Layout(), "in a lesson");
            player.Desk.Fight.Clock.Set(Hold.Player, false);
            player.Pass(.1f);
            Assert.IsNotNull(player.Desk.Lessons.Layout());
        }

        /// <summary>The bright card and Menu are on the glass and under nothing, on every glass.</summary>
        [Test]
        public void TheCardAndTheMenuAreFree()
        {
            foreach (var (name, glass) in NewPlayerWalk.Glasses)
            {
                var player = new Player(glass, 1f / 30);
                while (player.Desk.Lessons.Now != Lesson.Free)
                {
                    if (!player.Desk.Lessons.Waits)
                    {
                        player.Pass(.1f);
                        continue;
                    }
                    var layout = player.Desk.Lessons.Layout()!;
                    var placing = new Placing(glass, layout);
                    foreach (var id in new[] { "Card " + (player.Desk.Lessons.Column + 1), "Menu" })
                    {
                        var box = player.Desk.Overlay.Sheet.Groups.Single(g => g.Id == id).Box;
                        Assert.IsTrue(box.X >= 0 && box.Right <= glass.Width && box.Y >= glass.Above && box.Bottom <= glass.Height - glass.Below, name + ": " + id);
                        Assert.IsFalse(layout.Elements.Any(e => e.Part == "scrim" && placing.Rect(e).Holds(box.MiddleX, box.MiddleY)), name + ": the dark over " + id);
                    }
                    player.Pull(.05f, player.Desk.Lessons.Now == Lesson.Arts ? 200 : 0, .2f);
                }
            }
        }
    }
}
