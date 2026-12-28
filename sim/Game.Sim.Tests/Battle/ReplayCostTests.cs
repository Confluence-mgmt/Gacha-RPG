using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;
using static Game.Sim.Tests.FightKit;

namespace Game.Sim.Tests
{
    /// <summary>
    /// What it costs the server to play a battle again. A clock would go red on a busy machine: it goes on while the thread waits for a core. So this counts the time that
    /// this one thread had a core, and against plain work of the same machine, taken right before and after it. The time itself is printed.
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

        /// <summary>Also with the heroes whose bonuses ask something in every tick or at every hit (T-129), grow with health that never stands still, and heal by damage (T-133).</summary>
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void UnderBudget(bool asks)
        {
            var (unit, fight, work) = Measure(Rounds, () => Replay(asks));
            _printer.Print($"replay{(asks ? " that asks" : "")}: 3 minutes in {fight:F1} ms, {fight / Minutes3 * 1_000:F1} us a tick, worth {work:F0} numbers of {unit * 1e6:F2} ns");
            Assert.True(work < MostWorkPerTick, $"a tick costs {work:F0}, more than {MostWorkPerTick}; 3 minutes took {fight:F1} ms");
        }

        /// <summary>A fight of the Arena, where eight play by auto rules and not four (T-070). The same limit.</summary>
        [Fact]
        public void TwoTeamsAreUnderBudget()
        {
            var (unit, fight, work) = Measure(Rounds, () => Replay(false, isTeam: true));
            _printer.Print($"replay of two teams: 3 minutes in {fight:F1} ms, worth {work:F0} numbers of {unit * 1e6:F2} ns");
            Assert.True(work < MostWorkPerTick, $"a tick costs {work:F0}, more than {MostWorkPerTick}; 3 minutes took {fight:F1} ms");
        }

        /// <summary>A sim that needs the whole limit more for each tick is found on every machine, whatever the battle itself costs there.</summary>
        [Fact]
        public void ASlowerReplayIsOverBudget()
        {
            double work = Measure(3, () =>
            {
                Replay(false);
                Hash(Minutes3 * MostWorkPerTick);
            }).Work;
            Assert.True(work > MostWorkPerTick, $"a tick costs {work:F0}, and that would be let through");
        }

        /// <summary>Waiting is no work: a thread that sleeps costs nothing here, whatever the clock says.</summary>
        [Fact]
        public void WaitingDoesNotCount() => Assert.InRange(Time(() => Thread.Sleep(300)), 0, 100);

        // Waste for the collector is what makes a server slow under load, and no clock sees it here.
        [Theory]
        [InlineData(false)]
        [InlineData(true)]
        public void ATickLeavesNoGarbage(bool asks)
        {
            Battle battle = Long(asks);
            // Until all lists have their size.
            for (int i = 0; i < Minutes3 / 2; i++) battle.Step();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < Minutes3 / 2; i++) battle.Step();
            long perTick = (GC.GetAllocatedBytesForCurrentThread() - before) / (Minutes3 / 2);
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
            Assert.True(perTick < 64, $"{perTick} bytes a tick");
        }

        private const int ReferenceCount = 2_000_000;

        private static (double Unit, double Fight, double Work) Measure(int rounds, Action replay)
        {
            double unit = double.MaxValue, fight = double.MaxValue;
            for (int round = 0; round < rounds; round++)
            {
                unit = Math.Min(unit, Time(() => Hash(ReferenceCount)) / ReferenceCount);
                fight = Math.Min(fight, Time(replay));
            }

            return (unit, fight, fight / Minutes3 / unit);
        }

        private static void Hash(int count)
        {
            var hash = new StateHasher();
            for (int i = 0; i < count; i++) hash.Add(i);
            Assert.NotEqual(0UL, hash.Value);
        }

        private static void Replay(bool asks, bool isTeam = false)
        {
            Battle battle = Long(asks, isTeam);
            for (int i = 0; i < Minutes3; i++) battle.Step();
            Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
            Assert.NotEqual(0UL, battle.StateHash());
        }

        private static readonly BattleConfig Rules = Kit.Config with { Status = Kit.Config.Status with { HealByDamageMaxBp = 500 } };

        /// <summary>The full fight, all of it in the last wave with three enemies, and nobody ever falls.</summary>
        private static Battle Long(bool asks, bool isTeam = false)
        {
            BattleSetup setup = Setup();
            UnitSetup Tough(UnitSetup unit) => unit with { Unit = unit.Unit with { MaxHealth = 1_000_000_000_000 } };
            return Start(config: Rules, setup: setup with
            {
                Players = setup.Players.Select(Tough).Select((unit, i) => asks ? unit with { Unit = unit.Unit with { Passives = unit.Unit.Passives.Concat(Asking(i)).ToArray() } } : unit).ToArray(),
                Waves = isTeam ? new[] { new WaveSetup { IsTeam = true, Enemies = setup.Players.Select(Tough).Select(unit => unit with { StartX = 20_000 - unit.StartX }).ToArray() } } : new[] { new WaveSetup { Enemies = setup.Waves[^1].Enemies.Append(setup.Waves[0].Enemies[0]).Select(Tough).ToArray() } },
            });
        }

        /// <summary>
        /// The four of docs/tickets/first-ten.md who ask most, everything all the time: Maren, Veska, Rusk, Garrick. Four bonuses for each of the team would be another matter:
        /// 48 lasting ones cost 1,400 also when none of them asks anything.
        /// </summary>
        private static EffectConfig[] Asking(int unit)
        {
            EffectConfig Bonus(int id, StatKind stat, ConditionKind kind, int shareBp = 0) => Buff(9_000 + (10 * unit) + id, stat, 1_000, SimInfo.Forever) with
            {
                OnlyIf = new EffectCondition { Kind = kind, ShareBp = shareBp, StatusKind = StatusKind.Bleed, Level = 2 },
            };
            return unit switch
            {
                0 => new[] { Bonus(1, StatKind.DamageUp, ConditionKind.EnemyHealthUnder, 5_001) with { Target = EffectTarget.AllAllies } },
                1 => new[]
                {
                    Bonus(1, StatKind.IgnoreDefense, ConditionKind.NoAilment),
                    Buff(9_012, StatKind.DamageUp, 6_000, SimInfo.Forever) with { MostAtHealthBp = 3_000 },
                    Buff(9_013, StatKind.AttackUp, 7_500, SimInfo.Forever) with { MostAtHealthBp = 3_000 },
                    // Down and up again, so that both are worked out anew each second.
                    new EffectConfig { Id = 9_014, Kind = EffectKind.Drain, Target = EffectTarget.Self, RateBp = 100, Basis = AmountBasis.TargetMaxHealth, DurationTicks = SimInfo.Forever },
                },
                2 => new[]
                {
                    Bonus(1, StatKind.FreezeResist, ConditionKind.OwnHealthAtLeast, 8_000), Bonus(2, StatKind.ParalysisResist, ConditionKind.OwnHealthAtLeast, 8_000),
                    Bonus(3, StatKind.CriticalRate, ConditionKind.EnemyBroken),
                },
                _ => new[] { Bonus(1, StatKind.DamageUp, ConditionKind.EnemyHasStatus), Bonus(2, StatKind.HealByDamage, ConditionKind.EnemyHasStatus) },
            };
        }

        private static double Time(Action action)
        {
            double start = ThreadMs();
            action();
            return ThreadMs() - start;
        }

        /// <summary>
        /// How long this thread has had a core. .NET tells that only of the whole process, in which other tests run at the same time. So it is asked from the system: "man clock_gettime",
        /// CLOCK_THREAD_CPUTIME_ID. Windows has another way to say it, and nobody runs this there: it would get the clock.
        /// </summary>
        private static double ThreadMs()
        {
            if (OperatingSystem.IsWindows()) return Stopwatch.GetElapsedTime(0).TotalMilliseconds;
            Assert.Equal(0, ClockGetTime(OperatingSystem.IsMacOS() ? 16 : 3, out var time));
            return time.Seconds * 1_000.0 + time.Nanoseconds / 1e6;
        }

        [DllImport("libc", EntryPoint = "clock_gettime")]
        private static extern int ClockGetTime(int clock, out TimeSpec time);

        [StructLayout(LayoutKind.Sequential)]
        private struct TimeSpec
        {
            public nint Seconds;
            public nint Nanoseconds;
        }
    }
}
