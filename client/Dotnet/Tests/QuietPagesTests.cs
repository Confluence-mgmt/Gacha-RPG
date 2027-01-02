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
            ["forge"] = _ => new ForgePage(), // the server lists every recipe there is, open or not
            ["alchemist, one"] = _ => MenuPlaces.Find(TownPlaces.Alchemist)!.Page!(),
            ["alchemist, two"] = _ => MenuPlaces.Find(TownPlaces.Alchemist)!.Page!(),
        };

        public static IEnumerable<string> Names => Pages.Keys;

        /// <summary>
        /// One friend and no room to join yet: blank rows and a panel were both tried there, and judges liked the page better with nothing under him. A line won against nothing,
        /// so that is what stands there, and a tall phone may have a third free. The eye wins over the number.
        /// </summary>
        private static float Most(string name) => name == "friends, one" ? .34f : EmptyEnd.Most;

        /// <summary>Those of all page tests, and the phone of two to one.</summary>
        private static IEnumerable<(string Name, Glass Glass)> Glasses => PaperMenu.Glasses.Append(("usual", new Glass(1080, 2160, 90, 60)));

        /// <summary>
        /// Lists of any length, with and without something to lead to: under them stands a banner, or free places, and never neither (review of ba52df64: with 21 things and the missions open there was nothing).
        /// </summary>
        [Test]
        public void NoLengthOfAListLeavesAHole([Values("items", "units")] string what, [Values(false, true)] bool open, [Values(1, 1.3f)] float letters)
        {
            KitFiles.LetterScale = letters;
            var faults = new List<string>();
            try
            {
                foreach (var (glass, of) in Glasses)
                    for (var many = 1; many <= 46; many += many < 6 ? 1 : 5)
                    {
                        using var menu = Open(of, what + ", " + many, open, many);
                        menu.Desk.Go(what == "items" ? new ItemListPage(ItemsFor.Look) : new UnitListPage(UnitsFor.Look));
                        menu.Pass(1000);
                        var empty = EmptyEnd.Of(menu.Pieces.ToArray(), of) ?? 1;
                        if (empty > EmptyEnd.Most) faults.Add($"{glass} {many}: {empty:P1} empty");
                        if (!menu.Has("Lead")) continue;
                        var lead = menu.Pieces.First(p => p.Id == "Lead");
                        if (lead.Box.Bottom > lead.Window!.Value.Bottom + .5f) faults.Add($"{glass} {many}: the banner is cut");
                    }
            }
            finally { KitFiles.LetterScale = 1; }
            CollectionAssert.IsEmpty(faults);
        }

        /// <summary>
        /// A picture that is shown higher than it was painted loses its sides. What one knows it by stays whole (review of ba52df64: the sword of the forge was cut, and the missions were a bare green wall).
        /// </summary>
        [Test]
        public void ALargerPictureKeepsItsMainPart([ValueSource(nameof(Names))] string name, [Values(false, true)] bool open, [Values(1, 1.3f)] float letters)
        {
            KitFiles.LetterScale = letters;
            var faults = new List<string>();
            try
            {
                foreach (var (glass, of) in Glasses)
                {
                    using var menu = Open(of, name, open, name.EndsWith("one") ? 1 : name.EndsWith("six") ? 6 : 0);
                    Show(menu, name);
                    menu.Pass(1500);
                    if (name.EndsWith("no event")) menu.Tap("Pages/events");
                    menu.Pass(1000);
                    if (open && (EmptyEnd.Of(menu.Pieces.ToArray(), of) ?? 1) is var empty && empty > Most(name)) faults.Add($"{glass}: {empty:P1} empty");
                    if (open && letters == 1 && name.StartsWith("items")) menu.WritePieces("Quiet-open-" + name.Replace(",", "").Replace(' ', '-'), glass);
                    foreach (var p in menu.Pieces.Where(p => p.Kind == PieceKind.Picture && BannerArt.MainParts.ContainsKey(p.Picture)))
                    {
                        var (from, to) = BannerArt.MainParts[p.Picture];
                        var seen = p.Cover ? Math.Min(1, p.Box.Width / (p.Box.Height * 3)) : 1; // each is painted three times as wide as high
                        if (.5f - seen / 2 > from + .001f || .5f + seen / 2 < to - .001f) faults.Add($"{glass}: {p.Id} shows {seen:P0} of {p.Picture}, {p.Box.Width:0} x {p.Box.Height:0}");
                    }
                }
            }
            finally { KitFiles.LetterScale = 1; }
            CollectionAssert.IsEmpty(faults);
        }

        /// <summary>A place of the bar is reached by the bar, as a player does: there its tab shines, and stands a little higher than the others.</summary>
        private static bool Show(PaperMenu menu, string name) => name.StartsWith("exploring") ? menu.Desk.Go("Exploring") : menu.Desk.Go(Pages[name](menu));

        private static PaperMenu Open(Glass glass, string name, bool open, int many)
        {
            var menu = new PaperMenu(glass, ScreenshotTests.Everything().Concat(TownPlaces.All()).GroupBy(p => p.Id).Select(g => g.First()).ToArray());
            Serve(menu, name);
            foreach (var u in menu.Player.Progress.Unlocks) u.Open = open;
            if (many > 0) Keep(menu, many);
            menu.Start();
            return menu;
        }

        [Test]
        public void ANewPlayerSeesNoEmptyPage([ValueSource(nameof(Names))] string name, [Values(1, 1.3f)] float letters)
        {
            KitFiles.LetterScale = letters;
            var faults = new List<string>();
            try
            {
                foreach (var (glass, of) in Glasses)
                {
                    using var menu = new PaperMenu(of, ScreenshotTests.Everything().Concat(TownPlaces.All()).GroupBy(p => p.Id).Select(g => g.First()).ToArray());
                    Serve(menu, name);
                    foreach (var u in menu.Player.Progress.Unlocks) u.Open = false;
                    if (name.EndsWith("one")) Keep(menu, 1);
                    if (name.EndsWith("six")) Keep(menu, 6);
                    if (name.StartsWith("story")) menu.Player.Progress.Stages = menu.Player.Progress.Stages.Where(s => s.Id == "s1_1" || s.Id == "s1_2" && !name.EndsWith("one stage")).ToArray();
                    menu.Start();
                    Assert.IsTrue(Show(menu, name));
                    menu.Pass(1500);
                    if (name.EndsWith("no event"))
                    {
                        Assert.IsTrue(menu.Tap("Pages/events"));
                        menu.Pass(1000);
                        Assert.IsTrue(menu.Has("None"));
                    }
                    if (letters == 1) menu.WritePieces("Quiet-" + name.Replace(",", "").Replace(' ', '-'), glass);
                    var empty = EmptyEnd.Of(menu.Pieces.ToArray(), of);
                    TestContext.Out.WriteLine($"{name} {glass} {letters}: {empty:P0}");
                    if (empty is not { } part || part > Most(name)) faults.Add($"{glass}: {empty:P0} empty");
                }
            }
            finally { KitFiles.LetterScale = 1; }
            CollectionAssert.IsEmpty(faults);
        }

        /// <summary>What fills a page only shows: free places and houses take no finger, and go as soon as there is enough, or something to lead to.</summary>
        [Test]
        public void WhatFillsAPageIsNoButton([Values("units, six", "items, six", "alchemist, one")] string name)
        {
            using var menu = new PaperMenu(PaperMenu.Glasses[0].Glass, ScreenshotTests.Everything().Concat(TownPlaces.All()).GroupBy(p => p.Id).Select(g => g.First()).ToArray());
            Serve(menu, name);
            foreach (var u in menu.Player.Progress.Unlocks) u.Open = false;
            if (name.EndsWith("six")) Keep(menu, 6);
            menu.Start();
            Show(menu, name);
            menu.Pass(1500);
            string[] Fill() => menu.Ids.Where(i => i.StartsWith("Free/") || i == "House").ToArray();
            Assert.IsNotEmpty(Fill());
            foreach (var id in Fill()) Assert.IsFalse(Parts.CanBeTouched(menu.Part(id)), id);
            if (name == "units, six")
            {
                Keep(menu, 60);
                menu.Desk.Refresh();
            }
            else
            {
                foreach (var u in menu.Player.Progress.Unlocks) u.Open = true;
                menu.Desk.Refresh();
            }
            menu.Pass(1000);
            if (name == "items, six") Assert.LessOrEqual(Fill().Max(i => menu.Place(i).Bottom), menu.Place("Lead").Y, "the free places end above the banner");
            else Assert.IsEmpty(Fill());
        }

        /// <summary>
        /// The page where one chooses what to use up: between its cards and its foot lies no hole. EmptyEnd cannot see that one, because the bar with plus and minus stands under it. What was tapped last is
        /// shown there, large, with its name and what it is for, and before the first tap it is the first thing there is.
        /// </summary>
        [Test]
        public void NoHoleWhereOneChoosesMaterial([Values("one kind", "some kinds", "copies", "one copy", "nothing")] string what, [Values(false, true)] bool chosen, [Values(1, 1.3f)] float letters)
        {
            if (what == "nothing" && chosen) return;
            KitFiles.LetterScale = letters;
            var faults = new List<string>();
            try
            {
                foreach (var (glass, of) in Glasses)
                {
                    using var menu = new PaperMenu(of, ScreenshotTests.Everything());
                    _ = new QuestCalls(menu.Player, PaperMenu.Config);
                    menu.Start();
                    var kinds = new[] { "xp_big", "xp_fire", "boost_hp", "boost_atk", "break_stone" }.Take(what == "one kind" ? 1 : 5).Select(k => Material.Kind(menu.Desk, k, 34, "all"));
                    var copies = Enumerable.Range(0, what == "one copy" ? 1 : 12).Select(i => Net.Tests.FakePlayer.Unit(300 + i, "u04", 2, 1 + i))
                        .Select(u => new Material(u.Id.ToString(), UnitCards.Name(menu.Desk, u), () => UnitCards.Small(menu.Desk, u), 1, "copies", true));
                    var things = what == "nothing" ? Array.Empty<Material>() : what.Contains("cop") ? copies.ToArray() : kinds.ToArray();
                    menu.Desk.Go(new MaterialPage("Enhance", "There is nothing.", things, 5, 99, new Dictionary<string, long>(), _ => { }));
                    menu.Pass(1500);
                    if (chosen)
                    {
                        var last = Math.Min(3, things.Length - 1);
                        Assert.IsTrue(menu.Tap("Card/" + last));
                        menu.Pass(500);
                        Assert.AreEqual(things[last].Name, menu.Part("About/Name").Text, "what was tapped");
                    }
                    if (things.Length > 0) Assert.IsNotEmpty(menu.Part("About/Words").Text!);
                    if (letters == 1) menu.WritePieces("Quiet-material-" + what.Replace(' ', '-') + (chosen ? "-chosen" : ""), glass);
                    var boxes = menu.Pieces.Where(p => p.Id.StartsWith("Card/") || p.Id.StartsWith("About") || p.Id.StartsWith("Amount") || p.Id.StartsWith("Nothing") || p.Id.StartsWith("Lead") || p.Id == "Title" || p.Id == "Back").Select(p => p.Box).Where(b => b.Width > 1 && b.Height > 1).OrderBy(b => b.Y).ToArray();
                    float hole = 0, low = boxes[0].Bottom;
                    foreach (var b in boxes)
                    {
                        hole = Math.Max(hole, b.Y - low);
                        low = Math.Max(low, b.Bottom);
                    }
                    Assert.LessOrEqual(boxes.Max(b => b.Bottom), of.Height);
                    // Nothing lies on a card.
                    if (menu.Has("About")) Assert.LessOrEqual(menu.Pieces.Where(p => p.Id.StartsWith("Card/")).Max(p => p.Box.Bottom), menu.Place("About").Y + 1, glass);
                    if (menu.Has("About") && menu.Has("Amount")) Assert.LessOrEqual(menu.Place("About").Bottom, menu.Place("Amount").Y, glass);
                    TestContext.Out.WriteLine($"{what} {chosen} {glass} {letters}: {hole / of.Height:P0}");
                    if (hole / of.Height > .15f) faults.Add($"{glass}: {hole / of.Height:P0} of it is a hole");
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
                while (recipes.Count < PaperMenu.Config.Tables.CraftRecipeTable.All.Count()) recipes.Add(recipes[recipes.Count - 1]);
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
