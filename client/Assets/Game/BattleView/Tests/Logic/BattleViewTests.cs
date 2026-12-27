using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Game.Config;
using Game.Sim;
using Game.Strings;
using NUnit.Framework;

namespace Game.BattleView.Tests
{
    /// <summary>The fight on the screen, without a screen. The same file runs in dotnet and in Unity, on the shipped config.</summary>
    public sealed class BattleViewTests
    {
        private const float Picture = 1f / 60;
        private const int LongestTicks = 600 * SimInfo.TicksPerSecond;

        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(InRepo("config"))));

        /// <summary>Spec 15.5, WCAG 2.3.1.</summary>
        [Test]
        public void OneGuardForAllLightOnARealClock()
        {
            foreach (var how in new[] { "1x", "2x", "held" })
            {
                // Each kind alone: together the small ones take the places that a large one needs.
                int In10Seconds(Func<FlashGuard, bool> ask)
                {
                    var fight = Start(1);
                    if (how == "2x") fight.Clock.NextSpeed();
                    fight.Clock.Set(Hold.Player, how == "held");
                    var count = 0;
                    for (var i = 0; i < 60 * 10; i++)
                    {
                        fight.Pass(Picture);
                        if (ask(fight.Flashes)) count++;
                    }
                    return count;
                }
                Assert.That(In10Seconds(guard => guard.Ask()), Is.InRange(27, 30), how + ": three in each second, however fast the fight is");
                Assert.That(In10Seconds(guard => guard.AskWhole(.1f, 0)), Is.InRange(18, 20), how + ": two over a large part of the glass");
            }

            var one = Start(1).Flashes;
            Assert.IsTrue(one.Ask(1));
            Assert.IsFalse(one.Ask(1), "what counts less leaves room");
            Assert.IsTrue(one.Ask(2) && one.Ask() && !one.Ask());
            one = Start(1).Flashes;
            one.Change(); // a cut-in has come
            Assert.IsFalse(one.AskWhole(.1f, 2));
            Assert.IsTrue(one.AskWhole(.1f, 1), "and it can still go");
            one.Change();
            Assert.IsFalse(one.HasRoom(1) || one.AskWhole(.1f, 0), "coming and going was one of the two");
            Assert.IsTrue(one.Ask(), "a small light is no large one");
            one.Allow(9, 9);
            Assert.AreEqual((3, 2), (one.PerSecond, one.WholePerSecond), "the config may only ask for less");
            one.Allow(1, 1);
            Assert.IsFalse(one.Ask());
            Assert.AreEqual((1, 1), (one.PerSecond, one.WholePerSecond));
        }

        [Test]
        public void TheTestFightIsAWholeFight()
        {
            var fight = Start(1);
            Assert.AreEqual(4, fight.State.PlayerCount);
            Assert.AreEqual(3, fight.State.WaveCount);
            Assert.AreEqual(1, fight.Figures.Count(f => f.IsGiant));
            Assert.AreEqual("u01", fight.Figures[0].Id);
            Assert.AreEqual("en_fire_giant_advanced", fight.Figures.Single(f => f.IsGiant).Id);
            foreach (var figure in fight.Figures.Take(4)) Assert.IsNotNull(figure.Unit.Config.ActionIn(ActionSlot.Equip3), figure.Id + " wears three items");
            foreach (var unit in FightOrder.Test(Shipped.Value, 1).Party)
            {
                var worn = unit.Equipment.Select(id => Shipped.Value.Tables.EquipmentTable.FindById(id!).Stats).ToArray();
                var own = Shipped.Value.Tables.UnitTable.FindById(unit.UnitId).Stats90;
                // One by one: a tuple of int never equals a tuple of long. Only NUnit in dotnet looks into them, Unity's older one (3.5) does not.
                Assert.AreEqual(own.Hp + worn.Sum(w => w.Hp), unit.MaxHealth, unit.UnitId);
                Assert.AreEqual(own.Atk + worn.Sum(w => w.Atk), unit.Attack, unit.UnitId);
                Assert.AreEqual(own.Def + worn.Sum(w => w.Def), unit.Defense, unit.UnitId);
            }
            PlayToTheEnd(fight);
            Assert.AreEqual(BattleOutcome.Victory, fight.State.Outcome, "somebody who looks for the first time should see it won");
            Assert.AreEqual(2, fight.State.Wave);
            for (ulong seed = 2; seed < 12; seed++)
            {
                var other = Start(seed);
                PlayToTheEnd(other);
                Assert.IsTrue(other.IsOver, "seed {0}", seed);
            }
        }

        /// <summary>What Unity draws for people: once with the party on its way in, once with everybody there and somebody being hit.</summary>
        [Test]
        public void ThePicturesShowSomething()
        {
            var opening = FightOrder.Test(Shipped.Value, FightPictures.Seed).Start(Shipped.Value);
            FightPictures.Stop(opening, FightPictures.Opening);
            Assert.AreEqual(MomentKind.Opening, opening.Moment.Kind);
            Assert.IsTrue(opening.Figures.Take(4).Any(f => f.ArrivalAt(opening.Clock.Time) is var a && a > 0 && a < 1), "somebody is just coming");
            var middle = FightOrder.Test(Shipped.Value, FightPictures.Seed).Start(Shipped.Value);
            FightPictures.Stop(middle, FightPictures.Middle);
            var time = middle.Clock.Time;
            Assert.AreEqual((MomentKind.None, false), (middle.Moment.Kind, middle.IsOver));
            Assert.IsTrue(middle.Strikes.Any(s => time - s.Since < 7), "a hit is to be seen for 7 ticks");
            Assert.IsTrue(middle.Figures.Take(4).All(f => f.OpacityAt(time) > 0) && middle.Figures.Any(f => f.IsEnemy && f.Unit.Alive && f.OpacityAt(time) == 1), "both sides are there");
            middle.Pass(1);
            Assert.AreEqual(time, middle.Clock.Time, "it stands still for the picture");
        }

        /// <summary>Whatever the screen does, the sim is played as if nobody looked, and no code here touches a number of the fight.</summary>
        [Test]
        public void NoGameRules()
        {
            var fight = Start(7);
            var alone = Alone(fight);
            var ticks = 0;
            fight.Ticked += () =>
            {
                ticks++;
                alone.Step();
                Assert.AreEqual(alone.StateHash(), fight.Hash, "tick {0}", ticks);
                Assert.AreEqual(alone.Events.Count, fight.Events.Count);
                for (var i = 0; i < alone.Events.Count; i++) Assert.AreEqual(alone.Events[i].ToString(), fight.Events[i].ToString());
                foreach (var figure in fight.Figures)
                {
                    var unit = alone.State.Units[figure.Unit.Index];
                    Assert.AreEqual(unit.Health / (float)unit.MaxHealth, figure.HealthShare, 0.0001f);
                    Assert.AreEqual(unit.Movement.X, figure.XAt(1));
                    Assert.AreEqual(unit.Movement.Y, figure.DepthAt(1));
                }
            };
            PlayToTheEnd(fight);
            Assert.AreEqual(fight.State.Tick, ticks);

            // Nothing here changes a unit, works out damage or rolls dice. The test fight fills in the setup, that is all it may.
            var forbidden = new Regex(@"DamageModule|DamageRules|IDamage|BattleModules|BattleContext|LoseHealth|RateBp|Pcg32|\bRng\b|new Random|\.(Health|MaxHealth|Alive|Present|Milli|Bar|X|Y|Tick)\s*([-+*/]?=(?!=)|\+\+|--)");
            var folder = Path.GetFullPath(Path.Combine(Here(), "../.."));
            var files = Directory.GetFiles(folder, "*.cs", SearchOption.AllDirectories).Where(f => !f.StartsWith(Path.Combine(folder, "Tests"), StringComparison.Ordinal)).ToArray();
            Assert.Greater(files.Length, 5);
            foreach (var file in files) Assert.IsEmpty(forbidden.Matches(File.ReadAllText(file)).Cast<Match>().Select(m => m.Value), file);
            foreach (var wrong in new[] { "unit.Health -= 3;", "unit.Health = 0;", "a.Rng.Crit", "x.LoseHealth(3)", "unit.Movement.X++" }) Assert.IsTrue(forbidden.IsMatch(wrong), wrong);
            foreach (var right in new[] { "unit.Health == 0", "unit.Movement.X, 3", "!unit.Alive" }) Assert.IsFalse(forbidden.IsMatch(right), right);
        }

        [TestCase(1, 1)]
        [TestCase(1, 2)]
        [TestCase(5, 1)]
        public void Interpolates(int seed, int speed)
        {
            var fight = Start((ulong)seed);
            if (speed == 2) fight.Clock.NextSpeed();
            var tickOf = speed * Picture * SimInfo.TicksPerSecond;
            var before = fight.Figures.Select(f => (f.XAt(0), f.DepthAt(0), Shown: false)).ToArray();
            var most = new Dictionary<int, float>();
            var ticked = new List<(float, float)[]>();
            fight.Ticked += () => ticked.Add(fight.Figures.Select(f => (f.XAt(1) - f.XAt(0), f.DepthAt(1) - f.DepthAt(0))).ToArray());
            ticked.Add(new (float, float)[before.Length]);
            var halfWays = 0;
            for (var picture = 0; !fight.IsOver && picture < LongestTicks * 2; picture++)
            {
                fight.Pass(Picture);
                Assert.IsTrue(fight.Clock.Blend >= 0 && fight.Clock.Blend <= 1);
                for (var i = 0; i < before.Length; i++)
                {
                    var figure = fight.Figures[i];
                    var (x, depth) = (figure.XAt(fight.Clock.Blend), figure.DepthAt(fight.Clock.Blend));
                    var shown = figure.OpacityAt(fight.Clock.Time) > 0;
                    if (shown && before[i].Shown)
                    {
                        // A picture shows at most its share of what the sim moved in the ticks it lies between: no jump.
                        var last = ticked.Skip(Math.Max(0, ticked.Count - speed - 1)).ToArray();
                        var mayX = tickOf * last.Max(t => Math.Abs(t[i].Item1));
                        var mayDepth = tickOf * last.Max(t => Math.Abs(t[i].Item2));
                        Assert.LessOrEqual(Math.Abs(x - before[i].Item1), mayX + 0.6f, "{0} at tick {1}", figure.Id, fight.State.Tick);
                        Assert.LessOrEqual(Math.Abs(depth - before[i].Item2), mayDepth + 0.6f, "{0} at tick {1}", figure.Id, fight.State.Tick);
                        if (x != before[i].Item1 && x != figure.XAt(0) && x != figure.XAt(1)) halfWays++;
                    }
                    before[i] = (x, depth, shown);
                }
            }
            if (speed == 1) Assert.Greater(halfWays, 100, "between two ticks a walking figure stands in between");
        }

        /// <summary>The first tick waits for a whole one, and pictures of any length add up to the same ticks.</summary>
        [Test]
        public void ThirtyTicksASecondWhateverThePhoneManages()
        {
            foreach (var pictures in new[] { 24, 30, 45, 60, 120 })
            {
                var fight = Start(3);
                for (var i = 0; i < pictures * 4; i++) Tick(fight, 1f / pictures);
                Assert.That(fight.State.Tick, Is.InRange(119, 120), "{0} pictures a second", pictures);
            }
            var late = Start(3);
            late.Pass(5);
            Assert.AreEqual(3, late.State.Tick, "after a hiccup of five seconds the fight does not jump ahead");
            late.Pass(float.NaN);
            late.Pass(-1);
            Assert.AreEqual(3, late.State.Tick);
        }

        [Test]
        public void SameHashAsHeadless()
        {
            foreach (var seed in new ulong[] { 1, 20261225, 77 })
            {
                var fight = Start(seed);
                var dice = new Random((int)seed);
                // A bad phone and a restless player: uneven pictures, speed, holds, and taps at any moment, good and bad.
                var pressed = new List<(int, int, InputAction, int)>();
                void Press(BattleInput input)
                {
                    fight.Press(input);
                    if (input.Action != InputAction.Continue) pressed.Add(Tap(input));
                }
                var pictures = 0;
                while (!fight.IsOver && pictures++ < LongestTicks * 4)
                {
                    if (dice.Next(40) == 0) fight.Clock.NextSpeed();
                    if (dice.Next(60) == 0) fight.Clock.Set((Hold)(1 << dice.Next(3)), true);
                    if (dice.Next(8) == 0) foreach (var why in new[] { Hold.Player, Hold.Reading, Hold.CutIn }) fight.Clock.Set(why, false);
                    if (dice.Next(6) == 0) Press(new BattleInput(dice.Next(9999), 0, dice.Next(4), (InputAction)dice.Next(7), dice.Next(-1, 4)));
                    if (dice.Next(200) == 0) Press(BattleInput.SetAuto(0, 0, dice.Next(4), AutoSlot.Arts, AutoMode.On));
                    fight.Pass((float)dice.NextDouble() * 0.06f);
                }
                Assert.IsTrue(fight.IsOver);
                for (var i = 0; i < 200; i++) fight.Pass(Picture); // the picture after the end changes nothing
                fight.Press(new BattleInput(0, 0, 0, InputAction.Skill));
                fight.Pass(1);

                var headless = Alone(fight);
                var next = 0;
                while (headless.State.Outcome == BattleOutcome.Running)
                {
                    var now = fight.Inputs.Skip(next).TakeWhile(i => i.Tick == headless.State.Tick + 1).ToArray();
                    next += now.Length;
                    headless.Step(now);
                }
                Assert.Greater(next, 50);
                Assert.AreEqual(fight.Inputs.Count, next, "every tap that was sent to the server was also played");
                Assert.AreEqual(pressed.GetRange(0, next), fight.Inputs.Select(Tap), "unit, action and target as they were pressed");
                Assert.AreEqual(headless.State.Tick, fight.State.Tick);
                Assert.AreEqual(headless.StateHash(), fight.Hash, "seed {0}", seed);
            }
        }

        /// <summary>The app sets up a fight as the server does: Game.Server/Battles/Replay.Begin with Fighters.ToSim.</summary>
        [Test]
        public void SetUpLikeTheServer()
        {
            var order = FightOrder.Test(Shipped.Value, 9);
            var fight = order.Start(Shipped.Value);
            Assert.AreEqual(
                Game.Sim.FromConfig.BattleFingerprint.Of(
                    Game.Sim.FromConfig.RulesFromConfig.Make(Shipped.Value), Game.Sim.FromConfig.SetupFromConfig.Make(Shipped.Value, order.Stage, order.Party), 9),
                Game.Sim.FromConfig.BattleFingerprint.Of(fight.Rules, fight.Setup, fight.Seed));
        }

        [Test]
        public void MirrorsOnlyTheView()
        {
            var fight = Start(1);
            var layout = Layout(1080, 2340, 102);
            foreach (var figure in fight.Figures)
            {
                var place = fight.Place(layout, figure);
                // In the sim players stand at small X, on the screen they stand on the right. Rows are not turned round.
                Assert.AreEqual(!figure.IsEnemy, figure.Unit.Movement.X < 10_000);
                Assert.AreEqual(!figure.IsEnemy, place.X > 540, figure.Id);
                Assert.AreEqual(figure.IsEnemy, place.Flipped, "pictures face left: the party keeps them, enemies are turned to face it");
            }
            foreach (var (x, depth) in new[] { (0, 0), (5_000, 1_500), (20_000, 3_500) })
            {
                var here = layout.Place(x, depth, false, Body.Normal, 0);
                Assert.AreEqual(1080 - here.X, layout.Place(20_000 - x, depth, false, Body.Normal, 0).X, 0.01f);
                Assert.Greater(layout.Place(x, depth + 1, false, Body.Normal, 0).FeetY, here.FeetY);
            }
            Assert.AreEqual(Alone(fight).StateHash(), fight.Hash);
            PlayToTheEnd(fight);
            Assert.Less(fight.Figures[0].Unit.Movement.X, 20_000);
        }

        [TestCase(1080, 1871, 0, 1085)]
        [TestCase(1080, 1920, 0, 1134)]
        [TestCase(1080, 2340, 102, 1452)]
        [TestCase(1334, 1920, 33, 1101)]
        public void FieldLayout(int width, int height, int safeBottom, int field)
        {
            var layout = Layout(width, height, safeBottom);
            Assert.AreEqual(field, layout.FieldHeight, 0.01f);
            Assert.AreEqual(1871 - 1085, height - safeBottom - layout.FieldHeight, 0.01f, "cards and items keep their distance from the bottom");
            Assert.AreEqual(480, layout.BandBottom - layout.BandTop, 0.01f);
            Assert.That(layout.BandBottom, Is.InRange(field - 160, field - 125), "nobody stands behind the boss strip");

            foreach (var depth in new[] { 0, 500, 1_500, 2_000, 2_500, 3_500, 4_000 })
            {
                var figure = layout.Place(10_000, depth, false, Body.Normal, 0);
                Assert.AreEqual(208, figure.Height, "104 rows, each two units high: FieldTests");
                Assert.That(figure.FeetY, Is.InRange(layout.BandTop, layout.BandBottom));
                Assert.AreEqual(figure.Height, figure.PlainScale * 260, 0.01f, "a stand-in: 260 px of its frame of 384");
                var giant = layout.Place(15_000, depth, true, Boss, 9);
                Assert.That(giant.Width, Is.InRange(figure.Width * 3, width / 2f), "huge, and at most half the field");
                Assert.AreEqual(giant.Width, giant.PlainScale * 768, 0.01f);
                Assert.Greater(giant.HeadY, 0, "its head is on the screen");
            }

            // Nobody of the party is cut off, wherever the sim lets it stand.
            foreach (var x in new[] { 0, 20_000 })
            {
                var figure = layout.Place(x, 4_000, false, Body.Normal, 0);
                Assert.That(figure.X, Is.InRange(figure.Width / 2, width - (figure.Width / 2)));
            }
            Assert.Greater(layout.Place(0, 3_000, false, Body.Normal, 0).Order, layout.Place(0, 1_000, false, Boss, 9).Order, "nearer is drawn later");
            Assert.Greater(layout.Place(0, 1_000, false, Body.Normal, 3).Order, layout.Place(0, 1_000, false, Body.Normal, 2).Order);
        }

        [Test]
        public void NonsenseFromThePhoneStillLeavesAField() => Assert.AreEqual(775, Layout(1080, 1920, 1500).FieldHeight, 0.01f);

        [Test]
        public void SpeedAndPause()
        {
            var fight = Start(1);
            Assert.AreEqual(1, fight.Clock.Speed);
            fight.Pass(0.1f);
            Assert.AreEqual(3, fight.State.Tick);
            fight.Clock.NextSpeed();
            Assert.AreEqual(2, fight.Clock.Speed);
            for (var i = 0; i < 10; i++) Tick(fight, 0.1f);
            Assert.That(fight.State.Tick, Is.InRange(62, 63), "a second at 2x is 60 ticks");
            fight.Clock.NextSpeed();
            Assert.AreEqual(1, fight.Clock.Speed);

            // Two reasons to stand still, and only when both are gone it goes on. No picture moves in between.
            var (tick, blend, time) = (fight.State.Tick, fight.Clock.Blend, fight.Clock.Time);
            fight.Clock.Set(Hold.Player, true);
            fight.Clock.Set(Hold.CutIn, true);
            for (var i = 0; i < 10; i++) fight.Pass(0.1f);
            fight.Clock.Set(Hold.Player, false);
            fight.Press(new BattleInput(0, 0, 0, InputAction.Skill));
            fight.Pass(0.1f);
            Assert.AreEqual((tick, blend, time), (fight.State.Tick, fight.Clock.Blend, fight.Clock.Time));
            Assert.IsEmpty(fight.Inputs);
            fight.Clock.Set(Hold.CutIn, false);
            fight.Pass(0.1f);
            Assert.That(fight.State.Tick, Is.InRange(tick + 2, tick + 4));
            Assert.AreEqual(tick + 1, fight.Inputs.Single().Tick, "a tap during the pause counts in the next tick");
        }

        /// <summary>Actions, falls and waves as they are seen: by the events, and never gone in the tick they happen.</summary>
        [Test]
        public void EveryFigureShowsWhatItDoes()
        {
            var fight = Start(1);
            var seen = new HashSet<Pose>();
            var fell = new Dictionary<Figure, double>();
            fight.Ticked += () =>
            {
                for (var i = 0; i < fight.Events.Count; i++)
                {
                    var what = fight.Events[i];
                    if (what.Type == BattleEventType.ActionStarted && !fight.IsOver)
                    {
                        var figure = fight.Figures[what.Source];
                        if (!figure.Unit.Alive || figure.Unit.Action.Phase != ActionPhase.Performing) continue; // over in the same tick
                        Assert.AreEqual(fight.Clock.Time, figure.PoseSince);
                        Assert.That(figure.Pose, Is.InRange(Pose.Basic1, Pose.SuperArts));
                    }
                    if (what.Type == BattleEventType.UnitDied)
                    {
                        var figure = fight.Figures[what.Target];
                        Assert.AreEqual(Pose.Ko, figure.Pose);
                        Assert.AreEqual(1, figure.OpacityAt(fight.Clock.Time), "also the last one of a wave, which is no longer in the field");
                        fell[figure] = fight.Clock.Time;
                    }
                }
            };
            for (var i = 0; i < LongestTicks * 2 && !fight.IsOver; i++)
            {
                fight.Pass(Picture);
                foreach (var figure in fight.Figures)
                {
                    if (figure.OpacityAt(fight.Clock.Time) > 0) seen.Add(figure.Pose);
                    if (figure.Unit.Wave > fight.State.Wave) Assert.AreEqual(0, figure.OpacityAt(fight.Clock.Time), "it comes later");
                }
            }
            for (var i = 0; i < 90; i++) fight.Pass(Picture);
            Assert.AreEqual(5, fell.Keys.Count(f => f.IsEnemy));
            foreach (var enemy in fight.Figures.Where(f => f.IsEnemy)) Assert.AreEqual(0, enemy.OpacityAt(fight.Clock.Time), "gone in the end");
            foreach (var one in fight.Figures.Where(f => !f.IsEnemy)) Assert.AreEqual(one.Unit.Alive ? Pose.Victory : Pose.Ko, one.Pose);
            Assert.That(seen, Is.SupersetOf(new[] { Pose.Idle, Pose.Move, Pose.Basic1, Pose.Basic2, Pose.Basic3, Pose.Skill, Pose.Hit, Pose.Ko, Pose.Victory }));
            Assert.IsNotEmpty(fight.Strikes);
            Assert.LessOrEqual(fight.Strikes.Count, 16);
        }

        /// <summary>The party comes in one by one, and between two battles the light goes down. The sim waits, so nothing of it counts.</summary>
        [Test]
        public void MomentsHoldTheSimOnly()
        {
            var fight = FightOrder.Test(Shipped.Value, 1).Start(Shipped.Value);
            Assert.AreEqual(MomentKind.Opening, fight.Moment.Kind);
            Assert.AreEqual(0, fight.Figures[3].OpacityAt(fight.Clock.Time), "the last one is not there yet");
            var pictures = 0;
            for (; fight.Moment.Kind != MomentKind.None; pictures++)
            {
                Assert.AreEqual(0, fight.State.Tick);
                Assert.Less(pictures, 200, "it never ends");
                fight.Pass(Picture);
            }
            Assert.AreEqual(1.4f, pictures * Picture, 0.05f);
            foreach (var figure in fight.Figures) Assert.AreEqual(figure.Unit.Present ? 1 : 0, figure.OpacityAt(fight.Clock.Time), figure.Id);

            var waves = new List<int>();
            while (!fight.IsOver)
            {
                fight.Pass(Picture);
                if (fight.Moment.Kind == MomentKind.None) continue;
                var (moment, tick, hash) = (fight.Moment, fight.State.Tick, fight.Hash);
                waves.Add(moment.Wave);
                Assert.AreEqual(moment.Wave == 2, moment.LeadsToTheLast);
                var (dark, mark, blend) = (0f, moment.MarkAtTime(fight.Clock.Time), fight.Clock.Blend);
                Assert.AreEqual((moment.Wave - 1) / 2f, mark);
                Assert.AreEqual(1, fight.Figures.Count(f => f.Unit.Wave < moment.Wave && f.IsEnemy && f.OpacityAt(fight.Clock.Time) > 0.99f && f.PoseSince == moment.Since), "the one who fell last");
                foreach (var next in fight.Figures.Where(f => f.IsEnemy && f.Unit.Present)) Assert.AreEqual(0, next.OpacityAt(fight.Clock.Time), "comes in the dark");
                fight.Press(new BattleInput(0, 0, 0, InputAction.Skill));
                for (var i = 0; fight.Moment.Kind != MomentKind.None; i++)
                {
                    Assert.AreEqual((tick, hash, blend), (fight.State.Tick, fight.Hash, fight.Clock.Blend));
                    if (dark < 1) Assert.AreEqual(0, fight.Figures.Where(f => f.IsEnemy && f.Unit.Present).Max(f => f.OpacityAt(fight.Clock.Time)), "nobody sees them appear");
                    dark = Math.Max(dark, moment.DarkAtTime(fight.Clock.Time));
                    Assert.GreaterOrEqual(moment.MarkAtTime(fight.Clock.Time), mark);
                    mark = moment.MarkAtTime(fight.Clock.Time);
                    Assert.Less(i, 200);
                    fight.Pass(Picture);
                }
                Assert.AreEqual((1f, moment.Wave / 2f), (dark, mark));
                Assert.AreEqual(0, moment.DarkAtTime(fight.Clock.Time));
                foreach (var next in fight.Figures.Where(f => f.IsEnemy && f.Unit.Present)) Assert.AreEqual(1, next.OpacityAt(fight.Clock.Time));
                fight.Pass(0.1f);
                Assert.AreEqual(tick + 1, fight.Inputs.Last().Tick, "a tap in between counts in the next tick");
            }
            Assert.AreEqual(new[] { 1, 2 }, waves);
        }

        /// <summary>A slow picture at 2x brings six ticks at once. The first one that stops the fight is the last one until it goes on (R6).</summary>
        [Test]
        public void NothingRunsBehindAStop()
        {
            var fight = Start(1);
            fight.Clock.NextSpeed();
            var (stops, moments) = (0, 0);
            var mayRun = true;
            fight.Ticked += () =>
            {
                Assert.IsTrue(mayRun, "a tick behind the stop");
                if (fight.Moment.Kind != MomentKind.None) { mayRun = false; moments++; }
                else if (fight.State.Tick % 7 == 0) { mayRun = false; stops++; fight.Clock.Set(Hold.CutIn, true); }
            };
            for (var i = 0; i < LongestTicks && !fight.IsOver; i++)
            {
                fight.Pass(0.1f);
                if (mayRun) continue;
                var (tick, blend) = (fight.State.Tick, fight.Clock.Blend);
                Assert.Less(blend, 1);
                fight.Pass(0.1f);
                Assert.AreEqual((tick, blend), (fight.State.Tick, fight.Clock.Blend));
                mayRun = true;
                fight.SkipMoment();
                fight.Clock.Set(Hold.CutIn, false);
                fight.Pass(0.001f);
                Assert.LessOrEqual(fight.State.Tick, tick + 1, "what was left over is gone");
            }
            Assert.AreEqual(2, moments);
            Assert.Greater(stops, 5);
            // A stop after the end moves nobody.
            fight.Pass(0.1f);
            fight.Clock.Set(Hold.Reading, true);
            Assert.AreEqual(1, fight.Clock.Blend);
        }

        [Test]
        public void ASkippedWayBringsEverybodyAtOnce()
        {
            var fight = FightOrder.Test(Shipped.Value, 1).Start(Shipped.Value);
            for (var skipped = 0; !fight.IsOver; fight.Pass(Picture))
            {
                if (fight.Moment.Kind == MomentKind.None) continue;
                fight.SkipMoment();
                foreach (var figure in fight.Figures.Where(f => f.Unit.Present)) Assert.AreEqual((1f, 1f), (figure.OpacityAt(fight.Clock.Time), figure.ArrivalAt(fight.Clock.Time)), "{0}, moment {1}", figure.Id, skipped);
                skipped++;
            }
        }

        [Test]
        public void AStrikeGoesFromTheOneWhoHits()
        {
            var fight = Start(1);
            var seen = 0;
            fight.Ticked += () =>
            {
                var hits = new List<(int, int)>();
                for (var i = 0; i < fight.Events.Count; i++)
                    if (fight.Events[i].Type == BattleEventType.Hit && fight.Events[i].Source >= 0) hits.Add((fight.Events[i].Source, fight.Events[i].Target));
                Assert.AreEqual(hits, fight.Strikes.Where(s => s.Since == fight.Clock.Time).Select(s => (s.Source, s.Target)));
                seen += hits.Count(h => h.Item1 != h.Item2);
            };
            PlayToTheEnd(fight);
            Assert.Greater(seen, 20);
        }

        /// <summary>
        /// Two of the party can stand on nearly one spot in the sim. On the screen nobody hides another one's head: on every stage with a boss
        /// and some others, with other teams in another order, and other dice.
        /// </summary>
        [Test]
        public void TheWholePartyCanBeSeen()
        {
            var layout = Layout(1080, 1920, 0);
            var units = Shipped.Value.Tables.UnitTable.All.ToArray();
            var stages = Shipped.Value.Tables.StageTable.All.ToArray();
            var chosen = stages.Where((s, i) => i % 7 == 0 || s.Waves.Any(w => w.Enemies.Any(e => e.Boss != null))).ToArray();
            Assert.Greater(chosen.Length, 10);
            var (sameSpot, fights) = (0, 0);
            foreach (var stage in chosen)
                foreach (var seed in new[] { 1, 2, 3 })
                {
                    var dice = new Random((fights * 31) + seed);
                    var team = units.OrderBy(_ => dice.Next()).Take(4).Select((unit, place) => new Game.Sim.FromConfig.PlayerUnit
                    {
                        UnitId = unit.Id,
                        MaxHealth = unit.Stats90.Hp,
                        Attack = unit.Stats90.Atk,
                        Defense = unit.Stats90.Def,
                        UnitSlot = place,
                    }).ToArray();
                    var fight = new FightOrder(stage.Id, team, (ulong)seed).Start(Shipped.Value);
                    fight.SkipMoment();
                    var party = fight.Figures.Take(4).ToArray();
                    CollectionAssert.AreEqual(party.OrderBy(p => p.Unit.Movement.Y), party.OrderBy(p => p.RowAt(1)), "further apart than in the sim, but who is nearer there is nearer here");
                    for (var i = 0; i < 120 * SimInfo.TicksPerSecond && !fight.IsOver; i++)
                    {
                        Tick(fight, 1f / SimInfo.TicksPerSecond);
                        for (var a = 0; a < 4; a++)
                            for (var b = a + 1; b < 4; b++)
                            {
                                if (!party[a].Unit.Alive || !party[b].Unit.Alive) continue;
                                if (Math.Abs(party[a].XAt(1) - party[b].XAt(1)) < 1_000 && Math.Abs(party[a].DepthAt(1) - party[b].DepthAt(1)) < 200) sameSpot++; // about 45 and 20 px
                                var apart = Math.Abs(fight.Place(layout, party[a]).FeetY - fight.Place(layout, party[b]).FeetY);
                                Assert.Greater(apart, 50, "{0} and {1} on {2}, dice {3}, tick {4}", party[a].Id, party[b].Id, stage.Id, seed, fight.State.Tick);
                            }
                    }
                    fights++;
                }
            Assert.Greater(sameSpot, 100, "otherwise this test sees nothing");

            // And whatever the sim does, against enemies and against a team: the rows where they are drawn (Stands) are far enough apart for the worst case,
            // the one behind comes as far forward as the field goes, and the one before him goes as far back.
            var alone = FightOrder.Test(Shipped.Value, 1).Start(Shipped.Value);
            var theirs = alone.Setup.Players.Select(p => p with { StartX = alone.Rules.Movement.FieldWidthMilli - p.StartX }).ToArray();
            var ids = alone.Figures.Take(4).Select(f => f.Id).ToArray();
            var arena = new Fight(alone.Rules, alone.Setup with { Waves = new[] { new WaveSetup { Enemies = theirs } } }, 1, ids.Concat(ids).ToArray(), new[] { 1 });
            float depth = alone.Rules.Movement.FieldDepthMilli, pixels = Game.BattleView.FieldLayout.BandHeight / depth;
            foreach (var (team, least) in new[] { (alone.Figures.Take(4), 56), (arena.Figures.Take(4), 48), (arena.Figures.Skip(4), 48) })
            {
                var rows = team.OrderBy(f => f.RowAt(1)).ToArray();
                for (var i = 1; i < rows.Length; i++)
                {
                    float far = rows[i - 1].RowAt(1) + ((depth - rows[i - 1].DepthAt(1)) * Figure.Lean), near = rows[i].RowAt(1) - (rows[i].DepthAt(1) * Figure.Lean);
                    Assert.GreaterOrEqual((near - far) * pixels, least, "{0} and {1}", rows[i - 1].Id, rows[i].Id);
                }
            }
        }

        [Test]
        public void ATestFightThatIsGoneIsRefused()
        {
            var files = ConfigFiles.NamesIn(InRepo("config")).ToDictionary(n => n, n => File.ReadAllText(Path.Combine(InRepo("config"), n + ".json")));
            files["stages"] = files["stages"].Replace("\"" + FightOrder.TestStage + "\"", "\"another_stage\"");
            var without = ConfigLoader.Load(new ConfigFiles(files));
            StringAssert.Contains(FightOrder.TestStage, Assert.Throws<InvalidOperationException>(() => FightOrder.Test(without, 1))!.Message);
        }

        /// <summary>GameComfort sets it for the whole app: the battery saver and fast screens.</summary>
        [Test]
        public void TheFrameRateIsNotOurs()
        {
            foreach (var file in Directory.GetFiles(Path.GetFullPath(Path.Combine(Here(), "../..")), "*.cs"))
                StringAssert.DoesNotContain("targetFrameRate", File.ReadAllText(file), file);
        }

        [Test]
        public void OneFightAtATime()
        {
            var door = new FightDoor();
            Assert.IsFalse(door.TryTake(out _), "nobody asked, so there is none, not even the test fight");
            var order = FightOrder.Test(Shipped.Value, 1);
            Assert.IsTrue(door.TryOpen(order));
            Assert.IsFalse(door.TryOpen(FightOrder.Test(Shipped.Value, 2)), "a second tap");
            Assert.IsFalse(door.TryOpen(null));
            Assert.IsTrue(door.TryTake(out var taken));
            Assert.AreSame(order, taken);
            Assert.IsFalse(door.TryTake(out taken));
            Assert.IsNull(taken);
            Assert.IsTrue(door.TryOpen(null), "the next one");
            Assert.IsTrue(door.TryTake(out taken));
            Assert.IsNull(taken, "the test fight");
        }

        [Test]
        public void ACallWhileItLoads()
        {
            var session = new FightSession();
            session.Pause();
            var fight = Start(1);
            session.Bring(fight);
            Assert.AreEqual(Hold.Player, fight.Clock.Holds);
            fight.Pass(0.1f);
            Assert.AreEqual(0, fight.State.Tick);
            session.GoOn();
            fight.Pass(0.1f);
            Assert.AreEqual(3, fight.State.Tick);

            session = new FightSession();
            session.Pause();
            session.GoOn();
            session.Bring(Start(1));
            Assert.IsFalse(session.Fight!.Clock.IsHeld);
            PlayToTheEnd(session.Fight);
            session.Pause();
            Assert.IsFalse(session.Fight.Clock.IsHeld, "nothing runs any more");
        }

        /// <summary>A defeat, and on: the screen lies still at the last tick and goes on in the next one.</summary>
        [Test]
        public void ContinueAfterADefeat()
        {
            var order = FightOrder.Test(Shipped.Value, 4);
            var weak = order.Party.Select(unit => unit with { MaxHealth = 300, Attack = 1 }).ToArray();
            var fight = new FightOrder(order.Stage, weak, 4).Start(Shipped.Value);
            fight.Press(BattleInput.Continue(0, 0)); // nothing to continue yet
            fight.Ticked += () =>
            {
                if (fight.State.Outcome == BattleOutcome.Defeat) fight.Press(new BattleInput(0, 0, 1, InputAction.Skill, 2)); // a finger that comes too late
            };
            PlayToTheEnd(fight);
            Assert.AreEqual(BattleOutcome.Defeat, fight.State.Outcome);
            Assert.AreEqual(0, fight.State.Continues);
            fight.Press(new BattleInput(0, 0, 1, InputAction.Skill, 2));
            var tick = fight.State.Tick;
            for (var i = 0; i < 60; i++) fight.Pass(Picture);
            Assert.AreEqual((tick, 1f), (fight.State.Tick, fight.Clock.Blend));
            fight.Press(BattleInput.Continue(0, 0));
            fight.Press(BattleInput.Continue(0, 0));
            fight.Clock.Set(Hold.CutIn, true);
            fight.Pass(Picture);
            Assert.AreEqual((tick, 1f), (fight.State.Tick, fight.Clock.Blend), "not behind a stop");
            fight.Clock.Set(Hold.CutIn, false);
            fight.Pass(Picture);
            Assert.AreEqual((tick + 1, BattleOutcome.Running), (fight.State.Tick, fight.State.Outcome));
            Assert.AreEqual(1, fight.State.Continues);
            Assert.IsEmpty(fight.Inputs, "late taps are gone, and the server writes a Continue itself");
            Assert.IsTrue(fight.Figures.Take(4).All(f => f.Pose != Pose.Ko));
        }

        [Test]
        public void PosesAreThoseOfTheArt()
        {
            var names = Enum.GetValues(typeof(Pose)).Cast<Pose>().Select(Poses.Name).ToArray();
            Assert.AreEqual(new[] { "idle", "move", "basic_1", "basic_2", "basic_3", "skill", "arts", "true_arts", "super_arts", "hit", "guard", "victory", "ko" }, names);
            var pictures = new[] { 24, 16, 12, 12, 12, 20, 30, 36, 36, 6, 8, 24, 16 }; // spec 15.6, 24 a second
            Assert.That(Enum.GetValues(typeof(Pose)).Cast<Pose>().Select(Poses.Ticks).ToArray(), Is.EqualTo(pictures.Select(p => p / 24f * 30).ToArray()).Within(0.001f));
            Assert.AreEqual(new[] { Pose.Basic1, Pose.Basic2, Pose.Basic3, Pose.Basic1 }, Enumerable.Range(0, 4).Select(i => Poses.Of(ActionSlot.Basic, i)));
            Assert.AreEqual(Pose.SuperArts, Poses.Of(ActionSlot.SuperArts, 0));
        }

        /// <summary>The stand-ins stand where the figure of the later frame stands: feet at 344 of 384, 260 high, looking left.</summary>
        [Test]
        public void ShapesFillTheFramesOfTheArt()
        {
            const int size = 384;
            foreach (var shape in new[] { PlainShape.Person, PlainShape.Beast, PlainShape.Giant })
            {
                var solid = new List<(int X, int Y)>();
                for (var y = 0; y < size; y++)
                    for (var x = 0; x < size; x++)
                    {
                        var (light, alpha) = PlainLooks.Pixel(shape, (x + 0.5f) / size, (y + 0.5f) / size, 1f / size);
                        Assert.That(light, Is.InRange(0, 1));
                        Assert.That(alpha, Is.InRange(0, 1));
                        if (alpha > 0.5f) solid.Add((x, y));
                    }
                Assert.That(solid.Max(p => p.Y), Is.InRange(341, 347), shape + ": its feet");
                if (shape != PlainShape.Beast) Assert.That(solid.Max(p => p.Y) - solid.Min(p => p.Y), Is.InRange(250, 285), shape + ": its height");
                Assert.Greater(solid.Min(p => p.X), 20);
                Assert.Less(solid.Max(p => p.X), size - 20);

                // The same as bytes for a texture, whose first row is the lowest one.
                var bytes = PlainLooks.Paint(shape, 96);
                Assert.AreEqual(96 * 96 * 4, bytes.Length);
                int Alpha(float x, float y) => bytes[((((int)((1 - y) * 96)) * 96) + (int)(x * 96)) * 4 + 3];
                Assert.AreEqual(255, Alpha(0.5f, 0.62f));
                Assert.AreEqual(0, Alpha(0.5f, 0.95f));
                Assert.AreEqual(0, Alpha(0.02f, 0.02f));
            }
            Assert.AreEqual(255, PlainLooks.PaintDot(16)[(((8 * 16) + 8) * 4) + 3]);
            Assert.AreEqual(0, PlainLooks.PaintDot(16)[3]);
        }

        [Test]
        public void MotionBeginsAndEndsAtRest()
        {
            foreach (Pose pose in Enum.GetValues(typeof(Pose)))
            {
                foreach (var helpless in new[] { false, true })
                    for (var ticks = 0f; ticks < 100; ticks += 0.5f)
                    {
                        var move = PlainLooks.MotionOf(pose, ticks, helpless);
                        Assert.That(move.Flash, Is.InRange(0, 1));
                        Assert.Less(Math.Abs(move.Forward), 100);
                    }
                if (pose < Pose.Basic1 || pose > Pose.SuperArts) continue;
                Assert.AreEqual(0, PlainLooks.MotionOf(pose, 0, false).Forward, 0.001f);
                Assert.AreEqual(0, PlainLooks.MotionOf(pose, 99, false).Forward, 0.001f);
                Assert.Greater(PlainLooks.MotionOf(pose, Poses.Ticks(pose) * 0.4f, false).Forward, 20, "it goes for the enemy");
            }
        }

        [Test]
        public void EveryTextIsThere()
        {
            var missing = new List<string>();
            var texts = StringTable.Load(File.ReadAllText(InRepo("strings/names.en.json")), File.ReadAllText(InRepo("strings/text.en.json")), missing.Add);
            var ids = typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetRawConstantValue()!).ToArray();
            Assert.That(ids, Is.SubsetOf(texts.TextIds.ToArray()));
            Assert.AreEqual("Wave 2 of 3", texts.Text(TextIds.Wave, ("wave", 2), ("waves", 3)));
            Assert.AreEqual("Speed 2x", texts.Text(TextIds.Speed, ("speed", 2)));
            Assert.IsEmpty(missing);
        }

        /// <summary>Without the party coming in, so the first picture already counts.</summary>
        private static Fight Start(ulong seed)
        {
            var fight = FightOrder.Test(Shipped.Value, seed).Start(Shipped.Value);
            fight.SkipMoment();
            return fight;
        }

        /// <summary>The same battle, run by nobody but the sim.</summary>
        private static Battle Alone(Fight fight) => Battle.Create(fight.Rules, fight.Setup, fight.Seed);

        private static readonly Body Boss = Body.Of("any", true);

        private static FieldLayout Layout(int width, int height, int safeBottom) => new FieldLayout(width, height, safeBottom, 20_000, 4_000);

        private static (int, int, InputAction, int) Tap(BattleInput input) => (input.PlayerSlot, input.UnitSlot, input.Action, input.TargetSlot);

        /// <summary>The time of the sim alone, without the ways between the battles.</summary>
        private static void Tick(Fight fight, float seconds)
        {
            fight.SkipMoment();
            fight.Pass(seconds);
        }

        private static void PlayToTheEnd(Fight fight)
        {
            for (var i = 0; i < LongestTicks && !fight.IsOver; i++) fight.Pass(1f / SimInfo.TicksPerSecond);
        }

        /// <summary>By the place of this file: the same in dotnet and in Unity, which both compile it where the repo lies.</summary>
        private static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

        private static string InRepo(string path)
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "strings"))) folder = folder.Parent;
            return Path.Combine(folder!.FullName, path);
        }
    }
}
