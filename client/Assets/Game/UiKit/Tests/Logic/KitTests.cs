using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>T-250: what matters stands out. Three tiers of frames, four roles of letters, a quiet ground, and a color of its own for each kind of page.</summary>
    public sealed class KitTests
    {
        private static readonly Look Ours = KitFiles.Plain();

        private static Element Part(string id, string part, float x, float y, float wide, float high, Action<Element>? more = null)
        {
            var e = new Element { Id = id, Part = part, Numbers = new[] { x, y, wide, high } };
            more?.Invoke(e);
            return e;
        }

        private static Piece[] Page(string name, params Element[] parts)
        {
            var layout = new ScreenLayout(name, parts);
            return Composer.Pieces(layout, new Placing(KitFiles.Glasses[0].Glass, layout), Ours).ToArray();
        }

        /// <summary>The parts of a page that wear the top tier.</summary>
        public static string[] Jewels(IEnumerable<Piece> pieces) => pieces.Where(p => Jewel.IsOne(p.Picture)).Select(p => p.Id.Split(new[] { "/Wing" }, StringSplitOptions.None)[0]).Distinct().ToArray();

        /// <summary>PreviewFile holds every page of every feature against the same.</summary>
        [Test]
        public void OneJewelForAPage()
        {
            foreach (var layout in KitFiles.Screens.Select(KitFiles.Layout).Concat(KitFiles.GalleryPages()))
                foreach (var (_, glass) in KitFiles.Glasses)
                    Assert.That(Jewels(Composer.Pieces(layout, new Placing(glass, layout), Ours)).Length, Is.LessThanOrEqualTo(1), layout.Name);

            Element Row(int i) => Part("Claim " + i, "main-button", 700, 600 + 200 * i, 190, 140, e => (e.At, e.Text) = (Placing.List, "Claim"));
            var main = Part("Main", "main-button", 300, 1892, 480, 132, e => e.Text = "Claim all");
            CollectionAssert.AreEqual(new[] { "Main" }, Jewels(Page("x", Row(0), Row(1), main)), "the one call of the page, and not each of its rows");
            CollectionAssert.IsEmpty(Jewels(Page("x", Row(0), Row(1))), "rows alone have none");
            CollectionAssert.IsEmpty(Jewels(Page("x", Part("Main", "main-button", 300, 1892, 480, 132, e => (e.Text, e.Tint) = ("Claim all", "off")))), "what does not go calls nobody");
            CollectionAssert.AreEqual(new[] { "Yes" }, Jewels(Page("x", main, Part("Shade", "scrim", 0, 0, 1080, 2340), Part("Yes", "main-button", 560, 1270, 410, 130, e => e.Text = "Buy"))), "under a box nothing calls");
            CollectionAssert.AreEqual(new[] { "Quests" }, Jewels(Page("x", main, Part("Quests", "main-button", 367, 1300, 346, 346, e => (e.Form, e.Icon, e.Text) = ("round", "map", "Quests")))), "the largest");
            CollectionAssert.AreEqual(new[] { "Eleven" }, Jewels(Page("x", Part("One", "main-button", 30, 1760, 485, 129, e => e.Text = "1 summon"), Part("Eleven", "main-button", 575, 1760, 485, 129, e => e.Text = "11 summons"))), "of two alike the last one, where the thumb is");
            CollectionAssert.IsEmpty(Jewels(Page("x", Part("B", "second-button", 300, 1892, 480, 132, e => e.Text = "Close"), Part("T", "tab", 2, 2053, 176, 184, e => (e.Icon, e.State) = ("home", State.Selected)), Part("R", "icon-button", 2, 53, 176, 184, e => (e.Icon, e.Form) = ("star", "round")))));
        }

        /// <summary>A screen that stands there finds the same one, and keeps it when a part changes.</summary>
        [Test]
        public void ALiveScreenHasTheSameJewelAndTheSameLetters()
        {
            foreach (var layout in KitFiles.Screens.Select(KitFiles.Layout))
            {
                using var screen = new LiveScreen(layout, Way.Fade);
                var glass = KitFiles.Glasses[0].Glass;
                screen.Build(new NoSurface(), Ours, glass);
                string Told(IEnumerable<Piece> pieces) => string.Join("\n", pieces.Select(p => p.Id + " " + p.Picture + " " + p.Tint + " " + p.Bare + " " + p.WordColor));
                Assert.AreEqual(Told(Composer.Pieces(layout, new Placing(glass, layout), Ours)), Told(screen.Pieces), layout.Name);
            }
        }

        /// <summary>
        /// Title, button, text and small, each a clear step from the next, and no heavy letters for what is to be read. The letters of a fight are others: they lie on a field that moves.
        /// </summary>
        [Test]
        public void FourRolesOfLetters()
        {
            var fight = new[] { "ready", "battle", "hit", "hitSmall", "healed", "health", "mainBig" };
            var menu = Ours.Roles.Except(fight).Select(n => (Name: n, Role: Ours.Role(n))).ToArray();
            string Kind(Role r) => r.Size >= 54 ? "title" : r.Family == Ours.Font("heading") ? "button" : r.Size >= 36 ? "text" : "small";
            var kinds = menu.GroupBy(r => Kind(r.Role)).ToDictionary(g => g.Key, g => g.ToArray());
            CollectionAssert.AreEquivalent(new[] { "title", "button", "text", "small" }, kinds.Keys);
            foreach (var kind in new[] { "button", "text", "small" })
                Assert.AreEqual(1, kinds[kind].Select(r => r.Role.Size).Distinct().Count(), kind + " has one size: " + string.Join(", ", kinds[kind].Select(r => r.Name + " " + r.Role.Size)));
            Assert.That(kinds["title"].Select(r => r.Role.Size).Distinct().Count(), Is.LessThanOrEqualTo(2), "of a page, and of a box on it");
            float Size(string kind) => kinds[kind].Max(r => r.Role.Size);
            Assert.That(kinds["title"].Min(r => r.Role.Size) / Size("button"), Is.GreaterThanOrEqualTo(1.15f));
            Assert.That(Size("button") / Size("text"), Is.GreaterThanOrEqualTo(1.1f));
            Assert.That(Size("text") / Size("small"), Is.GreaterThanOrEqualTo(1.1f));
            // A value is as large as the text and stronger. Everything else that is read is light.
            var values = new[] { "number", "low", "gain", "full", "flag" }; // flag: a tag says how things stand as loudly as a value (T-282)
            foreach (var (name, role) in kinds["text"].Concat(kinds["small"])) Assert.AreEqual(values.Contains(name) ? 700 : 600, role.Weight, name);

            // What a value is can be told by its color, and what is a label is quieter than what it is the label of.
            Assert.AreEqual(3, new[] { "hp", "atk", "def" }.Select(n => Ours.Role(n).Mark).Where(m => m != "").Distinct().Count(), "each on a mark in its own color (T-282)");
            foreach (var n in new[] { "gain", "full" }) Assert.AreNotEqual(Ours.Color("text").Hex, Ours.Color(Ours.Role(n).Color).Hex, n);
            Assert.AreEqual("quiet", Ours.Role("label").Color);
            Assert.AreEqual("text", Ours.Role("number").Color);
        }

        /// <summary>Apple's smallest, 11 points, on a phone 375 points wide: 31.7 of our units. PreviewFile holds every page against it.</summary>
        [Test]
        public void NoTextIsTooSmall()
        {
            foreach (var name in Ours.Roles) Assert.That(Ours.Role(name).Size, Is.GreaterThanOrEqualTo(Smallest), name);
        }

        public const float Smallest = 11 * 1080 / 375f;

        /// <summary>A list that goes on ends with a whole row, and an arrow says so. No line of letters is ever cut while it rests at its top.</summary>
        [Test]
        public void AListEndsWithAWholeRow()
        {
            foreach (var (name, glass) in KitFiles.Glasses)
                foreach (var high in new[] { 120, 168, 236 })
                {
                    var rows = Enumerable.Range(0, 30).Select(i => Part("Row " + i, "list-row", 60, 560 + (high + 16) * i, 960, high, e => (e.At, e.Text) = (Placing.List, "A row"))).ToList();
                    rows.Insert(0, Part("Head", "panel", 60, 300, 960, 200));
                    rows.Add(Part("Back", "second-button", 16, 1909, 212, 112, e => (e.At, e.Form) = ("bottom", "back")));
                    var placing = new Placing(glass, new ScreenLayout("x", rows));
                    float end = placing.Window.Bottom, back = placing.Rect(rows.Last()).Y;
                    Assert.IsFalse(rows.Where(r => r.At == Placing.List).Select(placing.Rect).Any(r => r.Y < end - 3 && r.Bottom > end + 3), name + " " + high + ": a row is cut");
                    Assert.That(back - end, Is.InRange(0, high + 16 + 60), name + " " + high);
                    Assert.That(placing.Rect(rows[30]).Bottom - placing.ListWay, Is.LessThanOrEqualTo(end), "the last one comes out");
                }
        }

        /// <summary>An outline is for a word that lies on a picture. In a box it only makes noise, but for what is to be seen first: titles, buttons and values keep theirs (T-282, Role.Firm).</summary>
        [Test]
        public void NoOutlineInsideABox()
        {
            Element Words(string id, float y, string role = "label") => Part(id, "text", 100, y, 400, 50, e => (e.Text, e.Role) = ("1,460", role));
            var page = Page("x", Part("Place", "art", 0, 0, 1080, 2340, e => e.Art = "place"), Words("On the picture", 300), Part("Box", "panel", 60, 500, 960, 400, e => e.Text = "Values"), Words("In the box", 700),
                Part("Face", "art", 60, 1000, 960, 400, e => e.Art = "face"), Words("On the face", 1100), Part("Half", "panel", 60, 1500, 200, 400), Words("Half out", 1600), Part("Row", "list-row", 60, 2000, 960, 140, e => e.Text = "A row"));
            bool Bare(string id) => Ours.Role(page.Single(p => p.Id == id)).Outline == "";
            Assert.IsFalse(Bare("On the picture"));
            Assert.IsTrue(page.Single(p => p.Id == "Box/Title").Bare == false && !Bare("Box/Title"), "a title");
            Assert.IsTrue(Bare("In the box"));
            Assert.IsFalse(Bare("On the face"));
            Assert.IsFalse(Bare("Half out"));
            Assert.IsFalse(Bare("Row/Name"), "what a row is called");
            Assert.AreNotEqual("", Ours.Role("label").Outline, "the role itself still has one");

            // The painted button is a picture, a plain one is a box.
            Assert.IsFalse(Page("x", Part("B", "second-button", 60, 500, 353, 160, e => (e.Icon, e.Text) = ("arena", "Arena"))).Where(p => p.Kind == PieceKind.Word).Any(p => p.Bare));
            foreach (var part in new[] { "second-button", "main-button", "danger-button", "tab", "title-plate", "name-plate" })
                foreach (var state in new[] { State.Normal, State.Pressed, State.Selected })
                    Assert.IsFalse(Page("x", Part("B", part, 60, 500, 420, 112, e => (e.Text, e.State) = ("Go", state))).Where(p => p.Kind == PieceKind.Word).Any(p => p.Bare), part + " " + state);
        }

        /// <summary>48 dp on a phone 360 dp wide, on the pages of the kit. PreviewFile asks the same of every page of every feature.</summary>
        [Test]
        public void EveryTouchIsLargeEnough()
        {
            foreach (var layout in KitFiles.Screens.Select(KitFiles.Layout).Concat(KitFiles.GalleryPages()))
                foreach (var (name, glass) in KitFiles.Glasses)
                    CollectionAssert.IsEmpty(TouchesTests.TooSmall(Composer.Pieces(layout, new Placing(glass, layout), Ours).ToArray(), glass), layout.Name + " " + name);
        }

        /// <summary>A button shows the sign it was given, also one that is called like a color: the slot for a healing item was a plain green field (the long play of 1 January 2027).</summary>
        [Test]
        public void AButtonShowsItsSign()
        {
            foreach (var icon in new[] { "heal", "support", "physical", "blade", "shield" })
            {
                var button = Page("x", Part("Slot", "icon-button", 60, 500, 239, 139, e => (e.Icon, e.Text, e.Tint) = (icon, "Up to 5 stars", "tab")));
                Assert.AreEqual("icon_" + icon, button.Single(p => p.Id == "Slot/Icon").Picture);
                Assert.AreNotEqual("button-" + icon, button[0].Picture);
            }
            Assert.IsFalse(Page("x", Part("B", "second-button", 60, 500, 353, 160, e => (e.Icon, e.Text) = ("arena", "Arena"))).Any(p => p.Id == "B/Icon"), "a painted one carries it already");
        }

        /// <summary>A sign that lies under the letters is a picture too: a number on a star or on an orb, in one part or in two. Beside them it changes nothing.</summary>
        [Test]
        public void ANumberOnASignKeepsItsOutline()
        {
            Piece[] On(string art, float x) => Page("x", Part("Box", "panel", 60, 500, 960, 400), Part("Sign", "art", x, 600, 84, 84, e => (e.Art, e.Tint) = (art, "ready")), Part("Number", "text", 500, 616, 80, 52, e => (e.Text, e.Role, e.Align) = ("2", "label", "center")));
            foreach (var art in new[] { "icon_star", "orb", "orb_on", "element_fire" })
            {
                Assert.IsFalse(On(art, 498).Single(p => p.Id == "Number").Bare, art);
                Assert.IsTrue(On(art, 400).Single(p => p.Id == "Number").Bare, art + " beside it");
            }
            foreach (var part in new[] { "item-card" })
            {
                var card = Page("x", Part("Card", part, 60, 500, 220, 220, e => (e.Icon, e.Text, e.Count, e.Max) = ("blade", "Spear", 4, 5)));
                Assert.IsFalse(card.Single(p => p.Id == "Card/Star/Count").Bare, part);
            }
        }

        /// <summary>A plate that lets through what lies under it is none: a level stands on a face.</summary>
        [Test]
        public void ALevelOnAFaceKeepsItsOutline()
        {
            foreach (var form in new[] { "", "list", "team" })
            {
                var card = Page("x", Part("Card", "unit-card", 60, 500, 220, 400, e => (e.Form, e.Icon, e.Text, e.Count, e.Max) = (form, "light", "Lv 44", 1, 5)));
                foreach (var word in card.Where(p => p.Kind == PieceKind.Word)) Assert.IsFalse(word.Bare, form + " " + word.Id);
            }
        }

        /// <summary>The end pieces of the main call are its ornament. Its sign and its words begin after them, and its words end before them.</summary>
        [Test]
        public void NothingLiesOnTheEndPiecesOfTheMainCall()
        {
            foreach (var wide in new[] { 410f, 480, 485 })
                foreach (var line in new[] { null, "500" })
                    foreach (var state in new[] { State.Normal, State.Pressed })
                    {
                        var page = Page("x", Part("Main", "main-button", 60, 1760, wide, 129, e => (e.Text, e.Text2, e.Icon, e.State) = ("11 summons", line, "crystal", state)));
                        var plate = page[0];
                        Assert.IsTrue(Jewel.IsOne(plate.Picture));
                        Assert.That(page.Single(p => p.Id == "Main/Label").Box.Width, Is.GreaterThanOrEqualTo(211), "11 summons is 211 wide");
                        foreach (var p in page.Skip(1))
                        {
                            Assert.That(p.Box.X, Is.GreaterThanOrEqualTo(plate.Box.X + Ours.Slice(plate.Picture)), p.Id);
                            Assert.That(p.Box.Right, Is.LessThanOrEqualTo(plate.Box.Right - Ours.Slice(plate.Picture)), p.Id);
                        }
                    }
        }

        /// <summary>Without an outline the plate itself has to carry the words: 4.5 to 1 in every color that a part can have (WCAG 2.2, 1.4.3).</summary>
        [Test]
        public void EveryBareWordCanBeRead()
        {
            foreach (var layout in KitFiles.Screens.Select(KitFiles.Layout).Concat(KitFiles.GalleryPages()))
            {
                var pieces = Composer.Pieces(layout, new Placing(KitFiles.Glasses[0].Glass, layout), Ours).ToArray();
                var bare = pieces.Where(p => p.Bare).Select(p => p.Id).ToHashSet();
                foreach (var (id, contrast) in ReadableWords.Of(pieces, Ours)) if (bare.Contains(id)) Assert.GreaterOrEqual(contrast, 4.5f, layout.Name + " " + id);
            }
        }

        /// <summary>A page says by its color what it is about. Which one has which stands in the look, and whoever makes a new page gives it one there.</summary>
        [Test]
        public void EachKindOfPageHasAColor()
        {
            var maker = new Regex(@"^\s*(?:public |internal |private )?(?:sealed )?class (\w+) *: *(?:MenuPage|\w+Page)\b", RegexOptions.Multiline);
            var pages = Directory.GetFiles(Path.Combine(KitFiles.Assets, "Game"), "*.cs", SearchOption.AllDirectories).Where(f => !f.Contains(Path.DirectorySeparatorChar + "Tests" + Path.DirectorySeparatorChar))
                .SelectMany(f => maker.Matches(File.ReadAllText(f)).Select(m => m.Groups[1].Value)).Distinct().OrderBy(n => n, StringComparer.Ordinal).ToArray();
            Assert.That(pages.Length, Is.GreaterThan(50));
            CollectionAssert.IsEmpty(pages.Where(p => Ours.HueOf(p) == ""), "pages without a line under 'page' in look.json");

            string Row(string page) => Page(page, Part("R", "list-row", 60, 500, 960, 140, e => (e.Text, e.Text2) = ("A row", "Its line")))[0].Picture;
            var kinds = pages.Select(Ours.HueOf).Distinct().ToArray();
            Assert.That(kinds.Length, Is.InRange(5, 9));
            foreach (var kind in kinds)
                foreach (var plate in new[] { "row-", "panel-" }) Assert.IsTrue(Ours.Has(plate + kind), plate + kind);
            Assert.AreNotEqual(Row("UnitsPage"), Row("RaidPage"));
            Assert.AreNotEqual(Row("ShopPage"), Row("RaidPage"));
            Assert.AreEqual("row-panel", Row("nobody knows it"));
        }

        /// <summary>The ground steps back: dark and nearly without color. Rows are a clear step brighter, and buttons brighter than what rows say in them.</summary>
        [Test]
        public void TheGroundIsQuietAndAButtonIsBrightest()
        {
            foreach (var ground in new[] { "night", "well", "bar_ground" })
            {
                Assert.That(Lightness(Ours.Color(ground)), Is.LessThanOrEqualTo(12), ground);
                Assert.That(Chroma(Ours.Color(ground)), Is.LessThanOrEqualTo(8), ground);
            }
            double row = Lightness(Ours.Plate("row"));
            // A row has two layers since T-282: its head has the strong color, and what is small stands on the field below, which is nearly black, so that the color stands only where the name is.
            double field = Lightness(Ours.Plate("panel_"));
            Assert.That(field, Is.InRange(8, 20), "the field of a row");
            Assert.That(row, Is.InRange(field + 6, 46), "its head");
            foreach (var button in new[] { "button", "danger", "heal" }) Assert.That(Lightness(Ours.Plate(button)), Is.GreaterThan(field + 12), button);
            Assert.That(Lightness(Ours.Plate("main")), Is.GreaterThan(Lightness(Ours.Plate("button")) + 20), "gold is the only thing that shines");
        }

        /// <summary>
        /// The pictures themselves, where they are there and not only their pointers. A painted surface without a cut across it, a bevelled rim, a shadow under it, and another picture for a finger on it.
        /// The first finish had a hard band of light, and six blind judges did not like it (1 January 2027).
        /// </summary>
        [Test]
        public void ThePicturesKeepTheTiers()
        {
            var folder = Path.Combine(KitFiles.LookFile(Look.Plain), "Pictures");
            byte[] File_(string name) => File.ReadAllBytes(Path.Combine(folder, name + ".png"));
            if (!KitFiles.IsPicture(File_("button"))) Assert.Ignore("the pictures are not here, only their pointers (Git LFS)");
            foreach (var name in new[] { "button-button", "button-danger", "button-physical", "button-heal", "button-support", "main-main", "call-main" })
            {
                var (wide, step, rows) = ReadableWords.Rows(File_(name));
                float Row(byte[] r, int s) => Enumerable.Range(wide / 2 - 8, 16).Average(x => Light(r, x * s));
                var body = rows.Select(r => Row(r, step)).ToArray();
                for (var y = rows.Length / 4; y < rows.Length * 3 / 4; y++) Assert.That(Math.Max(body[y], body[y + 1]) / Math.Min(body[y], body[y + 1]), Is.LessThan(1.12f), name + ": a cut at " + y);
                Assert.That(body[rows.Length * 3 / 4], Is.LessThan(body[rows.Length / 4]), name + ": the light comes from above");
                Assert.That(Enumerable.Range(1, 6).Max(y => Light(rows[y], wide / 2 * step)), Is.GreaterThan(body[rows.Length / 4] * 1.1f), name + ": the upper rim catches it");
                Assert.That(rows[rows.Length - 2][wide / 2 * step + 3], Is.InRange(1, 250), name + ": it throws a shadow");
                var (_, down, pressed) = ReadableWords.Rows(File_(name + "_down"));
                Assert.That(Row(pressed[rows.Length / 3], down), Is.LessThan(body[rows.Length / 3] * .6f), name + "_down");
            }
            // Cells, rows and plain boxes have one thin edge; a window has the rich one.
            int Metal(string name)
            {
                var (wide, step, rows) = ReadableWords.Rows(File_(name));
                var row = rows[rows.Length / 4];
                var inside = Light(row, wide * 2 / 3 * step);
                return Enumerable.Range(wide - 24, 24).Count(x => row[x * step + 3] > 128 && Light(row, x * step) > inside * 1.6f + .02f);
            }
            foreach (var name in Kinds().SelectMany(k => new[] { "row-" + k, "panel-" + k }).Concat(new[] { "tab-tab" })) Assert.That(Metal(name), Is.LessThanOrEqualTo(4), name + ": one thin edge");
            Assert.That(Metal("popup-raised"), Is.GreaterThan(4));
            Assert.That(Metal("window"), Is.GreaterThan(4), "a large panel has it too, narrower");
        }

        /// <summary>The contrast of a bare word is reckoned with the color that the look gives for a plate. So no picture may be brighter under its words than that color says. On gold they are light too, with an outline, since T-282.</summary>
        [Test]
        public void NoPlateIsBrighterThanItsColorSays()
        {
            var folder = Path.Combine(KitFiles.LookFile(Look.Plain), "Pictures");
            var names = Kinds().SelectMany(k => new[] { "row-" + k, "panel-" + k, "title-" + k }).Where(n => n != "title-panel").Concat(new[] { "row-heal", "row-title", "row-button", "row-bar", "row-off", "window", "bar_top-bar", "bar_bottom-bar", "call-main", "main-main_down", "call-main_down", "button-button_down", "band_points-danger", "band_points-support", "ribbon-danger", "ribbon-heal", "pill-physical", "button-button", "button-danger", "button-heal", "button-support", "button-physical", "main-main", "tab-tab", "tab_on-chosen", "title-title", "popup-raised", "panel-well", "panel-off", "pill-well", "pill-title", "pill-chosen", "back-button", "card-waiting" });
            var faults = new List<string>();
            foreach (var name in names)
            {
                var file = File.ReadAllBytes(Path.Combine(folder, name + ".png"));
                if (!KitFiles.IsPicture(file)) Assert.Ignore("the pictures are not here, only their pointers (Git LFS)");
                var (wide, step, rows) = ReadableWords.Rows(file);
                // A button glows at its upper third and at its foot, and is darker where its letters stand.
                var glows = name.StartsWith("button-", StringComparison.Ordinal) || name.StartsWith("back-", StringComparison.Ordinal) || name is "tab-tab" or "tab_on-chosen";
                var lights = rows.Take(glows ? rows.Length * 4 / 5 : Hangs(name) ? rows.Length * 3 / 4 : rows.Length * 7 / 8).Skip(glows ? rows.Length * 21 / 50 : rows.Length / (name.EndsWith("_down", StringComparison.Ordinal) ? 4 : 8)).SelectMany(r => Enumerable.Range(wide / 3, wide / 3).Select(x => Light(r, x * step))).ToArray();
                var c = Ours.PlateOf(new Piece("", PieceKind.Picture, default) { Picture = name })!.Value;
                var says = Light(new[] { (byte)Math.Round(c.R * 255), (byte)Math.Round(c.G * 255), (byte)Math.Round(c.B * 255) }, 0);
                if (lights.Max() > says + .006f) faults.Add(name + ": " + lights.Min() + " to " + lights.Max() + ", says " + says);
            }
            CollectionAssert.IsEmpty(faults);
        }

        /// <summary>It throws a shadow, and above that lies its lower rim: no words come there.</summary>
        private static bool Hangs(string name) => name.StartsWith("button-", StringComparison.Ordinal) || name.StartsWith("ribbon", StringComparison.Ordinal) || name.StartsWith("band_points", StringComparison.Ordinal);

        private static IEnumerable<string> Kinds() => Ours.Names.Where(n => n.StartsWith("color.hue_", StringComparison.Ordinal)).Select(n => n.Substring(6)).Append("panel");

        private static float Linear(float v) => v <= .04045f ? v / 12.92f : (float)Math.Pow((v + .055) / 1.055, 2.4);
        private static float Light(byte[] row, int at) => .2126f * Linear(row[at] / 255f) + .7152f * Linear(row[at + 1] / 255f) + .0722f * Linear(row[at + 2] / 255f);

        // CIELAB, D65: https://www.w3.org/TR/css-color-4/#lab-colors
        private static (double L, double A, double B) Lab(Paint c)
        {
            double r = Linear(c.R), g = Linear(c.G), b = Linear(c.B);
            static double F(double t) => t > 216 / 24389.0 ? Math.Pow(t, 1 / 3.0) : (24389 / 27.0 * t + 16) / 116;
            double x = F((.4124 * r + .3576 * g + .1805 * b) / .9505), y = F(.2126 * r + .7152 * g + .0722 * b), z = F((.0193 * r + .1192 * g + .9505 * b) / 1.089);
            return (116 * y - 16, 500 * (x - y), 200 * (y - z));
        }

        private static double Lightness(Paint c) => Lab(c).L;
        private static double Chroma(Paint c) => Math.Sqrt(Lab(c).A * Lab(c).A + Lab(c).B * Lab(c).B);

        private sealed class NoSurface : IKitSurface
        {
            public float ListAt { get; set; }
            public void List(Box window, float high) { }
            public void Put(string part, Box box, IReadOnlyList<Piece> pieces, bool inList) { }
            public void Move(string part, Box box) { }
            public void Alter(string part, Piece piece) { }
            public void Touch(string part, Box place, Hand touch) { }
            public void Light(string part, Box place) { }
            public void Pose(string part, Pose pose) { }
            public void LetThrough() { }
            public void Vanish() { }
            public void Hold(string part, IKitSurface before) { }
            public IReadOnlyList<Box> InkOf(Piece piece) => Array.Empty<Box>();
            public void ShowWords(bool on) { }
            public void Dispose() { }
        }
    }
}
