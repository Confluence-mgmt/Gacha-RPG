using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.SummonScreens.Tests
{
    /// <summary>
    /// Where the summon screens stand on the glass, against the measures of docs/REFERENCE_TOUR.md and those in README.md. The same in
    /// Unity: SummonSceneTests.cs.
    /// </summary>
    public sealed class ScreenshotTests
    {
        private string _folder = "";

        /// <summary>Left, right, top, bottom on a glass 1871 high without a rim. The list, then the page of a banner.</summary>
        internal static readonly (string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] List =
        {
            ("Banner/ba_lim", 62, 1028, 455, 895, false),
            ("Banner/ba_std", 35, 1050, 970, 1225, false),
            ("Banner/ba_gear", 35, 1050, 1295, 1550, false),
        };

        internal static readonly (string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] Banner =
        {
            // Counter and Details are larger than in the recording on purpose, for the finger and their words (README.md).
            ("Room", 30, 420, 1145, 1199, true),
            ("Held", 650, 1050, 1145, 1199, true),
            ("Counter", 550, 780, 1233, 1350, true),
            ("Paid", 800, 1050, 1240, 1290, true),
            ("Free", 800, 1050, 1293, 1343, true),
            ("Single", 30, 515, 1391, 1520, true),
            ("Multi", 575, 1055, 1391, 1520, true),
            ("End", 250, 1040, 1562, 1636, true),
            ("Details", 850, 1050, 1534, 1658, true),
        };

        [SetUp]
        public void NewPhone() => _folder = Path.Combine(Path.GetTempPath(), "pulls-" + Guid.NewGuid().ToString("N"));

        [TearDown]
        public void ThrowAway()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Test]
        public void Places()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                var (menu, _) = SummonScreenTests.Open(_folder, glass);
                using var _1 = menu;
                menu.Start();
                menu.Tap("Tabs/Summon");
                menu.Pass(1000);
                Compare(menu, glass, name, List);
                foreach (var (id, middle) in new[] { ("Ends/ba_lim", 435), ("Ends/ba_std", 967), ("Ends/ba_gear", 1289) })
                    Assert.AreEqual(middle + glass.Above, menu.Place(id).Y + menu.Place(id).Height / 2, 8.01f, name + " " + id);
                menu.Tap("Banner/ba_lim");
                menu.Pass(1000);
                Assert.AreEqual(1155 + glass.Height - glass.Below - 1871, menu.Place("Dots").Y + menu.Place("Dots").Height / 2, 8, name + " dots");
                Compare(menu, glass, name, Banner);
                // The stage goes from edge to edge and fills what is between the title and the row of numbers.
                var stage = menu.Place("Stage/Ground");
                Assert.That(stage.X, Is.LessThanOrEqualTo(0), name);
                Assert.That(stage.Right, Is.GreaterThanOrEqualTo(glass.Width), name);
                Assert.AreEqual(383 + glass.Above, stage.Y, 8, name);
                Assert.AreEqual(1137 + glass.Height - glass.Below - 1871, stage.Bottom, 8, name);
            }
        }

        private sealed class Elsewhere : MenuPage
        {
            public override string? Title => "Elsewhere";
            public override IEnumerable<Element> Parts() => Array.Empty<Element>();
        }

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>For our own eyes, on a machine without Unity (README.md): client/Build is not in the repo.</summary>
        [Test]
        public void PiecesForThePreview()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                var (menu, summon) = SummonScreenTests.Open(Path.Combine(_folder, name), glass, new[] { "Units", "Equip", "Shop", "Menu" }.Select(tab => new MenuPlace(tab, () => new Elsewhere())).ToArray()); // all six tabs, as in the game
                using var _1 = menu;
                summon.Pulled(70);
                summon.OneHero();
                menu.Start();
                menu.Tap("Tabs/Summon");
                menu.Pass(1000);
                menu.WritePieces("Summon", name);
                menu.Tap("Banner/ba_lim");
                menu.Pass(1000);
                menu.WritePieces("Banner", name);
                menu.Tap("Next");
                menu.Pass(1000);
                menu.WritePieces("Banner-draws", name);
                menu.Pass(700);
                menu.WritePieces("Banner-moves", name);
                menu.Pass(1800);
                menu.WritePieces("Banner-arts", name);
                menu.Tap("Next");
                menu.Pass(100);
                menu.WritePieces("Banner-slides", name);
                menu.Pass(600);
                menu.WritePieces("Banner-values", name);
                menu.Tap("Details");
                menu.Pass(500);
                menu.WritePieces("Chances", name);
                menu.Tap("Pulls");
                menu.Pass(500);
                menu.WritePieces("Pulls", name);
                menu.Tap("Close");
                menu.Pass(300);
                foreach (var one in new[]
                {
                    FakeSummon.One("u02", SummonTier.Star4), FakeSummon.One("u04", SummonTier.Star3), FakeSummon.One("u07", SummonTier.Ascended), FakeSummon.One("u05", SummonTier.Star5),
                    FakeSummon.One("u02", SummonTier.Star3), FakeSummon.One("u02", SummonTier.Star4), FakeSummon.One("u04", SummonTier.Star4), FakeSummon.One("eq_storm_glass", SummonTier.Star5),
                    FakeSummon.One("u05", SummonTier.Star3), FakeSummon.One("u04", SummonTier.Star4), FakeSummon.One("u05", SummonTier.Star4),
                }) summon.Next.Enqueue(one);
                summon.How["u05"] = ReceivedAs.UnitInMail;
                menu.Tap("Multi");
                menu.Pass(500);
                menu.WritePieces("Ask", name);
                menu.Tap("Yes");
                menu.Pass(500);
                menu.WritePieces("Portal", name);
                menu.Pull("Handle", 250);
                menu.WritePieces("Portal-pulled", name);
                menu.Pull("Handle", 420, letGo: true);
                menu.Pass(100);
                menu.WritePieces("Portal-opens", name);
                menu.Pass(1300);
                menu.WritePieces("Portal-3-rings", name);
                menu.Pass(450);
                menu.WritePieces("Portal-runs", name);
                var portal = (RevealPopUp)menu.Desk.PopUp!;
                while (portal.Now.Card < 10 || portal.Now.Beat != Beat.Rings || portal.Now.Since < 1000) menu.Pass(20);
                menu.WritePieces("Portal-Ascended", name);
                while (portal.Now.Beat != Beat.Arrive || portal.Now.Since < 200) menu.Pass(20);
                menu.WritePieces("Portal-steps-out", name);
                menu.Pass(500);
                menu.WritePieces("Portal-lands", name);
                while (portal.Now.Beat != Beat.Art || portal.Now.Since < 1000) menu.Pass(20);
                menu.WritePieces("Portal-art", name);
                menu.Pass(1500);
                menu.WritePieces("Portal-all", name);
                menu.Tap("Close");
                menu.Pass(500);
                menu.Tap("Back");
                menu.Pass(700);
                menu.Tap("Banner/ba_std");
                menu.Pass(1000);
                menu.WritePieces("Banner-standard", name);
                menu.Tap("Counter");
                menu.Pass(500);
                menu.WritePieces("Choice", name);
                foreach (var (page, id) in new[] { ("Alone", "u08"), ("Alone-item", "eq_storm_glass") })
                {
                    var one = new RevealPopUp(new[] { new RevealCard(id, SummonTier.Star5, false, true, ReceivedAs.Unit) }, (12, 90), null, () => { });
                    menu.Desk.Open(one);
                    while (!one.AllStand)
                    {
                        if (menu.Has("Open")) menu.Tap("Open");
                        else if (!menu.Has("Card/1")) menu.Tap("Close");
                        menu.Pass(50);
                    }
                    menu.Pass(1500);
                    menu.WritePieces("Portal-" + page, name);
                    menu.Desk.Close(one);
                    menu.Pass(300);
                }
            }
            Assert.IsNotEmpty(Directory.GetFiles(Path.Combine(PaperMenu.Repo, "client/Build/pieces/Plain/Summon")));
        }
#endif

        /// <summary>What the menus show over a hero who plays. He himself is the picture of a camera: StagePictures draws him.</summary>
        [Test]
        public void PiecesForThePreviewOfWhoPlays()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                for (var move = 0; move < 4; move++)
                {
                    var (menu, summon) = SummonScreenTests.Open(Path.Combine(_folder, name + move), glass, new[] { "Units", "Equip", "Shop", "Menu" }.Select(tab => new MenuPlace(tab, () => new Elsewhere())).ToArray());
                    using var _1 = menu;
                    using var _2 = new SummonScreenTests.Lent(new SummonScreenTests.Player(null) { IsReady = true }, null);
                    summon.OneHero();
                    menu.Start();
                    menu.Tap("Tabs/Summon");
                    menu.Pass(1000);
                    menu.Tap("Banner/ba_lim");
                    menu.Pass(1000);
                    menu.Tap("Next");
                    menu.Pass(900 + 1000 * move);
                    menu.WritePieces("Banner-live-" + move, name);
                }
        }

        /// <summary>The abilities of every hero, with his painting: each rule for a page looks at all of their names.</summary>
        [Test]
        public void PiecesForThePreviewOfEveryHero()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
                foreach (var unit in HeroArt.Painted.Append("u06"))
                {
                    var (menu, summon) = SummonScreenTests.Open(Path.Combine(_folder, name + unit), glass, new[] { "Units", "Equip", "Shop", "Menu" }.Select(tab => new MenuPlace(tab, () => new Elsewhere())).ToArray());
                    using var _1 = menu;
                    SummonScreenTests.About(summon, unit);
                    menu.Start();
                    SummonScreenTests.ToBanner(menu, "ba_lim");
                    menu.Tap("Next");
                    menu.Pass(1000);
                    menu.WritePieces("Banner-moves-" + unit, name);
                }
        }

        private static void Compare(PaperMenu menu, Glass glass, string name, (string Id, float Left, float Right, float Top, float Bottom, bool AtFoot)[] table)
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
    }
}
