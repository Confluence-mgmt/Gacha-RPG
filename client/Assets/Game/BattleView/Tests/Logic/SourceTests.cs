using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Game.Config;
using Game.Sim;
using NUnit.Framework;

namespace Game.BattleView.Tests
{
    /// <summary>A fight that somebody else runs. The other one is the same sim, played ahead tick by tick.</summary>
    public sealed class SourceTests
    {
        private const float OneTick = 1f / SimInfo.TicksPerSecond;

        private static readonly Lazy<GameConfig> Shipped = new Lazy<GameConfig>(() => ConfigLoader.Load(ConfigFiles.FromFolder(InRepo("config"))));

        /// <summary>Plays what it is told and says so. Its hash can be made wrong.</summary>
        private sealed class Other : IFightSource
        {
            private readonly Battle _battle;
            private readonly List<BattleInput> _inputs = new List<BattleInput>(), _next = new List<BattleInput>();
            private readonly Dictionary<int, ulong> _hashes = new Dictionary<int, ulong>();

            public Other(Battle battle) => _battle = battle;

            public int Tick => _battle.State.Tick + Beyond;
            public int Beyond { get; set; }
            public bool IsOver => _battle.State.Outcome != BattleOutcome.Running;
            public IReadOnlyList<BattleInput> Inputs => _inputs;
            public List<BattleInput> Pressed { get; } = new List<BattleInput>();
            public List<int> Wrong { get; } = new List<int>();
            public int? LiesAt { get; set; }
            public Action<Fight>? OnBegin { get; set; }
            public Action? OnPass { get; set; }

            public void Play(int ticks)
            {
                for (var i = 0; i < ticks && !IsOver; i++)
                {
                    foreach (var one in _next) _inputs.Add(new BattleInput(Tick + 1, one.PlayerSlot, one.UnitSlot, one.Action, one.TargetSlot));
                    var now = _inputs.Skip(_inputs.Count - _next.Count).ToArray();
                    _next.Clear();
                    _battle.Step(now);
                    _hashes[Tick] = _battle.StateHash();
                }
            }

            public void Tap(BattleInput input) => _next.Add(input);
            public ulong? HashAfter(int tick) => tick == LiesAt ? 1UL : _hashes.TryGetValue(tick, out var hash) ? hash : (ulong?)null;
            public void Begins(Fight fight) => OnBegin?.Invoke(fight);
            public void Press(BattleInput input) => Pressed.Add(input);
            public void Pass(float seconds) => OnPass?.Invoke();
            public void Differs(int tick) => Wrong.Add(tick);
        }

        private static (Fight Fight, Other Other) Start(int ahead = 0)
        {
            var test = FightOrder.Test(Shipped.Value, 5);
            var alone = test.Start(Shipped.Value);
            var other = new Other(Battle.Create(alone.Rules, alone.Setup, alone.Seed));
            other.Play(ahead);
            var flow = alone.Rules.Flow;
            var order = new FightOrder(test.Stage, test.Party, test.Seed, new Together(other, 0, (flow.ArtsChainTicks, flow.ArtsChainStepBp, flow.ArtsChainMaxBp), Array.Empty<string>()));
            return (order.Start(Shipped.Value), other);
        }

        [Test]
        public void NothingIsPlayedBeforeItIsTold()
        {
            var (fight, other) = Start();
            for (var i = 0; i < 300; i++) fight.Pass(OneTick);
            Assert.AreEqual(0, fight.State.Tick);
            other.Play(3);
            for (var i = 0; i < 30; i++) fight.Pass(OneTick);
            Assert.AreEqual(3, fight.State.Tick);
        }

        /// <summary>To the end, news in threes, and the party does not come in for so long that it is behind from the start.</summary>
        [Test]
        public void ItIsTheSameFightToTheEnd()
        {
            var (fight, other) = Start();
            var most = 0;
            for (var i = 0; i < 40_000 && !fight.IsOver; i++)
            {
                if (i % 6 == 0) other.Play(3);
                if (i == 600) other.Tap(BattleInput.SetAuto(0, 0, 0, AutoSlot.Skill, AutoMode.On));
                fight.Pass(1f / 60);
                most = Math.Max(most, other.Tick - fight.State.Tick);
            }
            Assert.IsTrue(fight.IsOver && other.IsOver);
            Assert.AreEqual(other.Tick, fight.State.Tick);
            Assert.AreEqual(other.HashAfter(other.Tick), fight.Hash);
            Assert.LessOrEqual(most, Fight.FasterFrom, "the ways between the battles do not hold it");
            Assert.AreEqual(1, fight.Inputs.Count);
            CollectionAssert.IsEmpty(other.Wrong);
        }

        /// <summary>Over there it goes on, so the phone went another way, whatever the hash said.</summary>
        [Test]
        public void AnEndThatIsNoneOverThereIsSaid()
        {
            var (fight, other) = Start();
            other.Play(40_000);
            var end = other.Tick;
            other.Beyond = 3;
            for (var i = 0; i < 40_000 && !fight.IsOver; i++) fight.Pass(OneTick);
            fight.Pass(OneTick);
            fight.Pass(OneTick);
            CollectionAssert.AreEqual(new[] { end }, other.Wrong);
        }

        [Test]
        public void ATapGoesToTheOtherAndNotIntoTheSim()
        {
            var (fight, other) = Start();
            var tap = BattleInput.SetAuto(0, 0, 0, AutoSlot.Skill, AutoMode.On);
            fight.Press(tap);
            fight.Press(BattleInput.Continue(0, 0));
            Assert.AreEqual(1, other.Pressed.Count);
            CollectionAssert.IsEmpty(fight.Waiting);
            other.Play(6);
            for (var i = 0; i < 10; i++) fight.Pass(OneTick);
            CollectionAssert.IsEmpty(fight.Inputs, "it has not come back");
            other.Tap(tap);
            other.Play(3);
            for (var i = 0; i < 10; i++) fight.Pass(OneTick);
            Assert.AreEqual(7, fight.Inputs.Single().Tick);
            Assert.AreEqual(other.HashAfter(9), fight.Hash);
        }

        /// <summary>Joined in the middle: it is there when the first picture comes, and only whoever adds up has heard of the ticks before.</summary>
        [Test]
        public void ItBeginsWhereTheOtherIs()
        {
            var test = FightOrder.Test(Shipped.Value, 5);
            var alone = test.Start(Shipped.Value);
            var other = new Other(Battle.Create(alone.Rules, alone.Setup, alone.Seed));
            other.Play(900);
            var (seen, skipped) = (0, 0);
            other.OnBegin = f =>
            {
                f.Ticked += () => seen++;
                f.Skipped += () => skipped++;
            };
            var fight = new Fight(alone.Rules, alone.Setup, alone.Seed, alone.Figures.Select(f => f.Id).ToArray(), new[] { 1 }, other);
            fight.SkipAll();
            Assert.AreEqual((900, 0, 900), (fight.State.Tick, seen, skipped));
            Assert.AreEqual(other.HashAfter(900), fight.Hash);
            Assert.AreEqual(MomentKind.None, fight.Moment.Kind);
        }

        /// <summary>After the app was away: no picture plays more than its share, nothing of it is seen, and then it goes on as before.</summary>
        [Test]
        public void ALongWayBehindIsSkippedInPieces()
        {
            var (fight, other) = Start();
            var (seen, skipped, most) = (0, 0, 0);
            fight.Ticked += () => seen++;
            fight.Skipped += () => skipped++;
            other.Play(700);
            for (var i = 0; i < 20 && fight.State.Tick < 700; i++)
            {
                var before = fight.State.Tick;
                fight.Pass(1f / 60);
                most = Math.Max(most, fight.State.Tick - before);
                CollectionAssert.IsEmpty(fight.Strikes);
            }
            Assert.AreEqual((700, 0, 700), (fight.State.Tick, seen, skipped));
            Assert.LessOrEqual(most, Fight.MostSkipped);
            other.Play(3);
            for (var i = 0; i < 10; i++) fight.Pass(1f / 60);
            Assert.AreEqual((703, 3), (fight.State.Tick, seen));
        }

        /// <summary>A little behind it hurries, and everything is seen.</summary>
        [Test]
        public void ALittleBehindItHurries()
        {
            var (fight, other) = Start();
            var skipped = 0;
            fight.Skipped += () => skipped++;
            other.Play(Fight.SkipsFrom - 2);
            for (var i = 0; i < 40; i++) fight.Pass(1f / 60);
            Assert.AreEqual(other.Tick, fight.State.Tick, "25 ticks take 50 pictures at the usual speed");
            Assert.AreEqual(0, skipped);
        }

        /// <summary>Neither the pause nor a text nor a cut-in: the server waits for nobody.</summary>
        [Test]
        public void NothingHoldsIt()
        {
            var (fight, other) = Start();
            other.Play(6);
            foreach (Hold hold in Enum.GetValues(typeof(Hold))) fight.Clock.Set(hold, true);
            for (var i = 0; i < 20; i++) fight.Pass(1f / 60);
            Assert.AreEqual(6, fight.State.Tick);
        }

        [Test]
        public void ADifferenceIsSaidOnceAndNothingGoesOn()
        {
            var (fight, other) = Start();
            other.LiesAt = 30;
            for (var i = 0; i < 60; i++)
            {
                other.Play(3);
                fight.Pass(.1f);
            }
            CollectionAssert.AreEqual(new[] { 30 }, other.Wrong);
            Assert.AreEqual(30, fight.State.Tick);
            fight.Press(BattleInput.SetAuto(0, 0, 0, AutoSlot.Skill, AutoMode.On));
            CollectionAssert.IsEmpty(other.Pressed);
        }

        private static string InRepo(string path)
        {
            var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
            while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "strings"))) folder = folder.Parent;
            return Path.Combine(folder!.FullName, path);
        }
    }
}
