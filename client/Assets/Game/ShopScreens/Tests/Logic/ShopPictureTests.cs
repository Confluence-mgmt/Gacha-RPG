using System.Linq;
using Game.Menu.Tests;
using NUnit.Framework;

namespace Game.ShopScreens.Tests
{
    /// <summary>Where the shop stands on the glass, against README.md, and its pieces for the preview. The same in Unity: ShopSceneTests.cs.</summary>
    public sealed class ShopPictureTests
    {
        /// <summary>Left, right, top, bottom on a glass 1871 high without a rim.</summary>
        internal static readonly (string Id, float Left, float Right, float Top, float Bottom)[] Table =
        {
            ("MoreRoom", 30, 221, 66, 168),
            // T-249: without the shop for money the groups begin right under the head (bottom 181), and two of them grow by a quarter. Before: 487, 570 and 1114.
            ("Group/sh_market", 208, 872, 205, 271),
            ("Offer/sh_market/market_pack", 87, 993, 288, 734),
            ("Offer/sh_tokens/tokens_break", 87, 993, 921, 1367),
        };

        [Test]
        public void TheShopStandsAsInTheTable()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                PictureTable.Holds(menu, glass, name, Table);
            }
        }

        /// <summary>Only a plate that is nothing but ground may run to the edge of the glass, as that of every bar does.</summary>
        [Test]
        public void TheHeadStaysInside()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                var out_ = menu.Pieces.Where(p => p.Counts != "art" && p.Counts != "scrim" && p.Window == null && (p.Box.Y < glass.Above || p.Box.Bottom > glass.Height - glass.Below || p.Box.X < 0 || p.Box.Right > glass.Width));
                CollectionAssert.IsEmpty(out_.Select(p => p.Id), name);
                Assert.AreEqual(0, menu.Pieces.First(p => p.Id == "Head").Box.Y, name + ": its ground still reaches the edge");
                Assert.AreEqual("bar_top-panel", menu.Pieces.First(p => p.Id == "Head").Picture, name + ": its own bar, the gold lines of Home would run through its words");
            }
        }

        /// <summary>Find 13: each group has a place of its own behind it, each offer its own thing, and no word of an offer is larger than its price.</summary>
        [Test]
        public void EachOfferHasItsOwnPictureAndThePriceIsTheLargestWord()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                Assert.AreNotEqual(menu.Part("Offer/sh_market/market_pack").Art, menu.Part("Offer/sh_tokens/tokens_break").Art);
                var things = new System.Collections.Generic.List<string>();
                foreach (var (shop, line) in new[] { ("sh_market", "market_pack"), ("sh_market", "market_gold"), ("sh_market", "market_daily"), ("sh_tokens", "tokens_break"), ("sh_tokens", "tokens_unit") })
                {
                    var id = "Offer/" + shop + "/" + line;
                    if (!menu.Has(id)) menu.Tap("After/" + shop);
                    menu.Pass(1000);
                    things.Add(menu.Part(id + "/Picture").Art!);
                    Assert.GreaterOrEqual(menu.Place(id + "/Picture").Width, 200, name + " " + id);
                    var words = menu.Pieces.Where(p => p.Kind == UiKit.PieceKind.Word && p.Id.StartsWith(id + "/", System.StringComparison.Ordinal)).ToArray();
                    var price = words.Single(p => p.Id.StartsWith(id + "/Price/0", System.StringComparison.Ordinal));
                    Assert.IsTrue(words.Where(p => !p.Id.Contains("/Price/")).All(p => menu.Look.Role(p.Role).Size < menu.Look.Role(price.Role).Size), name + " " + id);
                }
                Assert.AreEqual(things.Count, things.Distinct().Count(), string.Join(" ", things));
            }
        }

        /// <summary>T-145 changes what is sold: one offer, or thirty groups of thirty. Everything can be reached, nothing lies on anything else, and the words fit.</summary>
        [Test]
        public void AnyNumberOfOffersAndGroups([Values(1, 3, 30)] int groups, [Values(1, 30)] int offers)
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Many(glass, groups, offers);
                var where = $"{name}, {groups} groups of {offers}";
                var cards = menu.Ids.Where(i => i.StartsWith("Offer/", System.StringComparison.Ordinal) && i.Count(c => c == '/') == 2).ToArray();
                Assert.AreEqual(groups, cards.Length, where);
                Assert.AreEqual(offers > 1, menu.Has("After/sh_new0"), where);
                for (var i = 1; i < cards.Length; i++)
                {
                    Assert.GreaterOrEqual(menu.Place("Group/sh_new" + i).Y, menu.Place(cards[i - 1]).Bottom, where);
                    Assert.AreNotEqual(menu.Part(cards[i - 1]).Art, menu.Part(cards[i]).Art, where + ": neighbors look different");
                }
                Assert.AreEqual(offers > 12, menu.Has("Dots/sh_new0"), where);
                Assert.IsFalse(offers > 12 && menu.Has("Dot/sh_new0/0"), where + ": nobody reads thirty dots");
                Touch.Apart(menu, where);
                for (var i = 0; i < 3 && offers > 1; i++)
                {
                    CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Kind == UiKit.PieceKind.Word && !UiKit.Tests.Letters.Fit(p, menu.Look)).Select(p => $"{p.Id} \"{p.Text}\""), where);
                    Assert.IsTrue(menu.Tap("After/sh_new0"), where);
                    menu.Pass(1000);
                }
            }
        }

        /// <summary>Everything the config sells has a picture that is there, and a counter that never closes has its own place behind it.</summary>
        [Test]
        public void WhatIsSoldHasAPicture()
        {
            var tables = PaperMenu.Config.Tables;
            var shops = ShopArt.Of(new[] { "sh_tokens", "sh_arena", "sh_guild", "sh_market" });
            CollectionAssert.AreEqual(new[] { "banner_shrine_light", "banner_yard", "banner_join", "banner_market" }, shops);
            var root = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(UiKit.Tests.KitFiles.Assets, "../../config/shop.json")));
            var sold = root["shops"]!.SelectMany(s => s["lines"]!).Select(l => (string?)l["gives"]![0]!["id"] ?? (string)l["gives"]![0]!["kind"]!).Distinct().ToArray();
            Assert.IsNotEmpty(sold);
            foreach (var thing in sold) Assert.AreNotEqual("chest", ShopArt.Icon(thing), thing + ": a chest says nothing about what is in it");
            CollectionAssert.IsEmpty(sold.GroupBy(Seen).Where(g => g.Count() > 1).Select(g => string.Join(" = ", g)).Where(g => !g.Contains("_king")), "two things look the same");
            Assert.IsNotNull(tables);
        }

        private static string Seen(string id) => string.Join("+", ShopArt.Parts("It", "list", 0, 0, 100, id).Select(e => e.Art + "/" + e.Tint));

        [Test]
        public void TheArrowsAreAPair()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                Assert.AreEqual(("icon_before", "icon_next"), (menu.Part("Before/sh_market").Art, menu.Part("After/sh_market").Art));
                var (before, after) = (menu.Place("Before/sh_market"), menu.Place("After/sh_market"));
                Assert.AreEqual(glass.Width, before.MiddleX + after.MiddleX, 1, name + ": as far from one side as from the other");
                Assert.AreEqual((before.Y, before.Width, before.Height), (after.Y, after.Width, after.Height), name);
            }
        }

        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                menu.WritePieces("Shop", name);
                menu.Tap("Offer/sh_market/market_pack");
                menu.Pass(1000);
                menu.WritePieces("Shop-buy", name);
                menu.Tap("Close");
                menu.Pass(500);
                menu.Tap("MoreRoom");
                menu.Pass(1000);
                menu.WritePieces("Shop-room", name);
                menu.Tap("Close");
                menu.Pass(500);
                foreach (var shop in new[] { "sh_market", "sh_market", "sh_tokens" })
                {
                    menu.Tap("After/" + shop);
                    menu.Pass(1000);
                }
                menu.WritePieces("Shop-next", name);
            }
        }

        [Test]
        public void ManyForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Many(glass, 30, 30);
                menu.WritePieces("Shop-many", name);
            }
        }

        /// <summary>Groups that this app does not know, with as much in them as there can be.</summary>
        private static PaperMenu Many(UiKit.Glass glass, int groups, int offers) => Open(glass, shops =>
        {
            shops.Shops.Clear();
            for (var g = 0; g < groups; g++)
                shops.Shops.Add(new Contracts.ShopPageInfo
                {
                    Shop = new Contracts.ShopInfo { Id = "sh_new" + g },
                    MostAtOnce = 100,
                    Lines = Enumerable.Range(0, offers).Select(i => new Contracts.ShopLineInfo
                    {
                        Id = "line" + i,
                        Seen = "seen",
                        Gives = Net.Tests.FakePlayer.Goods(("soul", 999_999), ("gold", 999_999), ("xp_big", 9), ("break_stone", 1), ("enhance_small", 5)),
                        Price = Net.Tests.FakePlayer.Goods(new[] { ("gold", 999_999L), ("market_bell", 999_999L), ("dupe_token", 99_999L) }.Take(1 + i % 3).ToArray()),
                        Stock = 99,
                        Left = 99,
                        StockEvery = Contracts.StockEvery.Month,
                    }).ToArray(),
                });
        });

        private static PaperMenu Open(UiKit.Glass glass, System.Action<ShopCalls>? before = null)
        {
            // All six tabs, as in the game.
            var menu = new PaperMenu(glass, Menu.MenuFrame.Tabs.Where(t => t != "Home" && t != "Shop").Select(t => new Menu.MenuPlace(t, _ => { })).Append(ShopPlaces.Shop()).ToArray());
            var shops = menu.Player.WithShops();
            before?.Invoke(shops);
            menu.Start();
            menu.Tap("Tabs/Shop");
            menu.Pass(1000);
            return menu;
        }
    }

    /// <summary>For the tables of all pages of T-081.</summary>
    public static class PictureTable
    {
        public static void Holds(PaperMenu menu, UiKit.Glass glass, string name, (string Id, float Left, float Right, float Top, float Bottom)[] table)
        {
            var side = (glass.Width - 1080) / 2;
            foreach (var (id, left, right, top, bottom) in table)
            {
                var box = menu.Place(id);
                Assert.AreEqual(left + side, box.X, 8.01f, name + " left of " + id);
                Assert.AreEqual(right + side, box.Right, 8.01f, name + " right of " + id);
                Assert.AreEqual(top + glass.Above, box.Y, 8.01f, name + " top of " + id);
                Assert.AreEqual(bottom + glass.Above, box.Bottom, 8.01f, name + " bottom of " + id);
            }
        }
    }
}
