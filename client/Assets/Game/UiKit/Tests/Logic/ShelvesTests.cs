using System;
using System.Linq;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    public sealed class ShelvesTests
    {
        /// <summary>All of them in the sheet, none on another, and air between them.</summary>
        [Test]
        public void EachHasAPlaceOfItsOwn()
        {
            var dice = new Random(3);
            for (var round = 0; round < 50; round++)
            {
                var sizes = Enumerable.Range(0, 1 + dice.Next(40)).Select(_ => (Width: 1 + dice.Next(120), Height: 1 + dice.Next(120))).ToArray();
                var (places, width, height) = Shelves.Lay(sizes, 256);
                Assert.AreEqual((sizes.Length, 256), (places.Length, width));
                for (var i = 0; i < sizes.Length; i++)
                {
                    Assert.IsTrue(places[i].X >= 0 && places[i].Y >= 0 && places[i].X + sizes[i].Width <= width && places[i].Y + sizes[i].Height <= height);
                    for (var k = 0; k < i; k++)
                        Assert.IsTrue(places[i].X >= places[k].X + sizes[k].Width + Shelves.Air || places[k].X >= places[i].X + sizes[i].Width + Shelves.Air
                            || places[i].Y >= places[k].Y + sizes[k].Height + Shelves.Air || places[k].Y >= places[i].Y + sizes[i].Height + Shelves.Air, i + " and " + k);
                }
            }
            Assert.Throws<ArgumentException>(() => Shelves.Lay(new[] { (300, 10) }, 256));
        }

        /// <summary>Each picture is there whole, and its edge once more beside it: so the card finds nothing else when it mixes, and no line gets thinner.</summary>
        [Test]
        public void TheEdgeGoesOnBesideEachPicture()
        {
            var dice = new Random(5);
            var sizes = new[] { (Width: 26, Height: 64), (Width: 64, Height: 26), (Width: 56, Height: 56), (Width: 1, Height: 1), (Width: 500, Height: 3), (Width: 88, Height: 88) };
            var pictures = sizes.Select(s => Enumerable.Range(0, s.Width * s.Height).Select(_ => 1 + dice.Next(1_000_000)).ToArray()).ToArray();
            var sheet = new OneSheet<int>(sizes.Select((_, i) => "p" + i).ToArray(), sizes, pictures);
            for (var i = 0; i < sizes.Length; i++)
            {
                var (left, below, width, height) = sheet.Of(i);
                Assert.AreEqual(sizes[i], (width, height), "all of it is shown");
                for (var y = -1; y <= height; y++)
                    for (var x = -1; x <= width; x++)
                    {
                        if (left + x < 0 || below + y < 0 || left + x >= sheet.Width || below + y >= sheet.Height) continue;
                        var nearest = pictures[i][(Math.Min(height - 1, Math.Max(0, y)) * width) + Math.Min(width - 1, Math.Max(0, x))];
                        if (sheet.Pixels[((below + y) * sheet.Width) + left + x] != nearest) Assert.Fail($"picture {i} at {x}, {y}");
                    }
            }
            Assert.Throws<ArgumentException>(() => new OneSheet<int>(new[] { "a" }, new[] { (2, 2) }, new[] { new int[3] }));
        }

        /// <summary>
        /// The rule for a card that forgets: whatever is lost while the app is away is there again after it, also when the card comes back a picture or two later than the app. And without a return nothing is sent.
        /// </summary>
        [Test]
        public void WhatTheCardForgotComesBack([Values(0, 1, 2)] int late)
        {
            var sheet = new OneSheet<int>(new[] { "a" }, new[] { (2, 2) }, new[] { new[] { 1, 2, 3, 4 } });
            var (card, sent, isThere) = ((int[]?)sheet.Pixels.ToArray(), 0, true);
            void Picture()
            {
                if (!sheet.IsDue()) return;
                sent++;
                if (isThere) card = sheet.Pixels.ToArray();
            }
            for (var i = 0; i < 10; i++) Picture();
            Assert.AreEqual(0, sent);
            for (var round = 1; round <= 3; round++)
            {
                (card, isThere) = (null, late == 0);
                sheet.Return();
                for (var i = 0; i < 10; i++)
                {
                    if (i == late) isThere = true;
                    Picture();
                }
                CollectionAssert.AreEqual(sheet.Pixels, card!);
                Assert.AreEqual(round * OneSheet<int>.Times, sent, "and then it is quiet again");
            }
        }
    }
}
