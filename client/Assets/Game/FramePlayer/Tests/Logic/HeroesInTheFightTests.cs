using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Impact;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.FramePlayer.Tests
{
    /// <summary>
    /// The nine heroes who move by code (T-212), out of the files that go into the app, in real fights of the sim. That no pose has another face than the approved figure, and that nobody
    /// slides, is refused by art-src/units/by_code.py before it writes a file; that the files are its files is held here.
    /// </summary>
    public sealed class HeroesInTheFightTests
    {
        private static readonly string[] Heroes = { "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" };
        private static readonly Lazy<GameConfig> Config = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(DrawnUnits.Project, "../config"))));

        private static string Units => Path.Combine(DrawnUnits.Project, UnitFolder.Root);
        private static Figure Read(string unit) => UnitFolder.All(Units).Single(u => u.Name == unit).Read();

        /// <summary>A fight of the test stage. looks: whose pictures the party wears; what they can do stays that of the first units of the config.</summary>
        private static Fight Start(ulong seed, params string[] looks)
        {
            var fight = FightOrder.Test(Config.Value, seed).Start(Config.Value);
            if (looks.Length > 0) fight = new Fight(fight.Rules, fight.Setup, seed, fight.Figures.Select((f, i) => i < looks.Length ? looks[i] : f.Id).ToArray(), Config.Value.Combat.Auto.SoloSpeeds);
            fight.SkipMoment();
            return fight;
        }

        /// <summary>Measured in the approved stills: from the first to the last pixel of both boots, their middle, seen from the ground point of the canvas.</summary>
        private static readonly Dictionary<string, double> BootsBesideTheMiddle = new Dictionary<string, double>
        {
            ["u02"] = 15,
            ["u03"] = 0,
            ["u04"] = 0,
            ["u05"] = -9,
            ["u07"] = 12,
            ["u08"] = 29,
            ["u10"] = -1,
            ["u14"] = -26,
            ["u15"] = 10,
        };

        [TestCaseSource(nameof(Heroes))]
        public void EveryHeroHasAFigure(string unit)
        {
            var art = Read(unit);
            var set = art.Parts.Single().Set;
            var body = Body.Of(unit, false);
            Assert.IsTrue(set.IsPixels, "his atlas may not be packed with loss");
            Assert.AreEqual(24, set.Fps);
            foreach (Pose pose in Enum.GetValues(typeof(Pose))) Assert.IsTrue(art.Has(Poses.Name(pose)), Poses.Name(pose));
            // His shadow lies under his boots, also when a staff or a ring pushes him to the side of his canvas. Every boot is in the lowest rows of the still.
            Assert.AreEqual(BootsBesideTheMiddle[unit], set.Actions["idle"].Shade[0], 1.5, "his shadow is not under him");
            Assert.AreEqual(0, set.Actions["ko"].Shade[15], "he lies in the middle");
            Assert.IsTrue(art.Has(FighterFrames.Dazed) && art.Has(FighterFrames.Cast));

            // One pixel of the atlas is one of the approved figure: so many rows from his head to his feet, or more with a hat or a staff. His soles on the ground, as in his still.
            var stands = set.Actions["idle"].Pictures[0];
            Assert.GreaterOrEqual(stands.Height, body.Rows - 2);
            Assert.That(stands.PivotY * stands.Height, Is.InRange(-1.01, 2.01), "his feet are on the ground, a toe may be nearer to us");
            Assert.That(stands.PivotX, Is.InRange(0.0, 1.0));
            foreach (var action in set.Actions.Values)
                foreach (var (picture, i) in action.Pictures.Select((p, i) => (p, i)))
                    Assert.That((picture.PivotY * picture.Height) + action.Path[i].Y, Is.InRange(-1.01, 2.01), $"{action.Name} {i + 1}: he hangs in the air or stands in the ground");
            Assert.LessOrEqual(ArtMemory.Bytes(art), 8L * 1024 * 1024, "four of them and four others of the Arena are in memory at once");
        }

        /// <summary>Nobody changed the files by hand, or packed them from another figure.</summary>
        [TestCaseSource(nameof(Heroes))]
        public void TheFilesAreThoseOfTheRecord(string unit)
        {
            var record = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(Units, unit, "asset.json")));
            Assert.AreEqual((string?)record["animation"], Sum(Path.Combine(Units, unit, "animation.json")));
            var atlas = Path.Combine(Units, unit, "atlas_0.png");
            // GitHub's check has only the note that Git LFS leaves, and that has the same sum in it.
            Assert.AreEqual((string?)record["atlas"], File.ReadAllBytes(atlas)[0] == 0x89 ? Sum(atlas) : File.ReadAllText(atlas).Split('\n')[1].Split(':')[1].Trim());
        }

        /// <summary>No hero ever wears the figure of another: the pictures of each are cut out of his own still, and no two are the same. Kaeda stands on a page in her own drawings.</summary>
        [Test]
        public void NobodyWearsTheFigureOfAnother()
        {
            var repo = Path.Combine(DrawnUnits.Project, "..");
            foreach (var unit in Heroes)
            {
                var record = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(Units, unit, "asset.json")));
                var still = Newtonsoft.Json.Linq.JObject.Parse(File.ReadAllText(Path.Combine(repo, "art-src/units", unit, "still/pixels/asset.json")));
                Assert.AreEqual((string?)still["file"]!["sha256"], (string?)record["still"], unit + ": packed from another picture than his approved one");
            }
            Assert.AreEqual(Heroes.Length, Heroes.Select(u => File.ReadAllText(Path.Combine(Units, u, "atlas_0.png"), System.Text.Encoding.GetEncoding("iso-8859-1"))).Distinct().Count());

            var hers = Path.Combine(Units, "u01/Resources/Motion/u01");
            var body = Body.Of("u01", false);
            var kaeda = Figure.Read("u01", null, _ => StandingDrawings.Animation("u01", File.ReadAllText(hers + "/motion.json"), File.ReadAllText(hers + "/motion_parts.json"), body.FeetX, body.FeetY));
            var stands = kaeda.Parts[0].Set.Actions["idle"].Pictures;
            Assert.AreEqual(4, stands.Distinct().Count(), "she breathes");
            Assert.That(stands[0].PivotY * stands[0].Height, Is.InRange(-1.0, 3.01));
            Assert.IsTrue(kaeda.Parts[0].Set.Atlases.All(a => File.Exists(Path.Combine(hers, a.File))));
            Assert.Throws<FormatException>(() => StandingDrawings.Animation("u01", "{}", "{}", 0, 0));
            Assert.Throws<FormatException>(() => StandingDrawings.Animation("u04", File.ReadAllText(hers + "/motion.json"), File.ReadAllText(hers + "/motion_parts.json"), body.FeetX, body.FeetY), "Kaeda is no Rusk");

            // In the fight: whatever is loaded for him, he shows it only when it is his own. And both places ask for him by his own name.
            var fight = Start(7, Heroes.Take(4).ToArray());
            foreach (var figure in fight.Figures.Take(4))
                foreach (var unit in Heroes)
                    if (unit == figure.Id) Assert.DoesNotThrow(() => _ = new FighterFrames(Read(unit), figure));
                    else Assert.Throws<FormatException>(() => _ = new FighterFrames(Read(unit), figure), $"{figure.Id} in the figure of {unit}");
            StringAssert.Contains("UnitLibrary.Load(figure.Id) is { } pictures", File.ReadAllText(Path.Combine(DrawnUnits.Project, "Assets/Game/FramePlayer/Fight/FrameLooks.cs")));
            StringAssert.Contains("(UnitLibrary.Load(unit) ?? DrawingsOf(unit)) is { } pictures && pictures.Figure.Name == unit ?", File.ReadAllText(Path.Combine(DrawnUnits.Project, "Assets/Game/FramePlayer/Pages/PageFigure.cs")));
        }

        private static string Sum(string file)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            return string.Concat(sha.ComputeHash(File.ReadAllBytes(file)).Select(b => b.ToString("x2", CultureInfo.InvariantCulture)));
        }

        /// <summary>Whatever the config says of an ability: the strike is seen in the tick of each hit, the wind-up before it, nobody slides over the ground, and he is home at the end.</summary>
        [TestCase(new[] { 7 }, 15), TestCase(new[] { 9, 33 }, 45), TestCase(new[] { 1 }, 10), TestCase(new[] { 0 }, 3), TestCase(new[] { 17, 87, 103, 106, 109, 112, 115, 117, 120, 122, 129 }, 150),
         TestCase(new[] { 52, 59, 62, 65 }, 80), TestCase(new[] { 4, 5, 6, 30 }, 31), TestCase(new[] { 40, 60, 80 }, 80)]
        public void TheStrikeIsSeenWithEveryHit(int[] hits, int lasts)
        {
            foreach (var unit in Heroes)
                foreach (var name in new[] { "basic_1", "basic_2", "basic_3", "skill", "arts", "true_arts", "super_arts" })
                {
                    var art = Read(unit);
                    var action = art.Action(name);
                    var path = art.Parts[0].Set.Actions[name].Path;
                    var before = default(ArtPoint);
                    for (var step = 0; step <= lasts * 4; step++)
                    {
                        var tick = step / 4.0;
                        var frame = BlowClock.FrameOf(action, tick, hits, lasts);
                        Assert.That(frame, Is.InRange(1, action.Frames));
                        if (hits.Contains((int)tick) && tick == (int)tick) Assert.AreEqual(action.Hits[0], frame, $"{unit} {name}: hit at {tick}");
                        if (tick < hits[0]) Assert.Less(frame, action.Hits[0], $"{unit} {name}: he strikes too early, at {tick}");
                        var now = path[frame - 1];
                        if (lasts > 12 && step > 0 && before.Y == 0 && now.Y == 0) Assert.AreEqual(before.X, now.X, $"{unit} {name}: he slides at {tick}");
                        before = now;
                    }
                    if (lasts - hits[hits.Length - 1] >= 8) Assert.AreEqual(0, path[BlowClock.FrameOf(action, lasts, hits, lasts) - 1].X, $"{unit} {name}: he is not home");
                }
        }

        [Test]
        public void AWholeFightOfFour()
        {
            var fight = Start(7, "u02", "u04", "u05", "u10");
            var shown = fight.Figures.Take(4).Select(f => new FighterFrames(Read(f.Id), f)).ToArray();
            var seen = new HashSet<string>();
            int struck = 0, played = 0;
            fight.Ticked += () =>
            {
                for (var i = 0; i < 4; i++)
                {
                    var figure = fight.Figures[i];
                    shown[i].Show(figure.Pose, (float)(fight.Clock.Time - figure.PoseSince), figure.IsHelpless);
                    seen.Add(shown[i].Action.Name);
                }
                for (var i = 0; i < fight.Events.Count; i++)
                {
                    var what = fight.Events[i];
                    if (what.Type != BattleEventType.Hit || what.Source < 0 || what.Source > 3 || fight.Figures[what.Source].Unit.Action.Phase != ActionPhase.Performing || shown[what.Source].Action.Hits.Count == 0) continue;
                    if (fight.Figures[what.Source].Unit.Action.StartTick + fight.Figures[what.Source].Unit.Config.ActionIn(fight.Figures[what.Source].Unit.Action.Slot)!.Hits[0].AtTick > fight.State.Tick) continue; // a burn, or an older blow
                    if (shown[what.Source].Play is { }) played++;
                    Assert.GreaterOrEqual(shown[what.Source].Frame, shown[what.Source].Action.Hits[0] - 2, $"{fight.Figures[what.Source].Id} {shown[what.Source].Action.Name} in tick {fight.State.Tick}");
                    if (shown[what.Source].Frame == shown[what.Source].Action.Hits[0]) struck++;
                }
            };
            for (var i = 0; i < 30 * 240 && !fight.IsOver; i++)
            {
                if (i % 40 == 0) foreach (var tap in new[] { InputAction.Skill, InputAction.Arts, InputAction.TrueArts }) fight.Press(new BattleInput(0, 0, i / 40 % 4, tap));
                fight.Pass(1f / 30);
            }
            Assert.Greater(struck, 40, "the strike was seen with a hit");
            Assert.Greater(played, 40, "and it was one of his own plays (T-259)");
            foreach (var name in new[] { "idle", "move", "basic_1", "basic_2", "basic_3", "skill", FighterFrames.Cast }) CollectionAssert.Contains(seen, name);
        }

        /// <summary>He has fallen, stands dazed, brings something without a blow: each has its own picture. And whoever has no such pictures shows others, never none.</summary>
        [Test]
        public void EveryMomentHasAPicture()
        {
            var fight = Start(7, "u04", DrawnUnits.Unit);
            var frames = new FighterFrames(Read("u04"), fight.Figures[0]);
            frames.Show(Pose.Ko, 60, false);
            Assert.AreEqual(("ko", 16, true), (frames.Action.Name, frames.Frame, frames.IsDown));
            frames.Show(Pose.Idle, 0, true);
            Assert.AreEqual((FighterFrames.Dazed, false), (frames.Action.Name, frames.IsDown));
            var drawn = new FighterFrames(DrawnUnits.Read(DrawnUnits.Unit), fight.Figures[1]);
            drawn.Show(Pose.Idle, 500, true);
            Assert.AreEqual("idle", drawn.Action.Name);
            Assert.AreEqual(default(ArtPoint), drawn.Feet);
        }

        /// <summary>Four breathe one after the other.</summary>
        [Test]
        public void NobodyBreathesInStep()
        {
            var fight = Start(7, "u02", "u02", "u02", "u02");
            var all = fight.Figures.Take(4).Select(f => new FighterFrames(Read("u02"), f)).ToArray();
            foreach (var one in all) one.Show(Pose.Idle, 0, false);
            Assert.AreEqual(4, all.Select(a => a.Frame).Distinct().Count());
        }

        /// <summary>Enemies, and heroes without a figure, have no such folder: BattleStage gives them their plain shape, and their effects are those of a stand-in.</summary>
        [Test]
        public void WhoHasNoFigureStaysAsHeWas()
        {
            var units = UnitFolder.All(Units).Select(u => u.Name).ToArray();
            CollectionAssert.AreEquivalent(Heroes, units, "Kaeda has her own drawings (Motion), and nobody else is here");
            var stage = File.ReadAllText(Path.Combine(DrawnUnits.Project, "Assets/Game/BattleView/BattleStage.cs"));
            StringAssert.Contains("BattleLooks.Art == null ? null : BattleLooks.Art.Make(figure, Holder) ?? BattleLooks.Second?.Make(figure, Holder)", stage);
            StringAssert.IsMatch(@"Look = art \?\? .*new PlainFigure\(", stage);
        }

        /// <summary>The effects of his element come as before: whoever has art brings his own list, and it is that of the stand-in.</summary>
        [TestCaseSource(nameof(Heroes))]
        public void HisEffectsAreThoseOfHisElement(string unit)
        {
            var own = Read(unit).Parts[0].Set.Actions;
            var element = own["skill"].Effects[0].Id.Split('_')[1];
            var lent = FrameSet.Read(File.ReadAllText(Path.Combine(DrawnUnits.Project, "Assets/Art/Effects/Resources/StandInEffects", element, "animation.json")), element).Actions;
            foreach (var name in lent.Keys)
            {
                Assert.AreEqual(lent[name].Hits, own[name].Hits, name);
                Assert.AreEqual(lent[name].Effects.Select(e => (e.Frame, e.Id, e.At)).ToArray(), own[name].Effects.Select(e => (e.Frame, e.Id, e.At)).ToArray(), name);
            }
            if (Config.Value.Tables.UnitTable.TryFindById(unit, out var row)) Assert.AreEqual(row.Element.ToString().ToLowerInvariant(), element);
        }

        /// <summary>
        /// For a film: HERO_FILM=[file] writes what stands where in each picture of a fight, 60 a second. art-src/units/film.py draws it. HERO_LOOKS=u03,u07,u08,u14: who fights.
        /// </summary>
        [Test]
        public void Film()
        {
            var file = Environment.GetEnvironmentVariable("HERO_FILM");
            if (string.IsNullOrEmpty(file)) return;
            var looks = (Environment.GetEnvironmentVariable("HERO_LOOKS") ?? "u02,u04,u05,u10").Split(',');
            var fight = PlayedFightTests.Start(looks, 7, 1, false, 1);
            var layout = new FieldLayout(1080, 1920, 0, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli);
            var light = new GhostLight();
            var shown = looks.Select((id, i) => new FighterShow(Read(id), fight.Figures[i], light)).ToArray();
            fight.Gate.Fit(layout);
            var impact = new ImpactShow(fight, Config.Value.Impact!, Config.Value.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }); // its stops hold them back
            impact.Fit(layout);
            var lines = new List<string>();
            const int second = 60;
            for (var i = 0; i < second * 24 && !fight.IsOver; i++)
            {
                if (i % (second * 3 / 2) == 0) foreach (var tap in new[] { InputAction.Skill, InputAction.Arts, InputAction.TrueArts }) fight.Press(new BattleInput(0, 0, i / (second * 3 / 2) % 4, tap));
                fight.Pass(1f / second);
                var row = new List<string>();
                foreach (var figure in fight.Figures)
                {
                    if (figure.OpacityAt(fight.Clock.Time) <= 0) continue;
                    var place = fight.Place(layout, figure);
                    var at = figure.Unit.Index;
                    var what = "- 0 0 0";
                    if (at < shown.Length)
                    {
                        var show = shown[at];
                        show.Show(fight, layout, figure.Pose, (float)Math.Max(0, fight.Clock.Time - figure.Late - figure.PoseSince), figure.IsHelpless, 1, false, false);
                        var (frames, body) = (show.Frames, show.Body);
                        if (frames.Play != null)
                        {
                            what = FormattableString.Invariant($"{body.Action} {body.Frame} 0 {frames.Feet.X + frames.Shade:0.#}~0 {body.X:0.#} {body.Up:0.#} {body.Turn:0.#} {(body.Wide < 0 ? 1 : 0)} {Math.Abs(body.Wide):0.###} {body.High:0.###}");
                            foreach (var ghost in show.Ghosts.Where(g => g.Action != null)) what += FormattableString.Invariant($" {ghost.X:0.#},{ghost.Up:0.#}");
                        }
                        else what = FormattableString.Invariant($"{body.Action} {body.Frame} {(frames.IsDown ? 1 : 0)} {frames.Feet.X + frames.Shade}~{frames.Feet.X}");
                    }
                    row.Add(FormattableString.Invariant($"{figure.Id} {place.X:0.#} {place.FeetY:0.#} {place.Scale:0.##} {(place.Flipped ? 1 : 0)} {place.Order} {place.Width:0} {place.Height:0} {figure.HealthShare:0.00} {what}"));
                }
                foreach (var strike in fight.Strikes)
                    if (fight.Clock.Time - strike.Since < 4) row.Add(FormattableString.Invariant($"* {strike.Target} {fight.Clock.Time - strike.Since:0.#}"));
                row.Add(FormattableString.Invariant($"* -1 {fight.State.Tick} {fight.Moment.Kind}"));
                lines.Add(string.Join("|", row));
                impact.Draw(1f / second);
                while (impact.TakeSound(out _)) { }
            }
            File.WriteAllLines(file, lines);
        }
    }
}
