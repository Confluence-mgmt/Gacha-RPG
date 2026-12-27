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
