#if !UNITY_5_3_OR_NEWER
using System;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using NUnit.Framework;

namespace Game.Impact.Tests
{
    /// <summary>
    /// Behind a cut-in nobody hangs, and when it goes everybody stands there. In the film of a first game the field was empty for .07 s after each of 17 cut-ins, and then they came like ghosts (T-264).
    /// </summary>
    [Parallelizable(ParallelScope.Children)]
    public sealed class VeilTests
    {
        [Test]
        public void WhenThePanelGoesEverybodyStandsThere([Values("s1_4", ArtsStage.Giant)] string place, [Values(ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts)] ActionSlot level, [Values(1, 2, 3)] int speed,
            [Values(30, 60)] int perSecond, [Values] bool isSkipped)
        {
            var stage = new ArtsStage(place, 2, party: new[] { "u01", "u02", "u04", "u05" }, height: 2400);
            foreach (var id in stage.Fight.Figures.Where(f => !f.IsEnemy).Select(f => f.Id).Where(Paintings.Heroes.Contains)) stage.Show.Hang(id, Paintings.Of(id));
            for (var i = 1; i < speed; i++) stage.Fight.Clock.NextSpeed();
            int ends = 0, behind = 0;
            var had = false;
            // The stage draws them before the cut-in of the same picture is laid, and again when it is told (BattleStage).
            var drawn = new float[stage.Fight.Figures.Count];
            foreach (var figure in stage.Fight.Figures) figure.Veiled += f => drawn[f.Unit.Index] = f.Veil;
            for (var k = 0; k < perSecond * 20 && !stage.Fight.IsOver; k++)
            {
                // One after the other, and now and then two at once: one follows right after another.
                var at = k / (float)perSecond;
                if (k % (perSecond * 5 / 4) == 0)
                {
                    for (var i = 0; i < 4; i++) stage.Fill(i, level == ActionSlot.Arts ? 100_000 : level == ActionSlot.TrueArts ? 200_000 : 300_000);
                    var who = (int)(at / 1.25f) % 4;
                    Press(who);
                    if ((int)(at / 1.25f) % 3 == 2) Press((who + 1) % 4);
                }
                if (isSkipped && stage.Show.CutIn.IsOn && stage.Show.CutIn.Time > .25f) stage.Show.EndCutIn();
                foreach (var figure in stage.Fight.Figures) drawn[figure.Unit.Index] = figure.Veil;
                stage.Next(1f / perSecond);
                var has = CutInShow.HasPanel(stage.Show.Over);
                if (has && stage.Fight.Figures[0].Veil >= 1) behind++;
                if (!has)
                {
                    if (had) ends++;
                    foreach (var figure in stage.Fight.Figures.Where(f => f.Unit.Alive && f.Unit.Present)) Assert.That(drawn[figure.Unit.Index], Is.Zero, $"{figure.Id} at {stage.Now:0.00}, {(had ? "the first picture without the panel" : "no panel")}");
                }
                had = has;
            }
            Assert.That(ends, Is.GreaterThan(3), "panels that went");
            if (level != ActionSlot.TrueArts) Assert.That(behind, Is.GreaterThan(10), "nobody hangs behind a panel");

            void Press(int i) => stage.Fight.Press(new BattleInput(0, 0, i, InputAction.Skill + (level - ActionSlot.Skill)));
        }

        /// <summary>
        /// Two abilities at once: the second painting was gray, and the field shone through it, for the light of both had no room. It waits for its light now behind the first one (T-264). The team is that of the film of a
        /// first game. In other fights with a giant there can still be too little room: 19 pictures of 660 at most in January 2027, and it was up to 65 in a row.
        /// </summary>
        [Test]
        public void TheSecondOfTwoIsWholeAsWell([Values(1, 2)] int speed, [Values(1, 2, 3)] int seed)
        {
            var party = new[] { "u08", "u14", "u05", "u04" };
            var stage = new ArtsStage("s1_4", (ulong)seed, party: party, height: 2400);
            foreach (var id in party.Where(Paintings.Heroes.Contains)) stage.Show.Hang(id, Paintings.Of(id));
            while (stage.Fight.Clock.Speed != speed) stage.Fight.Clock.NextSpeed();
            var seen = 0;
            for (var k = 0; k < 60 * 16; k++)
            {
                if (k % 320 == 5)
                    for (var i = 0; i < 2; i++)
                    {
                        stage.Fill(i, 100_000);
                        stage.Flick(i);
                    }
                stage.Next();
                if (CutInShow.HasPanel(stage.Show.Over)) seen++;
                Assert.That(stage.Show.LightOfHer, Is.EqualTo(1), $"at {stage.Now:0.00} she is there with less than all of her light");
            }
            Assert.That(seen, Is.GreaterThan(60));
        }

        /// <summary>
        /// The first one after the way to the next battle: the field has just got its light, and hers had no room beside it. Now her name comes first and she waits for her light. OPEN (T-264): at 2x there can still be too
        /// little room. In these twelve fights she was dim in 191 pictures, and it is 56 now. This holds what is reached; the aim is none.
        /// </summary>
        [Test]
        public void TheFirstOneAfterTheWayIsSeldomDim()
        {
            var (seen, dim) = (0, 0);
            foreach (var (party, speed, later) in from p in new[] { "u08,u14,u05,u04", "u01,u02,u04,u05" } from s in new[] { 1, 2 } from l in new[] { 0, 5, 20 } select (p, s, l))
            {
                var stage = new ArtsStage("s1_4", 1, true, party: party.Split(','), enemiesFall: true, height: 2400);
                foreach (var id in party.Split(',').Where(Paintings.Heroes.Contains)) stage.Show.Hang(id, Paintings.Of(id));
                while (stage.Fight.Clock.Speed != speed) stage.Fight.Clock.NextSpeed();
                var (was, since, ways, left) = (MomentKind.None, -1, 0, 0);
                for (var k = 0; k < 60 * 90 && !stage.Fight.IsOver; k++)
                {
                    if (since == later)
                    {
                        stage.Fill(ways % 4, 100_000);
                        stage.Flick(ways % 4);
                        ways++;
                        left = 90;
                    }
                    stage.Next();
                    var now = stage.Fight.Moment.Kind;
                    since = was == MomentKind.Between && now != was ? 0 : since >= 0 ? since + 1 : -1;
                    was = now;
                    if (left-- <= 0) continue;
                    if (CutInShow.HasPanel(stage.Show.Over)) seen++;
                    if (stage.Show.LightOfHer < 1) dim++;
                }
                Assert.That(ways, Is.GreaterThan(1));
            }
            TestContext.Out.WriteLine($"{seen} pictures with her, {dim} dim");
            Assert.That(seen, Is.GreaterThan(600));
            Assert.That(dim, Is.LessThanOrEqualTo(60), "pictures in which she is there with less than all of her light");
        }

        /// <summary>
        /// An Arts ends a battle and is not over itself. The fight does not tick on the way to the next one, so there it still ran, had struck, and its color was gone: sky and ground were black for up to 2.3 s, as long as the
        /// cut-in of the next one stood. The team, its numbers and the fights are those of the film (90 times in 60 fights then).
        /// </summary>
        [Test]
        public void AnArtsThatEndedTheBattleLeavesNoBlack([Values("s1_4", "s1_5")] string place, [Values(0, 1, 2)] int part)
        {
            var carried = 0;
            for (var seed = 1 + (part * 10); seed <= 10 + (part * 10); seed++)
            {
                var stage = new ArtsStage(place, (ulong)seed, true, party: new[] { "u08", "u15", "u05", "u07" }, enemiesFall: true);
                var (black, was) = (0f, MomentKind.None);
                for (var k = 0; k < 60 * 90 && !stage.Fight.IsOver; k++)
                {
                    stage.Next();
                    var now = stage.Fight.Moment.Kind;
                    var goesOn = was == MomentKind.Between && now != was ? stage.Fight.Figures.Take(4).FirstOrDefault(f => f.Unit.Action.Phase != ActionPhase.None && ImpactRows.IsArts(f.Unit.Action.Slot)) : null;
                    was = now;
                    if (goesOn != null)
                    {
                        carried++;
                        // And another one at once.
                        for (var i = 0; i < 4; i++)
                        {
                            if (stage.Fight.Figures[i] == goesOn) continue;
                            stage.Fill(i, 100_000);
                            stage.Flick(i);
                            break;
                        }
                    }
                    var dark = stage.Show.Field[0];
                    black = dark.Alpha > .6f && dark.Shade == 0 ? black + ArtsStage.Picture : 0;
                    Assert.That(black, Is.LessThanOrEqualTo(.1f), $"seed {seed} at {stage.Now:0.0}: dark, and no color in it");
                }
            }
            TestContext.Out.WriteLine($"{carried} times an Arts went on over the way");
            Assert.That(carried, Is.GreaterThan(0), "an Arts that went on over the way");
        }
    }
}
#endif
