using System;
using System.Linq;
using Game.Contracts;
using Game.Purchases;
using Game.Purchases.Tests;
using NUnit.Framework;

namespace Game.MoneyPages.Tests
{
    public sealed class LimitPageTests
    {
        private static string Time(long ms) => DateTimeOffset.FromUnixTimeMilliseconds(ms).ToLocalTime().ToString("yyyy-MM-dd\u00A0HH:mm", System.Globalization.CultureInfo.InvariantCulture);

        private static string[] Numbers(MoneyMenu on) => new[] { "Limit", "Spent", "Waits", "Left" }.Select(id => on.Menu.Part("Month/" + id).Text!).ToArray();

        private static void Type(MoneyMenu on, string amount)
        {
            on.Tap("Change");
            Assert.IsNotNull(on.Menu.Part("Set").Tint, "nothing is typed yet");
            on.Tap("Amount");
            on.Money.Keys.Type(amount);
            on.Menu.Pass(100);
            on.Tap("Set");
        }

        /// <summary>Lower counts at once, after one more question. Higher counts on the day that the server says, and until then it can be taken back.</summary>
        [Test]
        public void LowerNowHigherLater()
        {
            using var on = new MoneyMenu(MoneyPlaces.Limit);
            CollectionAssert.AreEqual(new[] { "$50.00", "$14.99", "$4.99", "$30.02" }, Numbers(on));
            StringAssert.Contains(Time(on.Money.NextMonthAtMs), on.Says("Month/Ends"));

            Type(on, "25");
            StringAssert.Contains("Your limit is $25.00 a month from now on.", on.Says("Words"));
            StringAssert.Contains("7 days", on.Says("Words"));
            Assert.AreEqual(5000, on.Money.Limit, "nothing is sent before the yes");
            on.Tap("Yes");
            CollectionAssert.AreEqual(new[] { "$25.00", "$14.99", "$4.99", "$5.02" }, Numbers(on));

            Type(on, "100");
            var at = on.Menu.Server.TimeMs + 7 * MoneyCalls.Day;
            Assert.AreEqual(((long?)10_000, at), on.Money.Raise);
            StringAssert.Contains($"From {Time(at)} on your limit is $100.00. Until then it stays at $25.00.", on.Says("Words"));
            on.Tap("Close");
            StringAssert.Contains(Time(at), on.Says("Raise/Words"));
            Assert.AreEqual("$25.00", Numbers(on)[0]);

            // On that day, with nobody touching it.
            on.Menu.Server.TimeMs = at;
            on.Menu.Pass(6000);
            Assert.IsFalse(on.Menu.Has("Raise"));
            Assert.AreEqual("$100.00", Numbers(on)[0]);

            on.Tap("Change");
            on.Tap("None");
            Assert.AreEqual(((long?)null, on.Menu.Server.TimeMs + 7 * MoneyCalls.Day), on.Money.Raise);
            on.Tap("Close");
            StringAssert.Contains("you have no limit", on.Says("Raise/Words"));
            on.Tap("Raise/Stop");
            Assert.IsNull(on.Money.Raise);
            Assert.IsFalse(on.Menu.Has("Raise"));
            Assert.AreEqual("$100.00", Numbers(on)[0]);
        }

        /// <summary>The keyboard of the phone brings the digits of its language: Arab, Persian, Devanagari, Bengali, wide ones, and those of Adlam, of which each is two signs.</summary>
        [TestCase("25")]
        [TestCase("\u0662\u0665")]
        [TestCase("\u06F2\u06F5")]
        [TestCase("\u0968\u096B")]
        [TestCase("\u09E8\u09EB")]
        [TestCase("\uFF12\uFF15")]
        [TestCase("\U0001E952\U0001E955")]
        [TestCase("2\u0665")]
        public void OtherDigits(string typed)
        {
            using var on = new MoneyMenu(MoneyPlaces.Limit);
            on.Tap("Change");
            on.Tap("Amount");
            on.Money.Keys.Type(typed);
            on.Menu.Pass(100);
            Assert.AreEqual("$25.00", on.Menu.Part("Amount").Text, "he reads what it was taken for");
            on.Tap("Set");
            on.Tap("Yes");
            Assert.AreEqual(2500, on.Money.Limit);
        }

        /// <summary>As much as before in any digits, and nothing that only looks like a number.</summary>
        [TestCase("99999", 99_999L)]
        [TestCase("\U0001E959\U0001E959\U0001E959\U0001E959\U0001E959", 99_999L)]
        [TestCase("0", 0L)]
        [TestCase("\u0660\u0660\u0667", 7L)]
        [TestCase("100000", null)]
        [TestCase("\u00B2\u00B5", null)] // small raised ones
        [TestCase("\u00BD", null)]
        [TestCase("\u2167", null)] // a Roman eight
        [TestCase("\u4E94", null)] // a Chinese five is a word
        [TestCase("\u0665\u066B\u0665", null)] // with the Arab sign for a fraction
        [TestCase("half a sign", null)]
        [TestCase("", null)]
        public void WhatIsANumber(string typed, long? dollars)
        {
            if (typed == "half a sign") typed = "2" + (char)0xD83A; // not in the name of a case: no file could hold it
            using var on = new MoneyMenu(MoneyPlaces.Limit, m => m.Limit = null);
            on.Tap("Change");
            on.Tap("Amount");
            on.Money.Keys.Type(typed);
            on.Menu.Pass(100);
            Assert.AreEqual(dollars == null, on.Menu.Part("Set").Tint != null);
            if (dollars is { } known) Assert.AreEqual(Said.Dollars(known * 100), on.Menu.Part("Amount").Text);
        }

        /// <summary>The yes lies where the button before it lay. A second quick tap there says nothing.</summary>
        [Test]
        public void TwoQuickTapsAreNoYes()
        {
            using var on = new MoneyMenu(MoneyPlaces.Limit);
            on.Tap("Change");
            on.Tap("Amount");
            on.Money.Keys.Type("25");
            on.Menu.Pass(100);
            Assert.IsTrue(on.Menu.Tap("Set"));
            on.Menu.Pass(300);
            Assert.IsFalse(on.Menu.Tap("Yes"));
            on.Menu.Pass(1000);
            Assert.AreEqual(5000, on.Money.Limit);
            on.Tap("Yes");
            Assert.AreEqual(2500, on.Money.Limit);
        }

        [Test]
        public void WithoutALimit()
        {
            using var on = new MoneyMenu(MoneyPlaces.Limit, m => m.Limit = null);
            CollectionAssert.AreEqual(new[] { "No limit", "$14.99", "$4.99", "No limit" }, Numbers(on));
            Assert.AreEqual("Set a limit", on.Menu.Part("Change").Text);
            Type(on, "0"); // the first one holds at once, and nothing at all is a limit too
            StringAssert.Contains("$0.00", on.Says("Words"));
            StringAssert.Contains("nothing more can be bought", on.Says("Words"));
            on.Tap("Yes");
            CollectionAssert.AreEqual(new[] { "$0.00", "$14.99", "$4.99", "$0.00" }, Numbers(on));
            StringAssert.StartsWith("Your limit is used up.", on.Says("Month/Ends"));
        }

        /// <summary>What was spent before a lower limit stays spent, and there is never less than nothing left.</summary>
        [Test]
        public void ALowerOneThanWhatIsSpent()
        {
            using var on = new MoneyMenu(MoneyPlaces.Limit);
            on.Money.Raise = (9000, on.Menu.Server.TimeMs + MoneyCalls.Day);
            on.Menu.Desk.Refresh();
            on.Menu.Pass(100);
            Type(on, "10");
            StringAssert.Contains("That much is used already", on.Says("Words"));
            StringAssert.Contains("is cancelled", on.Says("Words"));
            on.Tap("Yes");
            CollectionAssert.AreEqual(new[] { "$10.00", "$14.99", "$4.99", "$0.00" }, Numbers(on));
            Assert.IsNull(on.Money.Raise);
        }

        /// <summary>It is said before, and the button that could only be refused is not there.</summary>
        [Test]
        public void WhereNoneCanBeRaised()
        {
            using var on = new MoneyMenu(MoneyPlaces.Limit, m => m.WaitMs = 0);
            on.Tap("Change");
            Assert.IsFalse(on.Menu.Has("None"));
            StringAssert.Contains("cannot be raised", on.Says("Words"));
            on.Tap("Close");
            Type(on, "10");
            StringAssert.Contains("cannot be raised", on.Says("Words"));
            StringAssert.DoesNotContain("days", on.Says("Words"));
            on.Tap("Close");
            Type(on, "99"); // typed all the same: the server says no, and nothing is different
            Assert.AreEqual(5000, on.Money.Limit);
            Assert.IsNull(on.Money.Raise);
            Assert.IsTrue(on.Menu.Has("Box"));
        }

        [Test]
        public void NothingTypedIsNothingSent([Values("", "12a", "-5", "1.5")] string typed)
        {
            using var on = new MoneyMenu(MoneyPlaces.Limit);
            on.Tap("Change");
            on.Tap("Amount");
            on.Money.Keys.Type(typed);
            on.Menu.Pass(100);
            on.Tap("Set"); // asks for the keyboard again
            Assert.IsTrue(on.Money.Keys.Open);
            Assert.AreEqual(5000, on.Money.Limit);
            CollectionAssert.DoesNotContain(on.Menu.Server.Calls, "SetSpendingLimit");
        }

        /// <summary>US dollars by our list, and beside it what the store itself asks. Without its word nobody makes one up.</summary>
        [Test]
        public void SaysHowItCounts()
        {
            using (var on = new MoneyMenu(MoneyPlaces.Limit))
            {
                StringAssert.Contains("US dollars by our price list", on.Says("How/Words"));
                StringAssert.Contains("(5 crystals) your store asks 2,29\u00A0\u20ac. For the limit it counts $1.99.", on.Says("How/Words"));
                on.Money.Phone.Front.Prices.Remove("crystals_5");
                on.Menu.Desk.Refresh();
                on.Menu.Pass(100);
                StringAssert.Contains("(13 crystals) your store asks 5,99\u00A0\u20ac. For the limit it counts $4.99.", on.Says("How/Words"));
            }
            using var none = new MoneyMenu(MoneyPlaces.Limit, hasStore: false);
            StringAssert.Contains("(5 crystals) counts $1.99, whatever your store asks", none.Says("How/Words"));
            StringAssert.DoesNotContain("\u20ac", none.Says("How/Words"));
        }

        /// <summary>The server says no, the window of the store never opens, and one tap leads to the limit.</summary>
        [Test]
        public void StopsBeforeTheStore()
        {
            using var on = new MoneyMenu();
            on.Money.Used = 4800;
            on.Money.Shop.Gate = PrivacyErrorCodes.OverLimit;
            var buying = LimitStop.BuyAsync(on.Menu.Desk, on.Money.Phone.Flow, "crystals_13");
            Assert.AreEqual((PurchaseEnd.Refused, PrivacyErrorCodes.OverLimit), (buying.Result.End, buying.Result.Code));
            on.Menu.Pass(1000);
            Assert.AreEqual((0, 0), (on.Money.Phone.Front.Windows, on.Money.Shop.Starts.Count));
            StringAssert.Contains("The store was not opened and nothing was paid.", on.Says("Words"));
            StringAssert.Contains("(13 crystals) counts $4.99. You have $2.00 left of $50.00.", on.Says("Words"));
            StringAssert.Contains("$4.99 of your limit is what you began or what waits for the payment. If nothing is paid, it is free again.", on.Says("Words"));
            Assert.IsEmpty(on.Money.Phone.Flow.News, "it is told, and nobody tells it again");
            on.Tap(MoneyPlaces.Limit);
            Assert.AreEqual("Monthly limit", on.Menu.Part("Title").Text);

            // Nothing is begun and nothing waits: then nothing is said of it.
            on.Money.Waiting = 0;
            _ = LimitStop.BuyAsync(on.Menu.Desk, on.Money.Phone.Flow, "crystals_13");
            on.Menu.Pass(1000);
            StringAssert.Contains("You have $2.00 left", on.Says("Words"));
            StringAssert.DoesNotContain("$0.00", on.Says("Words"));
            StringAssert.DoesNotContain("waits for the payment", on.Says("Words"));
            on.Tap("Close");

            // The limit is higher by now: no number that does not fit is said.
            foreach (var limit in new long?[] { 50_000, null })
            {
                on.Money.Limit = limit;
                _ = LimitStop.BuyAsync(on.Menu.Desk, on.Money.Phone.Flow, "crystals_13");
                on.Menu.Pass(1000);
                StringAssert.DoesNotContain("$", on.Says("Words"));
                on.Tap("Close");
            }

            // Every other end is for the shop to tell, and what may be bought is bought.
            on.Money.Shop.Gate = PrivacyErrorCodes.CountryClosed;
            Assert.AreEqual(PurchaseEnd.Refused, LimitStop.BuyAsync(on.Menu.Desk, on.Money.Phone.Flow, "crystals_13").Result.End);
            Assert.IsNull(on.Menu.Desk.PopUp);
            on.Money.Shop.Gate = null;
            Assert.AreEqual(PurchaseEnd.Arrived, LimitStop.BuyAsync(on.Menu.Desk, on.Money.Phone.Flow, "crystals_13").Result.End);
        }
    }
}
