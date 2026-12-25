using System;
using System.Diagnostics;
using System.Linq;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;
using static Game.Sim.Tests.FightKit;

namespace Game.Sim.Tests
{
    /// <summary>
    /// What it costs the server to play a battle again. A clock alone would go red on a busy machine, so the battle is measured
    /// against plain work of the same machine, taken right before and after it. The time itself is printed.
    /// </summary>
    public class ReplayCostTests : IClassFixture<ReplayCostTests.Printer>
    {
        private const int Minutes3 = 3 * 60 * SimInfo.TicksPerSecond;
        private const int Rounds = 12;

        /// <summary>
        /// How many numbers the hasher takes in the time of one tick, at most. GitHub gives fast and slow machines: on 2026-12-25 the
        /// battle was worth 7,464 on one (103 ms) and 6,989 on another (243.5 ms). On the slow one 300 ms are 8,611, so this is the limit.
        /// </summary>
        private const int MostWorkPerTick = 8_600;

        private readonly Printer _printer;

        public ReplayCostTests(Printer printer) => _printer = printer;

        /// <summary>What a test writes for itself is shown only when it fails. This goes into the log of every run.</summary>
        public sealed class Printer
        {
            private readonly IMessageSink _log;

            public Printer(IMessageSink log) => _log = log;

            public void Print(string text) => _log.OnMessage(new DiagnosticMessage(text));
        }

        [Fact]
        public void UnderBudget()
        {
            double unit = double.MaxValue, fight = double.MaxValue;
            for (int round = 0; round < Rounds; round++)
            {
                unit = Math.Min(unit, Time(Reference) / ReferenceCount);
                fight = Math.Min(fight, Time(Replay));
            }

            double work = fight / Minutes3 / unit;
            _printer.Print($"replay: 3 minutes in {fight:F1} ms, {fight / Minutes3 * 1_000:F1} us a tick, worth {work:F0} numbers of {unit * 1e6:F2} ns");
            Assert.True(work < MostWorkPerTick, $"a tick costs {work:F0}, more than {MostWorkPerTick}; 3 minutes took {fight:F1} ms");
        }

        // Waste for the collector is what makes a server slow under load, and no clock sees it here.
        [Fact]
        public void ATickLeavesNoGarbage()
        {
            Battle battle = Long();
            // Until all lists have their size.
            for (int i = 0; i < Minutes3 / 2; i++) battle.Step();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < Minutes3 / 2; i++) battle.Step();
            long perTick = (GC.GetAllocatedBytesForCurrentThread() - before) / (Minutes3 / 2);
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
            Assert.True(perTick < 64, $"{perTick} bytes a tick");
        }

        private const int ReferenceCount = 2_000_000;

        private static void Reference()
        {
            var hash = new StateHasher();
            for (int i = 0; i < ReferenceCount; i++) hash.Add(i);
            Assert.NotEqual(0UL, hash.Value);
        }

        private static void Replay()
        {
            Battle battle = Long();
            for (int i = 0; i < Minutes3; i++) battle.Step();
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
            Assert.NotEqual(0UL, battle.StateHash());
        }

        /// <summary>The full fight, all of it in the last wave with three enemies, and nobody ever falls.</summary>
        private static Battle Long()
        {
            BattleSetup setup = Setup();
            UnitSetup Tough(UnitSetup unit) => unit with { Unit = unit.Unit with { MaxHealth = 1_000_000_000_000 } };
            return Start(setup with
            {
                Players = setup.Players.Select(Tough).ToArray(),
                Waves = new[] { new WaveSetup { Enemies = setup.Waves[^1].Enemies.Append(setup.Waves[0].Enemies[0]).Select(Tough).ToArray() } },
            });
        }

        private static double Time(Action action)
        {
            long start = Stopwatch.GetTimestamp();
            action();
            return Stopwatch.GetElapsedTime(start).TotalMilliseconds;
        }
    }
}
