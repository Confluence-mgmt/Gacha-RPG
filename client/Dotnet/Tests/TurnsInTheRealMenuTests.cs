using System.Linq;
using Game.Home;
using Game.Menu;
using Game.Menu.Tests;
using Game.Quests;
using Game.ShopScreens.Tests;
using Game.Town;
using Game.Town.Tests;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-251: tabs and swipes on the pages as they really are, which call nothing new for it. What a page moves itself, as Home and Town do, does not move twice.</summary>
    public sealed class TurnsInTheRealMenuTests
    {
        private const float One = PaperMenu.Picture;

        [TestCase(1, false)]
        [TestCase(-1, false)]
        [TestCase(1, true)]
        [TestCase(-1, true)]
        public void TheTeamsGoWithTheFinger(int way, bool prepare)
        {
            using var menu = Open();
            if (prepare) menu.Desk.Go(new PreparePage("s1_1"));
            else menu.Tap("Tabs/Units");
            menu.Pass(1000);
            string[] Team() => menu.Ids.Where(i => i.StartsWith("Member/")).ToArray();
            var old = Team();
            Assert.AreEqual(4, old.Length);
            menu.Swipe(old[1], way);
            var now = Team().Except(old).ToArray();
            Assert.AreEqual(4, now.Length);
            menu.Pass(3 * One);
            foreach (var id in old) Assert.That(menu.Shown(id).Side * -way, Is.InRange(200, 1079), id + " leaves with the finger");
            foreach (var id in now) Assert.That(menu.Shown(id).Side * way, Is.InRange(1, 880), id + " comes behind it");
            foreach (var id in new[] { "Before", "Next" }) Assert.AreEqual((0f, 0f, 1f), menu.Shown(id));
            menu.Pass(1000);
            foreach (var id in now) Assert.AreEqual((0f, 0f, 1f), menu.Shown(id));
            Assert.IsEmpty(Team().Intersect(old));
        }

        [Test]
        public void TheThingsGoAndTheOthersCome()
        {
            using var menu = Open();
            menu.Desk.Go("Items");
            menu.Pass(1000);
            var tabs = menu.Ids.Where(i => menu.Part(i).Part == "tab" && !i.StartsWith(MenuFrame.TabPrefix)).ToArray();
            Assert.That(tabs.Length, Is.GreaterThan(1));
            string[] Rows() => menu.Ids.Where(i => menu.Part(i).At == "list" && menu.Part(i).Rect.Width > 1).ToArray();
            var old = Rows();
            menu.Tap(tabs.First(t => menu.Part(t).State != Game.UiKit.State.Selected));
            menu.Pass(6 * One);
            foreach (var id in old) Assert.That(menu.Shown(id).Side, Is.GreaterThan(200), id);
            foreach (var id in tabs) Assert.AreEqual((0f, 0f, 1f), menu.Shown(id));
            menu.Pass(1000);
            Assert.IsEmpty(Rows().Intersect(old));
            foreach (var id in Rows()) Assert.AreEqual((0f, 0f, 1f), menu.Shown(id));
        }

        /// <summary>These turn by themselves, with the same parts or with ones that do not move with their page.</summary>
        [TestCase("Home")]
        [TestCase("Town")]
        public void WhatMovesItselfIsLeftAlone(string place)
        {
            using var menu = Open();
            if (place != "Home") menu.Desk.Go(place);
            menu.Pass(1500);
            var screens = menu.Screens;
            var swipes = menu.Ids.Where(i => menu.Part(i).Swipe != null).GroupBy(i => menu.Part(i).Swipe).Select(g => g.First()).ToArray();
            Assert.IsNotEmpty(swipes);
            foreach (var id in swipes)
                foreach (var way in new[] { 1, -1 })
                {
                    menu.Swipe(menu.Has(id) ? id : menu.Ids.First(i => menu.Part(i).Swipe != null), way);
                    menu.Pass(3 * One);
                    Assert.AreEqual(screens, menu.Screens, id + ": something was left behind");
                    menu.Pass(1000);
                }
        }

        private static PaperMenu Open()
        {
            var menu = new PaperMenu(HomePlaces.All().Concat(UnitPlaces.All()).Concat(QuestPlaces.All()).Concat(TownPlaces.All()).GroupBy(p => p.Id).Select(g => g.First()).ToArray());
            menu.Player.WithUnits().WithGear();
            menu.Player.WithForge(); // what the town asks for its houses
            menu.Player.WithShops();
            menu.Start();
            menu.Pass(1000);
            while (menu.Desk.PopUp is { } box)
            {
                menu.Desk.Close(box);
                menu.Pass(500);
            }
            return menu;
        }
    }
}
