using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using NUnit.Framework;

namespace Game.FramePlayer.Tests
{
    /// <summary>The ways of the heroes who move by code (T-259), out of the files that go into the app, with the ticks of the real config, on a glass 1080 wide.</summary>
    public sealed class PlayTests
    {
        private static readonly string[] Heroes = { "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u14", "u15" }, Runners = { "u03", "u04", "u07", "u10" };
        private static readonly string[] Blows = { "basic_1", "basic_2", "basic_3", "skill", "arts", "true_arts", "super_arts" };
        private static readonly Lazy<GameConfig> Config = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(DrawnUnits.Project, "../config"))));
        private static readonly Dictionary<string, FrameSet> Sets = Heroes.ToDictionary(u => u, u => UnitFolder.All(Path.Combine(DrawnUnits.Project, UnitFolder.Root)).Single(f => f.Name == u).Read().Parts.Single().Set);

        private const float Glass = 540; // pixels of the art

        /// <summary>A hound and a giant before those who run up, and a giant far from the others. The glass is 540 pixels of the art wide.</summary>
        private static PlayRoom[] Rooms(string unit) => Runners.Contains(unit)
            ? new[] { new PlayRoom(38, 44, 250, 290, 400), new PlayRoom(0, 182, 290, 250, 380) }
            : new[] { new PlayRoom(300, 44, 410, 130, 400), new PlayRoom(200, 182, 430, 110, 380) };

        private static (PlaySheet Sheet, int[] Hits, int Lasts) Of(string unit, string blow)
        {
            var id = unit + "_" + blow.Split('_')[0];
            var row = Config.Value.Tables.SkillTable.FindById(id);
            return (Sets[unit].Plays[blow], row.Hits.Select(h => h.AtTick).ToArray(), row.DurationTicks);
        }

        private static IEnumerable<PlayShot> Shots(string unit, string blow, PlayRoom room, bool isCalm = false)
        {
            var (sheet, hits, lasts) = Of(unit, blow);
            for (var step = 0; step <= lasts * 4; step++) yield return sheet.At(step / 4.0, hits, lasts, room, isCalm);
        }

        private static float Wide(IEnumerable<PlayShot> shots) => shots.Max(s => s.X) - shots.Min(s => s.X);

        /// <summary>Is it all of his picture on the glass? Where he leans, each corner of it.</summary>
        private static (float Left, float Right, float Top, float Low) Edges(string unit, PlayShot shot)
        {
            var p = Sets[unit].Actions[FrameSet.PlayAction].Pictures[shot.Pose - 1];
            double left = -p.PivotX * p.Width, right = left + p.Width, low = -p.PivotY * p.Height, top = low + p.Height, turn = shot.Turn * Math.PI / 180, middle = PlayShot.MiddleAt(shot.Up);
            var corners = new[] { (left, low), (left, top), (right, low), (right, top) }.Select(c => (X: (c.Item1 * Math.Cos(turn)) - ((c.Item2 - middle) * Math.Sin(turn)), Y: (c.Item1 * Math.Sin(turn)) + ((c.Item2 - middle) * Math.Cos(turn)) + middle)).ToArray();
            double l = corners.Min(c => c.X), r = corners.Max(c => c.X);
            if (shot.LooksBack) (l, r) = (-r, -l);
            return ((float)(shot.X + l), (float)(shot.X + r), (float)(shot.Up + corners.Max(c => c.Y)), (float)(shot.Up + corners.Min(c => c.Y)));
        }

        [Test]
        public void EveryHeroHasHisOwnPlays()
        {
            foreach (var blow in Blows)
            {
                foreach (var unit in Heroes)
                {
                    var (sheet, hits, lasts) = Of(unit, blow);
                    Assert.IsTrue(sheet.Fits(hits.Length), $"{unit} {blow}: the config has other hits. Run art-src/units/by_code.py");
                    CollectionAssert.AreEqual(hits, sheet.Hits, $"{unit} {blow}: run art-src/units/by_code.py");
                    var last = sheet.At(lasts, hits, lasts, Rooms(unit)[0], false);
                    Assert.AreEqual((0, 0), ((int)last.X, (int)last.Up), $"{unit} {blow}: he is home at the end");
                }
                // Nobody has the way of another: it differs by a fifth of a body somewhere, in the same time.
                var ways = Heroes.ToDictionary(u => u, u => { var (s, h, l) = Of(u, blow); return Enumerable.Range(0, 41).Select(i => s.At(l * i / 40.0, h, l, Rooms("u02")[0], false)).ToArray(); });
                foreach (var one in Heroes)
                    foreach (var two in Heroes.Where(u => string.CompareOrdinal(u, one) > 0))
                        Assert.Greater(ways[one].Zip(ways[two], (a, b) => Math.Abs(a.X - b.X) + Math.Abs(a.Up - b.Up) + Math.Abs(a.Turn - b.Turn)).Max(), 12, $"{blow}: {one} moves as {two}");
            }
            foreach (var unit in Heroes)
            {
                Assert.AreEqual(Blows.Length, Blows.Select(b => string.Join(" ", Shots(unit, b, Rooms(unit)[0]).Select(s => $"{s.Pose} {s.X:0} {s.Up:0}"))).Distinct().Count(), unit + ": two of his abilities are one");
            }
        }

        [TestCaseSource(nameof(Heroes))]
        public void TheyCrossTheGlass(string unit)
        {
            float body = Body.Of(unit, false).Rows;
            foreach (var room in Rooms(unit))
            {
                PlayShot[] arts = Shots(unit, "arts", room).ToArray(), higher = Shots(unit, "true_arts", room).ToArray(), super = Shots(unit, "super_arts", room).ToArray();
                TestContext.WriteLine($"{unit} near {room.Near}: arts {Wide(arts) / Glass:P0} wide, {arts.Max(s => s.Up) / body:0.0} bodies high; true {Wide(higher) / Glass:P0}, {higher.Max(s => s.Up) / body:0.0}");
                Assert.IsTrue(Wide(arts) >= .3f * Glass || arts.Max(s => s.Up) >= .5f * body, $"arts: {Wide(arts):0} wide, {arts.Max(s => s.Up):0} high");
                Assert.IsTrue(Wide(higher) >= .3f * Glass || higher.Max(s => s.Up) >= .5f * body, "true_arts");
                Assert.IsTrue(higher.Max(s => s.Up) > arts.Max(s => s.Up) + 10 || Wide(higher) > Wide(arts) + 10, "true_arts is no more than arts");
                var gone = super.Select(s => Edges(unit, s)).Select(e => e.Low >= room.Over || e.Right <= -room.Ahead || e.Left >= room.Behind).ToArray();
                Assert.Greater(gone.Count(g => g), 1, "super_arts: he leaves the glass");
                Assert.LessOrEqual(gone.Count(g => g) / 4.0 / 30, .31, "and is not away for long");
            }
        }

        [Test]
        public void ABlowInTheTickOfEachHit()
        {
            foreach (var unit in Heroes)
                foreach (var blow in Blows)
                {
                    var (sheet, hits, lasts) = Of(unit, blow);
                    foreach (var moved in new[] { 0, 2 }) // also when the rules move them a little
                    {
                        var at = hits.Select(h => h + moved).ToArray();
                        foreach (var room in Rooms(unit))
                            foreach (var hit in at)
                            {
                                PlayShot before = sheet.At(hit - .1, at, lasts + moved, room, false), now = sheet.At(hit, at, lasts + moved, room, false), after = sheet.At(hit + .9, at, lasts + moved, room, false);
                                Assert.AreNotEqual(before.Pose, now.Pose, $"{unit} {blow} {hit}: the picture of the blow comes with the hit");
                                Assert.AreEqual(now.Pose, after.Pose, $"{unit} {blow} {hit}: and stays");
                                Assert.Greater(before.Ghosts, 0, $"{unit} {blow} {hit}: after-images on his way");
                                Assert.Less(Math.Abs(before.X - now.X) + Math.Abs(before.Up - now.Up), 12, $"{unit} {blow} {hit}: he is there, he does not jump there");
                            }
                    }
                }
        }

        [Test]
        public void NoTwoBlowsAlike()
        {
            foreach (var unit in Heroes)
                foreach (var blow in Blows.Skip(3))
                {
                    var (sheet, hits, lasts) = Of(unit, blow);
                    var blows = hits.Select(h => sheet.At(h, hits, lasts, Rooms(unit)[1], false)).ToArray();
                    for (var i = 1; i < blows.Length; i++) Assert.AreNotEqual((blows[i - 1].Pose, blows[i - 1].LooksBack), (blows[i].Pose, blows[i].LooksBack), $"{unit} {blow}: hits {i} and {i + 1}");
                }
        }

        /// <summary>Who strikes nobody with his hands throws light: it leaves him before each hit and is at the enemy in its tick.</summary>
        [TestCase("u05")]
        [TestCase("u14")]
        public void WhatTheyThrowIsThereWithTheHit(string unit)
        {
            foreach (var blow in Blows)
                foreach (var room in Rooms(unit))
                {
                    var (sheet, hits, lasts) = Of(unit, blow);
                    if (hits.Length > 0) Assert.AreEqual(hits.Length, sheet.Bolts, blow);
                    else Assert.Greater(sheet.Bolts, 0, blow + ": a gift goes up over all of them");
                    for (var i = 0; i < hits.Length; i++)
                    {
                        Assert.IsNull(sheet.BoltAt(i, hits[i] + .1, hits, lasts, room, false), "it is gone");
                        var there = sheet.BoltAt(i, hits[i] - .01, hits, lasts, room, false)!.Value;
                        Assert.AreEqual(-(room.Near + (room.Deep / 2)), there.X, 6, $"{unit} {blow} {i}");
                        Assert.AreEqual(room.Tall / 2, there.Up, 6, $"{unit} {blow} {i}");
                        Assert.IsNotNull(sheet.BoltAt(i, hits[i] - 1.4, hits, lasts, room, false), $"{unit} {blow} {i}: and it was seen on its way");
                    }
                }
        }

        /// <summary>A gift for all of them goes up from the staff and out there. Farther on it hung in the sky as a few crystals of nobody (T-264, all three blind judges).</summary>
        [Test]
        public void AGiftGoesOutOverTheStaff()
        {
            var gifts = 0;
            foreach (var unit in new[] { "u05", "u14" })
                foreach (var blow in Blows)
                    foreach (var room in Rooms(unit))
                    {
                        var (sheet, hits, lasts) = Of(unit, blow);
                        if (hits.Length > 0) continue;
                        gifts++;
                        float most = 0;
                        for (var i = 0; i < sheet.Bolts; i++)
                        {
                            var from = float.NaN;
                            for (var ticks = 0f; ticks < lasts; ticks += .5f)
                                if (sheet.BoltAt(i, ticks, hits, lasts, room, false) is { } bolt)
                                {
                                    if (float.IsNaN(from)) from = bolt.Up;
                                    most = Math.Max(most, bolt.There);
                                    if (bolt.Up - from > 80) Assert.Zero(bolt.There, $"{unit} {blow} at {ticks}: {bolt.Up - from:0} over the staff");
                                }
                        }
                        Assert.Greater(most, .8f, $"{unit} {blow}: it was seen");
                    }
            Assert.Greater(gifts, 0);
        }

        [Test]
        public void TheTankNeverHops()
        {
            foreach (var blow in Blows)
                foreach (var room in Rooms("u07"))
                    foreach (var shot in Shots("u07", blow, room)) Assert.AreEqual(0, shot.Up, blow);
        }

        [TestCaseSource(nameof(Heroes))]
        public void NobodyIsCutOff(string unit)
        {
            foreach (var blow in Blows)
                foreach (var room in Rooms(unit))
                {
                    var (sheet, hits, lasts) = Of(unit, blow);
                    var away = blow == "super_arts" ? (From: hits[hits.Length - 2] + 1, To: hits[hits.Length - 1]) : (From: 1000, To: 1000);
                    for (var step = 0; step <= lasts * 4; step++)
                    {
                        if (step / 4.0 >= away.From && step / 4.0 < away.To) continue; // he goes out there, and comes back
                        var shot = sheet.At(step / 4.0, hits, lasts, room, false);
                        var (left, right, top, _) = Edges(unit, shot);
                        Assert.GreaterOrEqual(shot.Up, -1e-4f, $"{unit} {blow} {step / 4.0}: in the ground");
                        if (step == 0) Assert.LessOrEqual(Math.Abs(shot.X) + shot.Up, 1, $"{unit} {blow}: he begins where he stands");
                        var stands = Edges(unit, new PlayShot(shot.Pose, 0, shot.Up, shot.Turn, shot.LooksBack, 1, 1, 0)); // the fight has put him so near to the edge: that is not his way
                        Assert.GreaterOrEqual(left, Math.Min(-room.Ahead, stands.Left) - 12, $"{unit} {blow} {step / 4.0}: cut off on the left");
                        Assert.LessOrEqual(right, Math.Max(room.Behind, stands.Right) + 12, $"{unit} {blow} {step / 4.0}: cut off on the right");
                        Assert.LessOrEqual(top, room.Over + 1, $"{unit} {blow} {step / 4.0}: cut off above");
                    }
                }
        }

        [Test]
        public void CalmIsCalm()
        {
            foreach (var unit in Heroes)
                foreach (var blow in Blows)
                    foreach (var room in Rooms(unit))
                    {
                        PlayShot[] calm = Shots(unit, blow, room, true).ToArray(), usual = Shots(unit, blow, room).ToArray();
                        Assert.IsTrue(calm.All(s => s.Ghosts == 0 && Math.Abs(s.Turn) <= 15), $"{unit} {blow}");
                        Assert.LessOrEqual(calm.Max(s => s.Up), (.35f * usual.Max(s => s.Up)) + 4, $"{unit} {blow}: as high as before");
                        Assert.LessOrEqual(Wide(calm), Math.Max(.45f * Glass, Wide(usual)), $"{unit} {blow}");
                        if (!blow.StartsWith("basic")) Assert.Less(Wide(calm) + calm.Max(s => s.Up), .75f * (Wide(usual) + usual.Max(s => s.Up)), $"{unit} {blow}: no less than before");
                        CollectionAssert.AreEqual(usual.Select(s => s.Pose), calm.Select(s => s.Pose), "the same pictures at the same time");
                    }
        }

        /// <summary>Struck down in the middle of a leap: he flies home in a fifth of a second, he is not there at once.</summary>
        [Test]
        public void CutOffInTheAirHeFliesHome()
        {
            var fight = FightOrder.Test(Config.Value, 7).Start(Config.Value);
            fight.SkipMoment();
            var hero = fight.Figures.First(f => Heroes.Contains(f.Id));
            var frames = new FighterFrames(UnitFolder.All(Path.Combine(DrawnUnits.Project, UnitFolder.Root)).Single(f => f.Name == hero.Id).Read(), hero);
            frames.Show(Pose.Arts, 5, false); // he gathers before the sim lets him begin
            Assert.IsNotNull(frames.Play);
            frames.Show(Pose.Idle, 0, false);
            Assert.IsNull(frames.Play);
            var flew = false;
            for (var i = 0; i < 30 * 120 && !flew; i++)
            {
                if (i % 30 == 0) fight.Press(new BattleInput(0, 0, hero.Unit.Index, i % 60 == 0 ? InputAction.Arts : InputAction.Skill));
                fight.Pass(1f / 30);
                frames.Show(hero.Pose, (float)(fight.Clock.Time - hero.PoseSince), hero.IsHelpless);
                if (frames.Play is not { } || Math.Abs(frames.Feet.X) + frames.Feet.Y < 40) continue;
                flew = true;
                var was = frames.Feet;
                frames.Show(Pose.Hit, 0, false);
                Assert.IsNull(frames.Play);
                Assert.AreEqual(was.X, frames.Feet.X, .01);
                Assert.AreEqual(was.Y, frames.Feet.Y, .01);
                frames.Show(Pose.Hit, 3, false);
                Assert.Less(Math.Abs(frames.Feet.X) + frames.Feet.Y, 25);
                frames.Show(Pose.Idle, 0, false);
                frames.Show(Pose.Idle, 6, false);
                Assert.AreEqual(default(ArtPoint), frames.Feet);
            }
            Assert.IsTrue(flew);
        }

        [Test]
        public void AWrongPlayIsRefusedInWords()
        {
            var good = File.ReadAllText(Path.Combine(DrawnUnits.Project, UnitFolder.Root, "u04/animation.json"));
            Assert.DoesNotThrow(() => FrameSet.Read(good, "u04"));
            foreach (var (from, to, says) in new[] { ("\"ease\":\"both\"", "\"ease\":\"soon\"", "soon"), ("\"out\":\"up\"", "\"out\":\"down\"", "down"), ("\"pose\":4", "\"pose\":994", "whole number"), ("\"play\":{\"frames\"", "\"plai\":{\"frames\"", "play") })
            {
                StringAssert.Contains(from, good);
                StringAssert.Contains(says, Assert.Throws<FormatException>(() => FrameSet.Read(good.Replace(from, to), "u04"))!.Message);
            }
        }
    }
}
