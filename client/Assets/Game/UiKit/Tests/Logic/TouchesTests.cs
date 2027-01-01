using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace Game.UiKit.Tests
{
    public sealed class TouchesTests
    {
        private static readonly Box Glass = new Box(0, 60, 1080, 1800);

        private static Box[] Spread(params Box[] boxes) => Touches.Spread(boxes.Select(b => (b, false)).ToArray(), null, Glass);

        /// <summary>To both sides alike, and where a neighbour or the edge of the glass stands, to the other one.</summary>
        [Test]
        public void APlaceGrowsIntoWhatIsFree()
        {
            Assert.AreEqual(new Box(290, 490, 144, 144), Spread(new Box(300, 500, 124, 124))[0]);
            Assert.AreEqual(new Box(0, 490, 144, 144), Spread(new Box(4, 500, 124, 124))[0], "the edge of the glass");
            Assert.AreEqual(new Box(300, 60, 300, 144), Spread(new Box(300, 62, 300, 100))[0], "the camera");
            Assert.AreEqual(new Box(300, 500, 300, 160), Spread(new Box(300, 500, 300, 160))[0], "a large one stays");
        }

        [Test]
        public void TwoNeverShareAPlace()
        {
            var two = Spread(new Box(300, 500, 300, 100), new Box(300, 620, 300, 100));
            Assert.AreEqual(610, two[0].Bottom, .01f);
            Assert.AreEqual(610, two[1].Y, .01f, "the middle between them");
            Assert.AreEqual((144f, 144f), (two[0].Height, two[1].Height));
            var beside = Spread(new Box(300, 500, 300, 160), new Box(300, 670, 300, 124), new Box(300, 794, 300, 200));
            Assert.AreEqual(660, beside[1].Y, .01f, "a large one needs nothing, so the small one has all between them");
            var narrow = Spread(new Box(300, 400, 300, 100), new Box(300, 510, 300, 100), new Box(300, 620, 300, 100));
            Assert.AreEqual(110, narrow[1].Height, .01f, "no more than there is");
        }

        /// <summary>What stands still does not grow into the window of a list. Its rows stand only beside other rows.</summary>
        [Test]
        public void AListKeepsItsWindow()
        {
            var window = new Box(0, 600, 1080, 800);
            var places = Touches.Spread(new[] { (new Box(40, 490, 300, 100), false), (new Box(40, 610, 300, 100), true) }, window, Glass);
            Assert.AreEqual(600, places[0].Bottom, .01f);
            Assert.AreEqual(456, places[0].Y, .01f);
            Assert.AreEqual(144, places[1].Height, .01f);
        }

        // ---- every page

        /// <summary>
        /// What is smaller yet, by the id of its part, and how small it is: the places of the table of R59 leave no more, or the page is another ticket's. None of them may get smaller, and no new one may come.
        /// </summary>
        private static readonly (string Id, float Least, string Why)[] Smaller =
        {
            ("News|Items", 138, "three in a row, as the table of R59 has them"),
            ("Previous|Next|Before|Next/.*|Before/.*|After/.*", 122, "an arrow at the edge of the glass: the finger comes from there"),
            ("Menu|Auto|Speed|Item .*", 124, "the fight and its results: other tickets build there"),
            ("Fill", 124, "between the materials and the main button"),
            ("NewCode", 142, "between the tabs and the list"),
            ("Ranking|Find", 127, "the head of the board, as the table of R59 has it"),
            ("(Row|Around|Coming)/.*|Near/.*|Me/Row|More", 130, "a row as wide as the page: as many as the table of R59 has"),
            ("Met/.*", 124, "four in a box"),
            ("Back|Add|Second/.*|Search|Favourites|Filter|Settings", 126, "two rows of small buttons close to each other"),
            ("More/.*", 133, "five cards beside each other"),
            ("year-.*", 142, "a keypad"),
            ("Who/.*", 124, "right over the list, as the table of R59 has them"),
            ("Stop", 124, "over the tabs"),
        };

        /// <summary>At least 48 dp on a phone 360 dp wide, on every page of the game: PreviewFile asks for each of them.</summary>
        public static IEnumerable<string> TooSmall(IReadOnlyList<Piece> pieces, Glass glass)
        {
            var sheet = pieces.ToList().FindLastIndex(p => p.Counts == "scrim"); // nobody can press what is under it
            foreach (var p in pieces.Skip(sheet + 1))
            {
                if (!(p.Hit is { } hit) || !(hit.Within(new Box(0, -9000, glass.Width, 90000)) is { } seen) || seen.Width < hit.Width / 2) continue; // it waits beside the glass
                var least = Smaller.Where(s => Regex.IsMatch(p.Id, "^(" + s.Id + ")$")).Select(s => s.Least).DefaultIfEmpty(Touches.Finger).Min();
                var is_ = Math.Min(seen.Width, seen.Height);
                if (is_ < least - 1.5f) yield return FormattableString.Invariant($"{p.Id} {seen.Width:0} x {seen.Height:0}");
            }
        }
    }
}
