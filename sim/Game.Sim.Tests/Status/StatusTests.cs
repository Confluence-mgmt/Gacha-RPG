using System.Linq;
using Xunit;
using static Game.Sim.Tests.StatusKit;

namespace Game.Sim.Tests
{
    public class StatusTests
    {
        /// <summary>A share of the most health each second, out of the health itself and not out of a barrier, and never the last point.</summary>
        [Fact]
        public void DrainLeavesOne()
        {
            var kit = new StatusKit();
            var drain = new EffectConfig { Id = 60, Kind = EffectKind.Drain, Target = EffectTarget.Self, RateBp = 2_000, Basis = AmountBasis.TargetMaxHealth, DurationTicks = 8 * Second };
            kit.Give(Barrier(500, seconds: 60));
            kit.Give(drain, 0, 0);
            Assert.Equal(1_000, kit[0].Health);
            kit.Run(29);
            Assert.Equal(1_000, kit[0].Health);
            kit.Run(1);
            Assert.Equal(800, kit[0].Health);
            kit.Run(20 * Second);
            Assert.Equal((1L, 500L, true), (kit[0].Health, kit[0].Status.Barrier, kit[0].Alive));
            Assert.Equal(new[] { 200L, 200, 200, 200, 199, 0, 0, 0 }, kit.All(BattleEventType.HealthSpent).Select(e => e.Amount));
            Assert.Equal(new[] { 30, 60, 90, 120, 150, 180, 210, 240 }, kit.All(BattleEventType.HealthSpent).Select(e => e.Tick));

            // It is a price: a cleanse does not take it away. Whoever falls pays no more, also when he stands again.
            kit[0].Health = 1_000;
            kit.Give(drain, 0, 0);
            kit.Give(new EffectConfig { Id = 61, Kind = EffectKind.Cleanse });
            kit.Run(Second);
            Assert.Equal(800, kit[0].Health);
            kit[0].Health = 0;
            kit.Run(1);
            kit[0].ReviveHealth = 700;
            kit.Run(3 * Second);
            Assert.Equal(700, kit[0].Health);
        }

        // ---- Each effect for its default time

        [Theory]
        [InlineData(StatusKind.Poison, 10)]
        [InlineData(StatusKind.Burn, 10)]
        [InlineData(StatusKind.Paralysis, 5)]
        [InlineData(StatusKind.Freeze, 5)]
        [InlineData(StatusKind.Faint, 4)]
        [InlineData(StatusKind.Seal, 10)]
        [InlineData(StatusKind.Curse, 10)]
        [InlineData(StatusKind.Blind, 10)]
        [InlineData(StatusKind.Disease, 15)]
        [InlineData(StatusKind.Bleed, 0)]
        public void EachEffect(StatusKind kind, int seconds)
        {
            var kit = new StatusKit();
            kit[0].MaxHealth = kit[0].Health = 100_000; // enough to live through a burn
            kit.Give(Ailment(kind));
            AssertDoesItsThing(kit, kind);
            BattleEvent landed = Assert.Single(kit.All(BattleEventType.StatusLanded));
            Assert.Equal((1, 0, (int)kind, 1L), (landed.Source, landed.Target, landed.Kind, landed.Extra));
            Assert.Equal(seconds == 0 ? SimInfo.Forever : seconds * Second, landed.Amount);

            if (seconds == 0)
            {
                kit.Run(1_000);
                AssertDoesItsThing(kit, kind);
                return;
            }

            kit.Run((seconds * Second) - 1);
            AssertDoesItsThing(kit, kind);
            Assert.Empty(kit.All(BattleEventType.StatusEnded));
            kit.Run(1);
            Assert.Equal(0, kit[0].Status.ActiveMask);
            Assert.Equal((int)kind, Assert.Single(kit.All(BattleEventType.StatusEnded)).Kind);
        }

        // Exactly this effect: every answer is compared, so a poison that also seals is found.
        private static void AssertDoesItsThing(StatusKit kit, StatusKind kind)
        {
            UnitConfig both = Kit.Unit with { Actions = new[] { Kit.Action(ActionSlot.Skill), Kit.Action(ActionSlot.Equip1) } };
            var stand = Kit.Context(setup: Kit.Setup(new[] { both }, Kit.Boss));
            stand.State.Units[0].Status.ActiveMask = kit[0].Status.ActiveMask;
            ActionRefusal Check(ActionSlot slot) => stand.Modules.Actions.Check(stand, stand.State.Units[0], slot);

            bool stun = kind is StatusKind.Paralysis or StatusKind.Freeze or StatusKind.Faint;
            Assert.True(kit[0].Status.Has(kind));
            Assert.Equal(!stun, kit[0].CanAct);
            Assert.Equal(stun ? ActionRefusal.CannotAct : kind == StatusKind.Seal ? ActionRefusal.Sealed : ActionRefusal.None, Check(ActionSlot.Skill));
            Assert.Equal(stun ? ActionRefusal.CannotAct : kind == StatusKind.Curse ? ActionRefusal.Cursed : ActionRefusal.None, Check(ActionSlot.Equip1));
            Assert.Equal(kind == StatusKind.Bleed ? 300 : 0, kit[0].Stats[StatKind.DamageTakenUp]);
            Assert.Equal(kind == StatusKind.Blind, Enumerable.Range(0, 50).Any(_ => kit.Status.RollMiss(kit.Ctx, kit[0])));
        }

        [Theory]
        [InlineData(StatusKind.Poison, 0, 10)] // 1% of 1,000
        [InlineData(StatusKind.Burn, 0, 1_500)]
        [InlineData(StatusKind.Poison, Boss, 2_000)]
        [InlineData(StatusKind.Burn, Boss, 1_500)]
        public void DamageEachSecondPaysTenTimes(StatusKind kind, int target, long each)
        {
            var kit = new StatusKit();
            kit[target].MaxHealth = kit[target].Health = target == Boss ? 100_000 : kind == StatusKind.Poison ? 1_000 : 20_000;
            long before = kit[target].Health;
            kit.Give(Ailment(kind), target);
            kit.Run(400);
            BattleEvent[] paid = kit.All(BattleEventType.DamageOverTime);
            Assert.Equal(Enumerable.Range(1, 10).Select(i => i * Second), paid.Select(item => item.Tick));
            Assert.All(paid, item => Assert.Equal((1, target, (int)kind, each), (item.Source, item.Target, item.Kind, item.Amount)));
            Assert.Equal(before - (10 * each), kit[target].Health);
        }

        [Fact]
        public void RefreshingDoesNotStopThePay()
        {
            var kit = new StatusKit();
            kit.Give(Ailment(StatusKind.Poison));
            kit.Run(29 * 10, () =>
            {
                if (kit.Ctx.Tick % 29 == 0) kit.Give(Ailment(StatusKind.Poison));
            });
            Assert.Equal(Enumerable.Range(1, 9).Select(i => i * Second), kit.All(BattleEventType.DamageOverTime).Select(item => item.Tick));
            Assert.Empty(kit.All(BattleEventType.StatusEnded));
            Assert.Equal(1, kit[0].Status.Running.Count);
        }

        [Fact]
        public void PuzzleBossesRefuseDamageOverTime()
        {
            var kit = new StatusKit();
            var asked = new System.Collections.Generic.List<DamageType?>();
            kit.Break.Allows = (unit, type) =>
            {
                asked.Add(type);
                return unit.Break.IsBroken;
            };
            kit.Give(Ailment(StatusKind.Burn), Boss);
            kit.Run(Second);
            Assert.Equal(100_000, kit[Boss].Health);
            Assert.Empty(kit.All(BattleEventType.DamageOverTime));
            kit[Boss].Break.IsBroken = true;
            kit.Run(Second);
            Assert.Equal(98_500, kit[Boss].Health);
            Assert.Equal(new DamageType?[] { null, null }, asked);
        }

        [Fact]
        public void BlindMissesThreeInTen()
        {
            var kit = new StatusKit();
            ulong before = StateHasher.Of(kit.Ctx.Rng.Status);
            Assert.False(kit.Status.RollMiss(kit.Ctx, kit[0]));
            Assert.Equal(before, StateHasher.Of(kit.Ctx.Rng.Status)); // who sees well draws nothing
            kit.Give(Ailment(StatusKind.Blind));
            Assert.InRange(Enumerable.Range(0, 10_000).Count(_ => kit.Status.RollMiss(kit.Ctx, kit[0])), 2_850, 3_150);
        }

        [Theory]
        [InlineData(1, 300)]
        [InlineData(2, 600)]
        [InlineData(3, 900)]
        public void BleedByLevel(int level, long bp)
        {
            var kit = new StatusKit();
            kit.Give(Ailment(StatusKind.Bleed) with { Level = level });
            Assert.Equal(bp, kit[0].Stats[StatKind.DamageTakenUp]);
            kit.Give(new EffectConfig { Kind = EffectKind.Cleanse });
            Assert.Equal((0L, 0), (kit[0].Stats[StatKind.DamageTakenUp], kit[0].Status.ActiveMask));
        }

        /// <summary>Ruling R37.</summary>
        [Fact]
        public void BleedAddsItsLevelUpToTheHighest()
        {
            var kit = new StatusKit();
            kit.Give(Ailment(StatusKind.Bleed), source: 1);
            kit.Give(Ailment(StatusKind.Bleed), source: 2);
            Assert.Equal(600, kit[0].Stats[StatKind.DamageTakenUp]);
            kit.Give(Ailment(StatusKind.Bleed) with { Level = 2 }, source: 1);
            kit.Give(Ailment(StatusKind.Bleed), source: 3);
            Assert.Equal(900, kit[0].Stats[StatKind.DamageTakenUp]);
            Assert.Equal((3, 1), (kit[0].Status.Running[0].Level, kit[0].Status.Running.Count));
            Assert.Equal(new[] { 1L, 2L, 3L, 3L }, kit.All(BattleEventType.StatusLanded).Select(item => item.Extra));
        }

        [Fact]
        public void AShorterStunDoesNotCutALongerOne()
        {
            var kit = new StatusKit();
            kit.Give(Ailment(StatusKind.Freeze));
            kit.Give(Ailment(StatusKind.Freeze) with { DurationTicks = 10 });
            kit.Run((5 * Second) - 1);
            Assert.False(kit[0].CanAct);
            kit.Run(1);
            Assert.True(kit[0].CanAct);
        }

        [Fact]
        public void CleanseTakesAilmentsAndLeavesBuffs()
        {
            var kit = new StatusKit();
            kit.Give(Buff(StatKind.AttackUp, 1_000));
            kit.Give(Ailment(StatusKind.Poison));
            kit.Give(Ailment(StatusKind.Seal));
            kit.Give(new EffectConfig { Kind = EffectKind.Cleanse });
            Assert.False(kit[0].Status.HasAilment);
            Assert.Equal(1_000, kit[0].Stats[StatKind.AttackUp]);
            Assert.Equal(2, kit.All(BattleEventType.StatusEnded).Length);
        }

        // ---- Chance

        [Theory]
        [InlineData(6_000, 2_000, 0, 4_000)]
        [InlineData(6_000, 0, 1_000, 7_000)]
        [InlineData(12_000, 5_000, 0, 7_000)]
        [InlineData(5_000, 5_000, 0, 0)]
        public void LandChance(int chance, long resist, long chanceUp, long expected)
        {
            var kit = new StatusKit();
            kit[0].Stats[StatKind.BurnResist] = resist;
            // Another resistance must not count.
            kit[0].Stats[StatKind.FreezeResist] = 10_000;
            kit[1].Stats[StatKind.StatusChanceUp] = chanceUp;
            Pcg32 stream = kit.Ctx.Rng.Status;
            for (int i = 0; i < 200; i++)
            {
                kit[0].Status.Running.Clear();
                kit[0].Status.ActiveMask = 0;
                kit[0].Stats[StatKind.BurnResist] = resist;
                kit.Give(Ailment(StatusKind.Burn, chance));
                Assert.Equal(stream.Chance(expected), kit[0].Status.Has(StatusKind.Burn));
            }

            Assert.Equal(StateHasher.Of(stream), StateHasher.Of(kit.Ctx.Rng.Status));
            Assert.Equal(200, kit.All(BattleEventType.StatusLanded).Length + kit.All(BattleEventType.StatusResisted).Length);
        }

        [Fact]
        public void CertainRollsNothing()
        {
            var kit = new StatusKit();
            ulong before = StateHasher.Of(kit.Ctx.Rng.Status);
            kit.Give(Ailment(StatusKind.Burn));
            Assert.Equal(before, StateHasher.Of(kit.Ctx.Rng.Status));
        }

        [Fact]
        public void NoUnitResistsFaint()
        {
            var kit = new StatusKit();
            kit[0].Stats[StatKind.FaintResist] = 10_000;
            kit[0].Stats[StatKind.FreezeResist] = 10_000;
            kit.Give(Ailment(StatusKind.Freeze));
            kit.Give(Ailment(StatusKind.Faint));
            Assert.False(kit[0].Status.Has(StatusKind.Freeze));
            Assert.True(kit[0].Status.Has(StatusKind.Faint));
        }

        // ---- The boss rule

        [Theory]
        [InlineData(StatusKind.Paralysis)]
        [InlineData(StatusKind.Freeze)]
        [InlineData(StatusKind.Faint)]
        public void BossStunResist(StatusKind kind)
        {
            // How many of 400 land, this many ticks after the first.
            int Landed(StatusKind second, int ticks, int target = Boss) => Enumerable.Range(0, 400).Count(seed =>
            {
                var kit = new StatusKit((ulong)seed);
                kit.Give(Ailment(kind), target);
                kit.Run(ticks);
                kit.Give(Ailment(second), target);
                return kit.All(BattleEventType.StatusLanded).Length == 2;
            });

            Assert.InRange(Landed(kind, 0), 160, 240);
            Assert.InRange(Landed(kind, (20 * Second) - 1), 160, 240);
            Assert.Equal(400, Landed(kind, 20 * Second));
            Assert.Equal(400, Landed(kind == StatusKind.Freeze ? StatusKind.Faint : StatusKind.Freeze, 0));
            Assert.Equal(400, Landed(kind, 0, target: 0)); // only bosses
        }

        [Fact]
        public void AResistedStunStartsNoResistance()
        {
            var kit = new StatusKit();
            kit.Give(Ailment(StatusKind.Freeze, 0), Boss);
            Assert.Single(kit.All(BattleEventType.StatusResisted));
            Assert.Equal(0, kit[Boss].Status.ResistsUntil(StatusKind.Freeze));
            kit.Give(Ailment(StatusKind.Freeze), Boss);
            Assert.True(kit[Boss].Status.IsStunned);
            Assert.Equal(20 * Second, kit[Boss].Status.ResistsUntil(StatusKind.Freeze));
        }

        // ---- Falling

        [Fact]
        public void OnlyWhatLastsForeverSurvivesAFall()
        {
            var kit = new StatusKit();
            kit.Give(Buff(StatKind.AttackUp, 1_000));
            kit.Give(Forever(Buff(StatKind.DefenseUp, 2_000)));
            kit.Give(Forever(Buff(StatKind.DamageUp, 0)) with { Kind = EffectKind.Taunt });
            kit.Give(Forever(Barrier(500)));
            kit.Give(Forever(Ailment(StatusKind.Poison)));
            kit.Give(Ailment(StatusKind.Freeze));
            kit[0].Health = 0;
            kit.Run(100);
            UnitState unit = kit[0];
            Assert.Equal((0, 0L, false), (unit.Status.ActiveMask, unit.Status.Barrier, unit.Status.IsTaunting));
            Assert.Equal((0L, 0L), (unit.Stats[StatKind.AttackUp], unit.Stats[StatKind.DefenseUp]));
            Assert.Empty(kit.All(BattleEventType.DamageOverTime));

            unit.ReviveHealth = 1_000;
            kit.Run(1);
            Assert.True(unit.Status.IsTaunting);
            Assert.Equal((500L, 2_000L, 0L), (unit.Status.Barrier, unit.Stats[StatKind.DefenseUp], unit.Stats[StatKind.AttackUp]));
            Assert.True(unit.Status.Has(StatusKind.Poison));
            Assert.False(unit.Status.IsStunned);
        }

        [Fact]
        public void DamageOverTimeCanKillAndStopsThere()
        {
            var kit = new StatusKit();
            kit.Give(Ailment(StatusKind.Burn)); // 1,500 against 1,000 health
            kit.Give(Ailment(StatusKind.Poison));
            kit.Run(Second);
            Assert.False(kit[0].Alive);
            Assert.Equal(1_000, Assert.Single(kit.All(BattleEventType.DamageOverTime)).Amount);
            Assert.Equal(0, kit[0].Status.Running.Count);
        }

        [Fact]
        public void TheSameInAWholeBattle()
        {
            ActionConfig skill = Kit.Action(ActionSlot.Skill);
            skill = skill with { Hits = new[] { skill.Hits[0] with { Effects = new[] { Ailment(StatusKind.Burn), Ailment(StatusKind.Faint) } } } };
            var setup = Kit.Setup(new[] { Kit.Unit with { Actions = new[] { skill } } }, Kit.Boss);
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes(status: new StatusModule()));
            battle.Step(new[] { new BattleInput(1, 0, 0, InputAction.Skill) });
            int stunned = 0;
            for (int i = 0; i < 400; i++)
            {
                if (battle.State.Units[1].Status.IsStunned) stunned++;
                battle.Step();
            }

            Assert.Equal(4 * Second, stunned);
            Assert.Equal(100_000 - 100 - (10 * 1_500), battle.State.Units[1].Health);
        }

        // ---- The same one again

        [Theory]
        [InlineData(StatusKind.Burn)]
        [InlineData(StatusKind.Poison)]
        public void TheStrongerDamageAndItsCasterStay(StatusKind kind)
        {
            var damage = new FakeDamage { Power = 5_000 * SimInfo.Milli };
            var ctx = Kit.Context(Kit.Fakes(status: new StatusModule(), damage: damage));
            UnitState boss = ctx.State.Units[Boss];
            int each = kind == StatusKind.Burn ? 7_500 : 10_000;
            void Give(int source) => ctx.Modules.Status.Apply(ctx, ctx.State.Units[source], boss, Ailment(kind));
            BattleEvent Pay()
            {
                for (int i = 0; i < Second; i++)
                {
                    ctx.NextTick();
                    ctx.Modules.Status.AdvanceStatusTimers(ctx);
                }

                return Assert.Single(ctx.Events.All(BattleEventType.DamageOverTime));
            }

            Give(1);
            damage.Power = 1_000 * SimInfo.Milli;
            Give(2);
            Assert.Equal(new[] { 1, 2 }, ctx.Events.All(BattleEventType.StatusLanded).Select(item => item.Source)); // who landed it now
            BattleEvent paid = Pay();
            Assert.Equal((1, each), (paid.Source, paid.Amount));
            damage.Power = 6_000 * SimInfo.Milli;
            Give(3);
            paid = Pay();
            Assert.Equal((3, each / 5 * 6), (paid.Source, paid.Amount));
        }

        [Fact]
        public void LengthAfterARefreshIsTheTimeThatIsLeft()
        {
            var kit = new StatusKit();
            kit.Give(Ailment(StatusKind.Seal));
            kit.Run(100);
            kit.Give(Ailment(StatusKind.Seal) with { DurationTicks = 50 });
            kit.Give(Ailment(StatusKind.Seal));
            Assert.Equal(new[] { 300L, 200L, 300L }, kit.All(BattleEventType.StatusLanded).Select(item => item.Amount));
            kit.Give(Forever(Ailment(StatusKind.Seal)));
            kit.Give(Ailment(StatusKind.Seal));
            Assert.Equal(SimInfo.Forever, kit.All(BattleEventType.StatusLanded).Last().Amount);
        }

        [Fact]
        public void DamageOverTimeHasTheSmallestDamageOfAHit()
        {
            var kit = new StatusKit();
            kit[0].MaxHealth = kit[0].Health = 50; // 1% is less than 1
            kit.Give(Ailment(StatusKind.Poison));
            kit.Give(Ailment(StatusKind.Seal)); // no damage stays no damage
            kit.Run(Second);
            Assert.Equal(1, Assert.Single(kit.All(BattleEventType.DamageOverTime)).Amount);
        }

        // ---- The boss rule, ruling R40

        [Fact]
        public void TheThirdSameStunCannotLandAndEachLandingRenewsTheTime()
        {
            for (ulong seed = 0; seed < 20; seed++)
            {
                var kit = new StatusKit(seed);
                int Landed() => kit.All(BattleEventType.StatusLanded).Length;
                kit.Give(Ailment(StatusKind.Freeze), Boss);
                kit.Run(10 * Second);
                for (int i = 0; i < 100 && Landed() < 2; i++) kit.Give(Ailment(StatusKind.Freeze), Boss);
                Assert.Equal((2, 30 * Second), (Landed(), kit[Boss].Status.ResistsUntil(StatusKind.Freeze)));
                kit.Run((20 * Second) - 1);
                for (int i = 0; i < 100; i++) kit.Give(Ailment(StatusKind.Freeze), Boss);
                Assert.Equal((2, 30 * Second), (Landed(), kit[Boss].Status.ResistsUntil(StatusKind.Freeze)));

                // Over: it starts from the first step again.
                kit.Run(1);
                kit.Give(Ailment(StatusKind.Freeze), Boss);
                Assert.Equal(3, Landed());
                for (int i = 0; i < 100 && Landed() < 4; i++) kit.Give(Ailment(StatusKind.Freeze), Boss);
                Assert.Equal(4, Landed());
            }
        }

        [Fact]
        public void AChanceAboveCertainDoesNotBeatTheBossRule()
        {
            int landed = Enumerable.Range(0, 400).Count(seed =>
            {
                var kit = new StatusKit((ulong)seed);
                kit[1].Stats[StatKind.StatusChanceUp] = 20_000;
                kit.Give(Ailment(StatusKind.Freeze), Boss);
                kit.Give(Ailment(StatusKind.Freeze), Boss);
                return kit.All(BattleEventType.StatusLanded).Length == 2;
            });
            Assert.InRange(landed, 160, 240);
        }

        /// <summary>A passive and a timed one of the same worth: the newer one counts and the other waits, whichever came first.</summary>
        [Theory]
        [InlineData(EffectKind.StatBuff, false)]
        [InlineData(EffectKind.StatBuff, true)]
        [InlineData(EffectKind.Barrier, false)]
        [InlineData(EffectKind.Barrier, true)]
        [InlineData(EffectKind.Heal, false)]
        [InlineData(EffectKind.Heal, true)]
        public void EqualValues(EffectKind kind, bool passiveFirst)
        {
            EffectConfig effect = kind switch
            {
                EffectKind.StatBuff => StatusKit.Buff(StatKind.AttackUp, 1_000),
                EffectKind.Barrier => StatusKit.Barrier(1_000),
                _ => new EffectConfig { Id = 60, Kind = kind, Amount = 1_000, DurationTicks = 300, StackGroup = 1 },
            };
            var kit = new StatusKit();
            kit.Give(passiveFirst ? StatusKit.Forever(effect) : effect);
            kit.Give(passiveFirst ? effect : StatusKit.Forever(effect));
            RefList<RunningEffect> list = kit[0].Status.Running;
            Assert.Equal(2, list.Count);
            Assert.Equal((true, false), (list[0].Waits, list[1].Waits));
            if (kind == EffectKind.StatBuff) Assert.Equal(1_000, kit[0].Stats[StatKind.AttackUp]);
            if (kind == EffectKind.Barrier) Assert.Equal(1_000, kit[0].Status.Barrier);

            // The end of the timed one leaves the passive in charge.
            kit.Run(300);
            Assert.Equal((1, true, false), (list.Count, list[0].IsForever, list[0].Waits));
        }

        [Fact]
        public void BossesResistOnlyStunsThisWay()
        {
            foreach (StatusKind kind in new[] { StatusKind.Poison, StatusKind.Burn, StatusKind.Seal, StatusKind.Curse, StatusKind.Blind, StatusKind.Disease, StatusKind.Bleed })
            {
                var kit = new StatusKit();
                for (int i = 0; i < 20; i++) kit.Give(Ailment(kind), Boss);
                Assert.Equal(20, kit.All(BattleEventType.StatusLanded).Length);
            }
        }
    }
}
