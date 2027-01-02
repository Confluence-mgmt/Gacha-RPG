using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using Game.UiKit.Tests;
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

        /// <summary>T-274: both stand in the sky, over every head. So the line goes just before the word strikes; before that the word lay over the fighters, where the line left room.</summary>
        [Test]
        public void TheLastBattleIsSaidWhenTheLineIsGone()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Until(() => desk.Fight.Moment.LeadsToTheLast);
            var since = desk.Fight.Moment.Since;
            var (isLight, stood) = (false, 0f);
            while (!desk.Group("Last/1").On)
            {
                if (desk.Fight.Clock.Time - since < 71) stood = desk.Group("Way").Alpha;
                Assert.IsTrue(desk.Fight.Moment.Kind == MomentKind.Between);
                desk.Picture();
                isLight = !desk.Group("Dark").On;
            }
            Assert.IsTrue(isLight, "the field is light again, and the boss is there");
            Assert.AreEqual(78, desk.Fight.Clock.Time - since, 1.1);
            Assert.AreEqual(1, stood, "the line stood until just now");
            Assert.AreEqual(0, desk.Group("Way").Alpha, .1f, "and not under the word");
            Assert.AreEqual("Battle 3/3", desk.Group("Way")["/Count"].Text);
            desk.Rest(.7f);
            Assert.IsFalse(desk.Group("Way").On);
            // L A S T  and  B A T T L E
            var letters = desk.Overlay.Sheet.Groups.Where(g => g.Id.StartsWith("Last/") && g.On && g.Marks[0].Kind == PieceKind.Word).ToArray();
            Assert.AreEqual("LASTBATTLE", string.Concat(letters.Select(l => l[""].Text)).ToUpperInvariant());
            // One line, as wide as in the recording (T-274): two small lines on a flat bar were the weakest moment of the change.
            Assert.AreEqual(1, letters.Select(l => l.Box.Y).Distinct().Count());
            IsAsWideAsItShould(desk, letters);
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
            // Nor beside the large word, which stands in the same sky (T-274).
            while (desk.Group("Last/1").On)
            {
                Assert.IsFalse(desk.Group("Next blow").On);
                desk.Picture();
            }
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

        /// <summary>80 to 85 % of a phone across, in the middle. On a tablet, which is wider than high, as large as on a wide phone. Where the sky is low the letters are lower, and the word is as wide.</summary>
        private static void IsAsWideAsItShould(Desk desk, Group[] letters)
        {
            float Half(Group l) => Letters.Width(l[""].Text, Desk.Look.Role(l[""].Role)) * l.Scale / 2;
            float left = letters.Min(l => l.Box.MiddleX + l.X - Half(l)), right = letters.Max(l => l.Box.MiddleX + l.X + Half(l));
            Assert.AreEqual(desk.Glass.Width / 2, (left + right) / 2, 2, "in the middle");
            if (desk.Glass.Width <= 1080) Assert.That((right - left) / desk.Glass.Width, Is.InRange(.8f, .85f));
            else Assert.AreEqual(1180, right - left, 2);
            // No letter lies on another one, and all gaps are alike.
            Assert.AreEqual(1, letters.Select(l => l.Scale).Distinct().Count());
        }

        /// <summary>T-274: all letters stand within .6 s, as large as in the recording, without a bar behind them, for 1.2 s.</summary>
        [Test]
        public void VictoryFillsTheGlass([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1), glass);
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Word);
            var letters = Enumerable.Range(1, 7).Select(i => desk.Group("Victory/" + i)).ToArray();
            var comes = 0f;
            var early = 0;
            float[] X() => letters.Select(l => l.X).ToArray();
            var before = Enumerable.Repeat(float.NaN, 7).ToArray();
            while (letters.Any(l => l.Alpha < 1) || !X().SequenceEqual(before))
            {
                before = X();
                Assert.Less(comes, 1);
                desk.Picture();
                comes += Fights.Picture;
                if (letters[0].X == before[0] && letters[6].Alpha == 0) early++;
            }
            Assert.LessOrEqual(comes, .68f); // .6 s, and two pictures more: only the one after shows that nothing has moved, and time goes in steps of a picture
            Assert.Greater(early, 0, "one by one");
            desk.Rest(1);
            IsAsWideAsItShould(desk, letters);
            Assert.AreEqual(0, desk.Group("Victory/Band").Alpha);
            var stands = 1f;
            while (letters[0].Alpha == 1)
            {
                desk.Picture();
                stands += Fights.Picture;
            }
            Assert.AreEqual(1.2f, stands, .1f);
        }

        /// <summary>Both are red and both say something, so the word waits for a cut-in: one that runs when it is due, and one that comes before anybody could read it. Who has read it does not see it twice.</summary>
        [Test]
        public void TheLastBattleWaitsForACutIn([Values(-.2f, .3f, 1.2f)] float comes)
        {
            var desk = new Desk(Fights.Start(1));
            desk.Until(() => desk.Fight.Moment.LeadsToTheLast);
            var due = desk.Fight.Moment.Since + 78 + comes * 30;
            desk.Until(() => desk.Fight.Clock.Time >= due);
            Assert.AreEqual(comes > 0, desk.Group("Last/1").On);
            desk.Fight.Clock.Set(Hold.CutIn, true);
            for (var i = 0; i < 90; i++)
            {
                desk.Picture();
                Assert.IsFalse(desk.Overlay.Sheet.Groups.Any(g => g.On && g.Id.StartsWith("Last/", StringComparison.Ordinal)), "nothing of it over the cut-in");
            }
            desk.Fight.Clock.Set(Hold.CutIn, false);
            var stood = 0f;
            for (var i = 0; i < 60 * 3; i++)
            {
                desk.Picture();
                if (desk.Group("Last/1").On) stood += Fights.Picture;
            }
            if (comes < 1) Assert.That(stood, Is.InRange(1.25f, 1.6f), "all of it, from the beginning");
            else Assert.AreEqual(0, stood, "he has read it");
        }

        /// <summary>
        /// With a cut-in every half second it came after 22 s, and the ring and the Arts Chain waited for its place as long. It stands whole within 3 s of the battle, or it is dropped.
        /// </summary>
        [Test]
        public void TheLastBattleIsNotSaidLate()
        {
            var desk = new Desk(Fights.Start(1, Fights.WithALastingBoss));
            desk.Until(() => desk.Fight.Moment.LeadsToTheLast);
            var begins = desk.Fight.Moment.Since + BattleView.Moment.BetweenTicks;
            bool IsWord() => desk.Overlay.Sheet.Groups.Any(g => g.On && g.Id.StartsWith("Last/", StringComparison.Ordinal));
            var (cuts, ring) = (0, false);
            for (var next = begins - 12; desk.Fight.Clock.Time < begins + 240; next = desk.Fight.Clock.Time + 15)
            {
                desk.Until(() => desk.Fight.Clock.Time >= next);
                desk.Fight.Clock.Set(Hold.CutIn, true);
                for (var i = 0; i < 12; i++) desk.Picture();
                Assert.IsFalse(IsWord());
                desk.Fight.Clock.Set(Hold.CutIn, false);
                cuts++;
                ring |= desk.Group("Next blow").On;
            }
            Assert.Greater(cuts, 10);
            Assert.IsTrue(ring, "the ring does not wait for a word that will not come");
            for (var i = 0; i < 60 * 5; i++)
            {
                desk.Picture();
                Assert.IsFalse(IsWord(), "nor when it is quiet again, " + (desk.Fight.Clock.Time - begins) / 30 + " s after the start");
            }
        }

        /// <summary>The last gate of light knows where the word stands now, and not where it was made: in the sky, on every glass.</summary>
        [Test]
        public void TheGateKnowsThePlaceOfTheWord([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1), glass);
            desk.Until(() => desk.Group("Last/1").On);
            desk.Rest(.45f);
            var band = desk.Group("Last/Band");
            var (drawn, half) = (band.Marks[0].Box, band.Marks[0].Box.Height / 2 - 30);
            float Hides(float y) => desk.Fight.Gate.Hides(LightSheet.Words, new LightBox(60, y - half, desk.Glass.Width - 60, y + half));
            Assert.Greater(Math.Abs(band.Y), drawn.Height, "it is far from where it was made");
            Assert.Greater(Hides(drawn.MiddleY + band.Y), .5f, "there it is");
            Assert.Less(Hides(drawn.MiddleY), .05f, "and there it is not");
        }

        /// <summary>The rays, the rings and the light of a victory come out of its word, wherever in the sky that stands.</summary>
        [Test]
        public void TheLightOfAVictoryGoesWithItsWord([Values(0, 1, 2)] int glass)
        {
            var desk = new Desk(Fights.Start(1), glass);
            desk.Until(() => desk.Overlay.End.Phase == EndPhase.Word);
            desk.Rest(.9f);
            var word = desk.Group("Victory/4");
            var middle = word.Box.MiddleY + word.Y;
            Assert.Greater(Math.Abs(word.Y), 150);
            var lights = desk.Overlay.Sheet.Groups.Where(g => g.On && (g.Id.StartsWith("Victory/Ray", StringComparison.Ordinal) || g.Id.StartsWith("Victory/Ring", StringComparison.Ordinal) || g.Id == "Victory/Heart")).ToArray();
            Assert.GreaterOrEqual(lights.Length, 10);
            foreach (var light in lights) Assert.AreEqual(middle, light.Box.MiddleY + light.Y, 12, light.Id);
        }

        /// <summary>T-274: it goes out in rays that grow, and the last gate of light knows each of them.</summary>
        [Test]
        public void TheLastBattleBursts()
        {
            var desk = new Desk(Fights.Start(1));
            desk.Until(() => desk.Group("Last/1").On);
            var rays = Enumerable.Range(1, 10).Select(i => desk.Group("Last/Ray " + i)).ToArray();
            var (stood, shone, largest, held, told) = (0f, 0f, 0f, desk.Fight.Gate.Held, new HashSet<string>());
            while (desk.Group("Last/1").On)
            {
                if (rays[0].On)
                {
                    shone += Fights.Picture;
                    Assert.GreaterOrEqual(rays[0].Scale, largest);
                    largest = rays[0].Scale;
                    foreach (var ray in rays.Where(r => r.Alpha > .4f))
                    {
                        // In its middle and turned as it is. The gate has 18 places across, and a thin ray can lie between two of them. Where the band of the word lies that one is told too.
                        var far = ray.Marks[0].Box.Height * ray.Scale * .6f;
                        float x = ray.Box.MiddleX + ray.X - (float)Math.Sin(ray.Turn * Math.PI / 180) * far, y = ray.Box.MiddleY + ray.Y - (float)Math.Cos(ray.Turn * Math.PI / 180) * far;
                        var band = desk.Group("Last/Band");
                        if (x < 60 || x > desk.Glass.Width - 60 || y < 60 || y > desk.Field.FieldHeight - 60 || Math.Abs(y - band.Box.MiddleY - band.Y) < band.Marks[0].Box.Height / 2 + 60) continue;
                        Assert.Greater(desk.Fight.Gate.Hides(LightSheet.Words, new LightBox(x - 75, y - 75, x + 75, y + 75)), .1f, ray.Id + " is not told to the gate");
                        told.Add(ray.Id);
                    }
                }
                stood += Fights.Picture;
                desk.Picture();
            }
            Assert.That(stood, Is.InRange(1.25f, 1.6f));
            Assert.That(shone, Is.InRange(.25f, .4f));
            Assert.GreaterOrEqual(told.Count, 6, "those that lie across are under the band");
            var stays = 0f;
            for (; rays.Any(r => r.On) && stays < 2; stays += Fights.Picture) desk.Picture();
            Assert.LessOrEqual(stays, .05f, "the rays are gone with the word");
        }

        /// <summary>It trembles for a moment when it has struck. Who wants less shaking sees it stand still (spec 14.4).</summary>
        [Test]
        public void WhoWantsLessShakingSeesNoTrembling([Values] bool isStill)
        {
            var desk = new Desk(Fights.Start(1));
            desk.Overlay.IsStill = isStill;
            desk.Until(() => desk.Group("Last/1").On);
            desk.Rest(.2f); // it has struck
            var (least, most) = (float.MaxValue, float.MinValue);
            for (var i = 0; i < 20; i++)
            {
                desk.Picture();
                (least, most) = (Math.Min(least, desk.Group("Last/1").Y), Math.Max(most, desk.Group("Last/1").Y));
            }
            if (isStill) Assert.AreEqual(0, most - least, .01f);
            else Assert.Greater(most - least, 5);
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
