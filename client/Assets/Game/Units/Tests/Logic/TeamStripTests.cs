using System;
using System.IO;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.UiKit;
using Game.UiKit.Tests;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Units.Tests
{
    /// <summary>T-218: the four before one strip, on lit platforms, and one console for all buttons.</summary>
    public sealed class TeamStripTests
    {
        private const string Folder = "client/Assets/Game/Units/";
        private static readonly string[] Elements = { "fire", "water", "earth", "light", "dark" };

        private static string? _went;

        private static PaperMenu Open(Glass glass, Action<FakePlayer>? with = null)
        {
            var menu = new PaperMenu(glass, UnitPlaces.All().Concat(new[] { UnitPlaces.Columns, UnitPlaces.Sell, "Items" }.Select(t => new MenuPlace(t, _ => _went = t))).ToArray());
            menu.Player.WithUnits();
            with?.Invoke(menu.Player);
            menu.Start();
            menu.Desk.Go(UnitPlaces.Tab);
            menu.Pass(1000);
            return menu;
        }

        private static Piece Piece(PaperMenu menu, string id) => menu.Pieces.Single(p => p.Id == id);

        /// <summary>The figures of the fight, on platforms lit in the color of each, before one strip. No box round any of them.</summary>
        [Test]
        public void FiguresStandOnPlatforms()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                Standing(menu, "Member/1/", name);
                CollectionAssert.IsEmpty(menu.Pieces.Where(p => p.Id.StartsWith("Member/", StringComparison.Ordinal) && (p.Picture.StartsWith("card", StringComparison.Ordinal) || p.Picture.StartsWith("button", StringComparison.Ordinal))).Select(p => p.Id), "no box");
                Assert.AreEqual("platform_free", Piece(menu, "Member/1/2").Picture);
                Assert.IsTrue(menu.Pieces.All(p => p.Id != "Member/1/2/Figure"));
            }
        }

        /// <summary>For every page with the strip: Kaeda, Nyx, nobody, Rusk.</summary>
        public static void Standing(PaperMenu menu, string member, string where)
        {
            var strip = menu.Place("Strip");
            Assert.IsTrue(strip.X <= 0 && strip.Right >= menu.Width, "from side to side, " + where);
            foreach (var (place, unit) in new[] { (0, "u01"), (1, "u02"), (3, "u04") })
            {
                var (platform, figure) = (Piece(menu, member + place), Piece(menu, member + place + "/Figure"));
                Assert.AreEqual("platform_" + Things.ElementOf(PaperMenu.Config, unit), platform.Picture, where);
                Assert.AreEqual("stand_" + unit, figure.Picture, where);
                Assert.AreEqual(platform.Box.Y + Parts.PlatformFeet, figure.Box.Bottom, .01f, "the feet stand on the disc, " + where);
                Assert.AreEqual(platform.Box.MiddleX, figure.Box.MiddleX, .01f, where);
                Assert.AreEqual((480f, 416f), (figure.Box.Width, figure.Box.Height), "whole pixels, " + where);
                Assert.IsTrue(platform.Box.Y + Parts.PlatformFeet > strip.Y + 292 && platform.Box.Y + 400 < strip.Bottom, "on the floor of the strip, " + where);
            }
        }

        /// <summary>The strip has the color of the leader, and the sign of his element lies in it. Of an ascended one it is deep red, with the same sign.</summary>
        [Test]
        public void TheStripIsTheLeaders()
        {
            foreach (var unit in HeroArt.Painted)
                foreach (var tier in new[] { 0, 3, 4 })
                {
                    using var menu = Open(PaperMenu.Glasses[0].Glass, p =>
                    {
                        p.Units.Add(FakePlayer.Unit(120, unit, tier, 40));
                        p.Teams[0].Units = new long[] { 120, 0, 0, 0 };
                    });
                    var element = Things.ElementOf(PaperMenu.Config, unit);
                    CollectionAssert.Contains(Elements, element);
                    Assert.AreEqual((tier == 4 ? "strip_ascended" : "strip_" + element, "strip_sign_" + element), (menu.Part("Strip").Art, menu.Part("StripSign").Art), unit + " " + tier);
                }
            using var empty = Open(PaperMenu.Glasses[0].Glass, p => p.Teams[0].Units = new long[4]);
            Assert.AreEqual("strip_empty", empty.Part("Strip").Art);
            Assert.IsFalse(empty.Has("StripSign"));
        }

        /// <summary>Every button lies on the one plate, none on another one, and the place for Crests stays free. The plate ends where the tabs begin.</summary>
        [Test]
        public void OneConsole()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                var console = menu.Place("Console");
                var buttons = new[] { UnitPlaces.Columns, "Auto", "Keep", UnitPlaces.Enhance, UnitPlaces.Evolve, UnitPlaces.Break, UnitPlaces.List, "Items", UnitPlaces.Sell };
                foreach (var id in buttons)
                {
                    var at = menu.Place(id);
                    Assert.IsTrue(at.X >= console.X && at.Right <= console.Right && at.Y >= console.Y && at.Bottom <= console.Bottom, id + " on " + name);
                    foreach (var other in buttons.Where(b => b != id)) Assert.IsNull(at.Within(menu.Place(other)), id + " and " + other + " on " + name);
                }
                var crests = new Box(console.X + 762, console.Y + 732, 278, 108);
                Assert.IsTrue(buttons.All(b => menu.Place(b).Within(crests) == null), "kept for Crests, " + name);
                // The words under the figures stay free of it.
                foreach (var i in new[] { 0, 1, 3 })
                    foreach (var id in buttons.Append("Console"))
                        Assert.IsTrue(Piece(menu, "Member/1/" + i + "/Luck").Box.Bottom <= menu.Place(id).Y + (id == UnitPlaces.Columns ? 20 : id == "Console" ? 40 : 0), id + " under " + i + " on " + name);
            }
        }

        [Test]
        public void WhereTheyLead()
        {
            _went = null;
            foreach (var place in new[] { "Items", UnitPlaces.Sell, UnitPlaces.Columns })
            {
                using var menu = Open(PaperMenu.Glasses[0].Glass);
                Assert.IsTrue(menu.Tap(place));
                Assert.AreEqual(place, _went);
            }
        }

        /// <summary>Each file is in the list with its size, and each line of the list has its file: whoever draws one anew sees what he has to hand in.</summary>
        [Test]
        public void EveryPictureIsInTheList()
        {
            var pictures = Path.Combine(PaperMenu.Repo, Folder, "Resources/Looks/Plain/Pictures");
            var list = (JArray)JObject.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, Folder, "pictures.json")))["pictures"]!;
            CollectionAssert.AreEquivalent(Directory.GetFiles(pictures, "*.png").Select(Path.GetFileNameWithoutExtension), list.Where(p => p["folder"] == null).Select(p => (string)p["name"]!));
            foreach (var needed in Elements.SelectMany(e => new[] { "strip_" + e, "strip_sign_" + e, "platform_" + e }).Concat(new[] { "strip_ascended", "strip_empty", "platform_free", "console", "console_back", TeamStrip.Figure("u06"), TeamStrip.Figure("u99") }).Concat(HeroArt.Painted.Select(TeamStrip.Figure)))
                Assert.IsTrue(File.Exists(Path.Combine(pictures, needed + ".png")), needed);
            foreach (var line in list)
            {
                var size = line["size"]!.Select(v => (int)v).ToArray();
                var safe = line["safe"]!.Select(v => (int)v).ToArray();
                Assert.IsTrue(safe[0] >= 0 && safe[1] >= 0 && safe[0] + safe[2] <= size[0] && safe[1] + safe[3] <= size[1] && ((string)line["what"]!).Length > 10, (string)line["name"]!);
                var bytes = File.ReadAllBytes(Path.Combine(line["folder"] is { } kit ? Path.Combine(KitFiles.Assets, (string)kit!) : pictures, (string)line["name"]! + ".png"));
#if !UNITY_5_3_OR_NEWER
                if (!KitFiles.IsPicture(bytes) && Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true") continue; // its check for every push fetches no pictures
#endif
                Assert.IsTrue(KitFiles.IsPicture(bytes), (string)line["name"]! + ": git lfs pull");
                CollectionAssert.AreEqual(size, new[] { bytes[18] << 8 | bytes[19], bytes[22] << 8 | bytes[23] }, (string)line["name"]!);
            }
        }
    }
}
