using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Config;
using Game.Menu.Tests;
using Game.Sim;
using Game.UiKit;
using NUnit.Framework;
using Element = Game.UiKit.Element;

namespace Game.FirstSession.Tests
{
    /// <summary>The first fight, played whole with the real sim, overlay and gestures, by many kinds of players.</summary>
    public sealed class OpeningFightTests
    {
        [Test]
        public void ItWaitsThreeTimes()
        {
            var desk = new OpeningDesk();
            foreach (var (lesson, hero, does) in new[] { (Lesson.Skill, "u01", InputAction.Skill), (Lesson.Arts, "u01", InputAction.Arts), (Lesson.Break, "u04", InputAction.Skill) })
            {
                desk.Until(() => desk.Lessons.Waits, lesson.ToString());
                Assert.AreEqual(lesson, desk.Lessons.Now);
                Assert.AreEqual(hero, desk.Overlay.Mine[desk.Lessons.Column].Id);
                var (tick, taps) = (desk.Fight.State.Tick, desk.Fight.Inputs.Count);
                for (var i = 0; i < 30 * 60; i++) desk.Pass(); // a minute: it waits as long as he likes
                Assert.AreEqual(tick, desk.Fight.State.Tick, "nothing goes on behind it");
                // The wrong way of touching the card is refused by the card itself, and the lesson stays.
                if (lesson == Lesson.Skill) desk.Overlay.Hands.Flicked(desk.Lessons.Column);
                if (lesson == Lesson.Arts) desk.Tap(desk.Lessons.Column);
                desk.Pass();
                Assert.IsTrue(desk.Lessons.Waits, lesson + " by the wrong touch");
                if (lesson == Lesson.Arts) desk.Overlay.Hands.Flicked(desk.Lessons.Column);
                else desk.Tap(desk.Lessons.Column);
                desk.Pass();
                desk.Pass();
                Assert.IsFalse(desk.Lessons.Waits);
                Assert.Greater(desk.Fight.State.Tick, tick);
                Assert.AreEqual(does, desk.Fight.Inputs.Skip(taps).Single().Action);
            }
            desk.Until(() => desk.Fight.State.Units[4].Break.IsBroken, "the giant breaks", 3);
            Assert.AreEqual(0, desk.Fight.State.Units[4].Break.Orbs, "and its big attack is gone");
            desk.Until(() => desk.Lessons.Now == Lesson.Free, "then he is free", 5);
            Assert.IsNull(desk.Lessons.Layout(), "and nothing lies over the fight any more");
        }

        /// <summary>Rusk can do his Arts by then too. Who swipes instead of tapping breaks the giant as well, and the lesson does not wait for ever.</summary>
        [Test]
        public void ArtsBreakItToo()
        {
            var desk = new OpeningDesk();
            foreach (var lesson in new[] { Lesson.Skill, Lesson.Arts, Lesson.Break })
            {
                desk.Until(() => desk.Lessons.Waits, lesson.ToString());
                Assert.AreEqual(lesson != Lesson.Arts, desk.Lessons.Layout()!.Elements.Any(e => e.Id == "Tap"), "the card says what the finger does");
                if (lesson == Lesson.Skill) desk.Tap(desk.Lessons.Column);
                else desk.Overlay.Hands.Flicked(desk.Lessons.Column);
                desk.Pass();
                desk.Pass();
                Assert.IsFalse(desk.Lessons.Waits, lesson.ToString());
            }
            desk.Until(() => desk.Fight.State.Units[4].Break.IsBroken, "the giant breaks", 6);
            desk.Until(() => desk.Lessons.Now == Lesson.Free, "then he is free", 5);
        }

        /// <summary>A finger that rests on a card to read opens its text and lets go of it: the lesson still waits.</summary>
        [Test]
        public void ReadingDoesNotEndIt()
        {
            var desk = new OpeningDesk();
            desk.Until(() => desk.Lessons.Waits, "the first lesson");
            var tick = desk.Fight.State.Tick;
            desk.Overlay.Hands.Reads(new TouchPlace(PlaceKind.Card, 0));
            desk.Pass();
            desk.Overlay.Hands.ReadIt();
            for (var i = 0; i < 30; i++) desk.Pass();
            Assert.IsTrue(desk.Lessons.Waits);
            Assert.LessOrEqual(desk.Fight.State.Tick - tick, 1);
        }

        /// <summary>Each says one short sentence, and it lies neither over the card, nor the giant, nor its bars. Every other control is out of reach.</summary>
        [Test]
        public void NothingCoversWhatItSpeaksOf([Values(0, 1, 2)] int glass)
        {
            var desk = new OpeningDesk(glass);
            foreach (var lesson in new[] { Lesson.Skill, Lesson.Arts, Lesson.Break })
            {
                desk.Until(() => desk.Lessons.Waits, lesson.ToString());
                var layout = desk.Lessons.Layout()!;
                var placing = new Placing(desk.Glass, layout);
                Box Of(string id) => placing.Rect(layout.Elements.Single(e => e.Id == id));
                var card = desk.Overlay.Sheet.Groups.Single(g => g.Id == "Card " + (desk.Lessons.Column + 1)).Box;
                var giant = desk.Fight.PlaceOnGlass(desk.Field, desk.Fight.Figures.Single(f => f.IsGiant));
                var body = new Box(giant.X - giant.Width / 2, giant.HeadY, giant.Width, giant.Height);
                foreach (var e in layout.Elements.Where(e => e.Part == "scrim" || e.Part == "panel"))
                {
                    var box = placing.Rect(e);
                    Assert.IsFalse(Over(box, card), lesson + ": " + e.Id + " over the card");
                    foreach (var bar in new[] { "Boss/Life", "Boss/Break bar", "Boss/Orbs" })
                        foreach (var group in desk.Overlay.Sheet.Groups.Where(g => g.Id.StartsWith("Boss"))) Assert.IsFalse(e.Part == "panel" && Over(box, group.Box), lesson + ": " + e.Id + " over " + group.Id);
                    Assert.IsFalse(e.Part == "panel" && Over(box, body), lesson + ": " + e.Id + " over the giant");
                }
                var says = Of("Say");
                Assert.IsTrue(says.Y >= card.Bottom && says.Bottom <= desk.Glass.Height - desk.Glass.Below && says.X >= 0 && says.Right <= desk.Glass.Width, lesson + ": the sentence on the glass");
                var sentence = layout.Elements.Single(e => e.Id == "Say/Line").Text!;
                Assert.LessOrEqual(sentence.Length, 60, sentence);
                Assert.AreEqual(1, sentence.Count(c => c == '.'));
                StringAssert.Contains(PaperMenu.Words.Name("unit." + desk.Overlay.Mine[desk.Lessons.Column].Id).Split(' ')[0], sentence);
                Assert.AreEqual("card_u04", desk.Overlay.Sheet.Groups.Single(g => g.Id == "Card 3")["/Face"].Picture, "the face of the one it names");
                // Every other card and item, and Auto: a finger there finds a scrim and not the control.
                foreach (var group in desk.Overlay.Sheet.Groups.Where(g => g.Id.StartsWith("Card ") || g.Id.StartsWith("Item ") || g.Id == "Auto"))
                {
                    var (x, y) = (group.Box.MiddleX, group.Box.MiddleY);
                    var mine = group.Id == "Card " + (desk.Lessons.Column + 1);
                    Assert.AreEqual(!mine, layout.Elements.Any(e => (e.Part == "scrim") && placing.Rect(e).Holds(x, y)), lesson + ": " + group.Id);
                }
                if (lesson == Lesson.Arts) desk.Overlay.Hands.Flicked(desk.Lessons.Column);
                else desk.Tap(desk.Lessons.Column);
                desk.Pass();
            }
        }

        private static bool Over(Box a, Box b) => a.X < b.Right && b.X < a.Right && a.Y < b.Bottom && b.Y < a.Bottom;

        /// <summary>Who plays along, who only watches, who taps wildly, who only heals, and who switches Auto off again and again: all of them win, and nobody of the party falls.</summary>
        [Test]
        public void NobodyLosesIt([Values("plays", "watches", "wild", "heals", "slow", "stubborn", "fast")] string kind)
        {
            for (var dice = 1; dice <= (kind == "wild" ? 4 : 1); dice++)
            {
                var desk = new OpeningDesk();
                if (kind == "fast") desk.Fight.Clock.NextSpeed();
                desk.Learn();
                desk.Until(() => desk.Lessons.Now == Lesson.Free, "he is free");
                var free = desk.Seconds;
                var random = new Random(dice);
                for (var i = 0; !desk.Fight.IsOver; i++)
                {
                    Assert.Less(desk.Seconds, 400, kind);
                    if (kind == "plays" && i % 15 == 0)
                    {
                        var column = i / 15 % 4;
                        if (Readiness.ArtsLevel(desk.Overlay.Mine[column].Unit) > 0) desk.Overlay.Hands.Flicked(column);
                        else desk.Tap(column);
                    }
                    if (kind == "wild" && i % 4 == 0) desk.Overlay.Hands.Tapped(random.Next(2) == 0 ? new TouchPlace(PlaceKind.Card, random.Next(4)) : new TouchPlace(PlaceKind.Item, random.Next(4), random.Next(3)));
                    if (kind == "heals" && i % 60 == 0) desk.Tap(3);
                    if (kind == "slow" && i % 200 == 0) desk.Tap(i / 200 % 4);
                    if (kind == "stubborn" && desk.Overlay.IsAuto && i % 30 == 0) desk.Overlay.Hands.Tapped(new TouchPlace(PlaceKind.Button, 0, (int)FightButton.Auto));
                    desk.Pass();
                }
                Assert.AreEqual(BattleOutcome.Victory, desk.Fight.State.Outcome, kind);
                Assert.IsTrue(desk.Fight.State.Units.Take(4).All(u => u.Targetable), kind + ": somebody fell");
                Assert.Greater(desk.Lowest, .3f, kind);
                TestContext.WriteLine(kind + ": " + desk.Seconds.ToString("0") + " s, lowest " + desk.Lowest.ToString("0.00"));
                // T-266: it was made for about 90 seconds, and the film of the real app showed almost a minute after the lessons in which there is only to watch. The ticket asks for about 20 s of play.
                if (kind != "fast") Assert.That(desk.Seconds, Is.InRange(35f, 65f), kind + ": with two seconds of reading for each lesson");
                if (kind == "plays" || kind == "watches" || kind == "heals") Assert.That(desk.Seconds - free, Is.InRange(12f, 22f), kind + ": about 20 seconds of play after the lessons");
                Assert.Less(desk.Seconds - free, 36, kind + ": and never long, however badly somebody taps");
            }
        }

        /// <summary>Four grown heroes, each with items, against one giant, at once.</summary>
        [Test]
        public void AtFullPower()
        {
            var desk = new OpeningDesk();
            Assert.AreEqual(1, desk.Fight.State.WaveCount);
            Assert.AreEqual(5, desk.Fight.Figures.Count);
            Assert.IsTrue(desk.Fight.Figures[4].IsGiant);
            foreach (var (unit, id) in desk.Order.Party.Select(p => (p, p.UnitId)))
            {
                Assert.AreEqual(PaperMenu.Config.Tables.UnitTable.FindById(id).Stats90.Hp, unit.MaxHealth - unit.Equipment.Sum(e => PaperMenu.Config.Tables.EquipmentTable.FindById(e!).Stats.Hp));
                Assert.AreEqual(3, unit.Equipment.Count(e => e != null));
            }
            Assert.IsFalse(desk.Overlay.IsAuto, "his own hands");
        }

        /// <summary>At the last blow the phone writes it down: who closes the app in the light of the victory does not fight again.</summary>
        [Test]
        public void WonIsWon()
        {
            using var all = new SessionCalls(Contracts.SessionStep.OpeningFight);
            all.Menu.Start();
            all.Menu.Pass(3000);
            var order = all.Opened.Single();
            var fight = order.Start(PaperMenu.Config);
            Assert.IsFalse(Opening.Ended(new FightOrder("s1_1", order.Party, 1), fight, EndPhase.Standing), "another fight is not ours");
            Assert.IsFalse(SessionPlaces.Memory.Mine().OpeningWasWon);
            Assert.IsTrue(Opening.Ended(order, fight, EndPhase.Standing));
            Assert.IsTrue(SessionPlaces.Memory.Mine().OpeningWasWon);
            all.Kill();
            Assert.Greater(all.Step, Contracts.SessionStep.OpeningFight);
            Assert.AreEqual(1, all.Opened.Count);
        }

        /// <summary>Who leaves the fight is not thrown into it again: he chooses.</summary>
        [Test]
        public void LeftInTheMiddle()
        {
            using var all = new SessionCalls(Contracts.SessionStep.OpeningFight);
            all.Menu.Start();
            all.Menu.Pass(3000);
            Assert.AreEqual(1, all.Opened.Count, "the first time it begins by itself");
            all.Menu.ComeBack();
            all.Menu.Pass(5000);
            Assert.AreEqual(1, all.Opened.Count);
            all.Tap("Go");
            CollectionAssert.IsEmpty(all.Menu.Faults);
            Assert.AreEqual(2, all.Opened.Count);
            all.Menu.ComeBack();
            all.Tap("Skip");
            Assert.AreEqual(Contracts.SessionStep.StoryScene, all.Step);
        }

        /// <summary>The app cannot make this fight: he goes on without it.</summary>
        [Test]
        public void ABrokenFile()
        {
            using var all = new SessionCalls(Contracts.SessionStep.OpeningFight);
            Opening.Read = () => System.Threading.Tasks.Task.FromResult("{}");
            all.Menu.Start();
            all.Menu.Pass(3000);
            Assert.AreEqual(1, all.Menu.Faults.Count);
            all.Menu.Faults.Clear();
            Assert.Greater(all.Step, Contracts.SessionStep.OpeningFight);
        }
    }
}
