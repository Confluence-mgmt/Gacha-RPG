using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime;
using Game.BattleView;
using Game.Sim;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using ConfigFiles = Game.Config.ConfigFiles;
using ConfigLoader = Game.Config.ConfigLoader;
using EffectKind = Game.Sim.EffectKind;
using Element = Game.Sim.Element;
using GameConfig = Game.Config.GameConfig;
using Race = Game.Sim.Race;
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
        /// Every sheet that the app ships fits the config that it ships, so no unit fights without one and nobody is warned. Whoever changes the times of an ability in
        /// config/skills.json has to change its sheet too (docs/MOTION.md).
        /// </summary>
        [Test]
        public void TheShippedSheetsFitTheShippedConfig()
        {
            var config = ConfigLoader.Load(ConfigFiles.FromFolder(Scene.InRepo("config")));
            var files = Directory.GetFiles(Scene.InRepo("client/Assets/Art/Units"), "motion.json", SearchOption.AllDirectories);
            var units = files.Select(f => Path.GetFileName(Path.GetDirectoryName(f)!)).ToArray();
            CollectionAssert.Contains(units, "u01");
            for (var i = 0; i < files.Length; i++)
            {
                var sheets = MotionSheets.Read(File.ReadAllText(files[i]), units[i]);
                CollectionAssert.IsEmpty(sheets.FaultsAgainst(config), units[i]);
                foreach (var (_, action, _) in Scene.Tapped) Assert.IsNotNull(sheets.Of(action), $"{units[i]}: {action}");
            }
        }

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
            Assert.Less(scene.Now.Seconds - scene.Now.Sheet.Start, .1, "he begins to fall when the sim says so");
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
            Assert.Less(scene.Now.Seconds - scene.Now.Sheet.Start, .1);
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

        /// <summary>In the very picture of a blow he shows that it hurts, also when a hit-stop holds him back, and however often it comes.</summary>
        [Test]
        public void ItHurtsAtOnce()
        {
            foreach (var pictures in new[] { 24, 60 })
                foreach (var late in new[] { 0, 3f })
                {
                    var blows = Enumerable.Range(0, 10).Select(i => 10 + (12 * i)).ToArray();
                    var scene = new Scene(Scene.Make(Scene.OnlyTaps, unit => Scene.With(Striking(10, null)(unit), ActionSlot.Basic, a => a with { DurationTicks = 200, Hits = blows.Select(t => a.Hits[0] with { AtTick = t }).ToArray() })));
                    scene.Fight.Figures[Scene.Hero].Late = late;
                    var (begun, before) = (0, double.MaxValue);
                    scene.Until(() => scene.Now != null, 1f / pictures);
                    for (var from = scene.Fight.State.Tick; scene.Fight.State.Tick < from + (12 * 9) + 8; scene.Fight.Pass(1f / pictures))
                    {
                        // The drawing itself stands for 11 ticks.
                        if (scene.Now?.Ticks < 10) Assert.AreEqual("Hit, hurt", Shown(scene), $"{scene.Fight.State.Tick - from} ticks after the first blow");
                        Assert.AreEqual(MotionAction.Hit, scene.Now!.Action);
                        if (scene.Now.Ticks < before) begun++;
                        before = scene.Now.Ticks;
                        if (scene.Now.Ticks < 1) Assert.IsNotEmpty(Scene.Seen(scene.Now), "and the light of the blow is there");
                    }
                    Assert.AreEqual(10, begun, "each of them is a new one");

                    scene = new Scene(Scene.Make(u => Scene.OnlyTaps(u) with { MaxHealth = 1 }, Striking(20, null, 1_000_000)));
                    scene.Fight.Figures[Scene.Hero].Late = late;
                    scene.Until(() => !scene.Unit.Alive, 1f / pictures);
                    Assert.AreEqual("Ko, hurt", Shown(scene), "and when he falls");
                }

            static string Shown(Scene scene) => scene.Now is { } now ? $"{now.Action}, {now.Sheet.Body[now.Sheet.BodyAt(now.SecondsAt(scene.Fight.Figures[Scene.Hero].Late))].Pose}" : "nothing";
        }

        /// <summary>A shield took all of it: nothing hurts.</summary>
        [Test]
        public void WhatTookNothingHurtsNobody()
        {
            var shield = new EffectConfig { Id = 950, Kind = EffectKind.Barrier, Target = EffectTarget.Self, Amount = 1_000_000_000, DurationTicks = SimInfo.Forever };
            var scene = new Scene(Scene.Make(u => Scene.OnlyTaps(u) with { Passives = new[] { shield } }, Striking(10, null)));
            var struck = false;
            scene.Fight.Ticked += () =>
            {
                for (var i = 0; i < scene.Fight.Events.Count; i++) struck |= scene.Fight.Events[i].Type == BattleEventType.Hit && scene.Fight.Events[i].Target == Scene.Hero;
            };
            scene.Until(() => struck);
            Assert.IsNull(scene.Now);
        }

        /// <summary>One use of a Skill whose sheet shows what it gives. Its last blow, and so the gift, falls on tick 90.</summary>
        private sealed class Gift
        {
            public EffectConfig[] Own = Array.Empty<EffectConfig>(), OnHit = Array.Empty<EffectConfig>(), Passives = Array.Empty<EffectConfig>();
            public Func<UnitConfig, UnitConfig>? Enemy;
            public long LastRateBp = 1;
            public int[] Enemies = { 1 };
            public Action<Scene> Before = _ => { };

            /// <summary>What must have happened in that tick, or in another one, or the case would prove nothing.</summary>
            public Func<BattleEvent, bool>? Told;
            public int ToldAt = 90;

            public Scene Scene()
            {
                var fight = Tests.Scene.Make(u => Tests.Scene.With(Tests.Scene.FromAfar(u), ActionSlot.Skill, a => a with
                {
                    Effects = Own,
                    EffectsAtTick = 33,
                    Hits = a.Hits.Select((h, i) => h with { RateBp = i == 0 ? 1 : LastRateBp, BreakDamage = 0, Effects = i == 0 ? Array.Empty<EffectConfig>() : OnHit }).ToArray(),
                }) with
                { Passives = Passives }, Enemy, Enemies, hasFriend: true);
                return new Scene(fight, WithGift);
            }

            public bool IsSeen(string where)
            {
                var scene = Scene();
                CollectionAssert.IsEmpty(scene.Said, where);
                scene.Until(() => scene.Fight.State.Tick == 56);
                Before(scene);
                scene.Tap(InputAction.Skill);
                scene.Fight.Pass(Picture);
                scene.Until(() => scene.Now?.Action == MotionAction.Skill);
                Assert.AreEqual(57, scene.Unit.Action.StartTick, where);
                var line = scene.Now!.Sheet.Effects.Single(e => e.Gives);
                var (seen, told) = (false, Told == null);
                scene.Fight.Ticked += () =>
                {
                    if (scene.Fight.State.Tick != ToldAt) return;
                    for (var i = 0; i < scene.Fight.Events.Count; i++) told |= Told != null && Told(scene.Fight.Events[i]);
                };
                for (var i = 0; i < 200; i++)
                {
                    foreach (var play in new[] { scene.Now, scene.Show.Leaving(Tests.Scene.Hero) })
                    {
                        if (play?.Action != MotionAction.Skill || !play.Shows(line, out _)) continue;
                        if (!seen) Assert.AreEqual(90, scene.Fight.State.Tick, $"{where}: it comes with the last blow");
                        seen = true;
                    }
                    scene.Fight.Pass(Picture);
                }
                Assert.IsTrue(told, $"{where}: the case itself did not happen");
                return seen;
            }
        }

        private static readonly MotionSheets WithGift = MotionSheets.Read(With(Scene.Json, "actions.skill.effects[0]", "{ 'at': 1.4, 'hit': 1, 'gives': true, 'what': 'aura', 'from': 'hero', 'layer': 'over', 'for': .4 }"), "u01");

        private static EffectConfig Brings(EffectKind kind, EffectTarget target, long amount = 1000, int ticks = 0, int chanceBp = SimInfo.FullBp) =>
            new EffectConfig { Id = 960 + (int)kind, Kind = kind, Target = target, Amount = amount, RateBp = amount, DurationTicks = ticks, ChanceBp = chanceBp };

        /// <summary>What an ability brings besides damage: seen with its last hit when somebody got it, whatever it is (R92).</summary>
        [Test]
        public void AGiftIsSeen()
        {
            Action<Scene> hurt = scene => scene.Unit.Health /= 2;
            var disease = Scene.Ailment(StatusKind.Disease, EffectTarget.Self, SimInfo.Forever);
            foreach (var (name, gift) in new (string, Gift)[]
            {
                ("an ailment", new Gift { OnHit = new[] { Scene.Ailment(StatusKind.Burn, EffectTarget.HitTarget, 60) } }),
                ("a buff", new Gift { Own = new[] { Brings(EffectKind.StatBuff, EffectTarget.Self, ticks: 60) } }),
                ("a shield", new Gift { Own = new[] { Brings(EffectKind.Barrier, EffectTarget.AllAllies, ticks: 60) } }),
                ("a cover", new Gift { Own = new[] { Brings(EffectKind.Cover, EffectTarget.OtherAllies, ticks: 60) } }),
                ("a taunt", new Gift { Own = new[] { Brings(EffectKind.Taunt, EffectTarget.Self, ticks: 60) } }),
                ("a heal", new Gift { Own = new[] { Brings(EffectKind.Heal, EffectTarget.AllAllies) }, Before = hurt }),
                ("a heal for the weakest", new Gift { Own = new[] { Brings(EffectKind.Heal, EffectTarget.LowestHealthAlly) }, Before = hurt }),
                ("a heal each second", new Gift { Own = new[] { Brings(EffectKind.Heal, EffectTarget.Self, ticks: 60) } }),
                ("a cleansing", new Gift { Own = new[] { Brings(EffectKind.Cleanse, EffectTarget.AllAllies) }, Passives = new[] { disease } }),
                ("gauge", new Gift { Own = new[] { Brings(EffectKind.GaugeGift, EffectTarget.AllAllies) } }),
                ("gauge each second", new Gift { Own = new[] { Brings(EffectKind.GaugePerSecond, EffectTarget.Self, ticks: 60) } }),
                ("a push", new Gift { OnHit = new[] { Brings(EffectKind.Push, EffectTarget.HitTarget) } }),
                ("break damage", new Gift { OnHit = new[] { Brings(EffectKind.BreakDamage, EffectTarget.HitTarget) }, Enemy = u => u with { Break = new BreakSpec { BarMax = 100_000 } } }),
                ("a revival", new Gift { Own = new[] { Brings(EffectKind.Revive, EffectTarget.AllAllies) }, Before = scene => scene.Fight.State.Units[1].Health = 0 }),
                ("the second of two", new Gift { Own = new[] { Brings(EffectKind.SpendHealth, EffectTarget.Self), Brings(EffectKind.Cleanse, EffectTarget.Self), Brings(EffectKind.GaugeGift, EffectTarget.Self) } }),
                ("he falls in the same tick", new Gift { OnHit = new[] { Scene.Ailment(StatusKind.Burn, EffectTarget.HitTarget, 60) }, Enemy = Striking(89, null, 1_000_000_000), Told = e => e.Type == BattleEventType.UnitDied && e.Target == Scene.Hero }),
            }) Assert.IsTrue(gift.IsSeen(name), name);

            // It runs already, and is only lengthened: the sim has no event for that.
            var scene = new Gift { Own = new[] { Brings(EffectKind.GaugePerSecond, EffectTarget.Self, ticks: 600) } }.Scene();
            for (var use = 0; use < 2; use++)
            {
                scene.Perform(InputAction.Skill, MotionAction.Skill);
                var line = scene.Now!.Sheet.Effects.Single(e => e.Gives);
                scene.Until(() => scene.Now!.Struck(1, 2));
                Assert.IsTrue(scene.Now!.Shows(line, out _), $"use {use}");
                scene.Until(() => scene.Now == null);
            }
        }

        /// <summary>The same things happen in that very tick, but not through this ability, or it changed nothing.</summary>
        [Test]
        public void NothingThatOnlyWouldHaveBeenGiven()
        {
            Action<Scene> hurt = scene => scene.Unit.Health /= 2;
            var older = Brings(EffectKind.Heal, EffectTarget.Self, 5, SimInfo.Forever);
            var never = Brings(EffectKind.StatBuff, EffectTarget.Self, ticks: 60, chanceBp: 0);
            var disease = Scene.Ailment(StatusKind.Disease, EffectTarget.Self, SimInfo.Forever);
            Func<BattleEvent, bool> cleansed = e => e.Type == BattleEventType.StatusEnded;
            foreach (var (name, gift) in new (string, Gift)[]
            {
                ("a burn that is resisted", new Gift { OnHit = new[] { Scene.Ailment(StatusKind.Burn, EffectTarget.HitTarget, 60, 0) }, Told = e => e.Type == BattleEventType.StatusResisted }),
                ("an older heal pays", new Gift { Own = new[] { never }, Passives = new[] { older }, Before = hurt, Told = e => e.Type == BattleEventType.Healed && e.Amount > 0 }),
                ("he is whole, is struck, and an older heal pays", new Gift { Own = new[] { Brings(EffectKind.Heal, EffectTarget.Self) }, Passives = new[] { older }, Enemy = Striking(89, null), Told = e => e.Type == BattleEventType.Healed && e.Amount > 0 }),
                ("the weakest is whole, and an older heal pays", new Gift { Own = new[] { Brings(EffectKind.Heal, EffectTarget.LowestHealthAlly) }, Passives = new[] { older with { Target = EffectTarget.OtherAllies }, older }, Enemy = Striking(89, null), Told = e => e.Type == BattleEventType.Healed && e.Amount > 0 }),
                ("stunned before, and an older heal pays", new Gift { Own = new[] { Brings(EffectKind.Heal, EffectTarget.Self) }, Passives = new[] { older }, Before = hurt, Enemy = Striking(87, Scene.Ailment(StatusKind.Faint, EffectTarget.HitTarget, 90)), Told = e => e.Type == BattleEventType.Healed && e.Amount > 0 }),
                ("a full gauge", new Gift { Own = new[] { Brings(EffectKind.GaugeGift, EffectTarget.Self) }, Before = scene => scene.Unit.Gauge.Milli = scene.Unit.Gauge.MaxMilli }),
                ("nothing to cleanse", new Gift { Own = new[] { Brings(EffectKind.Cleanse, EffectTarget.AllAllies) } }),
                ("an ailment that is over by itself", new Gift { Own = new[] { Brings(EffectKind.Cleanse, EffectTarget.Self, chanceBp: 0) }, Passives = new[] { disease with { DurationTicks = 90 } }, Told = cleansed }),
                ("he falls, and his ailment ends", new Gift { Own = new[] { Brings(EffectKind.Cleanse, EffectTarget.Self, chanceBp: 0) }, Passives = new[] { disease with { DurationTicks = 900 } }, Enemy = Striking(89, null, 1_000_000_000), Told = cleansed }),
                ("the enemy cleanses himself", new Gift { Own = new[] { Brings(EffectKind.Cleanse, EffectTarget.Self) }, Enemy = u => Striking(89, Brings(EffectKind.Cleanse, EffectTarget.Self))(u) with { Passives = new[] { disease } }, Told = cleansed }),
                ("somebody else cleanses him a little later", new Gift { Own = new[] { Brings(EffectKind.Cleanse, EffectTarget.Self, chanceBp: 0) }, Passives = new[] { disease }, Enemy = Striking(94, Brings(EffectKind.Cleanse, EffectTarget.HitTarget)), Told = cleansed, ToldAt = 95 }),
                ("only for another element", new Gift { Own = new[] { Brings(EffectKind.Cleanse, EffectTarget.Self) with { OnlyElement = Element.Water } }, Passives = new[] { disease }, Enemy = Striking(89, Brings(EffectKind.Cleanse, EffectTarget.HitTarget)), Told = cleansed }),
                ("only for another race", new Gift { Own = new[] { Brings(EffectKind.Cleanse, EffectTarget.Self) with { OnlyRace = Race.God } }, Passives = new[] { disease }, Enemy = Striking(89, Brings(EffectKind.Cleanse, EffectTarget.HitTarget)), Told = cleansed }),
                ("the enemy strengthens himself", new Gift { Own = new[] { Brings(EffectKind.StatBuff, EffectTarget.AllEnemies, ticks: 60, chanceBp: 0) }, Enemy = Striking(89, Brings(EffectKind.StatBuff, EffectTarget.Self, ticks: 60)), Told = e => e.Type == BattleEventType.BuffStarted }),
                ("the next battle brings it", new Gift { OnHit = new[] { disease with { Target = EffectTarget.HitTarget } }, Passives = new[] { disease with { Target = EffectTarget.AllEnemies } }, Enemies = new[] { 1, 1 }, Enemy = u => u with { MaxHealth = 1000 }, LastRateBp = 1_000_000_000, Told = e => e.Type == BattleEventType.StatusLanded }),
            }) Assert.IsFalse(gift.IsSeen(name), name);
        }

        /// <summary>Where nobody could say whether it came, it is said before the fight, and the ability has no sheet.</summary>
        [Test]
        public void GiftsThatNobodyCouldTell()
        {
            foreach (var (says, gift) in new (string, Gift)[]
            {
                ("brings nothing besides damage", new Gift()),
                ("brings nothing besides damage", new Gift { Own = new[] { Brings(EffectKind.SpendHealth, EffectTarget.Self) } }),
                ("a shorter cooldown", new Gift { Own = new[] { Brings(EffectKind.CooldownCut, EffectTarget.Self), Brings(EffectKind.GaugeGift, EffectTarget.Self) } }),
                ("items that are ready again", new Gift { Own = new[] { Brings(EffectKind.ItemsReady, EffectTarget.Self) } }),
                ("gauge for the weakest", new Gift { Own = new[] { Brings(EffectKind.GaugeGift, EffectTarget.LowestHealthAlly) } }),
                ("without an end", new Gift { Own = new[] { Brings(EffectKind.GaugePerSecond, EffectTarget.Self, ticks: SimInfo.Forever) } }),
                ("without an end", new Gift { Own = new[] { Brings(EffectKind.Heal, EffectTarget.Self, ticks: SimInfo.Forever) } }),
                ("comes only sometimes", new Gift { Own = new[] { Brings(EffectKind.Heal, EffectTarget.Self, chanceBp: 9999) } }),
                ("comes only sometimes", new Gift { OnHit = new[] { Brings(EffectKind.GaugeGift, EffectTarget.HitTarget, chanceBp: 9999) } }),
                ("two heals at once", new Gift { Own = new[] { Brings(EffectKind.Heal, EffectTarget.LowestHealthAlly), Brings(EffectKind.Heal, EffectTarget.Self) } }),
            }) StringAssert.Contains(says, gift.Scene().Said.Single());

            foreach (var kind in new[] { EffectKind.BreakDamage, EffectKind.BreakBarCut }) StringAssert.Contains("break damage beside that of the hit", Said(a => a with { Effects = new[] { Brings(kind, EffectTarget.AllEnemies) }, EffectsAtTick = 33, Hits = a.Hits.Select(h => h with { BreakDamage = 5 }).ToArray() }));
            var burn = new[] { Scene.Ailment(StatusKind.Burn, EffectTarget.HitTarget, 60) };
            StringAssert.Contains("tick 33, and the sim brings it at tick 9", Said(a => a with { Hits = a.Hits.Select((h, i) => h with { Effects = i == 0 ? burn : Array.Empty<EffectConfig>() }).ToArray(), Effects = Array.Empty<EffectConfig>() }));
            StringAssert.Contains("tick 33, and the sim brings it at tick 9", Said(a => a with { Effects = burn, EffectsAtTick = 9 }));

            static string Said(Func<ActionConfig, ActionConfig> change) => new Scene(Scene.Make(u => Scene.With(u, ActionSlot.Skill, change)), WithGift).Said.Single();
        }

        /// <summary>u01 with Arts that strike nobody, as another hero has them: one thing for somebody, 19 ticks after the start.</summary>
        private static GameConfig PureArts(string target) => Scene.WithHits(row =>
        {
            if ((string)row["id"]! != "u01_arts") return;
            foreach (var name in new[] { "element", "damageType", "powerBp", "breakValue", "area", "hits" }) row.Remove(name);
            row["durationTicks"] = 38;
            row["effects"] = new JArray(new JObject { ["effect"] = target == "hit" ? "u04_crack" : "u06_bonfire", ["chanceBp"] = 10000, ["target"] = target });
        });

        /// <summary>The sheet for it: an aura that shows the gift and begins .05 s before it, and dust that waits for nothing.</summary>
        private static string Giving(double at) => With(Scene.Json, "actions.arts", new JObject
        {
            ["for"] = "u01_arts",
            ["length"] = 2,
            ["start"] = 0,
            ["tail"] = 1.2,
            ["hits"] = new JArray(),
            ["gives"] = at,
            ["body"] = new JArray(new JObject { ["at"] = 0, ["pose"] = "idle" }),
            ["effects"] = new JArray(
                new JObject { ["at"] = at - .05, ["gives"] = true, ["what"] = "aura", ["from"] = "hero", ["layer"] = "over", ["for"] = .5 },
                new JObject { ["at"] = .2, ["what"] = "dust", ["from"] = "hero", ["layer"] = "over", ["for"] = .5 }),
        }.ToString());

        /// <summary>The moment of the gift lies on the tick of the sim, as a single hit would.</summary>
        [Test]
        public void AnAbilityWithoutHits()
        {
            var sheets = MotionSheets.Read(Giving(.7), "u01");
            foreach (var target in new[] { "allies", "hit" })
            {
                var config = PureArts(target);
                var scene = Fresh(config);
                CollectionAssert.IsEmpty(scene.Said);
                scene.Perform(InputAction.Arts, MotionAction.Arts);
                var sheet = scene.Now!.Sheet;
                Assert.AreEqual(.7, sheet.Gives);
                var (aura, dust, had) = (sheet.Effects[0], sheet.Effects[1], false);
                for (var last = -1.0; scene.Now?.Action == MotionAction.Arts; scene.Fight.Pass(Picture))
                {
                    var gone = scene.Fight.State.Tick - scene.Unit.Action.StartTick + Math.Min(.999, (double)scene.Fight.Clock.Blend);
                    Assert.AreEqual(gone < 19 ? gone / 19 * .7 : .7 + ((gone - 19) / 30), scene.Now.Seconds, 1e-5, $"{target}, {gone} ticks");
                    Assert.Greater(scene.Now.Seconds, last);
                    last = scene.Now.Seconds;
                    Assert.AreEqual(last >= .7 && last < 1.15, scene.Now.Shows(aura, out var age), $"{target}: it waits for the gift, at {last}");
                    Assert.AreEqual(last - .65, age, 1e-5, "and is that old already");
                    Assert.AreEqual(last >= .2 && last < .7, scene.Now.Shows(dust, out _), "this one goes by its time alone");
                    had |= last >= .7;
                }
                Assert.IsTrue(had);
            }

            // Nobody got anything, or he was stunned before.
            Assert.IsFalse(Ever(u => Scene.With(Scene.FromAfar(u), ActionSlot.Arts, a => a with { Effects = a.Effects.Select(e => e with { ChanceBp = 0 }).ToArray() }), null));
            Assert.IsFalse(Ever(Scene.FromAfar, Striking(14, Scene.Ailment(StatusKind.Faint, EffectTarget.HitTarget, 90))));
            Assert.IsTrue(Ever(Scene.FromAfar, Striking(24, Scene.Ailment(StatusKind.Faint, EffectTarget.HitTarget, 90))), "stunned after it");

            // The server is late: it stands just before the gift, for that may still not come.
            var source = new Told();
            var late = new Scene(Scene.Make(Scene.FromAfar, source: source, config: PureArts("allies")), sheets, PureArts("allies"));
            source.Tick = 3;
            source.Taps.Add(new BattleInput(4, 0, 0, InputAction.Arts));
            for (; source.Tick < 4 + 18; source.Tick++) late.Pictures(3);
            late.Pictures(300);
            Assert.AreEqual(4, late.Unit.Action.StartTick);
            Assert.That(late.Now!.Seconds, Is.InRange(.66, .69999));

            Scene Fresh(GameConfig config, Func<UnitConfig, UnitConfig>? hero = null, Func<UnitConfig, UnitConfig>? enemy = null) => new Scene(Scene.Make(hero ?? Scene.FromAfar, enemy, config: config), sheets, config);
            bool Ever(Func<UnitConfig, UnitConfig> hero, Func<UnitConfig, UnitConfig>? enemy)
            {
                var scene = Fresh(PureArts("allies"), hero, enemy);
                scene.Tap(InputAction.Arts);
                scene.Until(() => scene.Now != null);
                var (play, seen) = (scene.Now!, false);
                Assert.AreEqual(MotionAction.Arts, play.Action);
                for (var i = 0; i < 60; i++)
                {
                    seen |= (scene.Now == play || scene.Show.Leaving(Scene.Hero) == play) && play.Action == MotionAction.Arts && play.Shows(play.Sheet.Effects[0], out _);
                    scene.Fight.Pass(Picture);
                }
                return seen;
            }
        }

        /// <summary>A SheetPlay is used again. What was struck the time before is forgotten.</summary>
        [Test]
        public void EachUseBeginsAnew()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps));
            var plays = new List<SheetPlay>();
            for (var use = 0; use < 4; use++)
            {
                scene.Perform(InputAction.Skill, MotionAction.Skill);
                var play = scene.Now!;
                Assert.IsFalse(play.Struck(0, Scene.Enemy) || play.Struck(1, Scene.Enemy), $"use {use}");
                Assert.IsTrue(!play.IsLeaving && !play.IsFinished && play.Strength == 1);
                scene.Until(() => play.Struck(1, Scene.Enemy));
                plays.Add(play);
                scene.Until(() => scene.Now == null);
            }
            Assert.Less(plays.Distinct().Count(), 4, "one was used again, or this proves nothing");
        }

        /// <summary>As in Impact: whoever loses nothing by it shows nothing.</summary>
        [Test]
        public void AnImmuneOneShowsNothing()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, unit => unit with { Break = new BreakSpec { BarMax = 1_000_000_000, DamageOnlyWhileBroken = true } }));
            var immune = 0;
            scene.Fight.Ticked += () =>
            {
                for (var i = 0; i < scene.Fight.Events.Count; i++)
                    if (scene.Fight.Events[i].Type == BattleEventType.Hit && (scene.Fight.Events[i].Flags & HitFlags.Immune) != 0) immune++;
            };
            scene.Perform(InputAction.Skill, MotionAction.Skill);
            for (; scene.Now?.Action == MotionAction.Skill; scene.Fight.Pass(Picture))
            {
                Assert.IsFalse(scene.Now.Struck(0, Scene.Enemy) || scene.Now.Struck(1, Scene.Enemy));
                Assert.IsEmpty(Scene.Seen(scene.Now).Where(l => l.Hit >= 0));
            }
            Assert.AreEqual(2, immune);
        }

        /// <summary>He falls in the very tick of his own blow: it struck, and its light burns out with the rest.</summary>
        [Test]
        public void HisLastBlow()
        {
            var scene = new Scene(Scene.Make(u => Scene.FromAfar(u) with { MaxHealth = 1 }, Striking(31, null, 1_000_000), hasFriend: true));
            scene.Tap(InputAction.Arts); // hit 0 on tick 31 after it begins, and both begin at once
            scene.Until(() => scene.Now != null);
            var play = scene.Now!;
            scene.Until(() => !scene.Unit.Alive);
            Assert.AreEqual(scene.Unit.Action.StartTick + 31, scene.Fight.State.Tick, "in that tick");
            Assert.AreSame(play, scene.Show.Leaving(Scene.Hero));
            Assert.IsTrue(play.Struck(0, 2) && !play.Struck(1, 2), "2: there is a friend");
            Assert.IsNotEmpty(Scene.Seen(play).Where(l => l.Hit == 0));
        }

        /// <summary>The one it was aimed at was missed: then the first of those who were struck.</summary>
        [Test]
        public void SeveralAreStruckButNotTheTarget()
        {
            var fight = Scene.Make(u => Scene.With(Scene.OnlyTaps(u), ActionSlot.Skill, a => a with { Area = new AreaSpec { Shape = AreaShape.All } }) with { Passives = new[] { Scene.Ailment(StatusKind.Blind, EffectTarget.Self, SimInfo.Forever) } },
                enemies: new[] { 4 }, rules: r => r with { Status = Missing(r.Status) });
            var scene = new Scene(fight);
            var struck = new List<(int Hit, int Who)>();
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                    if (fight.Events[i].Type == BattleEventType.Hit && fight.Events[i].Flags != HitFlags.Missed && (fight.Events[i].Flags & HitFlags.Missed) == 0) struck.Add((fight.Events[i].HitIndex, fight.Events[i].Target));
            };
            var looked = 0;
            for (var use = 0; use < 12; use++)
            {
                scene.Until(() => scene.Now == null);
                struck.Clear();
                scene.Perform(InputAction.Skill, MotionAction.Skill);
                scene.Until(() => fight.State.Tick >= scene.Unit.Action.StartTick + 33);
                for (var hit = 0; hit < 2; hit++)
                {
                    var those = struck.Where(s => s.Hit == hit).Select(s => s.Who).ToArray();
                    var line = scene.Now!.Sheet.Effects.First(e => e.Hit == hit);
                    var expected = those.Contains(scene.Now.Target) ? scene.Now.Target : those.Length > 0 ? those[0] : -1;
                    Assert.AreEqual(expected, scene.Now.TargetOf(line), $"use {use}, hit {hit}: struck were {string.Join(", ", those)}");
                    if (those.Length > 1 && !those.Contains(scene.Now.Target)) looked++;
                }
            }
            Assert.Greater(looked, 0, "it happened that several were struck and the target was not");
        }

        /// <summary>Far behind the server after the last blow: the tail is as far as the fight, not as far as the pictures.</summary>
        [Test]
        public void SkippedInTheTail()
        {
            var source = new Told();
            var scene = new Scene(Scene.Make(Scene.FromAfar, source: source));
            source.Tick = 3;
            source.Taps.Add(new BattleInput(4, 0, 0, InputAction.Arts));
            for (; source.Tick < 4 + 66; source.Tick++) scene.Pictures(3);
            Assert.IsTrue(scene.Now!.Struck(6, Scene.Enemy));
            source.Tick = 4 + 66 + 30;
            scene.Fight.Pass(Picture);
            Assert.AreEqual(4 + 96, scene.Fight.State.Tick, "it skipped");
            Assert.AreEqual(scene.Now!.Sheet.Hits[6] + ((31 + Math.Min(.999, scene.Fight.Clock.Blend)) / 30), scene.Now.Seconds, 1e-5);
        }

        /// <summary>Enemies may have sheets too (T-163). They play theirs, and no victory.</summary>
        [Test]
        public void AnEnemyWithSheets()
        {
            var scene = new Scene(Scene.Make(Scene.OnlyTaps, unit => unit with { MaxHealth = 10_000 }, new[] { 2 }), ofEnemies: Scene.Sheets);
            CollectionAssert.IsEmpty(scene.Said);
            var flinched = false;
            for (var i = 0; !scene.Fight.IsOver && i < 20_000; i++)
            {
                if (scene.Now == null) scene.Tap(InputAction.Skill);
                scene.Fight.Pass(Picture);
                foreach (var enemy in new[] { 1, 2 })
                {
                    flinched |= scene.Show.Of(enemy)?.Action == MotionAction.Hit;
                    Assert.AreEqual(!scene.Fight.Figures[enemy].Unit.Alive, scene.Show.Of(enemy)?.Action == MotionAction.Ko);
                }
            }
            Assert.IsTrue(flinched && scene.Fight.State.Outcome == BattleOutcome.Victory);
            scene.Pictures(300);
            Assert.AreEqual((MotionAction.Victory, MotionAction.Ko, MotionAction.Ko), (scene.Now!.Action, scene.Show.Of(1)!.Action, scene.Show.Of(2)!.Action));

            // Without a sheet for the fall there is none, and surely not that of the victory.
            scene = new Scene(Scene.Make(Scene.OnlyTaps, unit => unit with { MaxHealth = 1 }), ofEnemies: MotionSheets.Read(With(Scene.Json, "actions.ko", null), "u01"));
            scene.Tap(InputAction.Skill);
            scene.Until(() => scene.Fight.IsOver);
            scene.Pictures(60);
            Assert.IsNull(scene.Show.Of(Scene.Enemy));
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

        [Test]
        public void WrongSheets()
        {
            // The packer reads the same list, and never writes any of it.
            foreach (var one in JArray.Parse(File.ReadAllText(Scene.InRepo("client/Assets/Game/Motion/Tests/Sheets~/broken.json"))))
                Refused(With(Scene.Json, (string)one["path"]!, one["value"]?.ToString(Newtonsoft.Json.Formatting.None)), (string)one["says"]!);
            Refused("{ \"unit\": ", "is not JSON");

            // The same for one without hits, which u01 does not have.
            var gift = Giving(.7);
            MotionSheets.Read(gift, "u01");
            foreach (var (path, value, says) in new[]
            {
                ("actions.arts.gives", "'soon'", "'gives' must be a number"),
                ("actions.arts.gives", "-.1", "'gives' is -0.1, and must be 0 or more"),
                ("actions.arts.gives", "2.1", "'gives' is 2.1, and the sheet ends at 2"),
                ("actions.arts.tail", ".6", "then the last hit or 'gives'"),
                ("actions.arts.effects[0].at", ".62", "it begins more than 0.07 s before the ability gives, at 0.7"),
                ("actions.arts.effects[0].for", ".05", "the aura at 0.65 waits for what comes at 0.7 and is over before it"),
                ("actions.arts.effects[0].hit", "0", "it waits for hit 0, and there are 0"),
            }) Refused(With(gift, path, value), says);
            foreach (var (path, value) in new[] { ("actions.arts.effects[0].at", ".63"), ("actions.arts.effects[0].at", "1"), ("actions.arts.gives", "0.7"), ("actions.arts.tail", ".7") }) MotionSheets.Read(With(gift, path, value), "u01");

            static void Refused(string text, string says)
            {
                var fault = Assert.Throws<FormatException>(() => MotionSheets.Read(text, "u01"), says);
                StringAssert.Contains(says, fault!.Message);
                StringAssert.StartsWith("u01/motion.json", fault.Message, "the place comes first");
            }

            // Against the config.
            CollectionAssert.IsEmpty(Scene.Sheets.FaultsAgainst(Scene.Config));
            var pure = MotionSheets.Read(gift, "u01");
            CollectionAssert.IsEmpty(pure.FaultsAgainst(PureArts("allies")));
            CollectionAssert.IsEmpty(pure.FaultsAgainst(PureArts("hit")), "the sim makes a blow without power of it");
            StringAssert.Contains("arts: the sheet has 0 hits, and in the config 'u01_arts' has 7", pure.FaultsAgainst(Scene.Config).Single());
            StringAssert.Contains("arts: the sheet has 7 hits, and in the config 'u01_arts' has 0", Scene.Sheets.FaultsAgainst(PureArts("allies")).Single());
            StringAssert.Contains("from the start to the moment at which it gives the sheet takes 1.1 s and the sim 0.633 s. It would run too fast: 1.737 times", MotionSheets.Read(Giving(1.1), "u01").FaultsAgainst(PureArts("allies")).Single());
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
            scene = new Scene(Scene.Make(Scene.OnlyTaps), other);
            StringAssert.Contains("skill: it is for 'u02_skill', and in the config u01 has 'u01_skill' there", scene.Said.Single());
            scene.Tap(InputAction.Skill);
            scene.Until(() => scene.Unit.Action.Phase == ActionPhase.Performing);
            Assert.IsNull(scene.Now);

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
            // A collection in the background takes the rest of a thread's block of memory away, and the counter then calls that made: up to 8 KB of nothing,
            // now and then. So none runs beside this. Unity's Mono has no such thing.
            var isMono = Type.GetType("Mono.Runtime") != null;
            if (isMono)
            {
                LookingAndFollowing();
                return;
            }
            var mode = GCSettings.LatencyMode;
            GCSettings.LatencyMode = GCLatencyMode.Batch;
            GC.Collect(); // waits for one that an earlier test began. Else it ends in here: 120 of 400 runs then counted 4 to 7 KB, with this none
            try { LookingAndFollowing(); }
            finally { GCSettings.LatencyMode = mode; }
        }

        private static void LookingAndFollowing()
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
            Assert.AreEqual(0, Following(fight => new MotionShow(fight, Scene.Config, id => id == "u01" ? WithGift : null, _ => { })), "bytes for following the fight");
            // Unity's Mono counts in large steps, so there this says nothing. dotnet runs it for each change.
            if (Type.GetType("Mono.Runtime") == null) Assert.Greater(Following(fight => fight.Ticked += () => GC.KeepAlive(new object())), 10_000, "and it would find one small object in each tick");

            static long Following(Action<Fight> listens)
            {
                var fight = Scene.Make(u => Scene.With(u, ActionSlot.Skill, a => a with { EffectsAtTick = 33 }), Striking(40, null));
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
