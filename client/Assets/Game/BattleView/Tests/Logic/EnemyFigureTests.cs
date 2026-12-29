using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using Element = Game.Sim.Element;

namespace Game.BattleView.Tests
{
    /// <summary>T-241: who of the enemies has drawings, and which of them a real fight shows.</summary>
    public sealed class EnemyFigureTests
    {
        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(Repo(), "config"))));
        private static readonly string Pictures = Path.Combine(Repo(), "client/Assets/Art/Enemies/Resources");

        /// <summary>Whoever has one of the four bodies is drawn in the colors of his element. All others are bosses, and those have the giant.</summary>
        [Test]
        public void EveryEnemyHasAFigure()
        {
            var bosses = Shipped.Value.Tables.BossTable.All.Select(b => b.Enemy).ToHashSet(StringComparer.Ordinal);
            var wanted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var enemy in Shipped.Value.Tables.EnemyTable.All)
            {
                if (EnemyFigures.BodyOf(enemy.Id) == null)
                {
                    Assert.IsTrue(bosses.Contains(enemy.Id), enemy.Id + ": neither one of our bodies nor a boss, so he would be a plain shape");
                    continue;
                }
                var element = (Element)Enum.Parse(typeof(Element), enemy.Element.ToString(), true);
                foreach (var (body, light) in EnemyFigures.Needed(new[] { (enemy.Id, element) }))
                {
                    var name = EnemyFigures.PictureOf(body, light);
                    Assert.IsNotNull(name, enemy.Id);
                    wanted.Add(name!);
                }
            }
            Assert.AreEqual(17, wanted.Count, "hounds in five elements, the others in three, and three captains");
            CollectionAssert.AreEqual(wanted.OrderBy(n => n, StringComparer.Ordinal), Directory.GetFiles(Path.Combine(Pictures, "Enemies"), "*.png")
                .Select(f => "Enemies/" + Path.GetFileNameWithoutExtension(f)).OrderBy(n => n, StringComparer.Ordinal), "each picture there is, and no other");
        }

        /// <summary>figure_sizes: as large as the code says, in true pixels, on the ground, five drawings that differ, and the captain is higher than his knights. pack.py measures the pictures.</summary>
        [Test]
        public void FigureSizes()
        {
            var measured = JObject.Parse(File.ReadAllText(Path.Combine(Repo(), "client/Assets/Game/BattleView/Tests/Logic/enemies.json")));
            var files = Directory.GetFiles(Path.Combine(Pictures, "Enemies"), "*.png");
            Assert.AreEqual(files.Length, measured.Count);
            var bytes = 0L;
            foreach (var file in files)
            {
                var name = Path.GetFileNameWithoutExtension(file);
                var about = measured[name]!;
                Assert.AreEqual((string)about["sha256"]!, Sha256(file), name + ": measured before it was changed. Run art-src/worlds/pack.py");
                Assert.AreEqual((EnemyFigures.CellWide * EnemyFigures.Across, EnemyFigures.CellHigh * EnemyFigures.Rows), ((int)about["size"]![0]!, (int)about["size"]![1]!), name);
                Assert.LessOrEqual((int)about["colors"]!, 64, name + ": pixel art has few colors");
                bytes += (long)about["size"]![0]! * (long)about["size"]![1]! * 4;
                var body = (EnemyBody)Enum.Parse(typeof(EnemyBody), name.Split('_')[0], true);
                (int Left, int Top, int Right, int Bottom, int Many) Of(EnemyPose pose)
                {
                    var five = about["drawings"]![pose == EnemyPose.Windup ? "wind_up" : pose.ToString().ToLowerInvariant()]!.Select(n => (int)n!).ToArray();
                    return (five[0], five[1], five[2], five[3], five[4]);
                }
                foreach (EnemyPose pose in Enum.GetValues(typeof(EnemyPose)))
                {
                    var at = Of(pose);
                    Assert.Greater(at.Many, 1_500, $"{name} {pose}: nobody is there");
                    Assert.That(at.Left > 0 && at.Top > 0 && at.Right < EnemyFigures.CellWide && at.Bottom < EnemyFigures.CellHigh, $"{name} {pose}: cut off");
                    var reach = about["reach"]![pose == EnemyPose.Windup ? "wind_up" : pose.ToString().ToLowerInvariant()]!;
                    Assert.AreEqual(((int)reach[0]!, (int)reach[1]!), EnemyFigures.EdgesOf(body, pose), $"{name} {pose}: how far he reaches without his weapon");
                    // Nothing sticks out of a hound that is a weapon, nor beyond whoever lies.
                    if (body == EnemyBody.Hound || pose == EnemyPose.Down) Assert.AreEqual((EnemyFigures.FeetX - at.Left, at.Right - EnemyFigures.FeetX), EnemyFigures.EdgesOf(body, pose), $"{name} {pose}: all of him");
                    // The sole is an outline on the line of the ground, or one pixel beside it.
                    if (body != EnemyBody.Mage || pose == EnemyPose.Down) Assert.That(at.Bottom, Is.InRange(EnemyFigures.FeetY - 1, EnemyFigures.FeetY + 2), $"{name} {pose}: on the ground");
                    else Assert.Less(at.Bottom, EnemyFigures.FeetY - 4, $"{name} {pose}: he floats");
                }
                // A weapon or the crest may stand higher than the head, and no drawing makes him another size.
                var high = EnemyFigures.FeetY - Of(EnemyPose.Stand).Top;
                Assert.That(high, Is.InRange(EnemyFigures.RowsOf(body) - 5, EnemyFigures.RowsOf(body) + 40), name);
                Assert.That(Of(EnemyPose.Windup).Many / (float)Of(EnemyPose.Stand).Many, Is.InRange(.75f, 1.3f), name + ": the same size when he winds up");
                Assert.That(Of(EnemyPose.Strike).Many / (float)Of(EnemyPose.Stand).Many, Is.InRange(.7f, 1.35f), name + ": the same size when he strikes");
                int Head(string pose) => EnemyFigures.FeetY - (int)about["head"]![pose]!;
                // There his bar hangs: over helmet, hood and comb, and not far over them. The ears of a hound are thinner than what the measure counts.
                Assert.That(EnemyFigures.RowsOf(body) - Head("stand"), Is.InRange(0, 5), name + ": where his head ends");
                // The beaten knight leans on his upright sword: his head is asked, not the pommel. Both by the same measure.
                Assert.Less(Head("down"), Head("stand") * .85f, name + ": beaten he is low");
            }
            TestContext.Out.WriteLine($"{files.Length} pictures, {bytes / 1048576f:0.0} MB if all were loaded at once");
        }

        /// <summary>Whatever a stage has in its waves: all pictures of its enemies together are smaller than those of one hero in true pixels (4.5 MB).</summary>
        [Test]
        public void ThreeWavesStayInsideTheMemory()
        {
            const long One = EnemyFigures.CellWide * EnemyFigures.Across * EnemyFigures.CellHigh * EnemyFigures.Rows * 4;
            var elements = Shipped.Value.Tables.EnemyTable.All.ToDictionary(e => e.Id, e => (Element)Enum.Parse(typeof(Element), e.Element.ToString(), true));
            var most = Shipped.Value.Tables.StageTable.All.Max(stage => stage.Waves.SelectMany(w => w.Enemies).Where(e => e.Boss == null && EnemyFigures.BodyOf(e.Enemy!) != null)
                .Select(e => (EnemyFigures.BodyOf(e.Enemy!), elements[e.Enemy!])).Distinct().Count());
            TestContext.Out.WriteLine($"at most {most} pictures in one stage, {most * One / 1048576f:0.0} MB");
            Assert.Greater(most, 2);
            Assert.LessOrEqual(most * One, 4.5 * 1048576);
        }

        [TestCase("en_ember_hound", EnemyBody.Hound)]
        [TestCase("en_brine_crab_l35", EnemyBody.Shield)]
        [TestCase("en_spore_moth_l60", EnemyBody.Mage)]
        [TestCase("en_root_knight_first", EnemyBody.Knight)]
        [TestCase("en_bell_warden_l15", null)]
        [TestCase("en_fire_giant_advanced", null)]
        [TestCase("en_hound_master", null)]
        [TestCase("u01", null)]
        public void TheIdSaysTheBody(string id, EnemyBody? body)
        {
            Assert.AreEqual(body, EnemyFigures.BodyOf(id));
            Assert.AreEqual((104, body is { } known ? EnemyFigures.RowsOf(known) : 104), (Body.Of(id, false).Rows, Body.Of(id, false).Head));
            var place = new FieldLayout(1080, 1920, 0, 20_000, 4_000).Place(9_000, 2_000, true, Body.Of(id, false), 0);
            Assert.AreEqual(Body.Of(id, false).Head * place.Scale, place.FeetY - place.HeadY, .01f, "what hangs over him hangs over his own head");
        }

        [TestCase("s1_5", true)]
        [TestCase("s1_4", false)]
        [TestCase("s2_5", true)]
        [TestCase("fire_giant_advanced", false)]
        [TestCase("nobody_knows_it", false)]
        public void TheCaptainStandsInTheFifthStage(string stage, bool has) => Assert.AreEqual(has, EnemyFigures.HasCaptain(Shipped.Value, stage));

        /// <summary>His name and bar hang over the comb. The knight of any other stage has none, and they strike and are struck alike: only the head differs.</summary>
        [TestCase("s1_5", EnemyBody.Captain)]
        [TestCase("s1_4", EnemyBody.Knight)]
        public void TheBarHangsOverTheComb(string stage, EnemyBody body)
        {
            var unit = Shipped.Value.Tables.UnitTable.All.First();
            var fight = new FightOrder(stage, new[] { new PlayerUnit { UnitId = unit.Id, MaxHealth = unit.Stats90.Hp, Attack = unit.Stats90.Atk, Defense = unit.Stats90.Def } }, 1).Start(Shipped.Value);
            var knights = fight.Figures.Where(f => f.IsEnemy && EnemyFigures.BodyOf(f.Id) == EnemyBody.Knight).ToArray();
            Assert.IsNotEmpty(knights);
            foreach (var knight in knights) Assert.AreEqual((EnemyFigures.RowsOf(body), Body.Normal.Rows), (knight.Body.Head, knight.Body.Rows));
        }

        /// <summary>
        /// A whole fight, looked at sixty times a second: he strikes in the very picture in which his damage comes, and whoever is beaten lies.
        /// </summary>
        [Test]
        public void TheyDoWhatTheFightSays()
        {
            var fight = FightOrder.Test(Shipped.Value, 7).Start(Shipped.Value);
            fight.SkipMoment();
            int struck = 0, blows = 0, fallen = 0;
            var shown = new HashSet<EnemyPose>();
            var tick = -1;
            for (var i = 0; i < 60 * 240 && !fight.IsOver; i++)
            {
                fight.Pass(1f / 60);
                var time = fight.Clock.Time;
                foreach (var figure in fight.Figures.Where(f => f.IsEnemy && EnemyFigures.BodyOf(f.Id) != null && f.OpacityAt(time) > 0))
                {
                    var body = EnemyFigures.BodyOf(figure.Id)!.Value;
                    var (pose, forward, up) = EnemyMoves.Of(fight, figure, body, figure.Pose, (float)Math.Max(0, time - figure.PoseSince));
                    shown.Add(pose);
                    Assert.LessOrEqual(Math.Abs(forward), 12, figure.Id);
                    Assert.That(up, Is.InRange(body == EnemyBody.Mage ? -3 : 0, 5), figure.Id + ": on his ground");
                    if (!figure.Unit.Alive)
                    {
                        fallen++;
                        if (time - figure.PoseSince > 5) Assert.AreEqual(EnemyPose.Down, pose);
                        continue;
                    }
                }
                if (fight.State.Tick == tick) continue;
                tick = fight.State.Tick;
                foreach (var strike in fight.Strikes.Where(s => s.Since >= time - 1))
                {
                    var source = fight.Figures[strike.Source];
                    if (!source.IsEnemy || EnemyFigures.BodyOf(source.Id) is not { } kind || !source.Unit.Alive || source.IsHelpless || source.Unit.Break.IsBroken) continue;
                    blows++;
                    if (EnemyMoves.Of(fight, source, kind, source.Pose, 0).Pose == EnemyPose.Strike) struck++;
                }
            }
            TestContext.Out.WriteLine($"{blows} blows, {struck} seen as one, {fallen} of the fallen; {string.Join(", ", shown)}");
            Assert.Greater(blows, 3);
            Assert.AreEqual(blows, struck, "each blow is seen when it lands");
            Assert.Greater(fallen, 0);
            CollectionAssert.IsSupersetOf(shown, (EnemyPose[])Enum.GetValues(typeof(EnemyPose)));
        }

        /// <summary>As long as his last orb is full he holds his blow up: what the orbs say, he says too. Struck meanwhile he does not let go. Broken or beaten he does.</summary>
        [Test]
        public void HeWindsUpWhenTheOrbWarns()
        {
            var fight = FightOrder.Test(Shipped.Value, 7).Start(Shipped.Value);
            fight.SkipMoment();
            fight.Pass(1f / 60);
            var figure = fight.Figures.First(f => f.IsEnemy && f.Unit.Alive && f.Unit.Present && EnemyFigures.BodyOf(f.Id) != null);
            EnemyPose Now(Pose pose) => EnemyMoves.Of(fight, figure, EnemyBody.Hound, pose, 5).Pose;
            var orbs = fight.Rules.Break.OrbsToCast;
            Assert.Greater(orbs, 1);
            figure.Unit.Break.Orbs = orbs - 1;
            Assert.AreEqual(EnemyPose.Struck, Now(Pose.Hit), "one is missing");
            Assert.That(Now(Pose.Idle), Is.EqualTo(EnemyPose.Stand).Or.EqualTo(EnemyPose.Breath));
            figure.Unit.Break.Orbs = orbs;
            foreach (var pose in new[] { Pose.Idle, Pose.Move, Pose.Hit }) Assert.AreEqual(EnemyPose.Windup, Now(pose), pose.ToString());
            figure.Unit.Break.IsBroken = true;
            Assert.AreEqual(EnemyPose.Struck, Now(Pose.Idle), "broken: no blow comes");
            Assert.AreEqual(EnemyPose.Down, Now(Pose.Ko));
        }

        /// <summary>GitHub's check has no pictures from Git LFS, only a line of text that says the same number.</summary>
        private static string Sha256(string file)
        {
            var bytes = File.ReadAllBytes(file);
            if (bytes[0] != 0x89) return Regex.Match(File.ReadAllText(file), "oid sha256:([0-9a-f]{64})").Groups[1].Value;
            using var sha = SHA256.Create();
            return string.Concat(sha.ComputeHash(bytes).Select(b => b.ToString("x2")));
        }

        private static string Repo()
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "strings"))) folder = folder.Parent;
            return folder!.FullName;
        }
    }
}
