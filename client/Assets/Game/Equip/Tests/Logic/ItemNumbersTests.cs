using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Equip.Tests
{
    /// <summary>T-244: every number on the page of an item is that of the server, and all of them are of the same moment.</summary>
    public sealed class ItemNumbersTests
    {
        private const long Hammer = 41, Spear = 42;

        /// <summary>A server on which no two numbers are alike, so that none can stand in the place of another.</summary>
        private sealed class Odd : IDisposable
        {
            public readonly List<long> Asked = new List<long>();
            public readonly List<int> Levels = new List<int>();
            public readonly PaperMenu Menu;
            public int Answers;

            public Odd()
            {
                Menu = new PaperMenu(UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
                Menu.Player.WithUnits();
                Menu.Player.Items.Add(new ItemInfo { Id = Hammer, Item = "eq_yoke_hammer", Level = 3, Breaks = 4 });
                Menu.Player.Items.Add(new ItemInfo { Id = Spear, Item = "eq_worn_clapper_spear", Level = 6, Breaks = 2 });
                Menu.Server
                    .Read<GetItemRequest, GetItemReply>("IEquipmentService/GetItem", r =>
                    {
                        Asked.Add(r.ItemId);
                        Answers++;
                        return new GetItemReply { Item = Look(r.ItemId, Item(r.ItemId).Level), MaxLevel = 9, MaxBreaks = 10 };
                    })
                    .Read<EnhanceRequest, ItemPreview>("IEquipmentService/GetEnhancePreview", r =>
                    {
                        Levels.Add(r.ToLevel);
                        return new ItemPreview { Seen = "seen", Step = new ItemStep { After = Look(r.ItemId, r.ToLevel) } };
                    });
                Menu.Start();
            }

            public ItemInfo Item(long id) => Menu.Player.Items.Single(i => i.Id == id);

            public ItemLook Look(long id, int level)
            {
                var item = Item(id);
                return new ItemLook
                {
                    Item = new ItemInfo { Id = id, Item = item.Item, Level = level, Breaks = item.Breaks },
                    Stars = PaperMenu.Config.Tables.EquipmentTable.FindById(item.Item).Stars,
                    Numbers = new ItemNumbersInfo { Hp = 1000 + 10 * level + (int)id, Atk = 2000 + 20 * level + (int)id, Def = 3000 + 30 * level + (int)id, StrengthBp = 10000, PowerBp = 10000, CooldownMs = 12_300 },
                };
            }

            public void Open(long id)
            {
                Menu.Desk.Go(new ItemPage(id));
                Menu.Pass(1000);
            }

            public void Dispose() => Menu.Dispose();
        }

        [TestCase(Hammer)]
        [TestCase(Spear)]
        public void EachNumberIsThatOfTheServer(long id)
        {
            using var odd = new Odd();
            odd.Open(id);
            var (menu, item) = (odd.Menu, odd.Item(id));
            var row = PaperMenu.Config.Tables.EquipmentTable.FindById(item.Item);
            string Text(string part) => menu.Part(part).Text!;
            Assert.AreEqual(item.Level + "/9", Text("Level"));
            Assert.AreEqual(item.Breaks.ToString(), Text("Star/Now"));
            Assert.AreEqual((row.Stars, 5), (menu.Part("Stars").Count, menu.Part("Stars").Max));
            Assert.AreEqual(id == Hammer ? 5 : 3, row.Stars);
            long[] Of(ItemNumbersInfo n) => new long[] { n.Hp, n.Atk, n.Def };
            var (now, then) = (Of(odd.Look(id, item.Level).Numbers), Of(odd.Look(id, item.Level + 1).Numbers));
            var names = new[] { "HP", "ATK", "DEF" };
            for (var i = 0; i < 3; i++)
            {
                Assert.AreEqual((names[i], Written.Number(now[i])), (Text("Value/" + i + "/Name"), Text("Value/" + i)));
                Assert.AreEqual((names[i], Written.Number(now[i]), Written.Number(then[i])), (Text("Next/" + i + "/Name"), Text("Next/" + i + "/Now"), Text("Next/" + i + "/Then")));
            }
            Assert.AreEqual(("Lv " + item.Level, "Lv " + (item.Level + 1), 9 - item.Level + " levels to go"), (Text("Next/From"), Text("Next/Level"), Text("Next/ToGo")));
            CollectionAssert.AreEqual(new[] { item.Level + 1 }, odd.Levels, "one level ahead, and asked once");
            Assert.AreEqual("12.3s", Text("Skill/Time"));
            if (id == Hammer) Assert.AreEqual("Boss Break bar -1,500", Text("Skill/Break"));
            else Assert.IsFalse(menu.Has("Skill/Break"), "this one has none");
        }

        [Test]
        public void EnhanceIsForThisItem()
        {
            using var odd = new Odd();
            odd.Open(Spear);
            odd.Asked.Clear();
            odd.Menu.Tap("Enhance");
            odd.Menu.Pass(1000);
            Assert.IsInstanceOf<ItemEnhancePage>(odd.Menu.Desk.Page);
            CollectionAssert.AreEqual(new[] { Spear }, odd.Asked);
            Assert.AreEqual("Old Breach Spear", odd.Menu.Part("Name").Text);
        }

        /// <summary>After a step he comes back while the line is slow: the new level, and no number of before. With the answer all of them are new.</summary>
        [Test]
        public void AfterAStepNoOldNumberStandsBesideTheNewLevel()
        {
            using var menu = new PaperMenu(UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            menu.Player.Wallet["enhance_small"] = 60;
            menu.Start();
            menu.Desk.Go(new ItemPage(301));
            menu.Pass(1000);
            Assert.AreEqual(("5/10", "56", "60"), (menu.Part("Level").Text, menu.Part("Value/1").Text, menu.Part("Next/1/Then").Text));
            menu.Tap("Enhance");
            menu.Pass(1000);
            menu.Tap(MenuFrame.Main);
            menu.Pass(10_000);
            Assert.AreEqual(6, menu.Player.Items.Single(i => i.Id == 301).Level);
            menu.Hold = true;
            menu.Tap("Back");
            menu.Pass(1000);
            Assert.IsInstanceOf<ItemPage>(menu.Desk.Page);
            Assert.AreEqual("6", menu.Part("Level").Text);
            Assert.IsNull(menu.Part("Value/1").Text);
            Assert.AreEqual((State.Loading, State.Loading), (menu.Part("Next").State, menu.Part("Skill/Coming").State));
            foreach (var part in new[] { "Next/Level", "Next/1/Now", "Next/1/Then", "Skill/Time", "Skill/Words" }) Assert.IsFalse(menu.Has(part), part);
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual(("6/10", "60", "Lv 7", "60", "63"), (menu.Part("Level").Text, menu.Part("Value/1").Text, menu.Part("Next/Level").Text, menu.Part("Next/1/Now").Text, menu.Part("Next/1/Then").Text));
        }

        /// <summary>The page asks twice. The first answer comes late, and is not heard.</summary>
        [Test]
        public void AnAnswerToAnOlderQuestionIsNotHeard()
        {
            using var odd = new Odd();
            var menu = odd.Menu;
            menu.Pass(1000);
            menu.Hold = true;
            odd.Open(Hammer);
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(300);
            menu.LetOneCome();
            menu.Pass(300);
            Assert.IsNull(menu.Part("Value/1").Text, "that was the answer to the first question");
            menu.Hold = false;
            menu.Pass(1000);
            Assert.AreEqual(Written.Number(odd.Look(Hammer, 3).Numbers.Atk), menu.Part("Value/1").Text);
        }

        /// <summary>The menus knew an older level than the server: the page does not wait for ever.</summary>
        [Test]
        public void TheServerKnowsBetter()
        {
            using var odd = new Odd();
            odd.Menu.Pass(1000);
            odd.Item(Hammer).Level = 7; // the menus have read 3
            odd.Open(Hammer);
            Assert.AreEqual(("7/9", "Lv 8"), (odd.Menu.Part("Level").Text, odd.Menu.Part("Next/Level").Text));
        }

        /// <summary>The two pages lead to each other. However often he goes to and fro, each is open once.</summary>
        [TestCase(false)]
        [TestCase(true)]
        public void ToAndFroOpensNothingTwice(bool enhanceFirst)
        {
            using var odd = new Odd();
            var menu = odd.Menu;
            menu.Desk.Go(enhanceFirst ? (MenuPage)new ItemEnhancePage(Hammer) : new ItemPage(Hammer));
            menu.Pass(1000);
            var depth = menu.Desk.Way.Depth;
            for (var round = 0; round < 20; round++)
            {
                var enhances = menu.Desk.Page is ItemEnhancePage;
                Assert.IsTrue(menu.Tap(enhances ? "Info" : "Enhance"));
                menu.Pass(1000);
                Assert.AreEqual(enhances ? typeof(ItemPage) : typeof(ItemEnhancePage), menu.Desk.Page!.GetType(), "round " + round);
                Assert.LessOrEqual(menu.Desk.Way.Depth, depth + 1);
            }
        }

        /// <summary>A worn, a polished and a real one have the same picture: the stars on the card say which it is, also when the list has walked.</summary>
        [Test]
        public void TheCardSaysHowManyStars()
        {
            using var menu = new PaperMenu(UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
            var kinds = new[] { "eq_worn_clapper_spear", "eq_polished_clapper_spear", "eq_clapper_spear" };
            menu.Player.WithUnits().WithGear();
            for (var i = 0; i < 300; i++) menu.Player.Items.Add(new ItemInfo { Id = 1000 + i, Item = kinds[i % 3], Level = 1 + i % 10 });
            menu.Start();
            foreach (var place in new[] { EquipPlaces.List, EquipPlaces.Sell })
            {
                menu.Desk.Go(place);
                menu.Pass(1000);
                var seen = new HashSet<int>();
                foreach (var far in new[] { 0f, 1500, 4000, 7000, 9000 })
                {
                    menu.Scroll(far);
                    menu.Pass(300);
                    foreach (var id in menu.Ids.Where(i => i.StartsWith("Card/", StringComparison.Ordinal) && i != "Card/End").ToArray())
                    {
                        var stars = menu.Part(id).Icons.Length;
                        var card = menu.Pieces.First(p => p.Id == id + "/Icon").Box;
                        var drawn = menu.Pieces.Count(p => p.Id.StartsWith(id + "/Sign ", StringComparison.Ordinal) && Math.Abs(p.Box.MiddleX - card.MiddleX) < 84 && Math.Abs(p.Box.MiddleY - card.MiddleY) < 84);
                        Assert.AreEqual(stars, drawn, place + " " + id + " at " + far);
                        seen.Add(stars);
                    }
                }
                CollectionAssert.AreEquivalent(new[] { 3, 4, 5 }, seen);
            }
            Assert.AreEqual(3, ItemCards.Small(menu.Desk, menu.Player.Items[0]).Icons.Length);
            Assert.AreEqual(5, ItemCards.Small(menu.Desk, menu.Player.Items[2]).Icons.Length);
        }
    }
}
