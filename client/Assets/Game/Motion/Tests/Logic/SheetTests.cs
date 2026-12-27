using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using EffectTarget = Game.Sim.EffectTarget;
using StatusKind = Game.Sim.StatusKind;

namespace Game.Motion.Tests
{
    /// <summary>The score sheets of u01, as the packer wrote them, in real fights. The same file runs in dotnet and in Unity.</summary>
    public sealed class SheetTests
    {
        private const double Exactly = 1e-6;
        private const float Picture = Scene.Picture;

        /// <summary>
        /// The tick of a hit is the moment of its second in the sheet, as Fight.Ticked is the moment of its number, its shake and its sound. Between two of them each
        /// picture goes on by the same step.
        /// </summary>
        [Test]
        public void HitsLieOnTheTick()
        {
            foreach (var speed in new[] { 1, 2 })
                foreach (var pictures in new[] { 24, 60, 120 })
                    foreach (var (slot, kind, tap) in Scene.Tapped)
                    {
                        var scene = new Scene(Scene.Make(Scene.OnlyTaps));
                        var fight = scene.Fight;
                        if (speed == 2) fight.Clock.NextSpeed();
                        var ticks = scene.Unit.Config.ActionIn(slot)!.Hits.Select(h => h.AtTick).ToArray();
                        var (start, landed, checkedPictures) = (-1, 0, 0);
                        fight.Ticked += () =>
                        {
                            for (var i = 0; i < fight.Events.Count; i++)
                            {
                                if (fight.Events[i].Type == BattleEventType.ActionStarted) start = fight.State.Tick;
                                if (fight.Events[i].Type == BattleEventType.Hit) landed = fight.Events[i].HitIndex + 1;
                            }
                        };
                        var where = $"{kind} at {speed}x and {pictures} pictures a second";
                        scene.Tap(tap);
                        scene.Until(() => scene.Now != null, 1f / pictures);
                        var hits = scene.Now!.Sheet.Hits;
                        Assert.AreEqual(ticks.Length, hits.Length);
                        for (var before = -1.0; scene.Now != null; fight.Pass(1f / pictures))
                        {
                            var seconds = scene.Now.Seconds;
                            Assert.Greater(seconds, before, where);
                            before = seconds;
                            Assert.AreEqual(landed, hits.Count(h => h <= seconds), $"{where}: so many hits lie behind {seconds}");
                            // Reckoned here once more, by hand.
                            var gone = fight.State.Tick - start + Math.Min(.999, (double)fight.Clock.Blend);
                            var (fromTick, from) = landed == 0 ? (0, scene.Now.Sheet.Start) : (ticks[landed - 1], hits[landed - 1]);
                            var step = landed == hits.Length ? 1.0 / 30 : (hits[landed] - from) / (ticks[landed] - fromTick);
                            Assert.AreEqual(from + ((gone - fromTick) * step), seconds, 1e-5, where);
                            checkedPictures++;
                        }
                        Assert.AreEqual(hits.Length, landed, where);
                        Assert.Greater(checkedPictures, 10, where);
                    }
        }

        /// <summary>One picture for each tick: then the picture in which a hit happens shows exactly its second, and its lines are just as old as they should be.</summary>
        [Test]
        public void TheLinesOfAHitComeWithIt()
        {
            foreach (var (_, kind, tap) in Scene.Tapped)
            {
                var scene = new Scene(Scene.Make(Scene.FromAfar));
                var happened = new List<int>();
                scene.Fight.Ticked += () =>
                {
                    happened.Clear();
                    for (var i = 0; i < scene.Fight.Events.Count; i++)
                        if (scene.Fight.Events[i].Type == BattleEventType.Hit) happened.Add(scene.Fight.Events[i].HitIndex);
                };
                scene.Tap(tap);
                scene.Until(() => scene.Now != null);
                var (sheet, had, early) = (scene.Now!.Sheet, new HashSet<SheetLine>(), 0);
                while (scene.Now?.Action == kind)
                {
                    foreach (var line in Scene.LinesOf(sheet))
                    {
                        var shows = scene.Now.Shows(line, out var age);
                        Assert.AreEqual(scene.Now.Seconds - line.At, age, 1e-4);
                        if (!shows || !had.Add(line)) continue;
                        if (line.Hit >= 0 && line.At <= sheet.Hits[line.Hit])
                        {
                            CollectionAssert.Contains(happened, line.Hit, $"{kind}: the line at {line.At} comes in the picture of its hit");
                            Assert.AreEqual(Scene.Enemy, scene.Now.TargetOf(line));
                            Assert.IsTrue(scene.Now.Struck(line.Hit, Scene.Enemy));
                            if (line.At < sheet.Hits[line.Hit]) early++;
                        }
                        // Two pictures a tick, and the sheet at most 1.6 times as fast.
                        Assert.LessOrEqual(age, (line.Hit < 0 ? 0 : Math.Max(0, sheet.Hits[line.Hit] - line.At)) + (1.6 / 60) + Exactly, $"{kind}: the line at {line.At} comes too late");
                    }
                    scene.Fight.Pass(Picture);
                }
                CollectionAssert.AreEquivalent(Scene.LinesOf(sheet).Where(l => l.Lasts > .04), had.Where(l => l.Lasts > .04), $"{kind}: every line was seen");
                Assert.Greater(early, 0, $"{kind}: some begin before their hit, and come with it");
            }
        }

        [Test]
        public void OnlyWhatHappened()
        {
            AHoldHoldsIt();
            AMissHasNoLines();
            Assert.Greater(new[] { 20, 26, 32, 40, 46, 52 }.Sum(tick => ACancelDropsIt(tick)), 0, "some lines would have begun while the rest burns out");
            ACancelDropsIt(null);
            ADeathInTheMiddle();
            TheEndOfTheFightInTheMiddle();
            NothingAheadOfAServer();
            NothingThatOnlyWouldHaveBeenGiven();
        }

        private static void AHoldHoldsIt()
        {
            foreach (var hold in new[] { Hold.Player, Hold.CutIn, Hold.Reading })
                foreach (var after in new[] { 3, 60, 75, 140 }) // before, between and after the hits
                {
                    var scene = new Scene(Scene.Make(Scene.OnlyTaps));
                    scene.Perform(InputAction.Arts, MotionAction.Arts);
                    scene.Pictures(after);
                    var (seconds, seen) = (scene.Now!.Seconds, Scene.Seen(scene.Now));
                    scene.Fight.Clock.Set(hold, true);
                    scene.Pictures(50, .1f);
                    Assert.AreEqual(seconds, scene.Now!.Seconds, Exactly, $"{hold} after {after} pictures");
                    CollectionAssert.AreEqual(seen, Scene.Seen(scene.Now));
                    scene.Fight.Clock.Set(hold, false);
                    scene.Fight.Pass(Picture);
                    Assert.That(scene.Now.Seconds - seconds, Is.InRange(1e-3, 1.6 * Picture + 1e-3), "and goes on where it stood");
                }
        }

        /// <summary>He swings all the same. But nothing is seen of a blow that did not strike.</summary>
        private static void AMissHasNoLines()
        {
            var fight = Scene.Make(unit => Scene.OnlyTaps(unit) with { Passives = new[] { Scene.Ailment(StatusKind.Blind, EffectTarget.Self, SimInfo.Forever) } },
                rules: r => r with { Status = Missing(r.Status) });
            var scene = new Scene(fight);
            var (missed, struck) = (new HashSet<int>(), new HashSet<int>());
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                    if (fight.Events[i].Type == BattleEventType.Hit) ((fight.Events[i].Flags & HitFlags.Missed) != 0 ? missed : struck).Add(fight.Events[i].HitIndex);
            };
            scene.Perform(InputAction.SuperArts, MotionAction.SuperArts);
            var poses = new HashSet<int>();
            while (scene.Now?.Action == MotionAction.SuperArts)
            {
                foreach (var line in Scene.LinesOf(scene.Now.Sheet).Where(l => l.Hit >= 0))
                {
                    if (scene.Now.Shows(line, out _)) CollectionAssert.Contains(struck, line.Hit, "a line without its hit");
                    if (missed.Contains(line.Hit)) Assert.IsTrue(!scene.Now.Struck(line.Hit, Scene.Enemy) && scene.Now.TargetOf(line) < 0);
                }
                poses.Add(scene.Now.Sheet.BodyAt(scene.Now.Seconds));
                fight.Pass(Picture);
            }
            Assert.IsTrue(missed.Count > 1 && struck.Count > 1, $"{missed.Count} missed and {struck.Count} struck: both are looked at here");
            Assert.Greater(poses.Count, 20, "the body goes its way");
        }

        private static StatusRules Missing(StatusRules rules) => rules with { Effects = rules.Effects.Select(s => s.Kind == StatusKind.Blind ? s with { MissBp = 5000 } : s).ToArray() };

        /// <summary>Stunned in this tick in the middle, or the basic attack gives way to a Skill. Says how many lines this kept away.</summary>
        private static int ACancelDropsIt(int? stunAt)
        {
            var isStun = stunAt != null;
            var scene = isStun ? new Scene(Scene.Make(Scene.OnlyTaps, Striking(stunAt!.Value, Scene.Ailment(StatusKind.Faint, EffectTarget.HitTarget, 90)))) : new Scene(Scene.Make());
            var fight = scene.Fight;
            var cancelled = false;
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++) cancelled |= fight.Events[i].Type == BattleEventType.ActionCancelled && fight.Events[i].Source == Scene.Hero;
            };
            if (isStun) scene.Perform(InputAction.Arts, MotionAction.Arts);
            else
            {
                scene.Until(() => scene.Now?.Action == MotionAction.Basic);
                scene.Pictures(4);
                scene.Tap(InputAction.Skill);
            }
            var play = scene.Now!;
            SheetLine[] seen;
            double cut;
            do
            {
                (seen, cut) = (Scene.Seen(play), play.Seconds + (1.6 / 30)); // at most one tick more until it is cut off
                Assert.IsTrue(!play.IsLeaving && play.Strength == 1);
                fight.Pass(Picture);
            }
            while (!cancelled);

            Assert.AreNotSame(play, scene.Now, "the body is let go in the same picture");
            Assert.AreSame(play, scene.Show.Leaving(Scene.Hero));
            if (isStun) Assert.IsNotEmpty(seen, "something flies");
            var pictures = 0;
            var kept = new HashSet<SheetLine>();
            for (var strength = 1f; scene.Show.Leaving(Scene.Hero) == play && play.IsLeaving; pictures++)
            {
                Assert.LessOrEqual(play.Strength, strength);
                strength = play.Strength;
                CollectionAssert.IsSubsetOf(Scene.Seen(play), seen.Concat(Scene.LinesOf(play.Sheet).Where(l => l.At <= cut && l.Hit < 0)), "nothing new comes");
                kept.UnionWith(Scene.LinesOf(play.Sheet).Where(l => l.At > cut && l.At <= play.Seconds && l.Hit < 0));
                fight.Pass(Picture);
            }
            Assert.That(pictures, Is.InRange(11, 13), "it burns out in .2 s, at 60 pictures a second");
            if (isStun) Assert.AreNotEqual(MotionAction.Arts, scene.Now?.Action);
            return kept.Count;
        }

        /// <summary>He strikes so many ticks after he began, once.</summary>
        private static Func<UnitConfig, UnitConfig> Striking(int tick, EffectConfig? brings, long rateBp = 1) => unit => unit with
        {
            Actions = new[]
            {
                new ActionConfig
                {
                    Id = 990, Slot = ActionSlot.Basic, CooldownTicks = SimInfo.Forever, DurationTicks = tick + 10, ReachMilli = 100_000, Area = new AreaSpec(),
                    Hits = new[] { new HitConfig { AtTick = tick, RateBp = rateBp, Effects = brings == null ? Array.Empty<EffectConfig>() : new[] { brings } } },
                },
            },
        };

        private static void ADeathInTheMiddle()
        {
            var scene = new Scene(Scene.Make(u => Scene.OnlyTaps(u) with { MaxHealth = 1 }, Striking(60, null, 1_000_000)));
            scene.Perform(InputAction.SuperArts, MotionAction.SuperArts);
            var play = scene.Now!;
            scene.Until(() => !scene.Unit.Alive);
            Assert.AreEqual(MotionAction.Ko, scene.Now!.Action);
            Assert.Less(scene.Now.Seconds, .1, "he begins to fall when the sim says so");
            Assert.AreSame(play, scene.Show.Leaving(Scene.Hero));
            Assert.IsEmpty(Scene.Seen(play).Where(l => l.Hit > 0), "of the hits that he owed nothing comes");
            scene.Pictures(600);
            Assert.AreEqual(MotionAction.Ko, scene.Now!.Action, "he stays down");
            Assert.AreEqual("lying", scene.Now.Sheet.Body[scene.Now.Sheet.BodyAt(scene.Now.Seconds)].Pose);
            Assert.IsNull(scene.Show.Leaving(Scene.Hero));
        }

        /// <summary>The boss falls with the third blow of eleven, and with the last one of seven.</summary>
        private static void TheEndOfTheFightInTheMiddle()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, unit => unit with { MaxHealth = 1 }));
            scene.Perform(InputAction.Arts, MotionAction.Arts);
            scene.Until(() => scene.Fight.IsOver);
            Assert.AreEqual(MotionAction.Victory, scene.Now!.Action, "the other six blows never come");
            Assert.AreEqual(MotionAction.Arts, scene.Show.Leaving(Scene.Hero)!.Action);
            scene.Pictures(300);
            Assert.AreEqual(MotionAction.Victory, scene.Now!.Action);
            Assert.Greater(scene.Now.Seconds, scene.Now.Sheet.Length, "the display goes on after the last tick, and he stays like that");

            var fight = Scene.Make(u => Scene.With(Scene.OnlyTaps(u), ActionSlot.Arts, a => a with { Hits = a.Hits.Select((h, i) => h with { RateBp = i < 6 ? 1 : 1_000_000_000 }).ToArray() }), unit => unit with { MaxHealth = 10_000 });
            scene = new Scene(fight);
            scene.Perform(InputAction.Arts, MotionAction.Arts);
            var sheet = scene.Now!.Sheet;
            scene.Until(() => fight.IsOver);
            var before = scene.Now!.Seconds;
            Assert.AreEqual(sheet.Hits[6], before, .1);
            for (; scene.Now.Action == MotionAction.Arts; fight.Pass(Picture))
            {
                Assert.LessOrEqual(scene.Now.Seconds - before, Picture + Exactly, "the tail runs on, although no tick comes");
                before = scene.Now.Seconds;
            }
            Assert.AreEqual(sheet.Tail, before, Picture + Exactly, "and the victory waits for it");
            Assert.AreEqual(MotionAction.Victory, scene.Now.Action);
        }

        /// <summary>The server is late with its news, just before a hit. Nobody knows yet whether it happens.</summary>
        private static void NothingAheadOfAServer()
        {
            var source = new Told();
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, source: source));
            source.Tick = 3;
            source.Taps.Add(new BattleInput(4, 0, 0, InputAction.Arts));
            for (var i = 0; scene.Now == null; i++)
            {
                if (i % 6 == 0) source.Tick += 3;
                scene.Fight.Pass(Picture);
            }
            var sheet = scene.Now.Sheet;
            var began = scene.Unit.Action.StartTick;
            while (source.Tick < began + 30)
            {
                source.Tick++;
                scene.Pictures(3);
            }
            source.Tick = began + 30; // hit 0 lies on 31
            scene.Pictures(300);
            Assert.That(scene.Now.Seconds, Is.LessThan(sheet.Hits[0]).And.GreaterThan(sheet.Hits[0] - .05), "it stands before the blow");
            Assert.IsEmpty(Scene.Seen(scene.Now).Where(l => l.Hit >= 0));
            source.Tick++;
            scene.Fight.Pass(Picture);
            Assert.IsTrue(scene.Now.Seconds >= sheet.Hits[0] && scene.Now.Struck(0, Scene.Enemy));
        }

        /// <summary>What an ability brings besides damage: seen with its last hit, and only when somebody got it (R92).</summary>
        private static void NothingThatOnlyWouldHaveBeenGiven()
        {
            var all = JObject.Parse(Scene.Json);
            var effects = (JArray)all["actions"]!["skill"]!["effects"]!;
            effects.Add(new JObject { ["at"] = 1.45, ["hit"] = 1, ["gives"] = true, ["what"] = "aura", ["from"] = "enemy", ["layer"] = "over", ["for"] = .4 });
            var sheets = MotionSheets.Read(all.ToString(), "u01");
            // A burn that lands, one that is resisted, and one that landed with the first hit already.
            foreach (var (chance, on) in new[] { (1_000_000, 1), (0, 1), (1_000_000, 0) })
            {
                var burn = Scene.Ailment(StatusKind.Burn, EffectTarget.HitTarget, 60, chance);
                var scene = new Scene(Scene.Make(u => Scene.With(Scene.OnlyTaps(u), ActionSlot.Skill, a => a with { Hits = a.Hits.Select((h, i) => h with { Effects = i == on ? new[] { burn } : Array.Empty<EffectConfig>() }).ToArray() })), sheets);
                scene.Perform(InputAction.Skill, MotionAction.Skill);
                var line = scene.Now!.Sheet.Effects.Single(e => e.Gives);
                var seen = false;
                for (; scene.Now?.Action == MotionAction.Skill; scene.Fight.Pass(Picture))
                    if (scene.Now.Shows(line, out _))
                    {
                        seen = true;
                        Assert.IsTrue(scene.Now.Struck(1, Scene.Enemy));
                    }
                Assert.AreEqual(chance > 0 && on == 1, seen, $"a burn with a chance of {chance} on hit {on}");
            }
        }

        /// <summary>All of it is out of the sim, so whoever hears nothing else sees the same as whoever saw each picture.</summary>
        [Test]
        public void AfterASkip()
        {
            foreach (var (_, kind, tap) in Scene.Tapped)
                foreach (var behind in new[] { 30, 60, 90, 119 })
                {
                    var (told, seen) = (new Told(), new Told());
                    var (late, all) = (new Scene(Scene.Make(Scene.OnlyTaps, source: told)), new Scene(Scene.Make(Scene.OnlyTaps, source: seen)));
                    var skipped = 0;
                    late.Fight.Skipped += () => skipped++;
                    var where = $"{kind}, {behind} ticks behind";
                    foreach (var one in new[] { told, seen }) one.Taps.Add(new BattleInput(2, 0, 0, tap));
                    // Until just after he began. Then the one hears nothing for a while.
                    for (var i = 0; late.Now == null; i++)
                    {
                        told.Tick = seen.Tick = i / 2;
                        late.Fight.Pass(Picture);
                        all.Fight.Pass(Picture);
                    }
                    told.Tick += behind;
                    late.Fight.Pass(1f / 30);
                    Assert.AreEqual(told.Tick, late.Fight.State.Tick, where);
                    Assert.GreaterOrEqual(skipped, behind, where);
                    while (all.Fight.State.Tick < told.Tick)
                    {
                        seen.Tick = Math.Min(told.Tick, all.Fight.State.Tick + 2);
                        all.Fight.Pass(Picture);
                    }
                    Assert.AreEqual(all.Now?.Action, late.Now?.Action, where);
                    if (late.Now == null) continue;
                    // The skip leaves the display somewhere in this tick, and the other one stands somewhere else in it.
                    Assert.AreEqual(all.Now!.Ticks, late.Now.Ticks, 1.01, where);
                    for (var hit = 0; hit < late.Now.Sheet.Hits.Length; hit++) Assert.AreEqual(all.Now.Struck(hit, Scene.Enemy), late.Now.Struck(hit, Scene.Enemy), $"{where}, hit {hit}");
                    foreach (var line in Scene.LinesOf(late.Now.Sheet))
                    {
                        var (ours, theirs) = (late.Now.Shows(line, out var age), all.Now.Shows(line, out _));
                        var isEdge = age < .06 || Math.Abs(age - line.Lasts - line.Leaves) < .06;
                        if (!isEdge) Assert.AreEqual(theirs, ours, $"{where}: the line at {line.At}");
                    }
                }
        }

        /// <summary>He fell, acted and won in ticks that nobody saw.</summary>
        [Test]
        public void ASkipOverSeveralThings()
        {
            var told = new Told();
            var scene = new Scene(Scene.Make(u => Scene.OnlyTaps(u) with { MaxHealth = 1 }, Striking(20, null, 1_000_000), source: told, hasFriend: true));
            told.Taps.Add(new BattleInput(2, 0, 0, InputAction.Arts));
            told.Tick = 100;
            scene.Fight.Pass(1f / 30);
            Assert.IsTrue(!scene.Unit.Alive && !scene.Fight.IsOver && scene.Fight.State.Tick == 100);
            Assert.AreEqual(MotionAction.Ko, scene.Now!.Action);
            Assert.AreEqual(scene.Fight.State.Tick - 21, scene.Now.Ticks, 15, "he fell long ago");
            Assert.IsNull(scene.Show.Leaving(Scene.Hero), "and what flew then is gone");
        }

        /// <summary>The page opens when the fight runs already: Fight.SkipAll came before.</summary>
        [Test]
        public void JoinedInTheMiddle()
        {
            var fight = Scene.Make(Scene.OnlyTaps);
            var first = new Scene(fight);
            first.Perform(InputAction.Arts, MotionAction.Arts);
            first.Pictures(80);
            var late = new Scene(fight);
            Assert.AreEqual(first.Now!.Seconds, late.Now!.Seconds, Exactly);
            Assert.AreEqual(Scene.Enemy, late.Now.Target);
            Assert.IsNotEmpty(Scene.Seen(first.Now).Where(l => l.Hit >= 0));
            Assert.IsEmpty(Scene.Seen(late.Now).Where(l => l.Hit >= 0), "nobody told it whether they struck");
            late.Until(() => late.Now!.Struck(6, Scene.Enemy));
            CollectionAssert.AreEqual(Scene.Seen(first.Now).Where(l => l.Hit < 0 || l.Hit == 6), Scene.Seen(late.Now));

            fight = Scene.Make(u => Scene.OnlyTaps(u) with { MaxHealth = 1 }, Striking(10, null, 1_000_000));
            first = new Scene(fight);
            first.Until(() => !first.Unit.Alive);
            first.Pictures(300);
            late = new Scene(fight);
            Assert.AreEqual("lying", late.Now!.Sheet.Body[late.Now.Sheet.BodyAt(late.Now.Seconds)].Pose, "who fell long ago does not fall again");

            late.Show.Stop();
            var stood = late.Now.Ticks;
            fight.Pass(Picture);
            Assert.AreEqual(stood, late.Now.Ticks, "it listens no more");
        }

        /// <summary>From "tail" on anything else may begin, and before it only what the sim says.</summary>
        [Test]
        public void TheTailGivesWay()
        {
            var last = 0.0;
            foreach (var walksHome in new[] { true, false })
            {
                var one = new Scene(Scene.Make(walksHome ? Scene.OnlyTaps : (Func<UnitConfig, UnitConfig>)Scene.FromAfar));
                one.Perform(InputAction.Skill, MotionAction.Skill);
                var played = one.Now!.Sheet;
                one.Until(() => one.Unit.Action.Phase == ActionPhase.None);
                Assert.IsTrue(one.Now?.Action == MotionAction.Skill && one.Now.IsFinished, "the sim is done, the sheet is not");
                last = 0;
                one.Until(() =>
                {
                    last = one.Now?.Seconds ?? last;
                    return one.Now == null;
                });
                Assert.AreEqual(walksHome ? played.Tail : played.Length, last, .05, walksHome ? "he walks home, and the sheet lets him from there on" : "nothing came, so he plays it to its end");
            }

            // Stunned in the tail, without a blow that he would flinch at: whoever cannot move pulls out no sword.
            var stunned = new Scene(Scene.Make(Scene.FromAfar, Striking(62, Scene.Ailment(StatusKind.Faint, EffectTarget.HitTarget, 90), 0)));
            stunned.Perform(InputAction.Skill, MotionAction.Skill);
            var skill = stunned.Now!.Sheet;
            last = 0;
            stunned.Until(() =>
            {
                last = Math.Max(last, stunned.Now?.Action == MotionAction.Skill ? stunned.Now.Seconds : 0);
                return stunned.Fight.Figures[Scene.Hero].IsHelpless;
            });
            Assert.IsTrue(last > skill.Hits[1] && last < skill.Length - .2, $"in its tail, at {last}");
            Assert.AreNotEqual(MotionAction.Skill, stunned.Now?.Action);

            // The next one comes while the tail runs.
            var scene = new Scene(Scene.Make(u => Scene.With(u, ActionSlot.Basic, a => a with { CooldownTicks = 17 })));
            scene.Until(() => scene.Now?.Action == MotionAction.Basic);
            var sheet = scene.Now!.Sheet;
            scene.Until(() => scene.Now!.Seconds > sheet.Hits[0]);
            last = 0;
            scene.Until(() =>
            {
                if (scene.Now!.Seconds < last) return true;
                last = scene.Now.Seconds;
                return false;
            });
            Assert.Less(last, sheet.Tail);
            Assert.AreEqual(MotionAction.Basic, scene.Now!.Action, "a new blow of the sim waits for no tail");
            Assert.AreEqual(MotionAction.Basic, scene.Show.Leaving(Scene.Hero)!.Action);
        }

        /// <summary>The hero is struck: seen when he does nothing else, and never instead of what he does.</summary>
        [Test]
        public void StruckWhileHeStands()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, Striking(10, null)));
            scene.Until(() => scene.Unit.Health < scene.Unit.MaxHealth);
            Assert.AreEqual(MotionAction.Hit, scene.Now!.Action);
            Assert.Less(scene.Now.Seconds, .1);
            scene.Until(() => scene.Now == null);

            scene = new Scene(Scene.Make(Scene.OnlyTaps, Striking(40, null)));
            scene.Perform(InputAction.Arts, MotionAction.Arts);
            scene.Until(() => scene.Unit.Health < scene.Unit.MaxHealth);
            Assert.AreEqual(MotionAction.Arts, scene.Now!.Action);

            // Four quick ones are one flinch, and one much later is a new one.
            scene = new Scene(Scene.Make(Scene.OnlyTaps, unit => Scene.With(Striking(10, null)(unit), ActionSlot.Basic, a => a with { DurationTicks = 60, Hits = new[] { 10, 11, 12, 13, 30 }.Select(t => a.Hits[0] with { AtTick = t }).ToArray() })));
            var (begun, before) = (0, double.MaxValue);
            for (var i = 0; i < 200; i++)
            {
                scene.Fight.Pass(Picture);
                if (scene.Now != null && scene.Now.Ticks < before) begun++;
                before = scene.Now?.Ticks ?? double.MaxValue;
            }
            Assert.AreEqual(2, begun);
        }

        /// <summary>The enemy falls with other blows still to come, and the next battle is far away.</summary>
        [Test]
        public void TheWayToTheNextBattle()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, unit => unit with { MaxHealth = 1 }, new[] { 1, 1 }));
            scene.Perform(InputAction.Arts, MotionAction.Arts);
            scene.Until(() => scene.Fight.Moment.Kind == MomentKind.Between);
            var tick = scene.Fight.State.Tick;
            scene.Until(() =>
            {
                if (scene.Now is { } now && scene.Fight.State.Tick == tick) Assert.Less(now.Seconds, now.Sheet.Hits[1], "no blow comes that the sim has not made");
                return scene.Fight.State.Tick > tick;
            });
        }

        [Test]
        public void SeveralAreStruck()
        {
            var fight = Scene.Make(u => Scene.With(Scene.OnlyTaps(u), ActionSlot.Skill, a => a with { Area = new AreaSpec { Shape = AreaShape.All } }), enemies: new[] { 3 });
            var scene = new Scene(fight);
            scene.Perform(InputAction.Skill, MotionAction.Skill);
            scene.Until(() => scene.Now!.Struck(0, 1));
            var line = scene.Now!.Sheet.Effects.First(e => e.Hit == 0);
            Assert.IsTrue(scene.Now.Struck(0, 2) && scene.Now.Struck(0, 3));
            Assert.IsFalse(scene.Now.Struck(0, 0) || scene.Now.Struck(1, 1) || scene.Now.Struck(0, 99) || scene.Now.Struck(-1, 1));
            Assert.AreEqual(3, scene.Now.Target, "the nearest");
            Assert.AreEqual(3, scene.Now.TargetOf(line), "the one it was aimed at");
        }

        /// <summary>The one it is aimed at falls, and the sim strikes the next one.</summary>
        [Test]
        public void TheTargetFalls()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, unit => unit with { MaxHealth = 1 }, new[] { 2 }));
            scene.Perform(InputAction.Arts, MotionAction.Arts);
            Assert.AreEqual(2, scene.Now!.Target);
            var sheet = scene.Now.Sheet;
            scene.Until(() => scene.Fight.State.Tick > scene.Unit.Action.StartTick + 32);
            Assert.AreEqual((1, 2), (scene.Now!.Target, scene.Now.TargetOf(sheet.Effects.First(e => e.Hit == 0))), "what the first hit did stays with him who fell");
        }

        /// <summary>He fell, and the player paid for a Continue.</summary>
        [Test]
        public void HeStandsUpAgain()
        {
            var scene = new Scene(Scene.Make(u => Scene.OnlyTaps(u) with { MaxHealth = 1 }, Striking(20, null, 1_000_000)));
            scene.Until(() => scene.Fight.State.Outcome == BattleOutcome.Defeat);
            scene.Pictures(120);
            Assert.AreEqual(MotionAction.Ko, scene.Now!.Action);
            scene.Tap(InputAction.Continue);
            scene.Until(() => scene.Unit.Alive);
            Assert.AreNotEqual(MotionAction.Ko, scene.Now?.Action);
        }

        /// <summary>A hit-stop holds one figure back, not the sheet.</summary>
        [Test]
        public void AFigureCanBeLate()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps));
            scene.Perform(InputAction.Skill, MotionAction.Skill);
            scene.Until(() => scene.Now!.Struck(0, Scene.Enemy));
            var play = scene.Now!;
            Assert.AreEqual(play.Seconds, play.SecondsAt(0));
            Assert.AreEqual(play.Sheet.Start, play.SecondsAt(1000));
            Assert.Less(play.SecondsAt(2), play.Sheet.Hits[0]);
        }

        // ---- The file

        [Test]
        public void TheRealFileIsRead()
        {
            var u01 = Scene.Sheets;
            Assert.AreEqual("u01", u01.Unit);
            foreach (var (word, action) in new[]
            {
                ("basic", MotionAction.Basic), ("skill", MotionAction.Skill), ("arts", MotionAction.Arts), ("true_arts", MotionAction.TrueArts), ("super_arts", MotionAction.SuperArts),
                ("hit", MotionAction.Hit), ("victory", MotionAction.Victory), ("ko", MotionAction.Ko),
            })
            {
                var row = (JObject)JObject.Parse(Scene.Json)["actions"]![word]!;
                var sheet = u01.Of(action)!;
                Assert.AreEqual((string?)row["for"], sheet.Ability);
                Assert.AreEqual(row["hits"]!.Select(h => (double)h), sheet.Hits);
                foreach (var (name, count) in new[] { ("body", sheet.Body.Length), ("effects", sheet.Effects.Length), ("enemy", sheet.Enemy.Length), ("lean", sheet.Lean.Length), ("camera", sheet.Camera.Length), ("dark", sheet.Dark.Length), ("flood", sheet.Flood.Length), ("weapon", sheet.Weapon.Length) })
                    Assert.AreEqual((row[name] as JArray)?.Count ?? 0, count, $"{word}, {name}");
                Assert.IsTrue(sheet.Body.All(b => (b.Drawing == null) == (b.Pose == BodyLine.None) && b.Drawing?.Of(sheet.WeaponAt(b.At)) != null == (b.Drawing != null)), word);
            }
            var super = u01.Of(MotionAction.SuperArts)!;
            Assert.AreEqual("super", super.Showcase!.Kind);
            Assert.AreEqual(WeaponState.Whole, super.WeaponAt(0));
            Assert.AreEqual(WeaponState.Breaking, super.WeaponAt(super.Weapon[0].At));
            Assert.AreEqual(0, super.BodyAt(-1));
            Assert.AreEqual(super.Body.Length - 1, super.BodyAt(100));
            var run = u01.Drawings["run"].Of(WeaponState.Whole)!;
            Assert.AreEqual(new[] { "run", "run", "run_b", "run" }, new[] { run.At(-1), run.At(0), run.At(.07), run.At(.14) });
            Assert.AreEqual("hurt", u01.Drawings["hurt"].Of(WeaponState.Whole)!.At(9), "one that does not move");
        }

        private static readonly (string Says, string Path, string? Value)[] Broken =
        {
            ("is not JSON", "", "{ \"unit\": "),
            ("nobody knows 'speed'", "speed", "2"),
            ("'pixel' must be more than 0", "pixel", "0"),
            ("'unit' is missing", "unit", null),
            ("there is no action in it", "actions", "{}"),
            ("nobody knows the action 'jump'", "actions.jump", "{}"),
            ("drawings, leap: 'pictures' is missing", "drawings.leap.pictures", null),
            ("'pictures' must be a list of texts", "drawings.leap.pictures", "[]"),
            ("'tip' must be 2 numbers", "drawings.leap.tip", "[1]"),
            ("actions, skill: 'for' is missing", "actions.skill.for", null),
            ("only an ability has a 'for'", "actions.hit.for", "'u01_hit'"),
            ("only an ability has hits", "actions.ko.hits", "[1]"),
            ("'length' must be a number", "actions.skill.length", "'long'"),
            ("'start' is -1, and must be 0 or more", "actions.skill.start", "-1"),
            ("the hits must follow one another", "actions.skill.hits", "[1.45, 0.64]"),
            ("the hits must follow one another", "actions.skill.hits", "[0.1, 1.45]"),
            ("first comes 'start'", "actions.skill.tail", "1.2"),
            ("first comes 'start'", "actions.skill.length", "1.9"),
            ("no line of 'body'", "actions.skill.body", "[]"),
            ("no line of 'body'", "actions.skill.body[0]", null),
            ("the lines of 'body' must follow", "actions.skill.body[1].at", "0.1"),
            ("body 2: there is no drawing 'dance'", "actions.skill.body[1].pose", "'dance'"),
            ("nobody knows the look 'proud'", "actions.skill.body[1].look", "'proud'"),
            ("nobody knows the ease 'out of it'", "actions.skill.body[1].ease", "'out of it'"),
            ("nobody knows 'jump'", "actions.skill.body[1].jump", "1"),
            ("'smear' must be true or false", "actions.skill.body[1].smear", "1"),
            ("'ghosts' must be a whole number", "actions.skill.body[1].ghosts", "1.5"),
            ("effects 1: nobody knows the what 'bubble'", "actions.skill.effects[0].what", "'bubble'"),
            ("nobody knows the from 'sky'", "actions.skill.effects[0].from", "'sky'"),
            ("nobody knows the layer 'front'", "actions.skill.effects[0].layer", "'front'"),
            ("nobody knows the tone 'pink'", "actions.skill.effects[0].tone", "'pink'"),
            ("nobody knows 'sparkle'", "actions.skill.effects[0].sparkle", "1"),
            ("is no color", "actions.skill.effects[0].color", "'red'"),
            ("it waits for hit 2, and there are 2, counted from 0", "actions.skill.effects[0].hit", "2"),
            ("it waits for hit -1", "actions.skill.effects[0].hit", "-1"),
            ("the sheet ends at", "actions.skill.effects[0].at", "9"),
            ("'at' is 0.1, and must be 0.34 or more", "actions.skill.effects[0].at", "0.1"),
            ("is over before it", "actions.skill.effects[0].hit", "1"),
            ("lands with its last hit (R92)", "actions.skill.effects[0].gives", "true"),
            ("needs both, 'x1' and 'y1'", "actions.skill.effects[0].x1", "1"),
            ("does not say where its 'tip' is", "actions.skill.effects[0]", "{ 'at': 0.61, 'what': 'glint', 'from': 'weapon', 'layer': 'over', 'for': 1 }"),
            ("nobody knows the pose 'angry'", "actions.skill.enemy[0].pose", "'angry'"),
            ("the enemy does nothing without a hit", "actions.skill.enemy[0].hit", null),
            ("the enemy does nothing without a hit", "actions.skill.lean[0].hit", null),
            ("nobody knows 'turn'", "actions.skill.lean[0].turn", "1"),
            ("'zoom' must be more than 0", "actions.skill.camera[0].zoom", "0"),
            ("'much' is at most 1", "actions.skill.dark[0].much", "1.5"),
            ("nobody knows the state 'broken'", "actions.super_arts.weapon[0].state", "'broken'"),
            ("the lines of 'weapon' must follow", "actions.super_arts.weapon[1].at", "0"),
            ("the weapon is freed, and the drawing", "actions.skill.weapon", "[{ 'at': 0, 'state': 'freed' }]"),
            ("does not belong to this action (R88)", "actions.arts.showcase.kind", "'super'"),
            ("nobody knows the kind 'small'", "actions.arts.showcase.kind", "'small'"),
            ("'layers' must be a list of texts", "actions.arts.showcase.layers", "[]"),
        };

        [Test]
        public void WrongSheets()
        {
            foreach (var (says, path, value) in Broken)
            {
                var text = path.Length == 0 ? value! : With(Scene.Json, path, value);
                var fault = Assert.Throws<FormatException>(() => MotionSheets.Read(text, "u01"), $"{path} = {value}");
                StringAssert.Contains(says, fault!.Message);
                StringAssert.StartsWith("u01/motion.json", fault.Message, "the place comes first");
            }

            // Against the config.
            CollectionAssert.IsEmpty(Scene.Sheets.FaultsAgainst(Scene.Config));
            OneFault("u01/motion.json, arts: the sheet has 7 hits, and in the config 'u01_arts' has 1", "u01_arts", 40);
            OneFault("skill: the sheet has 2 hits, and in the config 'u01_skill' has 3", "u01_skill", 9, 33, 40);
            // .30 s of the sheet until its first hit, then .81 s.
            OneFault("from the start to hit 0 the sheet takes 0.3 s and the sim 0.167 s. It would run too fast: 1.8 times, and from 0.6 to 1.6 is allowed", "u01_skill", 5, 29);
            OneFault("from hit 0 to hit 1 the sheet takes 0.81 s and the sim 1.4 s. It would run too slow: 0.579 times", "u01_skill", 9, 51);
            OneFault("too fast: 1.62 times", "u01_skill", 9, 24);
            OneFault("too slow: 0.593 times", "u01_skill", 9, 50);
            OneFault("too fast: endless times", "u01_skill", 0, 24);
            foreach (var (first, second) in new[] { (15, 39), (6, 30), (9, 49), (9, 25) }) CollectionAssert.IsEmpty(Faults("u01_skill", first, second), $"{first} and {second} are within the limits");
            var other = MotionSheets.Read(With(Scene.Json, "actions.skill.for", "'u02_skill'"), "u01");
            StringAssert.Contains("it is for 'u02_skill', and in the config u01 has 'u01_skill' there", other.FaultsAgainst(Scene.Config).Single());
            StringAssert.Contains("the config has no unit 'u99'", MotionSheets.Read(With(Scene.Json, "unit", "'u99'"), "u99").FaultsAgainst(Scene.Config).Single());

            // In a fight it is said, that action has no sheet, and the others go on.
            var scene = new Scene(Scene.Make(u => Scene.With(Scene.OnlyTaps(u), ActionSlot.Arts, a => a with { Hits = a.Hits.Take(1).ToArray() })));
            StringAssert.Contains("arts: the sheet has 7 hits", scene.Said.Single());
            scene.Tap(InputAction.Arts);
            scene.Until(() => scene.Unit.Action.Phase == ActionPhase.Performing);
            Assert.IsNull(scene.Now);
            scene.Until(() => scene.Unit.Action.Phase == ActionPhase.None);
            scene.Perform(InputAction.Skill, MotionAction.Skill);

            void OneFault(string says, string ability, params int[] ticks) => StringAssert.Contains(says, Faults(ability, ticks).Single());
            IReadOnlyList<string> Faults(string ability, params int[] ticks) => Scene.Sheets.FaultsAgainst(Scene.WithHits(row =>
            {
                if ((string)row["id"]! == ability) row["hits"] = new JArray(ticks.Select(t => new JObject { ["atTick"] = t, ["shareBp"] = 10000 / ticks.Length }));
            }));
        }

        /// <summary>null: taken away. Single quotes are double ones.</summary>
        private static string With(string json, string path, string? value)
        {
            var all = JObject.Parse(json);
            var token = all.SelectToken(path);
            if (value == null) (token!.Parent is JProperty property ? property : token).Remove();
            else if (token != null) token.Replace(JToken.Parse(value));
            else
            {
                var dot = path.LastIndexOf('.');
                ((JObject)all.SelectToken(dot < 0 ? "$" : path.Substring(0, dot))!)[path.Substring(dot + 1)] = JToken.Parse(value);
            }
            return all.ToString();
        }

        [Test]
        public void NoGarbage()
        {
            var scene = new Scene(Scene.Make(null, Striking(40, null)));
            long made = 0, seen = 0, played = 0;
            for (var i = 0; i < 3000; i++)
            {
                if (i % 200 == 0) scene.Tap(Scene.Tapped[i / 200 % Scene.Tapped.Length].Tap);
                scene.Fight.Pass(Picture);
                var before = GC.GetAllocatedBytesForCurrentThread();
                seen += Look(scene.Show.Of(Scene.Hero)) + Look(scene.Show.Leaving(Scene.Hero));
                made += GC.GetAllocatedBytesForCurrentThread() - before;
                if (scene.Now != null) played++;
            }
            Assert.IsTrue(seen > 3000 && played > 1000, $"{seen} lines in {played} pictures");
            Assert.AreEqual(0, made, "bytes for looking at it");

            // Following the fight. Only what is heard between two of our own listeners is counted, so not what the sim and the figures make.
            Assert.AreEqual(0, Following(fight => new MotionShow(fight, id => id == "u01" ? Scene.Sheets : null, _ => { })), "bytes for following the fight");
            // Unity's Mono counts in large steps, so there this says nothing. dotnet runs it for each change.
            if (Type.GetType("Mono.Runtime") == null) Assert.Greater(Following(fight => fight.Ticked += () => GC.KeepAlive(new object())), 10_000, "and it would find one small object in each tick");

            static long Following(Action<Fight> listens)
            {
                var fight = Scene.Make(null, Striking(40, null));
                var (sum, since) = (0L, 0L);
                fight.Ticked += Begins;
                fight.Passed += Begins;
                listens(fight);
                fight.Ticked += Ends;
                fight.Passed += Ends;
                for (var i = 0; i < 3000; i++)
                {
                    if (i == 100) sum = 0; // everything is compiled
                    if (i % 200 == 0) fight.Press(new BattleInput(0, 0, 0, Scene.Tapped[i / 200 % Scene.Tapped.Length].Tap));
                    fight.Pass(Picture);
                }
                return sum;

                void Begins() => since = GC.GetAllocatedBytesForCurrentThread();
                void Ends() => sum += GC.GetAllocatedBytesForCurrentThread() - since;
            }
            static int Look(SheetPlay? play)
            {
                if (play == null) return 0;
                var count = 0;
                var sheet = play.Sheet;
                foreach (var line in sheet.Effects)
                    if (play.Shows(line, out var age) && age * play.Strength >= 0 && play.TargetOf(line) >= 0) count++;
                foreach (var line in sheet.Enemy)
                    if (play.Shows(line, out _) && play.Struck(line.Hit, Scene.Enemy)) count++;
                foreach (var line in sheet.Dark)
                    if (play.Shows(line, out _)) count++;
                var seconds = play.SecondsAt(.5f);
                var body = sheet.Body[sheet.BodyAt(seconds)];
                if (body.Drawing?.Of(sheet.WeaponAt(seconds))!.At(seconds - body.At).Length > 0) count++;
                return count;
            }
        }

        /// <summary>A server that says what the test says.</summary>
        private sealed class Told : IFightSource
        {
            public List<BattleInput> Taps { get; } = new List<BattleInput>();
            public int Tick { get; set; }
            public IReadOnlyList<BattleInput> Inputs => Taps;
            public ulong? HashAfter(int tick) => null;
            public void Begins(Fight fight) { }
            public void Press(BattleInput input) { }
            public void Pass(float seconds) { }
            public void Differs(int tick) { }
        }
    }
}
