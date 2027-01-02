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
        public static void Many(FakePlayer player)
        {
            player.WithUnits().WithGear().WithItems();
            var kinds = new[] { "u01", "u02", "u04", "u05", "u08" };
            for (var i = 0; i < 60; i++) player.Units.Add(new UnitInfo { Id = 1000 + i, Unit = kinds[i % 5], Tier = i % 5, Level = 5 + i % 40, Luck = 5, Breaks = i % 5, Locked = i % 7 == 0 });
            player.Wears(101, 0, 301);
            player.Wears(101, 1, 305);
            player.Wallet["boost_hp"] = 40;
            player.Teams.Add(new TeamInfo { Number = 3, Units = new long[] { 105, 1004, 1002, 1001 } });
        }

        /// <summary>Everything that a tab of the frame leads to, so that the tabs are all there.</summary>
        private static MenuPlace[] Places() => UnitPlaces.All()
            .Concat(MenuFrame.Tabs.Append(UnitPlaces.Columns).Append(UnitPlaces.Sell).Append("Items").Where(t => t != UnitPlaces.Tab && t != MenuFrame.Home).Select(t => new MenuPlace(t, _ => { }))).ToArray();

        /// <summary>Left, right, top, bottom on a glass 1871 high without a rim, from docs/REFERENCE_TOUR.md. The same in Unity: UnitsSceneTests.cs.</summary>
        public static readonly (string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] Table =
        {
            ("Columns", 390, 687, 836, 1127, true),
            ("Units_enhance", 35, 524, 1131, 1307, true),
            ("Units_evolve", 560, 1049, 1131, 1307, true),
            ("Units_break", 35, 524, 1335, 1512, true),
            ("Units_list", 560, 1049, 1335, 1512, true),
            ("Items", 40, 317, 1543, 1651, true),
        };

        [Test]
        public void TheTabStandsAsInTheTable()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Places());
                Many(menu.Player);
                menu.Start();
                menu.Tap("Tabs/Units");
                menu.Pass(1000);
                Compare(menu, name, glass, Table);
                for (var i = 0; i < 3; i++) Assert.AreEqual(271, menu.Place("Member/1/" + (i + 1)).X - menu.Place("Member/1/" + i).X, 5, name);
            }
        }

        public static void Compare(PaperMenu menu, string name, Glass glass, (string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] table)
        {
            var side = (glass.Width - 1080) / 2;
            foreach (var (id, left, right, top, bottom, foot) in table)
            {
                var box = menu.Place(id);
                var down = foot ? glass.Height - glass.Below - 1871 : glass.Above;
                Assert.AreEqual(left + side, box.X, 8.01f, name + " left of " + id);
                Assert.AreEqual(right + side, box.Right, 8.01f, name + " right of " + id);
                Assert.AreEqual(top + down, box.Y, 8.01f, name + " top of " + id);
                Assert.AreEqual(bottom + down, box.Bottom, 8.01f, name + " bottom of " + id);
            }
        }

        /// <summary>T-216: each in the shape of his picture (1050 x 1694, and Tamsin's shadow 720 x 864), on the ground, and right of the values, so that no flame lies behind a number.</summary>
        [Test]
        public void EachHeroStandsBesideTheValues()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var unit in HeroArt.Painted.Append("u06").Where(u => PaperMenu.Config.Tables.UnitTable.TryFindById(u, out _)))
                {
                    using var menu = new PaperMenu(glass, Places());
                    Many(menu.Player);
                    menu.Player.Units.Single(u => u.Id == 101).Unit = unit;
                    menu.Start();
                    menu.Tap("Tabs/Units");
                    menu.Pass(1000);
                    menu.Tap("Units_list");
                    menu.Pass(1000);
                    menu.Desk.Go(new UnitPage(101, new long[] { 101, 102, 104 })); // with the arrows, as from the list
                    menu.Pass(1000);
                    menu.WritePieces("Unit-" + unit, name);
                    var picture = menu.Place("Picture/101");
                    var ground = menu.Place("Ground");
                    Assert.AreEqual(unit == "u06" ? 720 / 864f : 1050 / 1694f, picture.Width / picture.Height, .003f, name + " " + unit);
                    Assert.AreEqual(ground.Y + HeroArt.FootLine * ground.Height, unit == "u06" ? picture.Bottom : picture.Y + HeroArt.FootLine * picture.Height, unit == "u06" ? 14 : 1f, name + " " + unit); // the shadow has a frame of its own, and stands a little further back on the stone of a short glass
                    // A finger that turns him does not take what the arrows beside him are for (T-279).
                    var turns = menu.Pieces.Single(p => p.Id == "Picture/101").Hit!.Value;
                    // And it is felt at the same height of him on each glass.
                    Assert.AreEqual(414 / 1050f, (turns.Y - ground.Y) / ground.Height, .04f, name + " " + unit + ": where the finger that turns him is felt");
                    foreach (var arrow in new[] { "Before", "Next" })
                    {
                        var hit = menu.Pieces.Single(p => p.Id == arrow).Hit!.Value;
                        Assert.IsTrue(turns.X >= hit.Right || turns.Right <= hit.X || turns.Y >= hit.Bottom || turns.Bottom <= hit.Y, name + " " + unit + ": " + arrow + " under the finger that turns him");
                    }
                    // He is there to be seen, from head to foot: no box lies over his feet, and the edge of the glass cuts neither him nor his ground (T-245).
                    Assert.IsTrue(ground.X >= 0 && ground.Right <= menu.Width && picture.X >= 0 && picture.Right <= menu.Width + (unit == "u06" ? 40 : 0), name + " " + unit + ": within the glass"); // the frame of the shadow has clear sides
                    foreach (var box in menu.Ids.Where(id => id.StartsWith("Passive/", StringComparison.Ordinal) || id.StartsWith("Worn", StringComparison.Ordinal) || id.StartsWith("Arts", StringComparison.Ordinal)))
                        Assert.That(menu.Place(box).Y, Is.GreaterThanOrEqualTo(ground.Bottom), name + " " + unit + ": " + box + " lies over his feet");
                    // The head of a painting lies in its middle half: no panel reaches there.
                    Assert.That(menu.Place("Values").Right, Is.LessThan(picture.X + .25f * picture.Width), name + " " + unit + ": the values stand beside his head");
                    foreach (var i in new[] { 0, 1, 2 })
                        Assert.That(menu.Place("Value/" + i + "/Worn").Right, Is.LessThanOrEqualTo(picture.X + (unit == "u06" ? 56 / 720f : 30 / 1050f) * picture.Width + 3), name + " " + unit);
                }
        }

        /// <summary>However high a phone is: the glass cuts nothing of him or his ground, and the finger that turns him does not reach the arrows (T-279, review of cc6323ae).</summary>
        [Test]
        public void HeStandsWholeOnEveryHeight([Values("u01", "u06")] string unit)
        {
            for (var high = 2340; high <= 2640; high += 20)
            {
                using var menu = new PaperMenu(new Glass(1080, high, 90, 60), Places());
                Many(menu.Player);
                menu.Player.Units.Single(u => u.Id == 101).Unit = unit;
                menu.Start();
                menu.Desk.Go(new UnitPage(101, new long[] { 101, 102, 104 }));
                menu.Pass(1000);
                var (ground, turns) = (menu.Place("Ground"), menu.Pieces.Single(p => p.Id == "Picture/101").Hit!.Value);
                Assert.IsTrue(ground.X >= 0 && ground.Right <= menu.Width && ground.Bottom <= menu.Place("Passive/0").Y, high + ": " + ground);
                foreach (var arrow in new[] { "Before", "Next" })
                {
                    var hit = menu.Pieces.Single(p => p.Id == arrow).Hit!.Value;
                    Assert.IsTrue(turns.X >= hit.Right || turns.Right <= hit.X || turns.Y >= hit.Bottom || turns.Bottom <= hit.Y, high + ": " + arrow + " under the finger that turns him, " + turns);
                }
            }
        }

        /// <summary>T-218: the strip in each of its colors, with every figure on its platform, and a team that is empty. The second one has the largest weapons beside each other.</summary>
        [Test]
        public void TeamsOfEveryColor()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var (screen, tier, units) in new[] { ("water", 3, new[] { "u02", "u08", "u03", "u14" }), ("earth", 2, new[] { "u07", "u10", "u14", "u04" }), ("light", 1, new[] { "u14", "u05", "", "u01" }), ("dark", 3, new[] { "u15", "u03", "u08", "u10" }), ("ascended", 4, new[] { "u01", "u15", "u07", "u05" }), ("empty", 0, new string[0]) })
                {
                    using var menu = new PaperMenu(glass, Places());
                    menu.Player.WithUnits();
                    for (var i = 0; i < units.Length; i++) if (units[i] != "") menu.Player.Units.Add(FakePlayer.Unit(120 + i, units[i], i == 0 ? tier : 2, 90 - 7 * i));
                    menu.Player.Teams[0].Units = Enumerable.Range(0, 4).Select(i => i < units.Length && units[i] != "" ? 120L + i : 0).ToArray();
                    menu.Start();
                    menu.Tap("Tabs/Units");
                    menu.Pass(1000);
                    menu.WritePieces("Units-team-" + screen, name);
                }
        }

        /// <summary>T-235: Enhance after a defeat, and the books for the whole team before, meanwhile and after. EveryPage measures them with the largest words too.</summary>
        [Test]
        public void TheBooksOfTheTeam()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Places());
                Many(menu.Player);
                menu.Player.Teams.Single(t => t.Number == 1).Units = new long[] { 101, 102, 105, 104 };
                foreach (var (book, have) in new[] { ("xp_small", 4321), ("xp_big", 120), ("xp_fire", 38), ("xp_water", 27) }) menu.Player.Wallet[book] = have;
                foreach (var unit in menu.Player.Units.Where(u => u.Id < 200)) unit.Level = 30;
                menu.Start();
                void Shot(string screen, float after = 1000)
                {
                    menu.Pass(after);
                    menu.WritePieces(screen, name);
                }
                menu.Desk.Go(EnhancePage.AfterDefeat(104, new long[] { 101, 102, 105, 104 }));
                Shot("Unit-after-defeat");
                menu.Hold = true;
                Assert.IsTrue(menu.Tap(MenuFrame.Main));
                Shot("Unit-books-asked");
                menu.Hold = false;
                Shot("Unit-books");
                Assert.IsNull(menu.Part("Share").Tint);
                menu.Tap("Share");
                Shot("Unit-books-done", 3000);
                menu.Tap("Close");
                Shot("Unit-to-the-battle");
                Assert.AreEqual(PaperMenu.Words.Text(TextIds.ToBattle), menu.Part("Main").Text);
            }
        }

        /// <summary>T-225: several copies at once, a limit that comes later, the lines at the end, and where a material comes from. EveryPage measures them with the largest words too.</summary>
        [Test]
        public void WhatThePagesForGrowingSay()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Places().Append(new MenuPlace("Exploring", _ => { })).ToArray());
                Many(menu.Player);
                menu.Player.WakesAsAtLaunch();
                menu.Player.Wallet["break_stone"] = 0;
                menu.Player.Units.Add(FakePlayer.Unit(120, "u01", 2, 50));
                menu.Player.Units.Add(FakePlayer.Unit(121, "u02", 3, 90));
                menu.Player.Units.Add(FakePlayer.Unit(122, "u05", 2, 70));
                menu.Player.Units.Last().Breaks = 3;
                for (var i = 0; i < 4; i++) menu.Player.Units.Add(FakePlayer.Unit(130 + i, "u01", 2, 1));
                menu.Start();
                void Shot(string screen, MenuPage? page = null, params string[] taps)
                {
                    if (page != null) menu.Desk.Go(page);
                    menu.Pass(1000);
                    foreach (var tap in taps)
                    {
                        Assert.IsTrue(menu.Tap(tap), screen + ": " + tap);
                        menu.Pass(500);
                    }
                    menu.WritePieces(screen, name);
                }
                Shot("Unit-break-later", new BreakPage(120));
                Shot("Unit-break-copies", null, "Fill");
                Shot("Unit-break-copies-asked", null, "Main");
                menu.Tap("Close");
                menu.Pass(300);
                var grown = menu.Player.Units.Single(u => u.Id == 130);
                (grown.Tier, grown.Level, grown.Breaks, grown.BoostHp, grown.BoostAtk, grown.BoostDef) = (3, 40, 2, 100, 50, 50);
                menu.Player.Units.RemoveAll(u => u.Unit == "u01" && u.Id != 101 && u.Id != 120 && u.Id != 130);
                menu.Player.Units.Single(u => u.Id == 101).Locked = true;
                menu.Desk.Refresh();
                menu.Desk.Go(new BreakPage(120));
                menu.Pass(1000);
                menu.Tap("Place/0");
                menu.Pass(1000);
                Assert.IsTrue(menu.Tap(menu.Ids.First(i => i.StartsWith("Card/", System.StringComparison.Ordinal) && i != "Card/End" && menu.Part(i).Text == "Lv 40")));
                menu.Tap("Main");
                menu.Pass(1000);
                Shot("Unit-break-grown-copy-asked", null, "Main");
                menu.Tap("Close");
                Shot("Unit-break-two-left", new BreakPage(122));
                Shot("Unit-highest-level", new EnhancePage(121));
                Shot("Unit-awaken", new EvolvePage(122));
                Shot("Unit-material-from", null, "Place/0");
                menu.Tap("Close");
                Shot("Unit-place-locked", new UnitPage(120));
            }
        }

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
                Shot("Unit-says", 1800);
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
