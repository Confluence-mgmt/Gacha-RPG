using System;
using System.IO;
using System.Linq;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Home.Tests
{
    /// <summary>Where Home stands on the glass, against the table in docs/REFERENCE_TOUR.md. The same in Unity: HomeSceneTests.cs.</summary>
    public sealed class ScreenshotTests
    {
        private LoginNotes? _notes;

        /// <summary>In Unity these are the notes of this machine: a test must neither read nor write them.</summary>
        [SetUp]
        public void WithoutNotes() => (_notes, LoginPopUp.Notes) = (LoginPopUp.Notes, null);

        [TearDown]
        public void NotesAgain() => LoginPopUp.Notes = _notes;

        /// <summary>Left, right, top, bottom on a glass 1871 high without a rim. "Home".</summary>
        internal static readonly (string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] Table =
        {
            ("Banner", 0, 538, 244, 404, false),
            ("Starter", 21, 241, 460, 680, false),
            ("Event_missions", 857, 1056, 524, 730, false),
            ("Expedition", 865, 1056, 758, 935, false),
            ("Pass", 35, 198, 907, 1056, true),
            ("Missions", 0, 290, 1098, 1222, true),
            ("Event", 772, 1049, 978, 1261, true),
            ("Raid", 305, 751, 1105, 1254, true),
            ("Quests", 354, 708, 1240, 1594, true),
            ("Arena", 0, 361, 1275, 1434, true),
            ("Exploring", 695, 1063, 1275, 1434, true),
            ("Town", 0, 361, 1474, 1637, true),
            ("Join", 695, 1063, 1474, 1637, true),
        };

        [Test]
        public void Home()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Everything().Where(p => p.Id != "Continue").ToArray()); // which the reference has not
                MenuPlaces.AddBanners("Shop", _ => new[] { new MenuBanner("Items", "The Reed Market") { UntilMs = menu.Server.TimeMs + 200_000_000 } });
                menu.Start();
                var side = (glass.Width - 1080) / 2;
                foreach (var (id, left, right, top, bottom, foot) in Table)
                {
                    var box = menu.Place(id);
                    var down = foot ? glass.Height - glass.Below - 1871 : glass.Above;
                    Assert.AreEqual(left + side, box.X, 8.01f, name + " left of " + id);
                    Assert.AreEqual(right + side, box.Right, 8.01f, name + " right of " + id);
                    Assert.AreEqual(top + down, box.Y, 8.01f, name + " top of " + id);
                    Assert.AreEqual(bottom + down, box.Bottom, 8.01f, name + " bottom of " + id);
                }
                // The three small pictures share one line of the table: 666 to 1077, 230 to 340.
                Assert.AreEqual(666 + side, menu.Place("Gifts").X, 8, name);
                Assert.AreEqual(1077 + side, menu.Place("Items").Right, 8, name);
                foreach (var id in new[] { "Gifts", "News", "Items" })
                {
                    Assert.AreEqual(230 + glass.Above, menu.Place(id).Y, 8.01f, name + " " + id);
                    Assert.AreEqual(340 + glass.Above, menu.Place(id).Bottom, 8.01f, name + " " + id);
                }
                // The figure stands in the middle, between the banner and the glowing button that Home always has (T-189). The recording has no such button,
                // and there it is larger; here no hero may have a button over the head, a boot or a weapon.
                using var led = new PaperMenu(glass, Everything());
                MenuPlaces.AddBanners("Shop", _ => new[] { new MenuBanner("Items", "The Reed Market") });
                led.Start();
                var frame = led.Place("Figure");
                Assert.AreEqual(glass.Width / 2, frame.MiddleX, 1, name);
                float[] f = HomePage.Filled;
                var hero = new Box(frame.X + f[0] * frame.Width, frame.Y + f[1] * frame.Height, (f[2] - f[0]) * frame.Width, (f[3] - f[1]) * frame.Height);
                foreach (var id in Table.Select(t => t.Id).Append("Continue").Append("Gifts").Append("News").Append("Items"))
                {
                    var button = led.Place(id);
                    Assert.IsTrue(button.Right <= hero.X || button.X >= hero.Right || button.Bottom <= hero.Y || button.Y >= hero.Bottom, name + ": " + id + " " + button + " lies over a hero " + hero);
                }
                Assert.Greater(hero.Height, .85f * (led.Place("Continue").Y - led.Place("Banner").Bottom), name + ": and still as large as there is room");
                Assert.AreEqual(led.Place("Figure/Ground").Bottom, frame.Bottom, 12, name + ": the ground lies in the same frame");
            }
        }

        /// <summary>For our own eyes, on a machine without Unity (README.md): client/Build is not in the repo.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Everything());
                menu.Player.WithADay();
                MenuPlaces.AddBanners("Shop", _ => new[] { new MenuBanner("Items", "Siege Ropes") { UntilMs = menu.Server.TimeMs + 13 * 86_400_000L + 60_000, Art = BannerArt.OfEvent("ev_rope_01") }, new MenuBanner("Items", "Lamps") });
                menu.Start();
                menu.WritePieces("Home", name);
                foreach (var id in new[] { "Banner", "Event", "News", "Gifts", "Missions", "Raid", "Continue" }) Assert.IsTrue(menu.Has(id), id);
                menu.Tap("Figure");
                menu.Pass(300);
                menu.WritePieces("Home-values", name);
                menu.Tap("Gifts");
                menu.Pass(1000);
                menu.WritePieces("Gifts", name);
                menu.Tap("Close");
                menu.Pass(300);
                menu.Tap("Items");
                menu.Pass(1000);
                menu.WritePieces("Items", name);
                menu.Scroll(600);
                menu.Pass(300);
                menu.WritePieces("Items-books", name);
                menu.Scroll(0);
                menu.Pass(300);
                menu.Tap("Use/refill");
                menu.Pass(500);
                menu.WritePieces("Items-ask", name);
                menu.Tap("Close");
                menu.Pass(300);
                menu.Tap("Back");
                menu.Pass(600);
                menu.Tap("Missions");
                menu.Pass(1000);
                menu.WritePieces("Missions", name);
                menu.Hold = true;
                menu.Tap("Claim/stage_won_daily");
                menu.Pass(1000);
                menu.WritePieces("Waiting", name);
                menu.Hold = false;
                menu.Pass(350);
                menu.WritePieces("Rewards", name);
            }
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                // The missions of the config, as the real server sends them.
                using var menu = new PaperMenu(glass, Everything().Append(new MenuPlace("World", _ => { }) { Missions = new[] { "stage_won" } }).ToArray());
                menu.Player.Missions.Clear();
                foreach (var m in PaperMenu.Config.Daily!.Missions.OrderBy(m => m.Id.StartsWith("first") ? 1 : 0))
                    menu.Player.Missions.Add(new Contracts.MissionInfo { Id = m.Id, Repeat = m.Period is { } every ? (Contracts.MissionRepeat)Enum.Parse(typeof(Contracts.MissionRepeat), every.ToString()) : default, Goal = m.Goal ?? 1, Done = Math.Max(1, (m.Goal ?? 1) / 2), State = m.Goal > 1 ? Contracts.MissionProgress.Open : Contracts.MissionProgress.Ready, Rewards = m.Rewards.Select(r => new Contracts.ItemCount { Item = r.Id!, Count = r.Count }).ToArray() });
                menu.Start();
                menu.Tap("Missions");
                menu.Pass(1000);
                menu.WritePieces("Missions-real", name);
                menu.Tap("Back");
                menu.Pass(1000);
                menu.Tap("Starter");
                menu.Pass(1000);
                menu.WritePieces("Starter-real", name);
            }
            // Each of the ten: no button may lie over a face, a boot or a weapon.
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var unit in HeroArt.Painted)
                    foreach (var led in new[] { true, false })
                    {
                        using var menu = new PaperMenu(glass, Everything().Where(p => led || p.Id != "Continue").ToArray());
                        MenuPlaces.AddBanners("Shop", _ => new[] { new MenuBanner("Items", "Siege Ropes") { Art = BannerArt.OfEvent("ev_rope_01") } });
                        foreach (var u in menu.Player.Units) u.Unit = unit;
                        menu.Start();
                        menu.WritePieces("Hero-" + unit + (led ? "-led" : ""), name);
                    }
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Everything().Append(new MenuPlace(LoginPopUp.AllDays, _ => { })).ToArray());
                HomeMovesTests.Rewards(menu.Player);
                menu.Start();
                menu.Pass(500);
                Assert.IsInstanceOf<LoginPopUp>(menu.Desk.PopUp);
                menu.WritePieces("Home-login", name);
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/Home")));
        }

        /// <summary>Home as it will be when every feature has brought its place.</summary>
        /// <param name="next">What Continue says: the name of the next stage.</param>
        internal static MenuPlace[] Everything(string? next = null) => HomePlaces.All()
            .Concat(HomePage.Places.Concat(MenuFrame.Tabs).Concat(ItemsPage.UsedAt.Values).Distinct().Except(HomePlaces.All().Select(p => p.Id)).Select(id => new MenuPlace(id, _ => { })
            {
                Line = id == "Continue" ? _ => next ?? PaperMenu.Words.Name("stage." + HomeDay.Stage) : id == "Raid" ? desk => desk.Words.Text(TextIds.RaidEnds, ("time", desk.Left(desk.Now.ToUnixTimeMilliseconds() + 3 * HomeDay.Day + 60_000))) : id == "Event" ? desk => desk.Left(desk.Now.ToUnixTimeMilliseconds() + 41 * 86_400_000L) : (Func<MenuDesk, string?>?)null,
                Missions = id == "Summon" ? new[] { "summoned" } : Array.Empty<string>(),
                Picture = id == "Event" ? _ => BannerArt.CardOfEvent("ev_ferry_01") : (Func<MenuDesk, string?>?)null,
                Name = id == "Event" ? _ => "The Black Ferry" : (Func<MenuDesk, string?>?)null,
            })).ToArray();
    }
}
