using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    /// <summary>The measure itself, on small pages: what must be red is red. So a page of any feature can be held against it.</summary>
    public sealed class ReadableWordsTests
    {
        private static Element Part(string id, string part, float y, float high, string? art = null, string? tint = null, string? role = null) =>
            new Element { Id = id, Part = part, Numbers = new[] { 0, y, 1080, high }, Art = art, Tint = tint, Role = role, Text = part == "text" ? "Quiet words" : null };

        private static float Contrast(params Element[] parts) => Of(KitFiles.Glasses[0].Glass, parts);
        private static float Of(Glass glass, params Element[] parts)
        {
            var look = KitFiles.Plain();
            var layout = new ScreenLayout("page", parts);
            return ReadableWords.Of(Composer.Pieces(layout, new Placing(glass, layout), look).ToArray(), look).Single().Contrast;
        }

        [Test]
        public void QuietWordsNeedAGround()
        {
            Element scene = Part("Scene", "art", 0, 2340, "place"), quiet = Part("Words", "text", 500, 60, role: "quiet"), plate = Part("Plate", "panel", 400, 260);
            Assert.Less(Contrast(quiet), 4.5f, "nothing is known of what lies there");
            Assert.Less(Contrast(scene, quiet), 4.5f, "straight on the backdrop, over its brightest place");
            Assert.Less(Contrast(plate, scene, quiet), 4.5f, "the panel is behind the backdrop");
            Assert.Less(Contrast(scene, Part("Plate", "panel", 520, 260), quiet), 4.5f, "half of the words are beside the panel");
            Assert.GreaterOrEqual(Contrast(scene, plate, quiet), 5);
            Assert.GreaterOrEqual(Contrast(scene, Part("Ground", "art", 400, 900, "ground", "night"), quiet), 5);
            Assert.GreaterOrEqual(Contrast(scene, Part("Words", "text", 500, 60, role: "smallQuiet")), 5, "these have an outline");
        }

        [Test]
        public void WhatLiesOverThemCounts()
        {
            var words = Part("Words", "text", 500, 60, role: "label");
            Assert.Less(Contrast(words, Part("Edge", "art", 440, 100, "edge_foot", "night")), 4.5f, "the dark end of a fade");
            Assert.GreaterOrEqual(Contrast(words, Part("Edge", "art", 490, 400, "edge_foot", "night")), 5, "its light end");
            Assert.GreaterOrEqual(Contrast(Part("Edge", "art", 440, 100, "edge_foot", "night"), words), 5, "it is behind them");
            Assert.Less(Contrast(words, Part("Veil", "art", 440, 200, "nobody_knows_it", "night")), 4.5f);
        }
    }
}
