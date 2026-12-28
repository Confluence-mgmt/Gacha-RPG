using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using Newtonsoft.Json.Linq;
using NUnit.Framework;

namespace Game.Motion.Tests
{
    /// <summary>The bodies on their paths, in real fights, held against the file itself and against the rules of the film (tools/motion/play.py).</summary>
    public sealed class BodyTests
    {
        private const float Picture = Scene.Picture;

        /// <summary>A usual phone, a tall one with its bars, and a tablet. Pixels of the glass; the canvas is at least 1080 wide and 1871 high.</summary>
        private static readonly (int Width, int Height, float Bottom)[] Glasses = { (1080, 1920, 0), (1290, 2796, 85), (1640, 2360, 40) };

        private static readonly Dictionary<MotionAction, string> Words = new Dictionary<MotionAction, string>
        {
            [MotionAction.Skill] = "skill",
            [MotionAction.Arts] = "arts",
            [MotionAction.TrueArts] = "true_arts",
            [MotionAction.SuperArts] = "super_arts",
        };

        private static readonly JObject File = JObject.Parse(Scene.Json);

        private static (FieldLayout Layout, float PerUnit) Glass(int at, Fight fight)
        {
            var (width, height, bottom) = Glasses[at];
            var perUnit = Math.Min(width / 1080f, height / 1871f);
            var rules = fight.Rules.Movement;
            return (new FieldLayout(width / perUnit, height / perUnit, bottom, rules.FieldWidthMilli, rules.FieldDepthMilli), perUnit);
        }

        /// <summary>
        /// Each picture of each ability, reckoned here once more from the file: place, height, drawing, stretch, after-images, look and shadow. He strikes from afar, so he
        /// stands still in the sim, and his whole way is that of the sheet. The first pictures lead from his place to the first line.
        /// </summary>
        [Test]
        public void FollowsTheSheet()
        {
            var seen = new HashSet<string>();
            for (var glass = 0; glass < Glasses.Length; glass++)
                foreach (var (_, kind, tap) in Scene.Tapped)
                {
                    var scene = new Scene(Scene.Make(Scene.FromAfar));
                    var (layout, perUnit) = Glass(glass, scene.Fight);
                    var bodies = Bodies(scene, layout, perUnit);
                    scene.Fight.Pass(Picture);
                    Assert.IsNotNull(bodies.Of(Scene.Hero));
                    scene.Perform(tap, kind);
                    var home = scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]);
                    var enemy = scene.Fight.Place(layout, scene.Fight.Figures[Scene.Enemy]);
                    var (edge, wide) = (enemy.X + (.68f * enemy.Width / 2), .68f * enemy.Width);
                    var word = Words[kind];
                    var body = (JArray)File["actions"]![word]!["body"]!;
                    var begins = scene.Now!.Seconds;
                    // Only in true_arts he hangs in the air, .4 of the field high. With little room above his row the whole leap is lower: HeHangsWhereHeIsSeen.
                    var low = kind == MotionAction.TrueArts ? Math.Min(1, (home.FeetY - home.Height - 64) / (.4 * 1080)) : 1;
                    for (; scene.Now?.Action == kind; scene.Fight.Pass(Picture))
                    {
                        var (t, shot) = (scene.Now.Seconds, bodies.Of(Scene.Hero)!.Value);
                        // play.py: def body(sc, t).
                        var i = Enumerable.Range(0, body.Count).Where(j => (double)body[j]["at"]! <= t).DefaultIfEmpty(0).Last();
                        var (k, p) = (body[i], body[Math.Max(0, i - 1)]);
                        double at = (double)k["at"]!, go = (double)k["go"]!, q = go > 0 ? Math.Min(1, Math.Max(0, (t - at) / go)) : 1;
                        var e = (string?)k["ease"] == "in" ? q * q : 1 - Math.Pow(1 - q, 3);
                        double X(JToken line) => (double)line["way"]! is var way && way <= 1 ? home.X + ((edge - home.X) * way) : edge - (wide * (way - 1));
                        // Over .8 he leaves the glass, on a high one too.
                        double Up(JToken line) => (double)line["up"]! is var h && h <= .8 ? h * 1080 * low : (864 * low) + ((h - .8) / .2 * (Math.Max(1080, home.FeetY + 128) - (864 * low)));
                        var (x, up) = (X(p) + ((X(k) - X(p)) * e), Up(p) + ((Up(k) - Up(p)) * e));
                        var where = $"{word} at {t:0.000} on glass {glass}";
                        Assert.AreEqual(0, Off(shot.X * perUnit), .003f, where + ": whole pixels");
                        Assert.AreEqual(0, Off(shot.Y * perUnit), .003f, where + ": whole pixels");
                        Assert.AreEqual(home.FeetY, shot.Ground, .51f / perUnit, where);
                        var pose = (string)k["pose"]!;
                        if (pose == "none")
                        {
                            Assert.IsNull(shot.Picture, where);
                            seen.Add("none");
                            continue;
                        }
                        var isTense = (string?)k["look"] == "tense";
                        if (t - begins > BodyShow.Bridge)
                        {
                            Assert.AreEqual(x, shot.X, (.51f / perUnit) + (isTense ? 2 : 0), where);
                            Assert.AreEqual(up, shot.Ground - shot.Y, 1.02f / perUnit, where);
                            if (isTense && Math.Abs(shot.X - x) > 1) seen.Add("tense");
                            Assert.AreEqual(q < 1 ? (int?)k["ghosts"] ?? 0 : 0, shot.Ghosts, where + ": after-images");
                        }
                        // play.py: def draw_body(...).
                        CollectionAssert.Contains(new[] { "pictures", "breaking", "freed" }.SelectMany(s => File["drawings"]![pose]![s]?.Select(n => (string)n!) ?? Array.Empty<string>()), shot.Picture, where);
                        var rows = 256 + (int)Math.Round(25.6 * Math.Exp(-(t - at) * 22) * ((double?)k["punch"] ?? 1));
                        Assert.AreEqual(rows, shot.Rows, where);
                        Assert.AreEqual(2 * (int)Math.Round(128 * Math.Sqrt(256.0 / rows)), shot.Columns, where);
                        Assert.AreEqual((bool?)k["mirror"] ?? false, shot.LooksRight, where);
                        Assert.AreEqual((string?)k["look"] == "fire", shot.IsFire, where);
                        Assert.AreEqual(170 * ((double?)k["shade"] ?? 1), shot.ShadowWidth, .01, where);
                        Assert.AreEqual(.6 * (1 - Math.Min(1, (shot.Ground - shot.Y) / (.6 * 1080))), shot.ShadowAlpha, .002, where);
                        Assert.GreaterOrEqual(home.Order + shot.Order, enemy.Order, where + ": he strikes in front of him");
                        var rests = t - at - go;
                        Assert.AreEqual(go == 0 || rests < 0 || k["stiff"] != null ? 0 : rests < .05 ? 5 : rests < .1 ? 3 : rests < .15 ? -2 : 0, shot.Sway, where);
                        foreach (var what in new[] { "smear", "mirror" }) if (k[what] != null) seen.Add(what);
                        if (shot.IsFire) seen.Add("fire");
                        if (shot.Ghosts > 0)
                        {
                            seen.Add("ghosts");
                            var (first, last) = (shot.Ghost(1, perUnit), shot.Ghost(4, perUnit));
                            Assert.AreEqual(.34f * .8f, first.Alpha, 1e-4);
                            Assert.AreEqual(.34f * .2f, last.Alpha, 1e-4);
                            if (t - begins > BodyShow.Bridge) Assert.AreEqual(shot.X + ((X(p) - shot.X) * .8), last.X, 2.6 / perUnit, where + ": the last one is nearly where he comes from");
                        }
                    }
                }
            CollectionAssert.AreEquivalent(new[] { "none", "tense", "smear", "mirror", "fire", "ghosts" }, seen);
            TheOthersFollowTheirsToo();
        }

        /// <summary>In the film he hangs in the air and gathers fire. The rows at the back begin high on the glass: there too his head stays on it, and he still leaves it at the top.</summary>
        [Test]
        public void HeHangsWhereHeIsSeen()
        {
            var highest = float.MaxValue;
            for (var glass = 0; glass < Glasses.Length; glass++)
                foreach (var row in new[] { 0f, .5f, 1f })
                {
                    var whole = Scene.Make(Scene.FromAfar);
                    var depth = (int)(row * whole.Rules.Movement.FieldDepthMilli);
                    var setup = whole.Setup with { Players = new[] { whole.Setup.Players[0] with { StartY = depth } } };
                    var fight = new Fight(whole.Rules, setup, 1, new[] { "u01", "en_x" }, new[] { 1, 2 });
                    fight.SkipMoment();
                    var scene = new Scene(fight);
                    var (layout, perUnit) = Glass(glass, fight);
                    var bodies = Bodies(scene, layout, perUnit);
                    scene.Perform(InputAction.TrueArts, MotionAction.TrueArts);
                    var (hangs, leaves) = (0, 0);
                    for (; scene.Now is { } now && now.Seconds < 1.64; fight.Pass(Picture))
                    {
                        var shot = bodies.Of(Scene.Hero)!.Value;
                        if (shot.Picture != null && shot.Y < 0) leaves++;
                        if (now.Seconds < 1.32) continue;
                        Assert.Greater(shot.Y - (FieldLayout.ArtPixel * 125), 0, $"glass {glass}, row {row}, {now.Seconds:0.00}");
                        Assert.Greater(shot.Ground - shot.Y, 150, "still high");
                        highest = Math.Min(highest, shot.Y);
                        hangs++;
                    }
                    Assert.Greater(hangs, 5);
                    Assert.Greater(leaves, 0, "out at the top");
                }
            TestContext.Out.WriteLine($"feet at {highest} at the highest");
        }

        /// <summary>A boss is wide, and at arm's length one stands before the middle of him. In the film nobody ever vanishes behind him: neither when he walks up nor when he is struck.</summary>
        [Test]
        public void NobodyIsHiddenByTheBoss()
        {
            var fight = Scene.Make(enemy: e => e with { IsBoss = true, Actions = Bites(1) });
            var scene = new Scene(fight);
            var (layout, perUnit) = Glass(0, fight);
            var bodies = Bodies(scene, layout, perUnit);
            var (inside, struck) = (0, 0);
            for (var picture = 0; picture < 900; picture++)
            {
                fight.Pass(Picture);
                FigurePlace home = fight.Place(layout, fight.Figures[Scene.Hero]), boss = fight.Place(layout, fight.Figures[Scene.Enemy]);
                var shot = bodies.Of(Scene.Hero)!.Value;
                if (Math.Abs(shot.X - boss.X) > boss.Width / 2) continue;
                inside++;
                if (scene.Now?.Action == MotionAction.Hit) struck++;
                Assert.GreaterOrEqual(home.Order + shot.Order, boss.Order, $"picture {picture}, {scene.Now?.Action}");
            }
            Assert.Greater(inside, 300);
            Assert.Greater(struck, 10);
        }

        /// <summary>Struck, fallen, won: there is no enemy in them, and the lengths are those of the film.</summary>
        private static void TheOthersFollowTheirsToo()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, e => e with { Actions = Bites(1) }, hasFriend: true));
            var (layout, perUnit) = Glass(0, scene.Fight);
            var bodies = Bodies(scene, layout, perUnit);
            scene.Until(() => scene.Now?.Action == MotionAction.Hit && scene.Now.Seconds > .75);
            var home = scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]);
            var shot = bodies.Of(Scene.Hero)!.Value;
            Assert.AreEqual("hurt", shot.Picture);
            Assert.AreEqual(home.X - (.0536f * .28f * 1080), shot.X, 1);

            var fallen = new Scene(Scene.Make(u => Scene.OnlyTaps(u) with { MaxHealth = 1 }, e => e with { Actions = Bites(1_000) }, hasFriend: true));
            bodies = Bodies(fallen, layout, perUnit);
            fallen.Until(() => fallen.Now?.Action == MotionAction.Ko && fallen.Now.Seconds > 2.5);
            shot = bodies.Of(Scene.Hero)!.Value;
            Assert.AreEqual("lying", shot.Picture);
            Assert.AreEqual(170 * 1.7f, shot.ShadowWidth, .01f);
        }

#if !UNITY_5_3_OR_NEWER // whole fights, picture by picture
        /// <summary>
        /// Four of them with every ability, on small and large enemies and a boss, on three phones, at 1x and 2x. Whoever plays nothing is exactly where the sim has him, and nobody
        /// leaves the glass but by a leap.
        /// </summary>
        [Test]
        public void EverybodyComesHome()
        {
            foreach (var size in new[] { "small", "large", "boss" })
                for (var glass = 0; glass < Glasses.Length; glass++)
                    foreach (var speed in new[] { 1, 2 })
                    {
                        var fight = Four(size, size == "small" ? 400_000 : 1_000_000_000_000);
                        if (speed == 2) fight.Clock.NextSpeed();
                        var show = new MotionShow(fight, Scene.Config, Sheets, text => Assert.Fail(text));
                        var bodies = new BodyShow(fight, show, Sheets);
                        var (layout, perUnit) = Glass(glass, fight);
                        bodies.Fit(layout, perUnit);
                        var played = new HashSet<(int, MotionAction)>();
                        int atOnce = 0, home = 0;
                        var quiet = new float[4];
                        var where = "";
                        for (var picture = 0; picture < 60 * 40 && !fight.IsOver; picture++)
                        {
                            if (picture % 150 == 10)
                                for (var hero = 0; hero < 4; hero++) fight.Press(new BattleInput(0, 0, hero, Scene.Tapped[(picture / 150) % 4].Tap));
                            fight.Pass(Picture);
                            var acting = 0;
                            for (var hero = 0; hero < 4; hero++)
                            {
                                var (figure, play, shot) = (fight.Figures[hero], show.Of(hero), bodies.Of(hero)!.Value);
                                where = $"{size}, glass {glass}, {speed}x, picture {picture}, hero {hero}, {play?.Action.ToString() ?? "-"}, {figure.Pose}";
                                Assert.That(shot.X, Is.InRange(0, layout.Width), where);
                                Assert.AreEqual(0, Off(shot.X * perUnit), .003f, where);
                                if (play != null)
                                {
                                    played.Add((hero, play.Action));
                                    if (play.Sheet.Ability != null) acting++;
                                    quiet[hero] = 0;
                                    continue;
                                }
                                // After the tail the rest of his sheet leads him home: 1.15 s of the longest one.
                                if ((quiet[hero] += Picture * speed) < 1.3f) continue;
                                var place = fight.Place(layout, figure);
                                Assert.AreEqual(place.X, shot.X, .51f / perUnit, where);
                                Assert.AreEqual(place.FeetY, shot.Y, .51f / perUnit, where);
                                Assert.AreEqual(256, shot.Rows, where);
                                Assert.AreEqual(0, shot.Ghosts, where);
                                if (size != "boss") Assert.AreEqual(0, shot.Order, where);
                                home++;
                            }
                            atOnce = Math.Max(atOnce, acting);
                        }
                        Assert.AreEqual(4, atOnce, where + ": all four at once");
                        if (size != "small") Assert.AreEqual((2 * 5) + (2 * 4), played.Count(p => p.Item2 <= MotionAction.SuperArts), where + ": each of them all he can");
                        TestContext.Out.WriteLine($"{where}: at home in {home} pictures, {fight.State.Wave + 1} battles");
                        Assert.Greater(home, 100, where);
                        bodies.Stop();
                    }
        }
#endif

        /// <summary>He strikes and his feet walk home in the sim: the blow stays before the enemy, then he hops to where he is by now.</summary>
        [Test]
        public void TheTailHoldsHisPlace()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps));
            var (layout, perUnit) = Glass(0, scene.Fight);
            var bodies = Bodies(scene, layout, perUnit);
            scene.Perform(InputAction.Skill, MotionAction.Skill);
            var figure = scene.Fight.Figures[Scene.Hero];
            scene.Until(() => scene.Now!.IsFinished);
            var held = bodies.Of(Scene.Hero)!.Value;
            var (stood, walked, x, most, hop, passed) = (figure.ColumnAt(1), 0f, held.X, 0f, 0f, 0f);
            for (; scene.Now != null && scene.Now.Seconds < 1.95; scene.Fight.Pass(Picture)) Assert.AreEqual(held.X, bodies.Of(Scene.Hero)!.Value.X, 1.01f, "he presses the blade in, on the spot");
            walked = Math.Abs(figure.ColumnAt(1) - stood);
            Assert.Greater(walked, 500, "the sim walks already");
            for (; passed < .7f; scene.Fight.Pass(Picture), passed += Picture)
            {
                var shot = bodies.Of(Scene.Hero)!.Value;
                most = Math.Max(most, Math.Abs(shot.X - x));
                hop = Math.Max(hop, shot.Ground - shot.Y);
                x = shot.X;
            }
            Assert.AreEqual(.07f * 1080, hop, 12, "he hops");
            Assert.Less(most, 90, "and nowhere he jumps");
            Assert.AreEqual(scene.Fight.Place(layout, figure).X, bodies.Of(Scene.Hero)!.Value.X, .51f);
        }

        /// <summary>The last of a wave falls in the middle of an ability. The sim waits three seconds, and strikes the next one with the rest. He does not hang in the air as long.</summary>
        [Test]
        public void HeWaitsForTheNextBattleOnHisFeet()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, e => e with { MaxHealth = 1 }, new[] { 1, 1 }));
            var (layout, perUnit) = Glass(0, scene.Fight);
            var bodies = Bodies(scene, layout, perUnit);
            scene.Perform(InputAction.Arts, MotionAction.Arts);
            scene.Until(() => scene.Fight.Moment.Kind == MomentKind.Between);
            var waited = 0;
            for (var since = 0f; scene.Fight.Moment.Kind == MomentKind.Between; scene.Fight.Pass(Picture), since += Picture)
            {
                if (since <= BodyShow.Bridge + Picture || scene.Now is { IsFinished: true }) continue;
                var shot = bodies.Of(Scene.Hero)!.Value;
                Assert.AreEqual(scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]).X, shot.X, .51f);
                Assert.AreEqual(shot.Ground, shot.Y);
                StringAssert.StartsWith("idle", shot.Picture);
                waited++;
            }
            Assert.Greater(waited, 60);
        }

        /// <summary>Whoever has no drawings is not touched, and whoever has them but plays no sheet stands and walks where Fight.Place says. His feet and rows are as ever.</summary>
        [Test]
        public void WithoutASheet()
        {
            var scene = new Scene(Scene.Make(hasFriend: true));
            var twin = Scene.Make(hasFriend: true);
            var (layout, perUnit) = Glass(1, scene.Fight);
            var bodies = Bodies(scene, layout, perUnit);
            var (walks, stands) = (0, 0);
            for (var i = 0; i < 600; i++)
            {
                scene.Fight.Pass(Picture);
                twin.Pass(Picture);
                Assert.IsNull(bodies.Of(1), "the friend has no drawings");
                Assert.IsNull(bodies.Of(2), "nor has the enemy");
                Assert.AreEqual(twin.Hash, scene.Fight.Hash, "the sim never hears of it");
                for (var f = 0; f < 3; f++)
                {
                    FigurePlace a = twin.Place(layout, twin.Figures[f]), b = scene.Fight.Place(layout, scene.Fight.Figures[f]);
                    Assert.AreEqual((a.X, a.FeetY, a.Order, twin.Figures[f].Pose), (b.X, b.FeetY, b.Order, scene.Fight.Figures[f].Pose));
                }
                if (scene.Now != null || i > 40) continue;
                var (shot, place) = (bodies.Of(Scene.Hero)!.Value, scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]));
                Assert.AreEqual(FieldLayout.OnPixels(place.X, place.FeetY, perUnit), (shot.X, shot.Y));
                Assert.AreEqual((256, 256, 0, false, false), (shot.Rows, shot.Columns, shot.Ghosts, shot.LooksRight, shot.IsFire));
                if (scene.Fight.Figures[Scene.Hero].Pose == Pose.Move) { walks++; StringAssert.StartsWith("run", shot.Picture); }
                else { stands++; StringAssert.StartsWith("idle", shot.Picture); }
            }
            Assert.Greater(walks, 5);
            Assert.GreaterOrEqual(stands, 0);
        }

        /// <summary>The atlas has every drawing that a sheet can ask for, each where the file says, and it is the picture of motion_parts.json.</summary>
        [Test]
        public void TheAtlasHasThemAll()
        {
            const string folder = "client/Assets/Art/Units/u01/Resources/Motion/u01/";
            var sheets = MotionSheets.Read(System.IO.File.ReadAllText(Scene.InRepo(folder + "motion.json")), "u01");
            var parts = MotionParts.Read(System.IO.File.ReadAllText(Scene.InRepo(folder + "motion_parts.json")), sheets, "u01");
            var feet = Body.Of("u01", false);
            Assert.AreEqual(1, parts.Atlases.Count);
            var (name, width, height) = parts.Atlases[0];
            Assert.AreEqual(("motion_drawings_0", 1992, 564), (name, width, height));
            foreach (var drawing in sheets.Drawings.Values)
                foreach (var state in new[] { WeaponState.Whole, WeaponState.Breaking, WeaponState.Freed })
                    foreach (var picture in drawing.Of(state)?.Pictures ?? Array.Empty<string>())
                    {
                        var part = parts.Of(picture);
                        Assert.AreEqual(feet.Frame, part.Frame, picture);
                        Assert.IsTrue(part.X >= MotionParts.Border && part.Y >= MotionParts.Border && part.X + part.Width <= width - MotionParts.Border && part.Y + part.Height <= height - MotionParts.Border, picture + ": with room around it for hair that hangs behind");
                    }
            StringAssert.Contains("no picture 'gone'", Assert.Throws<FormatException>(() => parts.Of("gone"))!.Message);
            StringAssert.Contains("u01/motion_parts.json", Assert.Throws<FormatException>(() => MotionParts.Read("{\"atlases\": {}, \"drawings\": {}}", sheets, "u01"))!.Message);
        }

        /// <summary>R75: a drawing that is stretched has whole pixels twice or not at all. Coat and hair move by whole pixels too, and nothing before his back does.</summary>
        [Test]
        public void EveryPixelStaysWhole()
        {
            foreach (var rows in new[] { 256, 261, 271, 282 })
            {
                var columns = 2 * (int)Math.Round(128 * Math.Sqrt(256.0 / rows));
                var up = Enumerable.Range(0, (int)Math.Ceiling(232 * rows / 256.0)).Select(row => BodyPixels.From(0, row, 256, rows, columns, 0).Row).ToArray();
                CollectionAssert.AreEqual(up.OrderBy(r => r), up);
                Assert.AreEqual((0, 231), (up[0], up[^1]), $"{rows}");
                Assert.LessOrEqual(up.GroupBy(r => r).Max(g => g.Count()), 2);
                Assert.AreEqual(rows == 256 ? 0 : up.Length - 232, up.GroupBy(r => r).Count(g => g.Count() == 2), 0);
            }
            foreach (var sway in new[] { 5, 3, -2 })
                for (var row = 0; row < 128; row++)
                    for (var column = -128; column < 128; column++)
                    {
                        // play.py: def pose(...), "what lies behind her body".
                        double Clip(double v) => Math.Min(1, Math.Max(0, v));
                        double y = 231 - row, x = column + 128;
                        var (hair, coat) = (Clip((y - 128) / 10) * Clip((172 - y) / 12), Clip((y - 186) / 8) * Clip((222 - y) / 8));
                        var moved = Math.Round(sway * Clip((x - 134) / 22) * Math.Max(hair * .75, coat));
                        Assert.AreEqual((column - (int)moved, row), BodyPixels.From(column, row, 256, 256, 256, sway), $"{column}, {row}");
                    }
        }

        /// <summary>The shader does the same steps: change both.</summary>
        [Test]
        public void TheShaderReadsTheSame()
        {
            var ours = Steps("client/Assets/Game/Motion/Logic/Play/BodyPixels.cs", "float Behind\\(");
            Assert.AreEqual(4, ours.Length);
            CollectionAssert.AreEqual(ours, Steps("client/Assets/Game/Motion/Play/Resources/MotionBody.shader", "float Behind\\("));
            CollectionAssert.AreEqual(Steps("client/Assets/Game/BattleView/Shaders/Resources/Figures.shader", "float2 Where\\("), Steps("client/Assets/Game/Motion/Play/Resources/MotionBody.shader", "float2 Where\\("));
        }

        private static string[] Steps(string file, string from)
        {
            var text = System.IO.File.ReadAllText(Scene.InRepo(file));
            var body = Regex.Match(text, from + @"[^{]*\{([^}]*)\}").Groups[1].Value;
            return body.Replace("var ", "float ").Split(';').Select(l => Regex.Replace(Regex.Replace(l, @"(?<=\d|\.\d)f\b", ""), @"\s+", "").Replace("(float)", "")).Where(l => l != "").ToArray();
        }

#if !UNITY_5_3_OR_NEWER // whole fights, picture by picture
        /// <summary>Four who leap at once make light. What the last gate does not let through stays away, and "fewer flashes" takes all of it.</summary>
        [Test]
        public void AfterImagesAskTheGate()
        {
            var ghosts = new int[3];
            for (var run = 0; run < 3; run++)
            {
                var fight = Four("boss", 1_000_000_000_000);
                var show = new MotionShow(fight, Scene.Config, Sheets, text => Assert.Fail(text));
                var (layout, perUnit) = Glass(0, fight);
                fight.Gate.Fit(layout);
                var bodies = new BodyShow(fight, show, Sheets) { ReducedFlashes = run == 1 };
                bodies.Fit(layout, perUnit);
                for (var picture = 0; picture < 60 * 12; picture++)
                {
                    if (picture % 150 == 10)
                        for (var hero = 0; hero < 4; hero++) fight.Press(new BattleInput(0, 0, hero, InputAction.Arts));
                    // The whole field blinks: the gate has nothing left to give.
                    if (run == 2) { fight.Gate.Paint(LightSheet.Words).Lay(LightBox.Everywhere, 1, picture / 8 % 2 == 0 ? .5f : 0); fight.Gate.Shows(); }
                    fight.Pass(Picture);
                    ghosts[run] += Enumerable.Range(0, 4).Sum(h => bodies.Of(h)!.Value.Ghosts);
                }
            }
            TestContext.Out.WriteLine($"after-images: {ghosts[0]}, with fewer flashes {ghosts[1]}, beside something that blinks {ghosts[2]}");
            Assert.Greater(ghosts[0], 100);
            Assert.AreEqual(0, ghosts[1]);
            Assert.Less(ghosts[2], ghosts[0]);
        }
#endif

        private static MotionSheets? Sheets(string id) => id == "u01" ? Scene.Sheets : null;

        private static BodyShow Bodies(Scene scene, FieldLayout layout, float perUnit)
        {
            var bodies = new BodyShow(scene.Fight, scene.Show, Sheets);
            bodies.Fit(layout, perUnit);
            return bodies;
        }

        /// <summary>Four times u01, so that all of them have drawings, against enemies of one size. Two of them do nothing that nobody tapped.</summary>
        internal static Fight Four(string size, long health)
        {
            var whole = Scene.Make();
            var one = whole.Setup.Players[0];
            var many = Enumerable.Range(0, 4).Select(i => one with { Unit = i % 2 == 0 ? one.Unit : Scene.OnlyTaps(one.Unit), UnitSlot = i, StartX = 4_500 - (i % 2 * 1_800), StartY = i * 1_300 }).ToArray();
            var waves = whole.Setup.Waves.Concat(whole.Setup.Waves).Select(w => w with
            {
                Enemies = Enumerable.Range(0, size == "small" ? 3 : 1).Select(i => w.Enemies[0] with
                {
                    Unit = w.Enemies[0].Unit with { MaxHealth = health, IsBoss = size == "boss" },
                    StartY = 800 + (i * 1_100),
                }).ToArray(),
            }).ToArray();
            var ids = many.Select(_ => "u01").Concat(waves.SelectMany(w => w.Enemies).Select(_ => size == "large" ? "u07" : "en_x")).ToArray();
            var fight = new Fight(whole.Rules, whole.Setup with { Players = many, Waves = waves }, 1, ids, new[] { 1, 2 });
            fight.SkipMoment();
            return fight;
        }

        private static ActionConfig[] Bites(int times)
        {
            var bite = Scene.Make().Setup.Players[0].Unit.ActionIn(ActionSlot.Basic)!;
            return new[] { bite with { ReachMilli = 20_000, Hits = bite.Hits.Select(h => h with { RateBp = h.RateBp * times }).ToArray() } };
        }

        private static float Off(float pixels) => Math.Abs(pixels - (float)Math.Round(pixels));
    }
}
