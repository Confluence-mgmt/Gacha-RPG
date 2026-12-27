using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// A look may paint a plate for one color (button-heal) or for the very sign a button shows (button-arena). Those are drawn as they are
    /// painted. A look without them is tinted as before. It is decided before a piece is made, so it is the same in both UI systems.
    /// </summary>
    public sealed class PaintedTests
    {
        private static readonly Box Place = new Box(0, 0, 353, 160);

        private static Look With(params string[] pictures) => Look.Parse("Painted",
            "{\"slice\":{" + string.Join(",", pictures.Select(p => "\"" + p + "\":{\"$value\":{\"value\":30,\"unit\":\"px\"}}")) + "}}", Look.Parse(Look.Plain, Bare()));

        /// <summary>The tokens of the plain look without any painted plate, whatever that look brings by now.</summary>
        private static string Bare()
        {
            var tokens = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(KitFiles.LookFile(Look.Plain), "look.json")));
            foreach (var group in new[] { "slice", "sliceDown" })
                foreach (var own in ((Newtonsoft.Json.Linq.JObject)tokens[group]!).Properties().Where(p => p.Name.Contains('-')).ToArray()) own.Remove();
            return tokens.ToString();
        }

        private static IReadOnlyList<Piece> Draw(Look look, string part, string? icon, string? tint, State state = State.Normal, string form = "") =>
            Parts.Build(new Element { Id = "X", Part = part, Icon = icon, Tint = tint, State = state, Form = form, Text = "Go" }, Place, look);

        [Test]
        public void ALookWithoutThemIsTintedAsBefore()
        {
            var plate = Draw(With(), "second-button", "arena", "heal");
            Assert.AreEqual(("button", "heal"), (plate[0].Picture, plate[0].Tint));
            Assert.AreEqual(1, plate.Count(p => p.Picture == "icon_arena"));
        }

        [Test]
        public void APlateForAColorIsNotTintedAndKeepsItsSign()
        {
            var plate = Draw(With("button-heal"), "second-button", "arena", "heal");
            Assert.AreEqual(("button-heal", ""), (plate[0].Picture, plate[0].Tint));
            Assert.AreEqual(1, plate.Count(p => p.Picture == "icon_arena"));
            Assert.AreEqual(("button", "danger"), (Draw(With("button-heal"), "second-button", "arena", "danger")[0].Picture, "danger"), "another color");
        }

        /// <summary>The sign of an element is an icon like any other for a button. Its picture is the badge, in its own colors and not in those of the button.</summary>
        [TestCase("icon-button", "round")]
        [TestCase("icon-button", "")]
        [TestCase("second-button", "round")]
        [TestCase("second-button", "")]
        public void AnElementIsASignToo(string part, string form)
        {
            Piece Sign(Look look, string? tint, State state = State.Normal) => Draw(look, part, "element_water", tint, state, form).Single(p => p.Id == "X/Icon");
            Assert.AreEqual(("element_water", "element_water"), (Sign(With(), null).Picture, Sign(With(), null).Tint));
            Assert.AreEqual(("element_water-element_water", ""), (Sign(With("element_water-element_water"), null).Picture, Sign(With("element_water-element_water"), null).Tint));
            Assert.AreEqual(("element_water-element_water", ""), (Sign(KitFiles.Plain(), null).Picture, Sign(KitFiles.Plain(), null).Tint), "our own look");
            foreach (var gray in new[] { Sign(KitFiles.Plain(), "off"), Sign(KitFiles.Plain(), null, State.Disabled) })
                Assert.AreEqual(("element_water", "faded"), (gray.Picture, gray.Tint), "what is closed has no color");
        }

        /// <summary>
        /// The painted pictures of our own look are found by their line under slice. Without it the page tints the painted picture once more:
        /// gold and iron go nearly black, and nothing says so. A line without a file is worse, Unity throws.
        /// </summary>
        [Test]
        public void EveryPaintedPictureHasItsLineAndEveryLineItsPicture()
        {
            var folder = System.IO.Path.Combine(KitFiles.LookFile(Look.Plain), "Pictures");
            var files = System.IO.Directory.GetFiles(folder, "*.png").Select(f => System.IO.Path.GetFileNameWithoutExtension(f)!).ToArray();
            var tokens = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(System.IO.Path.Combine(KitFiles.LookFile(Look.Plain), "look.json")));
            var lines = ((Newtonsoft.Json.Linq.JObject)tokens["slice"]!).Properties().Select(p => p.Name).Where(n => !n.StartsWith("$", StringComparison.Ordinal)).ToArray();
            CollectionAssert.IsEmpty(files.Where(f => f.Contains('-')).Except(lines), "painted, but no page ever shows it");
            CollectionAssert.IsEmpty(lines.Except(files), "asked for, but there is no such picture");
            // The ones that every page stands on. Whoever takes one away has to say so here.
            foreach (var twin in new[] { "panel-panel", "row-panel", "title-title", "popup-raised", "tab-tab", "tab_on-chosen", "back-button", "pill-well", "pill-title", "pill-chosen", "button-button", "button-heal", "main-main", "disc-map", "disc-map_down", "bar_top-bar", "bar_top-panel" })
                CollectionAssert.Contains(lines, twin);
            // Gray ones that live from their tint.
            foreach (var gray in new[] { "speech-raised", "button-tab", "ribbon-title", "flag-title", "line-title" }) CollectionAssert.DoesNotContain(files, gray);
        }

        /// <summary>The words that stand on a panel, against its color: 4.5 to 1 for small text (WCAG 2.2, 1.4.3).</summary>
        [Test]
        public void WordsCanBeReadOnAPanel()
        {
            var look = KitFiles.Plain();
            float Light(string name) => LightOf(look.Color(name), 1);
            foreach (var word in new[] { "text", "quiet", "skillText", "gain" })
                foreach (var ground in new[] { "panel", "raised", "well" })
                {
                    float a = Light(word), b = Light(ground);
                    Assert.GreaterOrEqual((Math.Max(a, b) + .05f) / (Math.Min(a, b) + .05f), 4.5f, word + " on " + ground);
                }
        }

        /// <summary>
        /// What is locked is a gray plate in the color "off", with the words in "offText". The plate dims its color by the gray it is painted in:
        /// Brightest is the lightest gray under any words (pill.png, 199). Where the pictures themselves are there and not only their pointers,
        /// they are measured too.
        /// </summary>
        [Test]
        public void WordsOnALockedPlateCanBeRead()
        {
            const float Brightest = 200 / 255f;
            var look = KitFiles.Plain();
            Assert.GreaterOrEqual((LightOf(look.Color("offText"), 1) + .05f) / (LightOf(look.Color("off"), Brightest) + .05f), 4.5f);
            // The band is painted white, so it takes a dark color: that of a fallen unit's card (CardPanel).
            Assert.GreaterOrEqual((LightOf(look.Color("offText"), 1) + .05f) / (LightOf(look.Color("shade"), 1) + .05f), 4.5f, "band");
            foreach (var name in new[] { "pill", "speech", "button_flat", "main_flat" })
            {
                var file = System.IO.File.ReadAllBytes(System.IO.Path.Combine(KitFiles.LookFile(Look.Plain), "Pictures", name + ".png"));
                if (KitFiles.IsPicture(file)) Assert.LessOrEqual(Lightest(file), Brightest, name);
            }
        }

        private static float LightOf(Paint c, float dim)
        {
            float One(float v) => v <= .04045f ? v / 12.92f : (float)Math.Pow((v + .055) / 1.055, 2.4);
            return .2126f * One(c.R * dim) + .7152f * One(c.G * dim) + .0722f * One(c.B * dim);
        }

        /// <summary>
        /// The lightest part of a gray picture where words can lie, 0 to 1: the middle half across, three fifths down. Eight bits a color, not
        /// interlaced. https://www.w3.org/TR/png-3/#9Filters
        /// </summary>
        private static float Lightest(byte[] file)
        {
            int Four(int at) => file[at] << 24 | file[at + 1] << 16 | file[at + 2] << 8 | file[at + 3];
            int wide = Four(16), high = Four(20), step = file[25] == 6 ? 4 : file[25] == 2 ? 3 : throw new NotSupportedException("color type " + file[25]);
            Assert.AreEqual((8, 0), ((int)file[24], (int)file[28]));
            using var packed = new System.IO.MemoryStream();
            for (var at = 8; at < file.Length; at += Four(at) + 12)
                if (file[at + 4] == 'I' && file[at + 5] == 'D') packed.Write(file, at + 8, Four(at));
            packed.Position = 2; // the head of zlib
            using var rows = new System.IO.MemoryStream();
            using (var unzip = new System.IO.Compression.DeflateStream(packed, System.IO.Compression.CompressionMode.Decompress)) unzip.CopyTo(rows);
            var data = rows.ToArray();
            byte[] above = new byte[wide * step], row = new byte[wide * step];
            var most = 0f;
            for (var y = 0; y < high; y++)
            {
                var from = y * (wide * step + 1);
                for (var i = 0; i < row.Length; i++)
                {
                    int left = i < step ? 0 : row[i - step], up = above[i], corner = i < step ? 0 : above[i - step], guess = left + up - corner;
                    int a = Math.Abs(guess - left), b = Math.Abs(guess - up), c = Math.Abs(guess - corner);
                    row[i] = (byte)(data[from + 1 + i] + (data[from] switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, _ => a <= b && a <= c ? left : b <= c ? up : corner }));
                }
                if (y >= high / 5 && y < high * 4 / 5)
                    for (var x = wide / 4; x < wide * 3 / 4; x++)
                        most = Math.Max(most, (.2126f * row[x * step] + .7152f * row[x * step + 1] + .0722f * row[x * step + 2]) / 255);
                (above, row) = (row, above);
            }
            return most;
        }

        /// <summary>A tab without a sign may ask for smaller letters: a filter has seven of them side by side.</summary>
        [Test]
        public void ATabTakesTheRoleItAsksFor()
        {
            string Role(string? role, State state) => Parts.Build(new Element { Id = "X", Part = "tab", Text = "Awaken", Role = role, State = state }, Place, With()).Single(p => p.Text == "Awaken").Role!;
            Assert.AreEqual(("tab", "tabOn"), (Role(null, State.Normal), Role(null, State.Selected)));
            Assert.AreEqual(("small", "small"), (Role("small", State.Normal), Role("small", State.Selected)));
        }

        /// <summary>A tall picture loses its best part on a wide card, so a look may bring another cut of it. The ground itself stays as it is.</summary>
        [Test]
        public void ABannerTakesItsOwnCutOfAPicture()
        {
            string? Art(Look look, string? art) => Parts.Build(new Element { Id = "X", Part = "banner-card", Text = "Go", Art = art }, Place, look).Single(p => p.Id == "X/Art").Picture;
            Assert.AreEqual("place", Art(With(), null));
            Assert.AreEqual("place-banner", Art(With("place-banner"), null));
            Assert.AreEqual("place-banner", Art(With("place-banner"), "place"));
            Assert.AreEqual("face3", Art(With("place-banner"), "face3"), "another picture");
            Assert.AreEqual("place-banner", Art(Look.Parse(Look.Plain, System.IO.File.ReadAllText(System.IO.Path.Combine(KitFiles.LookFile(Look.Plain), "look.json"))), "place"), "ours brings one");
            Assert.AreEqual("place", Draw(With("place-banner"), "art", null, null)[0].Picture, "not a banner");
        }

        /// <summary>The sign is in the painting already, so it is not drawn twice, and the word takes the whole width.</summary>
        [Test]
        public void APlateForASignCarriesIt()
        {
            foreach (var (part, form, picture, icon) in new[] { ("second-button", "", "button", "arena"), ("icon-button", "", "button", "gift"), ("main-button", "round", "disc", "map"), ("icon-button", "round", "disc", "star"), ("tab", "", "tab", "units") })
            {
                var pieces = Draw(With(picture + "-" + icon, picture + "-heal"), part, icon, "heal", State.Normal, form);
                Assert.AreEqual((picture + "-" + icon, ""), (pieces[0].Picture, pieces[0].Tint), part + form);
                Assert.IsFalse(pieces.Any(p => p.Picture == "icon_" + icon), part + form);
                Assert.IsTrue(pieces.Any(p => p.Text == "Go"), part + form);
            }
            var word = Draw(With("button-arena"), "second-button", "arena", null).Single(p => p.Text == "Go").Box;
            Assert.AreEqual(Place.MiddleX, word.MiddleX, .5f);
        }

        [Test]
        public void PressedIsAnotherPictureOrGoesDark()
        {
            Assert.AreEqual("button-arena_down", Draw(With("button-arena", "button-arena_down"), "second-button", "arena", null, State.Pressed)[0].Picture);
            var dark = Draw(With("button-arena"), "second-button", "arena", null, State.Pressed);
            Assert.AreEqual(("button-arena", "edge_down"), (dark[0].Picture, dark[1].Picture));
        }

        /// <summary>What takes no tap, or only says why not, never wears the bright painting.</summary>
        [Test]
        public void LockedAndDullStayGray()
        {
            var look = With("button-arena", "button-heal");
            Assert.AreEqual(("button_flat", "off"), (Draw(look, "second-button", "arena", "heal", State.Disabled)[0].Picture, Draw(look, "second-button", "arena", "heal", State.Disabled)[0].Tint));
            var dull = Draw(look, "second-button", "arena", "off");
            Assert.AreEqual(("button", "off"), (dull[0].Picture, dull[0].Tint));
        }

        /// <summary>A picture that is no plate, such as the emblem in the top bar, can have its own painting for a color too.</summary>
        [Test]
        public void AnyPictureCanBePaintedForAColor()
        {
            var art = Parts.Build(new Element { Id = "X", Part = "art", Art = "icon_arena", Tint = "skill" }, Place, With("icon_arena-skill"));
            Assert.AreEqual(("icon_arena-skill", ""), (art[0].Picture, art[0].Tint));
        }

        /// <summary>The gem of an element can have its own painting, and is still tinted where a look has none.</summary>
        [Test]
        public void AGemCanBePaintedForItsElement()
        {
            Piece Gem(Look look) => Draw(look, "unit-card", "water", null).Single(p => p.Id == "X/Element");
            Assert.AreEqual(("element_water", "element_water"), (Gem(With()).Picture, Gem(With()).Tint));
            Assert.AreEqual(("element_water-element_water", ""), (Gem(With("element_water-element_water")).Picture, Gem(With("element_water-element_water")).Tint));
        }

        /// <summary>A portrait keeps its shape on every card: it covers its place, or its place is square.</summary>
        [Test]
        public void AFaceIsNeverStretched()
        {
            foreach (var (form, box) in new[] { ("", new Box(0, 0, 190, 300)), ("medium", new Box(0, 0, 300, 420)), ("battle", new Box(0, 0, 258, 268)), ("list", new Box(0, 0, 168, 168)) })
            {
                var face = Parts.Build(new Element { Id = "X", Part = "unit-card", Form = form, Icon = "fire", Text = "Go", Max = 2 }, box, With()).Single(p => p.Id == "X/Face");
                Assert.IsTrue(face.Cover || Math.Abs(face.Box.Width - face.Box.Height) < .01f, form);
            }
        }
    }
}
