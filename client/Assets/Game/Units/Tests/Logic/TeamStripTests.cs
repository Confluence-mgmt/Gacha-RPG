using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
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
                Assert.AreEqual("platform_free", Piece(menu, "Member/1/2/Platform").Picture);
                Assert.IsTrue(menu.Pieces.All(p => p.Id != "Member/1/2/Figure"));
            }
        }

        /// <summary>
        /// T-245, for every page with the strip: each of the four breathes as in a fight, one after the other; the light goes over the wall in small steps; less movement stands still; nothing is built anew, and in
        /// most pictures not one byte is made. Kaeda, Maren, nobody, Rusk.
        /// </summary>
        public static void Breathes(Func<Glass, PaperMenu> open, string member, string where)
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = open(glass);
                string Drawing(int place) => Piece(menu, member + place + "/Figure").Picture;
                var (turns, feet, lights, step) = (new[] { 0, 1, 3 }.ToDictionary(i => i, _ => new System.Collections.Generic.List<float>()), Piece(menu, member + 0 + "/Figure").Box, new System.Collections.Generic.List<float>(), 0f);
                var breath = new System.Collections.Generic.List<(string Drawing, float At)>();
                var was = turns.Keys.ToDictionary(i => i, Drawing);
                for (var t = 0f; t < 6000; t += PaperMenu.Picture)
                {
                    menu.Pass(PaperMenu.Picture);
                    lights.Add(menu.Place("StripLight").X);
                    if (lights.Count > 1) step = Math.Max(step, Math.Abs(lights[^1] - lights[^2]));
                    foreach (var i in turns.Keys)
                    {
                        if (Drawing(i) == was[i]) continue;
                        turns[i].Add(t);
                        was[i] = Drawing(i);
                        Assert.AreEqual("stand_u0" + (i + 1), Who(was[i]), "he stays who he is");
                        if (i == 0) breath.Add((was[i].Substring(Who(was[i]).Length), t));
                    }
                }
                Assert.AreEqual(feet, Piece(menu, member + 0 + "/Figure").Box, "nobody leaves his place");
                foreach (var (i, at) in turns) Assert.That(at.Count, Is.InRange(10, 13), $"{where} {name}: out in two steps and in again, three times in 6 s, place {i}");
                Assert.AreEqual(3, turns.Values.Select(at => at[0]).Distinct().Count(), where + ": one after the other");
                Assert.Greater(lights.Max() - lights.Min(), 800, where + ": it goes over the whole wall, and with the figures at least 8 % of the glass is another within 2 s");
                Assert.Less(step, 30, where + ": no step of the light that one sees");
                Assert.Greater(menu.Place("StripLight").Width, 1300, where + ": and wider than a phone, or much less of the glass lives");
                // In, half, wholly out and for the longest time, half, in: as in the fight.
                var from = breath.FindIndex(b => b.Drawing == "");
                CollectionAssert.AreEqual(new[] { "", "_1", "_2", "_1", "" }, breath.Skip(from).Take(5).Select(b => b.Drawing), where);
                float Lasts(int at) => breath[from + at + 1].At - breath[from + at].At;
                Assert.IsTrue(Lasts(1) < 300 && Lasts(3) < 300 && Lasts(2) > 600 && Lasts(0) > 600, where + ": half is only on the way");

                // A phone that draws 30 in a second sees the same light go the same way, in steps that are nearly as small.
                var at30 = menu.Place("StripLight").X;
                for (var i = 0; i < 90; i++)
                {
                    menu.Pass(1000 / 30f);
                    var now = menu.Place("StripLight").X;
                    Assert.Less(Math.Abs(now - at30), 40, where + ": at 30 pictures a second");
                    at30 = now;
                }

                // What it costs.
                menu.Built();
                var bytes = new long[150];
                for (var i = 0; i < bytes.Length; i++)
                {
                    var before = GC.GetAllocatedBytesForCurrentThread();
                    menu.Desk.Page!.Tick(PaperMenu.Picture);
                    bytes[i] = GC.GetAllocatedBytesForCurrentThread() - before;
                }
                TestContext.Out.WriteLine($"{where} {name}: {bytes.Average():0} bytes a picture on average, at least {bytes.Min()}, nothing in {bytes.Count(b => b == 0)} of {bytes.Length}");
                Assert.AreEqual(0, menu.Built(), where + ": parts that were built anew");
                Assert.GreaterOrEqual(bytes.Count(b => b == 0), bytes.Length * 6 / 10, where);

                // He switches it while the page stands there: all breathe in, the light goes to the middle, and then nothing moves.
                try
                {
                    TeamLife.Still = () => true;
                    menu.Pass(200);
                    var light = menu.Place("StripLight");
                    Assert.AreEqual(menu.Width / 2, light.MiddleX, 1, where);
                    for (var t = 0; t < 4000; t += 100)
                    {
                        menu.Pass(100);
                        Assert.AreEqual(light, menu.Place("StripLight"), where);
                        foreach (var i in turns.Keys) Assert.AreEqual("stand_u0" + (i + 1), Drawing(i), where);
                    }
                }
                finally { TeamLife.Still = null; }
            }
        }

        /// <summary>The figure of a hero, whichever of his drawings it is.</summary>
        public static string Who(string picture) => picture.EndsWith("_1", StringComparison.Ordinal) || picture.EndsWith("_2", StringComparison.Ordinal) ? picture.Substring(0, picture.Length - 2) : picture;

        [Test]
        public void NobodyStandsStill() => Breathes(glass => Open(glass), "Member/1/", "Units");

        /// <summary>A breath is a pixel or three of his: all three drawings have the same feet and the same outline but for that. So nobody jumps.</summary>
        [Test]
        public void AllDrawingsAreTheSameHero()
        {
            static (int Left, int Right, int Top, int Foot)? Outline(string figure)
            {
                var file = File.ReadAllBytes(Path.Combine(PaperMenu.Repo, Folder, "Resources/Looks/Plain/Pictures", figure + ".png"));
                if (!KitFiles.IsPicture(file)) return null;
                var (wide, step, rows) = ReadableWords.Rows(file);
                bool Is(int x, int y) => rows[y][x * step + 3] > 0;
                var (across, down) = (Enumerable.Range(0, wide).Where(x => rows.Select((_, y) => y).Any(y => Is(x, y))).ToArray(), Enumerable.Range(0, rows.Length).Where(y => Enumerable.Range(0, wide).Any(x => Is(x, y))).ToArray());
                return (across[0], across[^1], down[0], down[^1]);
            }
            foreach (var figure in HeroArt.Painted.Append("u06").Append("u99").Select(TeamStrip.Figure).Distinct())
            {
                foreach (var drawing in TeamStrip.Drawings.Skip(1))
                {
                    if (!(Outline(figure) is { } one) || !(Outline(figure + drawing) is { } other)) continue; // only the pointer is here
                    TestContext.Out.WriteLine(figure + " " + one + " " + other);
                    Assert.AreEqual(one.Foot, other.Foot, figure + ": his feet");
                    Assert.That(other.Top - one.Top, Is.InRange(0, 8), figure + ": he sinks a little");
                    Assert.IsTrue(Math.Abs(one.Left - other.Left) <= 12 && Math.Abs(one.Right - other.Right) <= 12, figure);
                }
            }
        }

        /// <summary>For every page with the strip: Kaeda, Maren, nobody, Rusk.</summary>
        public static void Standing(PaperMenu menu, string member, string where)
        {
            var (wall, floor, edge) = (menu.Place("Strip"), menu.Place("StripFloor"), menu.Place("StripEdge"));
            foreach (var part in new[] { wall, floor, edge }) Assert.IsTrue(part.X <= 0 && part.Right >= menu.Width, "from side to side, " + where);
            Assert.AreEqual((wall.Y, wall.Bottom), (edge.Y, floor.Y), "in one piece, " + where);
            // On a very tall phone it is cut to its place, never pulled (T-279).
            Assert.IsTrue(wall.Height > 200 && (wall.Height < 560 || Piece(menu, "Strip").Cover), "its picture is not pulled out of shape, " + where + ": " + wall.Height);
            foreach (var (place, unit) in new[] { (0, "u01"), (1, "u02"), (3, "u04") })
            {
                var (platform, figure, plate) = (Piece(menu, member + place + "/Platform"), Piece(menu, member + place + "/Figure"), Piece(menu, member + place).Box);
                Assert.AreEqual("platform_" + Things.ElementOf(PaperMenu.Config, unit), platform.Picture, where);
                Assert.AreEqual("stand_" + unit, Who(figure.Picture), where);
                Assert.AreEqual(platform.Box.Y + Parts.PlatformFeet, figure.Box.Bottom, .01f, "the feet stand on the disc, " + where);
                Assert.AreEqual((480f, 416f), (figure.Box.Width, figure.Box.Height), "whole pixels, " + where);
                Assert.IsTrue(platform.Box.Y + Parts.PlatformFeet > floor.Y + 40 && plate.Bottom < floor.Bottom - 30, "on the floor of the strip, " + where);
                // One group under the middle of the platform.
                Assert.AreEqual(platform.Box.MiddleX, plate.MiddleX, .01f, where);
                foreach (var part in new[] { "/Element", "/Level", "/Luck" }) Assert.IsTrue(Piece(menu, member + place + part).Box is var box && box.X >= plate.X && box.Right <= plate.Right && box.Y >= plate.Y && box.Bottom <= plate.Bottom, part + ", " + where);
            }
        }

        /// <summary>A finger has the whole place of a hero and nothing of his neighbour, although platform and figure are wider: from the feet down to his plate, within the glass.</summary>
        [Test]
        public void EachTakesTheTapsOfHisOwnPlace()
        {
            foreach (var (name, glass) in PaperMenu.Glasses)
            {
                using var menu = Open(glass);
                Box? before = null;
                for (var i = 0; i < 4; i++)
                {
                    var (id, where) = ("Member/1/" + i, name + ", " + i);
                    var (hit, plate, platform) = (Piece(menu, id).Hit!.Value, Piece(menu, id).Box, Piece(menu, id + "/Platform"));
                    Assert.AreEqual(menu.Place(id), hit, where);
                    Assert.IsTrue(hit.X >= 0 && hit.Right <= menu.Width, "within the glass, " + where);
                    Assert.IsTrue(before == null || before.Value.Right <= hit.X, "nothing of the one before, " + where);
                    Assert.IsTrue(plate.X >= hit.X && plate.Right <= hit.Right && plate.Bottom <= hit.Bottom, "his plate, " + where);
                    Assert.IsTrue(hit.Holds(platform.Box.MiddleX, platform.Box.Y + Parts.PlatformFeet), "his feet, " + where);
                    foreach (var piece in menu.Pieces.Where(p => p.Id == id + "/Platform" || p.Id == id + "/Figure")) Assert.AreEqual(((Box?)null, "art"), (piece.Hit, piece.Counts), piece.Id);
                    before = hit;
                }
            }
        }

        /// <summary>Of ten teams each has its name between the title and the number.</summary>
        [Test]
        public void TheNameOfATeamHasRoom()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass);
            for (var number = 1; number <= PaperMenu.Config.Box!.Teams; number++)
            {
                var name = TeamPower.Name(menu.Desk, number);
                Assert.IsTrue(Letters.Width(name.Text!, KitFiles.Plain().Role(name.Role!)) <= name.Rect.Width, name.Text);
            }
        }

        /// <summary>Every hero at both ends: the edge of a phone cuts nothing of him, he moves by whole pixels, and still stands on his platform.</summary>
        [Test]
        public void NoWeaponIsCut()
        {
            var units = HeroArt.Painted.Append("u06").ToArray();
            CollectionAssert.AreEquivalent(units, TeamStrip.Reach.Keys);
            foreach (var unit in units)
            {
                using var menu = Open(PaperMenu.Glasses[0].Glass, p =>
                {
                    var other = unit == "u01" ? "u05" : "u01";
                    foreach (var (id, who) in new[] { (120L, unit), (121L, other), (122L, unit) }) p.Units.Add(FakePlayer.Unit(id, who, 2, 40));
                    p.Teams[0].Units = new long[] { 120, 121, 0, 122 };
                });
                var (left, right) = TeamStrip.Reach[unit];
                foreach (var place in new[] { 0, 1, 3 })
                {
                    var (figure, platform) = (Piece(menu, "Member/1/" + place + "/Figure").Box, Piece(menu, "Member/1/" + place).Box);
                    var aside = figure.MiddleX - platform.MiddleX;
                    // Whoever stands beside him makes room by half of his way.
                    if (place == 1) Assert.AreEqual((Piece(menu, "Member/1/0/Figure").Box.MiddleX - Piece(menu, "Member/1/0").Box.MiddleX) / 2, aside, 1.01f);
                    else Assert.IsTrue(figure.MiddleX - left >= 0 && figure.MiddleX + right <= menu.Width, unit + " at " + place);
                    Assert.IsTrue(Math.Abs(aside) <= 90 && Math.Abs(aside / 2 - Math.Round(aside / 2)) < .01, unit + " at " + place + ": " + aside);
                }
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
                    Assert.AreEqual((tier == 4 ? "strip_wall_ascended" : "strip_wall_" + element, "strip_sign_" + element), (menu.Part("Strip").Art, menu.Part("StripSign").Art), unit + " " + tier);
                    foreach (var part in new[] { "Floor", "Edge" }) Assert.AreEqual(menu.Part("Strip").Art!.Replace("wall", part.ToLowerInvariant()), menu.Part("Strip" + part).Art);
                }
            using var empty = Open(PaperMenu.Glasses[0].Glass, p => p.Teams[0].Units = new long[4]);
            Assert.AreEqual("strip_wall_empty", empty.Part("Strip").Art);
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
                // The plates under the figures stay free of all of it, and of the arrows and dots, which stay free of the button that breaks out of the console.
                var foot = Enumerable.Range(1, 10).Select(i => "Dot/" + i).Concat(new[] { "Before", "Next" }).ToArray();
                foreach (var i in new[] { 0, 1, 3 })
                {
                    var plate = Piece(menu, "Member/1/" + i).Box;
                    foreach (var id in buttons.Append("Console").Concat(foot)) Assert.LessOrEqual(plate.Bottom, menu.Place(id).Y, id + " under " + i + " on " + name);
                }
                foreach (var id in foot) Assert.IsNull(menu.Place(id).Within(menu.Place(UnitPlaces.Columns)), id + " on " + name);
            }
        }

        /// <summary>The main ways, a plain button and the quiet ones differ in form, not in color.</summary>
        [Test]
        public void TheMainWaysLookLikeThat()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass);
            string Plate(string id) => Piece(menu, id).Picture;
            // Each of the large ones has its own color, so that one is told from the next at once (T-282).
            Assert.AreEqual(new[] { "button-heal", "button-support", "button-danger", "button-defense" }, new[] { UnitPlaces.Enhance, UnitPlaces.Evolve, UnitPlaces.Break, UnitPlaces.List }.Select(Plate).ToArray());
            foreach (var id in new[] { "Auto", "Keep" }) Assert.AreEqual("button-console", Plate(id));
            foreach (var id in new[] { "Items", UnitPlaces.Sell }) Assert.AreEqual("button-console_quiet", Plate(id));
        }

        /// <summary>T-225, 8: one number for the team, HP and twice ATK and DEF with what they wear, of the shown team, and a tap says what it is.</summary>
        [Test]
        public void ThePowerOfTheTeam()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass, p =>
            {
                p.WithGear().WithItems();
                p.Teams.Add(new TeamInfo { Number = 2, Units = new long[] { 101, 0, 0, 0 } });
            });
            long One(long id) => menu.Player.Growth!(menu.Player.Units.Single(u => u.Id == id)).Stats is var s ? s.Hp + 2 * s.Atk + s.Def : 0;
            string Said() => menu.Part("Power").Text!;
            Assert.AreEqual(Written.Number(One(101) + One(102) + One(104)), Said());
            menu.Tap("Power");
            menu.Pass(300);
            Assert.AreEqual(PaperMenu.Words.Text(TextIds.PowerIs), ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Close");
            menu.Pass(300);
            menu.Tap("Next");
            menu.Pass(1000);
            Assert.AreEqual(Written.Number(One(101)), Said());
            menu.Player.Wears(101, 0, 301);
            menu.Desk.Refresh();
            menu.Pass(1000);
            var worn = FakeGear.Look(menu.Player.Items.Single(i => i.Id == 301)).Numbers;
            Assert.AreEqual(Written.Number(One(101) + worn.Hp + 2 * worn.Atk + worn.Def), Said());
            menu.Tap("Next");
            menu.Pass(1000);
            Assert.IsFalse(menu.Has("Power"), "nobody is there");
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

        /// <summary>T-218: the pictures of the team would lie with 80 MB in the memory of a phone. All but the figures are packed, and together they stay small. Since T-245 each figure has three drawings of .8 MB: whoever sees every hero there is has 29 MB of them, and one page with four 10. The sizes come from the list, so this holds in every check.</summary>
        [Test]
        public void TheyArePackedForPhones()
        {
            var rules = File.ReadAllText(Path.Combine(KitFiles.Assets, "Game/UiKit/Editor/LookPictures.cs"));
            var rule = new Regex(Regex.Match(rules, "IsMatch\\(assetPath, \"(/Units/Resources/[^\"]+)\"\\)\\) Pack\\(importer\\);").Groups[1].Value);
            var (all, figures) = (0L, 0L);
            foreach (var line in (JArray)JObject.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, Folder, "pictures.json")))["pictures"]!)
            {
                if (line["folder"] != null) continue; // the plates of the kit are for every page
                var (name, wide, high) = ((string)line["name"]!, (long)line["size"]![0]!, (long)line["size"]![1]!);
                var packed = rule.IsMatch("Assets/Game/Units/Resources/Looks/Plain/Pictures/" + name + ".png");
                Assert.AreEqual(!name.StartsWith("stand_", StringComparison.Ordinal), packed, name + ": only the figures stay whole pixels");
                if (!packed) figures += wide * high * 4;
                else all += (wide + 5) / 6 * ((high + 5) / 6) * 16; // ASTC 6x6: 16 bytes for each block
            }
            Assert.That(all, Is.GreaterThan(5_000_000).And.LessThan(8_000_000), "strip, platforms, console and the page for growing");
            Assert.AreEqual(TeamStrip.Drawings.Length * 480 * 416 * 4 * HeroArt.Painted.Append("u06").Append("u99").Select(TeamStrip.Figure).Distinct().Count(), figures, "three drawings of each hero, and no more");
        }

        /// <summary>Whoever goes through his teams quickly asks for none of those that he passes: the server takes only so many questions, and refused most of them.</summary>
        [Test]
        public void ThePowerIsAskedWhenHeRests()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass, p =>
            {
                p.WithGear().WithItems();
                for (var i = 2; i <= 9; i++) p.Teams.Add(new TeamInfo { Number = i, Units = new long[] { 101, 102, i % 2 == 0 ? 104 : 105, 0 } });
            });
            int Asked() => menu.Server.Calls.Count(c => c == "GetGrowth" || c == "GetUnitEquipment");
            var before = Asked();
            for (var i = 0; i < 6; i++)
            {
                menu.Tap("Next");
                menu.Pass(200);
            }
            Assert.AreEqual(before, Asked());
            Assert.IsFalse(menu.Has("Power"), "no number of another team");
            menu.Pass(600);
            Assert.AreEqual(before + 3, Asked(), "once for each of the three");
            Assert.IsTrue(menu.Has("Power"));
        }

        /// <summary>He saves another team: the number is that of the new one. And one that nobody can ask for any more is not shown as if it were true.</summary>
        [Test]
        public void ThePowerIsNeverAnOldOne()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass, p => p.WithGear());
            string? Said() => menu.Has("Power") ? menu.Part("Power").Text : null;
            var before = Said();
            Assert.IsNotNull(before);
            menu.Tap("Auto");
            menu.Pass(300);
            menu.Tap("Yes");
            menu.Pass(1500);
            Assert.AreEqual(1, menu.Server.Calls.Count(c => c == "SaveTeam"));
            Assert.AreNotEqual(before, Said());
            Assert.AreEqual(Written.Number(menu.Player.Teams.Single(t => t.Number == 1).Units.Where(u => u != 0).Sum(id => menu.Player.Growth!(menu.Player.Units.Single(u => u.Id == id)).Stats is var s ? s.Hp + 2L * s.Atk + s.Def : 0)), Said());

            // He grew one of them, and then the line is gone: the old number would be wrong.
            menu.Player.Units.Single(u => u.Id == 101).Level = 1;
            menu.Server.Offline = true;
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(3000);
            Assert.IsNull(Said());
        }

        /// <summary>T-242: the line goes while the page asks again. It says so as every page does, and with Retry the number stands there again, without leaving the page.</summary>
        [Test]
        public void ThePowerComesBackAfterRetry([Values(false, true)] bool isBack)
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass, p => p.WithGear());
            string? Said() => menu.Has("Power") ? menu.Part("Power").Text : null;
            var before = Said();
            Assert.IsNotNull(before);
            menu.Server.Offline = true;
            if (isBack) menu.Desk.Refresh(); // the app comes back to the front, and the player is asked for as well
            else menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(3000);
            Assert.IsNull(Said());
            Assert.AreEqual(PaperMenu.Words.Text(Game.Menu.TextIds.OfflineBody), ((MessagePopUp)menu.Desk.PopUp!).Says);
            menu.Tap("Yes");
            menu.Pass(3000);
            Assert.IsNull(Said(), "still no line");
            menu.Server.Offline = false;
            menu.Tap("Yes");
            menu.Pass(3000);
            Assert.IsNull(menu.Desk.PopUp, "one message, and it is gone");
            Assert.AreEqual(before, Said());
        }

        /// <summary>A refusal, such as for a hero who was just sold on another phone, is only a number less: no message, and Retry would only be refused again.</summary>
        [Test]
        public void ARefusalTakesOnlyTheNumber()
        {
            using var menu = Open(PaperMenu.Glasses[0].Glass, p => p.WithGear());
            Assert.IsTrue(menu.Has("Power"));
            var growth = menu.Player.Growth;
            menu.Player.Growth = _ => throw FakeServer.Refused(ErrorCodes.NotFound);
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(3000);
            Assert.IsFalse(menu.Has("Power"));
            Assert.IsNull(menu.Desk.PopUp);
            menu.Player.Growth = growth;
            menu.Desk.Load(menu.Desk.Page!);
            menu.Pass(3000);
            Assert.IsTrue(menu.Has("Power"), "with the next question it is there again");
        }

        /// <summary>Each file is in the list with its size, and each line of the list has its file: whoever draws one anew sees what he has to hand in.</summary>
        [Test]
        public void EveryPictureIsInTheList()
        {
            var pictures = Path.Combine(PaperMenu.Repo, Folder, "Resources/Looks/Plain/Pictures");
            var list = (JArray)JObject.Parse(File.ReadAllText(Path.Combine(PaperMenu.Repo, Folder, "pictures.json")))["pictures"]!;
            CollectionAssert.AreEquivalent(Directory.GetFiles(pictures, "*.png").Select(Path.GetFileNameWithoutExtension), list.Where(p => p["folder"] == null).Select(p => (string)p["name"]!));
            foreach (var needed in Elements.SelectMany(e => new[] { "strip_sign_" + e, "platform_" + e }).Concat(Elements.Append("ascended").Append("empty").SelectMany(k => new[] { "strip_wall_" + k, "strip_floor_" + k, "strip_edge_" + k })).Concat(new[] { "platform_free", "platform_plate", "console", "columns_ground", TeamStrip.Figure("u06"), TeamStrip.Figure("u99") }).Concat(HeroArt.Painted.Append("u06").Append("u99").Select(TeamStrip.Figure).SelectMany(f => TeamStrip.Drawings.Select(d => f + d))).Concat(new[] { "platform_plain", "grow_panel", "grow_fire", "grow_ribbon", "grow_glow" }))
                Assert.IsTrue(File.Exists(Path.Combine(pictures, needed + ".png")), needed);
            foreach (var line in list)
            {
                var size = line["size"]!.Select(v => (int)v).ToArray();
                var safe = line["safe"]!.Select(v => (int)v).ToArray();
                if (((string)line["name"]!).StartsWith("stand_", StringComparison.Ordinal) && line["reach"] is { } reach && TeamStrip.Reach.TryGetValue(((string)line["name"]!).Substring(6), out var known)) Assert.AreEqual(((int)reach[0]!, (int)reach[1]!), known, (string)line["name"]!);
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
