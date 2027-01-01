#if !UNITY_5_3_OR_NEWER // it needs nothing of Unity, and reads picture files with what only dotnet has: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.IO;
using System.Linq;
using Game.Effects;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>No picture of an effect ends in a straight line (T-264): where its frame is, there is nothing of it, or only the point of a flame.</summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class BorderTests
    {
        /// <summary>In pixels of a painted picture, 490 wide for a cut. On the glass of a phone a pixel of it is about one.</summary>
        private const int LongestLine = 40;

        /// <summary>Stones have sides, and a tower stands on the ground with its foot.</summary>
        private static readonly string[] HasSides = { "stones", "towers" };

        private const float Solid = .5f, Empty = .05f;

        [Test]
        public void NoPaintedFireIsCutOff()
        {
            var folder = ArtsStage.InRepo("client/Assets/Art/Effects/Resources/PaintedEffects/fire/");
            if (File.ReadAllBytes(folder + PaintedBook.FileName + "_0.png")[0] != 0x89) Assert.Ignore("the pictures are not fetched: git lfs pull"); // GitHub's check has only their pointers
            var book = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(folder + PaintedBook.FileName + ".json"));
            var pages = Enumerable.Range(0, book["pages"]!.Count()).Select(i => PaintedGlass.Image.OfFile($"{folder}{PaintedBook.FileName}_{i}.png")).ToArray();
            var looked = 0;
            foreach (var one in book["pictures"]!.Where(p => !HasSides.Contains((string)p["name"]!)))
            {
                var (page, rect) = (pages[(int)one["page"]!], one["rect"]!.Select(n => (int)n).ToArray());
                int left = rect[0], top = rect[1], wide = rect[2], high = rect[3];
                float There(int x, int y) => Math.Min(1, page.Pixel(left + x, top + y).Alpha * 4); // the first quarter is the soft edge: Effects.shader
                foreach (var (side, length, at) in new (string, int, Func<int, float>)[] { ("left", high, k => There(0, k)), ("right", high, k => There(wide - 1, k)), ("top", wide, k => There(k, 0)), ("bottom", wide, k => There(k, high - 1)) })
                {
                    Assert.That(Longest(length, at), Is.LessThanOrEqualTo(LongestLine), $"{one["name"]} {one["at"]}, {side}");
                    looked++;
                }
            }
            Assert.That(looked, Is.GreaterThan(200));

            static int Longest(int length, Func<int, float> at)
            {
                int longest = 0, run = 0;
                for (var k = 0; k < length; k++) longest = Math.Max(longest, run = at(k) > Solid ? run + 1 : 0);
                return longest;
            }
        }

        [Test]
        public void TheSmallShapesEndBeforeTheirFrame()
        {
            var atlas = EffectAtlas.Paint();
            foreach (EffectCell cell in Enum.GetValues(typeof(EffectCell)))
            {
                var (x, y, size) = EffectAtlas.PlaceOf(cell);
                for (var k = 0; k < size; k++)
                    foreach (var (column, row) in new[] { (x + k, y), (x + k, y + size - 1), (x, y + k), (x + size - 1, y + k) })
                        Assert.That(atlas[((row * EffectAtlas.Width) + column) * 2] / 255f, Is.LessThanOrEqualTo(Empty), $"{cell} at {column - x}, {row - y}");
            }
        }

        /// <summary>The light of a hit, its star, the lines of speed and the bar of a name.</summary>
        [TestCase(ImpactPicture.Glow)]
        [TestCase(ImpactPicture.Burst)]
        [TestCase(ImpactPicture.Spark)]
        [TestCase(ImpactPicture.Disc)]
        public void TheLightOfAHitHasNoFrame(ImpactPicture picture)
        {
            var (wide, high) = Painter.SizeOf(picture);
            var pixels = Painter.Paint(picture);
            for (var row = 0; row < high; row++)
                for (var column = 0; column < wide; column++)
                    if (row == 0 || row == high - 1 || column == 0 || column == wide - 1) Assert.That(pixels[(((row * wide) + column) * 4) + 3] / 255f, Is.LessThanOrEqualTo(Empty), $"{column}, {row}");
        }

        /// <summary>It runs out to both sides. Above and below it has its two thin lines.</summary>
        [Test]
        public void TheBarOfANameRunsOutToBothSides()
        {
            var (wide, high) = Painter.SizeOf(ImpactPicture.Bar);
            var pixels = Painter.Paint(ImpactPicture.Bar);
            for (var row = 0; row < high; row++)
                foreach (var column in new[] { 0, wide - 1 }) Assert.That(pixels[(((row * wide) + column) * 4) + 3] / 255f, Is.LessThanOrEqualTo(Empty), $"{column}, {row}");
        }
    }
}
#endif
