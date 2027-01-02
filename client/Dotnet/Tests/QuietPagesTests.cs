using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Equip;
using Game.Equip.Tests;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.ShopScreens.Tests;
using Game.Town;
using Game.Town.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using Game.Units;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-280: a page is as full for a new player as for one who has everything. The pages that other tests write down are those of a rich player: each banner under a short list is open for them, and there is an
    /// event. Here nothing is open yet, no event runs, and the lists are short.
    /// </summary>
    public sealed class QuietPagesTests
    {
        private static readonly Dictionary<string, Func<PaperMenu, MenuPage>> Pages = new Dictionary<string, Func<PaperMenu, MenuPage>>
        {
            ["exploring"] = _ => new ExploringPage(),
            ["exploring, no event"] = _ => new ExploringPage(),
            ["story, one stage"] = _ => new StoryListPage(new Spot(1, 1)),
            ["story, two stages"] = _ => new StoryListPage(new Spot(1, 1)),
            ["daily"] = _ => new DailyListPage("d_xp"),
            ["giant"] = menu => new GiantListPage(Stages.Giants(menu.Desk).First().Id),
            ["items, one"] = _ => new ItemListPage(ItemsFor.Look),
            ["items, six"] = _ => new ItemListPage(ItemsFor.Look),
            ["units, one"] = _ => new UnitListPage(UnitsFor.Look),
            ["units, six"] = _ => new UnitListPage(UnitsFor.Look),
            ["units to enhance, one"] = _ => new UnitListPage(UnitsFor.Enhance),
            ["units to ascend, none"] = _ => new UnitListPage(UnitsFor.Evolve),
            ["friends, none"] = _ => new FriendsPage(),
            ["friends, one"] = _ => new FriendsPage(),
            ["guild, none"] = _ => new GuildPlacePage(),
            ["forge, one"] = _ => new ForgePage(),
            ["forge, two"] = _ => new ForgePage(),
            ["alchemist, one"] = _ => MenuPlaces.Find(TownPlaces.Alchemist)!.Page!(),
            ["alchemist, two"] = _ => MenuPlaces.Find(TownPlaces.Alchemist)!.Page!(),
        };

        public static IEnumerable<string> Names => Pages.Keys;

        [Test]
        public void ANewPlayerSeesNoEmptyPage([ValueSource(nameof(Names))] string name, [Values(1, 1.3f)] float letters)
        {
            KitFiles.LetterScale = letters;
            var faults = new List<string>();
            try
            {
                foreach (var (glass, of) in PaperMenu.Glasses)
                {
                    using var menu = new PaperMenu(of, ScreenshotTests.Everything().Concat(TownPlaces.All()).GroupBy(p => p.Id).Select(g => g.First()).ToArray());
                    Serve(menu, name);
                    foreach (var u in menu.Player.Progress.Unlocks) u.Open = false;
                    if (name.EndsWith("one")) Keep(menu, 1);
                    if (name.EndsWith("six")) Keep(menu, 6);
                    if (name.StartsWith("story")) menu.Player.Progress.Stages = menu.Player.Progress.Stages.Where(s => s.Id == "s1_1" || s.Id == "s1_2" && !name.EndsWith("one stage")).ToArray();
                    menu.Start();
                    Assert.IsTrue(menu.Desk.Go(Pages[name](menu)));
                    menu.Pass(1500);
                    if (name.EndsWith("no event"))
                    {
                        Assert.IsTrue(menu.Tap("Pages/events"));
                        menu.Pass(1000);
                        Assert.IsTrue(menu.Has("None"));
                    }
                    var empty = EmptyEnd.Of(menu.Pieces.ToArray(), of);
                    TestContext.Out.WriteLine($"{name} {glass} {letters}: {empty:P0}");
                    if (empty is not { } part || part > EmptyEnd.Most) faults.Add($"{glass}: {empty:P0} empty");
                }
            }
            finally { KitFiles.LetterScale = 1; }
            CollectionAssert.IsEmpty(faults);
        }

        private static void Serve(PaperMenu menu, string name)
        {
            var many = name.EndsWith("one") ? 1 : 2;
            if (name.StartsWith("forge") || name.StartsWith("alchemist"))
            {
                var recipes = menu.Player.WithForge().Recipes;
                recipes.RemoveRange(many, recipes.Count - many);
                foreach (var shop in menu.Player.WithShops().Shops) shop.Lines = shop.Lines.Take(many).ToArray();
            }
            else if (name.StartsWith("friends") || name.StartsWith("guild"))
            {
                var friends = menu.Player.WithSocial().Friends;
                friends.Friends = friends.Friends.Take(name.EndsWith("none") ? 0 : 1).ToArray();
            }
            else new QuestCalls(menu.Player, PaperMenu.Config).Events.Clear();
        }

        private static void Keep(PaperMenu menu, int many)
        {
            while (menu.Player.Units.Count < many) menu.Player.Units.Add(Net.Tests.FakePlayer.Unit(300 + menu.Player.Units.Count, "u04", 2, 1));
            menu.Player.Units.RemoveRange(many, menu.Player.Units.Count - many);
            menu.Player.Items.Clear();
            var id = PaperMenu.Config.Tables.EquipmentTable.All.First().Id;
            for (var i = 0; i < many; i++) menu.Player.Items.Add(new ItemInfo { Id = 900 + i, Item = id, Level = 1 });
        }
    }
}
