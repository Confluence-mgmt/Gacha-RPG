using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Menu.Tests
{
    public sealed class MenuFrameTests
    {
        /// <summary>docs/REFERENCE_TOUR.md, "On every menu screen": left, right, top, bottom, on a glass 1871 high without a rim.</summary>
        private static readonly (string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] Table =
        {
            ("Top", 0, 1080, 0, 225, false),
            ("Top/Name", 30, 425, 38, 88, false),
            ("Top/Gold", 625, 895, 38, 88, false),
            ("Top/Crystals", 905, 1065, 38, 88, false),
            ("Top/Rank", 5, 415, 120, 200, false),
            ("Top/Emblem", 415, 660, 10, 230, false),
            ("Top/Energy", 650, 1065, 120, 200, false),
            ("Title", 0, 640, 255, 337, false),
            ("Back", 17, 220, 1548, 1648, true),
            ("Main", 300, 780, 1523, 1655, true),
            ("Tabs/Home", 0, 180, 1680, 1871, true),
            ("Tabs/Units", 180, 360, 1680, 1871, true),
            ("Tabs/Equip", 360, 540, 1680, 1871, true),
            ("Tabs/Shop", 540, 720, 1680, 1871, true),
            ("Tabs/Summon", 720, 900, 1680, 1871, true),
            ("Tabs/Menu", 900, 1080, 1680, 1871, true),
        };

        [Test]
        public void OneFrame()
        {
            using var menu = new PaperMenu(MenuFrame.Tabs.Skip(1).Select(t => new MenuPlace(t, () => new Page(t))).ToArray());
            menu.Start();
            var frames = menu.Opened.Count(l => l.Name == "frame");
            Assert.AreEqual(1, frames);
            string Where() => string.Join("\n", Table.Where(t => t.Id != "Title" && t.Id != "Back" && t.Id != "Main").Select(t => t.Id + menu.Place(t.Id)));
            var before = Where();
            foreach (var tab in MenuFrame.Tabs.Skip(1))
            {
                menu.Tap("Tabs/" + tab);
                for (var i = 0; i < 40; i++)
                {
                    menu.Pass(PaperMenu.Picture);
                    Assert.AreEqual(before, Where(), "the frame stands still while pages change");
                }
                Assert.AreEqual(tab, menu.Part("Title").Text);
                foreach (var part in Table) Assert.AreEqual(1, menu.Ids.Count(i => i == part.Id), part.Id);
                Assert.AreEqual("Do " + tab, menu.Part("Main").Text);
            }
            Assert.AreEqual(frames, menu.Opened.Count(l => l.Name == "frame"), "it was built once for all of them");
        }

        /// <summary>The ribbon behind a title has the color of its kind of page, as look.json says it, and a page that it does not know is calm.</summary>
        [Test]
        public void ATitleHasTheColorOfItsPage()
        {
            using var menu = new PaperMenu(new MenuPlace("Units", () => new UnitsPage()), new MenuPlace("Shop", () => new ShopPage()), new MenuPlace("Menu", () => new Page("Menu")));
            menu.Start();
            foreach (var (tab, hue) in new[] { ("Units", "hue_units"), ("Shop", "hue_shop"), ("Menu", null) })
            {
                menu.Tap("Tabs/" + tab);
                menu.Pass(1000);
                Assert.AreEqual(hue, menu.Part("Title").Tint, tab);
                if (hue != null) Assert.AreEqual("title-" + hue, menu.Pieces.Single(p => p.Id == "Title").Picture, tab);
            }
        }

        // Only their names count: they stand under "page" in look.json.
        private sealed class UnitsPage : MenuPage
        {
            public override string Title => "Units";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

        private sealed class ShopPage : MenuPage
        {
            public override string Title => "Shop";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

        [Test]
        public void PlacesOfTheTable()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, MenuFrame.Tabs.Skip(1).Select(t => new MenuPlace(t, () => new Page(t))).ToArray());
                menu.Start();
                menu.Tap("Tabs/Units");
                menu.Pass(1000);
                var side = (glass.Width - 1080) / 2;
                foreach (var (id, left, right, top, bottom, foot) in Table)
                {
                    var box = menu.Place(id);
                    // From the edge of what is ours: at the top that of the table, at the foot 1871 is where the phone ends.
                    var down = foot ? glass.Height - glass.Below - 1871 : glass.Above;
                    if (id != "Top") Assert.AreEqual(left + side, box.X, 8, name + " left of " + id);
                    if (id != "Top") Assert.AreEqual(right + side, box.Right, 8, name + " right of " + id);
                    if (id == "Top") Assert.AreEqual((0f, glass.Width), (box.X, box.Width), name);
                    if (id != "Top") Assert.AreEqual(top + down, box.Y, 8, name + " top of " + id);
                    Assert.AreEqual(bottom + down, box.Bottom, 13, name + " bottom of " + id);
                }
            }
        }

        /// <summary>The list ends above Back, so Back never lies on a row, and the last one comes out whole (T-206).</summary>
        [Test]
        public void ALongListEndsAboveBack()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, new MenuPlace("Units", () => new Page("Units") { Rows = 20 }));
                menu.Start();
                menu.Tap("Tabs/Units");
                menu.Pass(1000);
                var row = menu.Pieces.First(p => p.Id == "Row 1");
                // It ends with a whole row, at most one row away from Back (ruling of 1 January 2027 on lists).
                var end = row.Window!.Value.Bottom;
                Assert.That(end, Is.LessThan(menu.Place("Back").Y).And.GreaterThan(menu.Place("Back").Y - 45 - (menu.Place("Row 2").Y - menu.Place("Row 1").Y)), name);
                Assert.IsTrue(Enumerable.Range(1, 20).Select(i => menu.Place("Row " + i)).All(r => r.Y >= end - 3 || r.Bottom <= end + 3), name + ": a row is cut");
                menu.Scroll(100_000);
                var last = menu.Place("Row 20").Bottom - menu.ListAt;
                Assert.That(last, Is.LessThan(menu.Place("Back").Y), name);
            }
        }

        /// <summary>Nobody else draws a bar, a tab or Back: then there would be two of them, and one day they would differ.</summary>
        [Test]
        public void NobodyBuildsAFrameOfHisOwn()
        {
            var game = Path.Combine(PaperMenu.Repo, "client/Assets/Game");
            foreach (var file in Directory.GetFiles(game, "*.cs", SearchOption.AllDirectories).Select(f => f.Replace('\\', '/')))
            {
                if (file.Contains("/UiKit/") || file.Contains("/Tests/") || file.EndsWith("/Menu/Logic/MenuFrame.cs") || file.EndsWith("/Menu/Logic/TopBar.cs")) continue;
                var code = File.ReadAllText(file);
                foreach (var part in new[] { "\"top-bar\"", "\"bottom-bar\"", "\"title-plate\"" }) StringAssert.DoesNotContain(part, code, file);
            }
        }

        private sealed class Page : MenuPage
        {
            public Page(string title) => Title = title;
            public int Rows { get; set; } = 3;
            public override string? Title { get; }
            public override string? Main => "Do " + Title;

            public override IEnumerable<Element> Parts() => Enumerable.Range(1, Rows).Select(i => Make.Part("Row " + i, "list-row", "list", 20, 512 + 200 * (i - 1), 1040, 180, e => e.Text = "row"));
        }
    }
}
