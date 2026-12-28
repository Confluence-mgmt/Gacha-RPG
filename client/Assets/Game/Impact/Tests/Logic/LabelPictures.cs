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

        private static void Play(LabelTests.Kind kind, int glass, Func<Desk, ImpactShow, Game.Motion.BodyShow, int, bool> each)
        {
            var fight = LabelTests.Of(kind, 1);
            var desk = new Desk(fight, glass);
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Fights.Config.Impact!, Fights.Config.Combat.CutIn, new SeenCutIns(null, _ => { }) { Mode = CutInMode.Off }, effects: effects);
            show.Fit(desk.Field);
            var motion = new Game.Motion.MotionShow(fight, Fights.Config, SheetStage.SheetsOf, text => throw new InvalidOperationException(text));
            var bodies = new Game.Motion.BodyShow(fight, motion, SheetStage.SheetsOf);
            bodies.Fit(desk.Field, 1);
            show.Follow(motion, bodies);
            for (var i = 0; i < 60 * 40 && !fight.IsOver; i++)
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
