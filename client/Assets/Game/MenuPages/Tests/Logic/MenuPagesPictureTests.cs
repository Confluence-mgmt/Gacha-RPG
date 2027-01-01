using System;
using System.Linq;
using Game.Comfort;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.ShopScreens.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.MenuPages.Tests
{
    /// <summary>Where the pages of the menu stand, against README.md in ShopScreens, and their pieces for the preview.</summary>
    public sealed class MenuPagesPictureTests
    {
        private Func<ComfortSettings>? _before;
        private System.Func<string?>? _build;

        [SetUp]
        public void OwnSettings()
        {
            var settings = new ComfortSettings(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"), "comfort.json"), _ => { });
            // The page shows what it is drawn with.
            (settings.TextSize, settings.ElementShapes) = (KitFiles.LetterScale > 1 ? TextSize.VeryLarge : TextSize.Normal, KitFiles.ElementShapes);
            (_before, OptionsPage.Settings) = (OptionsPage.Settings, () => settings);
            (OptionsPage.CutIns, LicencesPage.Read) = (new PaperCutIns(), LicenceFiles.Read);
            _build = OptionsPage.Build;
            if (_build?.Invoke() == null) OptionsPage.Build = () => "v0.1.0 · 1a2b3c4d · #12";
        }

        [TearDown]
        public void RealSettings() => (OptionsPage.Settings, OptionsPage.CutIns, LicencesPage.Read, OptionsPage.Build) = (_before, null, null, _build);

        /// <summary>Left, right, top, bottom on a glass 1871 high without a rim.</summary>
        internal static readonly (string Id, float Left, float Right, float Top, float Bottom)[] Table =
        {
            ("Column/Player", 188, 892, 423, 589),
            ("Column/Friends", 188, 892, 613, 779),
            ("Column/Help", 188, 892, 803, 969),
            ("Column/Options", 188, 892, 993, 1159),
            ("Column/AutoSell", 188, 892, 1183, 1349),
            ("Column/LoginRewards", 188, 892, 1373, 1539),
        };

        [Test]
        public void TheColumnStandsAsInTheTable()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass, out _, out _);
                menu.Tap("Tabs/Menu");
                menu.Pass(1000);
                PictureTable.Holds(menu, glass, name, Table);
            }
        }

        /// <summary>The sign of the day that can be claimed hangs over its upper edge, and must not reach the day above (run 52004880640).</summary>
        [Test]
        public void TheTickStaysInItsDay()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass, out _, out _);
                menu.Desk.Go("LoginRewards");
                menu.Pass(1000);
                var ticks = menu.Pieces.Where(p => p.Id.StartsWith("Day/", StringComparison.Ordinal) && p.Id.EndsWith("/Tick", StringComparison.Ordinal)).ToArray();
                Assert.AreEqual(2, ticks.Length);
                foreach (var tick in ticks)
                {
                    var own = tick.Id[..^"/Tick".Length];
                    foreach (var day in menu.Ids.Where(i => i.StartsWith("Day/", StringComparison.Ordinal) && i.Split('/').Length == 3 && i != own).Select(i => menu.Pieces.First(p => p.Id == i).Box))
                        Assert.IsFalse(tick.Box.X < day.Right && day.X < tick.Box.Right && tick.Box.Y < day.Bottom && day.Y < tick.Box.Bottom, name + ": " + tick.Id);
                }
            }
        }

        /// <summary>The main button stands in the middle: a list that runs on under it as it does under Back shows rows cut in half (run 51968749000).</summary>
        [Test]
        public void NoListRunsUnderAMainButton()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass, out _, out _);
                var seen = "";
                foreach (var place in MenuPagesPlaces.All().Select(p => p.Id))
                {
                    menu.Desk.Go(place);
                    menu.Pass(1000);
                    if (!menu.Has("Main") || menu.Pieces.LastOrDefault(p => p.Window != null && !p.Id.StartsWith("Column/", StringComparison.Ordinal)) is not { } row) continue;
                    seen += place + " ";
                    Assert.LessOrEqual(row.Window!.Value.Bottom, menu.Place("Main").Y, name + ": " + place);
                    // Or it ends with a whole row: then the next one, which has no room, begins right there.
                    var end = row.Window!.Value.Bottom;
                    Assert.IsTrue(end > menu.Place("Main").Y - 40 || menu.Pieces.Where(p => p.Window != null && p.Part != null).All(p => p.Box.Y >= end - 3 || p.Box.Bottom <= end + 3), name + ": " + place);
                }
                Assert.AreEqual("Friends Guild LoginRewards", string.Join(" ", seen.Trim().Split(' ').OrderBy(s => s, StringComparer.Ordinal)), name);
            }
        }

        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass, out _, out var social);
                void Show(string place, string? as_ = null, params string[] taps)
                {
                    menu.Desk.Go(place);
                    menu.Pass(1000);
                    foreach (var tap in taps)
                    {
                        Assert.IsTrue(menu.Tap(tap), tap);
                        menu.Pass(1000);
                    }
                    menu.WritePieces("Menu-" + (as_ ?? place), name);
                    while (menu.Tap("Close")) menu.Pass(500);
                }
                social.Found[0].About = string.Concat(Enumerable.Repeat("We play in the evening together ", 7)).Substring(0, 200);
                foreach (var place in MenuPagesPlaces.All().Select(p => p.Id)) Show(place);
                Show("Licences", "Licence", "Licence/0");
                Show("Guild", "GuildAsk", "Guild/0");
                Show("Friends", "Friend", "Person/0");
                Show("Friends", "AddFriend", "Main");
                using (var phone = new PaperWindow())
                {
                    Show("PersonalData", "PersonalDataFile", "Export");
                    phone.Ends(HandOver.WindowSays.Kept);
                }
                Show("PersonalData", "Deletion", "Delete");
                Show("PersonalData", "DeletionSure", "Delete", "Now");
                social.In(SocialCalls.Guild("Night Lanterns", false, 3), GuildPlace.Leader, SocialCalls.Member(555555, GuildPlace.Officer), SocialCalls.Member(4242, GuildPlace.Member));
                social.Mine!.Asking = new[] { new GuildAskingInfo { Id = Guid.NewGuid(), Tag = 777777, Rank = 20 } };
                social.Mine!.Info.About = string.Concat(Enumerable.Repeat("We play in the evening together ", 7)).Substring(0, 200);
                Show("Guild", "GuildMembers");
                Show("Guild", "GuildGoal", "Lists/goal");
                Show("Guild", "GuildEdit", "Edit");
                menu.Desk.Open(new AgePopUp(_ => { }));
                menu.Pass(1000);
                menu.WritePieces("Menu-Age", name);
            }
        }

        private static PaperMenu Open(Glass glass, out MenuCalls calls, out SocialCalls social)
        {
            var menu = new PaperMenu(glass, MenuPagesPlaces.All().Append(new MenuPlace("Join", _ => { })).ToArray());
            calls = menu.Player.WithMenuPages();
            social = menu.Player.WithSocial();
            menu.Start();
            return menu;
        }
    }
}
