using System.IO;
using System.Linq;
using Game.Menu;
using Game.Menu.Tests;
using Game.Units;
using Game.Units.Tests;
using NUnit.Framework;

namespace Game.Equip.Tests
{
    /// <summary>Where the parts stand, against the seconds of the recording in Units/README.md, and pieces for a picture without Unity.</summary>
    public sealed class EquipPreviewTests
    {
        /// <summary>As UnitPreviewTests.Table, from second 317, but all of it stands on the buttons and these lower, so that no weapon stands over the title (T-245).</summary>
        public static readonly (string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] Table =
        {
            ("Member/0", 11, 270, 504, 855, true),
            ("Column/0", 11, 274, 865, 1497, true),
            ("Slot/0/0", 22, 261, 1056, 1195, true),
            ("Slot/0/1", 22, 261, 1200, 1339, true),
            ("Slot/0/2", 22, 261, 1344, 1483, true),
            ("Finish", 349, 731, 1512, 1641, true),
        };

        private static MenuPlace[] Places() => UnitPlaces.All().Concat(EquipPlaces.All())
            .Concat(new[] { "Shop", "Summon", "Menu", "Items", "Missions" }.Select(t => new MenuPlace(t, _ => { }))).ToArray();

        [Test]
        public void TheColumnsStandAsInTheTable()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Places());
                UnitPreviewTests.Many(menu.Player);
                menu.Start();
                menu.Desk.Go(UnitPlaces.Columns, 1);
                menu.Pass(1000);
                UnitPreviewTests.Compare(menu, name, glass, Table);
                // The figures stand with their feet at the lower edge of a file of 416. The longest thing in any of them is a spear of 400.
                var feet = menu.Pieces.Single(p => p.Id == "Member/0/Figure").Box.Bottom;
                Assert.Less(menu.Place("Title").Bottom, feet - 400, name + ": no weapon stands over the title");
                Assert.Less(menu.Place("Column/0").Bottom, menu.Place("Finish").Y, name);
                Assert.AreEqual(267, menu.Place("Slot/1/0").X - menu.Place("Slot/0/0").X, 4, name);
            }
        }

        /// <summary>T-225: places that nothing fits yet, and what opens them.</summary>
        [Test]
        public void LockedPlaces()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Places());
                UnitPreviewTests.Many(menu.Player);
                foreach (var unit in menu.Player.Units.Where(u => u.Id < 200)) (unit.Tier, unit.Breaks) = (2, unit.Id == 102 ? 2 : 0);
                menu.Start();
                menu.Desk.Go(UnitPlaces.Columns, 1);
                menu.Pass(1000);
                menu.WritePieces("Equip-columns-locked", name);
                Assert.IsTrue(menu.Tap("Slot/0/2"));
                menu.Pass(500);
                menu.WritePieces("Equip-columns-lock-says", name);
            }
        }

        /// <summary>For our own eyes, on a machine without Unity: client/Build is not in the repo.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Places());
                UnitPreviewTests.Many(menu.Player);
                menu.Player.Wallet["enhance_small"] = 60;
                menu.Player.Wallet["stone_physical"] = 3;
                menu.Start();
                void Shot(string screen, params string[] taps)
                {
                    foreach (var tap in taps)
                    {
                        Assert.IsTrue(menu.Tap(tap), screen + ": " + tap);
                        menu.Pass(1000);
                    }
                    menu.WritePieces(screen, name);
                }
                Shot("Equip", "Tabs/Equip");
                Shot("Equip-columns", "Columns");
                Shot("Equip-wear", "Slot/0/0", "Card/1");
                menu.Desk.Go(EquipPlaces.List);
                menu.Pass(1000);
                Shot("Equip-list");
                Shot("Item-one", "Card/0");
                menu.Desk.Go(EquipPlaces.Enhance);
                menu.Pass(1000);
                Shot("Item-enhance", "Card/0", "More");
                menu.Desk.Go(EquipPlaces.Break);
                menu.Pass(1000);
                Shot("Item-break", "Card/0", "Fill");
                menu.Desk.Go(EquipPlaces.Sell);
                menu.Pass(1000);
                Shot("Sell", "Card/2", "Card/3");
                Shot("Sell-ask", "Main");
                menu.Tap("Close");
                menu.Pass(500);
                foreach (var item in new[] { "eq_yoke_hammer", "eq_storm_glass", "eq_mending_chime", "eq_warding_bell", "eq_tuning_fork", "eq_cracked_mirror" })
                {
                    var id = 900 + menu.Player.Items.Count;
                    menu.Player.Items.Add(new Game.Contracts.ItemInfo { Id = id, Item = item, Level = 10 });
                    menu.Desk.Player.Take(menu.Player.Items.Last());
                    menu.Desk.Go(new ItemPage(id));
                    menu.Pass(1000);
                    Shot("Item-" + item);
                }
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/Equip")));
        }
    }
}
