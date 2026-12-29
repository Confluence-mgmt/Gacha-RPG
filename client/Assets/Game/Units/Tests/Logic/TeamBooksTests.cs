using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using NUnit.Framework;

namespace Game.Units.Tests
{
    /// <summary>T-235: the books for the whole team. Who gets which, and what happens when he goes away in the middle.</summary>
    public sealed class TeamBooksTests
    {
        private static readonly long[] Team = { 101, 102, 104 };

        private static PaperMenu Open(int level, params (string Book, long Have)[] books)
        {
            var menu = new PaperMenu(UnitPlaces.All().ToArray());
            menu.Player.WithUnits();
            foreach (var unit in menu.Player.Units) (unit.Level, unit.Xp) = (level, 0);
            foreach (var book in PaperMenu.Config.Growth!.Xp.Items) menu.Player.Wallet[book.Id] = 0;
            foreach (var (book, have) in books) menu.Player.Wallet[book] = have;
            menu.Start();
            return menu;
        }

        private static long Xp(string book) => PaperMenu.Config.Growth!.Xp.Items.Single(b => b.Id == book).Xp;
        private static long Own(string book) => Xp(book) * PaperMenu.Config.Growth!.Xp.SameElementBp / 10_000;
        private static long Fiery(PaperMenu menu) => Team.Single(id => UnitCards.Row(menu.Desk, menu.Desk.Player.Unit(id)!.Unit)!.Element == Config.Element.Fire);

        /// <summary>
        /// One level below the most, and less XP is missing than any book here holds: nobody can take one any more, so they help nobody. The app said they did, and the glowing button led to a page that
        /// had nothing to give for ever (found by the robot in T-237: four heroes at level 69).
        /// </summary>
        [Test]
        public void ABookThatDoesNotFitAnyMoreHelpsNobody()
        {
            using var menu = Open(69, ("xp_big", 500));
            foreach (var unit in menu.Player.Units) (unit.Tier, unit.Xp) = (2, (int)(TeamBooks.Step(PaperMenu.Config.Growth!.Xp, 69) - Xp("xp_big") + 1));
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.IsEmpty(TeamBooks.Share(menu.Desk, Team));
            Assert.IsFalse(TeamBooks.Help(menu.Desk, Team));

            // A small one closes the gap for one of them, and then they help again.
            menu.Player.Wallet["xp_small"] = 9;
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.IsFalse(TeamBooks.Help(menu.Desk, Team), "nine are 900, and 999 are missing");
            foreach (var unit in menu.Player.Units) unit.Xp += 99;
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.IsTrue(TeamBooks.Help(menu.Desk, Team));
            Assert.IsNotEmpty(TeamBooks.Share(menu.Desk, Team));
        }

        /// <summary>The books of an element go to its hero, also when he is not the lowest. They give him more, and that decides whether they help at all.</summary>
        [Test]
        public void BooksOfAnElementGoToItsHero()
        {
            using var menu = Open(20, ("xp_fire", 6));
            var fiery = Fiery(menu);
            menu.Player.Units.Single(u => u.Id == fiery).Level = 24;
            menu.Desk.Refresh();
            menu.Pass(1000);
            var share = TeamBooks.Share(menu.Desk, Team);
            CollectionAssert.AreEqual(new[] { fiery }, share.Keys);
            Assert.AreEqual(("xp_fire", 6L), (share[fiery].Single().Item, share[fiery].Single().Count));

            // So many that they are a level for him and for nobody else.
            var step = TeamBooks.Step(PaperMenu.Config.Growth!.Xp, 24);
            var enough = (step + Own("xp_fire") - 1) / Own("xp_fire");
            Assert.Less(enough * Xp("xp_fire"), step);
            foreach (var unit in menu.Player.Units) unit.Level = 24;
            menu.Player.Wallet["xp_fire"] = enough;
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.AreEqual(fiery, TeamBooks.Weakest(menu.Desk, Team)?.Id);
        }

        /// <summary>
        /// First those of an element, then the large, and the small last. So what comes later can level out what came before, and in the end nobody stands more than one small book
        /// above another. In any other order the last books of an element, or a large one, would lift one hero out of the row.
        /// </summary>
        [Test]
        public void TheOrderLeavesTheTeamEven()
        {
            using var menu = Open(20, ("xp_fire", 6), ("xp_big", 16), ("xp_small", 60));
            var share = TeamBooks.Share(menu.Desk, Team);
            Assert.AreEqual(6, share[Fiery(menu)].Single(b => b.Item == "xp_fire").Count);
            Assert.AreEqual((16L, 60L), (Sum("xp_big"), Sum("xp_small")), "all of them are dealt out");
            var gets = Team.Select(id => share[id].Sum(b => b.Count * (b.Item == "xp_fire" ? Own(b.Item) : Xp(b.Item)))).ToArray();
            Assert.LessOrEqual(gets.Max() - gets.Min(), Xp("xp_small"), string.Join(", ", gets));

            long Sum(string book) => share.Values.SelectMany(b => b).Where(b => b.Item == book).Sum(b => b.Count);
        }

        /// <summary>Nobody gets more than he can take: up to the level of his rank, and never above the one where books end.</summary>
        [Test]
        public void NoBookIsWasted()
        {
            using var menu = Open(30, ("xp_small", 900_000));
            var rules = PaperMenu.Config.Growth!;
            var caps = new Dictionary<long, int>();
            foreach (var (id, tier) in new[] { (101L, 4), (102L, 0), (104L, 1) })
            {
                menu.Player.Units.Single(u => u.Id == id).Tier = tier;
                caps[id] = Math.Min(rules.Xp.ItemLevelCap, rules.Tiers.Single(t => (int)t.Tier == tier).LevelCap);
            }
            Assert.AreEqual(3, caps.Values.Distinct().Count());
            Assert.Less(caps[101], rules.Tiers.Single(t => (int)t.Tier == 4).LevelCap);
            menu.Desk.Refresh();
            menu.Pass(1000);
            var share = TeamBooks.Share(menu.Desk, Team);
            foreach (var id in Team)
            {
                var room = Enumerable.Range(30, caps[id] - 30).Sum(level => TeamBooks.Step(rules.Xp, level));
                var gets = share[id].Sum(b => b.Count * Xp(b.Item));
                Assert.IsTrue(gets <= room && gets > room - Xp("xp_small"), id + " gets " + gets + " and can take " + room);
            }
        }

        /// <summary>He closes it while the first one is on his way: what he has seen begin comes to its end, and no other one begins.</summary>
        [Test]
        public void WhoClosesItStopsIt()
        {
            using var menu = Open(20, ("xp_big", 60));
            menu.Desk.Go(new EnhancePage(101));
            menu.Pass(1000);
            menu.Desk.Open(new ShareBooksPopUp(Team));
            menu.Pass(1000);
            Assert.IsNull(menu.Part("Share").Tint);
            menu.Hold = true;
            menu.Tap("Share");
            menu.Pass(300);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "LevelUp"));
            menu.Desk.Close(menu.Desk.PopUp!);
            menu.Pass(500);
            menu.Hold = false;
            menu.Pass(3000);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "LevelUp"));
            Assert.AreEqual(1, menu.Player.Units.Count(u => Team.Contains(u.Id) && u.Level > 20));
            Assert.Greater(menu.Player.Wallet["xp_big"], 0);

            // Left open, it goes through to the last one.
            menu.Desk.Open(new ShareBooksPopUp(Team));
            menu.Pass(1000);
            menu.Tap("Share");
            menu.Pass(3000);
            Assert.AreEqual(3, menu.Player.Units.Count(u => Team.Contains(u.Id) && u.Level > 20));
        }
    }
}
