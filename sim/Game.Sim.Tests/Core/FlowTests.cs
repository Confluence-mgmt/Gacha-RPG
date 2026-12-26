using System.Linq;
using Xunit;

namespace Game.Sim.Tests
{
    /// <summary>The way of a hit and of an effect through the seams, with fakes on the other side.</summary>
    public class FlowTests
    {
        private static readonly EffectConfig Freeze = new EffectConfig { Id = 9, Kind = EffectKind.Ailment, StatusKind = StatusKind.Freeze };

        private static readonly ActionConfig Strike = Kit.Action(ActionSlot.Skill) with
        {
            Hits = new[] { new HitConfig { RateBp = 20_000, BreakDamage = 700, Effects = new[] { Freeze } } },
        };

        [Fact]
        public void HitGoesThroughCoverBarrierBreakAndEffects()
        {
            var status = new FakeStatus { Absorbs = 30 };
            var breaks = new FakeBreak();
            var gauge = new FakeGauge();
            Battle battle = Fight(Kit.Fakes(status: status, breaks: breaks, gauge: gauge), Kit.Boss, Kit.Unit);
            UnitState boss = battle.State.Units[1], defender = battle.State.Units[2];
            status.Redirect = target => target == boss ? defender : target;
            defender.Break.IsBroken = true;

            battle.Step(new[] { new BattleInput(1, 0, 0, InputAction.Skill, 0) });

            BattleEvent hit = Assert.Single(battle.Events.All(BattleEventType.Hit));
            Assert.Equal((0, 2, 70L, 100L, HitFlags.Covered), (hit.Source, hit.Target, hit.Amount, hit.Extra, hit.Flags));
            Assert.Equal((100_000L, 930L), (boss.Health, defender.Health));
            Assert.Equal((0, 2, 700L), Assert.Single(breaks.BreakDamage));
            Assert.Equal((0, 2, Freeze), Assert.Single(status.Applied));
            LandedHit landed = Assert.Single(gauge.SeenHits);
            Assert.Equal((2, 20_000L, true), (landed.Target, landed.RateBp, landed.TargetWasBroken));
        }

        [Fact]
        public void MissedAndImmuneHitsDoNoDamage()
        {
            var breaks = new FakeBreak { Allows = (_, type) => type == DamageType.Magic };
            Battle immune = Fight(Kit.Fakes(breaks: breaks), Kit.Boss);
            immune.Step(new[] { new BattleInput(1, 0, 0, InputAction.Skill) });
            Assert.Equal(HitFlags.Immune, Assert.Single(immune.Events.All(BattleEventType.Hit)).Flags);
            Assert.Equal(100_000, immune.State.Units[1].Health);
            Assert.Single(breaks.BreakDamage);

            var untouched = new FakeBreak();
            Battle missed = Fight(Kit.Fakes(breaks: untouched, status: new FakeStatus { Misses = true }), Kit.Boss);
            missed.Step(new[] { new BattleInput(1, 0, 0, InputAction.Skill) });
            Assert.Equal(HitFlags.Missed, Assert.Single(missed.Events.All(BattleEventType.Hit)).Flags);
            Assert.Empty(untouched.BreakDamage);
        }

        [Theory]
        [InlineData(EffectTarget.HitTarget, new[] { 4 })]
        [InlineData(EffectTarget.Self, new[] { 1 })]
        [InlineData(EffectTarget.AllAllies, new[] { 0, 1, 3 })]
        [InlineData(EffectTarget.OtherAllies, new[] { 0, 3 })]
        [InlineData(EffectTarget.LowestHealthAlly, new[] { 3 })]
        [InlineData(EffectTarget.AllEnemies, new[] { 4 })]
        public void EffectsFindTheirTargets(EffectTarget target, int[] expected)
        {
            var status = new FakeStatus();
            BattleContext ctx = Kit.Context(Kit.Fakes(status: status));
            UnitState[] units = ctx.State.Units;
            units[2].Health = 0; // down: gets nothing
            units[3].Health = 500;
            ctx.Modules.Effects.Apply(ctx, units[1], units[4], Freeze with { Target = target });
            Assert.Equal(expected, status.Applied.Select(applied => applied.Target));
        }

        [Fact]
        public void EveryEffectKindReachesItsModule()
        {
            var status = new FakeStatus();
            var gauge = new FakeGauge();
            var movement = new FakeMovement();
            var breaks = new FakeBreak();
            BattleContext ctx = Kit.Context(Kit.Fakes(movement: movement, gauge: gauge, breaks: breaks, status: status));
            UnitState unit = ctx.State.Units[0], boss = ctx.State.Units[4];
            unit.Action.SetReadyAt(ActionSlot.Skill, 50);
            void Give(EffectKind kind, UnitState to) => ctx.Modules.Effects.Apply(
                ctx, unit, to, new EffectConfig { Kind = kind, Amount = 20, RateBp = 5_000, Basis = AmountBasis.TargetMaxHealth });

            EffectKind[] ofStatus =
            {
                EffectKind.Ailment, EffectKind.StatBuff, EffectKind.Barrier, EffectKind.Cover, EffectKind.Taunt, EffectKind.Heal, EffectKind.Cleanse,
            };
            foreach (EffectKind kind in ofStatus) Give(kind, unit);
            Assert.Equal(ofStatus, status.Applied.Select(applied => applied.Effect.Kind));
            Give(EffectKind.GaugeGift, unit);
            Give(EffectKind.GaugePerSecond, unit);
            Give(EffectKind.Push, boss);
            Give(EffectKind.BreakDamage, boss);
            Give(EffectKind.CooldownCut, unit);
            Give(EffectKind.SpendHealth, unit);
            Assert.Equal((20L, 30, 480L), (unit.Gauge.Milli, unit.Action.ReadyAt(ActionSlot.Skill), unit.Health));
            Assert.Single(gauge.Generators);
            Assert.Single(movement.Pushes);
            Assert.Single(breaks.BreakDamage);
            Assert.Equal(ofStatus.Length, status.Applied.Count);

            Give(EffectKind.Revive, unit); // stands: nothing happens
            unit.Health = 0;
            new DeathStep().ResolveDeaths(ctx);
            Assert.False(unit.Alive);
            Give(EffectKind.Revive, unit);
            new DeathStep().ResolveDeaths(ctx);
            Assert.True(unit.Targetable);
            Assert.Equal(500, unit.Health);
        }

        [Fact]
        public void StunStopsTheActionAndBadInputIsReported()
        {
            Battle battle = Fight(Kit.Fakes(), Kit.Boss);
            battle.Step(new[]
            {
                new BattleInput(1, 0, 0, InputAction.Skill), new BattleInput(7, 0, 0, InputAction.Skill), new BattleInput(1, 3, 0, InputAction.Skill),
                new BattleInput(1, 0, 0, (InputAction)99), new BattleInput(1, 0, 0, InputAction.SetAuto, 15), new BattleInput(1, 0, 0, InputAction.Arts),
            });
            Assert.Equal(
                new[] { ActionRefusal.WrongTick, ActionRefusal.BadValue, ActionRefusal.BadValue, ActionRefusal.NoSuchAction, ActionRefusal.NoSuchUnit },
                battle.Events.All(BattleEventType.InputRejected).Select(e => (ActionRefusal)e.Kind));
            Assert.Equal(ActionPhase.Performing, battle.State.Units[0].Action.Phase);

            battle.State.Units[0].Status.Set(StatusKind.Paralysis, true);
            battle.Step();
            Assert.Single(battle.Events.All(BattleEventType.ActionCancelled));
            Assert.Equal(ActionPhase.None, battle.State.Units[0].Action.Phase);
        }

        [Fact]
        public void WavesFollowAndTheBossDownWinsEvenWhenAllFall()
        {
            BattleSetup setup = Kit.Setup(new[] { Kit.Unit }) with { Waves = new[] { Kit.Wave(Kit.Unit), Kit.Wave(Kit.Boss, Kit.Unit) } };
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes());
            UnitState[] units = battle.State.Units;
            units[0].Action.SetReadyAt(ActionSlot.Skill, 500);
            units[1].Health = 0;
            battle.Step();
            Assert.Equal((1, false, true, true), (battle.State.Wave, units[1].Present, units[2].Present, units[3].Present));
            Assert.Equal(1, units[0].Action.ReadyAt(ActionSlot.Skill));
            Assert.Same(units[3], battle.State.Find(Side.Enemies, 1));

            foreach (UnitState unit in units) unit.Health = 0;
            battle.Step();
            Assert.Equal(BattleOutcome.Victory, battle.State.Outcome);
            ulong hash = battle.StateHash();
            battle.Step();
            Assert.Equal((hash, 2, 0), (battle.StateHash(), battle.State.Tick, battle.Events.Count));
        }

        [Fact]
        public void SetAutoPacksIntoTheTarget()
        {
            for (var slot = AutoSlot.Skill; slot <= AutoSlot.Equip3; slot++)
                for (var mode = AutoMode.BossOnly; mode <= AutoMode.Off; mode++)
                {
                    Assert.True(BattleInput.SetAuto(1, 0, 0, slot, mode).TryReadAuto(out AutoSlot readSlot, out AutoMode readMode));
                    Assert.Equal((slot, mode), (readSlot, readMode));
                }

            Assert.False(new BattleInput(1, 0, 0, InputAction.SetAuto, -1).TryReadAuto(out _, out _));
        }

        // The phone and the server play thousands of ticks: the flow itself leaves nothing for the garbage collector.
        [Fact]
        public void StepAllocatesNothing() => Assert.Equal(0, LeastLitter(BusyModules.Create));

        /// <summary>One object of 24 bytes in 500 ticks is enough. Else the best of three would only hide what the test above is for.</summary>
        [Fact]
        public void AStepThatAllocatesIsFound()
        {
            long litter = LeastLitter(() =>
            {
                BattleModules busy = BusyModules.Create();
                return new BattleModules { Movement = busy.Movement, Damage = busy.Damage, Gauge = busy.Gauge, Break = busy.Break, Status = busy.Status, Auto = new Litterer() };
            });
            Assert.InRange(litter, 2 * 24, 2 * 64);
        }

        /// <summary>
        /// What 1,000 ticks leave behind, in the best of three battles that are all the same. What the sim allocates comes in each of them. Once there were 544 bytes with
        /// nothing in the sim to explain them: the runtime puts things of its own on a thread too, for example when it changes compiled code, and that does not come three times.
        /// </summary>
        private static long LeastLitter(System.Func<BattleModules> modules) => Enumerable.Range(0, 3).Min(_ => Litter(modules()));

        private static long Litter(BattleModules modules)
        {
            var random = new RandomBattle(3);
            UnitSetup[] tough = random.Setup.Players.Select(p => p with { Unit = p.Unit with { MaxHealth = 1_000_000_000 } }).ToArray();
            WaveSetup wave = random.Setup.Waves[0];
            wave = wave with { Enemies = wave.Enemies.Select(e => e with { Unit = e.Unit with { MaxHealth = 1_000_000_000 } }).ToArray() };
            Battle battle = Battle.Create(Kit.Config, new BattleSetup { Players = tough, Waves = new[] { wave } }, 3, modules);
            for (int tick = 0; tick < 1_000; tick++) battle.Step();
            long before = System.GC.GetAllocatedBytesForCurrentThread();
            for (int tick = 0; tick < 1_000; tick++) battle.Step();
            long litter = System.GC.GetAllocatedBytesForCurrentThread() - before;
            Assert.Equal((2_000, BattleOutcome.Running), (battle.State.Tick, battle.State.Outcome));
            return litter;
        }

        private sealed class Litterer : BattleModule, IAuto
        {
            public object? Last { get; private set; }

            public void ApplyAutoRules(BattleContext ctx)
            {
                if (ctx.Tick % 500 == 0) Last = new object();
            }

            public void SetMode(BattleContext ctx, UnitState unit, AutoSlot slot, AutoMode mode) { }

            public void SetArts(BattleContext ctx, UnitState unit, AutoArts arts) { }
        }

        private static Battle Fight(BattleModules modules, params UnitConfig[] enemies) =>
            Battle.Create(Kit.Config, Kit.Setup(new[] { Kit.Unit with { Actions = new[] { Strike } } }, enemies), 1, modules);
    }
}
