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
            foreach (var (name, fight) in Fights(arena))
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

        private static PlayerUnit[] Grown(IReadOnlyList<Game.Config.Unit> units) => units.Select((unit, place) => new PlayerUnit
        {
            UnitId = unit.Id,
            MaxHealth = unit.Stats90.Hp,
            Attack = unit.Stats90.Atk,
            Defense = unit.Stats90.Def,
            UnitSlot = place,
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
