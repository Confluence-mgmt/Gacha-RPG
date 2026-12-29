using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Config;
using Game.Sim;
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
            Assert.AreEqual(body is { } known ? EnemyFigures.RowsOf(known) : 104, Body.Of(id, false).Rows);
        }

        [TestCase("s1_5", true)]
        [TestCase("s1_4", false)]
        [TestCase("s2_5", true)]
        [TestCase("fire_giant_advanced", false)]
        [TestCase("nobody_knows_it", false)]
        public void TheCaptainStandsInTheFifthStage(string stage, bool has) => Assert.AreEqual(has, EnemyFigures.HasCaptain(Shipped.Value, stage));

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
            EnemyPose Now(Pose pose) => EnemyMoves.Of(fight, figure, EnemyBody.Hound, pose, 2).Pose;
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

        private static string Repo()
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "strings"))) folder = folder.Parent;
            return folder!.FullName;
        }
    }
}
