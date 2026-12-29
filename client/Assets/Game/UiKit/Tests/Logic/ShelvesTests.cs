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
    }
}
