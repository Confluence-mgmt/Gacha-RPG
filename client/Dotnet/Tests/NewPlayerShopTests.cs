using System;
using System.Collections.Generic;
using System.Linq;
using Game.Config;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.ShopScreens;
using Game.ShopScreens.Tests;
using Game.UiKit;
using NUnit.Framework;
using Unlock = Game.Contracts.Unlock;
using UnlockInfo = Game.Contracts.UnlockInfo;

namespace Game.Client.Tests
{
    /// <summary>T-267: the shop as the config has it, for a player who has 1-5 behind him: some gold, and neither the Arena nor a guild.</summary>
    [NonParallelizable]
    public sealed class NewPlayerShopTests
    {
        internal static PaperMenu Menu(Glass glass, long gold = 6_000, long tokens = 10)
        {
            var menu = new PaperMenu(glass, ShopPlaces.Shop());
            var calls = menu.Player.WithShops();
            calls.Shops.Clear();
            foreach (var shop in PaperMenu.Config.Tables.ShopRowTable.All.Where(s => PaperMenu.Config.Tables.GameEventTable.All.All(e => e.Shop != s.Id)).OrderBy(s => s.Id, StringComparer.Ordinal))
                calls.Shops.Add(new ShopPageInfo
                {
                    Shop = new ShopInfo { Id = shop.Id },
                    MostAtOnce = 100,
                    Lines = shop.Lines.Select(l => new ShopLineInfo
                    {
                        Id = l.Id,
                        Seen = l.Id,
                        Stock = l.Stock?.Count ?? 0,
                        Left = l.Stock?.Count ?? 0,
                        StockEvery = l.Stock == null ? StockEvery.Ever : (StockEvery)Enum.Parse(typeof(StockEvery), l.Stock.Per.ToString()),
                        Gives = l.Gives.Select(g => new ItemCount { Item = g.Kind == RewardKind.UnitPlaces ? ShopsItems.UnitPlaces : g.Kind == RewardKind.ItemPlaces ? ShopsItems.ItemPlaces : g.Id!, Count = g.Count }).ToArray(),
                        Price = l.Price.Select(p => new ItemCount { Item = p.Id, Count = p.Count }).ToArray(),
                    }).ToArray(),
                });
            foreach (var mine in menu.Player.Wallet.Keys.ToArray()) menu.Player.Wallet.Remove(mine);
            (menu.Player.Wallet["gold"], menu.Player.Wallet["dupe_token"]) = (gold, tokens);
            var rest = menu.Player.Progress.Unlocks.Where(u => u.What != Unlock.Arena && u.What != Unlock.Guilds && u.What != Unlock.WeeklyRaid && u.What != Unlock.Shop);
            menu.Player.Progress.Unlocks = rest.Concat(new[] { new UnlockInfo { What = Unlock.Shop, Open = true }, new UnlockInfo { What = Unlock.Arena, Rank = 10 }, new UnlockInfo { What = Unlock.Guilds, Rank = 15 }, new UnlockInfo { What = Unlock.WeeklyRaid, Rank = 20, Unit = Game.Contracts.UnlockUnit.Awakened } }).ToArray();
            menu.Player.Rank = new RankProgress { Rank = 8, Xp = 1, Need = 1400 };
            menu.Start();
            menu.Desk.Go("Shop");
            menu.Pass(1000);
            return menu;
        }

        private static string[] Groups(PaperMenu menu) => menu.Ids.Where(i => i.StartsWith("Group/", StringComparison.Ordinal)).Select(i => i.Substring(6)).ToArray();

        /// <summary>What he can pay, then what he can earn (T-145: the Seed Garden and the shrine), then what is not open yet.</summary>
        private static readonly string[] InOrder = { "sh_smith", "sh_tokens", "sh_garden", "sh_shrine", "sh_arena", "sh_guild", "sh_weekly_raid" };

        [Test]
        public void WhatHeCanPayStandsFirst()
        {
            using var menu = Menu(PaperMenu.Glasses[0].Glass, gold: 3_000, tokens: 50);
            CollectionAssert.AreEqual(InOrder, Groups(menu));
            Assert.AreEqual("button", menu.Part("Offer/sh_smith/smith_enhance_small/Price").Tint, "he can buy the very first thing he sees");
            Assert.AreEqual("Arena: from rank 10", menu.Part("Offer/sh_arena/arena_break_stone/Stock").Text);
            menu.Tap("After/sh_guild");
            menu.Pass(1000);
            Assert.AreEqual("Guild: from rank 15", menu.Part("Offer/sh_guild/guild_stone_physical/Stock").Text);
            Assert.AreEqual("Raid: from rank 20", menu.Part("Offer/sh_weekly_raid/raid_break_stone/Stock").Text);
            // With 50 Echo Tokens the next counter could be paid when the gold is gone, and would come first if the page were sorted again. He buys until the gold is gone, and nothing moves under his finger.
            for (var i = 0; i < 2; i++)
            {
                menu.Tap("Offer/sh_smith/smith_enhance_small");
                menu.Pass(1000);
                if (i == 1) menu.Tap("Most");
                menu.Tap("Buy");
                menu.Pass(1000);
            }
            Assert.AreEqual((9L, 0L), (menu.Player.Wallet["enhance_small"], menu.Player.Wallet["gold"]));
            CollectionAssert.AreEqual(InOrder, Groups(menu), "and nothing moves when the gold is gone");
            menu.Tap("After/sh_smith");
            menu.Pass(1000);
            Assert.AreNotEqual("button", menu.Part("Offer/sh_smith/smith_xp_small/Price").Tint, "nothing here can be paid any more");
            CollectionAssert.AreEqual(InOrder, Groups(menu));
        }

        /// <summary>T-145: the raid needs a rank and an awakened unit. Whoever has the rank is not told to reach it.</summary>
        [Test]
        public void TheRaidCounterSaysWhatIsLeft()
        {
            using var menu = Menu(PaperMenu.Glasses[0].Glass);
            menu.Player.Rank = new RankProgress { Rank = 20, Xp = 1, Need = 8000 };
            menu.Desk.Refresh();
            menu.Pass(500);
            menu.Desk.Go("Home");
            menu.Pass(500);
            menu.Desk.Go("Shop");
            menu.Pass(1000);
            Assert.AreEqual("Raid: with an awakened unit", menu.Part("Offer/sh_weekly_raid/raid_break_stone/Stock").Text);
        }

        /// <summary>Whoever was given medals before the Arena is open can pay with them.</summary>
        [Test]
        public void MedalsInTheBagCount()
        {
            using var menu = Menu(PaperMenu.Glasses[0].Glass, gold: 0);
            menu.Player.Wallet["arena_medal"] = 900;
            menu.Desk.Refresh();
            menu.Pass(500);
            menu.Desk.Go("Home");
            menu.Pass(500);
            menu.Desk.Go("Shop");
            menu.Pass(1000);
            Assert.AreEqual("sh_arena", Groups(menu)[0]);
            Assert.AreNotEqual("Arena: from rank 10", menu.Part("Offer/sh_arena/arena_break_stone/Held").Text);
        }

        /// <summary>No price looks like another currency's.</summary>
        [Test]
        public void EachCurrencyHasItsOwnSign()
        {
            var all = PaperMenu.Config.Tables.CurrencyTable.All.Select(c => c.Id).ToArray();
            Assert.Greater(all.Length, 10);
            CollectionAssert.IsEmpty(all.GroupBy(ShopArt.Icon).Where(g => g.Count() > 1).Select(g => g.Key + ": " + string.Join(", ", g)));
            foreach (var id in new[] { "gold", "crystals", "soul", "dupe_token", "arena_medal", "guild_mark" }) Assert.AreEqual(ShopArt.Icon(id), Things.Icon(id), id + " looks the same on every page");
        }

        /// <summary>Everything that is sold says what it is good for, on its card and before it is paid, and nothing of it is cut. A pack names its things on the card and says it before it is paid.</summary>
        [Test]
        public void EverythingSaysWhatItDoes()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Menu(glass);
                foreach (var shop in Groups(menu))
                    foreach (var line in PaperMenu.Config.Tables.ShopRowTable.FindById(shop).Lines)
                    {
                        var id = "Offer/" + shop + "/" + line.Id;
                        for (var i = 0; i < 12 && !menu.Has(id); i++)
                        {
                            menu.Tap("After/" + shop);
                            menu.Pass(1000);
                        }
                        var says = line.Gives.Count() == 1 ? menu.Part(id + "/About").Text! : ShopWords.About(PaperMenu.Words, line.Gives.Select(g => new ItemCount { Item = g.Id!, Count = g.Count }).ToArray())!;
                        Assert.IsNotEmpty(says ?? "", id);
                        Assert.AreNotEqual(PaperMenu.Words.Text("home.about"), says);
                        StringAssert.DoesNotContain("limit", says, "nobody knows what the limit of a hero is");
                        CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Kind == PieceKind.Word && !UiKit.Tests.Letters.Fit(p, menu.Look)).Select(p => p.Id + " \"" + p.Text + "\""), name);
                        menu.Tap(id);
                        menu.Pass(1000);
                        StringAssert.StartsWith(says, menu.Part("Notes").Text);
                        CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Kind == PieceKind.Word && !UiKit.Tests.Letters.Fit(p, menu.Look)).Select(p => p.Id + " \"" + p.Text + "\""), name + " before he pays");
                        CollectionAssert.AreEqual(line.Price.Select(p => p.Id), Enumerable.Range(0, line.Price.Count()).Select(i => menu.Part("Price/" + i).Means), id + ": all of the price, by its numbers");
                        // Larger numbers are longer, and a price of several things is the longest.
                        for (var i = 0; i < 100 && menu.Has("MorePieces") && menu.Part("MorePieces").Tint != "off"; i++) menu.Tap("MorePieces");
                        menu.Pass(100);
                        CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Kind == PieceKind.Word && !UiKit.Tests.Letters.Fit(p, menu.Look)).Select(p => p.Id + " \"" + p.Text + "\""), name + " before he pays for as many as he can choose");
                        menu.Tap("Close");
                        menu.Pass(600);
                    }
            }
        }
    }
}
