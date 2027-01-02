using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.MoneyPages;
using Game.Purchases;
using Game.Purchases.Tests;
using Game.ShopScreens.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.MoneyShop.Tests
{
    /// <summary>The shop for money: what the player reads before he pays, what he reads after it, and when it is not there at all.</summary>
    public sealed class MoneyShopTests
    {
        private const string Small = "Pack/crystals_5", Middle = "Pack/crystals_13", Card = "Pack/monthly_card", Starter = "Pack/starter_pack";

        [Test]
        public void OnlyRealPrices()
        {
            using (var on = new MoneyShopMenu(m => m.Prices.Remove("crystals_13")).Go())
            {
                Assert.AreEqual("2,29 €", on.Menu.Part(Small).Text);
                Assert.AreEqual("119,99 €", on.Menu.Part("Pack/crystals_300").Text);
                Assert.AreEqual("No price", on.Menu.Part(Middle).Text);
                Assert.IsFalse(on.Menu.Tap(Middle), "without a price nobody buys");
                Assert.IsFalse(on.Menu.Has("AskAgain"));
                Assert.IsFalse(on.All.Contains("$4.99"), on.All);
                on.Tap(Small);
                Assert.AreEqual("2,29 €", on.Menu.Part("Buy").Text2);
            }
            // The store is silent. Its prices are missing, and ours stand nowhere in their place.
            using var silent = new MoneyShopMenu(m => m.Prices.Clear()).Go();
            foreach (var id in silent.Menu.Ids.Where(i => i.StartsWith("Pack/", StringComparison.Ordinal) && i.Count(c => c == '/') == 1).ToArray()) Assert.IsFalse(silent.Menu.Tap(id), id);
            foreach (var cents in Phone.Config.Value.Tables.MoneyOfferTable.All.Select(o => o.UsCents).Distinct()) StringAssert.DoesNotContain((cents / 100m).ToString(System.Globalization.CultureInfo.InvariantCulture), silent.All);
            StringAssert.Contains("does not tell us its prices", silent.All);
            silent.Prices["crystals_5"] = "2,29 €";
            silent.Tap("AskAgain");
            Assert.AreEqual("2,29 €", silent.Menu.Part(Small).Text);
            Assert.IsFalse(silent.Menu.Has("AskAgain"));
        }

        [Test]
        public void ShowsWhatAPullCosts()
        {
            using var on = new MoneyShopMenu().Go();
            string Row(string id) => string.Join(". ", on.Lines(id));
            // The first of a size: 26 crystals for 5,99 € are 5 summons, and the crystal that is left over was paid for too.
            Assert.AreEqual("13 crystals", on.Menu.Part(Middle + "/Title").Text);
            Assert.AreEqual("1 summon: 5 crystals, 11 summons: 50 crystals", on.Menu.Part("Measure").Text);
            Assert.AreEqual("First time: +13 crystals. Single summons: 5, left over: 1. Per summon: 1,20 €. Per summon, later packs: 3,00 €", Row(Middle));
            Assert.AreEqual("First time: +5 crystals. Single summons: 2. Per summon: 1,15 €. Per summon, later packs: 2,29 €", Row(Small));
            StringAssert.EndsWith("Single summons: 14. Per summon: 0,43 €", Row(Card));
            StringAssert.EndsWith("Single summons: 6. Per summon: 1,00 €", Row(Starter));
            on.Tap(Middle);
            CollectionAssert.IsSubsetOf(new[] { "Crystals: 13", "Extra, the first time: +13", "Single summons, 5 crystals each: 5", "Crystals left over: 1" }, on.Rows);
            CollectionAssert.IsSubsetOf(new[] { "One summon costs: 1,20 €", "One summon, from the second pack on: 3,00 €" }, on.Rows);
            on.Tap("Buy", 3000).Tap("Close");
            // The doubling is gone, and nothing goes on promising it.
            Assert.AreEqual("13 crystals", on.Menu.Part(Middle + "/Title").Text);
            Assert.AreEqual("Single summons: 2, left over: 3. Per summon: 3,00 €", Row(Middle));
            StringAssert.StartsWith("First time: +5", Row(Small), "of the other sizes it is still there");
        }

        [Test]
        public void ShowsWhatIsOwed()
        {
            using (var free = new MoneyShopMenu(m => m.Menu.Player.Wallet["crystals"] = 1234).Go())
            {
                Assert.AreEqual(("234", "1,000", false), (free.Menu.Part("Purse/Bought").Text, free.Menu.Part("Purse/Free").Text, free.Menu.Has("Purse/Owed")));
                free.Tap(Middle);
                Assert.IsFalse(free.Rows.Any(row => row.Contains("owe")));
            }
            using var on = new MoneyShopMenu(m => m.Owe(20)).Go();
            Assert.AreEqual(("0", "0", "20"), (on.Menu.Part("Purse/Bought").Text, on.Menu.Part("Purse/Free").Text, on.Menu.Part("Purse/Owed").Text));
            CollectionAssert.AreEqual(new[] { "First time: +5 crystals", "All of it goes to your debt" }, on.Lines(Small));
            CollectionAssert.AreEqual(new[] { "First time: +13 crystals", "Left after your debt: 6", "Single summons: 1" }, on.Lines(Middle));
            Assert.AreEqual(("second-button", "main-button"), (on.Menu.Part(Small).Part, on.Menu.Part(Middle).Part), "nothing calls him to what he would not keep");
            on.Tap(Small);
            CollectionAssert.IsSubsetOf(new[] { "Crystals: 5", "Extra, the first time: +5", "Crystals in all: 10", "Goes to your debt: -10", "You keep: 0", "Single summons, 5 crystals each: 0" }, on.Rows);
            Assert.IsFalse(on.Rows.Any(row => row.StartsWith("One summon", StringComparison.Ordinal)), "nothing is left for one");
            on.Tap("Buy", 300);
            Assert.IsFalse(on.Flies, "a debt took all of them");
            on.Pass(2000);
            CollectionAssert.AreEqual(new[] { "Crystals: 10", "Went to your debt: -10", "You keep: 0", "You still owe: 10" }, on.Rows);
            on.Tap("Close").Tap(Middle);
            CollectionAssert.IsSubsetOf(new[] { "Goes to your debt: -10", "You keep: 16", "Single summons, 5 crystals each: 3", "Crystals left over: 1" }, on.Rows);
            CollectionAssert.Contains(on.Rows, "One summon costs: 2,00 €", "the whole price for what is left to him");
            on.Tap("Buy", 3000);
            CollectionAssert.IsSubsetOf(new[] { "You keep: 16", "You still owe: 0" }, on.Rows);
        }

        [Test]
        public void NoFlightBeforeBooking()
        {
            foreach (var (act, store, title, icon) in new[]
            {
                (InTheWindow.Waits, PurchaseStore.Google, "Not paid yet", "icon_clock"),
                (InTheWindow.Waits, PurchaseStore.Apple, "Not paid yet", "icon_clock"),
                (InTheWindow.IsDeclined, PurchaseStore.Google, "Not bought", "icon_close"),
                (InTheWindow.FindsNoStore, PurchaseStore.Google, "Not bought", "icon_close"),
            })
            {
                using var other = new MoneyShopMenu(null, null, store).Go().Tap(Middle);
                other.Money.Phone.Front.Next = act;
                other.Menu.Tap("Buy");
                for (var i = 0; i < 100; i++)
                {
                    other.Pass(PaperMenu.Picture);
                    Assert.IsFalse(other.Flies, act.ToString());
                }
                Assert.AreEqual((title, icon), (other.Menu.Part("Box").Text, other.Menu.Part("Picture").Art), act.ToString());
                Assert.IsNotEmpty(other.Says("Words"));
                other.Tap("Close");
                Assert.IsEmpty(other.Money.Phone.Flow.News, "read");
                Assert.AreEqual(act == InTheWindow.Waits ? "Not paid yet" : "5,99 €", other.Menu.Part(Middle).Text);
            }

            // Paid, and our server does not answer.
            using var on = new MoneyShopMenu().Go().Tap(Middle);
            on.Money.Shop.DeliveryRefused = PurchasesErrorCodes.StoreAway;
            on.Tap("Buy", 2000);
            Assert.AreEqual(("Paid, not here yet", "icon_shop"), (on.Menu.Part("Box").Text, on.Menu.Part("Picture").Art));
            Assert.IsFalse(on.Flies);
            CollectionAssert.DoesNotContain(on.Money.Shop.Happened, "booked");
            // It comes while he reads that: the same window says so, and only now they fly.
            on.Money.Shop.DeliveryRefused = null;
            on.Money.Phone.Later(TimeSpan.FromMinutes(5));
            on.Pass(100);
            CollectionAssert.Contains(on.Money.Shop.Happened, "booked");
            Assert.IsTrue(on.Flies);
            on.Pass(2000);
            Assert.AreEqual(("It has arrived", "icon_check"), (on.Menu.Part("Box").Text, on.Menu.Part("Picture").Art));
            StringAssert.Contains("26 crystals", on.Says("Words"));
            on.Tap("Close", 3000);
            Assert.IsNull(on.Menu.Desk.PopUp, "it is told once");
        }

        /// <summary>What can no longer be had is no longer asked for: its window goes with it.</summary>
        [Test]
        public void AWindowGoesWithItsOffer()
        {
            using var on = new MoneyShopMenu().Go().Tap(Middle);
            on.Money.Shop.Refuses["crystals_13"] = PurchasesErrorCodes.NotForSale;
            _ = on.Money.Phone.Flow.RefreshAsync();
            on.Pass(1000);
            Assert.IsNull(on.Menu.Desk.PopUp);
            using var banner = new MoneyShopMenu().Banner().Tap("Direct");
            banner.Money.Shop.Refuses["pull_1"] = PurchasesErrorCodes.NotForSale;
            _ = banner.Money.Phone.Flow.RefreshAsync();
            banner.Pass(1000);
            Assert.IsInstanceOf<DirectPopUp>(banner.Menu.Desk.PopUp, "the other one is still there");
            Assert.IsFalse(banner.Menu.Has("Buy/pull_1"));
            banner.Money.Shop.Refuses["pull_11"] = PurchasesErrorCodes.NotForSale;
            _ = banner.Money.Phone.Flow.RefreshAsync();
            banner.Pass(1000);
            Assert.IsNull(banner.Menu.Desk.PopUp);
        }

        /// <summary>With banners of different prices the dearest one is the measure, so that nobody gets fewer than it says.</summary>
        [Test]
        public void TheDearestBannerIsTheMeasure()
        {
            Assert.AreEqual(9, PackWords.Dearest(new[] { (5, false), (9, false), (12, true), (7, false) }), "one that is closed counts not");
            Assert.AreEqual(0, PackWords.Dearest(Array.Empty<(int, bool)>()));
        }

        [Test]
        public void ASummonAboveTheLimitIsSaidAtItsPrice()
        {
            using var on = new MoneyShopMenu(m => (m.Money.Used, m.Money.Limit) = (4_500, 5_000)).Banner().Tap("Direct");
            Assert.AreEqual(("Or 5 crystals", "Above your limit"), (on.Menu.Part("Buy/pull_1/Worth").Text, on.Menu.Part("Buy/pull_11/Worth").Text));
        }

        /// <summary>T-183: a refunded summon is still owed. That stands at the price before the tap, a tap opens no store and says why, and the packs are open.</summary>
        [Test]
        public void ASummonThatIsOwedComesFirst()
        {
            using var on = new MoneyShopMenu(Owing).Banner().Tap("Direct");
            foreach (var id in new[] { "Buy/pull_1", "Buy/pull_11" })
            {
                Assert.AreEqual(("First pay what you owe", "low"), (on.Menu.Part(id + "/Worth").Text, on.Menu.Part(id + "/Worth").Role));
                Assert.AreEqual("off", on.Menu.Part(id).Tint);
            }
            on.Tap("Buy/pull_1", 2000);
            Assert.AreEqual(0, on.Money.Phone.Front.Windows);
            StringAssert.Contains("you still owe its crystals", on.All);
            on.Tap("Close").Go();
            Assert.IsTrue(on.Menu.Has(Middle), "a pack pays it");

            // Above the own limit too: what is owed is said, because a higher limit would not help.
            using var both = new MoneyShopMenu(m =>
            {
                Owing(m);
                (m.Money.Used, m.Money.Limit) = (5_000, 5_000);
            }).Banner().Tap("Direct");
            Assert.AreEqual("First pay what you owe", both.Menu.Part("Buy/pull_1/Worth").Text);
        }

        /// <summary>T-183: nothing about the ticket hangs on chance. Its Luck is said before he pays, and so is who would come as tokens, and again before he takes one.</summary>
        [Test]
        public void TheTicketSaysAllBeforeHePays()
        {
            using var on = new MoneyShopMenu(m => m.Packs.AsTokens = new[] { new TicketTokens { Unit = "u05", Count = 10 } }).Go().Tap(Starter);
            StringAssert.Contains("A unit you choose comes with Luck 5", on.Says("Words"));
            StringAssert.Contains("You already have every limit break of Oriel Dawnmere. One more comes as tokens instead (Echo Token:\u00A010).", on.Says("Words"));
            Assert.Less(on.Menu.Place("Unit/0").Y, on.Menu.Place("Row/0").Y, "whom he can choose stands above the numbers");
            on.Tap("Buy", 2000).Tap("Close").Go(MoneyPlaces.Limit).Go().Tap("Ticket/Choose");
            StringAssert.Contains("A unit you choose comes with Luck 5", on.Says("Words"));
            on.Tap("Unit/u05").Tap("Take");
            StringAssert.Contains("so tokens come instead (Echo Token:\u00A010)", on.Menu.Part("Box").Text2);
            on.Tap("Close").Tap("Unit/u04").Tap("Take");
            StringAssert.DoesNotContain("instead", on.Menu.Part("Box").Text2);
            Assert.IsNull(on.Packs.Chosen);
        }

        /// <summary>T-204: without a Luck there is no line about it, a unit that this pack does not offer is not named, and two numbers of tokens are two sentences.</summary>
        [Test]
        public void TheTicketSaysOnlyWhatIsSo()
        {
            using var none = new MoneyShopMenu(m => m.Packs.Luck = 0).Go().Tap(Starter);
            StringAssert.DoesNotContain("Luck", none.Says("Words"));
            using var foreign = new MoneyShopMenu(m => m.Packs.AsTokens = new[] { new TicketTokens { Unit = "u01", Count = 10 } }).Go().Tap(Starter);
            StringAssert.DoesNotContain("tokens", foreign.Says("Words"));
            using var two = new MoneyShopMenu(m => m.Packs.AsTokens = new[] { new TicketTokens { Unit = "u05", Count = 10 }, new TicketTokens { Unit = "u07", Count = 25 }, new TicketTokens { Unit = "u04", Count = 10 } }).Go().Tap(Starter);
            var names = new[] { "u05", "u07", "u04" }.Select(unit => Things.Name(PaperMenu.Words, unit)).ToArray();
            StringAssert.Contains($"every limit break of {names[0]}, {names[2]}. One more comes as tokens instead (Echo Token:\u00A010).", two.Says("Words"));
            StringAssert.Contains($"every limit break of {names[1]}. One more comes as tokens instead (Echo Token:\u00A025).", two.Says("Words"));
        }

        /// <summary>
        /// T-204: after too many refunds the shop says at once that buying is paused, until when, and where to write. Every price is dull, a tap opens no store and
        /// says why, and what is owed is still said.
        /// </summary>
        [Test]
        public void APauseIsSaidBeforeATap()
        {
            using var on = new MoneyShopMenu(Paused).Go();
            StringAssert.Contains(Said.Time(on.Money.Shop.PausedUntilMs!.Value), on.Menu.Part("Paused/Words").Text);
            StringAssert.Contains("Everything else in the game goes on", on.Menu.Part("Paused/Words").Text);
            Assert.AreEqual(("Paused for now", "off"), (on.Menu.Part(Small + "/Against").Text, on.Menu.Part(Small).Tint));
            StringAssert.Contains("New crystals pay for what is owed first", on.Menu.Part("Purse/Why").Text);
            on.Tap(Small).Tap("Buy", 2000);
            Assert.AreEqual(0, on.Money.Phone.Front.Windows);
            StringAssert.Contains("you cannot buy anything for a while", on.All);
            on.Tap("Close").Tap("Support");
            Assert.AreEqual(PaperMenu.Words.Text("menu_pages.support"), on.Menu.Desk.Page!.Title);

            using var direct = new MoneyShopMenu(Paused).Banner().Tap("Direct");
            foreach (var id in new[] { "Buy/pull_1", "Buy/pull_11" })
                Assert.AreEqual(("Paused for now", "low", "off"), (direct.Menu.Part(id + "/Worth").Text, direct.Menu.Part(id + "/Worth").Role, direct.Menu.Part(id).Tint));

            using var open = new MoneyShopMenu().Go();
            Assert.IsFalse(open.Menu.Has("Paused"));
        }

        /// <summary>All words of one table have one size, on every glass and with the longest numbers.</summary>
        [Test]
        public void OneTableOneSize()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var (as_, on) in Shown(glass))
                    using (on)
                    {
                        var roles = Enumerable.Range(0, 30).Select(i => "Row/" + i).Where(id => on.Menu.Has(id) && on.Menu.Has(id + "/Value")).Select(id => on.Menu.Part(id).Role).Distinct().ToArray();
                        Assert.LessOrEqual(roles.Length, 1, name + " " + as_ + ": " + string.Join(", ", roles));
                    }
        }

        /// <summary>No pile leaves its picture, in the row and in the window, and a larger pack is still more crystals.</summary>
        [Test]
        public void ThePileStaysInItsPicture()
        {
            var most = 0;
            foreach (var (offer, i) in new[] { "5", "13", "27", "56", "145", "300" }.Select((c, i) => ("Pack/crystals_" + c, i)))
            {
                using var on = new MoneyShopMenu(m => m.Money.Limit = null).Go();
                if (i > 2) on.Menu.Scroll(1000);
                on.Pass(100);
                Inside(offer + "/Sign");
                on.Tap(offer);
                Assert.Greater(Inside("Picture"), most);
                most = Inside("Picture");

                int Inside(string id)
                {
                    var ground = on.Menu.Place(id + "/Ground");
                    var signs = Enumerable.Range(0, 20).Select(n => id + "/" + n).Where(on.Menu.Has).Select(on.Menu.Place).ToArray();
                    foreach (var sign in signs)
                        Assert.IsTrue(sign.X >= ground.X && sign.Right <= ground.Right && sign.Y >= ground.Y && sign.Bottom <= ground.Bottom, id + " of " + offer);
                    return signs.Length;
                }
            }
        }

        /// <summary>The plus sits on the edge of the chip and leaves every number whole.</summary>
        [Test]
        public void ThePlusHangsOnItsChip()
        {
            using var on = new MoneyShopMenu(m => m.Menu.Player.Wallet["crystals"] = 999_999).Go();
            var (chip, disc, plus) = (on.Menu.Place("Top/Crystals"), on.Menu.Place("Top/More/Ground"), on.Menu.Place("Top/More"));
            Assert.IsTrue(disc.Bottom > chip.Y && disc.Y < chip.Y && disc.X < chip.Right, "it touches the chip");
            Assert.IsTrue(plus.X > disc.X && plus.Right < disc.Right && plus.Y > disc.Y && plus.Bottom < disc.Bottom, "the plus is on the disc");
            foreach (var number in on.Menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Id.StartsWith("Top/Crystals", StringComparison.Ordinal)))
                Assert.GreaterOrEqual(number.Box.Y + (number.Box.Bottom - number.Box.Y) / 2 - on.Menu.Look.Role(number.Role).Size * .4f, disc.Bottom, "no digit under it");
        }

        [Test]
        public void ALongPriceKeepsWhatItIsFor()
        {
            using var on = new MoneyShopMenu(Long).Banner();
            Assert.AreEqual(("1 summon: Rp 1.888.888,00", "11 summons: Rp 1.888.888,00"), (on.Menu.Part("Direct").Text, on.Menu.Part("Direct").Text2));
        }

        [Test]
        public void ThingsAreNamedByTheirNumber()
        {
            using var on = new MoneyShopMenu().Go();
            CollectionAssert.AreEqual(new[] { "30 crystals", "10 Training Manuals", "20 Smith's Powder", "1 unit of your choice" }, on.Lines(Starter).Take(4));
        }

        /// <summary>He closed the window of the store himself: no box about it, he stands where he was.</summary>
        [Test]
        public void ClosingTheStoreLeavesHimWhereHeWas()
        {
            using var on = new MoneyShopMenu().Go().Tap(Middle);
            on.Money.Phone.Front.Next = InTheWindow.Cancels;
            on.Tap("Buy");
            StringAssert.Contains("You closed the store. Nothing was paid.", on.Says("Words"));
            Assert.IsInstanceOf<PackPopUp>(on.Menu.Desk.PopUp);
            Assert.IsEmpty(on.Money.Phone.Flow.News);
            on.Money.Phone.Front.Next = InTheWindow.Pays;
            on.Tap("Buy");
            Assert.AreEqual("It has arrived", on.Menu.Part("Box").Text);
        }

        /// <summary>While the store is open nothing can be bought a second time, and he may go on.</summary>
        [Test]
        public void OneTapOneWindow()
        {
            using var on = new MoneyShopMenu().Go().Tap(Middle);
            var open = on.Money.Phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            on.Tap("Buy");
            StringAssert.Contains("The store opens", on.Says("Words"));
            on.Menu.Tap("Buy");
            on.Pass(500);
            Assert.AreEqual(1, on.Money.Phone.Front.Windows);
            StringAssert.Contains("The store opens", on.Says("Words"), "the second tap changed nothing");
            on.Tap("Close").Go(MoneyPlaces.Limit);
            open.SetResult(true);
            on.Pass(1000);
            Assert.AreEqual("It has arrived", on.Menu.Part("Box").Text, "it finds him elsewhere");
        }

        [Test]
        public void TheOwnLimitIsSaidOnce()
        {
            using var on = new MoneyShopMenu(m => (m.Money.Used, m.Money.Shop.Refuses["crystals_13"]) = (4_900, PrivacyErrorCodes.OverLimit)).Go();
            StringAssert.Contains("$1.00 of $50.00", on.Menu.Part("Purse/Month").Text);
            Assert.AreEqual(("Above your limit", "second-button"), (on.Menu.Part(Middle + "/Against").Text, on.Menu.Part(Middle).Part));
            on.Tap(Middle);
            CollectionAssert.IsSubsetOf(new[] { "Left of your limit, in dollars: $1.00", "Counts toward your limit: $4.99" }, on.Rows);
            on.Tap("Buy", 2000);
            Assert.AreEqual("Your own limit", on.Menu.Part("Box").Text);
            on.Tap("Close", 2000);
            Assert.IsNull(on.Menu.Desk.PopUp);
            Assert.AreEqual(0, on.Money.Phone.Front.Windows);
        }

        [Test]
        public void DirectPriceBesideCrystals()
        {
            using (var on = new MoneyShopMenu().Banner())
            {
                Assert.AreEqual(("1 summon: 2,29 €", "11 summons: 22,99 €"), (on.Menu.Part("Direct").Text, on.Menu.Part("Direct").Text2));
                Assert.AreEqual("5", on.Menu.Part("Single").Text2, "that in crystals stands below it");
                on.Tap("Direct");
                Assert.AreEqual(("2,29 €", "Or 5 crystals"), (on.Menu.Part("Buy/pull_1").Text, on.Menu.Part("Buy/pull_1/Worth").Text));
                Assert.AreEqual(("22,99 €", "Or 50 crystals"), (on.Menu.Part("Buy/pull_11").Text, on.Menu.Part("Buy/pull_11/Worth").Text));
                CollectionAssert.AreEqual(new[] { "One summon out of 11 costs: 2,09 €", "Kaeda Voss guaranteed within: 146 summons", "Highest possible cost: 355,04\u00A0€", "Crystals you have: 1,460", "Left of your limit, in dollars: $30.02 of $50.00" }, on.Rows); // 145 single ones, and then eleven at once
                on.Tap("Chances");
                Assert.IsInstanceOf<SummonScreens.DetailsPopUp>(on.Menu.Desk.PopUp);
                on.Tap("Close");

                // What stood there goes along, and the portal says what came.
                on.Money.Shop.Booked = (_, __) => on.Packs.Roll(on.Money.Shop.Starts.Last().Id, "u05");
                on.Tap("Buy/pull_1", 300);
                var asked = on.Money.Shop.Starts.Single().Asked;
                var info = on.Summon.Banners[0].Info;
                Assert.AreEqual((info.Id, info.Version, info.Counters.Pulls), (asked.Banner, asked.BannerVersion, asked.SeenPulls));
                Assert.IsInstanceOf<SummonScreens.RevealPopUp>(on.Menu.Desk.PopUp);
                Assert.IsEmpty(on.Packs.Seen, "not before he saw it");
                for (var i = 0; i < 20 && on.Menu.Desk.PopUp != null; i++) on.Tap("Close", 2000);
                Assert.AreEqual(1, on.Packs.Seen.Count);
                Assert.IsEmpty(on.Money.Phone.Flow.News);
            }
            // Nothing is sure there, and that is said.
            using (var never = new MoneyShopMenu().Go("Summon").Tap("Banner/ba_std").Tap("Direct")) StringAssert.Contains("No number of summons", never.All);
            // Without a price of the store it is not there, and not in dollars either.
            using (var none = new MoneyShopMenu(m => (m.Prices["pull_1"], m.Prices["pull_11"]) = ("", "")).Banner())
            {
                Assert.IsFalse(none.Menu.Has("Direct"));
                StringAssert.DoesNotContain("$", none.All);
            }
        }

        /// <summary>It was paid, our server was away, and the word that it arrived takes the place of the one before in an open window, or is read by "Deliver again". What came is shown all the same.</summary>
        [TestCase("window")]
        [TestCase("deliver again")]
        public void WhatArrivesLateIsShownWhoeverReadsTheNews(string way)
        {
            foreach (var offer in new[] { "pull_1", "monthly_card" })
            {
                using var on = new MoneyShopMenu().Banner();
                var shop = on.Money.Shop;
                var booked = shop.Booked!;
                shop.Booked = (what, crystals) =>
                {
                    if (what == "pull_1") on.Packs.Roll(shop.Starts.Last().Id, "u05");
                    else booked(what, crystals);
                };
                shop.DeliveryRefused = PurchasesErrorCodes.StoreAway;
                if (offer == "pull_1") on.Tap("Direct").Tap("Buy/pull_1", 2000);
                else on.Go().Tap(Card).Tap("Buy", 2000);
                Assert.AreEqual("Paid, not here yet", on.Menu.Part("Box").Text);
                var asked = on.Packs.Asked;
                if (way == "deliver again") on.Tap("Close").Go(MoneyPlaces.Purchases);
                shop.DeliveryRefused = null;
                if (way == "deliver again") on.Tap("Again", 2000);
                else on.Money.Phone.Later(TimeSpan.FromMinutes(5));
                on.Pass(1000);
                for (var i = 0; i < 3 && !(on.Menu.Desk.PopUp is SummonScreens.RevealPopUp) && on.Menu.Desk.PopUp != null; i++)
                {
                    if (on.All.Contains("Your Monthly Card brought 2 crystals")) break;
                    on.Tap("Close", 1500);
                }
                if (offer == "pull_1") Assert.IsInstanceOf<SummonScreens.RevealPopUp>(on.Menu.Desk.PopUp, way);
                else
                {
                    Assert.AreEqual(asked + 1, on.Packs.Asked, way);
                    StringAssert.Contains("Your Monthly Card brought 2 crystals", on.All, way);
                }
            }
        }

        [Test]
        public void ASecondCardSaysWhenItsDaysBegin()
        {
            using (var first = new MoneyShopMenu().Go()) StringAssert.DoesNotContain("After your other", first.All);
            using var on = new MoneyShopMenu(m => m.Packs.DaysToCome = 12).Go();
            StringAssert.Contains("After your other 12 days", string.Join(" ", on.Menu.Ids.Where(i => i.StartsWith(Card, StringComparison.Ordinal)).Select(i => on.Menu.Part(i).Text)));
            on.Tap(Card);
            StringAssert.Contains("start after the 12", on.All.Substring(on.All.LastIndexOf("Monthly Card", StringComparison.Ordinal)));
        }

        /// <summary>The same sum as the server counts in cents, for the prices of the US.</summary>
        [Test]
        public void TheWorstCaseIsTheDearestMix()
        {
            Assert.AreEqual(308.54m, DirectPopUp.Dearest(new[] { (1, 1.99m), (11, 19.99m) }, 146));
            Assert.AreEqual(19.99m, DirectPopUp.Dearest(new[] { (1, 1.99m), (11, 19.99m) }, 1));
            Assert.AreEqual(2 * 19.99m, DirectPopUp.Dearest(new[] { (11, 19.99m) }, 12));
        }

        [Test]
        public void ASumThatCannotBeWrittenIsLeftToBeSeen()
        {
            using var on = new MoneyShopMenu(m => m.Prices["pull_1"] = "2 for 4,58 €").Banner().Tap("Direct");
            CollectionAssert.IsSubsetOf(new[] { "At most, only 1 summon each time: 146 x 2\u00A0for\u00A04,58\u00A0€", "At most, only 11 summons each time: 14 x 22,99\u00A0€" }, on.Rows);
        }

        /// <summary>The banner changed or ended before the money came: its price in crystals, and why.</summary>
        [Test]
        public void ALateSummonComesAsItsPrice()
        {
            using var on = new MoneyShopMenu(m => m.Money.Shop.Gives["pull_1"] = 5).Banner().Tap("Direct").Tap("Buy/pull_1", 2000);
            Assert.IsInstanceOf<NewsPopUp>(on.Menu.Desk.PopUp);
            StringAssert.Contains("5 crystals", on.Says("Words"));
            StringAssert.Contains("its price in crystals instead", on.Says("Words"));
        }

        [Test]
        public void ClosedMeansGone()
        {
            void Gone(MoneyShopMenu on, string why)
            {
                Assert.IsFalse(on.Menu.Has("Top/More"), why);
                on.Menu.Tap("Top/More");
                Assert.AreEqual("Home", on.Menu.Desk.Way.Place, why);
                on.Tap("Tabs/Shop");
                Assert.IsFalse(on.Menu.Has("Crystals") || on.Menu.Has("Money/Plus"), why);
                Assert.IsTrue(on.Menu.Has("Offer/sh_market/market_pack"), "what costs no money is there");
                on.Banner();
                Assert.IsFalse(on.Menu.Has("Direct"), why);
                Assert.IsTrue(on.Menu.Has("Single"), why);
            }
            foreach (var code in new[] { PrivacyErrorCodes.NotForThisAccount, PrivacyErrorCodes.CountryClosed, PrivacyErrorCodes.Closed, PrivacyErrorCodes.AccountLeaves, PurchasesErrorCodes.StoreOff })
                using (var on = new MoneyShopMenu(m => m.Money.Shop.Gate = code)) Gone(on, code);
            using (var on = new MoneyShopMenu(m => m.Money.Shop.Sells.Clear())) Gone(on, "nothing in the config");
            using (var on = new MoneyShopMenu(null, null, PurchaseStore.Google, false))
            {
                on.Money.Shop.Gate = PurchasesErrorCodes.StoreOff; // as the real server says to a phone without a store
                on.StartAgain();
                Gone(on, "no store");
            }

            // One closed alone leaves no hole: the next one stands in its place.
            using var all = new MoneyShopMenu().Go();
            using var one = new MoneyShopMenu(m => m.Money.Shop.Refuses["crystals_5"] = PrivacyErrorCodes.Closed).Go();
            Assert.IsFalse(one.Menu.Has(Small));
            Assert.AreEqual(all.Menu.Place(Small).Y, one.Menu.Place(Middle).Y);
            // Random things are closed, and nothing else.
            using var random = new MoneyShopMenu(m => (m.Money.Shop.Refuses["pull_1"], m.Money.Shop.Refuses["pull_11"]) = (PrivacyErrorCodes.CountryClosed, PrivacyErrorCodes.CountryClosed)).Banner();
            Assert.IsFalse(random.Menu.Has("Direct"));
            Assert.IsTrue(random.Menu.Has("Top/More"));
        }

        [Test]
        public void TheCounterAndTheShopLeadThere()
        {
            using var on = new MoneyShopMenu();
            foreach (var (tab, way) in new[] { ("Home", "Top/More"), ("Shop", "Crystals"), ("Shop", "Money/Plus") })
            {
                on.Menu.Desk.Go(tab);
                on.Pass(1000);
                on.Tap(way);
                Assert.AreEqual(MoneyShopPlaces.Shop, on.Menu.Desk.Way.Place, way);
            }
            on.Menu.Tap("Top/More");
            on.Pass(1000);
            on.Menu.Desk.Back();
            on.Pass(1000);
            Assert.AreEqual("Shop", on.Menu.Desk.Way.Place, "a tap on the counter while he is there already is no second step");
        }

        [Test]
        public void NothingInTheFirstSession()
        {
            foreach (var step in Enum.GetValues(typeof(SessionStep)).Cast<SessionStep>().Where(s => s != SessionStep.Finished))
            {
                using var on = new MoneyShopMenu(m => m.At(step));
                Assert.IsFalse(on.Menu.Has("Top/More"), step.ToString());
                Assert.IsEmpty(on.Money.Shop.Countries, "nobody is asked where he lives");
                on.Tap("Tabs/Shop");
                Assert.IsFalse(on.Menu.Has("Crystals") || on.Menu.Has("Money/Plus"), step.ToString());
                on.Banner();
                Assert.IsFalse(on.Menu.Has("Direct"), step.ToString());
                // Also when somebody else has asked what there is.
                _ = on.Money.Phone.Flow.RefreshAsync();
                on.Pass(100);
                Assert.IsNotEmpty(on.Money.Phone.Flow.Offers!.Offers);
                Assert.IsFalse(on.Menu.Has("Top/More"), step.ToString());
            }
        }

        [Test]
        public void NoFalseHurry()
        {
            using (var on = new MoneyShopMenu().Go())
            {
                string Offered() => string.Join("\n", on.Menu.Pieces.Where(p => p.Kind == PieceKind.Word && (p.Id.StartsWith("Pack", StringComparison.Ordinal) || p.Id.StartsWith("Purse", StringComparison.Ordinal))).Select(p => p.Text));
                var before = Offered();
                Assert.IsNotEmpty(before);
                on.Menu.Server.TimeMs += 40L * 86_400_000;
                on.Pass(100);
                Assert.IsFalse(on.Menu.Pieces.Any(p => p.Part == "timer-flag"));
                Assert.AreEqual(before, Offered(), "nothing here counts down");
            }
            var hurry = new[] { "hurry", "only today", "last chance", "limited", "now or never", "don't miss", "do not miss", "best value", "best offer", "popular", "deal", "sale!", "discount", "% off", "ends in", "expires", "buy now", "act now", "quick", "bonus", "special", "exclusive", "recommended", "save " };
            foreach (var id in Ids())
            {
                var words = PaperMenu.Words.Text(id, Everything).ToLowerInvariant();
                Assert.IsEmpty(hurry.Where(h => words.Contains(h)), id + ": " + words);
                StringAssert.DoesNotContain("!", words, id);
            }
        }

        private static readonly (string, object?)[] Everything = new[] { "count", "price", "left", "now", "each", "days", "limit", "name", "once", "things", "owed", "pays", "rest", "dollars", "what", "one", "many", "later", "after", "times", "total", "luck", "token", "time" }.Select(k => (k, (object?)"7")).ToArray();

        private static IEnumerable<string> Ids() => typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!);

        [Test]
        public void EveryCodeHasWords()
        {
            foreach (var id in Ids()) Assert.IsTrue(PaperMenu.Words.HasText(id), id);
            foreach (var code in typeof(PacksErrorCodes).GetFields().Concat(typeof(PurchasesErrorCodes).GetFields()).Where(f => f.IsLiteral)) Assert.IsTrue(PaperMenu.Words.HasText("refused." + code.GetValue(null)), code.Name);
        }

        // ---- what comes by itself

        [Test]
        public void TheDaysOfACardComeAtEachStartAndAfterBuyingOne()
        {
            using var on = new MoneyShopMenu(m => m.Packs.Ready = (6, 3));
            Assert.AreEqual(1, on.Packs.Asked);
            StringAssert.Contains("6 crystals, for 3 days", on.All);
            on.Tap("Close", 5000);
            Assert.AreEqual(1, on.Packs.Asked, "not again and again");
            on.StartAgain();
            Assert.AreEqual(2, on.Packs.Asked);
            Assert.IsNull(on.Menu.Desk.PopUp, "nothing came, so nothing is said");
            on.Go().Tap(Card).Tap("Buy", 2000);
            Assert.AreEqual(3, on.Packs.Asked);
            on.Tap("Close");
            StringAssert.Contains("Your Monthly Card brought 2 crystals.", on.All);
        }

        /// <summary>In the first session too: it was paid for. And when that part of the server is off, the rest goes on.</summary>
        [Test]
        public void WhatIsPaidComesInAnyCase()
        {
            using (var first = new MoneyShopMenu(m => (m.Packs.Ready, m.Menu.Player.Progress.Session.Step) = ((2, 1), SessionStep.Grow))) StringAssert.Contains("brought 2 crystals", first.All);
            using var off = new MoneyShopMenu(m => m.Packs.IsOff = true);
            Assert.IsTrue(off.Menu.Has("Top/More"));
            (off.Packs.IsOff, off.Packs.Ready) = (false, (4, 2));
            off.Pass(MoneyWatch.Later + 500);
            StringAssert.Contains("4 crystals, for 2 days", off.All);
        }

        [Test]
        public void ASummonThatNobodySawComesAtTheNextStart()
        {
            using var on = new MoneyShopMenu(m =>
            {
                m.Packs.Roll(Guid.NewGuid(), "u05");
                m.Packs.Roll(Guid.NewGuid(), "u04");
            });
            for (var i = 0; i < 40 && on.Packs.Seen.Count < 2; i++)
            {
                if (on.Menu.Desk.PopUp != null) on.Menu.Tap("Close");
                on.Pass(1000);
            }
            Assert.AreEqual(2, on.Packs.Seen.Count);
            on.Pass(2000);
            if (on.Menu.Desk.PopUp != null) on.Tap("Close", 2000);
            Assert.IsNull(on.Menu.Desk.PopUp);
            on.StartAgain();
            Assert.IsNull(on.Menu.Desk.PopUp, "each is shown once");
        }

        /// <summary>Paid while the app was closed: the store tells it, our server books it, and the player reads it, also in the first session.</summary>
        [Test]
        public void NewsFindHimWhereverHeIs()
        {
            using var on = new MoneyShopMenu(m => m.At(SessionStep.Grow));
            on.Go(MoneyPlaces.Limit);
            on.Money.Phone.Front.Tell(on.Money.Shop.NewPaper("crystals_13", null, Purchases.Tests.Money.Taken));
            on.Pass(1000);
            Assert.AreEqual("It has arrived", on.Menu.Part("Box").Text);
            Assert.IsNotEmpty(on.Money.Phone.Flow.News, "not read before he closed it");
            on.Tap("Close");
            Assert.IsEmpty(on.Money.Phone.Flow.News);
        }

        /// <summary>"My purchases" tells what it found itself.</summary>
        [Test]
        public void DeliverAgainIsNotToldTwice()
        {
            using var on = new MoneyShopMenu().Go(MoneyPlaces.Purchases);
            on.Money.Shop.NewPaper("crystals_13", null, Purchases.Tests.Money.Taken);
            on.Tap("Again", 2000);
            StringAssert.Contains("26 crystals", on.All);
            on.Tap("Close", 1000);
            on.Menu.Desk.Back();
            on.Pass(2000);
            Assert.IsNull(on.Menu.Desk.PopUp);
            // What comes by itself while he is there stands in the list, and is told when he goes on.
            on.Go(MoneyPlaces.Purchases);
            on.Money.Phone.Front.Tell(on.Money.Shop.NewPaper("crystals_5", null, Purchases.Tests.Money.Taken));
            on.Pass(1000);
            Assert.IsNull(on.Menu.Desk.PopUp);
            on.Menu.Desk.Back();
            on.Pass(2000);
            Assert.IsInstanceOf<NewsPopUp>(on.Menu.Desk.PopUp);
        }

        [Test]
        public void TheTicketBringsOneUnit()
        {
            using var on = new MoneyShopMenu().Go();
            Assert.IsFalse(on.Menu.Has("Ticket"));
            on.Tap(Starter);
            foreach (var i in Enumerable.Range(0, 4)) Assert.IsTrue(on.Menu.Has("Unit/" + i), "before he buys it he sees whom it offers");
            on.Tap("Buy", 2000).Tap("Close");
            on.Money.Shop.Refuses["starter_pack"] = PurchasesErrorCodes.OnlyOnce;
            on.Go(MoneyPlaces.Limit).Go();
            Assert.IsFalse(on.Menu.Has(Starter), "only once");
            on.Tap("Ticket/Choose");
            on.Menu.Tap("Take");
            Assert.IsInstanceOf<TicketPopUp>(on.Menu.Desk.PopUp, "nobody is chosen yet");
            on.Tap("Unit/u05").Tap("Take").Tap("Sure", 2000);
            Assert.AreEqual("u05", on.Packs.Chosen);
            Assert.IsFalse(on.Menu.Has("Ticket"));
            Assert.IsNull(on.Menu.Desk.PopUp);
        }

        /// <summary>Whoever may buy nothing any more still gets what he paid for.</summary>
        [Test]
        public void ATicketOpensTheWayAlsoWhereBuyingIsClosed()
        {
            using var on = new MoneyShopMenu(m => (m.Packs.Ticket, m.Money.Shop.Gate) = (TicketState.Ready, PrivacyErrorCodes.CountryClosed));
            Assert.IsTrue(on.Menu.Has("Top/More"));
            on.Go();
            Assert.IsTrue(on.Menu.Has("Ticket/Choose"));
            Assert.IsFalse(on.Menu.Ids.Any(i => i.StartsWith("Pack/", StringComparison.Ordinal)));
        }

        [Test]
        public void AnUnusedTicketIsNamedBeforeADeletion()
        {
            foreach (var (state, named) in new[] { (TicketState.Ready, true), (TicketState.Used, false) })
            {
                using var on = new MoneyShopMenu(m =>
                {
                    m.Packs.Ticket = state;
                    m.Menu.Server.Read<GetDeletionWarningRequest, DeletionWarningInfo>("IPrivacyService/GetDeletionWarning", r => new DeletionWarningInfo { Choice = r.Choice, WaitMs = 86_400_000, Ticket = m.Packs.Ticket == TicketState.Ready });
                });
                on.Menu.Desk.Go(new MenuPages.DeletionPage());
                on.Pass(1000);
                Assert.AreEqual(named, on.All.Contains("choice ticket"));
            }
        }

        // ---- the pictures

        /// <summary>Every state with its longest words on each glass: all of it can be read and nothing lies over another. Writes the pieces for the preview, too.</summary>
        [Test]
        public void TextsFit()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var (as_, on) in Shown(glass))
                    using (on)
                    {
                        Holds(on.Menu, name + " " + as_);
                        if (on.Menu.Desk.PopUp != null && on.Menu.Has("Box"))
                        {
                            Assert.GreaterOrEqual(on.Menu.Place("Box").Y, glass.Safe.Y, name + " " + as_ + " leaves the safe part");
                            Assert.LessOrEqual(on.Menu.Place("Box").Bottom, glass.Safe.Bottom, name + " " + as_ + " leaves the safe part");
                        }
                        on.Menu.WritePieces("MoneyShop-" + as_, name);
                        if (on.Menu.Desk.PopUp != null || as_.StartsWith("banner", StringComparison.Ordinal)) continue;
                        on.Menu.Scroll(100_000);
                        on.Pass(100);
                        if (on.Menu.ListAt < 50) continue;
                        Holds(on.Menu, name + " " + as_ + " end");
                        on.Menu.WritePieces("MoneyShop-" + as_ + "-end", name);
                    }
        }

        private static void Holds(PaperMenu menu, string where)
        {
            Touch.Apart(menu, where);
            var front = menu.Pieces.ToList();
            front = front.Skip(front.FindLastIndex(p => p.Counts == "scrim") + 1).ToList();
            CollectionAssert.IsEmpty(front.Where(p => p.Kind == PieceKind.Word && p.Text != "" && !Letters.Fit(p, menu.Look)).Select(p => p.Id + " \"" + p.Text + "\""), where);
            foreach (var p in front.Where(p => p.Kind == PieceKind.Word)) Assert.IsTrue(p.Text.All(c => c == '\n' || Letters.Has(c, menu.Look.Role(p.Role))), where + ": nobody can see a sign of " + p.Text);
            var words = front.Where(p => p.Kind == PieceKind.Word && p.Text != "").ToArray();
            foreach (var a in words)
                foreach (var b in words)
                    if (string.CompareOrdinal(a.Id, b.Id) < 0 && (a.Window == null) == (b.Window == null) && a.Box.X < b.Box.Right - 1 && b.Box.X < a.Box.Right - 1 && a.Box.Y < b.Box.Bottom - 1 && b.Box.Y < a.Box.Bottom - 1)
                        Assert.Fail(where + ": " + a.Id + " and " + b.Id);
            if (menu.Desk.PopUp == null || !menu.Has("Box")) return;
            var box = menu.Place("Box");
            Assert.GreaterOrEqual(box.Y, 0, where);
            Assert.LessOrEqual(box.Bottom, menu.Place("Shade").Bottom, where);
            foreach (var id in menu.Desk.PopUp.Parts().Select(e => e.Id)) Assert.IsTrue(menu.Place(id).Y >= box.Y && menu.Place(id).Bottom <= box.Bottom, where + ": " + id + " leaves its box");
        }

        private static IEnumerable<(string, MoneyShopMenu)> Shown(Glass glass)
        {
            MoneyShopMenu Open(Action<MoneyShopMenu>? before = null) => new MoneyShopMenu(before, glass);
            yield return ("shop", Open().Go());
            yield return ("shop-long", Open(m =>
            {
                Long(m);
                m.Owe(8_888_888);
                m.Packs.Ticket = TicketState.Ready;
                (m.Money.Limit, m.Money.Used) = (9_999_900, 0);
            }).Go());
            yield return ("shop-no-prices", Open(m => m.Prices.Clear()).Go());
            yield return ("shop-waits", Waiting(Open()));
            yield return ("buy", Open().Go().Tap(Middle));
            yield return ("buy-owed", Open(m => m.Owe(20)).Go().Tap(Middle));
            yield return ("buy-long", Open(m =>
            {
                Long(m);
                m.Owe(8_888_888);
                (m.Money.Limit, m.Money.Used) = (9_999_900, 0);
            }).Go().Tap("Pack/crystals_300"));
            yield return ("buy-card", Open(m => m.Owe(5)).Go().Tap(Card));
            yield return ("buy-starter", Open(m => m.Owe(5)).Go().Tap(Starter));
            var closed = Open().Go().Tap(Middle);
            closed.Money.Phone.Front.Next = InTheWindow.Cancels;
            yield return ("buy-closed", closed.Tap("Buy"));
            var opens = Open().Go().Tap(Middle);
            opens.Money.Phone.Front.StaysOpen = new TaskCompletionSource<bool>();
            yield return ("buy-opens", opens.Tap("Buy"));
            yield return ("arrived", Open(m => m.Owe(5)).Go().Tap(Middle).Tap("Buy", 3000));
            foreach (var end in Enum.GetValues(typeof(PurchaseEnd)).Cast<PurchaseEnd>().Where(e => e != PurchaseEnd.Busy && e != PurchaseEnd.Arrived))
            {
                var on = Open();
                on.Menu.Desk.Open(new NewsPopUp(on.Money.Phone.Flow, new PurchaseNews(end, "crystals_300") { UntilMs = end == PurchaseEnd.Waits ? on.Menu.Server.TimeMs + 200_000_000 : (long?)null, Code = end == PurchaseEnd.Refused ? PurchasesErrorCodes.TooMany : null }));
                on.Pass(1000);
                yield return ("end-" + end.ToString().ToLowerInvariant(), on);
            }
            yield return ("banner", Open().Banner());
            yield return ("banner-long", Open(Long).Banner());
            yield return ("direct", Open().Banner().Tap("Direct"));
            yield return ("direct-long", Open(Long).Banner().Tap("Direct"));
            var tokens = new[] { new TicketTokens { Unit = "u02", Count = 10 }, new TicketTokens { Unit = "u05", Count = 10 } };
            yield return ("buy-starter-tokens", Open(m => m.Packs.AsTokens = tokens).Go().Tap(Starter));
            // The most that this window can have to say: a limit, a debt, every unit as tokens, and the store was closed.
            var full = Open(m =>
            {
                Long(m);
                m.Owe(5);
                (m.Money.Limit, m.Money.Used) = (9_999_900, 0);
                m.Packs.AsTokens = new[] { "u02", "u04", "u05", "u08" }.Select(unit => new TicketTokens { Unit = unit, Count = 10 }).ToArray();
            }).Go().Tap(Starter);
            full.Money.Phone.Front.Next = InTheWindow.Cancels;
            yield return ("buy-starter-full", full.Tap("Buy"));
            yield return ("ticket-tokens", Open(m => (m.Packs.Ticket, m.Packs.AsTokens) = (TicketState.Ready, tokens)).Go().Tap("Ticket/Choose").Tap("Unit/u05"));
            yield return ("shop-paused", Open(Paused).Go());
            yield return ("direct-paused", Open(Paused).Banner().Tap("Direct"));
            yield return ("direct-owed", Open(Owing).Banner().Tap("Direct"));
            yield return ("ticket", Open(m => m.Packs.Ticket = TicketState.Ready).Go().Tap("Ticket/Choose").Tap("Unit/u05"));
            yield return ("shops", Open().Go("Shop"));
        }

        private static void Paused(MoneyShopMenu m)
        {
            m.Money.Shop.PausedUntilMs = m.Menu.Server.TimeMs + 80L * 86_400_000;
            m.Owe(100);
        }

        private static void Owing(MoneyShopMenu m)
        {
            foreach (var pull in new[] { "pull_1", "pull_11" }) m.Money.Shop.Refuses[pull] = PurchasesErrorCodes.OwesPull;
            m.Owe(50);
        }

        private static MoneyShopMenu Waiting(MoneyShopMenu on)
        {
            on.Go().Tap(Small);
            on.Money.Phone.Front.Next = InTheWindow.Waits;
            return on.Tap("Buy", 2000).Tap("Close");
        }

        private static void Long(MoneyShopMenu m)
        {
            foreach (var offer in m.Prices.Keys.ToArray()) m.Prices[offer] = "Rp 1.888.888,00";
            m.Prices["crystals_300"] = "Rp 1.888.888.888,00";
        }
    }
}
