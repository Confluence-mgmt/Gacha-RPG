using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Game.ArenaScreens.Tests;
using Game.AutoSettings.Tests;
using Game.Contracts;
using Game.Home;
using Game.Home.Tests;
using Game.Menu;
using Game.Menu.Tests;
using Game.MenuPages;
using Game.MenuPages.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Quests.Tests;
using Game.RaidScreens;
using Game.RaidScreens.Tests;
using Game.Results;
using Game.Results.Tests;
using Game.RoomScreens;
using Game.ShopScreens;
using Game.ShopScreens.Tests;
using Game.SummonScreens;
using Game.SummonScreens.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>
    /// T-283: every thing shows its own picture, in every list. Each page gets an old weapon, a polished one, one of the best and a hero. Before, a page that asked for the sign alone showed a sword for each
    /// weapon and a helmet for each hero, and nobody heard of it. That no page is missing here: NoPageAsksForTheSignAlone, and HeroPagesTests for what is seen.
    /// </summary>
    public sealed class OwnPicturesTests
    {
        private const string Old = "eq_worn_storm_glass", Polished = "eq_polished_warding_bell", Best = "eq_yoke_hammer", Hero = "u08";

        private static readonly (string Id, string Picture)[] Things = { (Old, "item_worn_storm_glass"), (Polished, "item_polished_warding_bell"), (Best, "item_yoke_hammer"), (Hero, "head_u08") };

        /// <summary>What stands small in the corner of a card, for the first three of them: magic, defense, strength. It was a sword for each.</summary>
        private static readonly string[] Kinds = { "icon_staff", "icon_shield", "icon_blade" };

        private static string Corner(PaperMenu menu, string card) => menu.Pieces.Single(p => p.Id == card + "/Kind").Picture;

        /// <summary>Every thing to wear that the config has, on a card and on a row: the sign of its kind, which the fight shows on its button too, and never a sword for all.</summary>
        [Test]
        public void TheCornerSaysWhichKindItIs()
        {
            var said = new Dictionary<string, string> { ["Physical"] = "blade", ["Magic"] = "staff", ["Defense"] = "shield", ["Heal"] = "heal", ["Support"] = "horn" };
            foreach (var row in PaperMenu.Config.Tables.EquipmentTable.All)
            {
                var card = new Element();
                Menu.Things.Show(PaperMenu.Config, card, row.Id);
                Assert.AreEqual((Menu.Things.OwnPicture(row.Id), said[row.Type.ToString()]), (card.Art, card.Icon), row.Id);
            }
            var hero = new Element();
            Menu.Things.Show(PaperMenu.Config, hero, Hero);
            Assert.AreEqual(("head_u08", "units"), (hero.Art, hero.Icon));
            var goods = new Element();
            Menu.Things.Show(PaperMenu.Config, goods, "xp_fire");
            Assert.AreEqual(((string?)null, "book_fire"), (goods.Art, goods.Icon));
        }

        private static ItemCount[] Goods(params string[] ids) => FakePlayer.Goods(ids.Select(id => (id, 1L)).ToArray());

        /// <summary>The picture of each of the four is among what is painted for its part. places: the ids of these parts, in the order of Things.</summary>
        private static void Shows(PaperMenu menu, string page, params string[] places)
        {
            menu.WritePieces("Own-" + page, "tall");
            for (var i = 0; i < places.Length; i++)
            {
                var painted = menu.Pieces.Where(p => p.Kind == PieceKind.Picture && (p.Id == places[i] || p.Id.StartsWith(places[i] + "/", StringComparison.Ordinal))).Select(p => p.Picture.Replace("face_", "head_")).ToArray(); // a large card has the face with its shoulders, a small cell the head (T-282)
                CollectionAssert.Contains(painted, Things[i].Picture, $"{page}: {places[i]} is {Things[i].Id}");
            }
        }

        [Test]
        public void Gifts()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Player.Mail.Clear();
            for (var i = 0; i < Things.Length; i++) menu.Player.Mail.Add(menu.Player.Letter(20 - i, "Admin.Gift", (Things[i].Id, 1)));
            menu.Start();
            menu.Tap("Gifts");
            menu.Pass(1000);
            Shows(menu, "Gifts", "Gift/20", "Gift/19", "Gift/18", "Gift/17");
        }

        [Test]
        public void Missions()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Player.Missions.Clear();
            foreach (var (id, _) in Things) menu.Player.Missions.Add(new MissionInfo { Id = "own_" + id, Repeat = MissionRepeat.Daily, Goal = 1, Done = 1, State = MissionProgress.Ready, Rewards = Goods(id) });
            menu.Start();
            menu.Tap("Missions");
            menu.Pass(1000);
            Shows(menu, "Missions", Things.Select(t => "Mission/own_" + t.Id).ToArray());

            // And what flies up from there when it is claimed.
            menu.Tap("Claim/own_" + Old);
            menu.Pass(120);
            Shows(menu, "Flight", "Reward 1");
        }

        [Test]
        public void LoginOfToday()
        {
            using var menu = new PaperMenu(HomePlaces.All().Append(new MenuPlace(LoginPopUp.AllDays, _ => { })).ToArray());
            HomeMovesTests.Rewards(menu.Player);
            Days(menu.Player.Login);
            menu.Start();
            menu.Pass(1000);
            Assert.IsInstanceOf<LoginPopUp>(menu.Desk.PopUp);
            Shows(menu, "Login", "Day/start/0", "Day/start/1", "Day/start/2", "Day/start/3");
            Shows(menu, "Login", "Today/start");
        }

        [Test]
        public void LoginOfEveryDay()
        {
            using var menu = new PaperMenu(MenuPagesPlaces.All().ToArray());
            _ = menu.Player.WithMenuPages();
            Days(menu.Player.Login);
            menu.Start();
            menu.Desk.Go("LoginRewards");
            menu.Pass(1000);
            Shows(menu, "LoginRewards", "Day/start/0", "Day/start/1", "Day/start/2", "Day/start/3");
        }

        private static void Days(LoginInfo login)
        {
            login.Tracks[0].Claimed = 0;
            for (var i = 0; i < Things.Length; i++) login.Tracks[0].Days[i].Rewards = Goods(Things[i].Id);
        }

        [Test]
        public void DropsOfAStage()
        {
            using var menu = new PaperMenu(Game.Quests.Tests.ScreenshotTests.Everything());
            _ = new QuestCalls(menu.Player, PaperMenu.Config)
            {
                Drop = page => page.Tables = new[] { new ShownDrops { Lines = Things.Select(t => new ShownDrop { Thing = new DropThing { Kind = Menu.Things.IsUnit(t.Id) ? DropKind.Unit : DropKind.Equipment, Id = t.Id, Count = 1 }, ChanceBp = 2500, Percent = "25.00" }).ToArray() } },
            };
            menu.Start();
            menu.Desk.Go("Quests");
            menu.Pass(1000);
            Assert.IsTrue(menu.Desk.Open(new StagePopUp("s1_3")));
            menu.Pass(1000);
            menu.Scroll(4000);
            menu.Pass(300);
            Shows(menu, "Drops", "Drop/0/0", "Drop/0/1", "Drop/0/2", "Drop/0/3");
        }

        [Test]
        public void ChoiceOfASummon()
        {
            var (menu, summon) = SummonScreenTests.Open(Folder());
            using var _1 = menu;
            summon.Banners[1].Info.Next.Tiers[0].Items = Things.Select(t => new ItemChance { Id = t.Id, Percent = "0.1" }).ToArray();
            summon.Banners[1].Info.Next.Tiers[1].Items = Array.Empty<ItemChance>();
            menu.Start();
            SummonScreenTests.ToBanner(menu, "ba_std");
            menu.Tap("Counter");
            menu.Pass(1000);
            Shows(menu, "Choice", Things.Select(t => "Pick/" + t.Id).ToArray());
            for (var i = 0; i < 3; i++) Assert.AreEqual(Kinds[i], Corner(menu, "Pick/" + Things[i].Id), Things[i].Id);
        }

        /// <summary>Two and more lie as cards; one alone has the glass for itself (RevealPopUp, review of T-261).</summary>
        [Test]
        public void WhatASummonBrought()
        {
            var (menu, _) = SummonScreenTests.Open(Folder());
            using var _1 = menu;
            menu.Start();
            foreach (var some in new[] { Things, Things.Take(1).ToArray(), Things.Skip(1).Take(1).ToArray() })
            {
                var reveal = new RevealPopUp(some.Select(t => new RevealCard(t.Id, SummonTier.Star4, false, false, ReceivedAs.Item)).ToArray(), (12, 90), null, () => { });
                menu.Desk.Open(reveal);
                for (var i = 0; i < 3000 && !reveal.AllStand; i++)
                {
                    if (menu.Has("Open")) menu.Tap("Open");
                    else if (!menu.Has("Card/1")) menu.Tap("Close");
                    menu.Pass(50);
                }
                menu.Pass(1000);
                menu.WritePieces("Own-Reveal-" + some.Length, "tall");
                var painted = menu.Pieces.Where(p => p.Id.StartsWith("Card/", StringComparison.Ordinal)).Select(p => p.Picture.Replace("face_", "head_")).ToArray();
                CollectionAssert.IsSubsetOf(some.Select(t => t.Picture), painted);
                if (some.Length > 1)
                    for (var i = 0; i < 3; i++)
                    {
                        var card = menu.Pieces.Single(p => p.Id.StartsWith("Card/", StringComparison.Ordinal) && p.Picture.Replace("face_", "head_") == Things[i].Picture).Id;
                        Assert.AreEqual(Kinds[i], Corner(menu, card[..card.LastIndexOf('/')]), Things[i].Id);
                    }
                menu.Desk.Close(reveal);
                menu.Pass(1000);
            }
        }

        /// <summary>A banner for a weapon shows it as large as another shows its hero.</summary>
        [Test]
        public void BannerOfAWeapon()
        {
            var (menu, _) = SummonScreenTests.Open(Folder());
            using var _1 = menu;
            menu.Start();
            SummonScreenTests.ToBanner(menu, "ba_gear");
            menu.Pass(1000);
            menu.WritePieces("Own-Banner", "tall");
            Assert.AreEqual("item_clapper_spear", menu.Part("Stage/Whole").Art);
        }

        /// <summary>In a chest, beside the chests, and what it all came to (DropsPage, review of T-261).</summary>
        [Test]
        public void ChestsAfterAFight()
        {
            using var at = new ChestTests.Stand { As = "s1_5" };
            at.Calls.Own = new[] { Old, Polished, Best }.Select(id => ResultCalls.Thing(DropKind.Equipment, id, 1)).Append(ResultCalls.Thing(DropKind.Currency, "gold", 1000)).ToArray();
            at.Calls.Luck = Array.Empty<DropThing>();
            at.Calls.Also = reply => reply.Received.Lines = reply.Received.Lines.Concat(Things.Select(t => new ReceivedLine { As = ReceivedAs.Goods, Id = t.Id, Count = 1 })).ToArray();
            at.ToTheDrops();
            at.Menu.Pass(8000);
            at.Menu.WritePieces("Own-Chests", "tall");
            string[] Painted(string part) => at.Menu.Pieces.Where(p => p.Id.StartsWith(part, StringComparison.Ordinal)).Select(p => p.Picture).ToArray();
            CollectionAssert.IsSubsetOf(Things.Take(3).Select(t => t.Picture), Painted("Drop/"));
            CollectionAssert.Contains(Painted("More/"), Things[3].Picture); // a weapon that dropped is in its chest, and not beside it once more
        }

        [Test]
        public void LevelsOfTheRaid()
        {
            using var menu = new PaperMenu(RoomPlaces.All().Concat(QuestPlaces.All()).Append(RaidPlaces.Raid()).ToArray());
            _ = new QuestCalls(menu.Player, PaperMenu.Config);
            var raid = new RaidCalls(menu.Player, PaperMenu.Config);
            (raid.Info.Levels[0].Always, raid.Info.Levels[0].Full) = (Goods(Old, Polished), Goods(Best, Hero));
            menu.Start();
            menu.Desk.Go(RaidPlaces.Id);
            menu.Pass(1000);
            menu.Tap("Start");
            menu.Pass(1000);
            menu.Scroll(4000);
            menu.Pass(300);
            Shows(menu, "Raid", "Level/0/Gives/0", "Level/0/Gives/1", "Level/0/Gives/2", "Level/0/Gives/3");
        }

        [Test]
        public void EndOfAnArenaFight()
        {
            using var app = new ArenaApp();
            app.Arena.Gives = Things.Select(t => (t.Id, 1L)).ToArray();
            app.Go();
            app.Tap("Row/1");
            app.Tap(MenuFrame.Main, 1000);
            app.Menu.Pass(Game.ArenaScreens.EntrancePopUp.StandsMs);
            app.Scene();
            app.Play(50);
            app.Menu.Desk.End();
            app.Back();
            app.ToTheEnd();
            app.Menu.Pass(1000);
            Shows(app.Menu, "Arena", Things.Select(t => "Got/" + t.Id).ToArray());
        }

        [Test]
        public void OffersOfAShop()
        {
            using var menu = new PaperMenu(ShopPlaces.Shop());
            var shops = menu.Player.WithShops();
            shops.Shops.Clear();
            foreach (var shop in new[] { "sh_new", "sh_next" })
                shops.Shops.Add(new ShopPageInfo
                {
                    Shop = new ShopInfo { Id = shop },
                    MostAtOnce = 9,
                    Lines = new[] { new ShopLineInfo { Id = "pack", Seen = "seen", Gives = Goods(Things.Select(t => t.Id).ToArray()), Price = Goods("gold"), Stock = 9 } },
                });
            menu.Start();
            menu.Tap("Tabs/Shop");
            menu.Pass(1000);
            const string Offer = "Offer/sh_new/pack";
            Shows(menu, "Shop", Offer + "/Gives/0", Offer + "/Gives/1", Offer + "/Gives/2");
            Shows(menu, "Shop", Offer + "/Picture");
            menu.Tap(Offer);
            menu.Pass(1000);
            Shows(menu, "Shop-buy", "Gives/0", "Gives/1", "Gives/2", "Gives/3");
        }

        /// <summary>What a hero wears: on the page of the hero (UnitPage, review of T-261) and on the page of Auto.</summary>
        [Test]
        public void WhatAHeroWears()
        {
            using var menu = new PaperMenu(UnitPlaces.All().Append(Game.AutoSettings.UnitAutos.Place()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems().WithAutos(new Dictionary<long, BattleAuto>());
            (menu.Player.Items.Single(i => i.Id == 301).Item, menu.Player.Items.Single(i => i.Id == 305).Item) = (Old, Polished);
            menu.Player.Wears(101, 0, 301);
            menu.Player.Wears(101, 1, 305);
            menu.Start();
            menu.Desk.Go(new UnitPage(101));
            menu.Pass(1000);
            Shows(menu, "Hero", "Worn/0/Icon", "Worn/1/Icon");
            Assert.IsTrue(menu.Tap(UnitPlaces.Auto));
            menu.Pass(1000);
            Shows(menu, "Auto", "Equip1/Icon", "Equip2/Icon");
        }

        private static string Folder() => Path.Combine(Path.GetTempPath(), "own-" + Guid.NewGuid().ToString("N"));

        /// <summary>
        /// Who asks for the sign of a thing by its id, and why that is right there. All others ask Things.Show or Things.Picture. A new page that does not is named here, before a player sees a sword for a hammer.
        /// </summary>
        private static readonly Dictionary<string, string> Asks = new()
        {
            ["Menu/Logic/Things.cs"] = "it is the one that is asked",
            ["ShopScreens/Logic/ShopArt.cs"] = "only for more room, which is no thing of the config",
            ["ShopScreens/Logic/ShopWords.cs"] = "passes it on",
            ["ShopScreens/Logic/Offer.cs"] = "the price: always goods",
            ["ShopScreens/Logic/RoomPopUp.cs"] = "more room",
            ["Results/Logic/DropsPage.cs"] = "beside the own picture",
            ["Town/Logic/ExchangePage.cs"] = "beside the own picture",
            ["Town/Logic/ForgePage.cs"] = "beside the own picture",
            ["RaidScreens/Logic/RaidPage.cs"] = "the cores of the raid",
            ["ArenaScreens/Logic/ArenaPage.cs"] = "the medals of the arena",
            ["Home/Logic/ItemsPage.cs"] = "the purse: goods",
            ["FirstSession/Logic/GrowViews.cs"] = "the books",
            ["Equip/Logic/ItemGrowPage.cs"] = "what it costs: goods",
            ["Units/Logic/UnitGrowPage.cs"] = "what it costs: goods",
            ["Units/Logic/MaterialPage.cs"] = "goods. What is worn and heroes come as cards of their own",
        };

        [Test]
        public void NoPageAsksForTheSignAlone()
        {
            var game = Path.Combine(KitFiles.Assets, "Game");
            var asks = Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(game, f).Replace('\\', '/')).Where(f => !f.Contains("/Tests/"))
                .Where(f => Regex.IsMatch(File.ReadAllText(Path.Combine(game, f)), @"\b(Things|ShopWords|ShopArt)\.Icon\(|static string Icon\(string id\)")).ToArray();
            CollectionAssert.AreEquivalent(Asks.Keys, asks, "ask Things.Show or Things.Picture for a thing, or say here why its sign is right");
        }
    }
}
