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
using Game.UiKit.Tests;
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
            Assert.AreEqual("figure_u01", menu.Part("Figure").Art, "the first one of the first team");
            Assert.AreEqual(middle, menu.Place("Figure").MiddleX, 1);
            Assert.AreEqual(0, menu.Ids.ToList().IndexOf("Figure") - menu.Ids.ToList().IndexOf("Figure/Before") - 1, "nothing between the two");
            Assert.That(menu.Ids.ToList().IndexOf("Gifts"), Is.GreaterThan(menu.Ids.ToList().IndexOf("Figure")), "it stands behind the buttons");

            // By itself after a while: one goes, one comes, and nothing else moves.
            menu.Pass(HomePage.FigureStays - 1000 - 100);
            Assert.AreEqual("figure_u01", menu.Part("Figure").Art);
            menu.Pass(200);
            Assert.AreEqual("figure_u02", menu.Part("Figure").Art);
            Assert.AreEqual("figure_u01", menu.Part("Figure/Before").Art);
            Assert.That(menu.Place("Figure").MiddleX, Is.GreaterThan(middle));
            Assert.That(menu.Place("Figure/Before").MiddleX, Is.LessThan(middle));
            Assert.AreEqual(1, menu.Pose("Gifts").Alpha);
            menu.Pass(HomePage.FigureTurns - 200);
            Assert.That(menu.Place("Figure").MiddleX, Is.GreaterThan(middle), "it takes its time (6.9 to 12.6 of the recording)");
            menu.Pass(200);
            Assert.AreEqual(middle, menu.Place("Figure").MiddleX, 1);
            Assert.IsFalse(menu.Place("Figure/Before").Right > 0 && menu.Place("Figure/Before").X < 1080, "the other one is gone");

            // By a finger, both ways, and round the end. A place in the team that is empty is no figure.
            menu.Swipe("Figure", -1);
            menu.Pass(HomePage.FigureTurns + 50);
            Assert.AreEqual("figure_u01", menu.Part("Figure").Art);
            menu.Swipe("Figure", -1);
            menu.Pass(HomePage.FigureTurns + 50);
            Assert.AreEqual("figure_u04", menu.Part("Figure").Art, "the last of the three, u04");
            menu.Swipe("Figure", 1);
            menu.Pass(HomePage.FigureTurns + 50);
            Assert.AreEqual("figure_u01", menu.Part("Figure").Art);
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
            Assert.AreEqual("figure_u01", menu.Part("Figure").Art, "nobody goes while one reads about him");
            menu.Pass(600);
            Assert.IsFalse(menu.Has("Band"));

            // Home comes up anew: the unit may have grown meanwhile.
            menu.Desk.Go("Items");
            menu.Pass(600);
            menu.Tap("Back");
            menu.Pass(600);
            menu.Server.Arrived.Clear();
            menu.Tap("Figure");
            menu.Pass(100);
            CollectionAssert.Contains(menu.Server.Calls, "GetGrowth");
            menu.Pass(3000);

            // Without an answer only what the phone knows.
            menu.Swipe("Figure", 1);
            menu.Pass(HomePage.FigureTurns + 50);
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
            Assert.AreEqual("figure_u01", menu.Part("Figure").Art);
            Assert.IsFalse(menu.Has("Figure/Before"));
        }

        /// <summary>The last units go while the band of one is still there.</summary>
        [Test]
        public void AnEmptyTeamIsNoFault()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            menu.Tap("Figure");
            menu.Pass(100);
            menu.Desk.Player.Lose(menu.Player.Units.Select(u => u.Id).ToArray());
            menu.Pass(100);
            Assert.IsFalse(menu.Has("Band") || menu.Has("Figure"));
            menu.Tap("Items");
            menu.Pass(500);
            Assert.AreEqual("Items", menu.Part("Title").Text);
        }

        /// <summary>Nobody brought it: no button. Somebody did: it is there, in its place, and leads there. Home knows no other feature.</summary>
        [Test]
        public void AButtonForWhatThereIs()
        {
            using (var menu = new PaperMenu(HomePlaces.All()))
            {
                menu.Start();
                CollectionAssert.AreEquivalent(new[] { "Gifts", "Items", "Starter", "Missions" }, HomePage.Places.Where(menu.Has));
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
            menu.Pass(HomePage.BannerStays + HomePage.BannerTurns);
            Assert.AreEqual("Lamps", menu.Part("Banner").Text, "the second one is over by now");
            Assert.AreEqual((2, 2), (menu.Part("Banner/Dots").Count, menu.Part("Banner/Dots").Max));
            menu.Swipe("Banner", 1);
            menu.Pass(HomePage.BannerTurns + 20);
            Assert.AreEqual("The Reed Market", menu.Part("Banner").Text);
            menu.Tap("Banner");
            menu.Pass(500);
            Assert.AreEqual("Items", menu.Part("Title").Text);
        }

        /// <summary>T-273: each kind of mission has its color, and says its name too: nobody has to tell colors apart.</summary>
        [Test]
        public void EachKindOfMissionHasItsColor()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Player.Missions.Add(FakePlayer.Mission("first_return", MissionRepeat.Once, 1, 2, ("gold", 500))); // the first steps have a page of their own
            menu.Start();
            menu.Desk.Go("Missions");
            menu.Pass(1000);
            var rows = new[] { "stage_won_daily", "login_weekly", "first_return" }.Select(id => menu.Part("Mission/" + id)).ToArray();
            CollectionAssert.AreEqual(new[] { "Daily", "Weekly", "Once" }, rows.Select(r => r.Flag));
            CollectionAssert.AllItemsAreUnique(rows.Select(r => r.Tint));
            CollectionAssert.AllItemsAreUnique(rows.Select(r => r.FlagTint));
            float Size(string id) { var p = menu.Pieces.Single(w => w.Id == id); return menu.Look.Role(p).Size; }
            Assert.Greater(Size("Mission/stage_won_daily/Line"), Size("Mission/stage_won_daily/Name"), "what it brings is larger than what to do");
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
            Assert.AreEqual("Gold x10,000", menu.Part("Name/9").Text);
            Assert.AreEqual("A gift from us", menu.Part("Reason/9").Text);
            Assert.AreEqual("Left over from an event", menu.Part("Reason/8").Text);
            Assert.AreEqual("3 waiting", menu.Part("Count").Text);
            Assert.AreEqual(("Page 1", "Pages: 1"), (menu.Part("Page").Text, menu.Part("Pages").Text));
            Assert.IsFalse(menu.Has("Older"));

            // Gold is for what one comes here for, and Close is beside it.
            Assert.AreEqual(("main-button", (string?)null), (menu.Part("All").Part, menu.Part("All").Tint));
            Assert.AreEqual("second-button", menu.Part("Close").Part);
            CollectionAssert.AreEqual(new[] { "All" }, UiKit.Tests.KitTests.Jewels(menu.Pieces));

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
            Assert.IsTrue(menu.Desk.Player.Units.Any(u => u.Unit == "u08"));
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsNull(menu.Part("Gifts").Mark);

            // Missions: first what can be claimed, then the others with a way there.
            menu.Tap("Missions");
            menu.Pass(600);
            CollectionAssert.AreEqual(new[] { "Mission/stage_won_daily", "Mission/login_weekly", "Mission/summoned_daily" }, menu.Ids.Where(i => i.StartsWith("Mission/", StringComparison.Ordinal)));
            Assert.AreEqual("Win stages: 3", menu.Part("Mission/stage_won_daily").Text);
            Assert.AreEqual("Gold x5,000", menu.Part("Mission/stage_won_daily").Text2);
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

        /// <summary>The box was asked when there was more, less or as much in the mail as now: the strip and the mark on Home say what is there, and not what was (T-279).</summary>
        [Test]
        public void GiftsAreCountedAsTheyAreNow([Values(0, 1, 3, 75)] int then, [Values(0, 1, 3, 20)] int now)
        {
            using var menu = new PaperMenu(HomePlaces.All());
            Fills(menu, then);
            menu.Start();
            Assert.AreEqual(then, menu.Desk.Player.Box.MailWaiting);
            Fills(menu, now);
            menu.Tap("Gifts");
            menu.Pass(400);
            Assert.AreEqual((now + " waiting", "Pages: 1"), (menu.Part("Count").Text, menu.Part("Pages").Text));
            menu.Tap("Close");
            menu.Pass(400);
            Assert.AreEqual(now == 0 ? null : now.ToString(), menu.Part("Gifts").Mark);
        }

        /// <summary>The server tells only that there are more. So no number is said that may be wrong: first how many there are at least, and on the last page all of them (review of cc6323ae).</summary>
        [Test]
        public void ManyGiftsAreCountedAsFarAsTheyAreKnown([Values(0, 73, 75, 77)] int then)
        {
            using var menu = new PaperMenu(HomePlaces.All());
            Fills(menu, then);
            menu.Start();
            Fills(menu, 75);
            menu.Tap("Gifts");
            foreach (var (count, pages) in new[] { ("20+ waiting", "Pages: 2+"), ("40+ waiting", "Pages: 3+"), ("60+ waiting", "Pages: 4+"), ("75 waiting", "Pages: 4") })
            {
                menu.Pass(400);
                Assert.AreEqual((count, pages), (menu.Part("Count").Text, menu.Part("Pages").Text));
                if (menu.Has("Older")) menu.Tap("Older");
            }
            Assert.AreEqual(75, menu.Desk.Player.Box.MailWaiting);
            menu.Tap("Claim/" + menu.Ids.First(i => i.StartsWith("Gift/", StringComparison.Ordinal)).Substring(5));
            menu.Pass(1700);
            Assert.AreEqual("74 waiting", menu.Part("Count").Text);
            menu.Tap("Newer");
            menu.Pass(400);
            Assert.AreEqual("60+ waiting", menu.Part("Count").Text);
        }

        /// <summary>All of a later page claimed: it goes back to the newest ones, and those of the pages before are not counted twice (review of 440).</summary>
        [Test]
        public void AfterALaterPageIsEmptyItCountsAnew()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            Fills(menu, 55);
            menu.Start();
            menu.Tap("Gifts");
            menu.Pass(400);
            menu.Tap("Older");
            menu.Pass(400);
            Assert.AreEqual("40+ waiting", menu.Part("Count").Text);
            menu.Tap("All");
            menu.Pass(2500);
            Assert.AreEqual(35, menu.Player.Mail.Count);
            Assert.AreEqual(("Page 1", "Pages: 2+", "20+ waiting"), (menu.Part("Page").Text, menu.Part("Pages").Text, menu.Part("Count").Text));
            menu.Tap("Older");
            menu.Pass(400);
            Assert.AreEqual(("Pages: 2", "35 waiting"), (menu.Part("Pages").Text, menu.Part("Count").Text));
        }

        /// <summary>While more pages follow, the mark on Home takes the larger of what the box said and what was surely seen. The last page knows it.</summary>
        [TestCase(90, 90)]
        [TestCase(30, 30)]
        [TestCase(0, 21)]
        public void TheMarkKeepsTheLargerNumberUntilAllIsSeen(int then, int first)
        {
            using var menu = new PaperMenu(HomePlaces.All());
            Fills(menu, then);
            menu.Start();
            Fills(menu, 45);
            menu.Tap("Gifts");
            menu.Pass(400);
            Assert.AreEqual(first, menu.Desk.Player.Box.MailWaiting);
            menu.Tap("Older");
            menu.Pass(400);
            Assert.AreEqual(Math.Max(first, 41), menu.Desk.Player.Box.MailWaiting);
            menu.Tap("Older");
            menu.Pass(400);
            Assert.AreEqual(45, menu.Desk.Player.Box.MailWaiting);
        }

        private static void Fills(PaperMenu menu, int count)
        {
            menu.Player.Mail.Clear();
            for (var i = 0; i < count; i++) menu.Player.Mail.Add(menu.Player.Letter(100 + i, "Admin.Gift", ("gold", 1)));
        }

        [Test]
        public void ItemsAreReadAndUsed()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Player.Wallet["event_shell"] = 9;
            menu.Start();
            menu.Tap("Items");
            menu.Pass(600);
            Assert.AreEqual("Fury Seed", menu.Part("Name/boost_atk").Text);
            Assert.AreEqual("Held: 12", menu.Part("Item/boost_atk").Text3);
            Assert.IsFalse(menu.Has("Item/gold"));
            Assert.AreEqual("Evolve", menu.Part("Kinds/waking").Text);
            Assert.AreEqual("second-button", menu.Part("Use/refill").Part, "blue like its neighbours: it costs crystals, so it does not call");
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
            StringAssert.EndsWith("2 left today.", menu.Part("About/refill").Text);

            // Another price than the one shown is refused, and the player sees the new one.
            menu.Player.Energy.Offer = "offer-2";
            menu.Player.Energy.RefillPrice = FakePlayer.Goods(("crystals", 80));
            menu.Tap("Use/refill");
            menu.Pass(50);
            menu.Tap("Yes");
            menu.Pass(500);
            Assert.AreEqual("The price has changed. You see the new one now.", ((MessagePopUp)menu.Desk.PopUp!).Says);
            StringAssert.Contains("80 Crystals", menu.Part("About/refill").Text);
        }

        /// <summary>A thing says what it is for, and its button leads there (T-271: nobody knew what Training Notes are for). One without a use says so and has no button.</summary>
        [Test]
        public void AThingLeadsToItsUse()
        {
            var places = new[] { "Units_enhance", "Units_break", "Units_evolve", "Equip_enhance", "Equip_break", "Shop" };
            var made = new List<string>();
            MenuPlace Place(string id) => new MenuPlace(id, () =>
            {
                made.Add(id);
                return new MissionsPage();
            })
            { Needs = id == "Equip_enhance" ? Unlock.EquipmentUpgrade : (Unlock?)null };
            using var menu = new PaperMenu(HomePlaces.All().Concat(places.Select(Place)).ToArray());
            var coins = PaperMenu.Config.Tables.GameEventTable.All.Where(e => e.Currency != null).ToDictionary(e => e.Currency!, e => e.Shop);
            var counted = PaperMenu.Config.Tables.MaterialTable.All.Select(m => m.Id).Concat(PaperMenu.Config.Tables.CurrencyTable.All.Select(c => c.Id)).Except(new[] { "gold", "crystals" }).ToArray();
            foreach (var id in counted) menu.Player.Wallet[id] = 3;
            menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.EquipmentUpgrade).Open = false;
            menu.Start();
            menu.Tap("Items");
            menu.Pass(600);
            var seen = 0;
            foreach (var tab in new[] { "growth", "waking", "smith", "special" })
            {
                menu.Tap("Kinds/" + tab);
                menu.Pass(400);
                foreach (var id in menu.Ids.Where(i => i.StartsWith("Item/", StringComparison.Ordinal) && i != "Item/refill").Select(i => i.Substring(5)).ToArray())
                {
                    seen++;
                    var about = menu.Part("About/" + id).Text!;
                    var hasNone = about.Contains("no use yet", StringComparison.Ordinal);
                    Assert.AreNotEqual(PaperMenu.Words.Text(TextIds.About), about, id + " says what it is for");
                    Assert.AreEqual(!hasNone, menu.Has("Use/" + id), id + ": " + about);
                    if (hasNone) continue;
                    var (place, shop) = ItemsPage.UseOf(PaperMenu.Config, id)!.Value;
                    if (coins.TryGetValue(id, out var its)) Assert.AreEqual(("Shop", its), (place, shop), id + " is paid in the shop of its event");
                    if (shop != null) Assert.IsTrue(PaperMenu.Config.Tables.ShopRowTable.All.Single(s => s.Id == shop).Lines.Any(l => l.Price.Any(p => p.Id == id)), shop + " takes " + id);
                    Assert.AreEqual(place == "Equip_enhance" ? "off" : null, menu.Part("Use/" + id).Tint);
                }
            }
            Assert.AreEqual(counted.Length, seen, "every thing that is counted, the eight coins of events too");
            Assert.AreEqual(8, coins.Count);
            menu.Tap("Kinds/smith");
            menu.Pass(400);
            menu.Tap("Use/enhance_small");
            Assert.IsInstanceOf<MessagePopUp>(menu.Desk.PopUp, "not open yet, and it says why");
            Assert.IsEmpty(made);
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Kinds/growth");
            menu.Pass(400);
            StringAssert.Contains("level", menu.Part("About/xp_small").Text);
            menu.Tap("Use/xp_small");
            CollectionAssert.AreEqual(new[] { "Units_enhance" }, made);
            menu.Pass(1000);
            menu.Desk.Back();
            menu.Pass(1000);
            menu.Tap("Kinds/special");
            menu.Pass(400);
            menu.Tap("Use/choir_sheet");
            menu.Pass(1000);
            Assert.AreEqual(("Shop", "sh_choir"), (menu.Desk.Way.Place, (string)menu.Desk.Page!.With!), "that shop stands first there");
        }

        [Test]
        public void NoRefillIsLeft()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Player.Energy.RefillsLeft = 0;
            menu.Start();
            menu.Tap("Items");
            menu.Pass(600);
            Assert.AreEqual(State.Disabled, menu.Part("Use/refill").State);
            Assert.IsFalse(menu.Tap("Use/refill"));
            StringAssert.EndsWith("0 left today.", menu.Part("About/refill").Text);
        }

        /// <summary>Without a network the box stays empty, and one still gets out of it.</summary>
        [Test]
        public void GiftsCanBeClosedWhileTheyLoad()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            menu.Server.Offline = true;
            menu.Tap("Gifts");
            menu.Pass(500);
            Assert.AreEqual("No connection", menu.Part("Box").Text);
            menu.Tap("Close");
            menu.Pass(500);
            Assert.IsInstanceOf<GiftsPopUp>(menu.Desk.PopUp);
            Assert.IsTrue(menu.Tap("Close"));
            menu.Pass(500);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.IsTrue(menu.Tap("Missions"));
        }

        /// <summary>T-101: what did not fit is said in the box of the gifts, so that stays until the answer is there.</summary>
        [Test]
        public void GiftsStayUntilTheyAreClaimed()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            menu.Tap("Gifts");
            menu.Pass(500);
            menu.Hold = true;
            Assert.IsTrue(menu.Tap("All"));
            menu.Pass(100);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsInstanceOf<GiftsPopUp>(menu.Desk.PopUp);
            menu.Hold = false;
            menu.Pass(300);
            menu.Tap("Close");
            menu.Pass(300);
            Assert.IsNull(menu.Desk.PopUp);
        }

        /// <summary>Whatever is in it, the words end before the button.</summary>
        [Test]
        public void AFullGiftDoesNotRunUnderItsButton()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Player.Mail.Add(menu.Player.Letter(12, "Admin.Gift", ("gold", 1_000_000), ("xp_big", 20), ("break_stone", 3), ("crystals", 300)));
            menu.Player.Mail.Add(menu.Player.Letter(11, "Admin.Gift", ("gold", 1_000_000), ("xp_big", 20)));
            menu.Player.Missions.Add(FakePlayer.Mission("boss_won_daily", MissionRepeat.Daily, 1, 1, ("gold", 5000), ("xp_big", 5), ("crystals", 20)));
            menu.Start();
            menu.Tap("Gifts");
            menu.Pass(500);
            Assert.AreEqual("Gold x1,000,000 and 3 more", menu.Part("Name/12").Text);
            StringAssert.DoesNotContain("more", menu.Part("Name/11").Text);
            Assert.IsTrue(menu.Part("Name/12").On, "in two lines");
            Assert.That(menu.Place("Name/12").Right, Is.LessThan(menu.Place("Claim/12").X));
            Assert.That(menu.Place("Reason/12").Right, Is.LessThan(menu.Place("Claim/12").X));
            menu.Tap("Close");
            menu.Pass(500);
            menu.Tap("Missions");
            menu.Pass(600);
            Assert.AreEqual("Gold x5,000 and 2 more", menu.Part("Mission/boss_won_daily").Text2);
        }

        /// <summary>T-108: what a refund took and what is owed stands in the big line, whole and before the button.</summary>
        [Test]
        public void ARefundSaysWhatWentAndWhatIsOwed()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            var says = new[]
            {
                ("Refunds.Taken", "Refund: 1,300 crystals went back"),
                ("Refunds.PartOwed", "Refund: 1,006 crystals went back. You now owe 1,294"),
                ("Refunds.AllOwed", "Refund: you now owe 1,294 crystals"),
                ("Refunds.Back", "Refund undone: 1,300 crystals are back"),
                ("Refunds.BackAndFree", "Refund undone: 1,006 crystals are back. You owe nothing"),
                ("Refunds.OwedLess", "Refund undone: you owe 1,300 less, now 1,294"),
                ("Refunds.Free", "Refund undone: you owe nothing any more"),
            };
            for (var i = 0; i < says.Length; i++)
            {
                var letter = menu.Player.Letter(11 + i, says[i].Item1, ("gold", 1));
                letter.Facts = new[] { new MailFact { Name = "crystals", Count = 1_300 }, new MailFact { Name = "moved", Count = 1_006 }, new MailFact { Name = "owed", Count = 1_294 } };
                menu.Player.Mail.Add(letter);
            }
            menu.Start();
            menu.Tap("Gifts");
            menu.Pass(500);
            for (var i = 0; i < says.Length; i++)
            {
                var name = "Name/" + (11 + i);
                Assert.AreEqual(says[i].Item2, menu.Part(name).Text);
                Assert.AreEqual("Gold x1", menu.Part("Reason/" + (11 + i)).Text);
                Assert.That(menu.Place(name).Right, Is.LessThan(menu.Place("Claim/" + (11 + i)).X));
                // Two lines of 540, and what a word that goes to the next line leaves empty.
                Assert.That(Letters.Width(menu.Part(name).Text!, KitFiles.Plain().Role("body")), Is.LessThan(2 * 540 - 170), says[i].Item2);
            }
        }

        /// <summary>T-111: why crystals came and no pull stands in the big line, whole.</summary>
        [Test]
        public void ALatePullSaysWhatCameInstead()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            var letter = menu.Player.Letter(11, "DirectPulls.Late", ("gold", 1));
            letter.Facts = new[] { new MailFact { Name = "crystals", Count = 50 } };
            menu.Player.Mail.Add(letter);
            menu.Start();
            menu.Tap("Gifts");
            menu.Pass(500);
            Assert.AreEqual("Instead of a paid pull you got 50 crystals", menu.Part("Name/11").Text);
            Assert.That(Letters.Width(menu.Part("Name/11").Text!, KitFiles.Plain().Role("body")), Is.LessThan(2 * 540 - 170));
        }

        /// <summary>The time left goes on by itself, and after the end of the day everything of the new one is asked for, once.</summary>
        [Test]
        public void ANewDayComesByItself()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            var end = menu.Server.TimeMs + 3 * 60_000;
            menu.Player.DayEndsAtMs = end;
            menu.Start();
            menu.Tap("Missions");
            menu.Pass(600);
            Assert.AreEqual("New in 2 min", menu.Part("Today").Text2);
            menu.Pass(60_000);
            Assert.AreEqual("New in 1 min", menu.Part("Today").Text2);
            menu.Tap("Claim/stage_won_daily");
            menu.Pass(1000);
            Assert.IsFalse(menu.Has("Mission/stage_won_daily"));
            menu.Server.Arrived.Clear();
            menu.Pass(end - menu.Desk.Now.ToUnixTimeMilliseconds());
            Assert.IsEmpty(menu.Server.Calls, "not in the very second, or every phone would ask in it");
            menu.Player.Missions[0].State = MissionProgress.Ready;
            menu.Pass(MenuDesk.DaySpread + 1000);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "GetDaily"));
            Assert.IsTrue(menu.Has("Mission/stage_won_daily"));
            menu.Pass(120_000);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "GetDaily"), "an answer that has the old day still is no reason to ask for ever");
        }

        /// <summary>Of three pages the middle one has both. "back" is the sign for leaving, and it is no mirror of "next".</summary>
        [Test]
        public void TheArrowsAreAPair()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            for (var i = 10; i < 60; i++) menu.Player.Mail.Add(menu.Player.Letter(i, "Admin.Gift", ("gold", i)));
            menu.Start();
            menu.Tap("Gifts");
            menu.Pass(300);
            menu.Tap("Older");
            menu.Pass(300);
            Assert.AreEqual(("before", "next"), (menu.Part("Newer").Icon, menu.Part("Older").Icon));
            var (newer, older) = (menu.Place("Newer"), menu.Place("Older"));
            Assert.AreEqual((newer.Y, newer.Width, newer.Height), (older.Y, older.Width, older.Height));
            Assert.Less(newer.X, older.X);
        }

        [Test]
        public void ManyGiftsComePageByPage()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            for (var i = 10; i < 45; i++) menu.Player.Mail.Add(menu.Player.Letter(i, "Admin.Gift", ("gold", i)));
            menu.Start();
            menu.Tap("Gifts");
            menu.Pass(300);
            Assert.AreEqual(("Page 1", "Pages: 2+"), (menu.Part("Page").Text, menu.Part("Pages").Text));
            Assert.IsTrue(menu.Has("Gift/44") && menu.Has("Gift/25") && !menu.Has("Gift/24"));
            menu.Tap("Older");
            menu.Pass(300);
            Assert.AreEqual(("Page 2", "Pages: 2"), (menu.Part("Page").Text, menu.Part("Pages").Text));
            Assert.IsTrue(menu.Has("Gift/24"));
            Assert.IsFalse(menu.Has("Older"));
            menu.Tap("Newer");
            menu.Pass(300);
            menu.Tap("All");
            menu.Pass(1500);
            Assert.AreEqual(("Page 1", "Pages: 1"), (menu.Part("Page").Text, menu.Part("Pages").Text), "the next ones have come up");
            Assert.IsTrue(menu.Has("Gift/24"));
        }

        [Test]
        public void HomeHasItsWords()
        {
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!).ToArray();
            CollectionAssert.IsSubsetOf(ids.Where(i => !i.EndsWith(".", StringComparison.Ordinal)), PaperMenu.Words.TextIds);
            foreach (var place in HomePage.Places) Assert.IsTrue(PaperMenu.Words.HasText(TextIds.Button + place.ToLowerInvariant()), place);
            // And nothing in there that nobody says.
            foreach (var id in PaperMenu.Words.TextIds.Where(i => i.StartsWith("home.", StringComparison.Ordinal)))
                Assert.IsTrue(ids.Contains(id) || ids.Any(i => i != TextIds.Items && id.StartsWith(i.TrimEnd('.') + ".", StringComparison.Ordinal)) || id.StartsWith("home.items.", StringComparison.Ordinal), id);
        }

        private sealed class Elsewhere : MenuPage
        {
            public override string? Title => "Elsewhere";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }
    }
}
