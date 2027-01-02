using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.FirstSession;
using Game.FirstSession.Tests;
using Game.Impact.Tests;
using Game.Menu;
using Game.Menu.Tests;
using Game.UiKit;
using NUnit.Framework;

namespace Game.Client.Tests
{
    /// <summary>T-266, 4: two painted figures, a portrait in an arch and a small pixel figure stood side by side under "Your team is ready".</summary>
    public sealed class TeamStageTests
    {
        private static string PictureOf(string unit) => System.IO.Directory.GetFiles(System.IO.Path.Combine(PaperMenu.Repo, "client/Assets"), Things.Figure(unit) + ".png", System.IO.SearchOption.AllDirectories).Single();

        /// <summary>The numbers of Stand are those of the pictures, so an exchanged picture does not stand in the air or leave the glass.</summary>
        [Test]
        public void TheNumbersAreThoseOfThePictures()
        {
            if (!PaintedGlass.IsFetched) Assert.Ignore("the pictures are not fetched: git lfs pull");
            foreach (var unit in SpeakerTests.Reachable())
            {
                Assert.IsTrue(Stand.Knows(unit), unit + " has no line in Stand");
                var (one, image) = (Stand.Of(unit), PaintedGlass.Image.OfFile(PictureOf(unit)));
                Assert.AreEqual((Stand.Wide, Stand.High), ((float)image.Wide, (float)image.High), unit);
                int left = image.Wide, top = image.High, right = 0, sole = 0;
                for (var y = 0; y < image.High; y++)
                    for (var x = 0; x < image.Wide; x++)
                        if (image.Pixel(x, y).Alpha > .5f) (left, top, right, sole) = (Math.Min(left, x), Math.Min(top, y), Math.Max(right, x + 1), Math.Max(sole, y + 1));
                Assert.AreEqual(one.Left, left, 25, unit + " left");
                Assert.AreEqual(one.Right, right, 25, unit + " right");
                Assert.AreEqual(one.Top, top, 25, unit + " top");
                Assert.AreEqual(Stand.Sole, sole, 45, unit + ": his soles, and under the shield of Dorrin its rubble");
                // An arch round him would be solid in its upper corners and straight along its sides.
                Assert.Less(Enumerable.Range(200, 1200).Count(y => image.Pixel(left + 3, y).Alpha > .5f), 700, unit + " stands in a frame");
            }
        }

        /// <summary>Every team of four that the free summon can give, and smaller ones.</summary>
        [Test]
        public void TrueToEachOtherOnOneLineAndWhole()
        {
            var all = SpeakerTests.Reachable();
            var teams = from a in all from b in all from c in all from d in all where a != b && a != c && a != d && b != c && b != d && c != d select new[] { a, b, c, d };
            foreach (var team in teams.Concat(all.Select(a => new[] { a })).Concat(from a in all from b in all where a != b select new[] { a, b }))
            {
                var name = string.Join(" ", team);
                var row = Stand.Row(team, 540, 1600, 1040);
                var heads = new float[team.Length];
                for (var i = 0; i < team.Length; i++)
                {
                    var (one, scale) = (Stand.Of(team[i]), row[i].Width / Stand.Wide);
                    Assert.AreEqual(1600, row[i].Y + Stand.Sole * scale, .1f, name + ": one line");
                    Assert.AreEqual(Stand.High / Stand.Wide, row[i].Height / row[i].Width, .001f, name + ": not stretched");
                    Assert.GreaterOrEqual(row[i].X + one.Left * scale, 19, name + " leaves the glass on the left");
                    Assert.LessOrEqual(row[i].X + one.Right * scale, 1061, name + " leaves the glass on the right");
                    heads[i] = one.Chin * scale;
                    var eyes = row[i].X + one.EyesX * scale;
                    // Nobody stands before the face of another: between his eyes and his neighbour's body there is a head.
                    for (var k = i + 1; k < team.Length; k++) Assert.Greater(row[k].X + Stand.Of(team[k]).Left * row[k].Width / Stand.Wide, eyes + heads[i] * .8f, name + ": " + team[k] + " hides the face of " + team[i]);
                }
                Assert.LessOrEqual(heads.Max() / heads.Min(), 1.2f, name + ": one is a giant beside another");
                if (team.Length == 4) Assert.Greater(row.Select((r, i) => r.Width / Stand.Wide * (Stand.Sole - Stand.Of(team[i]).Top)).Max(), 330, name + " is small");
            }
        }

        [Test]
        public void ThePageShowsThem([Values(0, 1, 2, 3)] int size, [Values("u04 u05 u07 u14", "u14 u08 u05 u07", "u15 u10 u04 u08")] string four)
        {
            var glass = PaperMenu.Glasses[size].Glass;
            using var all = new SessionCalls(glass, SessionStep.LaterStages);
            var units = four.Split(' ');
            var player = all.Menu.Player;
            player.Units.Clear();
            for (var i = 0; i < 4; i++) player.Units.Add(new UnitInfo { Id = 100 + i, Unit = units[i], Level = 1 });
            player.Teams.Clear();
            player.Teams.Add(new TeamInfo { Number = 1, Units = new long[] { 100, 101, 102, 103 } });
            all.Menu.Start();
            all.Menu.Pass(1000);
            for (var i = 0; i < 4; i++)
            {
                var (box, one) = (all.Menu.Place("Member/" + (i + 1)), Stand.Of(units[i]));
                Assert.AreEqual(Things.Figure(units[i]), all.Menu.Part("Member/" + (i + 1)).Art);
                var scale = box.Width / Stand.Wide;
                Assert.IsTrue(box.X + one.Left * scale >= 0 && box.X + one.Right * scale <= glass.Width, units[i] + " is cut off");
                Assert.Greater(box.Y + one.Top * scale, all.Menu.Place("Next").Bottom, units[i] + " stands before the name of the battle");
                Assert.Less(box.Y + Stand.Sole * scale, all.Menu.Place("Name/1").Y, units[i] + " stands behind the names");
            }
            all.Menu.WritePieces("First-team-" + units[0], PaperMenu.Glasses[size].Name);
        }
    }
}
