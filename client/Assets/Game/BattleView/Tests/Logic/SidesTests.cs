#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using Game.Config;
using Game.Sim;
using Game.Sim.FromConfig;
using NUnit.Framework;

namespace Game.BattleView.Tests
{
    /// <summary>A figure is drawn beside its place in the sim (Stands). Here real fights are played to their end, to see that this never tells a lie about who stands where.</summary>
    public sealed class SidesTests
    {
        private const float Near = 4_000;

        /// <summary>Units of the canvas for 1/1000 of a field unit, on a phone.</summary>
        private const float Pixel = 900f / 20_000;

        /// <summary>The one that the review found: the hound came from the left and bit, and was drawn behind the back of the hero.</summary>
        [Test]
        public void TheHoundStaysBeforeTheHeroItBites()
        {
            var bites = 0;
            var party = new[] { "u05", "u02", "u01", "u06" }.Select(id => Units.Single(u => u.Id == id)).ToArray();
            Play(new FightOrder("d_evolve_earth_3", Grown(party), 1).Start(Shipped.Value), 400, (fight, _) =>
            {
                foreach (var (source, target) in Hits(fight).Where(h => h.Source.IsEnemy && h.Target.Id == "u01"))
                {
                    bites++;
                    Assert.Greater(source.ColumnAt(1), target.ColumnAt(1), "tick {0}", fight.State.Tick);
                }
            });
            Assert.Greater(bites, 0);
        }

        [TestCase(false), TestCase(true)]
        public void NoHitChangesSides(bool arena)
        {
            int near = 0, wrong = 0;
            var gaps = new List<float>();
            var first = "";
            // Others too: every hit of the times of T-156 that was drawn on the wrong side is in one of these.
            foreach (var (name, fight) in Fights(arena).Concat(Others(arena)))
                Play(fight, 3_000, (_, _) =>
                {
                    foreach (var (source, target) in Hits(fight))
                    {
                        float real = target.XAt(1) - source.XAt(1), drawn = target.ColumnAt(1) - source.ColumnAt(1);
                        var isNear = Math.Abs(real) <= Near;
                        if (isNear) near++;
                        if (isNear) gaps.Add(Math.Abs(drawn - real));
                        if (real == 0 || Math.Sign(real) == Math.Sign(drawn)) continue;
                        wrong++;
                        if (first == "") first = $"{name}, tick {fight.State.Tick}: {source.Id} at {source.XAt(1):0}, drawn at {source.ColumnAt(1):0}, hits {target.Id} at {target.XAt(1):0}, drawn at {target.ColumnAt(1):0}";
                    }
                });
            gaps.Sort();
            TestContext.Out.WriteLine($"{near} near hits, sides swapped {wrong}; gap drawn otherwise than it is: median {gaps[gaps.Count / 2]:0}, one in ten {gaps[gaps.Count * 9 / 10]:0}, most {gaps[^1]:0}");
            Assert.Greater(near, 1_000);
            Assert.AreEqual(0, wrong, first);
        }

        /// <summary>In one tick nobody is drawn further than he can walk in it, or than the sim itself moved him (a push). Only who waited behind his place, in the Arena, hurries.</summary>
        [TestCase(false), TestCase(true)]
        public void NobodyIsDrawnFasterThanHeWalks(bool arena)
        {
            var most = 0f;
            var longest = 0;
            foreach (var (name, fight) in Fights(arena))
            {
                var before = fight.Figures.Select(f => f.ColumnAt(1)).ToArray();
                Play(fight, 3_000, (_, _) =>
                {
                    for (var i = 0; i < before.Length; i++)
                    {
                        var figure = fight.Figures[i];
                        float step = Math.Abs(figure.ColumnAt(1) - before[i]), real = Math.Abs(figure.XAt(1) - figure.XAt(0));
                        Assert.AreEqual(before[i], figure.ColumnAt(0), .01f, "{0}: no jump between two ticks", figure.Id);
                        var way = figure.IsEnemy ? -1 : 1;
                        var isBehind = arena && real > 0 && (figure.XAt(0) - before[i]) * way > 1;
                        Assert.LessOrEqual(step, (Math.Max(figure.Unit.Config.Movement.SpeedMilli, real) * (isBehind ? Figure.Hurry : 1)) + 1, "{0}, tick {1}: {2}", name, fight.State.Tick, figure.Id);
                        most = Math.Max(most, step);
                        before[i] = figure.ColumnAt(1);
                    }
                });
                longest = Math.Max(longest, fight.State.Tick);
            }
            TestContext.Out.WriteLine($"at most {most:0} in one tick; the longest fight {longest} ticks");
        }

        /// <summary>
        /// Whoever strikes keeps his ground (the review of T-137: the healer glided 126 pixels backwards in her second blow, 333 of 5,345 blows glided, and in the
        /// Arena 366 of 2,777). What the sim itself moves is not counted. One thing is stronger: nobody may be drawn past the one who fights him (NoHitChangesSides). Some
        /// strike without a pause while an enemy runs at them, and those go back with him, as late as possible.
        /// </summary>
        [TestCase(false, 400), TestCase(true, 70)]
        public void WhoeverStrikesKeepsHisGround(bool arena, int oneIn)
        {
            float most = 0, all = 0;
            // Whoever strikes from afar uses his skill in the very first tick, while the enemies still come, and goes back before them in the middle of it. With T-134 half of the heroes
            // strike from afar, so it comes more often and is counted by itself. The cure would be to draw him where he will meet them from the start.
            var (blows, slid, early, earlySlid, first) = (0, 0, 0, 0, "");
            // In the Arena it is rare, so there it counts like any other.
            bool IsEarly(Figure figure) => !arena && figure.Unit.Action.StartTick <= 1;
            var fights = Fights(arena);
            if (!arena) fights = fights.Append(("the healer of the review", new FightOrder("h2_1", Grown(new[] { "u06", "u04", "u05", "u01" }.Select(id => Units.Single(u => u.Id == id)).ToArray()), 2).Start(Shipped.Value)));
            foreach (var (name, fight) in fights)
            {
                var glides = new (int Serial, float Way)[fight.Figures.Count];
                Play(fight, 3_000, (_, _) =>
                {
                    for (var i = 0; i < glides.Length; i++)
                    {
                        var figure = fight.Figures[i];
                        if (figure.Unit.Action.Phase != ActionPhase.Performing) { glides[i] = default; continue; }
                        if (glides[i].Serial != figure.Unit.Action.Serial)
                        {
                            glides[i] = (figure.Unit.Action.Serial, 0);
                            if (IsEarly(figure)) early++; else blows++;
                        }
                        var step = Math.Abs(figure.ColumnAt(1) - figure.ColumnAt(0) - (figure.XAt(1) - figure.XAt(0)));
                        if (step <= .5f) continue;
                        var where = $"{name}, tick {fight.State.Tick}: {figure.Id} in {figure.Pose}";
                        // Somebody comes at him, stands before him or ran past him, or he had no reason. Whoever falls from a hit of this very tick was there when it fell.
                        var fallen = Hits(fight).Where(h => h.Source == figure).Select(h => h.Target).ToArray();
                        Assert.IsTrue(fight.Figures.Any(f => f.IsEnemy != figure.IsEnemy && (f.Unit.Alive || fallen.Contains(f)) && f.Unit.Present && Math.Abs(f.XAt(1) - figure.XAt(1)) < 16_000 &&
                            (f.XAt(1) != f.XAt(0) || Math.Abs(f.XAt(1) - figure.XAt(1)) <= Near)), where);
                        if (glides[i].Way == 0)
                        {
                            if (IsEarly(figure)) earlySlid++; else slid++;
                        }
                        glides[i].Way += step;
                        all += step;
                        if (glides[i].Way <= most) continue;
                        most = glides[i].Way;
                        first = where;
                    }
                });
            }
            TestContext.Out.WriteLine($"{blows} blows, {slid} of them glide, and {earlySlid} of {early} that began in the first tick, at most {most * Pixel:0} units of the canvas, {all * Pixel:0} together: {first}");
            Assert.Greater(blows, 1_000);
            Assert.LessOrEqual(slid, blows / oneIn, first);
            Assert.LessOrEqual(earlySlid, early / 4, first);
        }

        /// <summary>Whoever goes to an enemy is never drawn going back, as the hero in the middle of an Arena team was in his first seven ticks.</summary>
        [TestCase(false), TestCase(true)]
        public void NobodyWalksBackwardsIntoAFight(bool arena)
        {
            var (most, first) = (0f, "");
            foreach (var (name, fight) in Fights(arena).Concat(Others(arena)))
            {
                var back = new float[fight.Figures.Count];
                Play(fight, 3_000, (_, _) =>
                {
                    for (var i = 0; i < back.Length; i++)
                    {
                        var figure = fight.Figures[i];
                        float walked = figure.XAt(1) - figure.XAt(0), drawn = figure.ColumnAt(1) - figure.ColumnAt(0);
                        back[i] = walked * drawn < 0 ? back[i] + Math.Abs(drawn) : 0;
                        if (back[i] <= most) continue;
                        most = back[i];
                        first = $"{name}, tick {fight.State.Tick}: {figure.Id}";
                    }
                });
            }
            TestContext.Out.WriteLine($"at most {most * Pixel:0} units of the canvas the wrong way: {first}");
            Assert.LessOrEqual(most, 1, first);
        }

        /// <summary>
        /// Somebody waits 3,067 ahead of his place in the sim, and a slow enemy comes. From 9,000 on he goes back to where the sim has him, on his feet and away from
        /// the enemy, and at 2,500 he is there. Before that he does not stir.
        /// </summary>
        [Test]
        public void AnEnemyWhoComesSendsHimBackOnHisFeet()
        {
            var fight = OneWaits((19_000, false), (4_000, false));
            var hero = fight.Figures[0];
            var stand = hero.ColumnAt(1) - hero.XAt(1);
            var (steps, still, there) = (0, 0, 0);
            Assert.Greater(stand, 1_000);
            Play(fight, 400, (_, tick) =>
            {
                if (hero.Pose == Pose.Hit) return; // it bites
                Assert.AreEqual(0, hero.XAt(1) - hero.XAt(0), "the sim lets him stand");
                float away = fight.Figures[1].XAt(1) - hero.XAt(1), shift = hero.ColumnAt(1) - hero.XAt(1), step = hero.ColumnAt(1) - hero.ColumnAt(0);
                Assert.AreEqual(stand * Math.Min(1, Math.Max(0, (away - 2_500) / 6_500)), shift, 1, $"tick {tick}, {away} away");
                Assert.AreEqual(step == 0 ? Pose.Idle : Pose.Move, hero.Pose, $"tick {tick}, {away} away");
                Assert.LessOrEqual(step, 0, "away from the enemy, who is at larger numbers");
                if (step < 0) steps++;
                else if (away >= 9_000) still++;
                else if (away <= 2_500) there++;
            });
            Assert.That(new[] { steps, still, there }, Has.All.GreaterThan(5));
        }

        /// <summary>Who lies there and who comes only in the next battle sends nobody back.</summary>
        [Test]
        public void TheDeadAndThoseWhoWaitDoNotCount()
        {
            // The other battle waits at arm's length. OneWaits has it always; here nobody else comes near.
            var fight = OneWaits((19_000, true), (4_000, false));
            var (hero, stand) = (fight.Figures[0], fight.Figures[0].ColumnAt(1));
            Assert.Less(Math.Abs(fight.Figures[2].XAt(1) - hero.XAt(1)), 2_500);
            Play(fight, 60, (_, _) => Assert.AreEqual(stand, hero.ColumnAt(1)));

            // He stands 2,600 away and falls before the hero has gone back.
            fight = OneWaits((hero.Unit.Movement.X + 2_600, true), (19_000, true), true);
            hero = fight.Figures[0];
            var (alive, dead) = (0, 0);
            Play(fight, 60, (_, _) =>
            {
                var victim = fight.Figures.First(f => f.IsEnemy);
                Assert.Less(Math.Abs(victim.XAt(1) - hero.XAt(1)), 9_000);
                if (victim.Unit.Alive) alive++;
                else if (hero.ColumnAt(1) == hero.ColumnAt(0)) dead++;
                else Assert.AreEqual(0, dead, "he goes back before somebody who lies there");
            });
            Assert.Greater(alive, 0);
            Assert.Greater(dead, 10);
            Assert.Greater(hero.ColumnAt(1) - hero.XAt(1), 500);
        }

        /// <summary>Before whom he goes back in a blow: those whom the sim is about to hit with it, and nobody else. One, all around him, or everybody.</summary>
        [Test]
        public void ABlowCountsForAllWhomItHits()
        {
            foreach (var (shape, struck) in new[] { (AreaShape.Single, 1), (AreaShape.Box, 2), (AreaShape.All, 3) })
            {
                var whole = FightOrder.Test(Shipped.Value, 1).Start(Shipped.Value);
                var (first, kind) = (whole.Setup.Players[0], whole.Setup.Waves[0].Enemies[0]);
                var blow = first.Unit.ActionIn(ActionSlot.Basic)!;
                blow = blow with { ReachMilli = 20_000, Area = blow.Area with { Shape = shape, WidthMilli = 3_000 }, Hits = blow.Hits.Select(h => h with { AtTick = 5 }).ToArray() };
                UnitConfig With(UnitConfig unit, params ActionConfig[] actions) => unit with { MaxHealth = 1_000_000_000, Passives = Array.Empty<EffectConfig>(), Actions = actions };
                var enemies = new[] { 4_000, 5_000, 12_000 }.Select(x => kind with { Unit = With(kind.Unit), StartX = first.StartX + x }).ToArray();
                var setup = whole.Setup with { Players = new[] { first with { Unit = With(first.Unit, blow) } }, Waves = new[] { new WaveSetup { Enemies = enemies } } };
                var fight = new Fight(whole.Rules, setup, 1, new[] { "u01", "en_x", "en_y", "en_z" }, new[] { 1 });
                var me = fight.Figures[0];
                var strikes = typeof(Figure).GetMethod("Strikes", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
                var (before, blows) = (new List<int>(), 0);
                Play(fight, 90, (_, _) =>
                {
                    var hit = Hits(fight).Where(h => h.Source == me).Select(h => h.Target.Unit.Index).OrderBy(i => i).ToArray();
                    if (hit.Length > 0)
                    {
                        CollectionAssert.AreEqual(hit, before, $"{shape}, tick {fight.State.Tick}");
                        Assert.AreEqual(struck, hit.Length, $"{shape}");
                        blows++;
                    }
                    before = fight.Figures.Where(f => f.IsEnemy && (bool)strikes.Invoke(me, new object[] { f, fight.Figures })!).Select(f => f.Unit.Index).ToList();
                });
                Assert.Greater(blows, 1);
            }
        }

        /// <summary>One hero at the front who does nothing, one enemy, and one in the next battle. With a friend, who strikes the first one down, both are in one battle.</summary>
        private static Fight OneWaits((int X, bool Stands) enemy, (int X, bool Stands) next, bool withFriend = false)
        {
            var whole = FightOrder.Test(Shipped.Value, 1).Start(Shipped.Value);
            var kind = whole.Setup.Waves[0].Enemies[0];
            var players = whole.Setup.Players;
            UnitConfig Calm(UnitConfig unit) => unit with { Passives = Array.Empty<EffectConfig>(), Actions = Array.Empty<ActionConfig>() };
            WaveSetup Wave((int X, bool Stands) who, long health)
            {
                var slow = kind.Unit with { MaxHealth = health, Passives = Array.Empty<EffectConfig>(), Movement = kind.Unit.Movement with { SpeedMilli = 60, Style = MovementStyle.Melee } };
                return new WaveSetup { Enemies = new[] { kind with { Unit = who.Stands ? Calm(slow) : slow, StartX = who.X } } };
            }
            var party = new List<UnitSetup> { players[0] with { Unit = Calm(players[0].Unit) with { MaxHealth = 1_000_000_000 } } };
            if (withFriend) party.Add(players[1] with { Unit = players[1].Unit with { Actions = players[1].Unit.Actions.Select(a => a with { ReachMilli = 20_000, Hits = a.Hits.Select(h => h with { AtTick = 1 }).ToArray() }).ToArray() } });
            var setup = whole.Setup with { Players = party.ToArray(), Waves = new[] { Wave(enemy, withFriend ? 1 : 1_000_000_000), Wave(next, 1_000_000_000) } };
            // The one who falls has somebody beside him, or the battle would be over and he gone.
            if (withFriend) setup = setup with { Waves = new[] { new WaveSetup { Enemies = setup.Waves.SelectMany(w => w.Enemies).ToArray() } } };
            return new Fight(whole.Rules, setup, 1, party.Select((_, i) => "u0" + (i + 1)).Concat(new[] { "en_x", "en_y" }).ToArray(), new[] { 1 });
        }

        /// <summary>What is only for the picture stays there.</summary>
        [Test]
        public void TheSimNeverHearsOfIt()
        {
            foreach (var (name, fight) in Fights(false).Take(3).Concat(Fights(true).Take(3)))
            {
                var twin = Battle.Create(fight.Rules, fight.Setup, fight.Seed);
                Play(fight, 1_000, (_, _) =>
                {
                    twin.Step(ReadOnlySpan<BattleInput>.Empty);
                    Assert.AreEqual(twin.StateHash(), fight.Hash, name);
                });
            }
        }

        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(InRepo("config"))));

        private static IReadOnlyList<Game.Config.Unit> Units => Shipped.Value.Tables.UnitTable.All.ToArray();

        /// <summary>Every fifth stage, two seeds, and each time other heroes in other places. In the Arena the same four stand on the other side.</summary>
        private static IEnumerable<(string Name, Fight Fight)> Fights(bool arena)
        {
            var count = 0;
            foreach (var stage in Shipped.Value.Tables.StageTable.All.Where((_, i) => i % 5 == 0))
                foreach (var seed in new[] { 1, 2 })
                {
                    var dice = new Random((count++ * 31) + seed);
                    var team = Grown(Units.OrderBy(_ => dice.Next()).Take(4).ToArray());
                    var fight = new FightOrder(stage.Id, team, (ulong)seed).Start(Shipped.Value);
                    if (arena)
                    {
                        var ids = team.Select(p => p.UnitId).ToArray();
                        var theirs = fight.Setup.Players.Select(p => p with { StartX = fight.Rules.Movement.FieldWidthMilli - p.StartX }).ToArray();
                        fight = new Fight(fight.Rules, fight.Setup with { Waves = new[] { new WaveSetup { Enemies = theirs } } }, (ulong)seed, ids.Concat(ids).ToArray(), new[] { 1 });
                    }
                    yield return ($"{(arena ? "arena " : "")}{stage.Id}, seed {seed}, {string.Join(" ", team.Select(t => t.UnitId))}", fight);
                }
        }

        /// <summary>Other stages and seeds than the ones the numbers of Figure.StepAside were found with, and in the Arena another team on the other side.</summary>
        private static IEnumerable<(string Name, Fight Fight)> Others(bool arena)
        {
            var count = 0;
            foreach (var stage in Shipped.Value.Tables.StageTable.All.Where((_, i) => i % 5 == 2))
                foreach (var seed in new[] { 11, 12, 13 })
                {
                    var dice = new Random((++count * 97) + seed);
                    var team = Grown(Units.OrderBy(_ => dice.Next()).Take(4).ToArray());
                    var fight = new FightOrder(stage.Id, team, (ulong)seed).Start(Shipped.Value);
                    if (arena)
                    {
                        var other = Grown(Units.OrderBy(_ => dice.Next()).Take(4).ToArray());
                        var theirs = new FightOrder(stage.Id, other, (ulong)seed).Start(Shipped.Value).Setup.Players.Select(p => p with { StartX = fight.Rules.Movement.FieldWidthMilli - p.StartX }).ToArray();
                        fight = new Fight(fight.Rules, fight.Setup with { Waves = new[] { new WaveSetup { Enemies = theirs } } }, (ulong)seed, team.Concat(other).Select(p => p.UnitId).ToArray(), new[] { 1 });
                    }
                    yield return ($"{(arena ? "other arena " : "other ")}{stage.Id}, seed {seed}", fight);
                }
        }

        private static PlayerUnit[] Grown(IReadOnlyList<Game.Config.Unit> units) => units.Select((unit, place) => new PlayerUnit
        {
            UnitId = unit.Id,
            MaxHealth = unit.Stats90.Hp,
            Attack = unit.Stats90.Atk,
            Defense = unit.Stats90.Def,
            UnitSlot = place,
            // They save, as new units did by themselves until T-237: the counts of these tests are from such fights. With Arts at once one of 3,200 near hits in the Arena changes sides, also before T-237: a
            // defender on his way home is drawn .18 behind, is struck in the tick in which he passes the attacker, and may not hurry (NobodyIsDrawnFasterThanHeWalks). It is less than a tick of his way.
            Auto = new AutoSetup { Arts = Game.Sim.AutoArts.TrueArts },
        }).ToArray();

        private static void Play(Fight fight, int pictures, Action<Fight, int> eachTick)
        {
            fight.Ticked += () => eachTick(fight, fight.State.Tick);
            for (var i = 0; i < pictures && !fight.IsOver; i++)
            {
                fight.SkipMoment();
                fight.Pass(1f / 30);
            }
        }

        private static IEnumerable<(Figure Source, Figure Target)> Hits(Fight fight)
        {
            for (var i = 0; i < fight.Events.Count; i++)
            {
                var what = fight.Events[i];
                if (what.Type != BattleEventType.Hit || what.Source < 0 || what.Target < 0) continue;
                Figure source = fight.Figures[what.Source], target = fight.Figures[what.Target];
                if (source.IsEnemy != target.IsEnemy) yield return (source, target);
            }
        }

        private static string InRepo(string path, [CallerFilePath] string file = "")
        {
            var folder = Path.GetDirectoryName(file)!;
            while (!Directory.Exists(Path.Combine(folder, "art-src"))) folder = Path.GetDirectoryName(folder)!;
            return Path.Combine(folder, path);
        }
    }
}
#endif
