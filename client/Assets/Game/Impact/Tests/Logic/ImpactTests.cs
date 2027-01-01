using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.App;
using Game.BattleView;
using Game.Config;
using Game.Effects;
using Game.Sim;
using NUnit.Framework;
using ActionSlot = Game.Sim.ActionSlot;
using Desk = Game.BattleOverlay.Tests.Desk;
using Element = Game.Sim.Element;

namespace Game.Impact.Tests
{
    /// <summary>Spec 14.4 and 15.5, design add-on 7.2 and 7.3. The fights are real ones on the shipped config.</summary>
    [Parallelizable(Fights.AtOnce)]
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

            var sounds = stage.Heard.Where(h => h.Sound != Sound.None).ToArray();
            Assert.AreEqual(1, sounds.Length, "one sound");
            Assert.That(sounds[0].Pitch, Is.InRange(.92f, 1.08f));
            Lasts(row.QuietMs, (float)sounds[0].At, "silence before it");
            // A quarter faster and not twice as fast since T-258, so it takes longer. Then the fight goes on, and with it the next pause.
            for (var t = 0f; t < 6 && them.Late > 0; t += Stage.Picture) stage.Next();
            Assert.AreEqual(0, them.Late, 1e-3, "it has caught up");
        }

        [Test]
        public void EveryStrikeIsTheRightOne()
        {
            var seen = new HashSet<StrikeKind>();
            var bigAttacks = 0;
            for (ulong seed = 1; seed <= 7; seed++)
            {
                var stage = Stage.Of(Fights.Start(seed, seed == 6 ? Fights.WithAWeakBoss : seed == 7 ? Fights.WithAnAngryBoss : null));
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
                        var isHeaviest = what.HitIndex == Array.FindLastIndex(action.Hits, h => h.RateBp == action.Hits.Max(o => o.RateBp));
                        if (isHeaviest && action.Slot == ActionSlot.BossAttack) bigAttacks++;
                        wanted.Add((action.Slot is ActionSlot.Arts or ActionSlot.TrueArts or ActionSlot.SuperArts or ActionSlot.BossAttack && isHeaviest ? StrikeKind.Arts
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
            Assert.Greater(bigAttacks, 0, "the big attack of a boss counts as one of the strongest");
        }

        /// <summary>The last gate and the limits count with these. If a color of the look changes, its number in ImpactRows.LightOf changes with it.</summary>
        [Test]
        public void TheLightOfEachColorIsThatOfTheLook()
        {
            var table = new[] { "sign", "lost", "gold", "skill", "element_light", "element_earth", "element_water", "element_fire", "element_dark", "night" };
            string Row(string tint, float light) => tint + " " + light.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
            float Of(string tint)
            {
                var color = Desk.Look.Color(tint);
                return (.2126f * ImpactRows.Linear(color.R)) + (.7152f * ImpactRows.Linear(color.G)) + (.0722f * ImpactRows.Linear(color.B));
            }
            var isRight = string.Join(", ", table.Select(t => Row(t, Of(t))));
            TestContext.Out.WriteLine(isRight);
            Assert.AreEqual(isRight, string.Join(", ", table.Select(t => Row(t, ImpactRows.LightOf(t)))));
            // Any other one would count as night.
            var asked = Enumerable.Range(0, 6).Select(i => ImpactRows.TintOf((Element)i)).ToArray();
            Assert.IsEmpty(asked.Except(table));
        }

        /// <summary>On each glass, and also when the glass gets its size only after the hit, as in the pictures that Unity makes of it.</summary>
        [Test]
        public void AHitStandsOnItsTarget([Values(0, 1, 2)] int glass, [Values] bool isResized, [Values] bool isOnEnemy)
        {
            var fight = Fights.Start(1);
            var layout = new Desk(fight, glass).Field;
            var rules = fight.Rules.Movement;
            var effects = Attacks.Of(fight);
            var show = new ImpactShow(fight, Rules, Lengths, new SeenCutIns(null, _ => { }), effects: effects);
            show.Fit(isResized ? new FieldLayout(2637, 1841, 0, rules.FieldWidthMilli, rules.FieldDepthMilli) : layout);
            var target = fight.Figures.First(f => f.Unit.Present && f.IsEnemy == isOnEnemy);
            var from = fight.Figures.First(f => f.Unit.Present && f.IsEnemy != isOnEnemy).Unit.Index;
            show.Strike(StrikeKind.Arts, from, target.Unit.Index, Element.Fire);
            effects.Hit(from, target.Unit.Index, ActionSlot.Arts, 0, true, true, false, fight.Clock.Time);
            show.Fit(layout);
            show.Draw(Stage.Picture);
            var place = fight.Place(layout, target);
            bool IsOn(float x, float y) => Math.Abs(x - place.X) < 2 && y < place.FeetY && y > place.HeadY;
            Assert.IsTrue(show.Field.Any(p => p.Picture == ImpactPicture.Burst && p.Alpha > 0 && IsOn(p.X, p.Y)), "the star");
            Assert.IsFalse(show.Field.Any(p => p.Picture == ImpactPicture.Burst && p.Alpha > 0 && !IsOn(p.X, p.Y)), "a star elsewhere");
            Assert.IsTrue(show.Field.Any(p => p.Picture == ImpactPicture.Glow && p.Alpha > 0 && Math.Abs(p.X - place.X) < 2 && Math.Abs(p.Y - place.FeetY) < 2), "the light on the floor");
            Assert.IsTrue(IsOn(show.FocusX, show.FocusY), "the camera looks at him");
            var sparks = show.Field.Where(p => p.Picture == ImpactPicture.Spark && p.Alpha > 0).ToArray();
            Assert.IsNotEmpty(sparks);
            Assert.IsTrue(sparks.All(p => Math.Abs(p.X - place.X) < place.Width * 1.5f && p.Y < place.FeetY + place.Width && p.Y > place.HeadY - place.Width), "the sparks");
            var sheet = effects.Over;
            Assert.IsTrue(Enumerable.Range(0, sheet.Count).Any(i => sheet.Quads[i].Layer == EffectLayer.Impact && IsOn(sheet.Quads[i].X, sheet.Quads[i].Y)), "the effect of the element");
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

            // Each step says its name louder than the last (docs/REFERENCE_TOUR.md: "the name grows").
            var rest = level == ActionSlot.Arts ? 1.12f : level == ActionSlot.TrueArts ? 1.28f : 1.45f;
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
                if (show.Name.Scale > rest * 1.01f) wasLarge = ms;
                if (ms > steps.NameMs + 20 && show.Name.Alpha > 0) Assert.AreEqual(rest, show.Name.Scale, .001f, "and then it lies still");
                Assert.IsTrue(ms > length || show.Name.Alpha > 0);
            }
            Assert.Greater(largest, rest * 1.05f, "the name comes large");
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
            Assert.AreEqual(.45f + 1.2f + .4f, two.Held, .07f); // after a chain the field stands for .4 s, and not for the .3 s of a single one of this level: a breath with all of them poised (T-258)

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

            // The pause button and an open text stop it too.
            foreach (var why in new[] { Hold.Player, Hold.Reading })
            {
                var paused = Stage.Of(Fights.Start(1));
                paused.Rest(.5f);
                paused.Show.Call(0, ActionSlot.Arts);
                paused.Rest(.3f);
                var at = paused.Show.CutIn.Time;
                paused.Fight.Clock.Set(why, true);
                paused.Rest(3);
                Assert.AreEqual(at, paused.Show.CutIn.Time, why.ToString());
            }
        }

        /// <summary>Nobody else has an Arts to show: only the finger can shorten it.</summary>
        [Test]
        public void AFingerShortensALoneCutIn()
        {
            var lone = Stage.Quiet();
            lone.Show.Call(0, ActionSlot.Arts);
            lone.Until(() => !lone.Fight.Clock.IsHeld);
            Assert.AreEqual(1f, lone.Held, .04f, "without a finger it is whole");

            foreach (var action in new[] { InputAction.Arts, InputAction.TrueArts, InputAction.SuperArts, InputAction.Skill })
            {
                var tapped = Stage.Quiet();
                tapped.Show.Call(0, ActionSlot.Arts);
                tapped.Rest(.2f);
                var setup = tapped.Fight.Figures[1].Unit.Setup;
                tapped.Fight.Press(new BattleInput(0, setup.PlayerSlot, setup.UnitSlot, action));
                tapped.Until(() => !tapped.Fight.Clock.IsHeld);
                Assert.AreEqual(action == InputAction.Skill ? 1f : .45f, tapped.Held, .04f, action.ToString());
                if (action == InputAction.Skill) continue;
                // Its picture waits for the next one, for the tenth of a second that a tick may take, and no longer.
                var stays = 0f;
                for (; tapped.Show.Over.Any(p => p.Alpha > 0); stays += Stage.Picture) tapped.Next();
                Assert.AreEqual(.1f, stays, 1.5f * Stage.Picture);
            }
        }

        [Test]
        public void EveryoneWhoWaitsGetsHisTurn()
        {
            var stage = Stage.Quiet();
            for (var unit = 0; unit < 4; unit++) stage.Show.Call(unit, ActionSlot.Arts);
            var came = new List<int>();
            stage.Until(() => !stage.Fight.Clock.IsHeld, () =>
            {
                if (stage.Show.CutIn.IsOn && (came.Count == 0 || came[came.Count - 1] != stage.Show.CutIn.Unit)) came.Add(stage.Show.CutIn.Unit);
            });
            CollectionAssert.AreEqual(new[] { 0, 1, 2, 3 }, came);
        }

        /// <summary>Also what a fight has counted and not saved yet: its end must not bring it back. How the player wants them stays.</summary>
        [Test, Parallelizable(ParallelScope.None)] // AccountPlaces is one for all
        public void TheCountsGoWithTheAccount()
        {
            var folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
            var file = Path.Combine(folder, "cut-ins.json");
            Action<string> fails = text => Assert.Fail(text);
            var seen = new SeenCutIns(file, fails) { Mode = CutInMode.Short, HalfAfterTen = false };
            seen.Count("u01", ActionSlot.Arts);
            seen.Save();
            Assert.AreEqual(new[] { "times.json" }, Directory.GetFiles(Path.Combine(folder, "cut-ins")).Select(Path.GetFileName).ToArray(), "the folder that Boot takes away");
            StringAssert.DoesNotContain("u01", File.ReadAllText(file));
            seen.Count("u01", ActionSlot.Arts);

            Directory.Delete(Path.Combine(folder, "cut-ins"), true);
            AccountPlaces.ForgetMemories();
            seen.Save();
            Assert.IsFalse(Directory.Exists(Path.Combine(folder, "cut-ins")));
            Assert.AreEqual((CutInMode.Short, false, 1), (seen.Mode, seen.HalfAfterTen, seen.Count("u01", ActionSlot.Arts)));
            Assert.AreEqual((CutInMode.Short, false), (new SeenCutIns(file, fails).Mode, new SeenCutIns(file, fails).HalfAfterTen));
        }

        /// <summary>An app from before kept the counts beside the setting. They go at the next start, and the setting stays.</summary>
        [Test, Parallelizable(ParallelScope.None)] // AccountPlaces is one for all
        public void OldCountsLeaveTheFileOfTheSetting()
        {
            var file = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName(), "cut-ins.json");
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "{ \"mode\": \"Short\", \"halfAfterTen\": false, \"times\": { \"u01/Arts\": 7 } }");
            var seen = new SeenCutIns(file, text => Assert.Fail(text));
            StringAssert.DoesNotContain("u01", File.ReadAllText(file));
            var again = new SeenCutIns(file, text => Assert.Fail(text));
            Assert.AreEqual((CutInMode.Short, false, CutInMode.Short, false), (seen.Mode, seen.HalfAfterTen, again.Mode, again.HalfAfterTen));
        }

        [Test, Parallelizable(ParallelScope.None)] // a real file says so to AccountPlaces, and there is one of that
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

        /// <summary>On the phone of the third player it is his one that is whole, and of the others, the first one too, only the names.</summary>
        [Test]
        public void EachPhoneShowsItsOwnOneWhole([Values(0, 1, 2, 3)] int caster)
        {
            var stage = Stage.Of(Fights.Start(3, Fights.OfFourPlayers, skip: false), null, 2);
            stage.Show.Call(caster, ActionSlot.SuperArts);
            stage.Rest(.6f);
            Assert.AreEqual(caster == 2 ? 1 : 0, stage.Count(ImpactPicture.FigureBody));
            Assert.Greater(stage.Show.Name.Alpha, caster == 2 ? -1 : .9f);
            Assert.IsFalse(stage.Fight.Clock.IsHeld);
        }

        [Test]
        public void TogetherNobodyWaitsForTheNameOfSomebodyElse()
        {
            // Two of them came first. My own one begins with its Arts all the same, at once and whole.
            var stage = Stage.Quiet(change: Fights.OfTwoPlayers);
            stage.Show.Call(3, ActionSlot.SuperArts);
            stage.Show.Call(3, ActionSlot.TrueArts);
            stage.Rest(.2f);
            stage.Show.Call(0, ActionSlot.Arts);
            stage.Next();
            Assert.AreEqual(0, stage.Show.CutIn.Unit, "at once");
            Assert.AreEqual(1, stage.Count(ImpactPicture.FigureBody));

            // Nor does theirs cut mine short. It says its name afterwards.
            stage.Show.Call(3, ActionSlot.Arts);
            var mine = 0f;
            for (; stage.Show.CutIn.IsOn && stage.Show.CutIn.Unit == 0; mine += Stage.Picture) stage.Next();
            Assert.AreEqual(.8f, mine, .03f);
            Assert.IsTrue(stage.Show.CutIn.IsOn, "now theirs");
            Assert.AreEqual(3, stage.Show.CutIn.Unit);

            // Two of my own still take turns.
            stage = Stage.Quiet(change: Fights.OfTwoPlayers);
            stage.Show.Call(0, ActionSlot.Arts);
            stage.Show.Call(3, ActionSlot.Arts);
            stage.Show.Call(1, ActionSlot.Arts);
            var order = new List<int>();
            stage.Until(() => !stage.Show.CutIn.IsOn, () =>
            {
                if (stage.Show.CutIn.IsOn && (order.Count == 0 || order[order.Count - 1] != stage.Show.CutIn.Unit)) order.Add(stage.Show.CutIn.Unit);
            });
            CollectionAssert.AreEqual(new[] { 0, 1, 3 }, order);

            // However many names wait: mine still finds a place.
            stage = Stage.Quiet(change: Fights.OfTwoPlayers);
            stage.Show.Call(0, ActionSlot.Arts);
            for (var i = 0; i < 20; i++) stage.Show.Call(3, ActionSlot.Arts);
            stage.Show.Call(1, ActionSlot.Arts);
            stage.Until(() => stage.Show.CutIn.Unit != 0);
            Assert.AreEqual(1, stage.Show.CutIn.Unit);
        }

        // ---- What eyes and ears can bear

        [Test]
        public void ABreakComesOutOfSilence()
        {
            var stage = Stage.Quiet();
            var enemy = stage.Enemy.Unit.Index;
            stage.Rest(.1f);
            stage.Show.Strike(StrikeKind.Skill, 0, enemy, Element.Fire);
            stage.Show.Strike(StrikeKind.Break, 0, enemy, Element.Fire);
            stage.Show.Strike(StrikeKind.Basic, 0, enemy, Element.Fire);
            var quiet = 0f;
            var last = StrikeKind.Basic;
            while (true)
            {
                stage.Next();
                if (!stage.Show.IsQuiet) break;
                quiet += Stage.Picture;
                Assert.IsEmpty(stage.Heard, "nothing at all while it is quiet");
                stage.Show.Strike(last = last == StrikeKind.Basic ? StrikeKind.Skill : StrikeKind.Basic, 0, enemy, Element.Fire);
            }
            Assert.AreEqual(.12f, quiet, 1.5f * Stage.Picture);
            stage.Next();
            CollectionAssert.AreEqual(new[] { Sound.Break }, stage.Heard.Select(h => h.Sound), "the bell alone, and nothing that had waited");
            stage.Show.Strike(StrikeKind.Skill, 0, enemy, Element.Fire);
            stage.Next();
            Assert.AreEqual(2, stage.Heard.Count, "and it goes on");

            // A cut-in that begins in the silence is only late: its bell is not lost.
            stage = Stage.Quiet();
            stage.Show.Strike(StrikeKind.Break, 0, enemy, Element.Fire);
            stage.Next();
            stage.Show.Call(0, ActionSlot.Arts);
            stage.Rest(.3f);
            CollectionAssert.IsSubsetOf(new[] { Sound.Break, Sound.Bell }, stage.Heard.Select(h => h.Sound));
        }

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

#if !UNITY_5_3_OR_NEWER // it takes long there and needs nothing of Unity: UnityJobTests.WhatUnityLeavesOutRunsHere
        /// <summary>
        /// Whole fights with the words of the overlay: each kind of cut-in, alone, twice as fast and together, with a finger that taps every Arts
        /// and without one. Each fight is measured on all four grounds at once, so every seed counts on every ground. Twenty fights for each kind
        /// of cut-in and finger: every third one alone, twice as fast or together, and all twenty in each of the three when the build machine is
        /// given time (GAME_ALL_FIGHTS=1, six minutes).
        /// </summary>
        [Test, Combinatorial]
        public void OneLimitForTheWholeScreen([Values("alone", "alone at 2x", "together")] string how, [Values(CutInMode.Full, CutInMode.Short, CutInMode.Off)] CutInMode mode, [Values] bool isTapping)
        {
            var third = how == "alone" ? 0 : how == "together" ? 2 : 1; // so 15, with many short cut-ins one after the other, is alone, and the worst one, 11, together
            var isAll = Environment.GetEnvironmentVariable("GAME_ALL_FIGHTS") == "1";
            Assert.Greater(Measure(how, mode, isTapping, false, Enumerable.Range(1, 20).Where(seed => isAll || seed % 3 == third)), 0, "the words may still shine when there is room");
        }

        [Test, Combinatorial]
        public void OneLimitWithLessLight([Values("alone", "alone at 2x", "together")] string how, [Values(CutInMode.Full, CutInMode.Short)] CutInMode mode) =>
            Measure(how, mode, false, true, new[] { 1, 2, 3, 4, 15 });

        /// <returns>How many words shone.</returns>
        private static int Measure(string how, CutInMode mode, bool isTapping, bool isCalm, IEnumerable<int> seeds)
        {
            var isTogether = how == "together";
            var grounds = new float?[] { null, .2f, .45f, .8f };
            var words = 0;
            var tooMuch = new List<string>();
            foreach (var seed in seeds)
            {
                var fight = Fights.Start((ulong)seed, isTogether ? Fights.OfTwoPlayers : seed >= 4 ? Fights.WithAWeakBoss : null, false);
                if (how == "alone at 2x") fight.Clock.NextSpeed();
                Assert.AreEqual(how == "alone at 2x" ? 2 : 1, fight.Clock.Speed);
                var screen = new WholeScreen(fight, isCalm, grounds, new SeenCutIns(null, _ => { }) { Mode = mode });
                var (mine, others) = (Attacks.Tapping(fight), Attacks.Tapping(fight, 1));
                for (var after = 0f; after < 6; after += fight.IsOver ? Stage.Picture : 0)
                {
                    if (isTapping) mine();
                    if (isTapping && isTogether) others();
                    screen.Next();
                }
                words += screen.WordsShone;
                var areas = grounds.Select((_, g) => screen.LargestThrice(g)).ToArray();
                var what = $"seed {seed}: {screen.MostBegan} [{screen.WhichBegan}], {string.Join(" ", areas.Select(a => $"{a.Area / 1000:0}k at {a.At:0.00}"))}, words {screen.WordsShone}, hits {screen.HitsShone}";
                TestContext.Out.WriteLine(what);
                if (screen.MostBegan > 3 || areas.Any(a => a.Area >= WholeScreen.LargeArea)) tooMuch.Add(what);
            }
            CollectionAssert.IsEmpty(tooMuch, "more than three lights, or a large place that flashed three times, in one second");
            return words;
        }
#endif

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

        // ---- What each number of the config does. The shipped ones, so that nobody turns one off without noticing.

        [Test]
        public void WeakHitsLeaveLightForStrongOnes()
        {
            int Lights(params StrikeKind[] kinds)
            {
                var stage = Stage.Quiet();
                var (count, was) = (0, 0f);
                foreach (var kind in kinds)
                {
                    stage.Show.Strike(kind, 0, stage.Enemy.Unit.Index, Element.Fire);
                    stage.Next();
                    if (stage.Light > was + .05f) count++;
                    for (was = stage.Light; was > 0; was = stage.Light) stage.Next();
                }
                return count;
            }
            Assert.AreEqual(1, Lights(StrikeKind.Basic, StrikeKind.Basic, StrikeKind.Basic));
            Assert.AreEqual(2, Lights(StrikeKind.Skill, StrikeKind.Critical, StrikeKind.Skill, StrikeKind.Basic));
            Assert.AreEqual(3, Lights(StrikeKind.Basic, StrikeKind.Skill, StrikeKind.Skill, StrikeKind.Break, StrikeKind.Skill));
        }

        [Test]
        public void EachHitSoundsALittleDifferent()
        {
            var stage = Stage.Quiet();
            for (var i = 0; i < 40; i++)
            {
                stage.Show.Strike(StrikeKind.Skill, 0, stage.Enemy.Unit.Index, Element.Fire);
                stage.Next();
            }
            Assert.That(stage.Heard.Min(h => h.Pitch), Is.InRange(.92f, .94f));
            Assert.That(stage.Heard.Max(h => h.Pitch), Is.InRange(1.06f, 1.08f));
            Assert.IsTrue(stage.Heard.All(h => Math.Abs(h.Loud - .6f) < .001f), "loud enough, and not at the limit: many come together");
        }

        [Test]
        public void TheFieldShakesInSteps()
        {
            var stage = Stage.Quiet();
            stage.Show.Strike(StrikeKind.Arts, 0, stage.Enemy.Unit.Index, Element.Fire);
            var places = new List<(float, float)>();
            for (var i = 0; i < 30; i++)
            {
                stage.Next();
                var place = (stage.Show.ShakeX, stage.Show.ShakeY);
                if (place != (0f, 0f) && (places.Count == 0 || places[places.Count - 1] != place)) places.Add(place);
            }
            Assert.That(places.Count, Is.InRange(4, 5), "a new place each fifteenth of a second, not in each picture");

            // While the clock stands, by whatever hold, nothing trembles.
            stage.Show.Strike(StrikeKind.Arts, 0, stage.Enemy.Unit.Index, Element.Fire);
            stage.Next();
            Assert.AreNotEqual((0f, 0f), (stage.Show.ShakeX, stage.Show.ShakeY));
            stage.Fight.Clock.Set(Hold.Player, true);
            stage.Next();
            Assert.AreEqual((0f, 0f), (stage.Show.ShakeX, stage.Show.ShakeY));
        }

        [Test]
        public void TheLightOfEachRowIsStrong()
        {
            float Most(StrikeKind kind, Func<Stage, float> what)
            {
                var stage = Stage.Quiet();
                stage.Show.Strike(kind, 0, stage.Enemy.Unit.Index, Element.Fire);
                var most = 0f;
                for (var i = 0; i < 20; i++)
                {
                    stage.Next();
                    most = Math.Max(most, what(stage));
                }
                return most;
            }
            float Edge(Stage stage) => stage.Show.Field.Where(p => p.Picture == ImpactPicture.Edge).Sum(p => p.Alpha);
            Assert.That(Most(StrikeKind.Arts, s => s.ScreenLight), Is.InRange(.3f, .5f));
            // The config asks for 55% and 80%. Since ruling R87 no light over the field is stronger than LightLimits says: the boss has to stay visible.
            Assert.That(Most(StrikeKind.Break, s => s.ScreenLight), Is.InRange(.3f, LightLimits.OverTheField + .001f));
            Assert.That(Most(StrikeKind.Last, Edge), Is.InRange(.3f, .8f));
            Assert.AreEqual(1, Most(StrikeKind.Arts, s => s.Count(ImpactPicture.Glow)), "light on the floor");
        }

        /// <summary>Half dark while one of ours prepares, black from its first hit on.</summary>
        [Test]
        public void ItGetsDarkForOurOwnArts()
        {
            var stage = Stage.Of(Fights.Start(1, Fights.WithLongArts));
            bool Works(int unit) => stage.Fight.Figures[unit].Unit.Action.Phase != ActionPhase.None && ImpactRows.IsArts(stage.Fight.Figures[unit].Unit.Action.Slot);
            var hasStruck = false; // one of those that work
            var isOver = false; // the last hit of one of them has its own dark
            stage.Fight.Ticked += () =>
            {
                for (var i = 0; i < stage.Fight.Events.Count; i++)
                {
                    var what = stage.Fight.Events[i];
                    hasStruck |= what.Type == BattleEventType.Hit && what.Source >= 0 && what.Source < 4 && Works(what.Source);
                }
            };
            stage.Show.Struck += (kind, _, _) => isOver |= kind == StrikeKind.Arts;
            float before = 0, after = 0, last = 0;
            var fades = false; // the black of the Arts before: the next one can begin two ticks later
            stage.Until(() => stage.Fight.IsOver, () =>
            {
                var now = stage.Dark;
                fades = !Enumerable.Range(0, 4).Any(Works) || (fades && now < last);
                last = now;
                if (!Enumerable.Range(0, 4).Any(Works)) hasStruck = isOver = false;
                else if (isOver || fades) return;
                else if (hasStruck) after = Math.Max(after, stage.Dark);
                else before = Math.Max(before, stage.Dark);
            });
            Assert.That(before, Is.InRange(.45f, .55f), "before the first hit");
            // .9 until T-258, when it was black. Now it is the deep color of the element, and a little of the place shows through: on film a full color was a wall.
            Assert.Greater(after, .75f, "after it");
        }

        [Test]
        public void EachCutInHasItsOwnLook()
        {
            // What there is of each, by its time in ms.
            (int From, int To, float Size) White(ActionSlot level)
            {
                var stage = Stage.Quiet();
                stage.Show.Call(0, level);
                (int From, int To, float Size) seen = (-1, -1, 0);
                stage.Until(() => !stage.Fight.Clock.IsHeld, () =>
                {
                    var white = stage.Show.Over.Where(p => p.Alpha > 0 && p.Tint == "sign" && (p.Picture == ImpactPicture.Disc || (p.Picture == ImpactPicture.Square && p.Height > 500))).ToArray();
                    if (white.Length == 0) return;
                    var ms = (int)(stage.Show.CutIn.Time * 1000);
                    seen = (seen.From < 0 ? ms : seen.From, ms, Math.Max(seen.Size, white[0].Width));
                });
                return seen;
            }
            var arts = White(ActionSlot.Arts);
            Assert.AreEqual(240, arts.From, 20, "a white disc when the figure stands");
            Assert.AreEqual(470, arts.To, 20);
            Assert.Greater(arts.Size, 1500, "it grows beyond the field");
            Assert.AreEqual(-1, White(ActionSlot.TrueArts).From);
            var super = White(ActionSlot.SuperArts);
            Assert.That(super.From, Is.InRange(0, 20), "all white at first");
            Assert.AreEqual(70, super.To, 20);

            (float Comes, float Stands, float Leaves, int ColoredAt) Body(ActionSlot level)
            {
                var stage = Stage.Quiet();
                stage.Show.Call(0, level);
                var steps = Rules.CutIns.Of(level);
                float comes = 0, stands = 0, leaves = 0;
                var coloredAt = 0;
                stage.Until(() => !stage.Fight.Clock.IsHeld, () =>
                {
                    if (stage.Count(ImpactPicture.FigureBody) == 0) return;
                    var body = stage.One(ImpactPicture.FigureBody);
                    var ms = (int)(stage.Show.CutIn.Time * 1000);
                    if (comes == 0)
                    {
                        comes = body.Width;
                        Assert.Less(body.Alpha, .6f, "without its colors at first");
                    }
                    if (coloredAt == 0 && body.Alpha > .99f) coloredAt = ms;
                    if (stands == 0 && ms >= steps.StrikeMs + steps.EntryMs) stands = body.Width;
                    if (ms < Lengths.Of(level) - steps.ExitMs) leaves = body.Width;
                });
                return (comes, stands, leaves, coloredAt);
            }
            var (a, t, u) = (Body(ActionSlot.Arts), Body(ActionSlot.TrueArts), Body(ActionSlot.SuperArts));
            Assert.AreEqual(1, a.Comes / a.Stands, .02f, "it slides in");
            Assert.Greater(t.Comes / t.Stands, 1.35f, "it comes from very near");
            Assert.That(u.Comes / u.Stands, Is.InRange(1.12f, 1.3f));
            Assert.That(a.Leaves / a.Stands, Is.InRange(1.025f, 1.06f), "it goes on growing");
            Assert.That(t.Leaves / t.Stands, Is.InRange(1.035f, 1.07f));
            Assert.That(u.Leaves / u.Stands, Is.InRange(1.05f, 1.09f));
            Assert.AreEqual(240, a.ColoredAt, 20);
            Assert.AreEqual(450, t.ColoredAt, 20);
            Assert.AreEqual(530, u.ColoredAt, 20);
        }

        [Test]
        public void ReducedShakeCalmsTheZoomToo()
        {
            var rules = Rules with { Comfort = Rules.Comfort with { ShakeBp = 5000 } };
            float Zoom(bool isReduced)
            {
                var stage = Stage.Quiet(rules);
                stage.Show.ReducedShake = isReduced;
                stage.Show.Strike(StrikeKind.Critical, 0, stage.Enemy.Unit.Index, Element.Fire);
                stage.Next();
                return stage.Show.Zoom - 1;
            }
            Assert.AreEqual(.03f, Zoom(false), .002f);
            Assert.AreEqual(.015f, Zoom(true), .001f);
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

            // In the middle of a hit: whoever stood still stands where he is, though nobody calls us any more.
            stage = Stage.Quiet();
            stage.Show.Strike(StrikeKind.Arts, 0, stage.Enemy.Unit.Index, Element.Fire);
            stage.Rest(.2f);
            Assert.IsTrue(stage.Enemy.Late > 0 && stage.Enemy.AsideX != 0);
            stage.Show.Stop();
            Assert.IsTrue(stage.Fight.Figures.All(f => f.Late == 0 && f.AsideX == 0));
        }

        /// <summary>Reading a color of the look makes a string. So all of them are read before the fight, and this list has to be whole.</summary>
        [Test]
        public void AllColorsAreKnownBefore()
        {
            var seen = new HashSet<string>();
            for (ulong seed = 1; seed <= 3; seed++)
            {
                var stage = Stage.Of(Fights.Start(seed, seed == 2 ? Fights.WithAWeakBoss : null));
                foreach (var level in new[] { ActionSlot.Arts, ActionSlot.TrueArts, ActionSlot.SuperArts }) stage.Show.Call((int)seed, level);
                stage.Until(() => stage.Fight.IsOver, () => seen.UnionWith(stage.Show.Field.Concat(stage.Show.Over).Where(p => p.Alpha > 0).Select(p => p.Tint)));
            }
            Assert.Greater(seen.Count, 7);
            CollectionAssert.IsSubsetOf(seen, ImpactRows.Tints);
            foreach (var tint in ImpactRows.Tints) Assert.IsTrue(Desk.Look.HasColor(tint), tint);
            foreach (Element element in Enum.GetValues(typeof(Element))) CollectionAssert.Contains(ImpactRows.Tints, ImpactRows.TintOf(element));
        }

        /// <summary>The screen makes everything of Impact through this, while the fight starts.</summary>
        [Test]
        public void WhatFailsBesideTheFightStopsNothing()
        {
            var said = new List<string>();
            var (made, back) = (0, 0);
            Assert.IsTrue(Beside.TryMake(() => made++, () => back++, e => said.Add(e.Message)));
            Assert.AreEqual((1, 0, 0), (made, back, said.Count));
            Assert.IsFalse(Beside.TryMake(() => throw new InvalidOperationException("no picture"), () => back++, e => said.Add(e.Message)));
            Assert.IsFalse(Beside.TryMake(() => throw new InvalidOperationException("no sound"), () => throw new InvalidOperationException("and no way back"), e => said.Add(e.Message)));
            Assert.AreEqual(1, back);
            CollectionAssert.AreEqual(new[] { "no picture", "no sound", "and no way back" }, said);

            // What there was already lets go of the clock.
            var stage = Stage.Quiet();
            Assert.IsFalse(Beside.TryMake(() =>
            {
                stage.Show.Call(0, ActionSlot.Arts);
                throw new InvalidOperationException("too late");
            }, stage.Show.Stop, e => said.Add(e.Message)));
            Assert.IsFalse(stage.Fight.Clock.IsHeld);
        }

        // The counter of bytes also counts what a thread loses when another one makes the runtime collect. So nobody runs beside it.
        [Parallelizable(ParallelScope.None)] // the same as NonParallelizable, which the NUnit of Unity does not have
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

        /// <summary>The portal opens: first a deep rush, then one clear high note, with nothing of what makes a bell a bell (its minor third, its hum).</summary>
        [Test]
        public void PortalSound()
        {
            var wave = Sounds.Make(Sound.Portal);
            double Loud(double note, double from, double to)
            {
                double x = 0, y = 0;
                for (var i = (int)(from * Sounds.Rate); i < (int)(to * Sounds.Rate); i++)
                {
                    x += wave[i] * Math.Cos(2 * Math.PI * note * i / Sounds.Rate);
                    y += wave[i] * Math.Sin(2 * Math.PI * note * i / Sounds.Rate);
                }
                return Math.Sqrt(x * x + y * y) / ((to - from) * Sounds.Rate);
            }
            double Sum(int from, int to, double begin, double end) => Enumerable.Range(0, (to - from) / 10).Sum(i => Loud(from + 10 * i, begin, end));
            Assert.Greater(Sum(60, 400, 0, .4), 3 * Sum(800, 4000, 0, .4), "deep first, for as long as it opens");
            var note = Enumerable.Range(8, 392).Select(i => i * 10.0).OrderByDescending(n => Loud(n, .6, 1)).First();
            Assert.That(note, Is.InRange(1000, 2000), "then high");
            foreach (var part in new[] { .5, 1.2, 1.5 }) Assert.Less(Loud(note * part, .6, 1), .02 * Loud(note, .6, 1), "clear: no " + part + " of it");
            Assert.Less(Loud(note, 0, .3), .02 * Loud(note, .6, 1), "and not before its time");
        }

        /// <summary>As loud as a Break at most, over the loudest tenth of a second. The short one for the portals after the first is no louder.</summary>
        [Test]
        public void ThePortalIsNoLouderThanABreak()
        {
            double Loudest(Sound sound)
            {
                var wave = Sounds.Make(sound);
                var (window, sum, most) = (Sounds.Rate / 10, 0.0, 0.0);
                for (var i = 0; i < wave.Length; i++)
                {
                    sum += wave[i] * wave[i] - (i >= window ? wave[i - window] * wave[i - window] : 0);
                    most = Math.Max(most, sum);
                }
                return Math.Sqrt(most / window);
            }
            var limit = Loudest(Sound.Break);
            Assert.That(Loudest(Sound.Portal), Is.InRange(.6 * limit, 1.05 * limit));
            Assert.That(Loudest(Sound.PortalShort), Is.InRange(.4 * limit, 1.05 * limit));
            Assert.Less(Sounds.Make(Sound.PortalShort).Length, Sounds.Make(Sound.Portal).Length / 2);
        }

        [Test]
        public void TheRushingLinesAreNoLightMoreInAnyBand()
        {
            var (width, height) = Painter.SizeOf(ImpactPicture.Rush);
            var bytes = Painter.Paint(ImpactPicture.Rush);
            var high = height / ShowcaseLayer.Fine;
            for (var band = 0; band < ShowcaseLayer.Fine; band++)
            {
                var light = Enumerable.Range(band * high * width, high * width).Average(i => Math.Pow(bytes[i * 4] / 255.0, 2.2));
                Assert.AreEqual(Painter.RushMean, light, .02, "band " + band);
            }
            var rows = Enumerable.Range(0, height).Select(y => (int)bytes[y * width * 4]).ToArray();
            Assert.Greater(rows.Max() - rows.Min(), 100, "and they are lines");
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
                if (picture is ImpactPicture.Square or ImpactPicture.Panel or ImpactPicture.Edge or ImpactPicture.Rush or ImpactPicture.Rays) continue; // these reach over the whole field, or to its edge
                for (var x = 0; x < width; x++) Assert.AreEqual((0, 0), ((int)bytes[(x * 4) + 3], (int)bytes[((height - 1) * width + x) * 4 + 3]), picture + " is cut off");
            }
        }
    }
}
