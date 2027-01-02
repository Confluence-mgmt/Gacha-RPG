using System;
using System.IO;
using System.Linq;
using Game.Config;
using Game.Sim.FromConfig;
using Game.UiKit;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.BattleView.Tests
{
    /// <summary>T-214: which place a fight has, where its pictures lie, how they move, the giant and the card.</summary>
    public sealed class PlacesTests
    {
        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(Repo(), "config"))));
        private static readonly (float Wide, float High, float Bottom)[] Phones = { (1080, 1920, 24), (1080, 2340, 100), (1440, 1920, 24), (1080, 1871, 0), (2560, 1920, 0) };

        [TestCase("s1_1", "dusk")]
        [TestCase("s2_7", "day")]
        [TestCase("h2_7", "day")]
        [TestCase("s3_10", "dusk")]
        [TestCase("fire_giant_advanced", "dusk")]
        [TestCase("raid_dawn_herald_1", "day")]
        [TestCase("d_xp_1", "day")]
        [TestCase("d_evolve_fire_1", "dusk")]
        [TestCase("d_evolve_dark_2", "dusk")]
        [TestCase("d_evolve_water_3", "day")]
        [TestCase(ArenaSetup.StageId, "dusk")]
        [TestCase("nobody_knows_it", "dusk")]
        [TestCase("", "dusk")]
        public void TheStageSaysWhere(string stage, string place) => Assert.AreEqual(place, Place.Of(Shipped.Value, stage).Id);

        /// <summary>Each picture there is, no other, and in the size that the code reckons with.</summary>
        [Test]
        public void EveryPictureIsThere()
        {
            var layers = (PlaceLayer[])Enum.GetValues(typeof(PlaceLayer));
            var wanted = Place.All.SelectMany(p => layers.Select(p.PictureOf)).Append(PaintedGiant.Picture).Select(n => n.Split('/')[1]).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            var folder = Path.Combine(Repo(), "client/Assets/Art/Places/Resources/Places");
            Assert.AreEqual(wanted, Directory.GetFiles(folder, "*.png").Select(Path.GetFileNameWithoutExtension).OrderBy(n => n, StringComparer.Ordinal).ToArray());
            var measured = JObject.Parse(File.ReadAllText(Path.Combine(Repo(), "client/Assets/Game/BattleView/Tests/Logic/places.json")));
            foreach (var place in Place.All)
                foreach (var layer in layers)
                    Assert.AreEqual(PlaceView.SizeOf(layer), Size(place.PictureOf(layer)), place.PictureOf(layer));
            Assert.AreEqual((PaintedGiant.PictureWide, PaintedGiant.PictureHigh), Size(PaintedGiant.Picture));

            // Flat green lay behind them. Nothing that is left is greener than it is red or blue, and round the giant there is nothing at all.
            foreach (var name in new[] { "giant", "dusk_middle", "day_middle", "dusk_ground", "day_ground" })
                foreach (var row in measured[name]!["rows"]!.Select(r => (string)r!))
                    for (var i = 0; i < row.Length; i += 8)
                    {
                        int Part(int at) => Convert.ToInt32(row.Substring(i + (at * 2), 2), 16);
                        if (Part(3) > 8) Assert.LessOrEqual(Part(1) - Math.Max(Part(0), Part(2)), 12, name + ": the green behind it is still there");
                    }
            Assert.IsTrue(((string)measured["giant"]!["rows"]![0]!).EndsWith("00", StringComparison.Ordinal), "clear in his corner");

            (int, int) Size(string name) => ((int)measured[name.Split('/')[1]]!["size"]![0]!, (int)measured[name.Split('/')[1]]!["size"]![1]!);
        }

        /// <summary>
        /// Whoever fights, every number and every effect is brighter than the place. White figures must stand out 3 to 1 from every spot of it (WCAG 2.2, 1.4.3, large text): a luminance of at most .30.
        /// On the whole it is much darker: at most .18, a middle gray. R91 alone would let a glaring place pass, for that differs from everybody too.
        /// </summary>
        [Test]
        public void ThePlaceIsDarkerThanWhatHappensInIt()
        {
            var measured = JObject.Parse(File.ReadAllText(Path.Combine(Repo(), "client/Assets/Game/BattleView/Tests/Logic/places.json")));
            static double Linear(int value) => value / 255.0 <= .04045 ? value / 255.0 / 12.92 : Math.Pow(((value / 255.0) + .055) / 1.055, 2.4);
            foreach (var place in Place.All)
                foreach (PlaceLayer layer in Enum.GetValues(typeof(PlaceLayer)))
                {
                    var name = place.PictureOf(layer).Split('/')[1];
                    var lights = measured[name]!["rows"]!.Select(r => (string)r!).SelectMany(row => Enumerable.Range(0, row.Length / 8).Select(i => Convert.ToUInt32(row.Substring(i * 8, 8), 16)))
                        .Where(c => (c & 255) > 127).Select(c => (Linear((int)(c >> 24)) * .2126) + (Linear((int)((c >> 16) & 255)) * .7152) + (Linear((int)((c >> 8) & 255)) * .0722)).ToArray();
                    TestContext.Out.WriteLine($"{name}: at most {lights.Max():0.00}, on the whole {lights.Average():0.00}");
                    Assert.LessOrEqual(lights.Max(), Place.Brightest, name + ": the brightest spot");
                    Assert.LessOrEqual(lights.Average(), .18, name + ": on the whole");
                }
        }

        /// <summary>ASTC 6x6 with its smaller copies: 16 bytes for 36 pixels, and a third more. Of 900 MB in a battle and 250 MB for the first download (19.3).</summary>
        [Test]
        public void MemoryStaysSmall()
        {
            static double Megabytes((int Wide, int High) size) => Math.Ceiling(size.Wide / 6.0) * Math.Ceiling(size.High / 6.0) * 16 * 4 / 3 / 1024 / 1024;
            var place = ((PlaceLayer[])Enum.GetValues(typeof(PlaceLayer))).Sum(l => Megabytes(PlaceView.SizeOf(l)));
            var giant = Megabytes((PaintedGiant.PictureWide, PaintedGiant.PictureHigh));
            TestContext.Out.WriteLine($"in a fight {place + giant:0.0} MB, in the app {(place * Place.All.Length) + giant:0.0} MB");
            Assert.Less(place + giant, 4, "in a fight");
            Assert.Less((place * Place.All.Length) + giant, 8, "in the app");
        }

        /// <summary>No glass shows an end of a picture, also where the camera of an ability looks beside the field, and no gap opens between two layers.</summary>
        [Test]
        public void NobodySeesAnEnd()
        {
            foreach (var (wide, high, bottom) in Phones)
            {
                var field = new FieldLayout(wide, high, bottom, 18_000, 4_000);
                Box far = PlaceView.CoverOf(PlaceLayer.Far, field), middle = PlaceView.CoverOf(PlaceLayer.Middle, field), ground = PlaceView.CoverOf(PlaceLayer.Ground, field);
                foreach (var one in new[] { far, middle, ground })
                {
                    Assert.LessOrEqual(one.X, -900);
                    Assert.GreaterOrEqual(one.Right, wide + 900);
                }
                Assert.LessOrEqual(far.Y, -560);
                Assert.GreaterOrEqual(ground.Bottom, field.FieldHeight + 90 - .01f);
                Assert.LessOrEqual(ground.Y, field.BandTop - 70, "feet of the last row stand on the ground, not at its edge");
                foreach (var layer in new[] { PlaceLayer.Far, PlaceLayer.Middle, PlaceLayer.Ground })
                {
                    var one = PlaceView.PictureOf(layer, field);
                    Assert.IsTrue(one.X <= -19.9f && one.Right >= wide + 19.9f, "no mirror image is seen at rest: " + layer);
                    Assert.AreEqual(wide / 2, one.MiddleX, .01f);
                    Assert.AreEqual(PlaceView.SizeOf(layer).Wide / (float)PlaceView.SizeOf(layer).High, one.Width / one.Height, .001f, "nothing is squeezed");
                }
                // However far the camera goes, the two behind lag by less than what they have under the ground.
                Assert.Greater(middle.Bottom - ground.Y, Math.Abs(PlaceView.StaysBack(PlaceLayer.Middle, 0, 5_000).Y) + 3);
                Assert.Greater(far.Bottom - ground.Y, Math.Abs(PlaceView.StaysBack(PlaceLayer.Far, 0, 5_000).Y) + 3);
            }
        }

        /// <summary>The far one stays back most, the ground not at all, or feet would slide on it. A small step of the camera is a small step here, so nothing jumps, and what rests lies still.</summary>
        [Test]
        public void TheLayersMoveAgainstEachOther()
        {
            foreach (PlaceLayer layer in Enum.GetValues(typeof(PlaceLayer))) Assert.AreEqual((0f, 0f), PlaceView.StaysBack(layer, 0, 0));
            for (var way = -900f; way <= 900; way += .5f)
            {
                var (far, middle) = (PlaceView.StaysBack(PlaceLayer.Far, way, way), PlaceView.StaysBack(PlaceLayer.Middle, way, way));
                Assert.AreEqual((0f, 0f), PlaceView.StaysBack(PlaceLayer.Ground, way, way));
                if (Math.Abs(way) >= 1)
                {
                    Assert.IsTrue(Math.Abs(way) > Math.Abs(far.X) && Math.Abs(far.X) > Math.Abs(middle.X) && middle.X * way < 0 && far.X * way < 0, "sideways at " + way);
                    Assert.IsTrue(Math.Abs(far.Y) > Math.Abs(middle.Y) && middle.Y * way < 0, "up at " + way);
                }
                var next = PlaceView.StaysBack(PlaceLayer.Far, way + .5f, way + .5f);
                Assert.LessOrEqual(Math.Abs(next.X - far.X), .2501f, "it never goes back while the camera goes on: at " + way);
                Assert.LessOrEqual(Math.Abs(next.Y - far.Y), .2501f);
            }
        }

        [Test]
        public void TheGiantStandsForEveryBossAndForNobodyElse()
        {
            var fight = FightOrder.Test(Shipped.Value, 1).Start(Shipped.Value);
            Assert.AreEqual(fight.Figures.Where(f => f.IsGiant).ToArray(), fight.Figures.Where(PaintedGiant.StandsFor).ToArray());
            Assert.AreEqual(1, fight.Figures.Count(PaintedGiant.StandsFor));
            foreach (var (wide, high, bottom) in Phones)
            {
                var layout = new FieldLayout(wide, high, bottom, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
                var place = fight.Place(layout, fight.Figures.Single(PaintedGiant.StandsFor));
                Assert.Greater(place.FeetY - (PaintedGiant.High * 1.05f), 40, "his head is on the glass");
                Assert.Greater(place.X - (PaintedGiant.SoleX * PaintedGiant.Wide), -60, "and his arm");
            }
        }

        /// <summary>His feet never leave the ground by much, he never lies down, and he breathes.</summary>
        [Test]
        public void TheGiantMovesHeavily()
        {
            foreach (Pose pose in Enum.GetValues(typeof(Pose)))
                foreach (var isHelpless in new[] { false, true })
                {
                    var before = PaintedGiant.MoveOf(pose, 0, isHelpless);
                    for (var ticks = 0f; ticks < 120; ticks += .5f)
                    {
                        var move = PaintedGiant.MoveOf(pose, ticks, isHelpless);
                        Assert.IsTrue(move.Up >= 0 && move.Up < 40 && Math.Abs(move.Lean) < 14 && move.High > .8f && move.High < 1.05f && move.Wide > .95f && move.Wide < 1.05f && move.Light > .5f && move.Light <= 1, $"{pose} {ticks}: {move}");
                        Assert.Less(Math.Abs(move.High - before.High), .02f, pose + ": no jump");
                        before = move;
                    }
                }
            var breath = Enumerable.Range(0, 96).Select(t => PaintedGiant.MoveOf(Pose.Idle, t, false).High).ToArray();
            Assert.Greater(breath.Max() - breath.Min(), .015f);
            Assert.AreEqual(PaintedGiant.MoveOf(Pose.Idle, 0, false).High, PaintedGiant.MoveOf(Pose.Idle, 96, false).High, .001f, "breath after breath without a step");
            Assert.Greater(PaintedGiant.MoveOf(Pose.Basic1, 6, false).Forward, 20, "he throws himself forward");
            Assert.Less(PaintedGiant.MoveOf(Pose.Hit, 0, false).Forward, -10, "and is thrown back");
        }

        /// <summary>The name that the fight and the lists say, as many stars as in the lists, and both fit on the card.</summary>
        [Test]
        public void TheCardSaysWhichStageItIs()
        {
            var words = Words();
            foreach (var stage in Shipped.Value.Tables.StageTable.All)
            {
                var card = StageCard.Make(Shipped.Value, words, stage.Id);
                var name = card.Elements.Single(e => e.Id == "Name");
                Assert.IsNotEmpty(name.Text, stage.Id);
                Assert.IsFalse(name.Text!.Contains("missing"), name.Text);
                var stars = card.Elements.Single(e => e.Id == "Stars");
                Assert.IsTrue(stars.Count == stars.Max && stars.Count >= 1 && stars.Count <= 10, stage.Id);
                Assert.AreEqual(540, stars.Rect.MiddleX, .01f);
                Assert.IsTrue(card.Elements.Where(e => e.Id != "Place").All(e => e.Rect.X >= 0 && e.Rect.Right <= 1080));
                Assert.Less(card.Elements.Single(e => e.Id == "Line above").Rect.Bottom, stars.Rect.Y);
                Assert.Less(name.Rect.Bottom, card.Elements.Single(e => e.Id == "Line below").Rect.Y);
            }
            Assert.AreEqual(words.Text("arena.title"), StageCard.NameOf(Shipped.Value, words, ArenaSetup.StageId));
            var unknown = StageCard.Make(Shipped.Value, words, "nobody_knows_it");
            Assert.AreEqual("", unknown.Elements.Single(e => e.Id == "Name").Text);
            Assert.IsFalse(unknown.Elements.Any(e => e.Id == "Stars"));
        }

        /// <summary>Black until the fight begins, then gone before the first hero comes, and never over a fight that stands still.</summary>
        [Test]
        public void TheBlackIsGoneBeforeAnybodyComes()
        {
            Assert.AreEqual(1, StageCard.BlackAt(0, false));
            var fight = FightOrder.Test(Shipped.Value, 1).Start(Shipped.Value);
            var before = 1f;
            for (var i = 0; i < 60; i++)
            {
                var black = StageCard.BlackAt(fight.Clock.Time, false);
                Assert.LessOrEqual(black, before, "it only goes");
                before = black;
                if (fight.Clock.Time >= StageCard.GoesInTicks) Assert.AreEqual(0, black);
                if (black > .2f) Assert.IsTrue(fight.Figures.Where(f => !f.IsEnemy).All(f => f.OpacityAt(fight.Clock.Time) < .9f), "nobody of the party stands in the dark");
                fight.Pass(1f / 60);
            }
            Assert.AreEqual(0, StageCard.BlackAt(0, true));
        }

        /// <summary>Somebody pauses while the black goes, and goes on: it does not come back.</summary>
        [Test]
        public void AfterAPauseItIsNotBlackAgain()
        {
            var black = new StageBlack();
            Assert.AreEqual(1, black.At(0, false));
            Assert.AreEqual(.5f, black.At(4, false), .001f);
            Assert.AreEqual(0, black.At(4, true), "what is held is to be seen");
            Assert.AreEqual(0, black.At(4, false), "and it stays so");
            Assert.AreEqual(0, black.At(5, false));
        }

        /// <summary>Whoever chose a stage can read its card. Nobody waits for one that he has read, nor in a fight of the server.</summary>
        [Test]
        public void TheCardStandsAsLongAsSomebodyReadsIt()
        {
            var party = FightOrder.Test(Shipped.Value, 1).Party;
            Assert.That(StageCard.SecondsFor(new FightOrder("s1_1", party, 1)), Is.InRange(1.5f, 4), "2 to 4 s in the tour");
            Assert.That(StageCard.SecondsFor(new FightOrder("s1_1", party, 1) { FollowsByItself = true }), Is.InRange(0, .6f));
            Assert.AreEqual(0, StageCard.SecondsFor(null));
            StringAssert.Contains("StageCard.SecondsFor(order)", File.ReadAllText(Path.Combine(Repo(), "client/Assets/Game/BattleView/BattleScreen.cs")));
        }

        /// <summary>
        /// A pale grey flash at the start of every fight (T-264): the stage was made, the card began to go, and only the next picture drew the stage. So: first its size, then whoever waited for the fight,
        /// then it is drawn, and then the card goes, all in one picture, for nothing in between waits. What the glass shows is asked by NoPictureIsPaleWhenTheFightBegins, which needs Unity.
        /// </summary>
        [Test]
        public void TheStageIsDrawnBeforeTheCardGoes()
        {
            var all = File.ReadAllText(Path.Combine(Repo(), "client/Assets/Game/BattleView/BattleScreen.cs")).Replace("\r", "");
            var from = all.IndexOf("_stage = new BattleStage(", StringComparison.Ordinal);
            var until = all.IndexOf("TakeTheCard();", from, StringComparison.Ordinal);
            Assert.IsTrue(from > 0 && until > from);
            var between = all.Substring(from, until - from);
            var steps = new[] { "_session.Bring(fight);", "Fit(true);", "_whenReady?.Invoke();", "\n            if (Layout != null) _stage.Draw();" }.Select(step => between.IndexOf(step, StringComparison.Ordinal)).ToArray();
            Assert.IsTrue(steps.All(at => at > 0), "one of them is missing: " + string.Join(", ", steps));
            CollectionAssert.AreEqual(steps.OrderBy(at => at).ToArray(), steps);
            StringAssert.DoesNotContain("await ", between, "the picture in between would show it undrawn");
            // And should a picture come between them after all, the sheet is not there until somebody has said how dark it is.
            var stage = File.ReadAllText(Path.Combine(Repo(), "client/Assets/Game/BattleView/BattleStage.cs"));
            var made = stage.Substring(stage.IndexOf("public BattleStage(", StringComparison.Ordinal));
            StringAssert.Contains("_dark.enabled = false;", made.Substring(0, made.IndexOf("\n        }", StringComparison.Ordinal)));
        }

        /// <summary>Whoever has no shadow seems to float: each figure has one around its feet, as wide as himself, but who is not there or draws his own.</summary>
        [Test]
        public void EverybodyHasAShadow()
        {
            var fight = FightOrder.Test(Shipped.Value, 1).Start(Shipped.Value);
            var layout = new FieldLayout(1080, 2340, 100, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            foreach (var figure in fight.Figures)
            {
                var place = fight.Place(layout, figure);
                var (wide, high, dark) = PlaceView.ShadowOf(place, 1, false);
                Assert.IsTrue(wide >= place.Width && wide <= place.Width * 1.4f && high > wide * .15f && high < wide * .5f, figure.Id + ": flat on the ground");
                Assert.GreaterOrEqual(dark, .5f, figure.Id + ": a weak one is lost on painted ground");
                Assert.AreEqual(dark / 2, PlaceView.ShadowOf(place, .5f, false).Dark, .001f, "it goes with him");
                Assert.AreEqual(0, PlaceView.ShadowOf(place, 1, true).Dark);
            }
            var stage = File.ReadAllText(Path.Combine(Repo(), "client/Assets/Game/BattleView/BattleStage.cs"));
            StringAssert.Contains("PlaceView.ShadowOf(place, opacity, one.Look is IOwnShadow)", stage);
            StringAssert.Contains("one.Shadow.transform.localPosition = feet;", stage);
        }

        /// <summary>
        /// He neither floats nor sinks: the lowest paint of his picture is where the code says that the ground is, and under each foot, right where the paint of that foot ends, lies the dark of it.
        /// </summary>
        [Test]
        public void TheGiantStandsOnBothFeet()
        {
            var rows = JObject.Parse(File.ReadAllText(Path.Combine(Repo(), "client/Assets/Game/BattleView/Tests/Logic/places.json")))["giant"]!["rows"]!.Select(r => (string)r!).ToArray();
            int high = rows.Length, wide = rows[0].Length / 8;
            // How far over the lower edge of the picture the paint ends between two columns, in shares of its height.
            float EndsAt(float from, float to)
            {
                for (var y = high - 1; y >= 0; y--)
                    for (var x = Math.Max(0, (int)(from * wide)); x < Math.Min(wide, to * wide); x++)
                        if (Convert.ToInt32(rows[y].Substring((x * 8) + 6, 2), 16) > 127) return (high - 1 - y) / (float)high;
                return 1;
            }
            Assert.AreEqual(PaintedGiant.SoleY, EndsAt(0, 1), .015f, "the ground is under his lower foot");
            Assert.AreEqual(2, PaintedGiant.Feet.Length);
            foreach (var (x, up, width) in PaintedGiant.Feet)
            {
                var middle = PaintedGiant.SoleX + x;
                var ends = (EndsAt(middle - (width / 2), middle + (width / 2)) - PaintedGiant.SoleY) * PaintedGiant.High / PaintedGiant.Wide;
                Assert.AreEqual(ends, up, .02f, $"the foot at {x}");
                Assert.IsTrue(width > .2f && PaintedGiant.FootShadow > .35f && PaintedGiant.FootFlat > .1f);
            }
            Assert.Greater(PaintedGiant.Feet[1].X - PaintedGiant.Feet[0].X, .4f, "one for each foot");
            foreach (var pose in new[] { Pose.Idle, Pose.Ko }) Assert.AreEqual(0, PaintedGiant.MoveOf(pose, 20, false).Up, pose + ": he does not leave the ground");
        }

        /// <summary>The ground begins behind the last row of feet, on every glass, and there all three pictures have their horizon as they were painted.</summary>
        [Test]
        public void TheHorizonIsWhereItWasPainted()
        {
            var script = File.ReadAllText(Path.Combine(Repo(), "client/Assets/Art/Places/Paint~/places.py"));
            StringAssert.Contains($"FAR_HORIZON, MIDDLE_FOOT = {PlaceView.FarHorizon}, {PlaceView.MiddleFoot} ", script);
            foreach (var (wide, high, bottom) in Phones)
            {
                var field = new FieldLayout(wide, high, bottom, 18_000, 4_000);
                Box far = PlaceView.PictureOf(PlaceLayer.Far, field), middle = PlaceView.PictureOf(PlaceLayer.Middle, field), ground = PlaceView.PictureOf(PlaceLayer.Ground, field);
                var horizon = PlaceView.HorizonOf(field);
                Assert.AreEqual(horizon, far.Y + (787 * far.Width / 1180), .5f);
                Assert.AreEqual(horizon, middle.Bottom - (40 * middle.Width / 1080), .5f);
                Assert.AreEqual(horizon, ground.Y, .5f);
            }
        }

        private static Game.Strings.StringTable Words()
        {
            var repo = Repo();
            return Game.App.WordFiles.LoadAsync(Game.App.WordFiles.In(repo), f => System.Threading.Tasks.Task.FromResult(File.ReadAllText(Path.Combine(repo, f)))).Result;
        }

        private static string Repo()
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "strings"))) folder = folder.Parent;
            return folder!.FullName;
        }
    }
}
