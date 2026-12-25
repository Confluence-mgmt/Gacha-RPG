using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    public class BossOrbTests
    {
        private const int Boss = 1;

        private static readonly UnitConfig Caster = Kit.Boss with { Actions = new[] { Kit.Action(ActionSlot.BossAttack) } };

        private readonly FakeActions _actions = new FakeActions();

        private BattleContext Start(params UnitConfig[] bosses) => Start(BreakTestRules.Spec, bosses);

        private BattleContext Start(BreakRules rules, params UnitConfig[] bosses) => Kit.Context(
            Kit.Fakes(breaks: new BreakModule(), actions: _actions),
            Kit.Setup(new[] { Kit.Unit }, bosses.Length == 0 ? new[] { Caster } : bosses),
            Kit.Config with { Break = rules });

        /// <summary>Plays up to and including this tick. Between steps 3 and 8 the test can do something.</summary>
        private static List<BattleEvent> PlayTo(BattleContext ctx, int tick, System.Action? onLastTick = null)
        {
            var events = new List<BattleEvent>();
            while (ctx.Tick < tick)
            {
                ctx.NextTick();
                ctx.Modules.Break.AdvanceBossGauge(ctx);
                if (ctx.Tick == tick) onLastTick?.Invoke();
                ctx.Modules.Break.AdvanceBreakTimers(ctx);
                events.AddRange(ctx.Events.All());
            }

            return events;
        }

        private static (int, BattleEventType, long)[] Short(IEnumerable<BattleEvent> events) =>
            events.Select(e => (e.Tick, e.Type, e.Amount)).ToArray();

        [Fact]
        public void Cadence()
        {
            BattleContext ctx = Start();
            (int, BattleEventType, long)[] Round(int start) => new[]
            {
                (start + 150, BattleEventType.BossOrbFilled, 1L),
                (start + 300, BattleEventType.BossOrbFilled, 2L),
                (start + 450, BattleEventType.BossOrbFilled, 3L),
                (start + 600, BattleEventType.BossOrbFilled, 4L),
                (start + 750, BattleEventType.BossOrbFilled, 5L),
                (start + 750, BattleEventType.BossWarning, 60L),
                (start + 810, BattleEventType.BossOrbsEmptied, 0L),
            };

            List<BattleEvent> events = PlayTo(ctx, 809);
            Assert.Empty(_actions.Started);
            events.AddRange(PlayTo(ctx, 810));
            Assert.Equal((Boss, ActionSlot.BossAttack, null), Assert.Single(_actions.Started));
            Assert.Equal(0, ctx.State.Units[Boss].Break.Orbs);

            // And the same once more.
            events.AddRange(PlayTo(ctx, 1_620));
            Assert.Equal(2, _actions.Started.Count);
            Assert.Equal(Round(0).Concat(Round(810)), Short(events));
            Assert.All(events, e => Assert.Equal(Boss, e.Target));
        }

        [Fact]
        public void OwnOrbTime()
        {
            BattleContext ctx = Start(Caster with { Break = new BreakSpec { OrbTicks = 90 } });
            Assert.Equal(
                new[] { 90, 180, 270, 360, 450 },
                PlayTo(ctx, 460).Where(e => e.Type == BattleEventType.BossOrbFilled).Select(e => e.Tick));
        }

        [Fact]
        public void EachBossHasItsOwnGauge()
        {
            // Orbs every 90 and every 100 ticks: casts at 5 x 90 + 60 and 5 x 100 + 60.
            BattleContext ctx = Start(
                Caster with { Break = new BreakSpec { BarMax = 1_000, OrbTicks = 90 } },
                Caster with { Break = new BreakSpec { BarMax = 1_000, OrbTicks = 100 } });
            List<BattleEvent> events = PlayTo(ctx, 505, () =>
                ctx.Modules.Break.AddBreakDamage(ctx, ctx.State.Units[0], ctx.State.Units[Boss], 1_000));
            Assert.Equal(new[] { 90, 180, 270, 360, 450 }, OrbTicksOf(Boss));
            Assert.Equal(new[] { 100, 200, 300, 400, 500 }, OrbTicksOf(Boss + 1));
            Assert.Equal((505, Boss), Assert.Single(events.Where(e => e.Type == BattleEventType.BossOrbsEmptied).Select(e => (e.Tick, e.Target))));
            Assert.Equal((0, 5), (ctx.State.Units[Boss].Break.Orbs, ctx.State.Units[Boss + 1].Break.Orbs));

            PlayTo(ctx, 559);
            Assert.Empty(_actions.Started);
            PlayTo(ctx, 560);
            Assert.Equal((Boss + 1, ActionSlot.BossAttack, null), Assert.Single(_actions.Started));

            int[] OrbTicksOf(int boss) =>
                events.Where(e => e.Type == BattleEventType.BossOrbFilled && e.Target == boss).Select(e => e.Tick).ToArray();
        }

        [Fact]
        public void TwoBrokenBossesBothStopAndRecover()
        {
            BattleContext ctx = Start(Caster, Caster);
            List<BattleEvent> events = PlayTo(ctx, 200, () =>
            {
                foreach (int boss in new[] { Boss, Boss + 1 })
                    ctx.Modules.Break.AddBreakDamage(ctx, ctx.State.Units[0], ctx.State.Units[boss], 1_000);
            });
            Assert.Equal(new[] { Boss, Boss + 1 }, events.Where(e => e.Type == BattleEventType.BossOrbsEmptied).Select(e => e.Target));
            events = PlayTo(ctx, 500);
            Assert.All(events, e => Assert.Equal((500, BattleEventType.BreakRecovered), (e.Tick, e.Type)));
            Assert.Equal(new[] { Boss, Boss + 1 }, events.Select(e => e.Target));
        }

        [Theory]
        [InlineData(false, StatusKind.Freeze)]
        [InlineData(true, StatusKind.Paralysis)]
        public void ConfigDecidesWhatCancels(bool brokenCancels, StatusKind onlyStun)
        {
            BreakRules rules = BreakTestRules.Spec with { BrokenCancelsCast = brokenCancels, CastCancelledBy = new[] { onlyStun } };
            Assert.Equal(brokenCancels ? 0 : 5, OrbsAfter(ctx =>
                ctx.Modules.Break.AddBreakDamage(ctx, ctx.State.Units[0], ctx.State.Units[Boss], 1_000)));
            foreach (StatusKind stun in new[] { StatusKind.Paralysis, StatusKind.Freeze, StatusKind.Faint })
                Assert.Equal(stun == onlyStun ? 0 : 5, OrbsAfter(ctx => ctx.State.Units[Boss].Status.Set(stun, true)));

            // In the middle of the warning, and one tick more for step 3 to see it too.
            int OrbsAfter(System.Action<BattleContext> cause)
            {
                BattleContext ctx = Start(rules);
                PlayTo(ctx, 780, () => cause(ctx));
                PlayTo(ctx, 781);
                return ctx.State.Units[Boss].Break.Orbs;
            }
        }

        [Theory]
        [InlineData(ActionRefusal.Busy)]
        [InlineData(ActionRefusal.CannotAct)]
        [InlineData(ActionRefusal.OnCooldown)]
        public void WaitsUntilTheBossIsFree(ActionRefusal refusal)
        {
            BattleContext ctx = Start();
            _actions.Answer = (_, _) => refusal;
            PlayTo(ctx, 830);
            Assert.Equal(5, ctx.State.Units[Boss].Break.Orbs);
            _actions.Answer = null;
            Assert.Equal(new[] { (831, BattleEventType.BossOrbsEmptied, 0L) }, Short(PlayTo(ctx, 831)));
            Assert.Single(_actions.Started);
            Assert.Equal(831 + 150, PlayTo(ctx, 1_000).Single().Tick);
        }

        [Theory]
        [InlineData(null)]
        [InlineData(StatusKind.Paralysis)]
        [InlineData(StatusKind.Freeze)]
        [InlineData(StatusKind.Faint)]
        public void Cancel(StatusKind? stun)
        {
            // In the middle of the warning.
            BattleContext ctx = Start();
            UnitState boss = ctx.State.Units[Boss];
            PlayTo(ctx, 779);
            Assert.Equal(5, boss.Break.Orbs);
            List<BattleEvent> events = PlayTo(ctx, 780, () =>
            {
                if (stun is { } kind) boss.Status.Set(kind, true);
                else ctx.Modules.Break.AddBreakDamage(ctx, ctx.State.Units[0], boss, 1_000);
            });
            Assert.Single(events, e => e.Type == BattleEventType.BossOrbsEmptied);
            Assert.Equal(0, boss.Break.Orbs);

            // Nothing fills until it is over, and then the first orb takes its whole time.
            Assert.Empty(PlayTo(ctx, 1_079));
            events = PlayTo(ctx, 1_080, () =>
            {
                if (stun is { } kind) boss.Status.Set(kind, false);
            });
            Assert.Equal(stun == null ? 1 : 0, events.Count);
            Assert.Empty(_actions.Started);
            Assert.Equal(new[] { (1_230, BattleEventType.BossOrbFilled, 1L) }, Short(PlayTo(ctx, 1_230)));
        }

        [Fact]
        public void OtherStatusesDoNotCancel()
        {
            BattleContext ctx = Start();
            foreach (StatusKind kind in new[] { StatusKind.Poison, StatusKind.Seal, StatusKind.Curse, StatusKind.Blind })
                ctx.State.Units[Boss].Status.Set(kind, true);
            PlayTo(ctx, 810);
            Assert.Single(_actions.Started);
        }

        [Fact]
        public void BreakingStopsTheBigAttackUnderWay()
        {
            // The whole flow: the big attack would strike 10 ticks after its start. The break comes 5 ticks after its start.
            UnitConfig boss = Kit.Boss with
            {
                Break = new BreakSpec { BarMax = 1_000, OrbTicks = 2 },
                Actions = new[]
                {
                    Kit.Action(ActionSlot.BossAttack) with { DurationTicks = 20, Hits = new[] { new HitConfig { AtTick = 10, RateBp = 1 } } },
                },
            };
            UnitConfig breaker = Kit.Unit with
            {
                Actions = new[] { Kit.Action(ActionSlot.Skill) with { Hits = new[] { new HitConfig { BreakDamage = 1_000 } } } },
            };
            Assert.Equal(1, HitsOnPlayer(false));
            Assert.Equal(0, HitsOnPlayer(true));

            int HitsOnPlayer(bool breakIt)
            {
                Battle battle = Battle.Create(Kit.Config, Kit.Setup(new[] { breaker }, boss), 1, Kit.Fakes(breaks: new BreakModule()));
                int hits = 0;
                for (int tick = 1; tick <= 85; tick++)
                {
                    if (breakIt && tick == 75) battle.Step(new[] { new BattleInput(tick, 0, 0, InputAction.Skill, -1) });
                    else battle.Step();
                    if (tick == 70) Assert.Single(battle.Events.All(BattleEventType.ActionStarted));
                    if (breakIt && tick == 76) Assert.Single(battle.Events.All(BattleEventType.ActionCancelled));
                    hits += battle.Events.All(BattleEventType.Hit).Count(e => e.Target == 0);
                }

                return hits;
            }
        }

        [Fact]
        public void OnlyBossesWithABigAttackHaveOrbs()
        {
            Assert.Empty(PlayTo(Start(Kit.Boss), 900));
            Assert.Empty(PlayTo(Start(Caster with { IsBoss = false }), 900));
        }

        [Fact]
        public void CountsFromTheArrivalOfTheWave()
        {
            BattleSetup setup = Kit.Setup(new[] { Kit.Unit }, Kit.Unit) with { Waves = new[] { Kit.Wave(Kit.Unit), Kit.Wave(Caster) } };
            BattleContext ctx = Kit.Context(Kit.Fakes(breaks: new BreakModule(), actions: _actions), setup);
            Assert.Empty(PlayTo(ctx, 400));
            Assert.Equal(1_000, ctx.State.Units[2].Break.Bar);
            WaveFlow.StartWave(ctx, 1);
            Assert.Equal(new[] { (550, BattleEventType.BossOrbFilled, 1L) }, Short(PlayTo(ctx, 550)));
        }

        [Fact]
        public void AFallEmptiesTheOrbs()
        {
            BattleContext ctx = Start();
            UnitState boss = ctx.State.Units[Boss];
            PlayTo(ctx, 790);
            ctx.Modules.OnDeath(ctx, boss);
            boss.Alive = false;
            Assert.Equal(0, boss.Break.Orbs);
            Assert.Empty(PlayTo(ctx, 1_000));
            boss.Alive = true;
            ctx.Modules.OnRevive(ctx, boss);
            Assert.Equal(1_150, PlayTo(ctx, 1_150).Single().Tick);
        }
    }
}
