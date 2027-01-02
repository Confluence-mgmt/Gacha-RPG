using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.ShopScreens;
using Game.ShopScreens.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Town.Tests
{
    public sealed class TownTests
    {
        private static PaperMenu Open(out ForgeCalls forge, out ShopCalls shops, params MenuPlace[] more)
        {
            var menu = new PaperMenu(TownPlaces.All().Concat(more).ToArray());
            forge = menu.Player.WithForge();
            shops = menu.Player.WithShops();
            menu.Start();
            Assert.IsTrue(menu.Desk.Go("Town"));
            menu.Pass(1000);
            return menu;
        }

        private static void Tap(PaperMenu menu, params string[] ids)
        {
            foreach (var id in ids)
            {
                Assert.IsTrue(menu.Tap(id), id);
                menu.Pass(1000);
            }
        }

        private static string[] Rows(PaperMenu menu, string prefix) => menu.Ids.Where(i => i.StartsWith(prefix, StringComparison.Ordinal) && char.IsDigit(i[^1])).ToArray();

        /// <summary>Each house leads to its own thing: crafting, what is always taken in exchange, and what ends.</summary>
        [Test]
        public void Houses()
        {
            using var menu = Open(out var forge, out _);
            Assert.IsFalse(menu.Has("Title"));
            Assert.IsFalse(menu.Has("Back"));
            Assert.IsFalse(menu.Has("House/Arena"), "nobody brings it");
            Assert.IsFalse(menu.Has("Name/Guild"));

            // Crafting: the list, one of it, and the tap that makes it.
            Tap(menu, "House/Forge");
            Assert.AreEqual("Forge", menu.Part("Title").Text);
            Assert.AreEqual("3 stars", menu.Part("Recipe/0").Text2);
            Assert.AreEqual("You can make 2", menu.Part("Recipe/0").Text3);
            Assert.AreEqual("After chapter 6 of the story", menu.Part("Recipe/1").Text3);
            Tap(menu, "Recipe/0", "MorePieces");
            Assert.AreEqual("Gold: 10,000, you have " + Written.Number(menu.Desk.Player.Count("gold")), menu.Part("Need/1/Words").Text);
            var (gold, items) = (menu.Desk.Player.Count("gold"), menu.Desk.Player.Box.Items.Length);
            Tap(menu, "Craft");
            Assert.AreEqual(gold - 10_000, menu.Desk.Player.Count("gold"));
            Assert.AreEqual(5, menu.Player.Wallet["enhance_small"]);
            Assert.AreEqual("Something is missing", menu.Part("Recipe/0").Text3, "the list is as it is now");
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "Craft"));

            // What is always there, at the alchemist.
            Tap(menu, "Back", "House/Alchemist");
            Assert.AreEqual(2, Rows(menu, "Line/").Length, string.Join(" ", menu.Ids));
            // What he has stands over the list, and each row says what it costs: two words, and the picture with both. Red is what he cannot pay (T-281).
            Assert.AreEqual(("You have", "Costs", "2"), (menu.Part("Held").Text, menu.Part("Costs/0").Text, menu.Part("Costs/First/Number/0").Text));
            StringAssert.StartsWith(Written.Number(menu.Desk.Player.Count("dupe_token")) + " ", menu.Part("Held/0").Text);
            Assert.AreEqual(menu.Part("Held/0/Sign").Art, menu.Part("Costs/First/0").Art);
            Assert.AreEqual(("body", "low", "900"), (menu.Part("Costs/First/Number/0").Role, menu.Part("Costs/First/Number/1").Role, menu.Part("Costs/First/Number/1").Text));
            Assert.IsFalse(menu.Has("Shops/sh_supplies"), "what costs crystals is in the shop");
            Tap(menu, "Line/0");
            Assert.IsTrue(menu.Has("Buy"));
            Assert.AreEqual(0, menu.Server.Calls.Count(c => c == "Buy"));
            Tap(menu, "Buy");
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "Buy"));

            // In the next part of the town, what ends.
            Tap(menu, "Back");
            var forgeAt = menu.Place("House/Forge").X;
            Assert.IsTrue(menu.Tap("After"));
            menu.Pass(60);
            Assert.That(menu.Place("House/Forge").X, Is.LessThan(forgeAt), "it goes out at the left");
            Assert.That(menu.Place("House/Shrine").X, Is.GreaterThan(250), "its place is 140, and the next one comes from the right");
            menu.Pass(1000);
            Assert.IsFalse(menu.Has("House/Forge"));
            Assert.IsFalse(menu.Has("After"));
            menu.Built();
            menu.Pass(1000);
            Assert.AreEqual(0, menu.Built(), "nothing moves, so nothing is built");
            Tap(menu, "House/Shrine");
            Assert.AreEqual(3, Rows(menu, "Line/").Length);
            Assert.AreEqual("Ends in 2 d", menu.Part("Ends").Text);
            Tap(menu, "Back");
            Assert.IsTrue(menu.Has("House/Shrine"), "back in the part where one was");
            menu.Swipe("House/Shrine", -1);
            menu.Pass(1000);
            Assert.AreEqual(forgeAt, menu.Place("House/Forge").X, .01f);
        }

        /// <summary>The houses of others lead where those places do.</summary>
        [Test]
        public void HousesOfOthers()
        {
            using var menu = Open(out _, out _, new MenuPlace("Guild", () => new ForgePage()), new MenuPlace("Arena", () => new ForgePage()) { Needs = Unlock.Arena });
            menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.Arena).Open = false;
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.AreEqual("Guild house", menu.Part("Name/Guild").Text);
            Assert.AreEqual("off", menu.Part("House/Arena").Tint);
            Tap(menu, "House/Guild");
            Assert.IsTrue(menu.Has("Back"));
        }

        /// <summary>Every answer of the server is said, and nothing is made that was not seen.</summary>
        [Test]
        public void CraftingThatCannotBe()
        {
            using var menu = Open(out var forge, out _);
            Tap(menu, "House/Forge", "Recipe/1", "Craft");
            Assert.AreEqual(PaperMenu.Words.Text("refused.equipment_chapter_not_won"), menu.Part("Box").Text2);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "Craft");
            Tap(menu, "Close", "Close", "Recipe/0");
            forge.Changed();
            forge.Recipes[0].Price[0].Count = 20;
            Tap(menu, "Craft");
            Assert.AreEqual(PaperMenu.Words.Text("refused.equipment_changed"), menu.Part("Box").Text2);
            Assert.AreEqual(25, menu.Player.Wallet["enhance_small"]);
            Tap(menu, "Close");
            StringAssert.Contains(": 20,", menu.Part("Need/0/Words").Text);
            Tap(menu, "Craft");
            Assert.AreEqual(5, menu.Player.Wallet["enhance_small"]);
        }

        [Test]
        public void ALostAnswerNeverMakesTwo()
        {
            using var menu = Open(out _, out _);
            Tap(menu, "House/Forge", "Recipe/0");
            menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            menu.Tap("Craft");
            menu.Tap("Craft");
            menu.Pass(60_000);
            if (menu.Has("Retry")) Tap(menu, "Retry");
            Assert.AreEqual(15, menu.Player.Wallet["enhance_small"]);
        }

        /// <summary>Made, no answer, and the clock of the phone moved before Retry: see the same test of the shop.</summary>
        [TestCase(25)]
        [TestCase(-2)]
        public void WhenNobodyKnowsWhetherItWasMadeTheBoxIsGone(int hours)
        {
            using var menu = Open(out _, out _);
            Tap(menu, "House/Forge", "Recipe/0");
            for (var i = 0; i < 4; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.LostAnswer);
            Tap(menu, "Craft");
            Assert.AreEqual(15, menu.Player.Wallet["enhance_small"]);
            menu.Server.TimeMs += hours * 3_600_000L;
            Tap(menu, "Yes");
            Assert.AreEqual(PaperMenu.Words.Text(Menu.TextIds.LostBody), menu.Part("Box").Text2);
            Assert.IsFalse(menu.Has("Craft"));
            for (var i = 0; i < 5; i++)
            {
                foreach (var id in new[] { "Yes", "Craft", "Close" }) menu.Tap(id);
                menu.Pass(500);
            }
            Assert.AreEqual(15, menu.Player.Wallet["enhance_small"], "nothing is paid a second time");
            Assert.AreEqual("You can make 1", menu.Part("Recipe/0").Text3);
        }

        /// <summary>While the numbers of another count are still on their way, the old ones cannot be tapped through.</summary>
        [Test]
        public void OnlyWhatStandsThereIsMade()
        {
            using var menu = Open(out _, out _);
            Tap(menu, "House/Forge", "Recipe/0");
            menu.Hold = true;
            menu.Tap("MorePieces");
            menu.Pass(50);
            Assert.AreEqual(State.Loading, menu.Part("Craft").State);
            Assert.AreEqual("2", menu.Part("Count").Text);
            menu.Tap("Craft");
            menu.Pass(50);
            Assert.IsTrue(menu.Has("Close"));
            menu.Hold = false;
            menu.Pass(1000);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "Craft");
        }

        /// <summary>The app asks again by itself while the player reads. Another price is laid over the box; the same one is no news.</summary>
        [Test]
        public void AnotherPriceUnderTheBoxIsSaid()
        {
            using var menu = Open(out var forge, out _);
            Tap(menu, "House/Forge", "Recipe/0");
            menu.Desk.Refresh();
            menu.Pass(300);
            Assert.IsTrue(menu.Has("Craft"));
            Assert.AreNotEqual(PaperMenu.Words.Text("refused.equipment_changed"), menu.Part("Box").Text2);
            Tap(menu, "MorePieces");
            Assert.AreNotEqual(PaperMenu.Words.Text("refused.equipment_changed"), menu.Part("Box").Text2, "two cost more than one, the player chose that");
            Tap(menu, "Fewer");
            forge.Changed();
            forge.Recipes[0].Price[0].Count = 20;
            menu.Desk.Refresh();
            menu.Pass(PaperMenu.Picture);
            Assert.IsFalse(menu.Tap("Craft"), "it lies over the box in the same picture");
            Assert.AreEqual(PaperMenu.Words.Text("refused.equipment_changed"), menu.Part("Box").Text2);
            menu.Pass(500);
            Assert.AreEqual(25, menu.Player.Wallet["enhance_small"]);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "Craft");
            Tap(menu, "Close");
            StringAssert.Contains(": 20,", menu.Part("Need/0/Words").Text);
            Tap(menu, "Craft");
            Assert.AreEqual(5, menu.Player.Wallet["enhance_small"]);
        }

        /// <summary>T-101: the box is closed before the answer with the other price comes. There is nothing left to warn of.</summary>
        [Test]
        public void AnotherPriceForAClosedBoxIsNotSaid()
        {
            using var menu = Open(out var forge, out _);
            Tap(menu, "House/Forge", "Recipe/0");
            forge.Changed();
            forge.Recipes[0].Price[0].Count = 20;
            menu.Hold = true;
            menu.Desk.Refresh();
            menu.Pass(100);
            Assert.IsTrue(menu.Tap("Close"));
            menu.Hold = false;
            menu.Pass(500);
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>Two questions are on their way, and the answer to the first one comes last.</summary>
        [Test]
        public void AnOlderAnswerDoesNotWin()
        {
            using var menu = Open(out _, out _);
            Tap(menu, "House/Forge", "Recipe/0");
            var before = menu.Server.Slow;
            var answers = new List<TaskCompletionSource<bool>>();
            menu.Server.Slow = () =>
            {
                answers.Add(new TaskCompletionSource<bool>());
                return answers[^1].Task;
            };
            menu.Tap("MorePieces");
            menu.Pass(50);
            menu.Tap("Fewer");
            menu.Pass(50);
            Assert.AreEqual(2, answers.Count);
            answers[1].SetResult(true);
            menu.Pass(50);
            answers[0].SetResult(true);
            menu.Pass(50);
            menu.Server.Slow = before;
            Assert.AreEqual("1", menu.Part("Count").Text);
            StringAssert.Contains(": 10,", menu.Part("Need/0/Words").Text);
            Tap(menu, "Craft");
            Assert.AreEqual(15, menu.Player.Wallet["enhance_small"], "one is made, as it stands there");
        }

        [Test]
        public void ItStaysUntilItIsMade()
        {
            using var menu = Open(out _, out _);
            Tap(menu, "House/Forge", "Recipe/0");
            menu.Hold = true;
            menu.Tap("Craft");
            menu.Pass(500);
            menu.Tap("Close");
            menu.Pass(500);
            Assert.IsTrue(menu.Has("Craft"), "it is being made");
            menu.Hold = false;
            menu.Pass(1000);
            Assert.IsFalse(menu.Has("Craft"));
        }

        /// <summary>Also things that are no room for the box: whatever asks for crystals is in the shop alone.</summary>
        [Test]
        public void WhatCostsCrystalsIsNoExchange()
        {
            using var menu = Open(out _, out var shops);
            shops.Change("places_unit", l => l.Gives = FakePlayer.Goods(("gold", 5000)));
            Tap(menu, "House/Alchemist");
            Assert.IsFalse(menu.Has("Shops/sh_supplies"));
            Assert.AreEqual(2, Rows(menu, "Line/").Length);
        }

        [Test]
        public void ItSaysWhatWaitsInTheMail()
        {
            using var menu = Open(out var forge, out _);
            forge.ToMail = 5;
            Tap(menu, "House/Forge", "Recipe/0");
            StringAssert.Contains("wait in the mail", menu.Part("Note").Text);
        }

        /// <summary>The exchange ends while the page stands: it is not there any more, and it is asked for once.</summary>
        [Test]
        public void AnEndIsSeenWhileThePageStands()
        {
            using var menu = Open(out _, out var shops);
            shops.Shops.Single(s => s.Shop.Id == "sh_market").Shop.ClosesAtMs = menu.Desk.Now.ToUnixTimeMilliseconds() + 60_000;
            Tap(menu, "After", "House/Shrine");
            Assert.IsTrue(menu.Has("Line/0"));
            menu.Server.Arrived.Clear();
            menu.Pass(60_000);
            Assert.AreEqual("Nothing is offered here right now.", menu.Part("None").Text2);
            menu.Pass(OpenShops.Spread + 1000);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "GetShops"));
        }

        [Test]
        public void NoTwoPlacesForAFingerShareOne()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                var others = new[] { new MenuPlace("Guild", () => new ForgePage()), new MenuPlace("Arena", () => new ForgePage()) };
                using var menu = new PaperMenu(glass, TownPlaces.All().Concat(others).ToArray());
                menu.Player.WithForge();
                menu.Player.WithShops();
                menu.Start();
                menu.Desk.Go("Town");
                menu.Pass(1000);
                Touch.Apart(menu, name + " town");
                Tap(menu, "After");
                Touch.Apart(menu, name + " shrine");
                foreach (var place in new[] { TownPlaces.Forge, TownPlaces.Alchemist, TownPlaces.Shrine })
                {
                    menu.Desk.Go(place);
                    menu.Pass(1000);
                    Touch.Apart(menu, name + " " + place);
                }
                menu.Desk.Go(TownPlaces.Forge);
                menu.Pass(1000);
                Tap(menu, "Recipe/0");
                Touch.Apart(menu, name + " craft");
            }
        }

        /// <summary>T-249: an "!" on the plate of a house in which something can be made or taken. It goes with the visit, and comes again only for something else.</summary>
        [Test]
        public void ASignWhenSomethingWaits()
        {
            using var menu = Open(out var forge, out var shops);
            string? Sign(string house) => menu.Part("Name/" + house).Mark;
            Assert.AreEqual(("!", "!"), (Sign("Forge"), Sign("Alchemist")), "a spear can be made, a Bond Stone can be taken");
            Assert.IsNull(menu.Part("House/Forge").Mark, "one sign for a house, not two");
            Tap(menu, "House/Forge", "Back");
            Assert.AreEqual(((string?)null, "!"), (Sign("Forge"), Sign("Alchemist")), "he has seen it");
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.IsNull(Sign("Forge"), "the same is no news");

            (forge.Recipes[1].Open, menu.Player.Wallet["enhance_small"]) = (true, 200);
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.AreEqual("!", Sign("Forge"), "another thing can be made now");
            Tap(menu, "House/Forge", "Back", "House/Alchemist", "Back");
            Assert.AreEqual(((string?)null, (string?)null), (Sign("Forge"), Sign("Alchemist")));

            // What was gone for a while is news again.
            shops.Change("tokens_break", l => l.Price[0].Count = 1_000);
            menu.Desk.Refresh();
            menu.Pass(1000);
            shops.Change("tokens_break", l => l.Price[0].Count = 1);
            menu.Desk.Refresh();
            menu.Pass(1000);
            Assert.AreEqual("!", Sign("Alchemist"));
        }

        /// <summary>Nothing to make and nothing to take: no sign. What costs crystals never calls.</summary>
        [Test]
        public void NoSignWhenNothingWaits()
        {
            using var menu = new PaperMenu(TownPlaces.All().ToArray());
            menu.Player.WithForge();
            var shops = menu.Player.WithShops();
            menu.Player.Wallet["enhance_small"] = 1;
            shops.Change("tokens_break", l => l.Price[0].Count = 1_000);
            menu.Start();
            menu.Desk.Go("Town");
            menu.Pass(1000);
            Assert.AreEqual(((string?)null, (string?)null), (menu.Part("Name/Forge").Mark, menu.Part("Name/Alchemist").Mark));
        }

        /// <summary>The sign is a favor: when the server does not say what waits, there is none, and no message stands in the way.</summary>
        [Test]
        public void WithoutAnAnswerThereIsNoSignAndNoMessage()
        {
            using var menu = new PaperMenu(TownPlaces.All().ToArray());
            menu.Player.WithForge();
            menu.Player.WithShops();
            menu.Start();
            for (var i = 0; i < 40; i++) menu.Server.Accidents.Enqueue(FakeServer.Accident.BadRequest);
            menu.Desk.Go("Town");
            menu.Pass(1000);
            menu.Server.Accidents.Clear();
            Assert.IsNull(menu.Desk.PopUp);
            Assert.IsNull(menu.Part("Name/Forge").Mark);
            Tap(menu, "House/Forge");
            Assert.AreEqual("Forge", menu.Part("Title").Text);
        }

        /// <summary>A house that is not open asks nothing and calls nobody.</summary>
        [Test]
        public void AClosedHouseHasNoSign()
        {
            using var menu = new PaperMenu(TownPlaces.All().ToArray());
            menu.Player.WithForge();
            menu.Player.WithShops();
            menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.Shop).Open = false;
            menu.Start();
            menu.Desk.Go("Town");
            menu.Pass(1000);
            Assert.AreEqual(("off", (string?)null), (menu.Part("House/Alchemist").Tint, menu.Part("Name/Alchemist").Mark));
            CollectionAssert.DoesNotContain(menu.Server.Calls, "GetShops");
        }

        /// <summary>The name belongs to the house: a finger on it goes in as well.</summary>
        [Test]
        public void TheNameIsPartOfTheButton()
        {
            foreach (var (name, glass) in PaperMenu.WithoutHigh)
            {
                using var menu = new PaperMenu(glass, TownPlaces.All().ToArray());
                menu.Player.WithForge();
                menu.Player.WithShops();
                menu.Start();
                menu.Desk.Go("Town");
                menu.Pass(1000);
                foreach (var house in new[] { "Forge", "Alchemist" })
                {
                    var (plate, hit) = (menu.Place("Name/" + house), menu.Pieces.First(p => p.Id == "House/" + house).Hit!.Value);
                    Assert.IsTrue(hit.X <= plate.X && hit.Right >= plate.Right && hit.Y <= plate.Y && hit.Bottom >= plate.Bottom - 1, name + " " + house + " " + hit + " " + plate);
                }
            }
        }

        [Test]
        public void EveryWordIsThere()
        {
            foreach (var field in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static)) Assert.IsTrue(PaperMenu.Words.HasText((string)field.GetValue(null)!), field.Name);
        }
    }
}
