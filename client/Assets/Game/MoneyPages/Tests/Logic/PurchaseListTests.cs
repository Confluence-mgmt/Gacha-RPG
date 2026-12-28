using System;
using System.Linq;
using System.Reflection;
using Game.Contracts;
using Game.Menu.Tests;
using Game.Purchases;
using Game.Purchases.Tests;
using NUnit.Framework;

namespace Game.MoneyPages.Tests
{
    public sealed class PurchaseListTests
    {
        private static string Time(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().ToString("yyyy-MM-dd\u00A0HH:mm", System.Globalization.CultureInfo.InvariantCulture);

        private static (string?, string?, string?) Row(MoneyMenu on, int i) => on.Menu.Part("Purchase/" + i) is var row ? (row.Text, row.Text2, row.Text3) : default;

        /// <summary>Date, pack, state and what arrived, and in the purchase itself the whole story.</summary>
        [Test]
        public void ShowsEachState()
        {
            using var on = new MoneyMenu(MoneyPlaces.Purchases, m =>
            {
                m.Has(MyPurchaseState.Begun);
                m.Has(MyPurchaseState.Waiting, offer: "crystals_5");
                m.Has(MyPurchaseState.NotPaid);
                m.Has(MyPurchaseState.Given, p => (p.Crystals, p.WasDouble) = (26, true));
                m.Has(MyPurchaseState.Given, p => (p.Crystals, p.Pieces) = (39, 3));
                m.Has(MyPurchaseState.Given, p => (p.Crystals, p.Refund, p.RefundedCrystals) = (26, MyRefund.Part, 13));
                m.Has(MyPurchaseState.Given, p => (p.Refund, p.RefundedCrystals) = (MyRefund.All, 13));
                m.Has(MyPurchaseState.Given, p => (p.Refund, p.RefundSettles) = (MyRefund.All, true));
                m.Has(MyPurchaseState.Given, p => (p.RefundedCrystals, p.RefundSettles) = (13, true)); // the refund was taken back just now
                m.Has(MyPurchaseState.Held, p => p.Offer = "");
                m.Has(MyPurchaseState.Held, p => p.Refund = MyRefund.All);
                m.Has(MyPurchaseState.MoneyBack);
                m.Has(MyPurchaseState.Given, p => (p.IsTest, p.Crystals) = (true, 13));
                m.Has(MyPurchaseState.Given, p => p.Crystals = 0, "monthly_card");
                m.Has(MyPurchaseState.Forgotten);
                m.Has((MyPurchaseState)99);
            });
            var expected = new (string Pack, string State, string? Came, string[] Story, bool Refund)[]
            {
                ("13 crystals", "Begun, no payment seen", null, new[] { "seen no payment yet", "Deliver again" }, false),
                ("5 crystals", "Waits for the payment", null, new[] { "not paid yet", "arrives by itself" }, false),
                ("13 crystals", "Not paid", null, new[] { "Nothing was given" }, false),
                ("13 crystals", "Arrived", "+26", new[] { "26 crystals", "gave double" }, true),
                ("3 times 13 crystals", "Arrived", "+39", new[] { "39 crystals" }, true),
                ("13 crystals", "Partly refunded", null, new[] { "26 crystals", "a part of the money", "13 crystals went back" }, true),
                ("13 crystals", "Refunded", null, new[] { "paid the money back", "13 crystals went back", "owed" }, false),
                ("13 crystals", "Refunded", null, new[] { "In a moment" }, false),
                ("13 crystals", "Arrived", "+13", new[] { "In a moment" }, true),
                ("Unknown pack", "Paid, not delivered", null, new[] { "Nothing was given", "support" }, true),
                ("13 crystals", "Refunded", null, new[] { "nothing was given", "paid the money back" }, false),
                ("13 crystals", "Money goes back", null, new[] { "nothing was given" }, false),
                ("13 crystals", "Arrived", "+13", new[] { "only a test" }, false),
                ("Monthly Card", "Arrived", null, new[] { "This has arrived." }, true),
                ("13 crystals", "Unknown to the store", null, new[] { "nothing was given", "has not told us that money went back", "ask the store", "support" }, true),
                ("13 crystals", "Update to see more", null, new[] { "update the game" }, false),
            };
            for (var i = 0; i < expected.Length; i++)
            {
                var (one, e) = (on.Money.Mine[i], expected[i]);
                if (i > 0) on.Menu.Scroll(166 * i);
                on.Menu.Pass(50);
                var id = "Purchase/" + i % 13;
                Assert.IsTrue(on.Menu.Has(id), "row " + i);
                var row = on.Menu.Ids.Where(r => r.StartsWith("Purchase/", StringComparison.Ordinal)).Select(r => (Id: r, Part: on.Menu.Part(r))).First(r => r.Part.Text2!.StartsWith(Time(one.AtMs), StringComparison.Ordinal));
                Assert.AreEqual((e.Pack, Time(one.AtMs) + "  " + e.State, e.Came), (row.Part.Text, row.Part.Text2, row.Part.Text3), i.ToString());
                on.Tap(row.Id);
                foreach (var words in e.Story) StringAssert.Contains(words, on.Says("Story"), i.ToString());
                Assert.AreEqual(e.Refund, on.Menu.Has("Refund"), "help with a refund " + i);
                Assert.IsTrue(on.Menu.Has("Support"));
                on.Tap("Back");
            }
        }

        [Test]
        public void PageByPage()
        {
            using var on = new MoneyMenu(MoneyPlaces.Purchases, m =>
            {
                m.PageSize = 3;
                for (var i = 0; i < 8; i++) m.Has(MyPurchaseState.Given, p => p.Crystals = 100 + m.Mine.Count);
            });
            Assert.IsFalse(on.Menu.Has("Purchase/3"));
            on.Tap("More");
            on.Tap("Purchase/5");
            StringAssert.Contains("105 crystals", on.Says("Story"));
            // Back again: as many as before, and how they are now.
            on.Money.Mine[5].Refund = MyRefund.All;
            on.Tap("Back");
            StringAssert.Contains("Refunded", Row(on, 5).Item2);

            on.Menu.Server.Offline = true;
            on.Tap("More");
            StringAssert.Contains("could not be loaded", on.Says("Words"));
            on.Tap("Close");
            Assert.IsTrue(on.Menu.Has("Purchase/5"));
            on.Menu.Server.Offline = false;
            on.Tap("More");
            Assert.AreEqual("+107", Row(on, 7).Item3);
            Assert.IsFalse(on.Menu.Has("More"));
        }

        [Test]
        public void NothingBought()
        {
            using var on = new MoneyMenu(MoneyPlaces.Purchases);
            StringAssert.Contains("no purchase", on.Says("None"));
            Assert.IsTrue(on.Menu.Has("Again"));
        }

        /// <summary>It finds what is paid and not here, says what became of it, and the list and the crystals are asked for anew.</summary>
        [Test]
        public void DeliversAgain([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore store)
        {
            using var on = new MoneyMenu(MoneyPlaces.Purchases, store: store);
            on.Tap("Again");
            StringAssert.StartsWith("The store has nothing left", on.Says("Words"));
            on.Tap("Close");

            foreach (var product in new[] { "crystals_5", "crystals_13", "crystals_13", "crystals_300" }) on.Money.Shop.NewPaper(product, null, Purchases.Tests.Money.Taken);
            on.Money.Shop.Papers[1].Refused = on.Money.Shop.Papers[2].Refused = PurchasesErrorCodes.NotGood;
            on.Money.Shop.Papers[3].Refused = PurchasesErrorCodes.StoreAway;
            on.Money.Has(MyPurchaseState.Given);
            on.Menu.Server.Arrived.Clear();
            on.Tap("Again");
            var said = on.Says("Words");
            StringAssert.StartsWith("Found: 4", said);
            StringAssert.Contains("5 crystals\nYour purchase has arrived: 10 crystals.", said);
            StringAssert.Contains("2 times 13 crystals\nWe could not confirm this purchase", said);
            StringAssert.Contains("has not confirmed it yet", said);
            Assert.IsEmpty(on.Money.Phone.Flow.News, "all of it is read");
            CollectionAssert.IsSubsetOf(new[] { "GetWallet", "GetMyPurchases" }, on.Menu.Server.Calls);
            Assert.IsTrue(on.Menu.Has("Purchase/0"), "it is in the list");
            Assert.AreEqual(1, on.Money.Shop.Papers[0].Finished);
        }

        [Test]
        public void SaysWhenNobodyCouldLook()
        {
            using (var on = new MoneyMenu(MoneyPlaces.Purchases, hasStore: false))
            {
                on.Tap("Again");
                StringAssert.StartsWith("There is no store on this phone", on.Says("Words"));
            }
            using var silent = new MoneyMenu(MoneyPlaces.Purchases);
            silent.Money.Phone.Front.Fault = new InvalidOperationException("no");
            silent.Tap("Again");
            StringAssert.StartsWith("The store did not answer", silent.Says("Words"));
        }

        /// <summary>One that arrives by itself changes the list under the eyes of the player, once.</summary>
        [Test]
        public void WhatArrivesByItselfIsShown()
        {
            using var on = new MoneyMenu(MoneyPlaces.Purchases, m => m.Has(MyPurchaseState.Waiting));
            on.Money.Mine[0].State = MyPurchaseState.Given;
            StringAssert.Contains("Waits", Row(on, 0).Item2);
            on.Money.Phone.Front.Tell(on.Money.Shop.NewPaper("crystals_13", null, Purchases.Tests.Money.Taken));
            on.Menu.Server.Arrived.Clear();
            on.Menu.Pass(2000);
            StringAssert.Contains("Arrived", Row(on, 0).Item2);
            Assert.AreEqual(1, on.Menu.Server.Calls.Count(c => c == "GetMyPurchases"));
        }

        /// <summary>The page of the store that took the money, whatever phone this is.</summary>
        [Test]
        public void LeadsToTheStore([Values(PurchaseStore.Apple, PurchaseStore.Google)] PurchaseStore phone)
        {
            using var on = new MoneyMenu(MoneyPlaces.Purchases, m =>
            {
                m.Has(MyPurchaseState.Given, p => p.Store = PurchaseStore.Apple);
                m.Has(MyPurchaseState.Held, p => p.Store = PurchaseStore.Google);
                m.Has(MyPurchaseState.Given, p => p.Store = (PurchaseStore)7);
            }, store: phone);
            foreach (var (row, name, says) in new[] { (0, "App Store", "Only the App Store can pay you back"), (1, "Google Play", "Google Play tells you") })
            {
                on.Tap("Purchase/" + row);
                StringAssert.Contains(says, on.Says("Refund/Words"));
                Assert.AreEqual("Ask " + name, on.Menu.Part("Refund").Text);
                on.Tap("Refund");
                on.Tap("Back");
            }
            CollectionAssert.AreEqual(new[] { "https://reportaproblem.apple.com/", "https://support.google.com/googleplay/answer/2479637" }, on.Money.Opened);
            on.Tap("Purchase/2");
            Assert.IsFalse(on.Menu.Has("Refund"), "a store that this app does not know");
            on.Tap("Support");
            Assert.AreEqual("Support", on.Menu.Part("Title").Text);
        }

        /// <summary>Both stand in the last tab, and lead to each other.</summary>
        [Test]
        public void TheMenuLeadsThere()
        {
            using var on = new MoneyMenu("Menu");
            on.Tap("Column/Purchases");
            Assert.AreEqual("My purchases", on.Menu.Part("Title").Text);
            on.Tap("ToLimit");
            Assert.AreEqual("Monthly limit", on.Menu.Part("Title").Text);
            on.Tap("Purchases");
            Assert.AreEqual("My purchases", on.Menu.Part("Title").Text);
        }

        [Test]
        public void EveryWordIsThere()
        {
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!).ToArray();
            foreach (var id in ids) Assert.IsTrue(PaperMenu.Words.HasText(id), id);
            var there = System.Text.RegularExpressions.Regex.Matches(System.IO.File.ReadAllText(System.IO.Path.Combine(PaperMenu.Repo, "strings/text/money_pages.en.json")), "\"(money_pages[^\"]*)\":").Select(m => m.Groups[1].Value);
            CollectionAssert.AreEquivalent(ids, there);
        }
    }
}
