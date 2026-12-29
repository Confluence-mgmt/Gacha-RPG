#if !UNITY_5_3_OR_NEWER // pictures to look at, for a machine without Unity
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleOverlay.Tests;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;
using Desk = Game.BattleOverlay.Tests.Desk;

namespace Game.Impact.Tests
{
    /// <summary>T-219, to look at: real fights of four against four with the figures, the place, the effects and all that is written over them.</summary>
    [Parallelizable(Fights.AtOnce)]
    public sealed class LabelPictures
    {
        /// <summary>LABEL_PICTURES=1 writes the fullest moments of whole fights into client/Build/places, for Art/Places/Paint~/fights.mjs. Without it the test looks for those moments only.</summary>
        [Test, Combinatorial]
        public void PicturesOfFullMoments([Values(LabelTests.Kind.Arena, LabelTests.Kind.Crowd)] LabelTests.Kind kind, [Values(0, 1, 2)] int glass)
        {
            var isWritten = Environment.GetEnvironmentVariable("LABEL_PICTURES") == "1";
            // By day and at dusk: the arena is at dusk, the crowd stands on the fields of the second chapter.
            var stage = kind == LabelTests.Kind.Arena ? Game.Sim.FromConfig.ArenaSetup.StageId : "s2_4";
            // Once to find the moments, once more to draw them: drawing is slow, and the same dice give the same fight.
            var best = new List<(int Count, int Picture)>();
            Play(kind, glass, (desk, _, _, i) =>
            {
                var many = desk.Overlay.Numbers.Shown.Count(n => n.Group.Alpha > .7f) * 2 + desk.Overlay.Sheet.Groups.Count(g => g.On && g.Id.StartsWith("Used ", StringComparison.Ordinal)) + (desk.Overlay.Chain.IsOn ? 3 : 0);
                if (i > 40) best.Add((many, i));
                return true;
            });
            var chosen = new List<int>();
            foreach (var (_, at) in best.OrderByDescending(b => b.Count))
            {
                if (chosen.Count == 3) break;
                if (chosen.All(c => Math.Abs(c - at) > 200)) chosen.Add(at);
            }
            Assert.AreEqual(3, chosen.Count);
            if (!isWritten) return;
            Play(kind, glass, (desk, show, bodies, i) =>
            {
                if (chosen.IndexOf(i) is var n && n < 0) return true;
                PlaceTests.Save($"full-{kind}-{n + 1}-{Desk.Glasses[glass].Name}".ToLowerInvariant(), desk, stage, show, bodies);
                return i < chosen.Max();
            });
        }

        /// <summary>The way to the next battle, the loot when it lies there and when it is counted, and an Arts Chain of four players.</summary>
        [Test]
        public void PicturesOfMoments([Values(0, 1, 2)] int glass)
        {
            var isWritten = Environment.GetEnvironmentVariable("LABEL_PICTURES") == "1";
            var seen = new HashSet<string>();
            var since = 0;
            void Take(string name, Desk desk, ImpactShow show, Game.Motion.BodyShow bodies)
            {
                if (seen.Add(name) && isWritten) PlaceTests.Save($"{name}-{Desk.Glasses[glass].Name}", desk, "s1_1", show, bodies);
            }
            // One real fight as it goes, everybody on Auto and nothing set by hand: in its first third, in its last one, and shortly before the end.
            var length = Game.BattleOverlay.Tests.Fights.Start(1);
            while (!length.IsOver) length.Pass(.1f);
            Play(Game.BattleOverlay.Tests.Fights.Start(1), glass, (desk, show, bodies, _) =>
            {
                var part = (double)desk.Fight.State.Tick / length.State.Tick;
                if (desk.Fight.Moment.Kind != MomentKind.None || desk.Fight.Clock.IsHeld || desk.Overlay.End.Phase != Game.BattleOverlay.EndPhase.Fighting) return true;
                if (part > .2) Take("fight-first", desk, show, bodies);
                if (part > .75) Take("fight-last", desk, show, bodies);
                if (part > .93) Take("fight-end", desk, show, bodies);
                return part < .95;
            });
            var whole = Game.BattleOverlay.Tests.Fights.Start(1);
            whole.Clock.NextSpeed();
            Play(whole, glass, (desk, show, bodies, _) =>
            {
                if (desk.Fight.Moment.Kind == MomentKind.Between && desk.Fight.Clock.Time - desk.Fight.Moment.Since > 45) Take("way", desk, show, bodies);
                if (desk.Overlay.End.Phase != Game.BattleOverlay.EndPhase.Standing) return desk.Overlay.End.Phase == Game.BattleOverlay.EndPhase.Fighting;
                since++;
                if (since == 4) desk.Overlay.Give(new Game.BattleOverlay.LootGiven(3, 50, 12_800));
                if (since == 4 + 45) Take("loot-lies", desk, show, bodies);
                if (since == 4 + 126) Take("loot", desk, show, bodies);
                return true;
            });
            var (tapped, said) = (0, "");
            Play(ChainTests.Together(isFilm: true, health: 60_000), glass, (desk, show, bodies, i) =>
            {
                if (i % 40 == 10 && tapped < 4)
                {
                    desk.Fight.State.Units[tapped].Gauge.Milli = desk.Fight.State.Units[tapped].Gauge.MaxMilli;
                    desk.Fight.Press(new BattleInput(0, tapped, 0, InputAction.Arts));
                    tapped++;
                }
                var count = desk.Overlay.Chain.IsOn ? desk.Group("Chain/Count")["/Number"].Text : "";
                since = count == said ? since + 1 : 0; // some pictures after it has struck
                said = count;
                if (since == 20 && count == "2") Take("chain-two", desk, show, bodies);
                if (since == 30 && count == "4") Take("chain-most", desk, show, bodies);
                return i < 600;
            });
            // The four cards at four places of the gauge, items that wait and items that are ready.
            Play(Game.BattleOverlay.Tests.Fights.Start(1, Game.BattleOverlay.Tests.Fights.WithoutAuto), glass, (desk, show, bodies, i) =>
            {
                for (var k = 0; k < 4; k++) desk.Fight.State.Units[k].Gauge.Milli = new[] { 70_000, 140_000, 250_000, 300_000 }[k];
                if (i is 20 or 30 or 40) desk.Fight.Press(new BattleInput(0, i / 10 - 2, i / 10 - 2, InputAction.Equip1 + (i / 10 - 2)));
                if (i == 230) Take("gauges", desk, show, bodies);
                return i < 230;
            });
            CollectionAssert.AreEquivalent(new[] { "way", "loot-lies", "loot", "chain-two", "chain-most", "gauges", "fight-first", "fight-last", "fight-end" }, seen);
        }

        private static void Play(LabelTests.Kind kind, int glass, Func<Desk, ImpactShow, Game.Motion.BodyShow, int, bool> each) => Play(LabelTests.Of(kind, 1), glass, each);

        private static void Play(Fight fight, int glass, Func<Desk, ImpactShow, Game.Motion.BodyShow, int, bool> each)
        {
            var desk = new Desk(fight, glass);
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(desk.Field);
            var motion = new Game.Motion.MotionShow(fight, Fights.Config, SheetStage.SheetsOf, text => throw new InvalidOperationException(text));
            var bodies = new Game.Motion.BodyShow(fight, motion, SheetStage.SheetsOf);
            bodies.Fit(desk.Field, 1);
            show.Follow(motion, bodies);
            for (var i = 0; i < 60 * 100 && desk.Overlay.End.Phase < Game.BattleOverlay.EndPhase.Word; i++)
            {
                desk.Picture(Stage.Picture);
                for (var one = 0; one < fight.Figures.Count; one++) bodies.Of(one);
                show.Draw(Stage.Picture);
                while (show.TakeSound(out _)) { }
                if (!each(desk, show, bodies, i)) return;
            }
        }
    }
}
#endif
