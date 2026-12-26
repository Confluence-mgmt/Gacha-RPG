using System;
using System.IO;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Units.Tests
{
    /// <summary>Where the parts stand, against the seconds of the recording in README.md, and pieces for a picture without Unity.</summary>
    public sealed class UnitPreviewTests
    {
        /// <summary>A box with many units, one of them with a duplicate.</summary>
        internal static void Many(FakePlayer player)
        {
            player.WithUnits().WithGear().WithItems();
            var kinds = new[] { "u01", "u02", "u04", "u05", "u06" };
            for (var i = 0; i < 60; i++) player.Units.Add(new UnitInfo { Id = 1000 + i, Unit = kinds[i % 5], Tier = i % 5, Level = 5 + i % 40, Luck = 5, Breaks = i % 5, Locked = i % 7 == 0 });
            player.Wears(101, 0, 301);
            player.Wears(101, 1, 305);
            player.Wallet["boost_hp"] = 40;
            player.Teams.Add(new TeamInfo { Number = 3, Units = new long[] { 105, 1004, 1002, 1001 } });
        }

        /// <summary>Everything that a tab of the frame leads to, so that the tabs are all there.</summary>
        private static MenuPlace[] Places() => UnitPlaces.All()
            .Concat(MenuFrame.Tabs.Append(UnitPlaces.Columns).Append("Items").Where(t => t != UnitPlaces.Tab && t != MenuFrame.Home).Select(t => new MenuPlace(t, _ => { }))).ToArray();

        /// <summary>For our own eyes, on a machine without Unity (README.md): client/Build is not in the repo.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Places());
                Many(menu.Player);
                menu.Start();
                void Shot(string screen, float after = 1000)
                {
                    menu.Pass(after);
                    menu.WritePieces(screen, name);
                }
                menu.Tap("Tabs/Units");
                Shot("Units-team");
                menu.Tap("Keep");
                Shot("Units-teams", 500);
                menu.Tap("Close");
                menu.Pass(300);
                menu.Tap("Units_list");
                Shot("Units-list");
                menu.Tap("Filter");
                Shot("Units-filter", 400);
                menu.Tap("Order");
                Shot("Units-order", 400);
                menu.Tap("Close");
                menu.Pass(300);
                menu.Tap("Filter");
                menu.Tap("Card/0");
                Shot("Unit");
                menu.Tap("Back");
                menu.Pass(1000);
                menu.Tap("Back");
                menu.Pass(1000);
                menu.Tap("Units_enhance");
                menu.Pass(1000);
                menu.Tap("Card/1");
                menu.Pass(1000);
                menu.Tap("Place/0");
                menu.Pass(1000);
                menu.Tap("Card/0");
                menu.Tap("Ten");
                Shot("Unit-material", 300);
                menu.Tap("Main");
                Shot("Unit-enhance");
                menu.Tap("Main");
                Shot("Unit-light", 600);
                Shot("Unit-word", 1300);
                Shot("Unit-says", 1600);
                menu.Pass(8000);
                menu.Tap("Back");
                menu.Pass(1000);
                menu.Tap("Back");
                menu.Pass(1000);
                menu.Tap("Units_evolve");
                menu.Pass(1000);
                menu.Tap("Card/2");
                Shot("Unit-evolve");
                menu.Tap("Back");
                menu.Pass(1000);
                menu.Tap("Back");
                menu.Pass(1000);
                menu.Tap("Units_break");
                menu.Pass(1000);
                menu.Tap("Card/2");
                menu.Pass(1000);
                menu.Tap("Fill");
                Shot("Unit-break", 300);
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/Units-team")));
        }
    }
}
