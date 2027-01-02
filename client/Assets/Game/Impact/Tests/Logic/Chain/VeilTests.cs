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
        /// A painting came gray, with the field shining through it, when the light of the last second had no room for it: the second of two, the first one after the way, one of four (T-264). It waits for its light now and is
        /// whole from its first picture on. A few find no room at all, and then their name does not come either: 3 in 100 in January 2027. And the fight stands no longer for them than before.
        /// </summary>
        [Test]
        public void APaintingIsWholeFromItsFirstPicture([Values("u08,u14,u05,u04", "u01,u02,u07,u14")] string party, [Values("s1_4", ArtsStage.Giant)] string place, [Values(1, 2)] int speed, [Values("four", "two", "way")] string how)
        {
            var (seen, called, came, held) = (0, 0, 0, 0f);
            for (ulong seed = 1; seed < 3; seed++)
            {
                var stage = new ArtsStage(place, seed, how == "way", party: party.Split(','), enemiesFall: how == "way", height: 2400);
                foreach (var id in party.Split(',').Where(Paintings.Heroes.Contains)) stage.Show.Hang(id, Paintings.Of(id));
                while (stage.Fight.Clock.Speed != speed) stage.Fight.Clock.NextSpeed();
                var (was, who) = (MomentKind.None, (-1, ActionSlot.Skill));
                (int, float)? first = null;
                var waits = new bool[4];
                for (var k = 0; k < 60 * (how == "way" ? 50 : 22) && !stage.Fight.IsOver; k++)
                {
                    var now = stage.Fight.Moment.Kind;
                    if (how == "way" ? was == MomentKind.Between && now != was : k % 400 == 200 && k < 1200)
                        for (var i = 0; i < (how == "four" ? 4 : how == "two" ? 2 : 1); i++)
                        {
                            stage.Fill((i + (k / 400)) % 4, 100_000);
                            stage.Flick((i + (k / 400)) % 4);
                            var unit = stage.Fight.Figures.First(f => !f.IsEnemy && f.Unit.Index == (i + (k / 400)) % 4).Unit;
                            if (unit.Action.Phase != ActionPhase.None && unit.Action.Slot == ActionSlot.Arts) continue; // he is at it already
                            waits[(i + (k / 400)) % 4] = true;
                            called++;
                        }
                    was = now;
                    stage.Next();
                    Assert.That(held = stage.Fight.Clock.IsHeld ? held + (1 / 60f) : 0, Is.LessThan(2.6f), "the fight stands");
                    var asks = stage.Show.CutIn.IsOn ? (stage.Show.OnTheGlass.Unit, stage.Show.OnTheGlass.Level) : (-1, ActionSlot.Skill);
                    if (asks != who)
                    {
                        (who, first) = (asks, null);
                    }
                    var paint = stage.Show.Over[CutInShow.PaintAt];
                    if (who.Item1 < 0 || paint.Alpha <= 0) continue;
                    if (waits[who.Item1]) came++;
                    waits[who.Item1] = false;
                    seen++;
                    first ??= ((int)paint.Shade, paint.Alpha);
                    Assert.That((int)paint.Shade, Is.EqualTo(first.Value.Item1), $"{who} at {stage.Now:0.00}: another light than in her first picture");
                    Assert.That(paint.Alpha, Is.LessThanOrEqualTo(first.Value.Item2), $"{who} at {stage.Now:0.00}: there is more of her than in her first picture");
                }
            }
            TestContext.Out.WriteLine($"WHOLE {how} {place} {party} {speed}x: {came} of {called} swipes had their painting, {seen} pictures");
            Assert.That(seen, Is.GreaterThan(100));
            Assert.That(came, Is.GreaterThanOrEqualTo(called * .9f), "paintings that came");
        }

        /// <summary>Above the dark of an Arts that has not struck yet, and below that of one that has, as they are drawn now (<see cref="ImpactShow.PlainCovers"/>).</summary>
        private const float ABareDark = ImpactShow.PlainCovers * .9f;

        /// <summary>
        /// A blow fell, and in the same moment the cut-in of the next one stopped the time. When it was over the enemy came back from behind it as a shape of one flat color, for the time of the fight had stood (T-264).
        /// </summary>
        [Test]
        public void NobodyComesBackFromACutInInOneFlatColor([Values("s1_4", ArtsStage.Giant)] string place)
        {
            var (back, struck) = (0, 0);
            for (ulong seed = 1; seed < 7; seed++)
            {
                var stage = new ArtsStage(place, seed, party: new[] { "u08", "u14", "u05", "u04" }, height: 2400);
                foreach (var id in new[] { "u08", "u14", "u05", "u04" }.Where(Paintings.Heroes.Contains)) stage.Show.Hang(id, Paintings.Of(id));
                var (hits, had, wasDark, next, since) = (false, false, false, 1, 99);
                stage.Fight.Ticked += () =>
                {
                    for (var i = 0; i < stage.Fight.Events.Count; i++) hits |= stage.Fight.Events[i] is { Type: BattleEventType.Hit, Source: < 4 };
                };
                stage.Fill(0, 100_000);
                stage.Flick(0);
                for (var k = 0; k < 60 * 20; k++)
                {
                    hits = false;
                    stage.Next();
                    var foes = Enumerable.Range(4, stage.Fight.Figures.Count - 4).ToArray();
                    var isDark = foes.Any(i => stage.Show.LookOf(i).Dark > .2f);
                    var has = CutInShow.HasPanel(stage.Show.Over);
                    // Just when he has the color of a blow the next one is called.
                    if (isDark && !has && next < 4 && k > 100)
                    {
                        stage.Fill(next, 100_000);
                        stage.Flick(next++);
                        struck++;
                    }
                    since = has || hits ? 99 : had && wasDark ? 0 : since + 1;
                    if (since == 0) back++;
                    // They are drawn before the panel of the same picture goes, so it is the next one that shows it.
                    if (since < 4) Assert.That(isDark, Is.False, $"seed {seed} at {stage.Now:0.00}, {since} pictures after the cut-in");
                    if (has && !had) wasDark = isDark;
                    had = has;
                }
            }
            TestContext.Out.WriteLine($"FLAT {place}: {struck} called on a blow, {back} came back");
            Assert.That(back, Is.GreaterThan(3));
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
                var (black, was, isFresh) = (0f, MomentKind.None, false);
                stage.Fight.Ticked += () =>
                {
                    for (var i = 0; i < stage.Fight.Events.Count; i++) isFresh &= stage.Fight.Events[i] is not { Type: BattleEventType.Hit, Source: < 4 };
                };
                for (var k = 0; k < 60 * 90 && !stage.Fight.IsOver; k++)
                {
                    stage.Next();
                    var now = stage.Fight.Moment.Kind;
                    var goesOn = was == MomentKind.Between && now != was ? stage.Fight.Figures.Take(4).FirstOrDefault(f => f.Unit.Action.Phase != ActionPhase.None && ImpactRows.IsArts(f.Unit.Action.Slot)) : null;
                    was = now;
                    isFresh &= now == MomentKind.None;
                    if (goesOn != null)
                    {
                        (carried, isFresh) = (carried + 1, true);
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
                    // He has struck in the battle before, and here nobody has: so it is no darker than for any Arts that is still to strike.
                    if (isFresh) Assert.That(dark.Alpha, Is.LessThanOrEqualTo(ABareDark * .7f), $"seed {seed} at {stage.Now:0.0}: the dark of a blow, and no blow");
                    black = dark.Alpha > ABareDark && dark.Shade == 0 ? black + ArtsStage.Picture : 0;
                    Assert.That(black, Is.LessThanOrEqualTo(.1f), $"seed {seed} at {stage.Now:0.0}: dark, and no color in it");
                }
            }
            TestContext.Out.WriteLine($"{carried} times an Arts went on over the way");
            Assert.That(carried, Is.GreaterThan(0), "an Arts that went on over the way");
        }
    }
}
#endif
