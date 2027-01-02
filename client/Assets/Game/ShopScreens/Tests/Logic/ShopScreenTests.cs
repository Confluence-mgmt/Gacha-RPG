using System;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using MessagePack;
using NUnit.Framework;

namespace Game.ShopScreens.Tests
{
    public sealed class ShopScreenTests
    {
        private const string Pack = "Offer/sh_market/market_pack", Gold = "Offer/sh_market/market_gold", Daily = "Offer/sh_market/market_daily", Stone = "Offer/sh_tokens/tokens_break";

        private static PaperMenu Open(out ShopCalls shops, Action<ShopCalls>? before = null, long bells = 130)
        {
            var menu = new PaperMenu(ShopPlaces.Shop());
            shops = menu.Player.WithShops();
            menu.Player.Wallet["market_bell"] = bells;
            before?.Invoke(shops);
            menu.Start();
            Assert.IsTrue(menu.Tap("Tabs/Shop"));
            menu.Pass(1000);
            return menu;
        }

        /// <summary>Groups that a finger turns, each offer with what is inside, how often and until when.</summary>
        [Test]
        public void Offers()
        {
            using var menu = Open(out _);
            Assert.IsFalse(menu.Has("Top/Gold"), "it has a head of its own");
            Assert.IsFalse(menu.Has("Title"));
            Assert.IsFalse(menu.Has("Back"));
            Assert.AreEqual("460", menu.Part("Paid/Count").Text);
            Assert.AreEqual("1,000", menu.Part("Free/Count").Text);

            // What ends comes first. In our own frame all of it: things, how many more, how often, price, end.
            Assert.That(menu.Place("Group/sh_market").Y, Is.LessThan(menu.Place("Group/sh_tokens").Y));
            Assert.AreEqual("Waking Ember", menu.Part(Pack + "/Title").Text);
            Assert.AreEqual("Waking Ember x5", menu.Part(Pack + "/Gives/0/Name").Text);
            Assert.AreEqual("Gold x20,000", menu.Part(Pack + "/Gives/1/Name").Text);
            Assert.AreEqual("and 2 more", menu.Part(Pack + "/More").Text, "nothing is kept quiet");
            Assert.AreEqual("5 of 5 left", menu.Part(Pack + "/Stock").Text);
            Assert.AreEqual("40", menu.Part(Pack + "/Price/0").Text);
            Assert.AreEqual("You have 130 War Coin", menu.Part(Pack + "/Held").Text, "nobody has to tap to learn whether he can pay it");
            Assert.AreEqual("button", menu.Part(Pack + "/Price").Tint);
            Assert.AreEqual("Ends in 2 d", menu.Part(Pack).Text2);
            Assert.IsNull(menu.Part(Stone).Text2, "no end, so none is said");
            Assert.IsFalse(menu.Has(Stone + "/Stock"), "as many as one likes");

            // A finger to the left: the next one comes from the right while this one goes.
            var place = menu.Place(Pack).X;
            menu.Swipe(Pack, 1);
            menu.Pass(60);
            Assert.That(menu.Place(Pack).X, Is.LessThan(place));
            Assert.That(menu.Place(Gold).X, Is.GreaterThan(place));
            Assert.AreEqual(1, menu.Pose(Stone).Alpha, "the other groups stand still");
            Assert.AreEqual(0, menu.Pose(Stone).Side);
            menu.Pass(400);
            Assert.IsFalse(menu.Has(Pack));
            Assert.AreEqual(place, menu.Place(Gold).X, .01f);
            Assert.AreEqual("orb_on", menu.Part("Dot/sh_market/1").Art);
            Assert.AreEqual("orb", menu.Part("Dot/sh_market/0").Art);
            menu.Built();
            menu.Pass(1000);
            Assert.AreEqual(0, menu.Built(), "nothing moves, so nothing is built");

            // By the arrows too, and round the end.
            Assert.IsTrue(menu.Tap("After/sh_market"));
            menu.Pass(400);
            Assert.AreEqual("2 of 2 left today", menu.Part(Daily + "/Stock").Text);
            Assert.AreEqual("500", menu.Part(Daily + "/Price/0").Text);
            Assert.AreEqual("1", menu.Part(Daily + "/Price/1").Text);
            Assert.IsTrue(menu.Tap("After/sh_market"));
            menu.Pass(400);
            Assert.IsTrue(menu.Has(Pack));
            Assert.IsTrue(menu.Tap("Before/sh_market"));
            menu.Pass(400);
            Assert.IsTrue(menu.Has(Daily));
        }

        [Test]
        public void NothingIsPaidWithoutASecondTap()
        {
            using var menu = Open(out _);
            menu.Tap(Pack);
            menu.Pass(300);
            // What it costs and what he has: each with its word, its picture and how many (T-281).
            var coin = Things.Name(PaperMenu.Words, "market_bell");
            Assert.AreEqual(("Costs", "40 " + coin, "You have", "130 " + coin), (menu.Part("Price").Text, menu.Part("Price/0").Text, menu.Part("Held").Text, menu.Part("Held/0").Text));
            Assert.AreEqual("icon_" + Things.Icon("market_bell"), menu.Part("Price/0/Sign").Art);
            Assert.AreEqual(menu.Part("Price/0/Sign").Art, menu.Part("Held/0/Sign").Art);
            Assert.AreEqual("body", menu.Part("Held/0").Role, "enough");
            Assert.AreEqual("Smith's Powder x50", menu.Part("Gives/4/Name").Text, "here all of it stands");
            CollectionAssert.DoesNotContain(menu.Server.Calls, "Buy");
            menu.Tap("Close");
            menu.Pass(300);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "Buy");

            menu.Tap(Pack);
            menu.Pass(300);
            menu.Tap("MorePieces");
            menu.Pass(50);
            Assert.AreEqual("2", menu.Part("Count").Text);
            Assert.AreEqual("Gold x40,000", menu.Part("Gives/1/Name").Text);
            StringAssert.StartsWith("80 ", menu.Part("Price/0").Text);
            Assert.IsTrue(menu.Tap("Buy"));
            menu.Tap("Buy");
            menu.Pass(1000);
            var sent = menu.Server.Arrived.Where(a => a.Call.EndsWith("/Buy", StringComparison.Ordinal)).Select(a => MessagePackSerializer.Deserialize<BuyRequest>(a.Bytes)).Single();
            Assert.AreEqual("sh_market", sent.Shop);
            Assert.AreEqual("market_pack", sent.Line);
            Assert.AreEqual(2, sent.Count);
            Assert.AreEqual(50, menu.Desk.Player.Count("market_bell"));
            Assert.AreEqual(10, menu.Desk.Player.Count("soul"));
            Assert.IsFalse(menu.Has("Buy"), "it closes");
            Assert.AreEqual("3 of 5 left", menu.Part(Pack + "/Stock").Text);
        }

        /// <summary>The server did it and nobody heard: Retry sends the very same purchase.</summary>
        [Test]
        public void ALostAnswerNeverBuysTwice()
        {
            using var menu = Open(out var shops);
            menu.Tap(Pack);
            menu.Pass(300);
            for (var i = 0; i < 10; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            menu.Tap("Buy");
            menu.Pass(1000);
            Assert.IsTrue(menu.Has("Yes"), "there is no way but to ask again");
            Assert.AreEqual(4, shops.Line("market_pack").Left);
            menu.Server.Accidents.Clear();
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.AreEqual(4, shops.Line("market_pack").Left);
            Assert.AreEqual(90, menu.Desk.Player.Count("market_bell"));
            Assert.AreEqual(1, menu.Server.Arrived.Where(a => a.Call.EndsWith("/Buy", StringComparison.Ordinal)).Select(a => MessagePackSerializer.Deserialize<BuyRequest>(a.Bytes).RequestId).Distinct().Count());
            Assert.IsFalse(menu.Has("Buy"));
        }

        /// <summary>
        /// Paid, no answer, and the clock of the phone moved before Retry: nobody can ask for that answer any more. It is not called a
        /// no, and the box with its price is gone, so that no tap in the same place pays again.
        /// </summary>
        [TestCase(25)]
        [TestCase(-2)]
        public void WhenNobodyKnowsWhetherItWasPaidTheBoxIsGone(int hours)
        {
            using var menu = Open(out var shops);
            menu.Tap(Pack);
            menu.Pass(300);
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            menu.Tap("Buy");
            menu.Pass(1000);
            Assert.AreEqual(90, menu.Player.Wallet["market_bell"]);
            menu.Server.TimeMs += hours * 3_600_000L;
            menu.Tap("Yes");
            menu.Pass(1000);
            Assert.AreEqual(PaperMenu.Words.Text(Menu.TextIds.LostBody), menu.Part("Box").Text2);
            Assert.IsFalse(menu.Has("Buy"));
            for (var i = 0; i < 5; i++)
            {
                foreach (var id in new[] { "Yes", "Buy", "Close" }) menu.Tap(id);
                menu.Pass(500);
            }
            Assert.AreEqual(90, menu.Player.Wallet["market_bell"], "nothing is paid a second time");
            Assert.AreEqual(90, menu.Desk.Player.Count("market_bell"));
            Assert.AreEqual(4, shops.Line("market_pack").Left);
            Assert.AreEqual("4 of 5 left", menu.Part(Pack + "/Stock").Text, "the player sees how it is");
        }

        /// <summary>Another price than the one that was seen: nothing is paid, the new one is there, and only the player taps again.</summary>
        [Test]
        public void AnotherPriceIsSaidAndNotPaid()
        {
            using var menu = Open(out var shops);
            menu.Tap(Pack);
            menu.Pass(300);
            shops.Change("market_pack", l => l.Price[0].Count = 60);
            menu.Tap("Buy");
            menu.Pass(1000);
            Assert.AreEqual(PaperMenu.Words.Text("refused.shops_changed"), menu.Part("Box").Text2);
            Assert.AreEqual(130, menu.Player.Wallet["market_bell"]);
            menu.Tap("Close");
            menu.Pass(300);
            StringAssert.StartsWith("60 ", menu.Part("Price/0").Text);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "Buy"));
            menu.Tap("Buy");
            menu.Pass(500);
            Assert.AreEqual(70, menu.Player.Wallet["market_bell"]);
        }

        [Test]
        public void WhatCannotBeBoughtSaysWhy()
        {
            using var menu = Open(out _, s => s.Change("tokens_break", l => (l.Stock, l.Left, l.StockEvery) = (1, 0, StockEvery.Week)));
            Assert.AreEqual("Sold out", menu.Part(Stone).Flag);
            menu.Tap(Stone);
            menu.Pass(300);
            StringAssert.Contains(PaperMenu.Words.Text("refused.shops_sold_out"), menu.Part("Notes").Text);
            Assert.AreEqual("off", menu.Part("Buy").Tint);
            menu.Tap("Buy");
            menu.Pass(300);
            Assert.AreEqual(PaperMenu.Words.Text("refused.shops_sold_out"), menu.Part("Box").Text2);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "Buy");
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("After/sh_tokens");
            menu.Pass(400);
            Assert.AreEqual("off", menu.Part("Offer/sh_tokens/tokens_unit/Price").Tint, "he has 5 of 900");
            Assert.AreEqual("low", menu.Part("Offer/sh_tokens/tokens_unit/Held").Role, "and it is red");
            Assert.AreEqual("You have 5", menu.Part("Offer/sh_tokens/tokens_unit/Held").Text, "a dull price is explained, also where the name has no room");
            menu.Tap("Offer/sh_tokens/tokens_unit");
            menu.Pass(300);
            Assert.AreEqual(("section", "low"), (menu.Part("Price/0").Role, menu.Part("Held/0").Role), "what is too little is red in the question too");
            menu.Tap("Close");
            menu.Pass(1000);
            menu.Tap("Offer/sh_tokens/tokens_unit");
            menu.Pass(300);
            StringAssert.Contains("Still missing: Echo Token x895", menu.Part("Notes").Text);
        }

        /// <summary>The app asks again by itself while the player reads: what is another one now is laid over the box, and that tap pays nothing.</summary>
        [Test]
        public void WhatChangesUnderTheBoxIsSaid()
        {
            foreach (var change in new Action<ShopLineInfo>[]
            {
                l => l.Price[0].Count = 60,
                l => l.Gives[0].Count = 4,
                l => l.Becomes = new[] { new BecomesInfo { Unit = "u08", Gives = new ItemCount { Item = "dupe_token", Count = 30 } } },
            })
            {
                using var menu = Open(out var shops);
                menu.Tap(Pack);
                menu.Pass(300);
                menu.Desk.Refresh();
                menu.Pass(300);
                Assert.IsTrue(menu.Has("Buy"));
                Assert.AreNotEqual(PaperMenu.Words.Text("refused.shops_changed"), menu.Part("Box").Text2, "the same is no news");
                shops.Change("market_pack", change);
                menu.Desk.Refresh();
                menu.Pass(PaperMenu.Picture);
                Assert.IsFalse(menu.Tap("Buy"), "it lies over the box in the same picture");
                Assert.AreEqual(PaperMenu.Words.Text("refused.shops_changed"), menu.Part("Box").Text2);
                menu.Pass(1000);
                CollectionAssert.DoesNotContain(menu.Server.Calls, "Buy");
                Assert.AreEqual(130, menu.Player.Wallet["market_bell"]);
                menu.Tap("Close");
                menu.Pass(300);
                Assert.IsTrue(menu.Tap("Buy"));
            }
        }

        /// <summary>How much is missing for the chosen number, before the tap, and what the server says about it after one.</summary>
        [Test]
        public void HowMuchIsMissing()
        {
            using var menu = Open(out var shops);
            menu.Tap(Pack);
            menu.Pass(300);
            menu.Tap("Most");
            menu.Pass(50);
            Assert.AreEqual("3", menu.Part("Count").Text, "130 bells pay three of five");
            Assert.IsNull(menu.Part("Buy").Tint);
            StringAssert.DoesNotContain("Still missing", menu.Part("Notes").Text);
            menu.Tap("MorePieces");
            menu.Pass(50);
            StringAssert.Contains("Still missing: War Coin x30", menu.Part("Notes").Text);
            Assert.AreEqual("off", menu.Part("Buy").Tint);
            menu.Tap("Fewer");
            menu.Pass(50);
            StringAssert.DoesNotContain("Still missing", menu.Part("Notes").Text);

            // Some were spent elsewhere: the server knows it, and the app does not, because its own question stays without an answer.
            menu.Player.Wallet["market_bell"] = 100;
            var (before, asked) = (menu.Server.Slow, 0);
            menu.Server.Slow = () => asked++ == 0 ? Task.CompletedTask : new TaskCompletionSource<bool>().Task;
            menu.Tap("Buy");
            menu.Pass(500);
            menu.Server.Slow = before;
            Assert.AreEqual(130, menu.Desk.Player.Count("market_bell"));
            Assert.AreEqual(PaperMenu.Words.Text("refused.wallet_not_enough"), menu.Part("Box").Text2);
            menu.Tap("Close");
            menu.Pass(300);
            StringAssert.Contains("Still missing: War Coin x20", menu.Part("Notes").Text);
            Assert.AreEqual(5, shops.Line("market_pack").Left);
        }

        /// <summary>
        /// The buttons stay under the finger whatever comes: another number, something missing, a refusal by the server, the last one sold, the end of the shop.
        /// </summary>
        [TestCase(130)]
        [TestCase(100_000)]
        public void TheButtonsStayWhateverComes(int bells)
        {
            foreach (var (code, change) in new (string, Action<ShopLineInfo>)[]
            {
                (ShopsErrorCodes.SoldOut, l => (l.Left, l.Refused) = (0, ShopsErrorCodes.SoldOut)),
                (ShopsErrorCodes.NoRoom, l => l.Refused = ShopsErrorCodes.NoRoom),
                (ShopsErrorCodes.Changed, l => l.Left = 1),
                (ShopsErrorCodes.Changed, l => l.Price[0].Count = 60),
            })
            {
                using var menu = Open(out var shops, bells: bells);
                menu.Tap(Pack);
                menu.Pass(300);
                var ids = new[] { "Buy", "Close", "Price", "Box", "Fewer", "MorePieces", "Most" };
                var places = ids.Select(menu.Place).ToArray();
                void Stand(string when)
                {
                    for (var i = 0; i < ids.Length; i++) Assert.AreEqual(places[i].Y, menu.Place(ids[i]).Y, .01f, code + ", " + when + ": " + ids[i]);
                }
                for (var i = 0; i < 4; i++)
                {
                    menu.Tap("MorePieces");
                    menu.Pass(50);
                    Stand("more");
                }
                for (var i = 0; i < 4; i++) menu.Tap("Fewer");
                menu.Pass(50);
                Stand("fewer");
                shops.Change("market_pack", change);
                menu.Tap("Buy");
                menu.Pass(1000);
                menu.Tap("Close"); // the message
                menu.Pass(300);
                Assert.IsTrue(menu.Has("Buy"), code);
                Stand("after the refusal");
            }
        }

        /// <summary>Never more than there are, however much the player has.</summary>
        [Test]
        public void MostStopsAtWhatIsLeft()
        {
            using var menu = Open(out _, s => s.Change("market_pack", l => (l.Left, l.Price[0].Count) = (4, 1)));
            menu.Tap(Pack);
            menu.Pass(300);
            menu.Tap("Most");
            menu.Pass(50);
            Assert.AreEqual("4", menu.Part("Count").Text);
            menu.Tap("MorePieces");
            menu.Pass(50);
            Assert.AreEqual("4", menu.Part("Count").Text);
        }

        [Test]
        public void ItStaysUntilItIsPaid()
        {
            using var menu = Open(out _);
            menu.Tap(Pack);
            menu.Pass(300);
            menu.Hold = true;
            menu.Tap("Buy");
            menu.Pass(500);
            menu.Tap("Close");
            menu.Pass(500);
            Assert.IsTrue(menu.Has("Buy"), "it is being paid");
            menu.Hold = false;
            menu.Pass(1000);
            Assert.IsFalse(menu.Has("Buy"));
            Assert.AreEqual(90, menu.Desk.Player.Count("market_bell"));
        }

        /// <summary>The box is full: the unit is in the mail, and the player hears it.</summary>
        [Test]
        public void WhatGoesToTheMailIsSaid()
        {
            using var menu = Open(out var shops, s => s.Change("tokens_unit", l => l.Price[0].Count = 1));
            shops.BoxIsFull = true;
            menu.Tap("After/sh_tokens");
            menu.Pass(400);
            menu.Tap("Offer/sh_tokens/tokens_unit");
            menu.Pass(300);
            menu.Tap("Buy");
            menu.Pass(1000);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.Mail), menu.Part("Box").Text);
            StringAssert.Contains(PaperMenu.Words.Name("unit.u08") + " x1", menu.Part("Box").Text2);
            Assert.IsFalse(menu.Has("Buy"));
        }

        /// <summary>Many phones see the same end. Each has its own moment for the question, within half a minute.</summary>
        [Test]
        public void NotAllPhonesAskAtTheSameMoment()
        {
            using var menu = Open(out var shops);
            var ends = shops.Shops.Single(s => s.Shop.Id == "sh_market").Shop.ClosesAtMs;
            var moments = Enumerable.Range(0, 20).Select(_ =>
            {
                var phone = new OpenShops();
                Assert.IsTrue(phone.LoadAsync(menu.Desk).IsCompleted);
                shops.Line("market_daily").NewStockAtMs = 0;
                phone.LoadAsync(menu.Desk).GetAwaiter().GetResult();
                return Enumerable.Range(0, OpenShops.Spread / 100 + 1).First(i => phone.Due(DateTimeOffset.FromUnixTimeMilliseconds(ends + 100 * i)));
            }).ToArray();
            Assert.That(moments.Distinct().Count(), Is.GreaterThan(10));
            Assert.That(moments.Max() - moments.Min(), Is.GreaterThan(50), "over many seconds");
        }

        /// <summary>A unit that would come as something else is said before it is paid.</summary>
        [Test]
        public void WhatComesInsteadIsSaidFirst()
        {
            using var menu = Open(out _, s => s.Change("tokens_unit", l =>
            {
                l.Price[0].Count = 1;
                l.Becomes = new[] { new BecomesInfo { Unit = "u08", Gives = new ItemCount { Item = "dupe_token", Count = 30 } } };
            }));
            menu.Tap("After/sh_tokens");
            menu.Pass(400);
            menu.Tap("Offer/sh_tokens/tokens_unit");
            menu.Pass(300);
            StringAssert.Contains("Echo Token x30 will come instead", menu.Part("Notes").Text);
        }

        /// <summary>The page stands while a shop closes: the offer goes, also out of the question, and the server is asked once.</summary>
        [Test]
        public void AnEndIsSeenWhileThePageStands()
        {
            using var menu = Open(out var shops, s => s.Shops[1].Shop.ClosesAtMs = s.Shops[1].Shop.ClosesAtMs - 2 * 86_400_000 - 600_000 + 90_000);
            Assert.AreEqual("Ends in 1 min", menu.Part(Pack).Text2);
            menu.Tap(Pack);
            menu.Pass(300);
            menu.Server.Arrived.Clear();
            menu.Pass(90_000);
            StringAssert.Contains(PaperMenu.Words.Text("refused.shops_closed"), menu.Part("Notes").Text);
            Assert.AreEqual("off", menu.Part("Buy").Tint);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsFalse(menu.Has("Group/sh_market"));
            Assert.IsTrue(menu.Has("Group/sh_tokens"));
            // The server still has the old end: asked once and not for ever.
            menu.Pass(OpenShops.Spread + 60_000);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "GetShops"));
            Assert.IsNotNull(shops);
        }

        [Test]
        public void NewStockComesByItself()
        {
            using var menu = Open(out var shops, s =>
            {
                s.Change("tokens_break", l => (l.Stock, l.Left, l.StockEvery) = (3, 0, StockEvery.Day));
                s.Line("tokens_break").NewStockAtMs = s.Line("market_daily").NewStockAtMs - 20_000_000 + 60_000;
            });
            Assert.AreEqual("Sold out", menu.Part(Stone).Flag);
            menu.Tap(Stone);
            menu.Pass(300);
            StringAssert.Contains("New stock in 1 min", menu.Part("Notes").Text);
            shops.Change("tokens_break", l => (l.Left, l.NewStockAtMs) = (3, l.NewStockAtMs + 86_400_000));
            menu.Pass(60_000 + OpenShops.Spread);
            StringAssert.Contains("3 of 3 left today", menu.Part("Notes").Text);
            Assert.IsNull(menu.Part("Buy").Tint);
            Assert.IsNull(menu.Part(Stone).Flag);
        }

        [Test]
        public void MoreRoom()
        {
            using var menu = Open(out _);
            Assert.IsFalse(menu.Has("Group/sh_supplies"), "it is behind its button");
            Assert.IsTrue(menu.Tap("MoreRoom"));
            menu.Pass(300);
            Assert.AreEqual("Room for units x5", menu.Part("Room/places_unit").Text);
            Assert.AreEqual("Now 1,000", menu.Part("Room/places_unit/Now").Text);
            menu.Tap("Room/places_unit");
            menu.Pass(300);
            menu.Tap("Buy");
            menu.Pass(1000);
            Assert.AreEqual("Now 1,005", menu.Part("Room/places_unit/Now").Text);
            Assert.AreEqual(1005, menu.Desk.Player.Box.UnitPlaces);
            Assert.AreEqual("410", menu.Part("Paid/Count").Text);
        }

        [Test]
        public void WithoutAnAnswerItWaitsAndWithoutShopsItSaysSo()
        {
            using var menu = new PaperMenu(ShopPlaces.Shop());
            var shops = menu.Player.WithShops();
            menu.Start();
            menu.Hold = true;
            menu.Tap("Tabs/Shop");
            menu.Pass(1000);
            Assert.AreEqual(State.Loading, menu.Part("Coming 0").State);
            Assert.IsFalse(menu.Has("MoreRoom"));
            shops.Shops.Clear();
            menu.Hold = false;
            menu.Pass(500);
            Assert.IsTrue(menu.Has("Coming 0") == false);
            menu.Desk.Refresh();
            menu.Pass(500);
            Assert.IsTrue(menu.Has("None"));

            // Refused: said once, and nobody asks again by himself.
            menu.Server.Arrived.Clear();
            menu.Server.Accidents.Enqueue(FakeServer.Accident.BadRequest);
            menu.Tap("Tabs/Home");
            menu.Pass(500);
            menu.Tap("Tabs/Shop");
            menu.Pass(60_000);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "GetShops"));
            Assert.AreEqual(1, menu.Faults.Count);
            menu.Faults.Clear();
        }

        /// <summary>Nothing of it lies on something else that takes a finger.</summary>
        [Test]
        public void NoTwoPlacesForAFingerShareOne()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, ShopPlaces.Shop());
                menu.Player.WithShops();
                menu.Start();
                menu.Tap("Tabs/Shop");
                menu.Pass(1000);
                Touch.Apart(menu, name + " shop");
                menu.Tap(Pack);
                menu.Pass(300);
                Touch.Apart(menu, name + " buy");
                menu.Tap("Close");
                menu.Pass(300);
                menu.Tap("MoreRoom");
                menu.Pass(300);
                Touch.Apart(menu, name + " room");
            }
        }

        /// <summary>Whoever is led to one shop sees it first. The others follow in their order.</summary>
        [Test]
        public void TheShopOneIsLedToStandsFirst()
        {
            using var menu = new PaperMenu(ShopPlaces.Shop());
            menu.Player.WithShops();
            menu.Start();
            menu.Desk.Go("Shop", "sh_tokens");
            menu.Pass(1000);
            Assert.Less(menu.Place("Group/sh_tokens").Y, menu.Place("Group/sh_market").Y);
            menu.Tap("Tabs/Shop");
            menu.Desk.Go("Home");
            menu.Pass(800);
            menu.Tap("Tabs/Shop");
            menu.Pass(800);
            Assert.Less(menu.Place("Group/sh_market").Y, menu.Place("Group/sh_tokens").Y);
        }

        [Test]
        public void EveryWordIsThere()
        {
            foreach (var field in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                var id = (string)field.GetValue(null)!;
                if (!id.EndsWith(".", StringComparison.Ordinal)) Assert.IsTrue(PaperMenu.Words.HasText(id), id);
            }
            foreach (var every in Enum.GetNames(typeof(StockEvery))) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Stock + every.ToLowerInvariant()), every);
            foreach (var code in typeof(ShopsErrorCodes).GetFields(BindingFlags.Public | BindingFlags.Static)) Assert.IsTrue(PaperMenu.Words.HasText("refused." + code.GetValue(null)), code.Name);
        }
    }

    /// <summary>For every screen of these three folders.</summary>
    public static class Touch
    {
        /// <summary>No two places for a finger in front share one, and what stands in one column of a list is no exception.</summary>
        public static void Apart(PaperMenu menu, string where)
        {
            var pieces = menu.Pieces.ToList();
            var from = pieces.FindLastIndex(p => p.Counts == "scrim") + 1;
            var hits = pieces.Skip(from).Where(p => p.Hit != null).Select(p => (p.Id, Box: p.Window is { } w ? p.Hit!.Value.Within(w) ?? new Box(0, 0, 0, 0) : p.Hit!.Value)).Where(h => h.Box.Width > 0).ToArray();
            for (var i = 0; i < hits.Length; i++)
                for (var j = i + 1; j < hits.Length; j++)
                    if (hits[i].Box.Within(hits[j].Box) is { Width: > 1, Height: > 1 }) Assert.Fail(where + ": " + hits[i].Id + " and " + hits[j].Id + " share a place: " + hits[i].Box + " and " + hits[j].Box);
        }
    }
}
