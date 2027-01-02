using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Home.Tests
{
    /// <summary>T-216: what moves on Home by itself, and what comes up there.</summary>
    public sealed class HomeMovesTests
    {
        private LoginNotes? _notes;

        /// <summary>In Unity these are the notes of this machine: a test must neither read nor write them.</summary>
        [SetUp]
        public void WithoutNotes() => (_notes, LoginPopUp.Notes) = (LoginPopUp.Notes, null);

        [TearDown]
        public void NotesAgain() => LoginPopUp.Notes = _notes;

        private const float Frame = 10;

        private static readonly MenuPlace Calendar = new MenuPlace(LoginPopUp.AllDays, () => new ItemsPage());

        internal static void Rewards(FakePlayer player)
        {
            player.Login = new LoginInfo
            {
                CanClaim = true,
                Tracks = new[]
                {
                    new LoginTrackInfo { Id = "start", Claimed = 2, Days = Enumerable.Range(1, 7).Select(d => new LoginDayInfo { Rewards = FakePlayer.Goods(("gold", 100 * d)) }).ToArray() },
                    new LoginTrackInfo { Id = "week", Claimed = 9, Repeats = true, Days = Enumerable.Range(1, 28).Select(_ => new LoginDayInfo { Rewards = FakePlayer.Goods(("crystals", 1)) }).ToArray() },
                },
            };
            player.Server.Change<ClaimLoginRequest, DailyReply>("IDailyService/ClaimLogin", _ =>
            {
                var got = player.Login.Tracks.SelectMany(t => t.Days[t.Claimed++].Rewards).ToArray();
                player.Login.CanClaim = false;
                return new DailyReply { Received = player.Got(got), Daily = player.Server.Daily() };
            });
        }

        /// <summary>Each picture of the way stands near the one before it, also when a finger comes in between, one way and the other.</summary>
        [Test]
        public void ASwipeDuringAChangeDoesNotJump()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            var seen = Seen(menu);
            var way = new[] { 1, 1, -1, -1, 1, 1, 1, -1 };
            var most = 0f;
            foreach (var turn in way)
            {
                menu.Swipe("Figure", turn);
                for (var t = 0f; t < 230; t += Frame) // not half way
                {
                    menu.Pass(Frame);
                    var now = Seen(menu);
                    foreach (var (art, x) in now)
                        if (seen.TryGetValue(art, out var before) && OnGlass(x) && OnGlass(before)) most = Math.Max(most, Math.Abs(x - before));
                    seen = now;
                }
            }
            Assert.That(most, Is.GreaterThan(5).And.LessThan(60), "of 1300 in 650 ms, with frames of 10 ms");
            menu.Pass(HomePage.FigureTurns);
            Assert.AreEqual(540, menu.Place("Figure").MiddleX, 1);

            static Dictionary<string, float> Seen(PaperMenu m) => new[] { "Figure", "Figure/Before" }.GroupBy(id => m.Part(id).Art!).ToDictionary(g => g.Key, g => g.Select(id => m.Place(id).MiddleX).OrderBy(x => Math.Abs(x - 540)).First());
            static bool OnGlass(float x) => x > -300 && x < 1380;
        }

        /// <summary>One change lasts 650 ms: slow, fast, slow.</summary>
        [Test]
        public void TheChangeIsSoft()
        {
            var turning = new Turning(650);
            turning.Turn(1);
            var steps = new List<float>();
            for (var i = 0; i < 65; i++)
            {
                var before = turning.At;
                Assert.IsTrue(turning.Moves, "at " + i);
                turning.Tick(10);
                steps.Add(turning.At - before);
            }
            Assert.IsFalse(turning.Moves);
            Assert.AreEqual(1f, turning.At);
            Assert.That(steps[0], Is.LessThan(steps[32] / 5));
            Assert.That(steps[64], Is.LessThan(steps[32] / 5));
            // Ten swipes at once are no more than the next one.
            for (var i = 0; i < 10; i++) turning.Turn(1);
            Assert.AreEqual(2, turning.To);
            Assert.AreEqual((2, 0, 1), (Turning.Of(-1, 3), Turning.Of(3, 3), Turning.Of(-2, 3)));
        }

        [Test]
        public void TheBannersSlide()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, HomePlaces.All());
                MenuPlaces.AddBanners("Shop", _ => new[] { new MenuBanner("Items", "One"), new MenuBanner("Missions", "Two"), new MenuBanner("Gifts", "Three") });
                menu.Start();
                Assert.Less(menu.Place("Banner/Next").Right, 0, "no words under words while it stands: the next one waits beside the glass, and nothing is opened anew for it (T-278)");
                var stands = menu.Place("Banner").X;
                menu.Swipe("Banner", 1);
                menu.Pass(HomePage.BannerTurns / 2);
                Assert.AreEqual(("One", "Two"), (menu.Part("Banner").Text, menu.Part("Banner/Next").Text));
                Assert.That(menu.Place("Banner").X, Is.LessThan(stands - 100), name + ": the old one is on its way out");
                Assert.AreEqual(stands, menu.Place("Banner/Next").X, 1, name);
                foreach (var id in new[] { "Banner", "Banner/Next" }) Assert.AreEqual(menu.Place(id), menu.Finger(id), name + ": a finger finds " + id + " where one sees it");
                Assert.That(menu.Ids.ToList().IndexOf("Banner/Next"), Is.LessThan(menu.Ids.ToList().IndexOf("Banner")), "it lies below");
                // Back again half way: from where it is.
                var at = menu.Place("Banner").X;
                menu.Swipe("Banner", -1);
                menu.Pass(10);
                Assert.AreEqual(at, menu.Place("Banner").X, 40, name);
                menu.Pass(HomePage.BannerTurns);
                Assert.AreEqual("One", menu.Part("Banner").Text);
                // By itself, and a tap on the way leads where the one that is tapped says: the upper one to its own place, the one below it to its own (T-278).
                menu.Pass(HomePage.BannerStays - HomePage.BannerTurns / 2);
                Assert.IsTrue(menu.Tap("Banner/Next"));
                menu.Pass(1000);
                Assert.AreEqual("Missions", menu.Part("Title").Text);
                Assert.IsTrue(menu.Tap("Back"));
                menu.Pass(1000);
                for (var waits = 0; menu.Place("Banner/Next").X < 0 || menu.Part("Banner").Text != "One"; waits++)
                {
                    Assert.Less(waits, 2000);
                    menu.Pass(20);
                }
                Assert.AreEqual(2, menu.Part("Banner/Dots").Count);
                Assert.IsTrue(menu.Tap("Banner"));
                menu.Pass(1000);
                Assert.AreEqual("Items", menu.Part("Title").Text);
            }
        }

        [Test]
        public void TheFigureBreathes()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            var (heights, feet) = (new List<float>(), new List<float>());
            for (var i = 0; i < 40; i++)
            {
                menu.Pass(100);
                heights.Add(menu.Place("Figure").Height);
                feet.Add(menu.Place("Figure").Y + HomePage.FootLine * menu.Place("Figure").Height);
            }
            Assert.That(heights.Max() / heights.Min(), Is.InRange(1.008f, 1.02f));
            Assert.AreEqual(feet.Min(), feet.Max(), .1f, "the feet stand");
            HomePage.Still = () => true;
            try
            {
                menu.Pass(100);
                var still = menu.Place("Figure").Height;
                menu.Pass(900);
                Assert.AreEqual(still, menu.Place("Figure").Height, "less movement");
            }
            finally { HomePage.Still = null; }
        }

        /// <summary>They lie on one plate from the left to the right, over the bar with the tabs, on every glass.</summary>
        [Test]
        public void TheButtonsAreOneConsole()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, ScreenshotTests.Everything());
                menu.Start();
                var (plate, ids) = (menu.Place("Console"), menu.Ids.ToList());
                foreach (var id in new[] { "Quests", "Arena", "Exploring", "Town", "Join" })
                {
                    var box = menu.Place(id);
                    Assert.IsTrue(box.X >= plate.X && box.Right <= plate.Right && box.Y >= plate.Y && box.Bottom <= plate.Bottom, name + " " + id);
                    Assert.That(ids.IndexOf("Console"), Is.LessThan(ids.IndexOf(id)));
                }
                Assert.That(plate.Bottom, Is.GreaterThanOrEqualTo(menu.Place("Tabs/Home").Y - 10), name + ": no gap to the bar below");
            }
        }

        [Test]
        public void TheLoginRewardComesUpOnceADay()
        {
            using var menu = new PaperMenu(HomePlaces.All().Append(Calendar).ToArray());
            Rewards(menu.Player);
            var day = menu.Server.TimeMs + 40_000_000;
            menu.Player.DayEndsAtMs = day;
            menu.Start();
            Assert.IsInstanceOf<LoginPopUp>(menu.Desk.PopUp);
            Assert.AreEqual("Day 3", menu.Part("Today/start/Day").Text);
            Assert.AreEqual("Gold x300", menu.Part("Today/start/Words").Text);
            Assert.AreEqual("Day 10", menu.Part("Today/week/Day").Text);
            Assert.IsTrue(menu.Has("Day/week/7") && menu.Has("Day/week/13") && !menu.Has("Day/week/6"), "the week of today");
            Assert.AreEqual("icon_check", menu.Part("Day/start/1/Sign").Art);

            // Later: not again on this day, whatever he does.
            Assert.IsTrue(menu.Tap("Close"));
            menu.Pass(3000);
            menu.Tap("Items");
            menu.Pass(1000);
            menu.Tap("Back");
            menu.Pass(3000);
            menu.ComeBack();
            menu.Pass(3000);
            Assert.IsNull(menu.Desk.PopUp);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "ClaimLogin");

            // The next day it is there again, and a tap brings it.
            menu.Player.DayEndsAtMs = day + 86_400_000;
            menu.Desk.Refresh();
            menu.Pass(2000);
            Assert.IsInstanceOf<LoginPopUp>(menu.Desk.PopUp);
            Assert.IsTrue(menu.Tap("Claim"));
            menu.Pass(2500);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreEqual(184_250 + 300, menu.Desk.Player.Count("gold"));
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "ClaimLogin"));
        }

        [Test]
        public void TheLoginRewardKeepsOutOfTheWay()
        {
            // Never over the first session, nor while nobody knows whether it runs.
            using (var menu = new PaperMenu(HomePlaces.All().Append(Calendar).Append(new MenuPlace(HomePage.SessionPlace, _ => { })).ToArray()))
            {
                Rewards(menu.Player);
                bool? runs = null;
                HomePage.Session = _ => runs;
                try
                {
                    menu.Start();
                    menu.Pass(5000);
                    Assert.IsNull(menu.Desk.PopUp);
                    runs = true;
                    menu.Pass(5000);
                    Assert.IsNull(menu.Desk.PopUp);
                    runs = false;
                    menu.Pass(2000);
                    Assert.IsInstanceOf<LoginPopUp>(menu.Desk.PopUp, "afterwards it comes");
                }
                finally { HomePage.Session = null; }
            }
            // Nothing to fetch, or the part of the server is off.
            using (var menu = new PaperMenu(HomePlaces.All().Append(Calendar).ToArray()))
            {
                Rewards(menu.Player);
                menu.Player.Login.CanClaim = false;
                menu.Start();
                menu.Pass(3000);
                Assert.IsNull(menu.Desk.PopUp);
            }
            using (var menu = new PaperMenu(HomePlaces.All().Append(new MenuPlace(LoginPopUp.AllDays, () => new ItemsPage()) { Feature = "Daily" }).ToArray()))
            {
                Rewards(menu.Player);
                menu.Player.Off.Add(new SwitchedOff { Kind = SwitchKinds.Feature, Name = "Daily", Text = "Broken" });
                menu.Start();
                menu.Pass(3000);
                Assert.IsNull(menu.Desk.PopUp);
            }
        }

        /// <summary>The day is remembered on the phone: "Later", and the app is started again. Another player on the same phone has his own.</summary>
        [Test]
        public void LaterCountsAfterANewStartOfTheApp()
        {
            var folder = Path.Combine(Path.GetTempPath(), "login-" + Guid.NewGuid().ToString("N"));
            var (me, other) = (Guid.NewGuid(), Guid.NewGuid());
            var problems = new List<string>();
            try
            {
                Assert.IsTrue(Comes(me, 0));
                Assert.IsFalse(Comes(me, 0), "the same day");
                Assert.IsTrue(Comes(other, 0), "another account");
                Assert.IsFalse(Comes(me, 0), "and it is still known of the first one");
                Assert.IsTrue(Comes(me, 1), "the next day");
                foreach (var file in Directory.GetFiles(folder)) File.WriteAllText(file, "broken");
                Assert.IsTrue(Comes(me, 1), "a file that nobody can read counts as none");
                Assert.IsEmpty(problems);
                Directory.Delete(folder, true);
                File.WriteAllText(folder, "a file lies where the folder should be");
                Assert.IsTrue(Comes(me, 1), "it cannot be written: it comes all the same");
                Assert.AreEqual(1, problems.Count);
            }
            finally
            {
                LoginPopUp.Notes = null;
                if (File.Exists(folder)) File.Delete(folder);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
            }

            bool Comes(Guid player, int day)
            {
                LoginPopUp.Notes = new LoginNotes(folder, problems.Add); // as after a new start
                using var menu = new PaperMenu(HomePlaces.All().Append(Calendar).ToArray());
                Rewards(menu.Player);
                menu.Player.DayEndsAtMs = menu.Server.TimeMs + 40_000_000 + day * 86_400_000L;
                menu.Server.LetIn(new byte[32], player);
                menu.Start();
                menu.Pass(2000);
                var there = menu.Desk.PopUp is LoginPopUp;
                if (there) menu.Tap("Close");
                menu.Pass(3000);
                Assert.IsNull(menu.Desk.PopUp);
                return there;
            }
        }

        /// <summary>Without a new start: the next account gets its own, and one that was claimed elsewhere meanwhile leaves the glass.</summary>
        [Test]
        public void TheLoginRewardBelongsToTheAccount()
        {
            using var menu = new PaperMenu(HomePlaces.All().Append(Calendar).ToArray());
            Rewards(menu.Player);
            menu.Start();
            menu.Pass(2000);
            Assert.IsInstanceOf<LoginPopUp>(menu.Desk.PopUp);
            menu.Tap("Close");
            menu.Pass(3000);
            Assert.IsNull(menu.Desk.PopUp);

            var secret = new byte[32];
            secret[0] = 1;
            menu.Server.LetIn(secret, Guid.NewGuid());
            Assert.IsTrue(menu.Desk.Server.LoginAsync(secret).IsCompleted);
            menu.Desk.Refresh();
            menu.Pass(3000);
            Assert.IsInstanceOf<LoginPopUp>(menu.Desk.PopUp, "it was shown to somebody else");

            menu.Player.Login.CanClaim = false; // on his tablet
            menu.Desk.Refresh();
            menu.Pass(2000);
            Assert.IsNull(menu.Desk.PopUp);
            CollectionAssert.DoesNotContain(menu.Server.Calls, "ClaimLogin");
        }

        /// <summary>Tamsin is not painted yet and her shadow has another shape: she keeps it, and stands on the same ground.</summary>
        [Test]
        public void EachFigureKeepsItsShape()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var (unit, shape) in new[] { ("u01", 1050 / 1694f), ("u06", 720 / 864f) })
                {
                    using var menu = new PaperMenu(glass, HomePlaces.All());
                    foreach (var u in menu.Player.Units) u.Unit = unit;
                    menu.Start();
                    var (figure, ground) = (menu.Place("Figure"), menu.Place("Figure/Ground"));
                    Assert.AreEqual(shape, figure.Width / figure.Height, .003f, name + " " + unit);
                    var feet = unit == "u06" ? figure.Bottom : figure.Y + HomePage.FootLine * figure.Height;
                    Assert.AreEqual(ground.Y + HomePage.FootLine * ground.Height, feet, unit == "u06" ? .03f * ground.Height : 1f, name + " " + unit); // the stone is .1 of it deep, and a low glass shortens her a little less
                    menu.WritePieces("Shape-" + unit, name);
                }
        }

        [Test]
        public void ItLeadsToAllDays()
        {
            using var menu = new PaperMenu(HomePlaces.All().Append(Calendar).ToArray());
            Rewards(menu.Player);
            menu.Start();
            Assert.IsTrue(menu.Tap("All"));
            menu.Pass(1000);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreEqual("Items", menu.Part("Title").Text, "the page that this test has put there");
        }

        /// <summary>What is there once for each account has a button of its own until the last of it is claimed.</summary>
        [Test]
        public void StarterMissions()
        {
            using var menu = new PaperMenu(HomePlaces.All());
            menu.Start();
            Assert.IsNull(menu.Part("Starter").Mark);
            Assert.IsTrue(menu.Tap("Starter"));
            menu.Pass(1000);
            Assert.AreEqual("Starter missions", menu.Part("Title").Text);
            CollectionAssert.AreEqual(new[] { "Mission/story_first" }, menu.Ids.Where(i => i.StartsWith("Mission/", StringComparison.Ordinal)));
            Assert.AreEqual("1/10", menu.Part("Done/story_first").Text);
            Assert.AreEqual("A task for you", menu.Part("Mission/story_first").Text, "one that nobody has words for");
            Assert.IsFalse(menu.Has("Go/story_first"), "nobody knows where");
            Assert.IsFalse(menu.Has("Main"), "nothing is ready");
            menu.Tap("Back");
            menu.Pass(1000);
            var one = menu.Player.Missions.Single(m => m.Repeat == MissionRepeat.Once);
            one.State = MissionProgress.Ready;
            menu.Desk.Refresh();
            menu.Pass(500);
            Assert.AreEqual("!", menu.Part("Starter").Mark);
            one.State = MissionProgress.Claimed;
            menu.Desk.Refresh();
            menu.Pass(500);
            Assert.IsFalse(menu.Has("Starter"));
        }

        /// <summary>Rows of the missions end over Back and Claim all, wherever the list was pushed.</summary>
        [Test]
        public void NoRowLiesUnderAButton()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, HomePlaces.All());
                for (var i = 0; i < 12; i++) menu.Player.Missions.Add(new MissionInfo { Id = "more_" + i, State = i % 2 == 0 ? MissionProgress.Ready : MissionProgress.Open, Goal = 3, Rewards = FakePlayer.Goods(("gold", 5)) });
                menu.Start();
                menu.Tap("Missions");
                menu.Pass(1000);
                foreach (var to in new[] { 0f, 137f, 700f, 99_999f })
                {
                    menu.Scroll(to);
                    menu.Pass(50);
                    var top = Math.Min(menu.Place("Back").Y, menu.Place("Main").Y);
                    var rows = menu.Pieces.Where(p => p.Id.StartsWith("Mission/", StringComparison.Ordinal)).ToArray();
                    Assert.IsNotEmpty(rows);
                    foreach (var p in rows) Assert.That(p.Window!.Value.Bottom, Is.LessThanOrEqualTo(top), name + " " + p.Id + " at " + to);
                }
            }
        }

        /// <summary>The names of all events of the calendar, on the card and on the banner that takes its turn.</summary>
        [Test]
        public void EachEventFitsOnItsCard()
        {
            var name = "";
            using var menu = new PaperMenu(HomePlaces.All().Append(new MenuPlace("Event", _ => { }) { Name = _ => name, Line = _ => "13 d" }).ToArray());
            MenuPlaces.AddBanners("News", _ => new[] { new MenuBanner("Items", name) { UntilMs = menu.Server.TimeMs + 1_200_000_000 } });
            menu.Start();
            foreach (var id in PaperMenu.Config.Tables.GameEventTable.All.Select(e => e.Id).Where(id => PaperMenu.Words.HasName("event." + id)))
            {
                name = PaperMenu.Words.Name("event." + id);
                menu.Desk.Redraw();
                foreach (var part in new[] { "Event/Title", "Banner/Title" })
                {
                    var word = menu.Pieces.Single(p => p.Id == part);
                    Assert.AreEqual(name, word.Text);
                    Assert.IsTrue(Letters.Fit(word, menu.Look), part + " " + name);
                }
            }
        }

        [Test]
        public void ThePicturesOfHomeAreThere()
        {
            foreach (var name in new[] { "home_console", "home_ground", BannerArt.Missions, BannerArt.GroundOf("hue_quests") })
                Assert.IsTrue(File.Exists(Path.Combine(KitFiles.Assets, "Art/Banners/Resources/Looks/Plain/Pictures", name + ".png")), name);
        }
    }
}
