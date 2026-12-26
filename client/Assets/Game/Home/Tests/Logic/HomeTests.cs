using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Home.Tests
{
    public sealed class HomeTests
    {
        [Test]
        public void Figure()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            var middle = 540f;
            Assert.AreEqual("figure", menu.Part("Figure").Art, "the first one of the first team");
            Assert.AreEqual(middle, menu.Place("Figure").MiddleX, 1);
            Assert.AreEqual(0, menu.Ids.ToList().IndexOf("Figure") - menu.Ids.ToList().IndexOf("Figure/Before") - 1, "nothing between the two");
            Assert.That(menu.Ids.ToList().IndexOf("Gifts"), Is.GreaterThan(menu.Ids.ToList().IndexOf("Figure")), "it stands behind the buttons");

            // By itself after a while: one goes, one comes, and nothing else moves.
            menu.Pass(HomePage.FigureStays - 1000 - 100);
            Assert.AreEqual("figure", menu.Part("Figure").Art);
            menu.Pass(200);
            Assert.AreEqual("fighter", menu.Part("Figure").Art);
            Assert.AreEqual("figure", menu.Part("Figure/Before").Art);
            Assert.That(menu.Place("Figure").MiddleX, Is.GreaterThan(middle));
            Assert.That(menu.Place("Figure/Before").MiddleX, Is.LessThan(middle));
            Assert.AreEqual(1, menu.Pose("Gifts").Alpha);
            menu.Pass(300);
            Assert.AreEqual(middle, menu.Place("Figure").MiddleX, 1);
            Assert.IsFalse(menu.Place("Figure/Before").Right > 0 && menu.Place("Figure/Before").X < 1080, "the other one is gone");

            // By a finger, both ways, and round the end. A place in the team that is empty is no figure.
            menu.Swipe("Figure", -1);
            menu.Pass(400);
            Assert.AreEqual("figure", menu.Part("Figure").Art);
            menu.Swipe("Figure", -1);
            menu.Pass(400);
            Assert.AreEqual("fighter3", menu.Part("Figure").Art, "the last of the three, u04");
            menu.Swipe("Figure", 1);
            menu.Pass(400);
            Assert.AreEqual("figure", menu.Part("Figure").Art);
        }

        [Test]
        public void ATapShowsTheValuesOfTheServer()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            Assert.IsFalse(menu.Has("Band"));
            Assert.IsTrue(menu.Tap("Figure"));
            menu.Pass(20);
            Assert.AreEqual("Kaeda Voss", menu.Part("Band/Name").Text);
            Assert.AreEqual("fire", menu.Part("Band/Element").Icon);
            Assert.AreEqual(7, menu.Part("Band/Stars").Count);
            Assert.AreEqual("Luck 20", menu.Part("Band/Luck").Text);
            Assert.AreEqual(1, menu.Pose("Missions").Alpha, "the rest of Home does not flicker");
            menu.Pass(300);
            Assert.AreEqual("Level 88 of 120", menu.Part("Band/Level").Text);
            Assert.AreEqual("6,200", menu.Part(TextIds.Hp + "/Value").Text);
            Assert.AreEqual("4,100", menu.Part(TextIds.Atk + "/Value").Text);
            Assert.AreEqual("2,300", menu.Part(TextIds.Def + "/Value").Text);
            menu.Pass(1900);
            Assert.IsTrue(menu.Has("Band"));
            Assert.AreEqual("figure", menu.Part("Figure").Art, "nobody goes while one reads about him");
            menu.Pass(600);
            Assert.IsFalse(menu.Has("Band"));

            // Without an answer only what the phone knows.
            menu.Swipe("Figure", 1);
            menu.Pass(400);
            menu.Server.Offline = true;
            menu.Tap("Figure");
            menu.Pass(500);
            Assert.AreEqual("Maren Sol", menu.Part("Band/Name").Text);
            Assert.IsNull(menu.Part(TextIds.Hp + "/Value").Text);
            Assert.IsNull(menu.Desk.PopUp);
            menu.Server.Offline = false;
        }

        [Test]
        public void OneUnitStandsStill()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Player.Teams.Clear();
            menu.Start();
            menu.Pass(12_000);
            Assert.AreEqual("figure", menu.Part("Figure").Art);
            Assert.IsFalse(menu.Has("Figure/Before"));
        }

        /// <summary>Nobody brought it: no button. Somebody did: it is there, in its place, and leads there. Home knows no other feature.</summary>
        [Test]
        public void AButtonForWhatThereIs()
        {
            using (var menu = new PaperMenu(HomePlaces.All()))
            {
                menu.Start();
                CollectionAssert.AreEquivalent(new[] { "Gifts", "Items", "Missions" }, HomePage.Places.Where(menu.Has));
            }
            var went = new List<string>();
            var others = HomePage.Places.Except(HomePlaces.All().Select(p => p.Id)).Select(id => new MenuPlace(id, _ => went.Add(id))).ToArray();
            others.Single(p => p.Id == "Raid").Line = desk => "Open for " + desk.Left(desk.Now.ToUnixTimeMilliseconds() + 7_200_000);
            others.Single(p => p.Id == "Event").Name = _ => "Lamps";
            using (var menu = new PaperMenu(HomePlaces.All().Concat(others).ToArray()))
            {
                menu.Start();
                foreach (var place in others) Assert.IsTrue(menu.Tap(place.Id), place.Id);
                CollectionAssert.AreEqual(others.Select(p => p.Id), went);
                Assert.AreEqual("Open for 2 h", menu.Part("Raid").Text2);
                Assert.AreEqual("Lamps", menu.Part("Event").Text);
                Assert.AreEqual("3", menu.Part("Gifts").Mark);
                Assert.AreEqual("!", menu.Part("Missions").Mark);
                Assert.IsNull(menu.Part("Items").Mark);
            }
        }

        [Test]
        public void OffersComeAndGoByThemselves()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            var end = menu.Server.TimeMs + 3 * 86_400_000L;
            MenuPlaces.AddBanners("Shop", _ => new[] { new MenuBanner("Items", "The Reed Market") { UntilMs = end + 60_000 }, new MenuBanner("Missions", "Old") { UntilMs = menu.Server.TimeMs + 2000 }, new MenuBanner("Missions", "Lamps") });
            menu.Start();
            Assert.AreEqual("The Reed Market", menu.Part("Banner").Text);
            Assert.AreEqual("3 d", menu.Part("Banner").Text2);
            Assert.AreEqual((1, 3), (menu.Part("Banner/Dots").Count, menu.Part("Banner/Dots").Max));
            menu.Pass(HomePage.BannerStays);
            Assert.AreEqual("Lamps", menu.Part("Banner").Text, "the second one is over by now");
            Assert.AreEqual((2, 2), (menu.Part("Banner/Dots").Count, menu.Part("Banner/Dots").Max));
            menu.Swipe("Banner", 1);
            menu.Pass(20);
            Assert.AreEqual("The Reed Market", menu.Part("Banner").Text);
            menu.Tap("Banner");
            menu.Pass(500);
            Assert.AreEqual("Items", menu.Part("Title").Text);
        }

        [Test]
        public void GiftsAndMissions()
        {
            using var menu = new PaperMenu(HomePlaces.All().Append(new MenuPlace("Summon", () => new Elsewhere()) { Missions = new[] { "summoned" } }).ToArray());
            menu.Player.NoRoom.Add(7);
            menu.Start();

            // Read.
            menu.Tap("Gifts");
            menu.Pass(400);
            Assert.AreEqual("Gold x10,000", menu.Part("Gift/9").Text);
            Assert.AreEqual("A gift from us", menu.Part("Gift/9").Text2);
            Assert.AreEqual("Left over from an event", menu.Part("Gift/8").Text2);
            Assert.AreEqual("3 waiting", menu.Part("Count").Text);
            Assert.AreEqual("Page 1 of 1", menu.Part("Page").Text);
            Assert.IsFalse(menu.Has("Older"));

            // Claim one.
            Assert.IsTrue(menu.Tap("Claim/9"));
            Assert.IsFalse(menu.Tap("Tabs/Home"));
            menu.Pass(1700);
            Assert.IsFalse(menu.Has("Gift/9"));
            Assert.AreEqual("194,250", menu.Part("Top/Gold").Text);
            Assert.AreEqual("2 waiting", menu.Part("Count").Text);

            // Claim all: what finds no room stays and says why.
            menu.Tap("All");
            menu.Pass(1000);
            Assert.AreEqual("Your box is full. Make room and try again.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(500);
            Assert.IsFalse(menu.Has("Gift/8"));
            Assert.IsTrue(menu.Has("Gift/7"));
            Assert.AreEqual(40, menu.Player.Wallet["event_shell"]);
            menu.Player.NoRoom.Clear();
            menu.Tap("Claim/7");
            menu.Pass(500);
            Assert.AreEqual("Nothing waits for you right now.", menu.Part("None").Text);
            Assert.IsFalse(menu.Tap("All"), "nothing to claim");
            Assert.IsTrue(menu.Desk.Player.Units.Any(u => u.Unit == "u06"));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsNull(menu.Part("Gifts").Mark);

            // Missions: first what can be claimed, then the others with a way there.
            menu.Tap("Missions");
            menu.Pass(600);
            CollectionAssert.AreEqual(new[] { "Mission/stage_won_daily", "Mission/login_weekly", "Mission/summoned_daily", "Mission/story_first" }, menu.Ids.Where(i => i.StartsWith("Mission/", StringComparison.Ordinal)));
            Assert.AreEqual("Win 3 stages", menu.Part("Mission/stage_won_daily").Text);
            Assert.AreEqual("Gold x5,000", menu.Part("Mission/stage_won_daily").Text2);
            Assert.AreEqual("1/10", menu.Part("Done/story_first").Text);
            Assert.AreEqual("A task for you", menu.Part("Mission/story_first").Text, "one that nobody has words for");
            Assert.IsFalse(menu.Has("Go/story_first"), "nobody knows where");
            menu.Tap("Claim/stage_won_daily");
            menu.Pass(1700);
            Assert.AreEqual("199,250", menu.Part("Top/Gold").Text);
            Assert.IsFalse(menu.Has("Mission/stage_won_daily"));
            Assert.IsTrue(menu.Tap("Main"), "claim all");
            menu.Pass(600);
            Assert.IsFalse(menu.Has("Main"), "there is nothing left to claim");
            Assert.AreEqual(39, menu.Desk.Player.Count("xp_big"));
            menu.Tap("Turn");
            menu.Pass(400);
            CollectionAssert.AreEquivalent(new[] { "Mission/stage_won_daily", "Mission/login_weekly" }, menu.Ids.Where(i => i.StartsWith("Mission/", StringComparison.Ordinal)));
            Assert.IsFalse(menu.Ids.Any(i => i.StartsWith("Claim/", StringComparison.Ordinal)));
            menu.Tap("Turn");
            menu.Pass(400);
            menu.Tap("Go/summoned_daily");
            menu.Pass(600);
            Assert.AreEqual("Elsewhere", menu.Part("Title").Text);
            menu.Tap("Back");
            menu.Pass(600);
            Assert.AreEqual("Missions", menu.Part("Title").Text);
        }

        [Test]
        public void ItemsAreReadAndUsed()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Player.Wallet["event_shell"] = 9;
            menu.Start();
            menu.Tap("Items");
            menu.Pass(600);
            Assert.AreEqual("Fury Seed", menu.Part("Item/boost_atk").Text);
            Assert.AreEqual("Held: 12", menu.Part("Item/boost_atk").Text3);
            Assert.IsFalse(menu.Has("Item/gold"));
            var there = new HashSet<string>(menu.Ids);
            foreach (var tab in new[] { "waking", "smith", "special" })
            {
                menu.Tap("Kinds/" + tab);
                menu.Pass(400);
                Assert.AreEqual(State.Selected, menu.Part("Kinds/" + tab).State);
                there.UnionWith(menu.Ids);
            }
            foreach (var id in menu.Player.Wallet.Keys.Except(new[] { "gold", "crystals" })) Assert.IsTrue(there.Contains("Item/" + id), id + " is on no tab");

            menu.Tap("Kinds/growth");
            menu.Pass(400);
            menu.Tap("Use/refill");
            Assert.AreEqual("Pay 50 Crystals and get 119 energy?", ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.AreEqual(1460, menu.Player.Wallet["crystals"], "only after a yes");
            menu.Tap("Use/refill");
            menu.Pass(50);
            menu.Tap("Yes");
            menu.Pass(1500);
            Assert.AreEqual("1,410", menu.Part("Top/Crystals").Text);
            Assert.AreEqual("131/119", menu.Part("Top/Energy").Text2);
            StringAssert.EndsWith("2 left today.", menu.Part("Item/refill").Text2);

            // Another price than the one shown is refused, and the player sees the new one.
            menu.Player.Energy.Offer = "offer-2";
            menu.Player.Energy.RefillPrice = FakePlayer.Goods(("crystals", 80));
            menu.Tap("Use/refill");
            menu.Pass(50);
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual("The price has changed. You see the new one now.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            StringAssert.Contains("80 Crystals", menu.Part("Item/refill").Text2);
        }

        [Test]
        public void ManyGiftsComePageByPage()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            for (var i = 10; i < 45; i++) menu.Player.Mail.Add(menu.Player.Letter(i, "Admin.Gift", ("gold", i)));
            menu.Start();
            menu.Tap("Gifts");
            menu.Pass(300);
            Assert.AreEqual("Page 1 of 2", menu.Part("Page").Text);
            Assert.IsTrue(menu.Has("Gift/44") && menu.Has("Gift/25") && !menu.Has("Gift/24"));
            menu.Tap("Older");
            menu.Pass(300);
            Assert.AreEqual("Page 2 of 2", menu.Part("Page").Text);
            Assert.IsTrue(menu.Has("Gift/24"));
            Assert.IsFalse(menu.Has("Older"));
            menu.Tap("Newer");
            menu.Pass(300);
            menu.Tap("All");
            menu.Pass(1500);
            Assert.AreEqual("Page 1 of 1", menu.Part("Page").Text, "the next ones have come up");
            Assert.IsTrue(menu.Has("Gift/24"));
        }

        [Test]
        public void HomeHasItsWords()
        {
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!).ToArray();
            CollectionAssert.IsSubsetOf(ids.Where(i => !i.EndsWith(".", StringComparison.Ordinal)), PaperMenu.Words.TextIds);
            foreach (var place in HomePage.Places) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Button + place.ToLowerInvariant()), place);
            // And nothing in there that nobody says.
            foreach (var id in PaperMenu.Words.TextIds.Where(i => i.StartsWith("home.", StringComparison.Ordinal) && i != "home.player_rank" && i != "home.server_time"))
                Assert.IsTrue(ids.Contains(id) || ids.Any(i => i != TextIds.Items && id.StartsWith(i.TrimEnd('.') + ".", StringComparison.Ordinal)) || id.StartsWith("home.items.", StringComparison.Ordinal), id);
        }

        private sealed class Elsewhere : MenuPage
        {
            public override string? Title => "Elsewhere";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }
    }
}
