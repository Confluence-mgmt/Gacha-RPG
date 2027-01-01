using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleOverlay;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Equip.Tests
{
    /// <summary>T-244: a thing looks the same wherever it is shown, and as in the fight.</summary>
    public sealed class ItemPictureTests
    {
        private static string Plainly(string item) => item.Replace("eq_", "").Replace("worn_", "").Replace("polished_", "");

        [Test]
        public void EveryItemHasItsOwn()
        {
            var pictures = new Dictionary<string, string>();
            foreach (var item in PaperMenu.Config.Tables.EquipmentTable.All)
            {
                var (art, tint) = Things.Picture(item.Id);
                Assert.AreEqual(FightWords.PictureOf(item.Id), art, item.Id + ": the same as in the fight");
                Assert.IsNull(tint, "it has its own colors");
                Assert.IsTrue(File.Exists(Path.Combine(KitFiles.Assets, "Game/BattleOverlay/Resources/Looks/Plain/Pictures", art + ".png")), item.Id + " needs " + art);
                // A worn or polished one is the same thing. Nothing else shares.
                if (pictures.TryGetValue(art, out var other)) Assert.AreEqual(other, Plainly(item.Id), art);
                pictures[art] = Plainly(item.Id);
            }
            CollectionAssert.AreEquivalent(Things.Painted.Select(p => "item_" + p), pictures.Keys, "so many are held at once at most, and no picture without a thing");
        }

        /// <summary>The sign of each kind, by the color of its card. "": the card is dull and has no color.</summary>
        private static readonly Dictionary<string, string> KindOf = new Dictionary<string, string>
        {
            [""] = "",
            ["physical"] = "icon_blade",
            ["magic"] = "icon_staff",
            ["heal"] = "icon_heal",
            ["defense"] = "icon_shield",
            ["support"] = "icon_horn",
        };

        private static PaperMenu Open(Glass glass, Action<FakePlayer>? with = null)
        {
            var menu = new PaperMenu(glass, UnitPlaces.All().Concat(EquipPlaces.All()).ToArray());
            menu.Player.WithUnits().WithGear().WithItems();
            with?.Invoke(menu.Player);
            menu.Start();
            return menu;
        }

        private static void Go(PaperMenu menu, MenuPage page)
        {
            menu.Desk.Go(page);
            menu.Pass(1000);
        }

        [Test]
        public void ThePagesOfAnItemShowIt()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass);
            foreach (var item in menu.Player.Items.GroupBy(i => i.Item).Select(g => g.First()).ToArray())
                foreach (var page in new MenuPage[] { new ItemPage(item.Id), new ItemEnhancePage(item.Id), new ItemBreakPage(item.Id) })
                {
                    Go(menu, page);
                    var shown = menu.Pieces.Single(p => p.Id == "Picture");
                    Assert.AreEqual((FightWords.PictureOf(item.Item), ""), (shown.Picture, shown.Tint), page.GetType().Name + " " + item.Item);
                }
        }

        /// <summary>Lists, the columns, choosing and selling: each card its own thing, and the sign of its kind small beside it.</summary>
        [Test]
        public void EachCardOfAListShowsItsThing()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass, p =>
                {
                    p.Items.AddRange(PaperMenu.Config.Tables.EquipmentTable.All.Select((e, i) => new Game.Contracts.ItemInfo { Id = 900 + i, Item = e.Id, Level = 2 }));
                    p.Wears(101, 0, 301);
                });
                void Look(string where, int least)
                {
                    var cards = menu.Pieces.Where(p => p.Id.EndsWith("/Icon") && p.Picture.StartsWith("item_")).ToArray();
                    Assert.GreaterOrEqual(cards.Length, least, name + " " + where);
                    foreach (var card in cards)
                    {
                        var kind = menu.Pieces.Single(p => p.Id == card.Id.Replace("/Icon", "/Kind"));
                        var id = card.Id.Replace("/Icon", "");
                        Assert.AreEqual("icon_" + menu.Part(id).Icon, kind.Picture, id);
                        Assert.AreEqual(KindOf[menu.Part(id).Tint is "off" or null ? "" : menu.Part(id).Tint!], menu.Part(id).Tint is "off" or null ? "" : kind.Picture, id);
                        Assert.Less(kind.Box.Width, card.Box.Width / 2, name + " " + card.Id);
                    }
                }
                foreach (var place in new[] { EquipPlaces.List, EquipPlaces.Enhance, EquipPlaces.Break, EquipPlaces.Sell })
                {
                    menu.Desk.Go(place);
                    menu.Pass(1000);
                    Look(place, 20);
                    Assert.AreEqual(Things.Painted.Count, menu.Pieces.Where(p => p.Id.EndsWith("/Icon") && p.Picture.StartsWith("item_")).Select(p => p.Picture).Distinct().Count(), "no more pictures than things, however many cards");
                }
                menu.Desk.Go(UnitPlaces.Columns, 1);
                menu.Pass(1000);
                Look("columns", 1);
                Go(menu, new WearPage(101, 0, (_, __, ___) => { }));
                Look("wear", 3);
            }
        }

        /// <summary>240 pixels at a side: more than about twice that is mud.</summary>
        [Test]
        public void ItIsLargeAndNotBlurred()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                Go(menu, new ItemPage(301));
                var box = menu.Place("Picture");
                Assert.IsTrue(box.Width >= 270 && box.Width <= 480, name + " " + box);
                Assert.AreEqual(box.Width, box.Height, .5f, name);
                Assert.LessOrEqual(box.Bottom, menu.Place("Values").Y + 1, name + ": the values hide nothing of it");
                Assert.GreaterOrEqual(box.Y, menu.Place("Title").Bottom, name);
            }
        }

        /// <summary>Time and Break side by side, and what the next level brings with the way to it.</summary>
        [Test]
        public void ThePageSaysWhatItDoesAndWhatComesNext()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass);
            Go(menu, new ItemPage(301));
            var skill = PaperMenu.Config.Tables.SkillTable.FindById(PaperMenu.Config.Tables.EquipmentTable.FindById("eq_clapper_spear").Skill);
            Assert.AreEqual(skill.BreakValue > 0, menu.Has("Skill/Break"));
            StringAssert.EndsWith("s", menu.Part("Skill/Time").Text);
            var item = menu.Player.Items.Single(i => i.Id == 301);
            Assert.AreEqual("Lv " + (item.Level + 1), menu.Part("Next/Level").Text);
            Assert.IsNotNull(menu.Part("Next/1/Then").Text, "ATK grows");
            Assert.IsFalse(menu.Server.Calls.Contains("Enhance"), "looking costs nothing");
            menu.Tap("Enhance");
            menu.Pass(1000);
            Assert.IsInstanceOf<ItemEnhancePage>(menu.Desk.Page);
        }

        [Test]
        public void AtTheTopNothingComesNextAndTheButtonSaysSo()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass, p => p.Items.Single(i => i.Id == 301).Level = 10);
            Go(menu, new ItemPage(301));
            Assert.IsFalse(menu.Has("Next/1/Then"));
            Assert.AreEqual("off", menu.Part("Enhance").Tint);
            menu.Tap("Enhance");
            menu.Pass(300);
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp);
            Assert.IsInstanceOf<ItemPage>(menu.Desk.Page);
        }

        [Test]
        public void TheWordsOfThePageFit()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass, p => p.Items.AddRange(PaperMenu.Config.Tables.EquipmentTable.All.Select((e, i) => new Game.Contracts.ItemInfo { Id = 900 + i, Item = e.Id, Level = i % 2 == 0 ? 9 : 10, Breaks = 10 })));
                foreach (var item in menu.Player.Items.Where(i => i.Id >= 900).ToArray())
                {
                    Go(menu, new ItemPage(item.Id));
                    CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Kind == PieceKind.Word && !Letters.Fit(p, menu.Look)).Select(p => $"{p.Id} \"{p.Text}\""), name + " " + item.Item);
                }
            }
        }
    }
}
