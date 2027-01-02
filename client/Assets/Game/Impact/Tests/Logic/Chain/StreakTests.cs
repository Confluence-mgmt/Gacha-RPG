using System;
using System.Linq;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>A streak is a stroke of light and no bar: it tapers, it fades, and nothing that is flat and hard lies over anybody (T-264).</summary>
    public sealed class StreakTests
    {
        [Test]
        public void ItTapersAndFades()
        {
            var (wide, high) = Painter.SizeOf(ImpactPicture.Spark);
            var pixels = Painter.Paint(ImpactPicture.Spark);
            float At(int column, int row) => pixels[(((row * wide) + column) * 4) + 3] / 255f;
            var thick = Enumerable.Range(0, wide).Select(c => Enumerable.Range(0, high).Sum(r => At(c, r))).ToArray();
            var thickest = Array.IndexOf(thick, thick.Max());
            Assert.That(thickest, Is.InRange(wide / 2, wide * 9 / 10), "nearer to its head");
            Assert.That(thick[wide / 8], Is.LessThan(thick.Max() * .15f), "its tail is thin");
            Assert.That(thick[wide - 3], Is.LessThan(thick.Max() * .5f), "and so is its head");
            for (var c = 1; c < thickest; c++) Assert.That(thick[c], Is.GreaterThanOrEqualTo(thick[c - 1] - (.02f * thick.Max())), "it only grows, column " + c);
            for (var c = 0; c < wide * 9 / 10; c++) // its very head is a point
                for (var r = 1; r < high; r++) Assert.That(Math.Abs(At(c, r) - At(c, r - 1)), Is.LessThan(.3f), $"no hard side, {c}, {r}");
        }
    }
}
