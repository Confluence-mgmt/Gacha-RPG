using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.UiKit;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Results.Tests
{
    /// <summary>T-223: the chests of the drops as they move, moment by moment, and the way on after a defeat.</summary>
    public sealed class ChestTests
    {
        private const float One = PaperMenu.Picture;

        /// <summary>So long it took before this show: then all chests opened at once.</summary>
        private static float Before(int chests) => 600 + (chests - 1) * 90 + 260 + 1200;

        private static DropThing Thing(string id, int count = 2, DropKind kind = DropKind.Material) => new DropThing { Kind = kind, Id = id, Count = count };

        private static ChestShow Show(int own, int luck = 0, int rare = 0, bool calm = false, bool still = false)
        {
            string[] ids = { "gold", "xp_big", "enhance_small", "boost_hp", "xp_fire" };
            (DropThing, Box, bool)[] Row(int many, float y, int rares) => Enumerable.Range(0, many)
                .Select(i => (i < rares ? Thing("eq_yoke_hammer", 1, DropKind.Equipment) : Thing(ids[i % 5]), new Box(88 + 184 * (i % 5), y + 184 * (i / 5), 168, 168), i < rares)).ToArray();
            return new ChestShow(UiKit.Tests.KitFiles.Plain(), Row(own, 608, rare), Row(luck, 1256, 0), ids.Select((id, i) => (id, new Box(324 + 154 * i, 1908, 84, 84))).ToArray(), calm, still);
        }

        private static ChestSpot SpotOf(ChestShow show, string id) => show.Spots.Single(s => s.Id == id);

        [Test]
        public void ChestsBounceAndFlash()
        {
            var show = Show(5);
            for (var i = 1; i < 5; i++) Assert.AreEqual(100, show.FallsAt(i) - show.FallsAt(i - 1), .01f, "a tenth of a second apart");
            var body = SpotOf(show, "Drop/0/Chest");
            var feet = new List<(float At, float Foot, float Wide, float Tall)>();
            while (show.Now < show.OpensAt(0) - 200)
            {
                show.Advance(5);
                if (body.Alpha > 0) feet.Add((show.Now, body.Box.Bottom, body.Box.Width, body.Box.Height));
            }
            var lands = show.FallsAt(0) + ChestShow.FallMs;
            var ground = feet[feet.Count - 1].Foot;
            // It falls faster and faster.
            var falling = feet.Where(f => f.At < lands).ToArray();
            Assert.Greater(ground - falling[0].Foot, 200);
            Assert.Greater(falling[falling.Length - 1].Foot - falling[falling.Length - 2].Foot, 3 * (falling[1].Foot - falling[0].Foot));
            // Flat under its weight, one small hop, and then it stands.
            Assert.IsTrue(feet.Any(f => f.At >= lands && f.At < lands + 40 && f.Wide > f.Tall * 1.3f), "it is flat where it lands");
            Assert.That(feet.Where(f => f.At > lands + 80).Max(f => ground - f.Foot), Is.InRange(10, 40), "it hops");
            Assert.That(feet[feet.Count - 1].Wide / feet[feet.Count - 1].Tall, Is.EqualTo(1).Within(.02f));
            Assert.IsTrue(feet.Where(f => f.At >= lands).All(f => f.Foot <= ground + .5f), "nothing sinks into the ground");

            // It ducks before it opens, and then there are the flash, the open chest and the card, in this order.
            var flash = SpotOf(show, "Drop/0/Flash");
            var ducks = false;
            while (show.Now < show.OpensAt(0))
            {
                Assert.AreEqual("chest_closed", body.Picture);
                Assert.AreEqual(0, flash.Alpha);
                ducks |= body.Box.Width > body.Box.Height * 1.2f;
                show.Advance(5);
            }
            Assert.IsTrue(ducks);
            var (brightest, since) = (0f, show.Now);
            while (show.Now < since + 100)
            {
                brightest = Math.Max(brightest, flash.Alpha);
                show.Advance(5);
            }
            Assert.AreEqual("icon_chest", body.Picture);
            Assert.Greater(brightest, .6f);
            show.Advance(400);
            Assert.Less(flash.Alpha, .05f, "a small flash, and it is gone");
            Assert.AreEqual(0, body.Alpha);
            Assert.IsTrue(show.IsShown(0));
            Assert.AreEqual(168, SpotOf(show, "Drop/0").Box.Width, 1, "the card stands as it will stand");
        }

        /// <summary>The larger the drop, the more is at stake: also then nobody waits longer than before for what was in the chests, and what is counted has arrived by then if nothing rare was there.</summary>
        [Test]
        public void NothingWaitsLonger()
        {
            for (var own = 0; own <= 15; own++)
                for (var luck = 0; luck <= 10; luck += 2)
                    for (var rare = 0; rare <= Math.Min(own, 15); rare += 3)
                    {
                        if (own + luck == 0) continue;
                        var show = Show(own, luck, rare);
                        var what = $"{own} and {luck}, {rare} rare";
                        var by = Before(Math.Max(own, luck));
                        for (var i = 0; i < show.Chests; i++)
                        {
                            Assert.GreaterOrEqual(show.OpensAt(i), show.LastLandsAt, what + ": the last one stands first");
                            Assert.LessOrEqual(show.OpensAt(i), by, what);
                        }
                        show.Advance(by);
                        for (var i = 0; i < show.Chests; i++) Assert.IsTrue(show.IsShown(i), what + ": chest " + i);
                        if (rare == 0)
                            for (var f = 0; f < show.FlightCount; f++) Assert.LessOrEqual(show.FliesAt(f) + ChestShow.FlyMs, by, what);
                        show.Advance(2500);
                        Assert.IsTrue(show.Over, what + " has an end");
                    }
        }

        [Test]
        public void WhatIsRareWaitsAndShinesLonger()
        {
            var show = Show(5, 0, 1);
            var last = Enumerable.Range(1, 4).Max(show.OpensAt);
            Assert.IsTrue(show.IsRare(0));
            Assert.GreaterOrEqual(show.OpensAt(0) - last, 400, "its moment is its own");
            ChestSpot rays = SpotOf(show, "Drop/0/Rays"), glow = SpotOf(show, "Drop/0/Glow"), common = SpotOf(show, "Drop/1/Glow");
            var trembles = new HashSet<float>();
            var (shines, other, before, largest, middle) = (0f, 0f, 0f, 0f, 0f);
            var card = SpotOf(show, "Drop/0");
            while (!show.Over)
            {
                show.Advance(5);
                if (glow.Alpha > .1f) shines += 5;
                largest = Math.Max(largest, show.Now > show.OpensAt(0) ? card.Box.Width : 0);
                if (show.Now > show.OpensAt(0) + 600 && middle == 0) middle = card.Box.MiddleX;
                if (show.Now < show.OpensAt(0)) Assert.IsTrue(Enumerable.Range(0, show.FlightCount).All(f => show.FliesAt(f) + ChestShow.FlyMs < show.OpensAt(0)), "what is common has been collected");
                if (SpotOf(show, "Drop/1/Flash").Alpha > .1f) other += 5;
                if (show.Now < show.OpensAt(0) && show.Now > show.OpensAt(0) - 400) trembles.Add(Math.Sign(SpotOf(show, "Drop/0/Chest").Turn));
                if (show.Now < show.OpensAt(0)) before = Math.Max(before, glow.Alpha);
                Assert.AreEqual(0, common.Alpha);
            }
            Assert.Greater(before, .3f, "it glows before it opens");
            Assert.AreEqual(2, trembles.Count(t => t != 0), "to both sides");
            Assert.Greater(largest, 1.6f * 168, "it stands large before all others");
            Assert.AreEqual(540, middle, 1, "in the middle");
            Assert.AreEqual(168, card.Box.Width, .1f, "and then in its place");
            Assert.AreEqual(0, SpotOf(show, "Dim").Alpha, .01f);
            Assert.Greater(shines, 2.5f * other);
            Assert.AreEqual(0, rays.Alpha, .01f);
        }

        [Test]
        public void TheyFlyInABowAndTheCounterCounts()
        {
            var show = Show(5);
            Assert.AreEqual(5, show.FlightCount);
            for (var i = 1; i < 5; i++) Assert.AreEqual(50, show.FliesAt(i) - show.FliesAt(i - 1), .01f);
            while (show.Now < show.FliesAt(0)) show.Advance(5);
            var way = new List<Box>();
            while (show.Now < show.FliesAt(0) + ChestShow.FlyMs - 6)
            {
                Assert.AreEqual(0, show.Arrived(0));
                show.Advance(5);
                way.Add(show.FlightAt(0));
            }
            Box a = way[0], b = way[way.Count - 1];
            float length = (float)Math.Sqrt(Math.Pow(b.MiddleX - a.MiddleX, 2) + Math.Pow(b.MiddleY - a.MiddleY, 2));
            var bow = way.Max(p => Math.Abs((b.MiddleX - a.MiddleX) * (a.MiddleY - p.MiddleY) - (a.MiddleX - p.MiddleX) * (b.MiddleY - a.MiddleY)) / length);
            Assert.Greater(bow, 60, "so far from the straight way");
            Assert.AreEqual(366, b.MiddleX, 45, "one picture before it is there, and it is at its fastest");
            Assert.Less(b.Width, a.Width);
            var light = SpotOf(show, "Total/gold/Light");
            Assert.AreEqual(0, light.Alpha);
            var seen = new List<long>();
            var brightest = 0f;
            while (!show.Over)
            {
                show.Advance(20);
                seen.Add(show.Arrived(0));
                brightest = Math.Max(brightest, light.Alpha);
            }
            Assert.Greater(brightest, .5f);
            Assert.AreEqual(2, seen[seen.Count - 1]);
            CollectionAssert.IsOrdered(seen);
        }

        /// <summary>Everything that came is counted, also when there is no time for each to fly alone.</summary>
        [Test]
        public void NothingIsLostOnTheWay()
        {
            for (var own = 1; own <= 15; own++)
                for (var luck = 0; luck <= 10; luck++)
                {
                    var show = Show(own, luck, own > 3 ? 1 : 0);
                    while (!show.Over) show.Advance(One);
                    var all = Enumerable.Range(0, 5).Sum(show.Arrived);
                    Assert.AreEqual(2 * (own + luck - (own > 3 ? 1 : 0)), all, $"{own} and {luck}");
                }
        }

        /// <summary>Ruling R85, and the picture of an eye that knows nothing of the gate: at most three flashes in a second for all but a small area, on dark and on bright grounds. In truth hardly any place has more than one.</summary>
        [Test]
        public void TheLightHolds([Values(1000f / 60, 1000f / 30, 90)] float picture)
        {
            foreach (var (own, luck, rare) in new[] { (1, 0, 0), (1, 1, 1), (5, 2, 0), (7, 3, 2), (15, 10, 0), (15, 10, 5), (15, 10, 15) })
            {
                var show = Show(own, luck, rare);
                var eye = new Eye();
                while (!show.Over)
                {
                    show.Advance(picture);
                    eye.Look(show.Now, show.Spots);
                }
                Assert.AreEqual(0, eye.AreaWithMoreThan(3), $"{own}, {luck}, {rare}");
                Assert.Less(eye.AreaWithMoreThan(2), FlashGuard.Area, $"{own}, {luck}, {rare}");
                Assert.Less(eye.Most, .5f, "so much of the page is bright at once at most");
            }
        }

        /// <summary>
        /// The show is planned so well that the gate never has to say no, and then no film of it can tell whether it is there. So here is light that somebody made up to get past it: large, in and against each other's beat.
        /// Without the gate most of the page flashes more often than ruling R85 allows; through it none of it does.
        /// </summary>
        [Test]
        public void TheGateHoldsLightAtItsWorst([Values(70, 110, 150)] int beat)
        {
            var lights = Enumerable.Range(0, 4).Select(i => ChestSpot.LightOf("Strobe " + i)).ToArray();
            var gate = new ChestLight(lights);
            Eye came = new Eye(), wanted = new Eye();
            var bare = Enumerable.Range(0, 4).Select(i => ChestSpot.LightOf("Strobe " + i)).ToArray();
            var changes = 0;
            for (var now = 0f; now < 4000; now += One)
            {
                gate.Pass(One);
                for (var i = 0; i < 4; i++)
                {
                    var alpha = (int)((now + i * beat / 2) / beat) % 2 == 0 ? .95f : 0;
                    var box = new Box(-60 + 300 * (i % 2), 300 + 700 * (i / 2), 900, 900);
                    lights[i].Want(box, alpha);
                    bare[i].Want(box, alpha);
                }
                var before = lights[0].Alpha;
                gate.Show();
                if (lights[0].Alpha != before) changes++;
                came.Look(now, lights);
                wanted.Look(now, bare, true);
            }
            Assert.Greater(wanted.AreaWithMoreThan(3), 130_000, "so this asks for something");
            Assert.Less(came.AreaWithMoreThan(3), 130_000, "the large area of WCAG");
            Assert.Greater(changes, 2, "and it is no wall");
        }

        [Test]
        public void WhoeverWantsItCalmGetsNoFlash()
        {
            var show = Show(5, 2, 1, true, true);
            while (!show.Over)
            {
                show.Advance(One);
                foreach (var s in show.Spots)
                {
                    if (s.IsLight && s.Id != "Dim") Assert.LessOrEqual(s.Alpha, .3f, s.Id);
                    Assert.AreEqual(0, s.Turn);
                    if (s.Id.EndsWith("/Chest", StringComparison.Ordinal) && s.Alpha > 0) Assert.AreEqual(s.Box.Width, s.Box.Height, .01f);
                }
            }
        }

        [Test]
        public void ItLeavesNoGarbage()
        {
            long made = 0;
            for (var round = 0; round < 2; round++) // the first one is compiled
            {
                var show = Show(15, 10, 3);
                made = 0;
                while (!show.Over)
                {
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    show.Advance(One);
                    made += GC.GetAllocatedBytesForCurrentThread() - before;
                }
            }
            Assert.AreEqual(0, made);
        }

        /// <summary>On the page: the words come when the cards stand, the sums count up, and a tap has everything there at once.</summary>
        [Test]
        public void ThePageFollowsTheShow()
        {
            using var at = new Stand();
            at.ToTheDrops();
            var page = (DropsPage)at.Menu.Desk.Page!;
            var built = at.Menu.Opened.Count;
            string Total() => at.Menu.Part("Total/xp_big").Text!;
            var (start, seen) = (Total(), new HashSet<string>());
            Assert.AreEqual("", at.Menu.Part("Count/Drop/0").Text);
            while (page.Now != null)
            {
                at.Menu.Pass(One);
                if (page.Now == null) break;
                seen.Add(Total());
                Assert.AreEqual(built, at.Menu.Opened.Count, "nothing is built anew while it runs");
                if (page.Now.IsInPlace(0) && !page.Now.Covers) Assert.AreEqual("x800", at.Menu.Part("Count/Drop/0").Text);
            }
            Assert.Greater(seen.Count, 2, "it counts up from " + start + ": " + string.Join(", ", seen));
            Assert.AreEqual("x39", Total());
            Assert.AreEqual("x800", at.Menu.Part("Drop/0/Count").Text);
            Assert.AreEqual(built + 1, at.Menu.Opened.Count);
        }

        /// <summary>The hammer is rare: it says its name alone, and every word is back after it.</summary>
        [Test]
        public void ARareThingSaysItsName()
        {
            using var at = new Stand();
            at.ToTheDrops();
            var page = (DropsPage)at.Menu.Desk.Page!;
            var said = 0;
            var card = SpotOf(page.Now!, "Drop/2");
            while (page.Now != null)
            {
                at.Menu.Pass(One);
                if (page.Now == null) break;
                if (SpotOf(page.Now, "Drop/2").Alpha > 0 && !page.Now.IsInPlace(2)) Assert.AreEqual("", at.Menu.Part("Count/Drop/1").Text, "no count of another card lies over it, from its first picture to its last");
                if (page.Now.Large < 0) continue;
                said++;
                Assert.Less(card.Box.Bottom, at.Menu.Place("Rare/2").Y + 40, "the name stands under it, and not on it");
                Assert.AreEqual(PaperMenu.Words.Name("item.eq_yoke_hammer"), at.Menu.Part("Rare/2").Text);
                Assert.AreEqual("", at.Menu.Part("Count/Drop/0").Text);
            }
            Assert.Greater(said * One, 500, "long enough to read it");
            Assert.AreEqual("x1", at.Menu.Part("Drop/2/Count").Text);
            Assert.AreEqual("item_yoke_hammer", at.Menu.Part("Drop/2/Icon").Art, "a hammer, and no sword");
            at.Menu.Pass(300);
            Assert.IsTrue(at.Menu.Tap("Drop/2"));
            at.Menu.Pass(300);
            Assert.AreEqual(PaperMenu.Words.Name("item.eq_yoke_hammer"), at.Menu.Part("Box").Text);
            Assert.IsTrue(at.Menu.Has("Drop/2/Edge"));
        }

        [Test]
        public void OneTapSkipsAllOfIt([Values(50, 400, 1000, 1300, 1700)] int after)
        {
            using var at = new Stand();
            at.ToTheDrops();
            at.Menu.Pass(after);
            Assert.IsNotNull(((DropsPage)at.Menu.Desk.Page!).Now);
            Assert.IsTrue(at.Menu.Tap(AfterPage.Anywhere + "/Up"));
            Assert.IsNull(((DropsPage)at.Menu.Desk.Page!).Now);
            Assert.AreEqual("x39", at.Menu.Part("Total/xp_big").Text);
            Assert.IsTrue(at.Menu.Has("Drop/2") && at.Menu.Has("Luck/0"));
            at.Menu.Pass(200);
            Assert.IsTrue(at.Menu.Tap("Drop/0"), "and then each of them says its name");
        }

        /// <summary>A hero and crystals are as rare as the best equipment. What lies in many chests is not.</summary>
        [Test]
        public void WhatCountsAsRare()
        {
            using var at = new Stand();
            at.Calls.Own = new[] { Thing("gold", 800, DropKind.Currency), Thing("crystals", 5, DropKind.Currency), Thing("u02", 1, DropKind.Unit), Thing("eq_yoke_hammer", 1, DropKind.Equipment), Thing("eq_polished_storm_glass", 1, DropKind.Equipment), Thing("xp_big") };
            at.ToTheDrops();
            var show = ((DropsPage)at.Menu.Desk.Page!).Now!;
            CollectionAssert.AreEqual(new[] { false, true, true, true, false, false }, Enumerable.Range(0, 6).Select(show.IsRare));
        }

        /// <summary>The counters hang at the foot of the glass and the chests at its top: on each phone the way ends at the counter.</summary>
        [Test]
        public void TheyArriveAtTheirCounter([Values(1920, 2340, 2640)] int high)
        {
            var glass = new Glass(1080, high, high < 2000 ? 48 : 140, high < 2000 ? 24 : 100);
            using var at = new Stand(glass);
            at.ToTheDrops();
            var show = ((DropsPage)at.Menu.Desk.Page!).Now!;
            while (show.Arrived(0) == 0) at.Menu.Pass(One);
            var counter = at.Menu.Place("Total/gold/Icon");
            var light = SpotOf(show, "Total/gold/Light").Box;
            Assert.AreEqual(counter.MiddleX, light.MiddleX, 1);
            Assert.AreEqual(counter.MiddleY, light.MiddleY + glass.Above - 140, 1);
            Assert.AreEqual(counter.MiddleY, show.FlightAt(0).MiddleY + glass.Above - 140, 260, "where it was seen last, one picture before: it is fast");
        }

        /// <summary>The first one that arrives makes its counter run, while others still fly.</summary>
        [Test]
        public void ACounterDoesNotWaitForTheLast()
        {
            var show = Show(5);
            var last = Enumerable.Range(0, 5).Max(show.FliesAt) + ChestShow.FlyMs;
            while (show.Now < last - 100) show.Advance(5);
            Assert.Greater(show.Arrived(0), 0);
            Assert.AreEqual(0, show.Arrived(4));
        }

        /// <summary>A window comes over the page: nothing goes on behind it.</summary>
        [Test]
        public void AWindowEndsIt()
        {
            using var at = new Stand();
            at.ToTheDrops();
            at.Menu.Pass(300);
            Assert.IsTrue(at.Menu.Tap("Details"));
            at.Menu.Pass(300);
            Assert.IsNull(((DropsPage)at.Menu.Desk.Page!).Now);
        }

        /// <summary>T-238: the goods of an event stand in Received alone. Both pages say them.</summary>
        [Test]
        public void TheGoodsOfAnEventAreShown()
        {
            using var at = new Stand();
            at.Calls.Also = reply => reply.Received.Lines = reply.Received.Lines.Append(new ReceivedLine { As = ReceivedAs.Goods, Id = "rope_strand", Count = 12 }).ToArray();
            at.Fight();
            at.Menu.Pass(3000);
            Assert.AreEqual("Rope Strand", at.Menu.Part("Event/rope_strand/Word").Text);
            Assert.AreEqual("12", at.Menu.Part("Event/rope_strand").Text);
            at.Menu.Tap(AfterPage.Anywhere);
            at.Menu.Pass(6000);
            Assert.AreEqual("x12", at.Menu.Part("Drop/0/Count").Text);
            Assert.AreEqual("x800", at.Menu.Part("Drop/1/Count").Text);
            Assert.IsTrue(at.Menu.Has("Total/rope_strand"));
            at.Menu.Tap("Drop/0");
            at.Menu.Pass(300);
            Assert.AreEqual("Rope Strand", at.Menu.Part("Box").Text);
        }

        /// <summary>Should the same goods lie in a chest too, they are there once: the event brings only the rest.</summary>
        [Test]
        public void TheGoodsOfAnEventAreCountedOnce()
        {
            using var at = new Stand();
            at.Calls.Own = new[] { Thing("gold", 800, DropKind.Currency), Thing("rope_strand", 5, DropKind.Currency) };
            at.Calls.Also = reply => reply.Received.Lines = reply.Received.Lines.Append(new ReceivedLine { As = ReceivedAs.Goods, Id = "rope_strand", Count = 12 }).ToArray(); // and the 5 stand there already
            at.ToTheDrops();
            at.Menu.Pass(6000);
            CollectionAssert.AreEqual(new[] { "x12", "x800", "x5" }, Enumerable.Range(0, 3).Select(i => at.Menu.Part("Drop/" + i + "/Count").Text));
        }

        /// <summary>After a win stands who did the most damage, wherever he stands in the team; after a defeat with books the one they are for.</summary>
        [Test]
        public void TheRightHeroStandsThere([Values(true, false)] bool wins)
        {
            using var at = new Stand();
            if (!wins) at.Calls.Says = BattleResult.Lost;
            at.Books = !wins;
            at.Sums = units => units.Select((u, i) => new UnitSums(u.Unit, new long[] { i == 1 ? 9000 : 100 * i, i == 0 ? 99_000 : 0, 0, 0 })).ToArray();
            at.Fight();
            var team = at.Kept.Team.Select(id => at.Menu.Desk.Player.Unit(id)!).ToArray();
            var weakest = team.OrderBy(u => u.Level).First();
            Assert.AreNotEqual(at.Kept.Units[1].Unit, weakest.Unit, "else this would not tell one from the other");
            Assert.AreNotEqual(at.Kept.Units[0].Unit, at.Kept.Units[1].Unit);
            Assert.AreEqual(wins, !at.Menu.Has("Grow"));
            Assert.AreEqual(Things.Figure(wins ? at.Kept.Units[1].Unit : weakest.Unit), at.Menu.Part("Hero").Art);
        }

        /// <summary>A tab that is switched off says so, and the player still has his result in front of him.</summary>
        [Test]
        public void ALockedTabKeepsTheResult([Values("Units", "Equip")] string place)
        {
            using var at = new Stand();
            at.Calls.Says = BattleResult.Lost;
            at.Menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Test" });
            at.Fight();
            Assert.AreEqual("off", at.Menu.Part(place).Tint);
            Assert.IsTrue(at.Menu.Tap(place));
            at.Menu.Pass(500);
            Assert.IsTrue(at.Menu.Desk.PopUp is MessagePopUp);
            Assert.IsTrue(at.Menu.Desk.Page is ResultPage);
            Assert.IsNotNull(AfterTheFight.Keeper.Of(SignIn.Player), "it is not forgotten");
        }

        /// <summary>The reason of a defeat names levels and items: beside it stand the ways to both, and Back leads to the list and not to the defeat.</summary>
        [Test]
        public void ADefeatLeadsSomewhere([Values("Units", "Equip")] string place)
        {
            using var at = new Stand();
            at.Calls.Says = BattleResult.Lost;
            at.Fight();
            Assert.AreEqual("Defeat", at.Menu.Part("Head").Text);
            Assert.IsFalse(at.Menu.Has("Grow"), "no books and no yard here");
            Assert.Greater(at.Menu.Place(place).Y, at.Menu.Place("Words").Y);
            Assert.IsTrue(at.Menu.Tap(place));
            at.Menu.Pass(1000);
            Assert.AreEqual(place, at.Menu.Desk.Way.Place, at.Menu.Desk.Page + " " + at.Menu.Desk.PopUp + " " + string.Join(", ", at.Menu.Ids));
            Assert.IsNull(AfterTheFight.Keeper.Of(SignIn.Player));
            at.Menu.Tap("Back");
            at.Menu.Pass(1000);
            Assert.IsFalse(at.Menu.Desk.Page is AfterPage);
        }

        /// <summary>
        /// The film of it, for whoever wants to look: CHEST_FILM=1 writes 60 pictures a second into client/Build/film/chests (not in git), one folder for each glass and drop, as JSON for
        /// UiKit/Preview~/paint.js; Preview~/film.mjs makes pictures of them. It is played always, and written only then.
        /// </summary>
        [Test]
        public void ChestFilm([Values("tall", "small")] string name, [Values("common", "rare", "many")] string what)
        {
            var glass = PaperMenu.Glasses.Single(g => g.Name == name).Glass;
            using var at = new Stand(glass);
            if (what == "common") at.Calls.Own = new[] { Thing("gold", 800, DropKind.Currency), Thing("xp_big"), Thing("eq_worn_storm_glass", 1, DropKind.Equipment), Thing("enhance_small", 3) };
            if (what == "rare") at.Calls.Own = new[] { Thing("gold", 800, DropKind.Currency), Thing("xp_big"), Thing("eq_yoke_hammer", 1, DropKind.Equipment), Thing("enhance_small", 3) };
            if (what == "many") at.Calls.Own = Enumerable.Range(0, 12).Select(i => i == 4 ? Thing("eq_yoke_hammer", 1, DropKind.Equipment) : Thing(new[] { "gold", "xp_big", "enhance_small", "boost_hp", "xp_fire" }[i % 5])).ToArray();
            at.ToTheDrops();
            var folder = Path.Combine(PaperMenu.Repo, "client/Build/film/chests", name + "-" + what);
            var isWritten = Environment.GetEnvironmentVariable("CHEST_FILM") == "1";
            if (isWritten) Directory.CreateDirectory(folder);
            var page = (DropsPage)at.Menu.Desk.Page!;
            var (pictures, inside) = (0, true);
            for (; page.Now != null && pictures < 600; pictures++)
            {
                at.Menu.Pass(One);
                foreach (var s in page.Now?.Spots ?? Array.Empty<ChestSpot>())
                    if (s.Alpha > .05f && !s.IsLight && !s.Id.EndsWith("/Chest", StringComparison.Ordinal)) inside &= s.Box.X > -60 && s.Box.Right < 1140;
                if (isWritten) File.WriteAllText(Path.Combine(folder, pictures.ToString("000") + ".json"), Film(at.Menu, page.Now, glass));
            }
            Assert.That(pictures * One, Is.InRange(1500, 5000));
            Assert.IsTrue(inside, "nothing leaves the glass");
        }

        private static string Film(PaperMenu menu, ChestShow? show, Glass glass)
        {
            var look = menu.Look;
            var all = new JArray();
            foreach (var p in menu.Pieces)
            {
                // It lies on the part of this name, whose own picture is a point.
                if (p.Id == "Show" && show != null)
                    foreach (var s in show.Spots.Where(s => s.Alpha > 0))
                        all.Add(Json(new Piece(s.Id, PieceKind.Picture, s.Box.Moved((glass.Width - 1080) / 2, glass.Above - 140)) { Picture = s.Picture, Tint = s.Tint, Turn = s.Turn }, look, s.Alpha));
                else all.Add(Json(p, look, 1));
            }
            return new JObject { ["pieces"] = all, ["now"] = show?.Now ?? 0, ["layout"] = new JObject { ["canvas"] = new JArray(glass.Width, glass.Height) } }.ToString(Formatting.None);
        }

        private static JObject Json(Piece p, Look look, float alpha)
        {
            var role = p.Kind == PieceKind.Word ? look.Role(p) : null;
            return new JObject
            {
                ["id"] = p.Id,
                ["kind"] = p.Kind.ToString(),
                ["box"] = new JArray(p.Box.X, p.Box.Y, p.Box.Width, p.Box.Height),
                ["picture"] = p.Picture,
                ["tint"] = p.Tint == "" ? "" : look.Color(p.Tint).Hex,
                ["alpha"] = (p.Tint == "" ? 1 : look.Color(p.Tint).A) * alpha,
                ["share"] = p.Share,
                ["turn"] = p.Turn,
                ["cover"] = p.Cover,
                ["align"] = p.Align,
                ["text"] = p.Text,
                ["color"] = role == null ? "" : look.Color(p.WordColor == "" ? role.Color : p.WordColor).Hex,
                ["wrap"] = p.Lines,
                ["window"] = null,
                ["slice"] = new JArray(look.SliceDown(p.Picture), look.Slice(p.Picture)),
                ["role"] = role == null ? null : new JObject
                {
                    ["file"] = role.FontFile,
                    ["size"] = role.Size,
                    ["outline"] = role.Outline == "" ? "" : look.Color(role.Outline).Hex,
                    ["width"] = role.OutlineWidth,
                    ["shadow"] = role.ShadowDown,
                },
            };
        }

        /// <summary>What an eye sees of the lights: each place of the page, 30 wide, on three grounds. A tenth brighter and darker again is a flash (WCAG 2.3.1).</summary>
        private sealed class Eye
        {
            private const int Cell = 30, Columns = 36, Rows = 78;
            private static readonly float[] Grounds = { .02f, .2f, .6f };
            private readonly (float Far, int Way, List<float> Turns)[] _places = Enumerable.Range(0, Columns * Rows * 3).Select(i => (Grounds[i % 3], 0, new List<float>())).ToArray();
            private readonly int[] _worst = new int[Columns * Rows];

            public float Most { get; private set; }
            public float AreaWithMoreThan(int flashes) => _worst.Count(turns => turns > 2 * flashes) * Cell * Cell;

            /// <param name="asWanted">As it would be without the gate.</param>
            public void Look(float now, ChestSpot[] spots, bool asWanted = false)
            {
                var lights = spots.Where(s => s.IsLight).Select(s => (s.Id, s.IsDark, Box: asWanted ? s.Wanted.Box : s.Box, Alpha: asWanted ? s.Wanted.Alpha : s.Alpha)).Where(s => s.Alpha > 0).ToArray();
                var bright = 0;
                for (var i = 0; i < _places.Length; i++)
                {
                    float x = (i / 3 % Columns + .5f) * Cell, y = (i / 3 / Columns + .5f) * Cell, light = Grounds[i % 3];
                    foreach (var s in lights)
                    {
                        if (s.IsDark)
                        {
                            if (y < s.Box.Bottom) light *= 1 - s.Alpha;
                            continue;
                        }
                        float half = s.Box.Width / 2, aside = Math.Abs(x - s.Box.MiddleX), off = Math.Abs(y - s.Box.MiddleY);
                        if (aside >= half || off >= half) continue;
                        var far = Math.Sqrt(aside * aside + off * off) / half;
                        if (far >= 1) continue;
                        var alpha = s.Alpha * (float)Math.Pow(1 - far, 1.8);
                        light = light * (1 - alpha) + .9f * alpha;
                    }
                    if (i % 3 == 0 && light > .4f) bright++;
                    ref var place = ref _places[i];
                    if (place.Way >= 0 && light < place.Far - .1f || place.Way <= 0 && light > place.Far + .1f)
                    {
                        (place.Way, place.Far) = (light > place.Far ? 1 : -1, light);
                        place.Turns.Add(now);
                        _worst[i / 3] = Math.Max(_worst[i / 3], place.Turns.Count(t => t > now - 1000)); // only here it can become more
                    }
                    else if ((light - place.Far) * place.Way > 0) place.Far = light;
                }
                Most = Math.Max(Most, bright / (float)(Columns * Rows));
            }
        }

        private sealed class Empty : MenuPage
        {
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

        /// <summary>The real pages up to the end of a fight, with a stand-in for the server.</summary>
        internal sealed class Stand : IDisposable
        {
            private readonly Func<FightOrder, bool> _open = QuestFight.Open;
            private readonly Func<MenuDesk, MenuPage?>? _first = MenuPlaces.First;
            private readonly ResultKeeper _keeper = AfterTheFight.Keeper;
            private FightOrder? _order;

            public Stand(Glass? glass = null)
            {
                Menu = new PaperMenu(glass ?? PaperMenu.Glasses[0].Glass, ScreenshotTests.Everything().Where(p => p.Id != "Units" && p.Id != "Equip").Append(new MenuPlace("Units", () => new Empty()) { Feature = "Test" }).Append(new MenuPlace("Equip", () => new Empty()) { Feature = "Test" }).ToArray());
                var quests = new QuestCalls(Menu.Player, PaperMenu.Config);
                Calls = new ResultCalls(Menu.Player, quests, PaperMenu.Config);
                Menu.Player.Energy.Points = 100;
                foreach (var book in PaperMenu.Config.Growth!.Xp.Items) Menu.Player.Wallet[book.Id] = book.Id == "xp_big" ? 34 : 0;
                LostFights.Use(null, _ => { });
                AfterTheFight.Keeper = new ResultKeeper(null, _ => { });
                MenuPlaces.First = AfterTheFight.First;
                QuestFight.Open = order =>
                {
                    _order = order;
                    return true;
                };
            }

            public PaperMenu Menu { get; }
            public ResultCalls Calls { get; }

            /// <summary>There are books that help after a defeat, and the third of the team is the weakest.</summary>
            public bool Books { get; set; }

            /// <summary>Other sums for the units than those of the fight.</summary>
            public Func<UnitSums[], UnitSums[]>? Sums { get; set; }
            public FightResult Kept { get; private set; } = null!;

            /// <summary>The pages take it for a win of this stage. Null: the one that was fought.</summary>
            public string? As { get; set; }

            public void Fight()
            {
                if (Calls.Says == BattleResult.Lost)
                {
                    var level = Books ? 12 : 60; // far above the stage no yard helps
                    foreach (var unit in Menu.Player.Units) unit.Level = level;
                    foreach (var book in PaperMenu.Config.Growth!.Xp.Items) Menu.Player.Wallet[book.Id] = Books ? 40 : 0;
                }
                Menu.Start();
                Menu.Desk.Go("Quests");
                Menu.Pass(1000);
                Menu.Tap("Stage/" + QuestCalls.Next);
                Menu.Pass(1000);
                Menu.Tap(MenuFrame.Main);
                Menu.Desk.End();
                ResultCalls.Play(PaperMenu.Config, _order!, AfterTheFight.Ended);
                Kept = AfterTheFight.Keeper.Of(SignIn.Player)!;
                if (Books) Menu.Player.Units.Single(u => u.Id == Kept.Team[2]).Level = 5;
                if (Sums != null) AfterTheFight.Keeper.Keep(Kept = new FightResult(Kept.Player, Kept.Stage, Kept.Team, Kept.End, Sums(Kept.Units), Kept.UntilMs, Kept.WithinMs));
                if (As != null) AfterTheFight.Keeper.Keep(Kept = new FightResult(Kept.Player, As, Kept.Team, Kept.End, Kept.Units, Kept.UntilMs, Kept.WithinMs));
                Menu.ComeBack();
            }

            public void ToTheDrops()
            {
                Fight();
                Assert.IsTrue(Menu.Tap(AfterPage.Anywhere)); // the numbers stand
                Assert.IsTrue(Menu.Tap(AfterPage.Anywhere));
                for (var i = 0; i < 60 && !Menu.Has("Total/Band"); i++) Menu.Pass(One);
                Assert.IsTrue(Menu.Desk.Page is DropsPage);
            }

            public void Dispose()
            {
                (QuestFight.Open, MenuPlaces.First, AfterTheFight.Keeper) = (_open, _first, _keeper);
                LostFights.Use(null, _ => { });
                Menu.Dispose();
            }
        }
    }
}
