using System;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>Places and times of what comes and goes, against the recording that docs/REFERENCE_TOUR.md measures (ruling R59).</summary>
    public sealed class MomentTests
    {
        /// <summary>At 163.5 s, on a canvas 1080 wide, from the safe top.</summary>
        [Test]
        public void TheLineBetweenBattlesStandsAtTheTop()
        {
            for (var glass = 0; glass < 3; glass++)
            {
                var desk = new Desk(Fights.Start(1), glass);
                var (top, side) = (desk.Glass.Above, (desk.Glass.Width - 1080) / 2);
                desk.Until(() => desk.Fight.Moment.Kind == MomentKind.Between);
                desk.Rest(1);
                var way = desk.Group("Way");
                Assert.AreEqual(1, way.Alpha);
                Assert.AreEqual(123, way["/Stage"].Box.MiddleY - top, 8);
                Assert.AreEqual(300, way["/Line"].Box.MiddleY - top, 8);
                Assert.AreEqual(300, way["/Mark"].Box.MiddleY - top, 8);
                Assert.AreEqual(357, way["/Count"].Box.MiddleY - top, 8);
                Assert.AreEqual(90, way["/Line"].Box.X - side, 8);
                Assert.AreEqual(993, way["/Line"].Box.Right - side, 8);
                Assert.AreEqual("Battle 2/3", way["/Count"].Text);
                var words = way.Marks.Where(m => m.Kind == PieceKind.Word).ToArray();
                foreach (var word in words) Assert.LessOrEqual(Desk.Width(word.Text, word.Role), word.Box.Width, word.Id);
                foreach (var a in words)
                {
                    Assert.IsTrue(desk.Glass.Safe.Holds(a.Box.X, a.Box.Y) && desk.Glass.Safe.Holds(a.Box.Right, a.Box.Bottom), a.Id);
                    foreach (var b in words) Assert.IsTrue(a == b || a.Box.Within(b.Box) == null, "{0} lies on {1}", a.Id, b.Id);
                }
            }
        }

        /// <summary>First only a band at the top is dark, the field below it goes later.</summary>
        [Test]
        public void TheBandIsDarkBeforeTheField()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Until(() => desk.Group("Way").On && desk.Group("Way").Alpha > .9f);
            var band = desk.Group("Way")["/Band"];
            Assert.IsTrue(band.On);
            Assert.AreEqual((0f, 0f, desk.Glass.Width), (band.Box.X, band.Box.Y, band.Box.Width));
            Assert.Greater(band.Box.Bottom, desk.Group("Way")["/Count"].Box.Bottom);
            Assert.Less(band.Box.Bottom, desk.Glass.Above + 480);
            Assert.Less(desk.Group("Dark").Alpha, .35f, "the field can still be seen");
        }

        /// <summary>At 165 s: the word strikes while the line still stands, in two lines, and the line goes behind it.</summary>
        [Test]
        public void AWordAsksBeforeItShines()
        {
            foreach (var isFree in new[] { true, false })
            {
                var desk = new Desk(Fights.Start(1));
                desk.Until(() => desk.Fight.Moment.LeadsToTheLast);
                var (shone, stood) = (0f, 0f);
                for (var i = 0; i < 60 * 6; i++)
                {
                    if (!isFree) desk.Fight.Flashes.Ask(); // hits take all the light there is
                    desk.Picture();
                    if (desk.Group("Last/1").On) stood += Fights.Picture;
                    if (desk.Group("Last/Light").On) shone += Fights.Picture;
                }
                Assert.Greater(stood, 1, "the word is there in any case");
                Assert.AreEqual(isFree, shone > .2f, "its light only if there is room");
            }
        }

        [Test]
        public void TheLastBattleIsSaidOverTheLine()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Until(() => desk.Fight.Moment.LeadsToTheLast);
            var since = desk.Fight.Moment.Since;
            var isLight = false;
            while (!desk.Group("Last/1").On)
            {
                Assert.IsTrue(desk.Fight.Moment.Kind == MomentKind.Between);
                desk.Picture();
                isLight = !desk.Group("Dark").On;
            }
            Assert.IsTrue(isLight, "the field is light again, and the boss is there");
            Assert.AreEqual(78, desk.Fight.Clock.Time - since, 1.1);
            Assert.AreEqual(1, desk.Group("Way").Alpha, "the line still stands");
            Assert.AreEqual("Battle 3/3", desk.Group("Way")["/Count"].Text);
            // Also on the small glass it does not strike the words of the line.
            for (var glass = 0; glass < 3; glass++)
            {
                var other = new Desk(Fights.Start(1), glass);
                Assert.Greater(other.BoxOf("Last/1").MiddleY - (Desk.Look.Role("battle").Size / 2), other.Group("Way")["/Count"].Box.Bottom - 10, Desk.Glasses[glass].Name);
            }
            desk.Rest(.7f);
            Assert.IsFalse(desk.Group("Way").On);
            // L A S T  and  B A T T L E
            var letters = desk.Overlay.Sheet.Groups.Where(g => g.Id.StartsWith("Last/") && g.On && g.Marks[0].Kind == PieceKind.Word).ToArray();
            Assert.AreEqual("LASTBATTLE", string.Concat(letters.Select(l => l[""].Text)).ToUpperInvariant());
            var rows = letters.GroupBy(l => l.Box.Y).OrderBy(g => g.Key).ToArray();
            CollectionAssert.AreEqual(new[] { 4, 6 }, rows.Select(r => r.Count()));
            Assert.GreaterOrEqual(rows[1].Key - rows[0].Key, 120);
            foreach (var row in rows) Assert.AreEqual(desk.Glass.Width / 2, (row.Min(l => l.Box.X) + row.Max(l => l.Box.Right)) / 2, 2, "each line in the middle");
        }

        /// <summary>Violet for more than 7 seconds at the higher level, red at the first, and a cut-in of somebody else does not end it.</summary>
        [Test]
        public void TheCardBurnsAfterItsArts()
        {
            foreach (var (level, tint) in new[] { (1, "danger"), (2, "magic") })
            {
                var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
                var unit = desk.Fight.State.Units[0];
                desk.Rest(.1f);
                var burn = desk.Group("Card 1")["/Burn"];
                Assert.IsFalse(burn.On);
                unit.Gauge.Milli = level * 100_000 + 20_000;
                var card = desk.BoxOf("Card 1");
                for (var i = 0; i < level; i++)
                {
                    desk.Overlay.Gestures.Down(1, card.MiddleX, card.MiddleY);
                    desk.Overlay.Gestures.Up(1, card.MiddleX, card.MiddleY - 100);
                }
                desk.Until(() => burn.On);
                desk.Until(() => unit.Action.Phase != ActionPhase.Performing);
                desk.Fight.Clock.Set(Hold.CutIn, true);
                desk.Rest(1.6f);
                Assert.IsTrue(burn.On);
                desk.Fight.Clock.Set(Hold.CutIn, false);
                desk.Rest(5.2f);
                Assert.IsTrue(burn.On && burn.Alpha > .4f, tint);
                Assert.AreEqual(tint, burn.Tint);
                Assert.IsFalse(desk.Group("Card 1")["/Flare"].On, "the face can be seen again");
                desk.Rest(1);
                Assert.IsFalse(burn.On);
            }
        }

        /// <summary>What the player stops himself, a pause or a text, stops the burning too.</summary>
        [TestCase(Hold.Player), TestCase(Hold.Reading)]
        public void ABurningCardWaitsInAPause(Hold hold)
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var unit = desk.Fight.State.Units[0];
            desk.Rest(.1f);
            unit.Gauge.Milli = 120_000;
            var card = desk.BoxOf("Card 1");
            desk.Overlay.Gestures.Down(1, card.MiddleX, card.MiddleY);
            desk.Overlay.Gestures.Up(1, card.MiddleX, card.MiddleY - 100);
            var burn = desk.Group("Card 1")["/Burn"];
            desk.Until(() => burn.On);
            desk.Until(() => unit.Action.Phase != ActionPhase.Performing);
            desk.Fight.Clock.Set(hold, true);
            desk.Rest(20);
            Assert.IsTrue(burn.On);
            desk.Fight.Clock.Set(hold, false);
            desk.Rest(6.5f);
            Assert.IsTrue(burn.On, "nothing of its time was lost");
            desk.Rest(1.2f);
            Assert.IsFalse(burn.On);
        }

        /// <summary>The boss is there while the line still stands, and its ring belongs to the same place.</summary>
        [Test]
        public void TheRingWaitsUntilTheLineIsGone()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithALastingBoss));
            var both = 0;
            desk.Until(() => desk.Fight.Moment.LeadsToTheLast);
            while (desk.Fight.Moment.Kind == MomentKind.Between)
            {
                desk.Picture();
                if (!desk.Group("Way").On) continue;
                Assert.IsFalse(desk.Group("Next blow").On);
                if (desk.Overlay.Bosses[0].IsShown) both++;
            }
            Assert.Greater(both, 5, "the strip stands beside the line");
            desk.Picture();
            Assert.IsTrue(desk.Group("Next blow").On);
        }

        [Test]
        public void LowBeginsUnderAQuarter()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            var unit = desk.Fight.State.Units[0];
            unit.Health = (unit.MaxHealth + 3) / 4;
            desk.Overlay.Draw(0);
            Assert.IsFalse(desk.Overlay.Cards[0].IsLow || desk.Group("Card 1")["/Alarm"].On);
            unit.Health = (unit.MaxHealth / 4) - 1;
            desk.Overlay.Draw(0);
            Assert.IsTrue(desk.Overlay.Cards[0].IsLow && desk.Group("Card 1")["/Alarm"].On);
        }

        [Test]
        public void TheRingIsLockedWhileTheBossIsBroken()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Until(() => desk.Overlay.Bosses[0].IsShown);
            var state = desk.Fight.Figures.Single(f => f.IsGiant).Unit.Break;
            (state.IsBroken, state.GaugeStopped, state.Orbs) = (false, false, 3);
            desk.Overlay.Draw(0);
            Assert.AreNotEqual("icon_lock", desk.Group("Next blow")["/Icon"].Picture);
            state.IsBroken = true;
            desk.Overlay.Draw(0);
            Assert.AreEqual((0f, "icon_lock"), (desk.Overlay.Bosses[0].NextBlow, desk.Group("Next blow")["/Icon"].Picture));
        }

        /// <summary>Dark, with the element as its edge, and gone after 0.87 s.</summary>
        [Test]
        public void TheNameOfAnItemStandsShortly()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithoutAuto));
            desk.Rest(.1f);
            var item = desk.BoxOf("Item 1");
            desk.Overlay.Gestures.Down(1, item.MiddleX, item.MiddleY);
            desk.Overlay.Gestures.Up(1, item.MiddleX, item.MiddleY);
            var plate = desk.Group("Used 1.1");
            desk.Until(() => plate.On);
            Assert.AreEqual(("element_" + desk.Overlay.Mine[0].Unit.Config.Element.ToString().ToLowerInvariant(), "well"), (plate[""].Tint, plate["/Dark"].Tint));
            Assert.Less(plate["/Dark"].Box.Width, plate[""].Box.Width);
            var seconds = 0f;
            for (; plate.On && seconds < 5; seconds += Fights.Picture) desk.Picture();
            Assert.AreEqual(.87f, seconds, .05f);
        }

        /// <summary>Element at the left, the name from the left over its bar. A boss as small as its people has one too, beside its strip.</summary>
        [Test]
        public void EnemiesAreNamedOverTheirHeads()
        {
            var desk = new Desk(Fights.Start(1));
            foreach (var tag in desk.Overlay.Tags)
            {
                var g = tag.Group;
                Assert.AreEqual("left", g["/Name"].Align);
                Assert.AreEqual(g["/Bar"].Box.X, g["/Name"].Box.X, 8);
                Assert.LessOrEqual(g["/Element"].Box.X, g["/Bar"].Box.X);
                Assert.LessOrEqual(g["/Element"].Box.MiddleX, g["/Name"].Box.X);
                Assert.AreEqual("element_" + tag.Figure.Unit.Config.Element.ToString().ToLowerInvariant(), g["/Element"].Picture);
            }
            var words = desk.Words;
            Assert.IsTrue(words.IsGiant("en_fire_giant_advanced"));
            Assert.IsFalse(desk.Overlay.Tags.Any(t => t.Figure.IsGiant), "the giant has its strip only");
            var small = Fights.Config.Tables.EnemyTable.All.First(e => e.Kind == Game.Config.EnemyKind.StoryBoss).Id;
            Assert.IsFalse(words.IsGiant(small));
            var order = Fights.Start(1);
            desk = new Desk(new Fight(order.Rules, order.Setup, 1, order.Figures.Select(f => f.IsGiant ? small : f.Id).ToArray(), Fights.Config.Combat.Auto.SoloSpeeds));
            Assert.AreEqual(1, desk.Overlay.Bosses.Count);
            Assert.AreEqual(1, desk.Overlay.Tags.Count(t => t.Figure.IsGiant));
        }

        [Test]
        public void TheSignsOfTheBossBeginInTheMiddle()
        {
            var desk = new Desk(Fights.Start(1));
            Assert.AreEqual(497, desk.Group("Boss")["/Sign 1"].Box.X, 8);
            Assert.GreaterOrEqual(desk.Group("Boss")["/Sign 1"].Box.X, desk.Group("Boss")["/Name"].Box.Right);
        }

        /// <summary>Letter after letter, and the last one is gone 0.65 s after the first began.</summary>
        [Test]
        public void VictoryLeavesLetterByLetter()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Word);
            var letters = Enumerable.Range(1, 7).Select(i => desk.Group("Victory/" + i)).ToArray();
            desk.Until(() => letters.All(l => l.Alpha == 1));
            desk.Until(() => letters[0].Alpha < 1);
            Assert.AreEqual(1, letters[6].Alpha);
            var seconds = 0f;
            var between = 0;
            while (letters.Any(l => l.On && l.Alpha > 0))
            {
                Assert.Less(seconds, 3);
                desk.Picture();
                seconds += Fights.Picture;
                if (letters[0].Alpha == 0 && letters[6].Alpha == 1) between++;
                for (var i = 1; i < 7; i++) Assert.LessOrEqual(letters[i - 1].Alpha, letters[i].Alpha);
            }
            Assert.AreEqual(.65f, seconds, .05f);
            Assert.Greater(between, 5, "the first is gone long before the last begins");
        }
    }
}
