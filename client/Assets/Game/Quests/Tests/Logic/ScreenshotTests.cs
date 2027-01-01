using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Quests.Tests
{
    /// <summary>Where things stand on the glass, against the measures of the recording: README.md.</summary>
    public sealed class ScreenshotTests
    {
        /// <summary>Page, part, then left, right, top and bottom on a glass 1871 high without a rim, as in docs/REFERENCE_TOUR.md.</summary>
        private static readonly (string Page, string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] Table =
        {
            ("list", "Stage/s2_4", 20, 1060, 395, 641, false),
            ("list", "Look/s2_4", 916, 1046, 415, 545, false),
            ("chapter", "Title", 225, 855, 50, 140, false),
            ("chapter", "Place/1", 57, 1028, 255, 489, false),
            ("chapter", "Place/2", 57, 1028, 528, 762, false),
            ("map", "Larger", 26, 122, 1410, 1506, true),
            ("map", "Smaller", 26, 122, 1512, 1608, true),
            ("exploring", "Pages/events", 4, 268, 236, 332, false),
            ("exploring", "Event/ev_market_01", 57, 1028, 372, 606, false),
            ("mode", "Alone", 57, 500, 380, 1140, false),
            ("mode", "Together", 580, 1023, 380, 1140, false),
            ("prepare", "Look", 700, 824, 230, 354, false),
            ("prepare", "Equipment", 390, 687, 836, 1126, false),
            ("prepare", "Keep", 720, 1060, 986, 1112, false),
            ("prepare", MenuFrame.Main, 300, 780, 1523, 1655, true),
            ("prepare", "Auto", 826, 958, 1523, 1655, true),
            ("energy", "Row/refill", 70, 1010, 290, 526, false),
            ("energy", "Close", 405, 675, 1610, 1722, true),
        };

        /// <summary>The reference shows these pages with as many rows as fit. While there are only a few, what stands above them is larger and they are higher (T-273): never smaller, and never further up.</summary>
        private static readonly HashSet<string> Short = new HashSet<string> { "list", "exploring", "energy", "chapter" };

        /// <summary>Holds the places and writes the pieces for the preview, on a tall phone, a small one and a tablet.</summary>
        [Test]
        public void Places()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = new PaperMenu(glass, Everything());
                var calls = new QuestCalls(menu.Player, PaperMenu.Config);
                menu.Player.Energy.Points = 100;
                menu.Start();
                void Look(string page, string? step = null)
                {
                    if (step != null) Assert.IsTrue(menu.Tap(step), step + " on " + name);
                    menu.Pass(1000);
                    menu.WritePieces("Quests-" + page, name);
                    var side = (glass.Width - 1080) / 2;
                    foreach (var (_, id, left, right, top, bottom, foot) in Table.Where(t => t.Page == page))
                    {
                        var box = menu.Place(id);
                        var down = foot ? glass.Height - glass.Below - 1871 : glass.Above;
                        if (Short.Contains(page) && !foot)
                        {
                            Assert.IsTrue(Math.Abs(left + side - box.X) < 8 && Math.Abs(right + side - box.Right) < 8 && box.Y > top + down - 8 && box.Height > bottom - top - 8, page + " " + id + " on " + name + ": " + box.Y + " " + box.Height);
                            continue;
                        }
                        Assert.IsTrue(Math.Abs(left + side - box.X) < 8 && Math.Abs(right + side - box.Right) < 8 && Math.Abs(top + down - box.Y) < 8 && Math.Abs(bottom + down - box.Bottom) < 8,
                            page + " " + id + " on " + name + ": " + (box.X - side) + " " + (box.Right - side) + " " + (box.Y - down) + " " + (box.Bottom - down));
                    }
                }
                void Go(string place)
                {
                    menu.Pass(1000);
                    Assert.IsTrue(menu.Desk.Go(place), place);
                }
                Go("Quests");
                Look("list");
                Look("details", "Look/s2_4");
                menu.Tap("Close");
                menu.Pass(1000);
                Look("prepare", "Stage/s2_4");
                // No hole: from under the team down to Battle, as high as this phone has room.
                Assert.That(menu.Place("Band").Y - menu.Place("Equipment").Bottom, Is.InRange(0f, 40f), name);
                Assert.That(menu.Place(MenuFrame.Main).Y - menu.Place("Band").Bottom, Is.InRange(0f, 80f), name);
                foreach (var id in new[] { "Foe", "Weak/0", "MadeFor", "Strength", "Cost" })
                    Assert.IsTrue(menu.Place(id).Y > menu.Place("Band").Y && menu.Place(id).Bottom < menu.Place("Band").Bottom, id + " lies in the band on " + name);
                Look("keep", "Keep");
                Assert.IsTrue(menu.Tap("Go/next"));
                Look("keep-next");
                menu.Tap("Close");
                menu.Pass(1000);
                // The longest names there are, in two lines.
                Assert.IsTrue(menu.Desk.Open(new ByItselfPopUp("h2_1", "h2_1", (_, _, _) => { })));
                Look("keep-hard");
                menu.Tap("Close");
                menu.Pass(1000);
                menu.Player.Energy.Points = 1;
                menu.Desk.Refresh();
                Look("energy", MenuFrame.Main);
                menu.Tap("Close");
                menu.Pass(1000);
                menu.Player.Energy.Points = 100;
                menu.Desk.Refresh();
                calls.Battle = QuestCalls.Make(PaperMenu.Config, new Contracts.StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, menu.Player.Units, 6);
                Look("open", MenuFrame.Main);
                menu.Tap("Close");
                menu.Pass(1000);
                menu.Tap("Back");
                Look("list2");
                Look("chapter", "Back");
                Look("map", "Places/World");
                Look("map-large", "Larger");
                Look("chapter1", "Chapter/1");
                Look("list-hard", "Place/1");
                Go("Exploring");
                Look("exploring");
                // The calendar as it is, with names; the page before has one that nobody knows.
                calls.Events[1].Id = "ev_root_01";
                calls.Events[1].Currency = "root_acorn";
                calls.Events[0].Id = "ev_rope_01";
                calls.Events[0].Currency = "rope_strand";
                menu.Desk.Go("World");
                Go("Exploring");
                Look("calendar");
                (calls.Events[0].Id, calls.Events[0].Currency, calls.Events[1].Id, calls.Events[1].Currency) = ("ev_market_01", "market_bell", "ev_test", "market_bell");
                menu.Desk.Go("World");
                Go("Exploring");
                menu.Pass(1000);
                Look("giants", "Pages/giants");
                Look("material", "Pages/material");
                Look("training", "Pages/training");
                menu.Tap("Pages/events");
                menu.Pass(1000);
                Look("event", "Event/ev_test");
                Look("mode", "Stage/" + QuestCalls.Giant);
                Look("prepare-boss", "Alone");
                Look("details-boss", "Look");
                menu.Tap("Close");
                menu.Pass(1000);
                // A boss of the story stands at his place, and this player has not enough energy for him.
                menu.Player.Energy.Points = 1;
                menu.Desk.Refresh();
                Assert.IsTrue(menu.Desk.Go(new PreparePage("h3_10")));
                Look("prepare-story");
                Assert.IsTrue(menu.Has("Foe/Face") && menu.Has("Short"), name);
                Assert.IsTrue(menu.Desk.Open(new StagePopUp("h3_10")));
                Look("details-story");
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/Quests-map")));
        }

        /// <summary>As it will be when the others have brought their places.</summary>
        public static MenuPlace[] Everything() => QuestPlaces.All()
            .Concat(MenuFrame.Tabs.Concat(MenuFrame.QuestPlaces).Append(QuestPlaces.Columns).Append(QuestPlaces.Room).Append("Missions").Append("Raid").Distinct().Where(id => id != MenuFrame.Home && QuestPlaces.All().All(p => p.Id != id)).Select(id => new MenuPlace(id, _ => { }))).ToArray();
    }
}
