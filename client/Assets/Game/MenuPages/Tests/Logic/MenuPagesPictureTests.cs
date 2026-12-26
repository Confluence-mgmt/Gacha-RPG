using System;
using System.Linq;
using Game.Comfort;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.ShopScreens.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.MenuPages.Tests
{
    /// <summary>Where the pages of the menu stand, against README.md in ShopScreens, and their pieces for the preview.</summary>
    public sealed class MenuPagesPictureTests
    {
        private Func<ComfortSettings>? _before;

        [SetUp]
        public void OwnSettings()
        {
            var settings = new ComfortSettings(System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N"), "comfort.json"), _ => { });
            (_before, OptionsPage.Settings) = (OptionsPage.Settings, () => settings);
        }

        [TearDown]
        public void RealSettings() => OptionsPage.Settings = _before;

        /// <summary>Left, right, top, bottom on a glass 1871 high without a rim.</summary>
        internal static readonly (string Id, float Left, float Right, float Top, float Bottom)[] Table =
        {
            ("Column/Player", 188, 892, 423, 589),
            ("Column/Friends", 188, 892, 613, 779),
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
                foreach (var place in MenuPagesPlaces.All().Select(p => p.Id).Where(id => id != MenuDesk.GonePlace)) Show(place);
                Show("Guild", "GuildAsk", "Guild/0");
                Show("Friends", "Friend", "Person/0");
                Show("Friends", "AddFriend", "Main");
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
            var menu = new PaperMenu(glass, MenuPagesPlaces.All().ToArray());
            calls = menu.Player.WithMenuPages();
            social = menu.Player.WithSocial();
            menu.Start();
            return menu;
        }
    }
}
