using System;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Results.Tests
{
    /// <summary>T-266, 5: the first loot of a player was a dark page with "x0" twice, and half of its buttons stood beyond the glass.</summary>
    public sealed class DropsPageTests
    {
        private static DropThing Thing(string id, int count, DropKind kind = DropKind.Material) => new DropThing { Id = id, Count = count, Kind = kind };

        /// <summary>What the stage 1-1 gives to everybody the first time.</summary>
        private static DropThing[] First => new[] { Thing("xp_small", 4), Thing("gold", 120, DropKind.Currency), Thing("eq_worn_clapper_spear", 1, DropKind.Equipment), Thing("eq_worn_storm_glass", 1, DropKind.Equipment) };

        private static void EverythingIsOnTheGlass(PaperMenu menu, Glass glass, string when)
        {
            var layout = menu.Opened.Last();
            var stage = new Stage(new UiKit.Motion(menu.Look), layout.Elements, 0, menu.Desk.Page!.Way, glass.Width);
            foreach (var e in layout.Elements.Where(e => e.At != "fill" && e.Id != "Show" && !e.Id.StartsWith(EndPage.Anywhere, StringComparison.Ordinal)))
            {
                var box = menu.Place(e.Id);
                // The soft bands behind a heading may go on beyond it: they end in nothing.
                if (e.Id.EndsWith("/Band", StringComparison.Ordinal) && e.Part == "art") continue;
                for (var ms = 0f; ms <= 600; ms += 1000f / 60)
                {
                    var side = stage.PoseOf(e.Id, ms).Side;
                    Assert.IsTrue(box.X + side >= 0 && box.Right + side <= glass.Width, $"{e.Id} leaves the glass {when}, {ms:0} ms after the page began: {box.X + side} to {box.Right + side}");
                }
            }
        }

        /// <summary>A tap ends the running of the numbers, and the second tap of the same quick finger does not leave them unread (T-281).</summary>
        [Test]
        public void TheSecondTapDoesNotRunPastTheNumbers()
        {
            using var at = new ChestTests.Stand(PaperMenu.Glasses[0].Glass) { As = "s1_5" };
            at.Calls.Own = new[] { Thing("gold", 1000, DropKind.Currency) };
            at.Fight();
            at.Menu.Pass(400);
            Assert.IsTrue(at.Menu.Hurry(AfterPage.Anywhere));
            foreach (var later in new[] { 100, 150 })
            {
                at.Menu.Pass(later);
                Assert.IsFalse(at.Menu.Hurry(AfterPage.Anywhere));
            }
            at.Menu.Pass(1000);
            Assert.IsInstanceOf<ResultPage>(at.Menu.Desk.Page);
            Assert.IsTrue(at.Menu.Hurry(AfterPage.Anywhere));
            at.Menu.Pass(1000);
            Assert.IsInstanceOf<DropsPage>(at.Menu.Desk.Page);
        }

        /// <summary>
        /// T-274: what came for the first win and the goals is no drop, and the first page counts it: so the second names it. Both together are what the server gave, on every glass, for a first win and a
        /// second. The same against the real server and its purse: GoldOfAWinTests.
        /// </summary>
        [Test]
        public void BothPagesSayTheSameGold([Values(0, 1, 2, 3)] int size, [Values] bool isFirst, [Values] bool withGoals)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            using var at = new ChestTests.Stand(glass) { As = "s1_5" };
            at.Calls.Own = new[] { Thing("gold", 1000, DropKind.Currency), Thing("xp_small", 2) };
            at.Calls.Luck = new[] { Thing("gold", 200, DropKind.Currency) };
            at.Calls.Also = reply =>
            {
                var gets = reply.Received.Lines.Where(l => l.Id != "crystals");
                if (isFirst) gets = gets.Append(new ReceivedLine { As = ReceivedAs.Goods, Id = "gold", Count = 1500 }).Append(new ReceivedLine { As = ReceivedAs.Goods, Id = "enhance_small", Count = 3 });
                if (withGoals) gets = gets.Append(new ReceivedLine { As = ReceivedAs.Goods, Id = "crystals", Count = 2 });
                reply.Received.Lines = gets.ToArray();
            };
            at.Fight();
            at.Menu.Tap(AfterPage.Anywhere); // the numbers stand
            Assert.AreEqual(isFirst ? "2,700" : "1,200", at.Menu.Part("Gold").Text);
            at.Menu.Tap(AfterPage.Anywhere);
            for (var i = 0; i < 60 && !at.Menu.Has("Total/Band"); i++) at.Menu.Pass(PaperMenu.Picture);
            at.Menu.Pass(6000);
            EverythingIsOnTheGlass(at.Menu, glass, "on " + name);
            Assert.AreEqual((isFirst, withGoals), (at.Menu.Has("More"), at.Menu.Has("Goals")), "each group has its name, and no name stands over nothing");
            long Of(string row) => Enumerable.Range(0, 5).Where(i => at.Menu.Has(row + i)).Sum(i =>
            {
                Assert.IsTrue(at.Menu.Tap(row + i), row + i);
                at.Menu.Pass(500);
                var (title, count) = (at.Menu.Part("Box").Text, at.Menu.Part(row + i + "/Count").Text!);
                at.Menu.Tap("Close");
                at.Menu.Pass(500);
                return title == Menu.Things.Name(PaperMenu.Words, "gold") ? long.Parse(count.Substring(1), System.Globalization.NumberStyles.AllowThousands, System.Globalization.CultureInfo.InvariantCulture) : 0;
            });
            Assert.AreEqual(1200, Of("Drop/") + Of("Luck/"));
            Assert.AreEqual(isFirst ? 1500 : 0, Of("More/"));
        }

        /// <summary>The page as it stands after the first win of 1-5: 1,000 gold dropped, 1,500 for the first win.</summary>
        [Test, TestCase(0), TestCase(1), TestCase(2), TestCase(3)]
        public void TheFirstWinIsNamed(int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            using var at = new ChestTests.Stand(glass) { As = "s1_5" };
            at.Calls.Own = new[] { Thing("xp_small", 3), Thing("gold", 1000, DropKind.Currency), Thing("eq_worn_storm_glass", 1, DropKind.Equipment) };
            at.Calls.Luck = Array.Empty<DropThing>();
            at.Calls.Also = reply => reply.Received.Lines = reply.Received.Lines.Append(new ReceivedLine { As = ReceivedAs.Goods, Id = "gold", Count = 1500 }).Append(new ReceivedLine { As = ReceivedAs.Goods, Id = "enhance_small", Count = 3 }).ToArray();
            at.ToTheDrops();
            at.Menu.Pass(6000);
            Assert.AreEqual("x1,000", at.Menu.Part("Drop/1/Count").Text);
            CollectionAssert.Contains(at.Menu.Pieces.Select(p => p.Text), "x1,500");
            Assert.AreEqual(("First win", "Goals"), (at.Menu.Part("More").Text, at.Menu.Part("Goals").Text));
            Assert.Less(at.Menu.Place("Name/2").Bottom, at.Menu.Place("More/Band").Y, "over it on " + name);
            // The gold and the powder of the first win stand in its group, the crystals of the goals in the other.
            var (first, goals) = (at.Menu.Place("More/Band"), at.Menu.Place("Goals/Band"));
            Assert.Less(first.Right, goals.X);
            var seen = Enumerable.Range(0, 4).Where(i => at.Menu.Has("More/" + i)).Select(i =>
            {
                var (count, here) = (at.Menu.Part("More/" + i + "/Count").Text!, at.Menu.Place("More/" + i + "/Count"));
                Assert.IsTrue(at.Menu.Tap("More/" + i));
                at.Menu.Pass(500);
                var said = (here.Right <= first.Right ? "First win" : here.X >= goals.X ? "Goals" : "between") + ": " + at.Menu.Part("Box").Text + " " + count;
                at.Menu.Tap("Close");
                at.Menu.Pass(500);
                return said;
            }).ToArray();
            string Name(string id) => Menu.Things.Name(PaperMenu.Words, id);
            CollectionAssert.IsSupersetOf(seen, new[] { $"First win: {Name("gold")} x1,500", $"First win: {Name("enhance_small")} x3" });
            Assert.IsTrue(seen.Any(s => s.StartsWith("Goals: " + Name("crystals"))) && !seen.Any(s => s.StartsWith("between")), string.Join(", ", seen));
            at.Menu.WritePieces("Results-first-win", name);
        }

        /// <summary>The gold of sold copies is in "Gold earned" on the first page and is neither a drop nor a reward: so the second names it too, and both pages together say the same number.</summary>
        [Test, TestCase(0), TestCase(1), TestCase(2), TestCase(3)]
        public void TheGoldOfSoldCopiesIsNamed(int size)
        {
            SoldCopies(size, false);
            SoldCopies(size, true);
        }

        private static void SoldCopies(int size, bool hasMore)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            using var at = new ChestTests.Stand(glass) { As = "s1_5" };
            at.Calls.Own = new[] { Thing("gold", 1000, DropKind.Currency), Thing("xp_small", 2) };
            at.Calls.Luck = Array.Empty<DropThing>();
            at.Calls.Also = reply =>
            {
                reply.Sold = new AutoSold { Items = new[] { new AutoSoldLine { Count = 2 } }, Gold = 1500 };
                reply.Received.Lines = reply.Received.Lines.Where(l => hasMore || l.Id != "crystals").ToArray();
            };
            at.Fight();
            at.Menu.Tap(AfterPage.Anywhere);
            Assert.AreEqual("2,500", at.Menu.Part("Gold").Text);
            at.Menu.Tap(AfterPage.Anywhere);
            for (var i = 0; i < 60 && !at.Menu.Has("Total/Band"); i++) at.Menu.Pass(PaperMenu.Picture);
            at.Menu.Pass(6000);
            EverythingIsOnTheGlass(at.Menu, glass, "on " + name);
            Assert.AreEqual("x1,000", at.Menu.Part("Drop/0/Count").Text);
            Assert.AreEqual("Copies sold for you: 2, for 1,500 gold.", at.Menu.Part("Sold").Text);
            var sold = at.Menu.Place("Sold/Band");
            foreach (var id in at.Menu.Ids.Where(i => i.StartsWith("Drop/") || i.StartsWith("Name/") || i.StartsWith("Total") || i.EndsWith("/Band") && !i.StartsWith("Sold")))
                Assert.IsNull(at.Menu.Place(id).Within(sold), id + " on " + name);
            Assert.AreEqual(hasMore, at.Menu.Has("Goals"));
            at.Menu.WritePieces("Results-sold" + (hasMore ? "-goals" : ""), name);
        }

        /// <summary>A tap anywhere between the name of the stage and the foot ends the show of the chests. Below and above that it does not: there are buttons.</summary>
        [Test]
        public void ATapOnTheChestsEndsTheShow([Values(0, 1, 2, 3)] int size)
        {
            var glass = PaperMenu.Glasses[size].Glass;
            var side = (glass.Width - 1080) / 2;
            float top = glass.Above - 140, foot = glass.Height - glass.Below;
            foreach (var (x, y, ends) in new[] { (side + 540, top + 760, true), (side + 20, top + 760, true), (side + 1060, top + 1300, true), (side + 540, top + 660, true), (side + 540, foot - 140, false), (side + 540, top + 420, false) })
            {
                using var at = new ChestTests.Stand(glass);
                at.ToTheDrops();
                var page = (DropsPage)at.Menu.Desk.Page!;
                Assert.IsNotNull(page.Now, "it runs");
                // Whatever lies uppermost there and can be pressed.
                var pressed = at.Menu.Pieces.LastOrDefault(p => p.Hit is { } hit && hit.Holds(x, y))?.Id ?? "";
                if (ends)
                {
                    Assert.AreEqual(EndPage.Anywhere + "/Up", pressed, $"{x}, {y} on {PaperMenu.Glasses[size].Name}");
                    Assert.IsTrue(at.Menu.Tap(pressed));
                    Assert.IsNull(page.Now, "the show is over");
                    Assert.IsTrue(at.Menu.Has("Drop/0"), "and everything lies there");
                }
                else Assert.AreNotEqual(EndPage.Anywhere + "/Up", pressed, $"{x}, {y} on {PaperMenu.Glasses[size].Name}");
            }
        }

        /// <summary>A thing that the first win and the goals both give stands in both groups, each with its own part: together as much as came.</summary>
        [Test]
        public void WhatBothGiveIsShared()
        {
            var (first, goals) = Drops.Groups(new[] { Thing("gold", 1600, DropKind.Currency), Thing("enhance_small", 3), Thing("crystals", 2, DropKind.Currency) }, PaperMenu.Config, "s1_5");
            CollectionAssert.AreEqual(new[] { ("gold", 1500), ("enhance_small", 3) }, first.Select(t => (t.Id, t.Count)));
            CollectionAssert.AreEqual(new[] { ("gold", 100), ("crystals", 2) }, goals.Select(t => (t.Id, t.Count)));
        }

        /// <summary>The name "First win" is a guess from what came. It is right as long as no goals of a stage give as much as its first win.</summary>
        [Test]
        public void NoGoalLooksLikeAFirstWin()
        {
            var seen = 0;
            foreach (var stage in PaperMenu.Config.Tables.StageTable.All.Where(s => s.Story is { First: { Count: > 0 } }))
            {
                var goals = stage.Story!.Goals.SelectMany(g => g.Gets).GroupBy(r => r.Id).Select(g => Thing(g.Key!, g.Sum(r => r.Count))).ToArray();
                Assert.IsFalse(Drops.HasFirst(goals, PaperMenu.Config, stage.Id), stage.Id);
                Assert.IsTrue(Drops.HasFirst(stage.Story.First.Select(r => Thing(r.Id!, r.Count)).ToArray(), PaperMenu.Config, stage.Id), stage.Id);
                seen++;
            }
            Assert.Greater(seen, 0);
        }

        [Test, TestCase(0), TestCase(1), TestCase(2), TestCase(3)]
        public void TheFirstFindsAreLargeAndOnTheGlass(int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            using var at = new ChestTests.Stand(glass);
            at.Calls.Own = First;
            at.Calls.Luck = Array.Empty<DropThing>();
            foreach (var thing in new[] { "xp_small", "gold" }) at.Menu.Player.Wallet[thing] = 0;
            at.Fight();
            EverythingIsOnTheGlass(at.Menu, glass, "on the page before");
            at.Menu.Tap(AfterPage.Anywhere);
            at.Menu.Tap(AfterPage.Anywhere);
            for (var i = 0; i < 60 && !at.Menu.Has("Total/Band"); i++) at.Menu.Pass(PaperMenu.Picture);
            EverythingIsOnTheGlass(at.Menu, glass, "on " + name);
            void NothingMissingIsListed()
            {
                CollectionAssert.DoesNotContain(at.Menu.Pieces.Select(p => p.Text), "x0");
                Assert.IsFalse(at.Menu.Ids.Any(i => i.StartsWith("Luck", StringComparison.Ordinal)), "no heading over nothing");
            }
            NothingMissingIsListed();
            var page = (DropsPage)at.Menu.Desk.Page!;
            at.Menu.Pass(200);
            at.Menu.WritePieces("Results-first-start", name);
            var since = 200f;
            for (; page.Now!.Landed == 0; since += PaperMenu.Picture) at.Menu.Pass(PaperMenu.Picture);
            Assert.Less(since, 700, "the first chest is down before anybody thinks that there is nothing");
            while (page.Now != null)
            {
                at.Menu.Pass(PaperMenu.Picture);
                NothingMissingIsListed();
            }
            at.Menu.Pass(300);
            for (var i = 0; i < 4; i++)
            {
                var card = at.Menu.Place("Drop/" + i);
                Assert.GreaterOrEqual(card.Width, 250, "large");
                var words = at.Menu.Part("Name/" + i);
                Assert.AreEqual(Game.Menu.Things.Name(PaperMenu.Words, First[i].Id), words.Text);
                Assert.Less(at.Menu.Place("Name/" + i).Bottom, at.Menu.Place("Total/Band").Y, "over the foot on " + name);
            }
            EverythingIsOnTheGlass(at.Menu, glass, "at the end on " + name);
            at.Menu.WritePieces("Results-first-finds", name);
        }

        /// <summary>From one thing to fifteen, with and without Luck.</summary>
        [Test]
        public void HoweverMuchItIs([Values(0, 1, 2, 3)] int size)
        {
            var (name, glass) = PaperMenu.Glasses[size];
            for (var own = 0; own <= 15; own++)
                foreach (var luck in new[] { 0, 2 })
                {
                    using var at = new ChestTests.Stand(glass);
                    at.Calls.Own = Enumerable.Range(0, own).Select(i => First[i % 4]).ToArray();
                    at.Calls.Luck = Enumerable.Range(0, luck).Select(i => First[i % 2]).ToArray();
                    at.ToTheDrops();
                    at.Menu.Tap(EndPage.Anywhere + "/Up");
                    at.Menu.Pass(300);
                    EverythingIsOnTheGlass(at.Menu, glass, $"with {own} and {luck} on {name}");
                    Assert.AreEqual(luck > 0, at.Menu.Has("Luck"), $"{own} and {luck}");
                    for (var i = 0; i < own; i++)
                    {
                        var card = at.Menu.Place("Drop/" + i);
                        for (var k = 0; k < i; k++) Assert.IsNull(card.Within(at.Menu.Place("Drop/" + k)), $"{i} lies on {k} of {own}");
                        Assert.LessOrEqual(card.Bottom, at.Menu.Place("Total/Band").Y, $"{i} of {own}");
                    }
                }
        }
    }
}
