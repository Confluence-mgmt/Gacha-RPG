using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Home.Tests
{
    /// <summary>T-247: Home lives, says what goes on, and pays nearly nothing for it.</summary>
    public sealed class HomeLifeTests
    {
        private static readonly string[] Alive = { "Air/Light", "Air/Far", "Air/Near", "Figure", "Continue/Glow" };
        private LoginNotes? _notes;

        [SetUp]
        public void WithoutNotes() => (_notes, LoginPopUp.Notes) = (LoginPopUp.Notes, null);

        [TearDown]
        public void NotesAgain() => (LoginPopUp.Notes, HomePage.Still) = (_notes, null);

        private static PaperMenu Home(Glass glass)
        {
            var menu = new PaperMenu(glass, ScreenshotTests.Everything());
            menu.Player.WithADay();
            MenuPlaces.AddBanners("News", _ => new[] { new MenuBanner("Items", "One"), new MenuBanner("Items", "Two") });
            menu.Start();
            return menu;
        }

        /// <summary>Light and sparks drift, the hero breathes, and the far air goes a third of the way of the near one. Each step is too small to be seen as one.</summary>
        [Test]
        public void ItLives()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Home(glass);
                menu.Player.Teams[0].Units = new long[] { 101, 0, 0, 0 }; // one alone, so nobody changes places
                menu.Desk.Refresh();
                menu.Pass(500);
                var (seen, most) = (Alive.ToDictionary(id => id, _ => new List<Box>()), 0f);
                for (var t = 0f; t < 12_000; t += PaperMenu.Picture)
                {
                    menu.Pass(PaperMenu.Picture);
                    foreach (var id in Alive)
                    {
                        var box = menu.Place(id);
                        if (seen[id].Count > 0) most = Math.Max(most, Math.Max(Math.Abs(box.X - seen[id][^1].X), Math.Abs(box.Y - seen[id][^1].Y)));
                        seen[id].Add(box);
                    }
                }
                float Way(string id) => seen[id].Max(b => b.MiddleX) - seen[id].Min(b => b.MiddleX);
                foreach (var id in Alive) Assert.Greater(seen[id].Distinct().Count(), 20, name + " " + id);
                Assert.AreEqual(3, Way("Air/Near") / Way("Air/Far"), .1f, name + ": depth");
                Assert.Less(Way("Air/Near"), 50, name);
                Assert.Less(most, 1.5f, name + ": no step that one sees");
            }
        }

        /// <summary>It lies behind the hero and every button, so nothing flies over a face or a word.</summary>
        [Test]
        public void TheAirIsBehindEverything()
        {
            using var menu = Home(PaperMenu.Glasses[0].Glass);
            var ids = menu.Ids.ToList();
            var last = new[] { "Air/Light", "Air/Far", "Air/Near" }.Max(id => ids.IndexOf(id));
            foreach (var id in HomePage.Places.Concat(new[] { "Figure/Before", "Figure", "Banner" })) Assert.Less(last, ids.IndexOf(id), id);
        }

        /// <summary>No light changes how bright it is: it only moves. So nothing here can be one of the flashes that R85 counts.</summary>
        [Test]
        public void NothingFlashes()
        {
            using var menu = Home(PaperMenu.Glasses[0].Glass);
            string Light() => string.Join(" ", new[] { "Air/Light", "Air/Far", "Air/Near", "Continue/Glow" }.Select(id => (menu.Part(id).Art, menu.Part(id).Tint, menu.Pose(id).Alpha)));
            var before = Light();
            for (var i = 0; i < 300; i++)
            {
                menu.Pass(PaperMenu.Picture);
                Assert.AreEqual(before, Light());
            }
        }

        /// <summary>
        /// What life costs: the same Home once alive and once for a player who wants less movement. Nothing is ever built, and in two of three pictures not one byte more is made than for the one that stands still.
        /// </summary>
        [Test]
        public void ItCostsNoNewObjectInEachPicture()
        {
            const int pictures = 150; // before the first banner changes
            long[] Bytes(bool still)
            {
                HomePage.Still = () => still;
                using var menu = Home(PaperMenu.Glasses[0].Glass);
                menu.Pass(200);
                menu.Built();
                var bytes = new long[pictures];
                for (var i = 0; i < pictures; i++)
                {
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    menu.Pass(PaperMenu.Picture);
                    bytes[i] = GC.GetAllocatedBytesForCurrentThread() - before;
                }
                Assert.AreEqual(0, menu.Built(), "parts that were built anew");
                return bytes;
            }
            Bytes(false); // the first time also makes what stays
            var (still, alive) = (Bytes(true), Bytes(false));
            var usual = still.OrderBy(b => b).ElementAt(pictures / 2);
            var free = alive.Count(b => b <= usual);
            TestContext.Out.WriteLine($"still {usual} bytes a picture; alive {alive.Average():0}; free of cost {free} of {pictures}");
            Assert.GreaterOrEqual(free, pictures * 6 / 10);
        }

        [Test]
        public void LessMovementStandsStill()
        {
            HomePage.Still = () => true;
            using var menu = Home(PaperMenu.Glasses[0].Glass);
            var before = Alive.Select(id => menu.Place(id)).ToArray();
            menu.Pass(2000);
            CollectionAssert.AreEqual(before, Alive.Select(id => menu.Place(id)));
        }

        /// <summary>The number of the stage is there only when the line names that stage, not when something else helps first.</summary>
        [Test]
        public void ContinueSaysWhichStage()
        {
            var line = PaperMenu.Words.Name("stage." + HomeDay.Stage);
            using var menu = new PaperMenu(HomePlaces.All().Append(new MenuPlace("Continue", _ => { }) { Line = _ => line }).ToArray());
            menu.Player.WithADay();
            menu.Start();
            Assert.AreEqual((line, "2-4"), (menu.Part("Continue").Text2, menu.Part("Continue").Flag));
            line = "Make your team stronger";
            menu.Desk.Redraw();
            Assert.AreEqual((line, (string?)null), (menu.Part("Continue").Text2, menu.Part("Continue").Flag));
            line = PaperMenu.Words.Name("stage." + HomeDay.Stage);
            menu.Player.Progress.Next = new NextInfo { Kind = NextKind.DailyStage, Stage = "d_xp_1" };
            menu.Desk.Refresh();
            menu.Pass(500);
            Assert.IsNull(menu.Part("Continue").Flag);
            var (glow, button) = (menu.Place("Continue/Glow"), menu.Place("Continue"));
            Assert.IsTrue(glow.Width <= 540 && glow.Height <= 220, "a rim and no cloud");
            Assert.AreEqual(button.MiddleX, glow.MiddleX, .5f);
        }

        [Test]
        public void TheRaidSaysItsState()
        {
            WeeklyRaidInfo? raid = new WeeklyRaidInfo { Boss = "rb_1" };
            var asked = 0;
            using var menu = new PaperMenu(HomePlaces.All().Append(new MenuPlace("Raid", _ => { }) { Feature = "WeeklyRaid" }).ToArray());
            menu.Player.WithARaid(() =>
            {
                asked++;
                return raid ?? throw new Grpc.Core.RpcException(new Grpc.Core.Status(Grpc.Core.StatusCode.Unavailable, "away"));
            });
            raid.EndsAtMs = menu.Server.TimeMs + 3 * HomeDay.Day + 60_000;
            menu.Start();
            Assert.AreEqual(("New boss in 3 d", 1), (menu.Part("Raid").Text2, asked));
            menu.Pass(3000);
            Assert.AreEqual(1, asked, "once for each time that Home comes up");

            // No answer: what it said before, and no message. Closed for everybody: only the name.
            raid = null;
            Away(menu);
            Assert.IsNull(menu.Desk.PopUp);
            Assert.AreEqual("New boss in 3 d", menu.Part("Raid").Text2);
            raid = new WeeklyRaidInfo { Refused = WeeklyRaidErrorCodes.Closed };
            Away(menu);
            Assert.IsNull(menu.Part("Raid").Text2);

            // Not open for him yet: the rank that is missing, and the server is not asked.
            var before = asked;
            menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.WeeklyRaid).Open = false;
            menu.Player.Progress.Unlocks.Single(u => u.What == Unlock.WeeklyRaid).Rank = 20;
            menu.Desk.Refresh();
            menu.Pass(1000);
            Away(menu);
            Assert.AreEqual(("Opens at rank 20", before), (menu.Part("Raid").Text2, asked));

            static void Away(PaperMenu menu)
            {
                menu.Tap("Items");
                menu.Pass(1000);
                menu.Tap("Back");
                menu.Pass(1500);
            }
        }

        /// <summary>A player with a long name, and as much as the game can hold.</summary>
        [Test]
        public void LongNamesAndLargeNumbersFit()
        {
            var longest = PaperMenu.Config.Tables.StageTable.All.Select(s => "stage." + s.Id).Where(PaperMenu.Words.HasName).Select(PaperMenu.Words.Name).OrderByDescending(n => n.Length).First();
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, ScreenshotTests.Everything(longest));
                menu.Player.WithADay().Name = new MyNameReply { Tag = 999_999, Name = "WWWWWWWWWWWW" };
                (menu.Player.Wallet["gold"], menu.Player.Wallet["crystals"]) = (999_999_999, 999_999);
                for (var i = 0; i < 150; i++) menu.Player.Mail.Add(menu.Player.Letter(100 + i, "Admin.Gift", ("gold", 1)));
                MenuPlaces.AddBanners("News", _ => new[] { new MenuBanner("Items", "Another raid boss each week") { UntilMs = menu.Server.TimeMs + 99 * HomeDay.Day }, new MenuBanner("Items", "Two") });
                menu.Start();
                menu.WritePieces("Home-long", name);
                foreach (var word in menu.Pieces.Where(p => p.Kind == PieceKind.Word && p.Text != "" && !p.Id.StartsWith("Top/", StringComparison.Ordinal)))
                    Assert.IsTrue(Game.UiKit.Tests.Letters.Fit(word, menu.Look), name + " " + word.Id + ": " + word.Text);
            }
        }
    }
}
