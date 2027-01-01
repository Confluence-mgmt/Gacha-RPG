using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using Game.App;
using Game.BattleOverlay;
using Game.BattleView;
using Game.Contracts;
using Game.Impact;
using Game.Menu;
using Game.Menu.Tests;
using Game.Net.Tests;
using Game.Quests;
using Game.Results;
using Game.Sim;
using NUnit.Framework;

namespace Game.Resume.Tests
{
    /// <summary>A closed app goes on with the same fight. The real sim, menus and files, without Unity.</summary>
    public sealed class ResumeTests
    {
        private Phone _phone = null!;

        [SetUp]
        public void NewPhone() => _phone = new Phone();

        [TearDown]
        public void Away() => _phone.Dispose();

        private SavedFight? OnTheDisk() => SavedFight.Read(AsItIs(_phone.TheFile));

        /// <summary>To the end that it has when that is reached. File.ReadAllBytes asks for the length first, and throws when the writer has taken a half block back meanwhile.</summary>
        private static byte[] AsItIs(string path)
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var all = new MemoryStream();
            file.CopyTo(all);
            return all.ToArray();
        }

        private static void Same(IEnumerable<BattleInput> wanted, IEnumerable<BattleInput> found, string what) =>
            CollectionAssert.AreEqual(wanted.Select(Say).ToArray(), found.Select(Say).ToArray(), what);

        private static string Say(BattleInput tap) => string.Join(" ", tap.Tick, tap.PlayerSlot, tap.UnitSlot, tap.Action, tap.TargetSlot);

        private void Play(int ticks, Thumbs thumbs)
        {
            var end = _phone.Fight!.State.Tick + ticks;
            while (_phone.Fight.State.Tick < end && !_phone.Fight.IsOver)
            {
                thumbs.Maybe(_phone.Fight);
                _phone.Step();
            }
        }

        // 1

        /// <summary>At both speeds: whatever was played more than half a second of the fight ago can be read from the disk, and the thread of the game never went there.</summary>
        [Test]
        public void EveryTapIsKept([Values(1, 2)] int speed)
        {
            var disk = new Disk();
            _phone.Files.OpenFile = disk.Open;
            _phone.BeginATough();
            var fight = _phone.Fight!;
            if (speed == 2) fight.Clock.NextSpeed();
            Assert.AreEqual(speed, fight.Clock.Speed);
            fight.SkipMoment();
            var thumbs = new Thumbs(3);
            while (fight.State.Tick < 1500 && !fight.IsOver)
            {
                thumbs.Maybe(fight);
                fight.SkipMoment();
                fight.Pass(Phone.Tick);
                if (fight.Clock.IsHeld || fight.State.Tick % 10 == 0) Thread.Sleep(1);
                var old = fight.State.Tick - FightRecorder.MostBehind;
                if (old < 1) continue;
                var saved = OnTheDisk() ?? SecondLook();
                Assert.GreaterOrEqual(saved.Marks.Last().Tick, old);
                Same(fight.Inputs.Where(t => t.Tick <= old), saved.Taps.Where(t => t.Tick <= old), "at " + fight.State.Tick);
            }
            Assert.Greater(fight.Inputs.Count(t => t.Action == InputAction.SetAuto), 3);
            _phone.Recorder!.Settle();
            Same(fight.Inputs, OnTheDisk()!.Taps, "at the end");
            CollectionAssert.DoesNotContain(disk.Threads.Keys, Environment.CurrentManagedThreadId);
        }

        /// <summary>The writer was in the middle of a block just then. It cannot be so for ever.</summary>
        private SavedFight SecondLook()
        {
            SavedFight? saved = null;
            _phone.WaitUntil(() => (saved = OnTheDisk()) != null, "a whole file");
            return saved!;
        }

        /// <summary>The disk is late: the fight waits for it at half a second, not longer than two real ones, and goes on by itself.</summary>
        [Test]
        public void TheFightWaitsForTheDisk()
        {
            var disk = new Disk();
            _phone.Files.OpenFile = disk.Open;
            _phone.Begin(Phone.Long);
            var fight = _phone.Fight!;
            fight.SkipMoment();
            for (var i = 0; i < 30; i++) fight.Pass(Phone.Tick);
            _phone.Recorder!.Settle();
            var last = fight.State.Tick;
            disk.Hold();
            fight.Clock.NextSpeed();
            for (var i = 0; i < 40; i++) fight.Pass(.1f);
            Assert.AreEqual(last + FightRecorder.MostBehind, fight.State.Tick);
            Assert.AreEqual(Hold.Saving, fight.Clock.Holds);
            disk.LetGo();
            // All but the ticks that make no mark of their own yet: how many those are hangs on when the writer took the last ones.
            _phone.WaitUntil(() => _phone.Recorder.Written > fight.State.Tick - TapWriter.EveryTicks, "all written");
            fight.Pass(Phone.Tick);
            fight.Pass(Phone.Tick);
            Assert.Greater(fight.State.Tick, last + FightRecorder.MostBehind);

            // Late in the very tick in which a cut-in begins. Once all is written the hold is gone, not a picture later, and that of the cut-in stays.
            disk.Hold();
            while (!fight.Clock.IsHeld) fight.Pass(Phone.Tick);
            fight.Clock.Set(Hold.CutIn, true);
            Assert.AreEqual(Hold.CutIn | Hold.Saving, fight.Clock.Holds);
            disk.LetGo();
            _phone.Recorder.Settle(5000);
            Assert.AreEqual(Hold.CutIn, fight.Clock.Holds);
            fight.Clock.Set(Hold.CutIn, false);

            // It hangs: that must not be the end of the fight.
            _phone.Recorder.Settle();
            disk.Hold();
            last = fight.State.Tick;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (fight.State.Tick < last + 60 && clock.ElapsedMilliseconds < 20_000)
            {
                fight.Pass(Phone.Tick);
                Thread.Sleep(1);
            }
            Assert.GreaterOrEqual(fight.State.Tick, last + 60);
            Assert.GreaterOrEqual(clock.ElapsedMilliseconds, FightRecorder.LongestHoldMs - 50);
            Assert.Less(clock.ElapsedMilliseconds, 5000, "a player waits no longer for that");
            disk.LetGo();
            _phone.Recorder.Settle(5000);
            Assert.AreEqual(fight.Hash, OnTheDisk()!.Marks.Last().Hash);
        }

        /// <summary>A full disk stops no fight. What could be written is whole, and when there is room again all of it is there.</summary>
        [Test]
        public void AFullDisk()
        {
            var disk = new Disk();
            _phone.Files.OpenFile = disk.Open;
            _phone.Begin(Phone.Long);
            var thumbs = new Thumbs(5);
            Play(60, thumbs);
            _phone.Recorder!.Settle();
            disk.IsFull = true;
            Play(20, thumbs);
            _phone.WaitUntil(() => disk.Halves > 0, "the disk is full");
            _phone.WaitUntil(() =>
            {
                Play(1, thumbs);
                return _phone.Fight!.State.Tick >= 140;
            }, "the fight goes on");
            disk.IsFull = false;
            _phone.WaitUntil(() => _phone.Recorder.Written >= 100, "written again");
            _phone.Recorder.Settle(5000);
            var saved = OnTheDisk()!;
            Assert.AreEqual((_phone.Fight!.State.Tick, _phone.Fight.Hash), (saved.Marks.Last().Tick, saved.Marks.Last().Hash));
            Same(_phone.Fight.Inputs, saved.Taps, "all");
            Assert.AreEqual(1, _phone.Reports.Count, "said once");
        }

        /// <summary>The app can be closed while the disk is full, or the fight be left then: the half block of a failed write does not stay.</summary>
        [Test]
        public void WholeWhileTheDiskIsFull()
        {
            var disk = new Disk();
            _phone.Files.OpenFile = disk.Open;
            var name = new FightName(Guid.NewGuid(), Guid.NewGuid(), "1.0", "config", 1);
            int whole = 0, reads = 0;
            using (var writer = _phone.Files.Writer(name, null, 7))
            {
                Reach(writer, 1, 40);
                writer.Settle(5000);
                Assert.AreEqual(40, writer.Written);
                disk.IsFull = true;
                Reach(writer, 41, 60);
                _phone.WaitUntil(() => writer.Fails, "the disk is full");
                // Each try leaves a half block for a moment, and there are some more of them in this time.
                for (; disk.Halves < 3; Thread.Sleep(5))
                {
                    reads++;
                    if (OnTheDisk() is { } saved && saved.Marks.Last().Tick == 40) whole++;
                }
                Assert.Greater(whole, reads * 9 / 10, "of " + reads);
                Assert.AreEqual(40, writer.Written);
            }
            Assert.IsTrue(disk.IsFull);
            Assert.AreEqual(40, OnTheDisk()?.Marks.Last().Tick, "after Dispose");
        }

        /// <summary>
        /// The writer takes a half block back in the very moment in which somebody reads: the file is shorter than it was when he asked how long it is. Whoever looks at the disk in these tests gets what is
        /// there, and that is a file with a half block or a whole one, never an error. The app itself never reads beside its writer: it says that the fight is still busy.
        /// </summary>
        [Test]
        public void WhoReadsWhileAHalfBlockIsTakenBackGetsWhatIsThere()
        {
            var path = Path.Combine(Path.GetTempPath(), "cut-" + Guid.NewGuid().ToString("N"));
            try
            {
                var (whole, half) = (new byte[40_000], new byte[1_000_000]);
                File.WriteAllBytes(path, whole);
                var ends = false;
                var cuts = 0;
                var writer = new Thread(() =>
                {
                    while (!Volatile.Read(ref ends))
                    {
                        using var file = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite);
                        file.Position = whole.Length;
                        file.Write(half, 0, half.Length);
                        file.Flush();
                        file.SetLength(whole.Length);
                        cuts++;
                    }
                });
                writer.Start();
                try
                {
                    for (var i = 0; i < 3000 || Volatile.Read(ref cuts) < 50; i++) Assert.GreaterOrEqual(AsItIs(path).Length, whole.Length);
                }
                finally
                {
                    Volatile.Write(ref ends, true);
                    writer.Join();
                }
            }
            finally { File.Delete(path); }

            var disk = new Disk();
            _phone.Files.OpenFile = disk.Open;
            var name = new FightName(Guid.NewGuid(), Guid.NewGuid(), "1.0", "config", 1);
            using (var late = _phone.Files.Writer(name, null, 7))
            {
                Reach(late, 1, 40);
                late.Settle(5000);
                disk.IsFull = true;
                Reach(late, 41, 60);
                _phone.WaitUntil(() => late.Fails, "the disk is full");
                for (var i = 0; i < 100; i++)
                {
                    Assert.IsTrue(_phone.Files.TryRead(name, out var nothing, out var isBusy));
                    Assert.IsTrue(isBusy && nothing == null, "its own writer still holds it");
                }
            }
            Assert.IsEmpty(_phone.Reports.Where(r => r.Contains("read")), "and it never tried");
            Assert.IsTrue(_phone.Files.TryRead(name, out var saved, out var still));
            Assert.AreEqual((false, 40), (still, saved!.Marks.Last().Tick), "once the writer is gone it is whole");
        }

        /// <summary>Not even the start could be written. Then there is no file, for an empty one would be a damaged one, and the fight begins anew.</summary>
        [Test]
        public void FullFromTheStart()
        {
            var disk = new Disk { IsFull = true };
            _phone.Files.OpenFile = disk.Open;
            _phone.Begin(Phone.Long);
            Play(30, new Thumbs(5));
            _phone.WaitUntil(() => disk.Halves > 0, "the disk is full");
            _phone.Recorder!.Dispose();
            Assert.IsEmpty(_phone.Kept);
            _phone.AnotherStart();
            Assert.IsTrue(_phone.GoOn());
            Assert.AreEqual(0, _phone.Fight!.State.Tick);
        }

        private static void Reach(TapWriter writer, int first, int last)
        {
            for (var tick = first; tick <= last; tick++) writer.Reached(tick, 7, new[] { new BattleInput(tick, 0, 0, InputAction.Skill) }, 1, false);
        }

        /// <summary>The scene ends while the fight is held: its clock is free again.</summary>
        [Test]
        public void NoHoldIsLeft()
        {
            var disk = new Disk();
            _phone.Files.OpenFile = disk.Open;
            _phone.Begin(Phone.Long);
            var fight = _phone.Fight!;
            fight.SkipMoment();
            disk.Hold();
            for (var i = 0; i < 200 && !fight.Clock.IsHeld; i++) fight.Pass(Phone.Tick);
            Assert.AreEqual(Hold.Saving, fight.Clock.Holds);
            disk.LetGo();
            _phone.Recorder!.Dispose();
            Assert.AreEqual((Hold)0, fight.Clock.Holds);
        }

        /// <summary>The disk takes its part at any moment, also between a tap and its tick: no mark may hold a tap that comes after it.</summary>
        [Test]
        public void TheDiskComesAtAnyMoment()
        {
            _phone.Files.OpenFile = new Disk().Open;
            var name = new FightName(Guid.NewGuid(), Guid.NewGuid(), "1.0", "config", 1);
            using (var writer = _phone.Files.Writer(name, null, 7))
            {
                var tap = new BattleInput[1];
                for (var tick = 1; tick <= 200_000; tick++)
                {
                    tap[0] = new BattleInput(tick, 0, 0, InputAction.Skill);
                    writer.Reached(tick, 7, tap, 1, false);
                }
            }
            Assert.IsTrue(_phone.Files.TryRead(name, out var saved, out _));
            Assert.IsNotNull(saved);
            Assert.AreEqual(200_000, saved!.Taps.Count);
        }

        /// <summary>What the fight hands over after each tick makes no garbage.</summary>
        [Test]
        public void NoGarbage()
        {
            _phone.Begin(Phone.Long);
            _phone.Recorder!.Dispose();
            var fight = _phone.Order!.Start(PaperMenu.Config);
            long before = 0, made = 0;
            fight.Ticked += () => before = GC.GetAllocatedBytesForCurrentThread();
            using var recorder = _phone.Fights.Began(_phone.Order, fight)!;
            fight.Ticked += () =>
            {
                if (fight.State.Tick > 20) made += GC.GetAllocatedBytesForCurrentThread() - before;
            };
            var thumbs = new Thumbs(1);
            for (var i = 0; i < 1000 && !fight.IsOver; i++)
            {
                thumbs.Maybe(fight);
                Phone.Step(fight, recorder);
            }
            Assert.Greater(fight.State.Tick, 300);
            Assert.AreEqual(0, made);
        }

        // 2

        /// <summary>Many fights, each closed at many moments: the same hash, taps and sums, and with the same taps afterwards the same end.</summary>
        [Test]
        public void StandsWhereItStood()
        {
            _phone.Files.OpenFile = new Disk().Open; // nobody waits for the real disk here
            var ends = 0;
            foreach (var seed in Enumerable.Range(1, 12))
            {
                var order = Order(seed, seed % 3 == 0 ? FightOrder.TestStage : seed % 3 == 1 ? Phone.Long : Phone.Easy);
                var name = new FightName(Guid.NewGuid(), Guid.NewGuid(), "1.0", "config", (ulong)seed);
                var random = new Random(seed);
                var whole = order.Start(PaperMenu.Config);
                var tally = new Tally(whole);
                var taps = new Thumbs(seed);
                var stops = new List<(SavedFight Saved, long[] Sums, ulong Hash, int Taps)>();
                using (var recorder = _phone.Files.Record(whole, name, null))
                {
                    var next = random.Next(4);
                    for (var i = 0; i < 20_000 && !whole.IsOver; i++)
                    {
                        // In a cut-in, between two battles, and at any other moment.
                        var wave = whole.Moment.Kind == MomentKind.Between;
                        var arts = Has(whole, BattleEventType.ActionStarted, e => e.Kind >= (int)ActionSlot.Arts && e.Kind <= (int)ActionSlot.SuperArts);
                        if (whole.State.Tick >= next || wave || (arts && random.Next(4) == 0))
                        {
                            Stop();
                            next = whole.State.Tick + 1 + random.Next(whole.State.Tick + 40);
                        }
                        taps.Maybe(whole);
                        Phone.Step(whole, recorder);
                    }
                    Assert.IsTrue(whole.IsOver);
                    Stop();

                    void Stop()
                    {
                        recorder.Settle(5000);
                        // As the next start of the app does: this one still writes there.
                        Assert.IsTrue(new SavedFights(_phone.Folder, _phone.Reports.Add).TryRead(name, out var saved, out _));
                        stops.Add((saved!, Sums(whole, tally), whole.Hash, whole.Inputs.Count));
                    }
                }
                foreach (var stop in stops)
                {
                    var fight = order.Start(PaperMenu.Config);
                    var again = CatchUp.Play(fight, stop.Saved);
                    var at = $"seed {seed}, tick {stop.Saved.Marks.Last().Tick}";
                    Assert.IsNotNull(again, at);
                    Assert.AreEqual(stop.Hash, fight.Hash, at);
                    Assert.AreEqual(stop.Saved.Marks.Last().Tick, fight.State.Tick, at);
                    Same(whole.Inputs.Take(stop.Taps), fight.Inputs, at);
                    CollectionAssert.AreEqual(stop.Sums, Sums(fight, again!), at);
                }
                // From some of them to the end: with the same taps it is the same end.
                foreach (var stop in stops.Where((_, i) => i % 7 == 1))
                {
                    var fight = order.Start(PaperMenu.Config);
                    CatchUp.Play(fight, stop.Saved);
                    var next = stop.Taps;
                    while (!fight.IsOver)
                    {
                        for (; next < whole.Inputs.Count && whole.Inputs[next].Tick == fight.State.Tick + 1; next++) fight.Press(whole.Inputs[next]);
                        fight.SkipMoment();
                        fight.Pass(Phone.Tick);
                    }
                    Assert.AreEqual((whole.Hash, whole.State.Tick, whole.State.Outcome), (fight.Hash, fight.State.Tick, fight.State.Outcome));
                    ends++;
                }
            }
            Assert.Greater(ends, 20);
        }

        private static FightOrder Order(int seed, string stage)
        {
            var test = FightOrder.Test(PaperMenu.Config, (ulong)seed);
            return new FightOrder(stage, test.Party.Select(u => u with { MaxHealth = u.MaxHealth / (1 + seed % 4), Attack = u.Attack / 3 }).ToArray(), (ulong)seed);
        }

        private static bool Has(Fight fight, BattleEventType type, Func<BattleEvent, bool> which)
        {
            for (var i = 0; i < fight.Events.Count; i++)
                if (fight.Events[i].Type == type && which(fight.Events[i])) return true;
            return false;
        }

        private static long[] Sums(Fight fight, Tally tally) =>
            Enumerable.Range(0, fight.State.PlayerCount).SelectMany(u => Enumerable.Range(0, Tally.Counts).Select(c => tally.Of(u, (Count)c))).ToArray();

        /// <summary>The whole way of the player, with a real cut-in on the glass, between two battles, and twice in one fight. Then the server comes to the same end.</summary>
        [Test]
        public void ThroughTheMenus()
        {
            _phone.BeginATough();
            var thumbs = new Thumbs(9);
            using (var cutIns = new ShownCutIns(_phone.Fight!))
            {
                for (var i = 0; i < 9000 && (_phone.Fight!.Clock.Holds & Hold.CutIn) == 0; i++)
                {
                    cutIns.Draw();
                    thumbs.Maybe(_phone.Fight);
                    _phone.Step();
                }
                Assert.AreEqual(Hold.CutIn, _phone.Fight!.Clock.Holds, _phone.Fight.State.Outcome + " at " + _phone.Fight.State.Tick);
            }
            Again("in a cut-in");
            for (var i = 0; i < 20_000 && _phone.Fight!.Moment.Kind != MomentKind.Between; i++)
            {
                thumbs.Maybe(_phone.Fight!);
                _phone.Step();
            }
            for (var i = 0; i < 20; i++) _phone.Fight!.Pass(Phone.Tick);
            Assert.AreEqual(MomentKind.Between, _phone.Fight!.Moment.Kind);
            Again("between two battles");
            Assert.AreEqual(MomentKind.Between, _phone.Fight!.Moment.Kind, "the way to the next battle is shown again");
            Play(5, thumbs);
            var sums = Sums(_phone.Fight, _phone.Tally!);
            Assert.Greater(sums.Sum(), 0);
            _phone.ToTheEnd(() => thumbs.Maybe(_phone.Fight!));
            Assert.IsTrue(_phone.Menu.Desk.Page is ResultPage);
            var end = _phone.Results.Finished.Single();
            Assert.AreEqual(_phone.Fight.Inputs.Count, end.Taps.Length);
            Assert.AreNotEqual("Not counted", _phone.Menu.Part("Head").Text);

            void Again(string when)
            {
                var (hash, tick, inputs, sums) = (_phone.Fight!.Hash, _phone.Fight.State.Tick, _phone.Fight.Inputs.ToArray(), Sums(_phone.Fight, _phone.Tally!));
                _phone.Close();
                Assert.IsTrue(_phone.GoOn(), when);
                Assert.AreEqual((hash, tick), (_phone.Fight!.Hash, _phone.Fight.State.Tick), when);
                Same(inputs, _phone.Fight.Inputs, when);
                CollectionAssert.AreEqual(sums, Sums(_phone.Fight, _phone.Tally!), when);
            }
        }

        private sealed class ShownCutIns : IDisposable
        {
            private readonly ImpactShow _show;

            public ShownCutIns(Fight fight)
            {
                _show = new ImpactShow(fight, PaperMenu.Config.Impact!, PaperMenu.Config.Combat.CutIn, new SeenCutIns(null, _ => { }));
                _show.Fit(new FieldLayout(1080, 2340, 100, fight.Rules.Movement.FieldWidthMilli, fight.Rules.Movement.FieldDepthMilli));
            }

            public void Draw() => _show.Draw(Phone.Tick);
            public void Dispose() => _show.Stop();
        }

        /// <summary>A yes of the server to go on after a defeat stands in no list for him, but in the file.</summary>
        [Test]
        public void AfterAContinue()
        {
            _phone.Quests.Health = 10;
            _phone.Begin(Phone.Long);
            Play(100_000, new Thumbs(1));
            Assert.AreEqual(BattleOutcome.Defeat, _phone.Fight!.State.Outcome);
            _phone.Fight.Press(BattleInput.Continue(0, 0));
            _phone.Fight.Pass(Phone.Tick);
            Assert.AreEqual(1, _phone.Fight.State.Continues);
            var (hash, tick) = (_phone.Fight.Hash, _phone.Fight.State.Tick);
            _phone.Close();
            Assert.IsTrue(_phone.GoOn());
            Assert.AreEqual((hash, tick), (_phone.Fight!.Hash, _phone.Fight.State.Tick));
            Assert.IsFalse(_phone.Fight.Inputs.Any(t => t.Action == InputAction.Continue));
        }

        // 3

        /// <summary>The app is killed without a word right before the last blow, or when the party lies there already. Whatever he taps after Go on, it is the same defeat.</summary>
        [Test]
        public void NoSecondTry([Values(1, 0)] int ticksBefore, [Values(false, true)] bool killed)
        {
            _phone.Quests.Health = 300;
            _phone.Begin(Phone.Long);
            Play(100_000, new Thumbs(2));
            Assert.AreEqual(BattleOutcome.Defeat, _phone.Fight!.State.Outcome);
            Assert.Greater(_phone.Fight.State.Tick, 100);
            var (end, last, taps) = (_phone.Fight.Hash, _phone.Fight.State.Tick, _phone.Fight.Inputs.ToArray());
            _phone.AnotherStart();
            _phone.Tap("Tabs/Home");
            QuestFight.GiveUp(_phone.Menu.Desk, _phone.Quests.Battle!);
            _phone.Menu.Pass(900);
            _phone.Tap("Close");

            // The same dice, and he sees it coming.
            _phone.Begin(Phone.Long);
            while (_phone.Fight!.State.Tick < last - ticksBefore)
            {
                foreach (var tap in taps.Where(t => t.Tick == _phone.Fight.State.Tick + 1)) _phone.Fight.Press(tap);
                _phone.Step();
            }
            // The last blow is written at once, any other tick with the next mark.
            _phone.WaitUntil(() => _phone.Recorder!.Written > _phone.Fight.State.Tick - (ticksBefore == 0 ? 1 : TapWriter.EveryTicks), "the disk");
            var reached = _phone.Fight.State.Tick;
            if (killed) _phone.Kill();
            else _phone.Close();

            Assert.IsTrue(_phone.GoOn());
            Assert.GreaterOrEqual(_phone.Fight!.State.Tick, reached - (killed ? TapWriter.EveryTicks : 0), "no way back");
            if (!killed) Assert.AreEqual(last - ticksBefore, _phone.Fight.State.Tick);
            _phone.ToTheEnd(() =>
            {
                foreach (var tap in taps.Where(t => t.Tick == _phone.Fight!.State.Tick + 1)) _phone.Fight!.Press(tap);
            });
            Assert.AreEqual((BattleOutcome.Defeat, last, end), (_phone.Fight.State.Outcome, _phone.Fight.State.Tick, _phone.Fight.Hash));
            Assert.AreEqual(1, _phone.Results.Finished.Count);
            Assert.AreEqual("Defeat", _phone.Menu.Part("Head").Text);
        }

        /// <summary>He leaves the fight without closing the app: the same.</summary>
        [Test]
        public void LeavingIsNoWayBackEither()
        {
            _phone.Begin(Phone.Long);
            Play(200, new Thumbs(4));
            var hash = _phone.Fight!.Hash;
            _phone.Recorder!.Dispose();
            _phone.Menu.ComeBack();
            Assert.IsTrue(_phone.GoOn());
            Assert.AreEqual(hash, _phone.Fight!.Hash);
        }

        // 4

        /// <summary>Cut anywhere but after a whole block, any byte changed, two files in one, another fight: it is no saved fight.</summary>
        [Test]
        public void BrokenFiles()
        {
            _phone.Begin(Phone.Long);
            var thumbs = new Thumbs(4);
            for (var i = 0; i < 12; i++)
            {
                Play(5, thumbs);
                _phone.Recorder!.Settle(5000); // a block each time, however slow the disk is
            }
            _phone.Close();
            var file = _phone.TheFile;
            var good = File.ReadAllBytes(file);
            var ends = new HashSet<int>();
            for (var at = 0; at < good.Length;) ends.Add(at += SavedFight.Head + BitConverter.ToInt32(good, at) + SavedFight.Foot);
            Assert.Greater(ends.Count, 10);
            var first = ends.Min();
            for (var length = 0; length < good.Length; length++)
                Assert.AreEqual(ends.Contains(length) && length > first, SavedFight.Read(good.Take(length).ToArray()) != null, "cut at " + length);
            for (var at = 0; at < good.Length; at++)
            {
                var bad = good.ToArray();
                bad[at] ^= 1;
                Assert.IsNull(SavedFight.Read(bad), "byte " + at);
            }
            Assert.IsNull(SavedFight.Read(good.Concat(good).ToArray()));
            Assert.IsNull(SavedFight.Read(good.Concat(new byte[1]).ToArray()));
            Assert.IsNull(SavedFight.Read(good.Concat(new byte[4096]).ToArray()), "an empty battery leaves zeros");

            foreach (var bad in new[] { Array.Empty<byte>(), good.Take(good.Length / 2).ToArray(), good.Take(good.Length - 1).ToArray(), new byte[500] })
            {
                File.WriteAllBytes(file, bad);
                CannotGoOn();
            }

            // The file of another fight under this name, a whole one.
            var name = SavedFight.Read(good)!.Name;
            foreach (var other in new[]
            {
                new FightName(Guid.NewGuid(), name.Token, name.AppVersion, name.ConfigHash, name.StartHash),
                new FightName(name.Player, Guid.NewGuid(), name.AppVersion, name.ConfigHash, name.StartHash),
                new FightName(name.Player, name.Token, "0.9", name.ConfigHash, name.StartHash),
                new FightName(name.Player, name.Token, name.AppVersion, "other", name.StartHash),
                new FightName(name.Player, name.Token, name.AppVersion, name.ConfigHash, name.StartHash + 1),
            })
            {
                File.WriteAllBytes(file, Named(other, SavedFight.Read(good)!.Marks[0].Hash));
                Assert.IsNotNull(SavedFight.Read(File.ReadAllBytes(file)));
                CannotGoOn();
            }

            // Nothing was lost by asking: the good one still goes on. And whoever gives up gets the energy.
            File.WriteAllBytes(file, good);
            _phone.AnotherStart();
            Assert.IsTrue(_phone.GoOn());
            Assert.AreEqual(60, _phone.Fight!.State.Tick);
            _phone.Close();
            File.WriteAllBytes(_phone.TheFile, good.Take(9).ToArray());
            CannotGoOn();
            var before = _phone.Menu.Player.Energy.Points;
            _phone.Tap("Yes");
            Assert.IsNull(_phone.Quests.Battle);
            Assert.Greater(_phone.Menu.Player.Energy.Points, before);
            Assert.IsEmpty(_phone.Kept);

            static byte[] Named(FightName name, ulong start)
            {
                ulong sum = 0;
                return SavedFight.Begin(name, start, ref sum);
            }
        }

        private void CannotGoOn()
        {
            _phone.AnotherStart();
            Assert.IsFalse(_phone.GoOn());
            Assert.AreEqual("This battle cannot go on", _phone.Menu.Part("Box").Text);
            StringAssert.Contains("energy back", _phone.Menu.Part("Box").Text2);
            Assert.IsNotNull(_phone.Quests.Battle, "only the player gives it up");
            Assert.IsTrue(_phone.Menu.Has("Close") && _phone.Menu.Has("Yes"));
            Assert.IsNull(QuestFight.Now);
        }

        /// <summary>The app was updated since, or the server has numbers that this app does not know: it says so and does not begin the fight anew.</summary>
        [Test]
        public void AnotherVersion([Values(false, true)] bool config)
        {
            _phone.Begin(Phone.Long);
            Play(60, new Thumbs(4));
            _phone.Close();
            if (config) _phone.Quests.Battle!.StartHash++;
            else _phone.AppVersion = "1.1";
            CannotGoOn();
        }

        /// <summary>A stage that only the server has: the same words, and giving it up ends it.</summary>
        [Test]
        public void AStageThatTheAppDoesNotKnow()
        {
            _phone.Begin(Phone.Long);
            _phone.Close();
            _phone.Quests.Battle!.Stage = "s9_9";
            CannotGoOn();
            _phone.Tap("Yes");
            Assert.IsNull(_phone.Quests.Battle);
        }

        /// <summary>The file is whole, and this app comes to another fight with it, as when the rules changed and nobody raised the version. Also with taps that nobody can tap.</summary>
        [Test]
        public void TheRulesChanged([Values(false, true)] bool oddTap)
        {
            _phone.Begin(Phone.Long);
            _phone.Close();
            var name = OnTheDisk()!.Name;
            var start = OnTheDisk()!.Marks[0].Hash;
            ulong sum = 0;
            var file = SavedFight.Begin(name, start, ref sum).ToList();
            var block = new byte[SavedFight.SizeOf(1)];
            var tap = new BattleInput(2, oddTap ? 9 : 0, oddTap ? 77 : 0, oddTap ? (InputAction)55 : InputAction.Skill, -9);
            file.AddRange(block.Take(SavedFight.Write(block, 3, 12345, new[] { tap }, 1, ref sum)));
            File.WriteAllBytes(_phone.TheFile, file.ToArray());
            CannotGoOn();
        }

        /// <summary>The start was paid and its answer lost, so the fight never began here. Then it begins, and nobody is told that something is broken.</summary>
        [Test]
        public void ItNeverBeganHere()
        {
            _phone.Quests.Battle = Game.Quests.Tests.QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _phone.Menu.Player.Units, 6);
            Assert.IsTrue(_phone.GoOn());
            Assert.AreEqual(0, _phone.Fight!.State.Tick);
            Assert.IsNotNull(_phone.Recorder);
        }

        /// <summary>
        /// The same with a fight that this app would play in another way, or cannot play at all: nothing on this phone is no reason to begin it. (AnotherVersion and
        /// AStageThatTheAppDoesNotKnow have a file here.)
        /// </summary>
        [Test]
        public void ItNeverBeganHereAndIsAnother([Values("stage", "numbers")] string what)
        {
            var battle = Game.Quests.Tests.QuestCalls.Make(PaperMenu.Config, new StartBattleRequest { Stage = "s1_5", Units = new long[] { 102 } }, _phone.Menu.Player.Units, 6);
            if (what == "stage") battle.Stage = "s9_9";
            else battle.StartHash++;
            _phone.Quests.Battle = battle;
            CannotGoOn();
            Assert.IsNull(_phone.Order);
        }

        /// <summary>The menus went while it caught up: no fight comes over what the player does now.</summary>
        [Test]
        public void NobodyWaitsAnyMore()
        {
            _phone.Begin(Phone.Long);
            Play(30, new Thumbs(4));
            _phone.Close();
            var turn = new System.Threading.Tasks.TaskCompletionSource<bool>();
            var goOn = QuestFight.GoOn!;
            QuestFight.GoOn = async (desk, battle, order) =>
            {
                await turn.Task;
                return await goOn(desk, battle, order);
            };
            Assert.IsFalse(_phone.GoOn(), "it catches up");
            Assert.IsFalse(_phone.Menu.Tap("Tabs/Home"), "nothing takes a tap meanwhile");
            _phone.Menu.ComeBack();
            turn.SetResult(true);
            Assert.IsNull(_phone.Order);
            Assert.IsNull(_phone.Menu.Desk.PopUp);
        }

        /// <summary>Another player signed in while it caught up: he does not get the fight of the first one.</summary>
        [Test]
        public void AnotherPlayerMeanwhile()
        {
            _phone.Begin(Phone.Long);
            Play(30, new Thumbs(4));
            _phone.Close();
            var turn = new System.Threading.Tasks.TaskCompletionSource<bool>();
            var goOn = QuestFight.GoOn!;
            QuestFight.GoOn = async (desk, battle, order) =>
            {
                var answer = await goOn(desk, battle, order);
                await turn.Task;
                return answer;
            };
            Assert.IsFalse(_phone.GoOn(), "it catches up");
            Assert.IsFalse(SignIn.IsIn, "nobody is, in these tests");
            SignIn.Enter(Guid.NewGuid(), () => DateTimeOffset.UtcNow);
            try { turn.SetResult(true); }
            finally { SignIn.Leave(); } // the tests after this one ask it too
            Assert.IsNull(_phone.Order);
            Assert.IsNull(QuestFight.Now);
            Assert.IsNull(_phone.Menu.Desk.PopUp, "and he can tap again");
        }

        /// <summary>The fight that stands somewhere in the middle goes to one scene. Whoever starts the order once more begins at the start.</summary>
        [Test]
        public void ItGoesOnOnlyOnce()
        {
            _phone.Begin(Phone.Long);
            Play(30, new Thumbs(4));
            var (order, standing) = (_phone.Order!, _phone.Fight!);
            var goesOn = new FightOrder(order.Stage, order.Party, order.Seed, standing);
            Assert.AreSame(standing, goesOn.Start(PaperMenu.Config));
            var second = goesOn.Start(PaperMenu.Config);
            Assert.AreNotSame(standing, second);
            Assert.AreEqual(0, second.State.Tick);
        }

        /// <summary>Somebody still holds the file, or cannot read it now: nothing is damaged, so he may try again and is not asked to give it up.</summary>
        [Test]
        public void HeldByAnother()
        {
            _phone.Begin(Phone.Long);
            Play(60, new Thumbs(4));
            _phone.Close();
            using (new FileStream(_phone.TheFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) NotYet();
            TryAgain(60);
        }

        /// <summary>The disk hangs while he leaves the fight, and the writer is still at it when he comes back. Two at one file would break it.</summary>
        [Test]
        public void TheOldWriterIsStillThere()
        {
            var disk = new Disk();
            _phone.Files.OpenFile = disk.Open;
            _phone.Begin(Phone.Long);
            Play(60, new Thumbs(4));
            _phone.Recorder!.Settle(5000);
            var name = OnTheDisk()!.Name;
            disk.Hold();
            Play(10, new Thumbs(5));
            var hash = _phone.Fight!.Hash;
            _phone.Recorder.Dispose();
            _phone.Menu.ComeBack();
            NotYet();
            disk.LetGo();
            _phone.WaitUntil(() => !_phone.Files.IsHeld(name), "the rest");
            TryAgain(70);
            Assert.AreEqual(hash, _phone.Fight!.Hash);
        }

        private void NotYet()
        {
            Assert.IsFalse(_phone.GoOn());
            Assert.AreEqual("Not ready yet", _phone.Menu.Part("Box").Text);
            Assert.AreEqual("Try again", _phone.Menu.Part("Yes").Text);
            Assert.IsNotNull(_phone.Quests.Battle);
        }

        private void TryAgain(int tick)
        {
            _phone.Tap("Yes");
            Assert.IsTrue(_phone.GoOnAsked());
            Assert.AreEqual(tick, _phone.Fight!.State.Tick);
        }

        // 5

        /// <summary>
        /// The longest fight there can be, to the last tick of its time: each tick is worked out once, and nothing else is played. README.md says what that
        /// costs a phone.
        /// </summary>
        [Test]
        public void IsQuick()
        {
            _phone.Files.OpenFile = new Disk().Open; // nobody waits for the real disk here
            var order = new FightOrder(Phone.Long, FightOrder.Test(PaperMenu.Config, 1).Party.Select(u => u with { MaxHealth = 2_000_000_000, Attack = 1, Equipment = new string?[3] }).ToArray(), 1);
            var fight = order.Start(PaperMenu.Config);
            var name = new FightName(Guid.NewGuid(), Guid.NewGuid(), "1.0", "config", 1);
            var thumbs = new Thumbs(1);
            using (var recorder = _phone.Files.Record(fight, name, null))
                while (!fight.IsOver)
                {
                    if (fight.State.Tick % 10 == 0) thumbs.Maybe(fight);
                    Phone.Step(fight, recorder);
                }
            var longest = PaperMenu.Config.Combat.Battle.TimeLimitMs / 1000 * SimInfo.TicksPerSecond;
            Assert.GreaterOrEqual(fight.State.Tick, longest);
            Assert.IsTrue(_phone.Files.TryRead(name, out var saved, out _));

            var again = order.Start(PaperMenu.Config);
            int ticks = 0, pictures = 0;
            again.Ticked += () => ticks++;
            again.Passed += () => pictures++;
            var clock = System.Diagnostics.Stopwatch.StartNew();
            Assert.IsNotNull(CatchUp.Play(again, saved!));
            TestContext.Out.WriteLine($"{ticks} passes in {clock.ElapsedMilliseconds} ms, {new FileInfo(_phone.TheFile).Length} bytes, {saved!.Marks.Count} marks");
            Assert.AreEqual((fight.State.Tick, fight.State.Tick), (ticks, pictures), "once each");
            Assert.LessOrEqual(ticks, longest + 1);
        }

        // 6

        /// <summary>After the result, after giving up, and when another fight begins: no file of an old fight is left. That of another player stays for a day.</summary>
        [Test]
        public void LeavesNothing()
        {
            _phone.Begin(Phone.Easy);
            _phone.ToTheEnd();
            Assert.AreEqual(1, _phone.Results.Finished.Count);
            Assert.IsEmpty(_phone.Kept, "the server knows the end");
            AfterTheFight.Keeper = new ResultKeeper(null, _ => { }); // he has seen it

            _phone.AnotherStart();
            _phone.Begin(Phone.Long);
            Play(30, new Thumbs(1));
            _phone.Close();
            Assert.AreEqual(1, _phone.Kept.Length);
            _phone.Menu.Desk.Go("Quests");
            _phone.Menu.Pass(900);
            _phone.Tap("Stage/" + Phone.Easy);
            _phone.Tap(MenuFrame.Main);
            _phone.Tap("GiveUp");
            Assert.IsEmpty(_phone.Kept, "given up");
            _phone.Tap("Close");

            // The server closed the old one itself, and this phone never heard of it.
            _phone.AnotherStart();
            _phone.Begin(Phone.Long);
            _phone.Close();
            var old = _phone.TheFile;
            var (others, stale) = (Path.Combine(_phone.Folder, Guid.NewGuid().ToString("N") + "-a.taps"), Path.Combine(_phone.Folder, Guid.NewGuid().ToString("N") + "-b.taps"));
            File.WriteAllText(others, "");
            File.WriteAllText(stale, "");
            File.SetLastWriteTimeUtc(stale, DateTime.UtcNow.AddDays(-2));
            _phone.Quests.Battle = null;
            _phone.Begin(Phone.Long);
            _phone.Recorder!.Settle();
            Assert.AreEqual(2, _phone.Kept.Length);
            Assert.IsFalse(File.Exists(old) || File.Exists(stale));
            Assert.IsTrue(File.Exists(others));
        }

        /// <summary>Nobody knows whether it was given up: the taps stay, or giving up without a net would be a way to the start.</summary>
        [Test]
        public void AnUnsureEndKeepsTheTaps()
        {
            _phone.Begin(Phone.Long);
            Play(50, new Thumbs(4));
            var hash = _phone.Fight!.Hash;
            _phone.Close();
            _phone.Menu.Server.Offline = true;
            QuestFight.GiveUp(_phone.Menu.Desk, _phone.Quests.Battle!);
            _phone.Menu.Pass(900);
            _phone.Menu.Server.TimeMs -= 3_600_000; // the phone does not send it any more then, and asks nobody
            _phone.Menu.Server.Offline = false;
            _phone.Tap("Yes");
            Assert.IsNotNull(_phone.Quests.Battle);
            _phone.Tap("Close");
            Assert.IsTrue(_phone.GoOn());
            Assert.AreEqual(hash, _phone.Fight!.Hash);
        }

        /// <summary>The test fight is not the server's, so nothing of it is kept.</summary>
        [Test]
        public void OnlyFightsOfTheServer()
        {
            _phone.Begin(Phone.Easy);
            var other = new FightOrder(_phone.Order!.Stage, _phone.Order.Party, _phone.Order.Seed + 1);
            Assert.IsNull(_phone.Fights.Began(other, other.Start(PaperMenu.Config)));
            Assert.IsNull(_phone.Fights.Began(null, _phone.Fight!));
        }

        [Test]
        public void EveryTextIsThere()
        {
            foreach (var id in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static).Select(f => (string)f.GetValue(null)!)) Assert.IsTrue(PaperMenu.Words.HasText(id), id);
        }
    }
}
