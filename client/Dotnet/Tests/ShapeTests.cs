using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game.UiKit;
using Game.UiKit.Tests;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>For a player who does not see the colors of the elements apart: with the switch on, a shape stands beside each of them (spec 14.4).</summary>
    [NonParallelizable]
    public sealed class ShapeTests
    {
        private static readonly string[] Elements = { "fire", "water", "earth", "light", "dark" };

        /// <summary>
        /// Pictures that wear the color of an element and tell nothing by it. Only what is not about an element, or stands beside its badge or name, may
        /// be here, with the reason.
        /// </summary>
        private const string Hero = "on the page of a hero, whose badge stands beside the name";
        private static readonly Dictionary<string, string> TellNoElement = new()
        {
            ["pill"] = "the players of a room and the word READY: their number or the word stands on it",
            ["icon_burn"] = "a flame among the signs that players send each other",
            ["portal_shine"] = "how rare a summon is: rings, stars and the torn portal say it too",
            ["light_ring"] = "the same",
            ["tear"] = "the same",
            ["tap_ring"] = "the light of a move, on a page that has the badge of the hero beside the name",
            ["burst"] = "the same",
            // The page of one hero, T-282: its boxes, its plates and the light behind him have the color of his element, and its badge stands beside his name.
            ["shine-element_fire"] = Hero,
            ["shine-element_water"] = Hero,
            ["shine-element_earth"] = Hero,
            ["shine-element_light"] = Hero,
            ["shine-element_dark"] = Hero,
            ["panel-element_fire"] = Hero,
            ["panel-element_water"] = Hero,
            ["panel-element_earth"] = Hero,
            ["panel-element_light"] = Hero,
            ["panel-element_dark"] = Hero,
            ["field-element_fire"] = Hero,
            ["field-element_water"] = Hero,
            ["field-element_earth"] = Hero,
            ["field-element_light"] = Hero,
            ["field-element_dark"] = Hero,
            ["head-element_fire"] = Hero,
            ["head-element_water"] = Hero,
            ["head-element_earth"] = Hero,
            ["head-element_light"] = Hero,
            ["head-element_dark"] = Hero,
            ["title-element_fire"] = Hero,
            ["title-element_water"] = Hero,
            ["title-element_earth"] = Hero,
            ["title-element_light"] = Hero,
            ["title-element_dark"] = Hero,
            ["pill-element_fire"] = Hero,
            ["pill-element_water"] = Hero,
            ["pill-element_earth"] = Hero,
            ["pill-element_light"] = Hero,
            ["pill-element_dark"] = Hero,
            ["grow_glow"] = "the light behind a hero who grows, on a page that has the badge of the hero beside the name",
        };

        public static IEnumerable<TestCaseData> Tests() => EveryPage.Tests();

        [TestCaseSource(nameof(Tests))]
        public async Task EveryPlace(MethodInfo test)
        {
            var bare = (await EveryPage.Of(test, true)).Values.Where(p => p.Look.ElementShapes).SelectMany(Bare).Distinct().ToArray();
            CollectionAssert.IsEmpty(bare, "only a color tells the element here");
        }

        private static IEnumerable<string> Bare(EveryPage.Page page)
        {
            foreach (var p in page.Pieces.Where(p => p.Kind != PieceKind.Word && p.Box.Width > 0 && !p.Picture.StartsWith("element_", StringComparison.Ordinal) && !TellNoElement.ContainsKey(p.Picture)))
                if (Elements.FirstOrDefault(e => p.Tint == "element_" + e || p.Picture.EndsWith("-element_" + e, StringComparison.Ordinal)) is { } element
                    && !page.Pieces.Any(b => b.Box.Width >= 28 && b.Id.StartsWith(p.Id, StringComparison.Ordinal)
                        // The frame of a hero's card can say how rare he is: then the badge on it is another one, and the element.
                        && (b.Picture.StartsWith(p.Picture.StartsWith("card", StringComparison.Ordinal) ? "element_" : "element_" + element, StringComparison.Ordinal) || b.Picture == "bone")))
                    yield return page.Name + ": " + p.Id + " " + p.Picture + " " + element;
        }

        [Test]
        public void WithoutTheSwitchNothingIsNew()
        {
            var card = new Element { Id = "X", Part = "item-card", Icon = "ring_item", Tint = "element_water" };
            var box = new Box(0, 0, 168, 168);
            Assert.IsFalse(Parts.Build(card, box, KitFiles.Plain()).Any(p => p.Id == "X/Shape"));
            var shape = Parts.Build(card, box, KitFiles.Plain().WithShapes()).Single(p => p.Id == "X/Shape");
            StringAssert.StartsWith("element_water", shape.Picture);
            card.Tint = "danger";
            Assert.IsFalse(Parts.Build(card, box, KitFiles.Plain().WithShapes()).Any(p => p.Id == "X/Shape"));
        }
    }
}
