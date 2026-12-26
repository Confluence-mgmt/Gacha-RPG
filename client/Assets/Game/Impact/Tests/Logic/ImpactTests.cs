using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.BattleView;
using Game.Config;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>Spec 14.4 and 15.5, design add-on 7.2 and 7.3. The fights are real ones on the shipped config.</summary>
    public sealed class ImpactTests
    {
        private static ImpactRules Rules => Fights.Config.Impact!;
        private static CutInRules Lengths => Fights.Config.Combat.CutIn;

        private static IEnumerable<StrikeKind> Kinds => (StrikeKind[])Enum.GetValues(typeof(StrikeKind));

        // ---- Hits

        [TestCaseSource(nameof(Kinds))]
        public void EveryStrike(StrikeKind kind)
        {
            var stage = Stage.Quiet();
            var row = Rules.Strikes.Of(kind);
            Figure us = stage.Fight.Figures[0], them = stage.Enemy;
            stage.Show.Strike(kind, us.Unit.Index, them.Unit.Index, Element.Fire);

            float late = 0, frozen = 0, shaken = 0, farthest = 0, zoom = 1, local = 0, screen = 0, edge = 0, floor = 0, dark = 0, pushed = 0, sparks = 0, shards = 0;
            for (var t = 0f; t < 1.5f; t += Stage.Picture)
            {
                stage.Next();
                var show = stage.Show;
                sparks = Math.Max(sparks, stage.Count(ImpactPicture.Spark));
                shards = Math.Max(shards, stage.Shards);
                if (them.Late > late) frozen += Stage.Picture;
                late = them.Late;
                var away = Math.Abs(show.ShakeX) + Math.Abs(show.ShakeY);
                if (away > 0) shaken = t + Stage.Picture;
                farthest = Math.Max(farthest, (float)Math.Sqrt(show.ShakeX * show.ShakeX + show.ShakeY * show.ShakeY));
                zoom = Math.Max(zoom, show.Zoom);
                pushed = Math.Min(pushed, them.AsideX);
                if (stage.Count(ImpactPicture.Burst) > 0) local = t + Stage.Picture;
                if (stage.Count(ImpactPicture.Glow) > 0) floor = t + Stage.Picture;
                if (stage.ScreenLight > 0) screen = t + Stage.Picture;
                if (stage.Count(ImpactPicture.Edge) > 0) edge = t + Stage.Picture;
                if (stage.Dark > .9f) dark = t + Stage.Picture;
            }
            void Lasts(int ms, float seconds, string what) => Assert.AreEqual(ms / 1000f, seconds, 2.1f * Stage.Picture, what);
            Assert.That(sparks, Is.InRange(row.SparksMin, row.SparksMax));
            Lasts(row.FreezeMs, frozen, "pause");
            Lasts(row.ShakeSize > 0 ? row.ShakeMs : 0, shaken, "shake");
            Lasts(row.FlashSize > 0 ? row.FlashMs : 0, local, "light on the target");
            Lasts(row.ScreenBp > 0 ? row.FlashMs : 0, screen, "light over the field");
            Lasts(row.EdgeBp > 0 ? row.FlashMs : 0, edge, "light on the edge");
            Lasts(row.FloorMs, floor, "light on the floor");
            Lasts(row.DarkMs, dark, "dark");
            Assert.That(farthest, Is.EqualTo(row.ShakeSize).Within(row.ShakeSize * .3f), "never wider, and not much less");
            Assert.AreEqual(1 + (row.ZoomBp / 10_000f), zoom, .002f);
            Assert.AreEqual(-row.PushSize, pushed, 2, "to the left, away from us");
            Assert.AreEqual(kind == StrikeKind.Break, shards > 0, "the bar shatters");
            Assert.AreEqual(0, them.Late, 1e-3, "it has caught up");

            var sounds = stage.Heard.Where(h => h.Sound != Sound.None).ToArray();
            Assert.AreEqual(1, sounds.Length, "one sound");
            Assert.That(sounds[0].Pitch, Is.InRange(.92f, 1.08f));
            Lasts(row.QuietMs, (float)sounds[0].At, "silence before it");
        }

        [Test]
        public void EveryStrikeIsTheRightOne()
        {
            var seen = new HashSet<StrikeKind>();
            for (ulong seed = 1; seed <= 6; seed++)
            {
                var stage = Stage.Of(Fights.Start(seed, seed == 6 ? Fights.WithAWeakBoss : null));
                var struck = new List<(StrikeKind Kind, int Source, int Target)>();
                stage.Show.Struck += (kind, source, target) => struck.Add((kind, source, target));
                stage.Fight.Ticked += () =>
                {
                    var events = stage.Fight.Events;
                    var wanted = new List<(StrikeKind, int, int)>();
                    var fallen = -1;
                    for (var i = 0; i < events.Count; i++)
                    {
                        var what = events[i];
                        if (what.Type == BattleEventType.UnitDied) fallen = what.Target;
                        if (what.Type == BattleEventType.Broken) wanted.Add((StrikeKind.Break, what.Source, what.Target));
                        if (what.Type == BattleEventType.BattleEnded && (BattleOutcome)what.Kind == BattleOutcome.Victory) wanted.Add((StrikeKind.Last, -1, fallen));
                        if (what.Type != BattleEventType.Hit || (what.Flags & (HitFlags.Missed | HitFlags.Immune)) != 0) continue;
                        var action = stage.Fight.Figures[what.Source].Unit.Config.Actions.Single(a => a.Id == what.ActionId);
                        var isLast = what.HitIndex == action.Hits.Length - 1;
                        wanted.Add((action.Slot is ActionSlot.Arts or ActionSlot.TrueArts or ActionSlot.SuperArts or ActionSlot.BossAttack && isLast ? StrikeKind.Arts
                            : (what.Flags & HitFlags.Critical) != 0 ? StrikeKind.Critical
                            : action.Slot == ActionSlot.Basic ? StrikeKind.Basic : StrikeKind.Skill, what.Source, what.Target));
                    }
                    CollectionAssert.AreEquivalent(wanted, struck);
                    foreach (var one in struck) seen.Add(one.Kind);
                    struck.Clear();
                };
                stage.Until(() => stage.Fight.IsOver);
            }
            CollectionAssert.AreEquivalent(Kinds, seen, "each kind was there");
        }

        [Test]
        public void FreezesOnlyTheTwo()
        {
            var stage = Stage.Quiet();
            Figure us = stage.Fight.Figures[0], them = stage.Enemy;
            var before = stage.Fight.Clock.Time;
            stage.Show.Strike(StrikeKind.Break, us.Unit.Index, them.Unit.Index, Element.Fire);
            for (var i = 0; i < 6; i++) stage.Next();
            Assert.AreEqual(3, stage.Fight.Clock.Time - before, .01, "the fight goes on");
            foreach (var figure in stage.Fight.Figures) Assert.AreEqual(figure == us || figure == them ? 3 : 0, figure.Late, .01, figure.Id);
            Assert.IsFalse(stage.Fight.Clock.IsHeld);

            // Together, through whole fights: nothing ever holds the clock, not even a cut-in, and nobody is later than the limit.
            var together = Stage.Of(Fights.Start(3, Fights.OfTwoPlayers));
            var most = 0f;
            var cutIns = 0;
            together.Until(() => together.Fight.IsOver, () =>
            {
                Assert.IsFalse(together.Fight.Clock.IsHeld);
                if (together.Show.CutIn.IsOn) cutIns++;
                if (!together.Fight.IsOver) most = Math.Max(most, together.Fight.Figures.Max(f => f.Late));
            });
            Assert.Greater(cutIns, 0);
            Assert.That(most, Is.InRange(1, (Rules.LatestMs * 30 / 1000f) + .01f));
        }

        // ---- Cut-ins

        [TestCase(ActionSlot.Arts, 800, 200)]
        [TestCase(ActionSlot.TrueArts, 1200, 300)]
        [TestCase(ActionSlot.SuperArts, 2000, 400)]
        public void CutInSteps(ActionSlot level, int length, int still)
        {
            var steps = Rules.CutIns.Of(level);
            Assert.AreEqual((80, 160, 120), (Rules.CutIns.Arts.StrikeMs, Rules.CutIns.Arts.EntryMs, Rules.CutIns.Arts.ExitMs));
            var stage = Stage.Of(Fights.Start(1));
            stage.UntilCutIn(level);
            var tick = stage.Fight.State.Tick;
            var name = stage.Fight.Figures[stage.Show.CutIn.Unit].Id;
            Assert.IsTrue(stage.Fight.Clock.IsHeld);
            Assert.AreEqual(1, stage.Heard.Count(h => h.Sound == Sound.Bell), "one bell note");
            Assert.AreEqual(0, stage.Count(ImpactPicture.FigureBody), "the strike comes first");

            float seen = 0, back = 0, body = 0, front = 0, largest = 0, wasLarge = 0;
            for (var ms = 2 * Stage.Picture * 1000; stage.Fight.State.Tick == tick; ms += Stage.Picture * 1000)
            {
                Assert.Less(ms, length + still + 100, "it goes on by itself");
                stage.Next();
                var show = stage.Show;
                // Nothing reaches the controls: they are below the field, and drawn later.
                Assert.LessOrEqual(show.CutInBottom, stage.Layout.FieldHeight);
                if (ms > length + 20) Assert.IsFalse(show.Over.Any(p => p.Alpha > 0), "a still beat, with nothing over the field");
                if (!stage.Fight.Clock.IsHeld || stage.Count(ImpactPicture.FigureBody) == 0) continue;
                if (seen == 0)
                {
                    seen = ms;
                    (back, body, front) = (stage.One(ImpactPicture.FigureBack).X, stage.One(ImpactPicture.FigureBody).X, stage.One(ImpactPicture.FigureFront).X);
                    Assert.That(ms, Is.InRange(steps.StrikeMs, steps.StrikeMs + 40));
                }
                if (Math.Abs(ms - steps.StrikeMs - steps.EntryMs - 20) < 9 && level != ActionSlot.SuperArts)
                {
                    // Three layers from the side of the party, which stands on the right, each at its own speed.
                    float a = back - stage.One(ImpactPicture.FigureBack).X, b = body - stage.One(ImpactPicture.FigureBody).X, c = front - stage.One(ImpactPicture.FigureFront).X;
                    Assert.That(a > 0 && b > a && c > b, $"{a} {b} {c}");
                }
                largest = Math.Max(largest, show.Name.Scale);
                if (show.Name.Scale > 1.01f) wasLarge = ms;
                Assert.IsTrue(ms > length || show.Name.Alpha > 0);
            }
            Assert.Greater(largest, 1.05f, "the name comes large");
            Assert.That(wasLarge, Is.LessThanOrEqualTo(steps.NameMs + 20));
            Assert.AreEqual((length + still) / 1000f, stage.Held, .05f, name);

            // It moves while it stands.
            stage.UntilCutIn(level);
            stage.Rest((steps.StrikeMs + steps.EntryMs + 150) / 1000f);
            var before = stage.One(ImpactPicture.FigureBody).Width;
            stage.Rest(.15f);
            Assert.Greater(stage.One(ImpactPicture.FigureBody).Width, before);
        }

        [Test]
        public void CutInQueue()
        {
            // Another one waits, because a finger has called it.
            var stage = Stage.Of(Fights.Start(1));
            stage.UntilCutIn();
            var first = stage.Show.CutIn.Unit;
            var setup = stage.Fight.Figures[(first + 1) % 4].Unit.Setup;
            stage.Rest(.2f);
            stage.Fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, InputAction.Arts));
            stage.Until(() => !stage.Fight.Clock.IsHeld || stage.Show.CutIn.Unit != first);
            Assert.AreEqual(.45f, stage.Held, .04f);
            Assert.IsTrue(stage.Show.Over.Any(p => p.Alpha > 0), "its picture stays until the next one is there");
            stage.Rest(.3f);
            Assert.IsTrue(stage.Show.CutIn.IsOn || stage.Show.Over.All(p => p.Alpha <= 0), "and no longer");

            // Two in the same moment: one after the other, without a hole.
            var two = Stage.Of(Fights.Start(1));
            two.Rest(.5f);
            two.Show.Call(0, ActionSlot.Arts);
            two.Show.Call(1, ActionSlot.TrueArts);
            two.Until(() => two.Show.CutIn.Unit == 1, () => Assert.IsTrue(two.Fight.Clock.IsHeld && two.Show.Over.Any(p => p.Alpha > 0)));
            Assert.AreEqual(.45f, two.Held, .04f);
            two.Until(() => !two.Fight.Clock.IsHeld);
            Assert.AreEqual(.45f + 1.2f + .3f, two.Held, .07f);

            // The eleventh time it is half as long, and the player can have it otherwise.
            float Length(SeenCutIns seen)
            {
                var one = Stage.Of(Fights.Start(1), seen);
                one.Rest(.5f);
                one.Show.Call(0, ActionSlot.Arts);
                if (!one.Show.CutIn.IsOn && !one.Fight.Clock.IsHeld) return 0;
                one.Until(() => !one.Fight.Clock.IsHeld);
                return one.Held;
            }
            var often = new SeenCutIns(null, _ => { });
            for (var i = 0; i < 10; i++) Assert.AreEqual(1f, Length(often), .04f, "time " + (i + 1));
            Assert.AreEqual(.5f, Length(often), .04f);
            often.HalfAfterTen = false;
            Assert.AreEqual(1f, Length(often), .04f);
            often.Mode = CutInMode.Short;
            Assert.AreEqual(.5f, Length(often), .04f);
            often.Mode = CutInMode.Off;
            Assert.AreEqual(0, Length(often));

            // The pause button stops it too.
            var paused = Stage.Of(Fights.Start(1));
            paused.Rest(.5f);
            paused.Show.Call(0, ActionSlot.Arts);
            paused.Rest(.3f);
            var at = paused.Show.CutIn.Time;
            paused.Fight.Clock.Set(Hold.Player, true);
            paused.Rest(3);
            Assert.AreEqual(at, paused.Show.CutIn.Time);
        }

        [Test]
        public void SeenCutInsAreKept()
        {
            var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "cut-ins.json");
            var said = new List<string>();
            var seen = new SeenCutIns(file, said.Add) { Mode = CutInMode.Short, HalfAfterTen = false };
            seen.Count("u01", ActionSlot.Arts);
            Assert.AreEqual(2, seen.Count("u01", ActionSlot.Arts));
            seen.Save();
            var again = new SeenCutIns(file, said.Add);
            Assert.AreEqual((CutInMode.Short, false), (again.Mode, again.HalfAfterTen));
            Assert.AreEqual(3, again.Count("u01", ActionSlot.Arts));
            Assert.AreEqual(1, again.Count("u01", ActionSlot.TrueArts));
            Assert.IsEmpty(said);
            File.WriteAllText(file, "{ \"mode\": 7, \"times\": [");
            Assert.AreEqual(CutInMode.Full, new SeenCutIns(file, said.Add).Mode);
            Assert.AreEqual(1, said.Count);
        }

        [Test]
        public void TogetherOnlyTheOwnOneIsWhole()
        {
            var stage = Stage.Of(Fights.Start(3, Fights.OfTwoPlayers, skip: false));
            stage.Show.Call(3, ActionSlot.SuperArts); // somebody else's
            stage.Rest(.6f);
            Assert.AreEqual(0, stage.Count(ImpactPicture.FigureBody));
            Assert.Greater(stage.Show.Name.Alpha, .9f, "but its name");
            stage = Stage.Of(Fights.Start(3, Fights.OfTwoPlayers, skip: false));
            stage.Show.Call(0, ActionSlot.Arts);
            stage.Rest(.4f);
            Assert.AreEqual(1, stage.Count(ImpactPicture.FigureBody));
            Assert.IsFalse(stage.Fight.Clock.IsHeld);
        }

        // ---- What eyes and ears can bear

        [Test]
        public void FlashAndLayerLimit()
        {
            for (ulong seed = 1; seed <= 4; seed++)
                foreach (var isWild in new[] { false, true })
                {
                    var stage = Stage.Of(Fights.Start(seed, seed % 2 == 0 ? Fights.OfTwoPlayers : null));
                    stage.Fight.Clock.NextSpeed();
                    var random = new Random((int)seed);
                    var began = new List<double>();
                    var (was, now, pictures) = (0f, 0d, 0);
                    stage.Until(() => stage.Fight.IsOver && pictures++ > 90, () =>
                    {
                        now += Stage.Picture;
                        // As wild as it never is: something of every kind, all the time.
                        if (isWild && random.Next(6) == 0) stage.Show.Strike((StrikeKind)random.Next(6), random.Next(4), stage.Enemy.Unit.Index, Element.Light);
                        if (isWild && random.Next(90) == 0) stage.Show.Call(random.Next(4), ActionSlot.Arts + random.Next(3));
                        Assert.LessOrEqual(stage.Layers, 2, $"seed {seed} at {now}");
                        // A flash is light that comes at once. It counts anew when it gets brighter.
                        var light = stage.Light;
                        if (light > was + .05f) began.Add(now);
                        was = light;
                        began.RemoveAll(t => t <= now - 1);
                        Assert.LessOrEqual(began.Count, 3, $"seed {seed} at {now}");
                    });
                }
        }

        /// <summary>With the words of the overlay, at both speeds, with and without less light, on a dark and on a bright ground.</summary>
        [Test, Combinatorial]
        public void OneLimitForTheWholeScreen([Values("alone", "alone at 2x", "together")] string how, [Values] bool isCalm, [Values] bool isBright)
        {
            var isTogether = how == "together";
            var words = 0;
            for (ulong seed = 1; seed <= 4; seed++)
            {
                var fight = Fights.Start(seed, isTogether ? Fights.OfTwoPlayers : seed == 4 ? Fights.WithAWeakBoss : null, false);
                if (how == "alone at 2x") fight.Clock.NextSpeed();
                Assert.AreEqual(how == "alone at 2x" ? 2 : 1, fight.Clock.Speed);
                var seen = new SeenCutIns(null, _ => { }) { Mode = seed == 3 ? CutInMode.Short : CutInMode.Full };
                var screen = new WholeScreen(fight, isCalm, isBright, seen);
                for (var after = 0f; after < 6; after += fight.IsOver ? Stage.Picture : 0) screen.Next();
                var what = $"seed {seed}, {screen.Show.Seen.Mode}: {screen.MostBegan} [{screen.WhichBegan}], {screen.LargestThrice / 1000:0}k at {screen.ThriceAt:0.00}, words {screen.WordsShone}, hits {screen.HitsShone}";
                TestContext.Out.WriteLine(what);
                Assert.LessOrEqual(screen.MostBegan, 3, "lights in one second, " + what);
                Assert.Less(screen.LargestThrice, WholeScreen.LargeArea, "a large place flashed three times in one second, " + what);
                words += screen.WordsShone;
            }
            Assert.Greater(words, 0, "the words may still shine when there is room");
        }

        [Test]
        public void ComfortSettings()
        {
            foreach (var kind in Kinds)
            {
                var stage = Stage.Quiet();
                (stage.Show.ReducedFlashes, stage.Show.ReducedShake) = (true, true);
                stage.Show.Strike(kind, 0, stage.Enemy.Unit.Index, Element.Fire);
                for (var i = 0; i < 40; i++)
                {
                    stage.Next();
                    Assert.AreEqual((0f, 0f, 1f), (stage.Show.ShakeX, stage.Show.ShakeY, stage.Show.Zoom));
                    Assert.AreEqual(0, stage.ScreenLight + stage.Count(ImpactPicture.Edge));
                    Assert.LessOrEqual(stage.Light, .3f);
                    Assert.LessOrEqual(stage.Dark, .51f, "it does not jump to black and back");
                }
            }
            foreach (var level in new[] { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts })
            {
                var stage = Stage.Of(Fights.Start(1));
                stage.Show.ReducedFlashes = true;
                stage.Rest(.5f);
                stage.Show.Call(0, level);
                stage.Until(() => !stage.Fight.Clock.IsHeld, () => Assert.LessOrEqual(stage.Light, .01f));
                Assert.Greater(stage.Held, .9f, "the cut-in itself stays");
            }
            // One without the other.
            var flashes = Stage.Quiet();
            flashes.Show.ReducedFlashes = true;
            flashes.Show.Strike(StrikeKind.Arts, 0, flashes.Enemy.Unit.Index, Element.Fire);
            flashes.Next();
            Assert.AreNotEqual(0, flashes.Show.ShakeX);
        }

        // ---- Law 3

        [Test]
        public void NoEffectOnResult()
        {
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var bare = Fights.Start(seed);
                Fights.PlayUntil(bare, () => bare.IsOver);
                foreach (var how in new Action<ImpactShow>[] { _ => { }, s => (s.ReducedFlashes, s.ReducedShake) = (true, true), s => s.Seen.Mode = CutInMode.Off, s => s.Seen.Mode = CutInMode.Short })
                {
                    var stage = Stage.Of(Fights.Start(seed));
                    how(stage.Show);
                    stage.Until(() => stage.Fight.IsOver);
                    Assert.AreEqual((bare.Hash, bare.State.Tick), (stage.Fight.Hash, stage.Fight.State.Tick));
                }
            }

            // With taps in the middle of cut-ins: the taps and the seed alone give the same fight.
            var played = Stage.Of(Fights.Start(9));
            var i = 0;
            played.Until(() => played.Fight.IsOver, () =>
            {
                if (i++ % 40 == 0) played.Fight.Press(new BattleInput(0, 0, i / 40 % 4, i % 3 == 0 ? InputAction.Arts : InputAction.Skill));
            });
            var alone = Battle.Create(played.Fight.Rules, played.Fight.Setup, played.Fight.Seed);
            while (alone.State.Tick < played.Fight.State.Tick) alone.Step(played.Fight.Inputs.Where(t => t.Tick == alone.State.Tick + 1).ToArray());
            Assert.AreEqual(alone.StateHash(), played.Fight.Hash);
        }

        [Test]
        public void WhereNobodyLooksNothingWaits()
        {
            // A test or a jump ahead lets a fight pass without a picture. Then a cut-in would only hold it up.
            var stage = Stage.Of(Fights.Start(1));
            for (var i = 0; i < 1200 * 60 && !stage.Fight.IsOver; i++) stage.Fight.Pass(Stage.Picture);
            Assert.IsTrue(stage.Fight.IsOver);
            stage.Next();
            Assert.AreEqual(0, stage.Show.Field.Count(p => p.Alpha > 0) + stage.Show.Over.Count(p => p.Alpha > 0));
        }

        [Test]
        public void StoppingLetsEverythingGo()
        {
            var stage = Stage.Of(Fights.Start(1));
            stage.UntilCutIn();
            stage.Fight.Clock.Set(Hold.Player, true);
            stage.Show.Stop();
            Assert.AreEqual(Hold.Player, stage.Fight.Clock.Holds, "only what is its own");
            stage.Fight.Clock.Set(Hold.Player, false);
            stage.Fight.Pass(.1f);
            Assert.IsTrue(stage.Fight.Figures.All(f => f.Late == 0 && f.AsideX == 0));
        }

        [Test]
        public void DrawingMakesNoGarbage()
        {
            var stage = Stage.Of(Fights.Start(1));
            stage.UntilCutIn();
            stage.Rest(3);
            long made = 0, pictures = 0;
            for (; pictures < 1500 && !stage.Fight.IsOver; pictures++)
            {
                stage.Fight.Pass(Stage.Picture);
                var before = GC.GetAllocatedBytesForCurrentThread();
                stage.Show.Draw(Stage.Picture);
                while (stage.Show.TakeSound(out _)) { }
                made += GC.GetAllocatedBytesForCurrentThread() - before;
            }
            Assert.Greater(pictures, 300);
            Assert.Less(made / pictures, 8, "bytes for each picture");
        }

        // ---- Sounds and pictures that our own code makes

        [Test]
        public void SoundsAreShortQuietAndEnd()
        {
            var made = new HashSet<double>();
            foreach (var sound in (Sound[])Enum.GetValues(typeof(Sound)))
            {
                if (sound == Sound.None) continue;
                var wave = Sounds.Make(sound);
                var seconds = wave.Length / (float)Sounds.Rate;
                Assert.That(seconds, Is.InRange(.05f, 2.5f), sound.ToString());
                Assert.That(wave.Max(Math.Abs), Is.InRange(.2f, .51f), sound.ToString());
                Assert.AreEqual(0, wave[wave.Length - 1], .001f, "no click at the end");
                Assert.Less(Math.Abs(wave[0]), .06f, "nor at the start");
                Assert.IsTrue(made.Add(wave.Sum(v => (double)Math.Abs(v))), "each is another one");
                CollectionAssert.AreEqual(wave, Sounds.Make(sound), "always the same");
            }
        }

        [Test]
        public void PicturesHaveAShapeAndAnEmptyRim()
        {
            foreach (var picture in (ImpactPicture[])Enum.GetValues(typeof(ImpactPicture)))
            {
                var (width, height) = Painter.SizeOf(picture);
                var bytes = Painter.Paint(picture);
                Assert.AreEqual(width * height * 4, bytes.Length, picture.ToString());
                Assert.Greater(bytes.Where((_, i) => i % 4 == 3).Max(), 200, picture.ToString());
                if (picture is ImpactPicture.Square or ImpactPicture.Panel or ImpactPicture.Edge) continue;
                for (var x = 0; x < width; x++) Assert.AreEqual((0, 0), ((int)bytes[(x * 4) + 3], (int)bytes[((height - 1) * width + x) * 4 + 3]), picture + " is cut off");
            }
        }
    }
}
