using System;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.Sim.FromConfig;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Units and stages of the config as they are, set up as the server does it, in the moments that a review of T-029 found: each of them was
    /// over the limit of light before there was one last gate (ruling R85). No element, price or health is changed for them.
    /// </summary>
    public sealed class RealFights
    {
        private const string Raid = "raid_dawn_herald_5", Giant = "fire_giant_advanced", Four = "u01 u02 u04 u05", Others = "u01 u06 u02 u05";

        private static readonly float?[] Grounds = { null, .2f, .45f, .8f };

        /// <summary>Whole fights. The player only has auto Arts off, waits until everybody's gauge is full, and taps from then on.</summary>
        [TestCase(Four, Raid, 8, 2, CutInMode.Full, 19)]
        [TestCase(Four, Raid, 8, 2, CutInMode.Short, 19)]
        [TestCase(Four, Raid, 8, 2, CutInMode.Off, 19)]
        [TestCase(Four, Giant, 1, 2, CutInMode.Short, 30)]
        [TestCase(Others, Giant, 1, 2, CutInMode.Short, 30)]
        [TestCase(Others, Giant, 6, 2, CutInMode.Short, 29)]
        [TestCase(Others, Giant, 7, 2, CutInMode.Short, 30)]
        public void AsAPlayerPlaysThem(string party, string stage, int seed, int speed, CutInMode mode, int seconds)
        {
            var fight = Start(party, stage, (ulong)seed, false, false);
            if (speed == 2) fight.Clock.NextSpeed();
            var (isTapping, wait) = (false, new double[4]);
            Watch(fight, mode, seconds, screen =>
            {
                var four = fight.Figures.Take(4).Select(f => f.Unit).ToArray();
                if (four.All(u => !u.Alive || u.Gauge.Milli >= u.Gauge.MaxMilli)) isTapping = true;
                if (isTapping) Tap(fight, screen.Now, false, false, wait);
            });
        }

        /// <summary>The boss alone, and everybody comes to him with a gauge that he saved: the normal way to play one.</summary>
        [TestCase(Four, Giant, 9, 1, CutInMode.Full, false)]
        [TestCase(Four, Giant, 9, 1, CutInMode.Full, true)]
        [TestCase(Four, Giant, 7, 1, CutInMode.Short, false)]
        [TestCase(Four, Giant, 4, 1, CutInMode.Off, false)]
        [TestCase(Four, Raid, 3, 2, CutInMode.Full, true)]
        [TestCase(Others, Giant, 9, 1, CutInMode.Short, true)]
        public void WithSavedGauges(string party, string stage, int seed, int speed, CutInMode mode, bool isHighest)
        {
            var fight = Start(party, stage, (ulong)seed, true, false);
            if (speed == 2) fight.Clock.NextSpeed();
            Watch(fight, mode, 15, Saved(fight, false, isHighest));
        }

        /// <summary>Four players, each with a finger of his own. Units of the Dark are still to come, so here the element is changed.</summary>
        [TestCase("u01 u06 u01 u06", 10, true)]
        [TestCase(Four, 9, false)]
        public void FourPlayers(string party, int seed, bool isDark)
        {
            var fight = Start(party, Giant, (ulong)seed, true, true, isDark ? Darkened : (Func<BattleSetup, BattleSetup>?)null);
            Watch(fight, CutInMode.Full, 15, Saved(fight, true, true));
        }

        /// <summary>Whoever wants fewer flashes and less shaking, with the score sheets of u01, on several grounds, also at 2x: no flash over a large place at all comes a third time, no dark is more than half, and the camera stands still.</summary>
        [TestCase(1, false)]
        [TestCase(2, true)]
        public void CalmWithSheets(int speed, bool isHighest)
        {
            var fight = Start(Four, Giant, 9, true, false);
            if (speed == 2) fight.Clock.NextSpeed();
            var screen = new WholeScreen(fight, true, Grounds, new SeenCutIns(null, _ => { })).WithSheets();
            var play = Saved(fight, false, isHighest);
            var (dark, hers) = (0f, 0);
            while (screen.Now < 15 && !fight.IsOver)
            {
                play(screen);
                screen.Next();
                dark = Math.Max(dark, screen.Show.Field[0].Alpha);
                Assert.AreEqual(0, fight.Gate.View.More);
                if (fight.Figures[0].Unit.Action is { Phase: ActionPhase.Performing } action && ImpactRows.IsArts(action.Slot)) hers++;
            }
            var area = Grounds.Select((_, g) => screen.LargestThrice(g).Area).Max();
            TestContext.Out.WriteLine($"{area / 1000:0}k, dark {dark:0%}, {hers} pictures of her Arts");
            Assert.Greater(hers, 60);
            Assert.That(dark, Is.InRange(.3f, Fights.Config.Impact!.Dark.ArtsBp / 10_000f));
            Assert.Less(area, WholeScreen.LargeArea);
        }

        private static BattleSetup Darkened(BattleSetup setup) => setup with { Players = Attacks.All(setup, Element.Dark).Players };

        /// <summary>Everybody's gauge is full after 3 s, and again every 12 s: sooner than it fills by itself.</summary>
        internal static Action<WholeScreen> Saved(Fight fight, bool isTogether, bool isHighest)
        {
            var (times, wait) = (0, new double[4]);
            return screen =>
            {
                if (screen.Now <= 3) return;
                if (screen.Now > 3 + (12 * times))
                {
                    times++;
                    foreach (var figure in fight.Figures.Take(4)) figure.Unit.Gauge.Milli = figure.Unit.Gauge.MaxMilli;
                }
                Tap(fight, screen.Now, isTogether, isHighest, wait);
            };
        }

        /// <summary>One finger goes round the four cards. Together each has his own.</summary>
        internal static void Tap(Fight fight, double now, bool isTogether, bool isHighest, double[] wait)
        {
            for (var i = 0; i < 4; i++)
            {
                var unit = fight.Figures[i].Unit;
                if (!unit.Alive || (unit.Action.Phase != ActionPhase.None && unit.Action.Slot != ActionSlot.Basic) || now < wait[i]) continue;
                if (!isTogether && i != (int)(now * 6) % 4) continue;
                if (isHighest) fight.Press(new BattleInput(0, unit.Setup.PlayerSlot, unit.Setup.UnitSlot, InputAction.SuperArts));
                if (isHighest) fight.Press(new BattleInput(0, unit.Setup.PlayerSlot, unit.Setup.UnitSlot, InputAction.TrueArts));
                fight.Press(new BattleInput(0, unit.Setup.PlayerSlot, unit.Setup.UnitSlot, InputAction.Arts));
                wait[i] = now + .15;
            }
        }

        /// <param name="isLast">Only the last battle of the stage.</param>
        internal static Fight Start(string party, string stage, ulong seed, bool isLast, bool isTogether, Func<BattleSetup, BattleSetup>? change = null)
        {
            var config = Fights.Config;
            var units = party.Split(' ').Select((id, i) =>
            {
                var unit = config.Tables.UnitTable.FindById(id);
                return new PlayerUnit { UnitId = id, MaxHealth = unit.Stats90.Hp, Attack = unit.Stats90.Atk, Defense = unit.Stats90.Def, Equipment = new string?[3], PlayerSlot = isTogether ? i : 0, UnitSlot = isTogether ? 0 : i };
            }).ToArray();
            var setup = SetupFromConfig.Make(config, stage, units);
            var waves = config.Tables.StageTable.FindById(stage).Waves.ToArray();
            if (isLast) (setup, waves) = (setup with { Waves = new[] { setup.Waves.Last() } }, new[] { waves.Last() });
            if (change != null) setup = change(setup);
            var ids = units.Select(u => u.UnitId).Concat(waves.SelectMany(w => w.Enemies).Select(s => s.Boss == null ? s.Enemy! : config.Tables.BossTable.FindById(s.Boss).Enemy)).ToArray();
            var fight = new Fight(RulesFromConfig.Make(config), setup, seed, ids, isTogether ? config.Combat.Auto.CoopSpeeds : config.Combat.Auto.SoloSpeeds);
            if (!isLast) foreach (var figure in fight.Figures.Take(4)) fight.Press(BattleInput.SetAuto(0, figure.Unit.Setup.PlayerSlot, figure.Unit.Setup.UnitSlot, AutoSlot.Arts, AutoMode.Off));
            fight.SkipMoment();
            return fight;
        }

        private static void Watch(Fight fight, CutInMode mode, int seconds, Action<WholeScreen> play)
        {
            var screen = new WholeScreen(fight, false, Grounds, new SeenCutIns(null, _ => { }) { Mode = mode }).WithSheets();
            while (screen.Now < seconds && !fight.IsOver)
            {
                play(screen);
                screen.Next();
            }
            var six = Grounds.Select((_, g) => screen.LargestThrice(g)).ToArray();
            var seven = Grounds.Select((_, g) => screen.LargestThrice(g, 7)).ToArray();
            var what = $"{string.Join(" ", six.Select(a => $"{a.Area / 1000:0}k at {a.At:0.00}"))}, a fourth flash {string.Join(" ", seven.Select(a => $"{a.Area / 1000:0}k"))}, lights {screen.MostBegan}, until {screen.Now:0.0}";
            TestContext.Out.WriteLine(what);
            Assert.LessOrEqual(screen.MostBegan, 3, what);
            Assert.Less(six.Max(a => a.Area), WholeScreen.LargeArea, what);
        }
    }
}
