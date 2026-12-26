using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>What the fingers do when it is not the easy case: while the fight stands still, on a slow phone, twice at once, over the last blow.</summary>
    public sealed class ControlTests
    {
        private static readonly AutoMode[] Mixed = { AutoMode.On, AutoMode.Off, AutoMode.On, AutoMode.Off, AutoMode.On };
        private static readonly AutoMode[] ForTheBoss = { AutoMode.BossOnly, AutoMode.Off, AutoMode.BossOnly, AutoMode.Off, AutoMode.Off };
        private static readonly AutoMode[] Nothing = Enumerable.Repeat(AutoMode.Off, AutoState.Slots).ToArray();
        private static readonly AutoMode[] Everything = Enumerable.Repeat(AutoMode.On, AutoState.Slots).ToArray();

        [Test]
        public void AutoComesBackAsThePlayerSetItUp()
        {
            var own = new[] { Mixed, ForTheBoss, Nothing, Everything };
            var desk = new Desk(Fights.Start(1, s => s with { Players = s.Players.Select((p, i) => p with { Auto = new AutoSetup { Modes = own[i] } }).ToArray() }));
            CollectionAssert.AreEqual(Mixed, Modes(desk, 0));
            Tap(desk, "Auto");
            desk.Rest(.1f);
            for (var i = 0; i < 4; i++) CollectionAssert.AreEqual(Nothing, Modes(desk, i));
            Tap(desk, "Auto");
            desk.Rest(.1f);
            CollectionAssert.AreEqual(Mixed, Modes(desk, 0));
            CollectionAssert.AreEqual(ForTheBoss, Modes(desk, 1));
            CollectionAssert.AreEqual(Everything, Modes(desk, 2), "whoever has all of it off means all of it");
            CollectionAssert.AreEqual(Everything, Modes(desk, 3));
        }

        /// <summary>The sim does not tick while the party comes in, on the way to the next battle and in a cut-in. The button answers all the same.</summary>
        [Test]
        public void AutoAnswersAtOnceWhileTheFightStandsStill()
        {
            var stops = new (string What, Func<Desk> Make, Action<Desk> GoesOn)[]
            {
                ("opening", () => new Desk(FightOrder.Test(Fights.Config, 1).Start(Fights.Config)), d => d.Until(() => d.Fight.Moment.Kind == MomentKind.None)),
                ("way", () => { var d = new Desk(Fights.Start(1)); d.Until(() => d.Fight.Moment.Kind == MomentKind.Between); return d; }, d => d.Until(() => d.Fight.Moment.Kind == MomentKind.None)),
                ("cut-in", () => { var d = new Desk(Fights.Start(1)); d.Rest(1); d.Fight.Clock.Set(Hold.CutIn, true); return d; }, d => d.Fight.Clock.Set(Hold.CutIn, false)),
            };
            foreach (var (what, make, goesOn) in stops)
            {
                // Once: off at once, and it stays off when the fight goes on.
                var desk = make();
                var auto = desk.Group("Auto");
                desk.Picture();
                Assert.IsTrue(desk.Overlay.IsAuto && auto["/On"].On, what);
                var tick = desk.Fight.State.Tick;
                Tap(desk, "Auto");
                desk.Picture();
                Assert.AreEqual(tick, desk.Fight.State.Tick, what);
                Assert.IsFalse(desk.Overlay.IsAuto || auto["/On"].On, what + ": it shows what was tapped");
                goesOn(desk);
                for (var i = 0; i < 60; i++)
                {
                    desk.Picture();
                    Assert.IsFalse(auto["/On"].On, what);
                }
                Assert.IsTrue(desk.Fight.State.Units.Take(4).All(u => Enumerable.Range(0, AutoState.Slots).All(s => u.Auto[(AutoSlot)s] == AutoMode.Off)), what);

                // Twice, half a second apart: as if nothing had been.
                desk = make();
                Tap(desk, "Auto");
                desk.Rest(.5f);
                Tap(desk, "Auto");
                desk.Picture();
                Assert.IsTrue(desk.Overlay.IsAuto, what);
                goesOn(desk);
                desk.Rest(1);
                Assert.IsTrue(desk.Overlay.IsAuto && desk.Fight.State.Units[0].Auto[AutoSlot.Skill] != AutoMode.Off, what);
                Assert.IsFalse(desk.Fight.Inputs.Any(i => i.Action == InputAction.SetAuto), what + ": nothing to tell the server");
            }

            // Two taps between two ticks: the last one counts.
            var quick = new Desk(Fights.Start(1));
            quick.Rest(1);
            Tap(quick, "Auto");
            Tap(quick, "Auto");
            Assert.IsTrue(quick.Overlay.IsAuto);
            quick.Rest(.5f);
            Assert.IsTrue(quick.Overlay.IsAuto && quick.Fight.State.Units[0].Auto[AutoSlot.Skill] != AutoMode.Off);
            quick = new Desk(Fights.Start(1));
            quick.Rest(1);
            for (var i = 0; i < 3; i++) Tap(quick, "Auto");
            quick.Rest(.5f);
            Assert.IsFalse(quick.Overlay.IsAuto);
            var told = quick.Fight.Inputs.Where(i => i.Action == InputAction.SetAuto).Select(i => (i.UnitSlot, i.TargetSlot)).ToArray();
            CollectionAssert.AllItemsAreUnique(told, "nothing is told twice");
        }

        /// <summary>A picture that takes long is not a finger that rests, nor a second flick that came too late.</summary>
        [TestCase(.3f), TestCase(.45f), TestCase(1f)]
        public void ASlowPictureChangesNoGesture(float frame)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            desk.Rest(.1f);
            var card = desk.BoxOf("Card 1");
            desk.Overlay.Gestures.Down(1, card.MiddleX, card.MiddleY);
            desk.Picture(frame);
            Assert.AreEqual((PlaceKind.None, Hold.None), (desk.Overlay.Hands.Reading.Kind, desk.Fight.Clock.Holds), "nobody rested");
            desk.Overlay.Gestures.Up(1, card.MiddleX, card.MiddleY);
            desk.Rest(1);
            Assert.AreEqual(InputAction.Skill, desk.Fight.Inputs.Single().Action);

            var unit = desk.Fight.State.Units[1];
            unit.Gauge.Milli = 220_000;
            Flick(desk, "Card 2");
            desk.Picture(frame);
            Flick(desk, "Card 2");
            desk.Rest(1.5f);
            Assert.AreEqual(InputAction.TrueArts, desk.Fight.Inputs.Last().Action);
        }

        /// <summary>Two taps on one unit before the sim has seen the first: the sim gets one, and never has to say no.</summary>
        [Test]
        public void TheSecondOneInTheSameTickWaits()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var said = Rejections(desk);
            desk.Rest(.1f);
            Tap(desk, "Card 1");
            Tap(desk, "Item 1");
            Assert.IsTrue(desk.Overlay.Hands.Waits(0));
            var tick = desk.Fight.State.Tick;
            desk.Until(() => desk.Fight.State.Tick > tick);
            Assert.AreEqual(InputAction.Skill, desk.Fight.Inputs.Single().Action);
            desk.Rest(3);
            Assert.IsEmpty(said);
        }

        /// <summary>One tap waits for each unit. The one that has to go says so.</summary>
        [Test]
        public void ATapThatIsReplacedShakes()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var refused = new List<TouchPlace>();
            desk.Overlay.Hands.Refused += (place, _) => refused.Add(place);
            desk.Rest(.1f);
            Tap(desk, "Card 1");
            Tap(desk, "Item 1");
            Assert.IsEmpty(refused);
            Tap(desk, "Item 1");
            Assert.IsEmpty(refused, "the same one once more is no other one");
            Tap(desk, "Item 5");
            CollectionAssert.AreEqual(new[] { new TouchPlace(PlaceKind.Item, 0, 0) }, refused);
            desk.Overlay.Draw(.02f);
            Assert.AreNotEqual(0, desk.Group("Item 1").X, "it shakes");
            Assert.AreEqual(0, desk.Group("Item 5").X);
        }

        [Test]
        public void AFingerOverTheLastBlowReadsNothing()
        {
            var desk = new Desk(Fights.Start(1));
            var item = desk.BoxOf("Item 5");
            for (var i = 0; !desk.Fight.IsOver; i++)
            {
                Assert.Less(i, 60 * 1200);
                if (i % 12 == 0) desk.Overlay.Gestures.CancelAll();
                if (i % 12 == 0) desk.Overlay.Gestures.Down(1, item.MiddleX, item.MiddleY);
                desk.Picture();
            }
            for (var i = 0; i < 120; i++)
            {
                desk.Picture();
                Assert.AreEqual((PlaceKind.None, Hold.None), (desk.Overlay.Hands.Reading.Kind, desk.Fight.Clock.Holds));
                Assert.IsFalse(desk.Overlay.Sheet.Groups.Any(g => g.Id == "Reading"));
            }
        }

        [Test]
        public void ADragThatThePhoneCancelsIsOver()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var item = desk.BoxOf("Item 1");
            var card = desk.BoxOf("Card 1");
            desk.Overlay.Gestures.Down(1, item.MiddleX, item.MiddleY);
            desk.Overlay.Gestures.Move(1, card.MiddleX, card.MiddleY);
            desk.Picture();
            Assert.IsTrue(desk.Group("Hand").On && desk.Group("Column 1").On);
            desk.Overlay.Gestures.Cancel(1);
            Assert.AreEqual(PlaceKind.None, desk.Overlay.Hands.Dragged.Kind);
            desk.Rest(1);
            Assert.IsFalse(desk.Group("Hand").On || desk.Group("Column 1").On);
            Assert.AreEqual(0, desk.Overlay.Cards.Max(c => c.Group.Dark), "no card is dark any more");
            Assert.IsEmpty(desk.Fight.Inputs);
        }

        [Test]
        public void StoppedItCountsNoMore()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Rest(5);
            long All() => Enumerable.Range(0, 4).Sum(u => Enumerable.Range(0, Tally.Counts).Sum(c => desk.Overlay.Tally.Of(u, (Count)c)));
            var sum = All();
            Assert.Greater(sum, 0);
            desk.Overlay.Stop();
            for (var i = 0; i < 600; i++) desk.Fight.Pass(Fights.Picture);
            Assert.AreEqual(sum, All());
        }

        /// <summary>From one fight to the next, and after the app was closed: the file is all that is left then.</summary>
        [Test]
        public void TheSpeedStaysFromFightToFight()
        {
            var folder = Path.Combine(TestContext.CurrentContext.WorkDirectory, "speed-" + Guid.NewGuid().ToString("N"));
            var file = Path.Combine(folder, "battle-speed.txt");
            var reports = new List<string>();
            SavedSpeed Phone() => new SavedSpeed(file, reports.Add);
            var desk = new Desk(Fights.Start(1));
            desk.Overlay.Keep(Phone());
            Assert.AreEqual(1, desk.Fight.Clock.Speed, "nothing is saved yet");
            Tap(desk, "Speed");
            Assert.AreEqual(2, desk.Fight.Clock.Speed);

            desk = new Desk(Fights.Start(2));
            desk.Overlay.Keep(Phone());
            desk.Picture();
            Assert.AreEqual((2, "2x"), (desk.Fight.Clock.Speed, desk.Group("Speed")["/Label"].Text));

            // Together nobody's speed counts, and it is not forgotten either.
            var together = new Desk(Fights.Start(2, s => s with { Players = s.Players.Select((p, i) => p with { PlayerSlot = i % 2 }).ToArray() }));
            together.Overlay.Keep(Phone());
            Assert.AreEqual(1, together.Fight.Clock.Speed);
            Assert.AreEqual(2, Phone().Speed);

            // The phone went off in the middle of saving: the new file is whole.
            File.Move(file, file + ".new");
            Assert.AreEqual(2, Phone().Speed);
            Assert.IsEmpty(reports);

            // One that is not there any more, and one that is no number: the first one.
            foreach (var wrong in new[] { "7", "fast", "" })
            {
                File.WriteAllText(file, wrong);
                desk = new Desk(Fights.Start(3));
                desk.Overlay.Keep(Phone());
                Assert.AreEqual(1, desk.Fight.Clock.Speed, wrong);
            }
        }

        [Test]
        public void TogetherTheMenuIsNoPause()
        {
            string Title(Desk desk) => new Pages(desk.Overlay, "x", 5).Paused(desk.Page("paused")).Elements.Single(e => e.Id == "Title").Text!;
            Assert.AreEqual("Paused", Title(new Desk(Fights.Start(1))));
            Assert.AreEqual("Menu", Title(new Desk(Fights.Start(1, s => s with { Players = s.Players.Select((p, i) => p with { PlayerSlot = i % 2 }).ToArray() }))));
        }

        internal static List<BattleEvent> Rejections(Desk desk)
        {
            var said = new List<BattleEvent>();
            desk.Fight.Ticked += () =>
            {
                for (var i = 0; i < desk.Fight.Events.Count; i++)
                    if (desk.Fight.Events[i].Type == BattleEventType.InputRejected) said.Add(desk.Fight.Events[i]);
            };
            return said;
        }

        private static AutoMode[] Modes(Desk desk, int unit) => Enumerable.Range(0, AutoState.Slots).Select(s => desk.Fight.State.Units[unit].Auto[(AutoSlot)s]).ToArray();

        private static void Tap(Desk desk, string id)
        {
            var box = desk.BoxOf(id);
            desk.Overlay.Gestures.Down(9, box.MiddleX, box.MiddleY);
            desk.Overlay.Gestures.Up(9, box.MiddleX, box.MiddleY);
        }

        private static void Flick(Desk desk, string id)
        {
            var box = desk.BoxOf(id);
            desk.Overlay.Gestures.Down(9, box.MiddleX, box.MiddleY);
            desk.Overlay.Gestures.Up(9, box.MiddleX, box.MiddleY - 120);
        }
    }
}
