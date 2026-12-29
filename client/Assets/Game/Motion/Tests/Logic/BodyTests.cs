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

        internal static (FieldLayout Layout, float PerUnit) Glass(int at, Fight fight)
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
                        // The film's edge, 983 above its ground, is that of the glass. When that is nearer all from where he hangs up to it is shorter.
                        double hangs = kind == MotionAction.TrueArts ? 432 : 0, ground = home.FeetY;
                        var isLow = hangs > 0 && ground < 983;
                        double knee = isLow ? hangs : 864, top = isLow ? ground : Math.Max(983, ground);
                        double Up(JToken line) => (double)line["up"]! * 1080 is var h && h <= knee ? h * low : h <= 983 ? (knee * low) + ((h - knee) / (983 - knee) * (top - (knee * low))) : top + ((h - 983) * Math.Min(1, top / 983));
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
                        if (k["swings"] != null && go == 0 && shot.Sway != 0) seen.Add("swings");
                        Assert.AreEqual((go == 0 && k["swings"] == null) || rests < 0 || k["stiff"] != null ? 0 : rests < .05 ? 5 : rests < .1 ? 3 : rests < .15 ? -2 : 0, shot.Sway, where);
                        foreach (var what in new[] { "smear", "mirror" }) if (k[what] != null) seen.Add(what);
                        if (shot.IsFire) seen.Add("fire");
                        if (shot.Ghosts > 0)
                        {
                            seen.Add("ghosts");
                            var (first, last) = (shot.Ghost(1, perUnit), shot.Ghost(4, perUnit));
                            // Before a painted blow they are fainter than in the film: FaintBeforeAPaintedBlow.
                            Assert.AreEqual(.34f * .8f * shot.GhostShare, first.Alpha, 1e-4);
                            Assert.AreEqual(.34f * .2f * shot.GhostShare, last.Alpha, 1e-4);
                            if (t - begins > BodyShow.Bridge) Assert.AreEqual(shot.X + ((X(p) - shot.X) * .8), last.X, 2.6 / perUnit, where + ": the last one is nearly where he comes from");
                        }
                    }
                }
            CollectionAssert.AreEquivalent(new[] { "none", "tense", "smear", "mirror", "fire", "ghosts", "swings" }, seen);
            TheOthersFollowTheirsToo();
        }

        /// <summary>
        /// In the film he hangs in the air and gathers fire, and before that he is gone for .23 s. In each of the four rows, which begin high on the glass at the back: his head stays on
        /// it where he hangs, he leaves it at the top, and nobody looks for him longer than .30 s (docs/MOTION.md).
        /// </summary>
        [Test]
        public void HeHangsWhereHeIsSeen()
        {
            var film = 0;
            for (var t = 0f; t < 3; t += .001f) if (FilmUp("true_arts", t) is not { } up || up >= 983.0 / 1080) film++;
            Assert.AreEqual(234, film, 3, "thousandths of a second in the film: the ground lies 983 below its upper edge");

            var highest = float.MaxValue;
            for (var glass = 0; glass < Glasses.Length; glass++)
            {
                var rows = new HashSet<int>();
                for (var hero = 0; hero < 4; hero++)
                {
                    var fight = Four("boss", 1_000_000_000_000);
                    var show = new MotionShow(fight, Scene.Config, Sheets, text => Assert.Fail(text));
                    var bodies = new BodyShow(fight, show, Sheets);
                    var (layout, perUnit) = Glass(glass, fight);
                    bodies.Fit(layout, perUnit);
                    rows.Add((int)fight.Place(layout, fight.Figures[hero]).FeetY);
                    fight.Press(new BattleInput(0, 0, hero, InputAction.TrueArts));
                    for (var i = 0; i < 4_000 && show.Of(hero)?.Action != MotionAction.TrueArts; i++) { fight.Pass(Picture); bodies.Of(hero); }
                    var (hangs, gone, top) = (0, 0f, float.MaxValue);
                    for (; show.Of(hero) is { Action: MotionAction.TrueArts } now; fight.Pass(1f / 240))
                    {
                        var shot = bodies.Of(hero)!.Value;
                        if (shot.Picture == null || shot.Y <= 0) gone += 1f / 240;
                        if (now.Seconds < .95) top = Math.Min(top, shot.Y); // before a giant he leaps from its feet, not from his own row
                        if (now.Seconds < 1.32 || now.Seconds > 1.59) continue;
                        Assert.Greater(shot.Y - (FieldLayout.ArtPixel * 125), 0, $"glass {glass}, hero {hero}, {now.Seconds:0.00}");
                        Assert.Greater(shot.Ground - shot.Y, 150, "still high");
                        highest = Math.Min(highest, shot.Y);
                        hangs++;
                    }
                    Assert.Greater(hangs, 20);
                    Assert.Less(top, 1, "out at the top");
                    Assert.That(gone, Is.InRange(.15f, .27f), $"glass {glass}, hero {hero}");
                    TestContext.Out.WriteLine($"glass {glass}, hero {hero}: gone for {gone:0.000} s");
                    bodies.Stop();
                }
                Assert.AreEqual(4, rows.Count, "four rows");
            }
            TestContext.Out.WriteLine($"feet at {highest} at the highest");
        }

        private static float WayTo(float home, in FigurePlace enemy, float way)
        {
            var (edge, wide) = (enemy.X + (.68f * enemy.Width / 2), .68f * enemy.Width);
            return way <= 1 ? home + ((edge - home) * way) : edge - (wide * (way - 1));
        }

        /// <summary>play.py, body: how high he is, a share of 1080. Null: he is not drawn.</summary>
        private static double? FilmUp(string word, double t)
        {
            var body = (JArray)File["actions"]![word]!["body"]!;
            var i = Enumerable.Range(0, body.Count).Where(j => (double)body[j]["at"]! <= t).DefaultIfEmpty(0).Last();
            var (k, p) = (body[i], body[Math.Max(0, i - 1)]);
            if ((string)k["pose"]! == "none") return null;
            double go = (double)k["go"]!, q = go > 0 ? Math.Min(1, (t - (double)k["at"]!) / go) : 1, e = (string?)k["ease"] == "in" ? q * q : 1 - Math.Pow(1 - q, 3);
            return (double)p["up"]! + (((double)k["up"]! - (double)p["up"]!) * e);
        }

        /// <summary>A boss is wide, and at arm's length one stands before the middle of him. In the film nobody ever vanishes behind him: neither when he walks up nor when he is struck.</summary>
        [Test]
        public void NobodyIsHiddenByTheBoss()
        {
            var (inside, struck) = (0, 0);
            foreach (var isPressed in new[] { false, true }) // where he has room he waits before the boss, and only a boss at his own edge of the glass has him in front of him when he strikes
            {
                var fight = Scene.Make(enemy: e => e with { IsBoss = true, Actions = Bites(1) });
                if (isPressed) fight = Placed(Scene.Make(Scene.OnlyTaps, e => e with { IsBoss = true, Actions = Bites(1) }), 300, 1_500);
                var scene = new Scene(fight);
                var (layout, perUnit) = Glass(0, fight);
                var bodies = Bodies(scene, layout, perUnit);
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
                        int atOnce = 0, home = 0, hops = 0;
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
                                if (shot.Picture == "rest" && shot.Y < shot.Ground)
                                {
                                    hops++; // back to where he can run up: WayTests
                                    continue;
                                }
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
                        Assert.Less(hops, home / 5, where);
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

        /// <summary>
        /// The last blow ends the battle, or the whole fight. It is seen like every other: he stays before the enemy with the drawings of his sheet until its tail, and then hops home or
        /// has won.
        /// </summary>
        [Test]
        public void TheLastBlowIsSeen([Values(InputAction.Skill, InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts)] InputAction tap, [Values(1, 2)] int speed, [Values] bool isTheEnd)
        {
            var kind = Scene.Tapped.Single(t => t.Tap == tap).Action;
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, enemies: isTheEnd ? new[] { 1 } : new[] { 1, 1 }));
            if (speed == 2) scene.Fight.Clock.NextSpeed();
            var (layout, perUnit) = Glass(0, scene.Fight);
            var bodies = Bodies(scene, layout, perUnit);
            scene.Perform(tap, kind);
            bodies.Of(Scene.Hero);
            var sheet = scene.Now!.Sheet;
            var stands = scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]).X;
            var last = Scene.Abilities.Values.Select(a => a.Hits).ElementAt((int)kind).Last();
            scene.Until(() => bodies.Of(Scene.Hero) != null && scene.Now!.Ticks >= last - 1);
            scene.Fight.State.Units[Scene.Enemy].Health = 1;
            scene.Until(() => bodies.Of(Scene.Hero) != null && !scene.Fight.State.Units[Scene.Enemy].Alive);
            Assert.AreEqual(isTheEnd, scene.Fight.State.Outcome == BattleOutcome.Victory);
            var (pictures, up) = (0, 0f);
            for (; scene.Now is { } now && now.Action == kind && now.Seconds < sheet.Tail; scene.Fight.Pass(Picture))
            {
                var shot = bodies.Of(Scene.Hero)!.Value;
                var line = sheet.Body[sheet.BodyAt(now.Seconds)];
                CollectionAssert.Contains(line.Drawing!.Of(sheet.WeaponAt(now.Seconds))!.Pictures, shot.Picture, $"{now.Seconds:0.00}");
                if (now.Seconds >= line.At + line.Go) Assert.AreEqual(WayTo(stands, scene.Fight.Place(layout, scene.Fight.Figures[Scene.Enemy]), line.Way), shot.X, 6, $"{now.Seconds:0.00}: he stands at the enemy");
                pictures++;
            }
            Assert.GreaterOrEqual(pictures, 28 / speed, "half a second");
            for (var i = 0; i < 100; i++, scene.Fight.Pass(Picture)) up = Math.Max(up, bodies.Of(Scene.Hero)!.Value is var shot ? shot.Ground - shot.Y : 0);
            Assert.AreEqual(scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]).X, bodies.Of(Scene.Hero)!.Value.X, 1.1f, "at home");
            if (!isTheEnd) Assert.Greater(up, 30, "he hopped");
            if (isTheEnd) Assert.AreEqual(MotionAction.Victory, scene.Now!.Action);
        }

        /// <summary>He walks already in the sim while his sheet has its last hop before it. He makes it however few pictures there are.</summary>
        [Test]
        public void HeHopsHomeAtEverySpeed([Values(24, 30, 60, 120)] int pictures, [Values(1, 2)] int speed, [Values(MotionAction.Skill, MotionAction.Basic)] MotionAction kind)
        {
            var (hops, seen) = (0, 0);
            var scene = new Scene(Scene.Make(kind == MotionAction.Basic ? null : Scene.OnlyTaps));
            if (speed == 2) scene.Fight.Clock.NextSpeed();
            var (layout, perUnit) = Glass(0, scene.Fight);
            var bodies = Bodies(scene, layout, perUnit);
            for (var turn = 0; turn < 12; turn++)
            {
                if (kind == MotionAction.Skill) scene.Tap(InputAction.Skill);
                scene.Until(() => bodies.Of(Scene.Hero) != null && scene.Now?.Action == kind, 1f / pictures);
                scene.Until(() => bodies.Of(Scene.Hero) != null && scene.Now?.Action != kind, 1f / pictures);
                if (scene.Now != null || scene.Fight.Figures[Scene.Hero].Pose != Pose.Move) continue; // he strikes again at once
                seen++;
                var up = 0f;
                for (var i = 0; i <= .25f * pictures / speed; i++)
                {
                    var shot = bodies.Of(Scene.Hero)!.Value;
                    up = Math.Max(up, shot.Ground - shot.Y);
                    scene.Fight.Pass(1f / pictures);
                }
                if (up > 15) hops++;
            }
            Assert.Greater(seen, 5);
            Assert.AreEqual(seen, hops, $"{pictures} pictures a second at {speed}x");
        }

        /// <summary>A sheet whose held blow lies on the way: he walks home in the sim already, and is seen where he struck until the tail.</summary>
        [Test]
        public void HeHoldsHisPlaceOnTheWayToo()
        {
            var file = (JObject)File.DeepClone();
            foreach (var line in file["actions"]!["skill"]!["body"]!.Where(l => (double)l["way"]! > .5)) line["way"] = .5;
            var sheets = MotionSheets.Read(file.ToString(), "u01");
            var scene = new Scene(Scene.Make(Scene.OnlyTaps), sheets);
            var (layout, perUnit) = Glass(0, scene.Fight);
            var bodies = new BodyShow(scene.Fight, scene.Show, id => id == "u01" ? sheets : null);
            bodies.Fit(layout, perUnit);
            scene.Perform(InputAction.Skill, MotionAction.Skill);
            scene.Until(() => bodies.Of(Scene.Hero) != null && scene.Now!.IsFinished);
            var (held, walked, stood, pictures) = (bodies.Of(Scene.Hero)!.Value.X, 0f, scene.Fight.Figures[Scene.Hero].ColumnAt(1), 0);
            for (; scene.Now is { } now && now.Seconds < now.Sheet.Tail - .03; scene.Fight.Pass(Picture), pictures++)
            {
                Assert.AreEqual(held, bodies.Of(Scene.Hero)!.Value.X, 1.01f);
                walked = Math.Abs(scene.Fight.Figures[Scene.Hero].ColumnAt(1) - stood);
            }
            Assert.Greater(pictures, 2);
            Assert.Greater(walked, 100, "the sim walks already");
        }

        /// <summary>The one he is aimed at falls and the next one stands elsewhere, or he is stunned in the middle of a blow: he is there within .12 s and nowhere he jumps. On a long way he leaves after-images.</summary>
        [Test]
        public void WhereNoWayLeadsHeSlides()
        {
            var whole = Scene.Make(Scene.FromAfar, enemies: new[] { 2 });
            var enemies = whole.Setup.Waves[0].Enemies;
            var far = whole.Setup with { Waves = new[] { new WaveSetup { Enemies = new[] { enemies[0] with { StartX = enemies[1].StartX + 7_000 }, enemies[1] } } } };
            var fight = new Fight(whole.Rules, far, 1, new[] { "u01", "en_x", "en_x" }, new[] { 1, 2 });
            fight.SkipMoment();
            var scene = new Scene(fight);
            var (layout, perUnit) = Glass(0, fight);
            var bodies = Bodies(scene, layout, perUnit);
            scene.Perform(InputAction.Arts, MotionAction.Arts);
            var first = scene.Now!.Target;
            scene.Until(() => bodies.Of(Scene.Hero) != null && scene.Now!.Ticks >= 36.9);
            var before = bodies.Of(Scene.Hero)!.Value.X;
            fight.State.Units[first].Health = 1;
            scene.Until(() => bodies.Of(Scene.Hero) != null && scene.Now!.Target != first);
            var x = before;
            var (ghosts, pictures) = (0, 0);
            for (; scene.Now!.Ticks < 45; fight.Pass(Picture))
            {
                var shot = bodies.Of(Scene.Hero)!.Value;
                Assert.Less(Math.Abs(shot.X - x), 240, "the other one stands 315 further away, and nowhere he jumps");
                if (shot.Ghosts == 4) ghosts++;
                x = shot.X;
                pictures++;
            }
            Assert.Greater(pictures, 6);
            var next = fight.Place(layout, fight.Figures[scene.Now.Target]);
            Assert.Greater(Math.Abs(x - before), 200, "the other one stands far away");
            Assert.AreEqual(next.X, x, next.Width, "and he is at that one");
            Assert.That(ghosts, Is.InRange(3, 9), "after-images as long as he is on the way");
        }

        /// <summary>Struck again and again, he flinches anew each time, and his body goes on from where it was.</summary>
        [Test]
        public void EachBlowThrowsHimAnew()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, e => e with { Actions = Bites(1).Select(b => b with { CooldownTicks = 0, DurationTicks = 10, Hits = b.Hits.Select(h => h with { AtTick = 1 }).ToArray() }).ToArray() }, hasFriend: true));
            var (layout, perUnit) = Glass(0, scene.Fight);
            var bodies = Bodies(scene, layout, perUnit);
            scene.Until(() => bodies.Of(Scene.Hero) != null && scene.Now?.Action == MotionAction.Hit);
            var (again, was, seconds) = (0, float.NaN, 0d);
            for (var i = 0; i < 600; i++, scene.Fight.Pass(Picture))
            {
                var shot = bodies.Of(Scene.Hero)!.Value;
                var beside = shot.X - scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]).X;
                if (scene.Now is { Action: MotionAction.Hit } now)
                {
                    if (now.Seconds < seconds - .1)
                    {
                        again++;
                        // The sheet begins at his place, and he was thrown 16 back already.
                        Assert.Less(Math.Abs(beside - was), 11, $"picture {i}: no jump, {was:0} to {beside:0}");
                    }
                    seconds = now.Seconds;
                }
                else seconds = 0;
                was = beside;
            }
            Assert.Greater(again, 5);
        }

        /// <summary>The glass is turned or folded while he is on his way: he is where the new one has him, and nothing of the old one is left.</summary>
        [Test]
        public void AnotherGlassForgetsTheWay()
        {
            var scene = new Scene(Scene.Make(Scene.FromAfar, e => e with { Actions = Bites(1).Select(b => b with { CooldownTicks = 10_000, DurationTicks = 60, Hits = b.Hits.Select(h => h with { AtTick = 34 }).ToArray(), Effects = new[] { Scene.Ailment(Game.Sim.StatusKind.Faint, Game.Sim.EffectTarget.HitTarget, 90) } }).ToArray() }));
            var (layout, perUnit) = Glass(0, scene.Fight);
            var bodies = Bodies(scene, layout, perUnit);
            scene.Perform(InputAction.Skill, MotionAction.Skill);
            scene.Until(() => bodies.Of(Scene.Hero) != null && scene.Fight.Figures[Scene.Hero].IsHelpless && scene.Now == null);
            var home = scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]).X;
            Assert.Greater(Math.Abs(bodies.Of(Scene.Hero)!.Value.X - home), 50, "he is on his way home");
            StringAssert.StartsWith("kneel", bodies.Of(Scene.Hero)!.Value.Picture, "whoever is stunned does not stand");
            (layout, perUnit) = Glass(2, scene.Fight);
            bodies.Fit(layout, perUnit);
            var place = scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]);
            var shot = bodies.Of(Scene.Hero)!.Value;
            Assert.AreEqual((FieldLayout.OnPixels(place.X, place.FeetY, perUnit), 0), ((shot.X, shot.Y), shot.Ghosts));
        }

        /// <summary>The drawing for whoever plays no sheet. Nobody guards in the sim yet, but the art knows it.</summary>
        [Test]
        public void ADrawingForEveryPose()
        {
            var names = new Dictionary<Pose, string> { [Pose.Idle] = "idle", [Pose.Move] = "run", [Pose.Hit] = "hurt", [Pose.Guard] = "press", [Pose.Victory] = "win", [Pose.Ko] = "lying" };
            foreach (Pose pose in Enum.GetValues(typeof(Pose)))
            {
                Assert.AreEqual(names.TryGetValue(pose, out var name) ? name : "wind_far", BodyShow.NameOf(pose, false, 0));
                foreach (var share in new[] { 0, .5, .9, 2 }) Assert.IsTrue(Scene.Sheets.Drawings.ContainsKey(BodyShow.NameOf(pose, false, share)), $"{pose}");
            }
            CollectionAssert.AreEqual(new[] { "wind_far", "hit", "haul", "rest" }, new[] { .3, .7, .9, 1.1 }.Select(share => BodyShow.NameOf(Pose.Skill, false, share)));
            Assert.AreEqual(("kneel", "kneel"), (BodyShow.NameOf(Pose.Idle, true, 0), BodyShow.NameOf(Pose.Move, true, 0)));
        }

        /// <summary>
        /// A pixel of the drawing goes through what Unity does with it: mirrored and stretched, turned, laid under a holder that may be mirrored itself. It comes out where the film puts it
        /// (play.py, pc.put: right mirrors, rot turns with the clock).
        /// </summary>
        [Test]
        public void MirroredAndTurnedAsInTheFilm()
        {
            var seen = new HashSet<(bool, bool)>();
            // No sheet of the film turns him yet, so one does here.
            var file = (JObject)File.DeepClone();
            file["actions"]!["skill"]!["body"]![2]!["rot"] = 25;
            file["actions"]!["arts"]!["body"]!.First(l => l["mirror"] != null)["rot"] = -40;
            var sheets = MotionSheets.Read(file.ToString(), "u01");
            var scene = new Scene(Scene.Make(Scene.FromAfar), sheets);
            var (layout, perUnit) = Glass(0, scene.Fight);
            var bodies = new BodyShow(scene.Fight, scene.Show, id => id == "u01" ? sheets : null);
            bodies.Fit(layout, perUnit);
            foreach (var (_, kind, tap) in Scene.Tapped)
            {
                scene.Perform(tap, kind);
                for (; scene.Now?.Action == kind; scene.Fight.Pass(Picture))
                {
                    var shot = bodies.Of(Scene.Hero)!.Value;
                    if (shot.Picture == null) continue;
                    var line = scene.Now.Sheet.Body[scene.Now.Sheet.BodyAt(scene.Now.Seconds)];
                    seen.Add((line.Mirror, line.Rot != 0));
                    foreach (var isTurned in new[] { false, true }) // the holder of an enemy is
                    {
                        var (wide, high, turn) = shot.Under(isTurned, 256);
                        var (px, py) = (-90.0, 60.0); // before him and up, y up
                        var (a, holder) = (turn * Math.PI / 180 * 1, isTurned ? -1 : 1);
                        double x = px * wide, y = py * high;
                        // A mirrored holder turns the other way round too: as the enemies of the same drawing do.
                        (x, y) = (holder * ((x * Math.Cos(a)) - (y * Math.Sin(a))), (x * Math.Sin(a)) + (y * Math.Cos(a)));
                        var r = line.Rot * Math.PI / 180 * holder;
                        double fx = px * shot.Columns / 256 * (line.Mirror ? -1 : 1), fy = -py * shot.Rows / 256; // y down
                        Assert.AreEqual((fx * Math.Cos(r)) - (fy * Math.Sin(r)), x, .001, $"{kind} at {scene.Now.Seconds:0.00}, turned {isTurned}");
                        Assert.AreEqual((fx * Math.Sin(r)) + (fy * Math.Cos(r)), -y, .001, $"{kind} at {scene.Now.Seconds:0.00}, turned {isTurned}");
                    }
                }
            }
            Assert.IsTrue(seen.Any(s => s.Item1) && seen.Any(s => s.Item2), "both are in the sheets");
        }

        /// <summary>Whoever has no drawings is not touched, and whoever has them but plays no sheet stands and walks where Fight.Place says. His feet and rows are as ever.</summary>
        [Test]
        public void WithoutASheet()
        {
            var scene = new Scene(Placed(Scene.Make(hasFriend: true), 300, 19_000));
            var twin = Placed(Scene.Make(hasFriend: true), 300, 19_000);
            var (layout, perUnit) = Glass(1, scene.Fight);
            var bodies = Bodies(scene, layout, perUnit);
            var (walks, stands, waits, before, beforeY) = (0, 0, 0, 0f, 0f);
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
                    var back = scene.Fight.Figures[f].RunUp;
                    if (f != Scene.Hero) Assert.AreEqual(0, back);
                    else if (back > 100) waits++;
                    Assert.AreEqual(a.X + back, b.X, .001f);
                    Assert.AreEqual((a.FeetY, a.Order, twin.Figures[f].Pose), (b.FeetY, b.Order, scene.Fight.Figures[f].Pose));
                }
                if (scene.Now != null || i > 40) continue;
                var (shot, place) = (bodies.Of(Scene.Hero)!.Value, scene.Fight.Place(layout, scene.Fight.Figures[Scene.Hero]));
                Assert.AreEqual(FieldLayout.OnPixels(place.X, place.FeetY, perUnit), (shot.X, shot.Y));
                Assert.AreEqual((256, 256, 0, false, false), (shot.Rows, shot.Columns, shot.Ghosts, shot.LooksRight, shot.IsFire));
                var isStill = Math.Abs(place.X - before) + Math.Abs(place.FeetY - beforeY) < .3f; // he waits where he can run up, and the sim walks on
                (before, beforeY) = (place.X, place.FeetY);
                if (scene.Fight.Figures[Scene.Hero].Pose == Pose.Move && !isStill) { walks++; StringAssert.StartsWith("run", shot.Picture); }
                else { stands++; StringAssert.StartsWith("idle", shot.Picture, $"{i} {place.X} {scene.Fight.Figures[Scene.Hero].Pose} {scene.Fight.Figures[Scene.Hero].RunUp} {string.Join(" ", scene.Fight.Figures.Select(f => f.Id + scene.Fight.Place(layout, f).X + "/" + f.XAt(1)))}"); }
            }
            Assert.Greater(walks, 5);
            Assert.Greater(waits, 100);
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
                        var (soleX, soleY) = part.FeetOf(feet);
                        Assert.AreEqual((feet.FeetX, feet.FeetY), (soleX - part.X + part.OffsetX, soleY - part.Y + part.OffsetY), picture + ": his soles on the same place of the frame in every drawing");
                        if (picture == "idle0") Assert.AreEqual(part.Y + part.Height, soleY, 4, "and there he ends when he stands");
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

        /// <summary>A hit-stop holds him in the drawing of the blow, and not in the one before it (T-179).</summary>
        [Test]
        public void AHitStopHoldsTheBlow()
        {
            foreach (var (_, kind, tap) in Scene.Tapped)
            {
                var scene = new Scene(Scene.Make(Scene.FromAfar));
                var (layout, perUnit) = Glass(0, scene.Fight);
                var bodies = Bodies(scene, layout, perUnit);
                scene.Fight.Pass(Picture);
                scene.Perform(tap, kind);
                var hit = scene.Now!.Sheet.Hits[0];
                scene.Until(() => scene.Now!.Seconds > hit + .03);
                scene.Fight.Figures[Scene.Hero].Late = 6;
                scene.Fight.Pass(Picture);
                var sheet = scene.Now!.Sheet;
                var held = bodies.Of(Scene.Hero)!.Value.Picture;
                var pose = (string)File["actions"]![Words[kind]]!["body"]![sheet.BodyAt(hit + .02)]!["pose"]!;
                CollectionAssert.Contains(new[] { "pictures", "breaking", "freed" }.SelectMany(s => File["drawings"]![pose]![s]?.Select(n => (string)n!) ?? Array.Empty<string>()), held, $"{kind}");
            }
        }

        /// <summary>After-images are light, and the painted fire of a blow needs every turn of it (rulings R85 and R107): before one they are faint (T-179).</summary>
        [Test]
        public void FaintBeforeAPaintedBlow()
        {
            int faint = 0, full = 0;
            foreach (var (_, kind, tap) in Scene.Tapped)
            {
                var scene = new Scene(Scene.Make(Scene.FromAfar));
                var (layout, perUnit) = Glass(0, scene.Fight);
                var bodies = Bodies(scene, layout, perUnit);
                scene.Fight.Pass(Picture);
                scene.Perform(tap, kind);
                for (; scene.Now?.Action == kind; scene.Fight.Pass(Picture))
                {
                    var (at, shot) = (scene.Now.Seconds, bodies.Of(Scene.Hero)!.Value);
                    if (shot.Ghosts == 0) continue;
                    var hits = scene.Now.Sheet.Hits;
                    var where = $"{kind} at {at:0.000}";
                    if (hits.Any(hit => hit > at + .02 && hit < at + 1)) { faint++; Assert.AreEqual(.35f, shot.GhostShare, where); }
                    if (hits.All(hit => Math.Abs(hit - at) > 1.1)) { full++; Assert.AreEqual(1, shot.GhostShare, where); }
                }
            }
            TestContext.Out.WriteLine($"faint in {faint} pictures, as in the film in {full}");
            Assert.Greater(faint, 20);
        }

#if !UNITY_5_3_OR_NEWER // whole fights, picture by picture
        /// <summary>Four who leap at once make light. What the last gate does not let through stays away, and "fewer flashes" takes all of it.</summary>
        [Test]
        public void AfterImagesAskTheGate()
        {
            var ghosts = new int[3];
            var loud = 0;
            for (var run = 0; run < 3; run++)
            {
                var fight = Four("boss", 1_000_000_000_000);
                var show = new MotionShow(fight, Scene.Config, Sheets, text => Assert.Fail(text));
                var (layout, perUnit) = Glass(0, fight);
                fight.Gate.Fit(layout);
                var bodies = new BodyShow(fight, show, Sheets) { ReducedFlashes = run == 1 };
                var shown = typeof(LightGate).GetField("_shown", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                bodies.Fit(layout, perUnit);
                for (var picture = 0; picture < 60 * 12; picture++)
                {
                    if (picture % 150 == 10)
                        for (var hero = 0; hero < 4; hero++) fight.Press(new BattleInput(0, 0, hero, InputAction.Arts));
                    // The whole field blinks: the gate has nothing left to give.
                    if (run == 2) { fight.Gate.Paint(LightSheet.Words).Lay(LightBox.Everywhere, 1, picture / 8 % 2 == 0 ? .5f : 0); fight.Gate.Shows(); }
                    fight.Pass(Picture);
                    var shots = Enumerable.Range(0, 4).Select(h => bodies.Of(h)!.Value).ToArray();
                    if (run == 0 && shots.Any(s => s.Ghosts > 0))
                    {
                        // The middle of each after-image: there the gate has heard at least all that this one adds.
                        var heard = ((LightMap[])shown.GetValue(fight.Gate)!)[(int)LightSheet.Bodies];
                        foreach (var shot in shots)
                            for (var i = 1; i <= shot.Ghosts; i++)
                            {
                                var (x, y, alpha) = shot.Ghost(i, perUnit);
                                var ((column, _), (row, _)) = (heard.Across(x, x), heard.Down(y - 100, y - 100));
                                if (y < 100) continue;
                                Assert.GreaterOrEqual(heard.Adds[(row * LightGate.Columns) + column], BodyLight.OfGhost(alpha) - .001f, $"picture {picture}, number {i}");
                                loud++;
                            }
                    }
                    ghosts[run] += Enumerable.Range(0, 4).Sum(h => bodies.Of(h)!.Value.Ghosts);
                }
            }
            TestContext.Out.WriteLine($"after-images: {ghosts[0]}, with fewer flashes {ghosts[1]}, beside something that blinks {ghosts[2]}");
            Assert.Greater(ghosts[0], 100);
            Assert.Greater(loud, 100);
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

        /// <summary>The same with the hero and all enemies at other places of the sim.</summary>
        internal static Fight Placed(Fight fight, int hero, int enemy)
        {
            var setup = fight.Setup with
            {
                Players = fight.Setup.Players.Select((p, i) => i == 0 ? p with { StartX = hero } : p).ToArray(),
                Waves = fight.Setup.Waves.Select(w => w with { Enemies = w.Enemies.Select(e => e with { StartX = enemy }).ToArray() }).ToArray(),
            };
            var placed = new Fight(fight.Rules, setup, 1, fight.Figures.Select(f => f.Id).ToArray(), new[] { 1, 2 });
            placed.SkipMoment();
            return placed;
        }

        private static ActionConfig[] Bites(int times)
        {
            var bite = Scene.Make().Setup.Players[0].Unit.ActionIn(ActionSlot.Basic)!;
            return new[] { bite with { ReachMilli = 20_000, Hits = bite.Hits.Select(h => h with { RateBp = h.RateBp * times }).ToArray() } };
        }

        private static float Off(float pixels) => Math.Abs(pixels - (float)Math.Round(pixels));
    }
}
