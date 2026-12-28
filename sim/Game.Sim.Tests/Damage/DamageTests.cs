using System;
using System.Linq;
using System.Numerics;
using Xunit;

namespace Game.Sim.Tests
{
    public class DamageTests
    {
        // 100,000% on 5,000 attack is 411,764 damage: enough digits to read a factor from.
        private const long Big = 10_000_000;
        private const long BigDamage = 411_764;

        private static DamageBench Bench(DamageRules? rules = null, long defense = 0, Race race = Race.Human) =>
            new DamageBench(defense: defense, rules: rules, targetRace: race).Uses(ActionSlot.Skill, Big);

        private static DamageBench CriticalBench(DamageRules? rules = null, long defense = 0) =>
            Bench(rules, defense).With(StatKind.CriticalRate, 10_000);

        [Theory]
        [InlineData(0, 411_764, 411)]
        [InlineData(5_000, 477_272, 477)]
        [InlineData(10_000, 518_518, 518)]
        public void GoldenTable(long attackUp, long attackMilli, long damage)
        {
            DamageBench bench = new DamageBench().With(StatKind.AttackUp, attackUp);
            Assert.Equal(attackMilli, bench.AttackMilli);
            Assert.Equal(damage, bench.Damage);
        }

        [Fact]
        public void AttackUpAndDownAdd()
        {
            Assert.Equal(477_272, new DamageBench().With(StatKind.AttackUp, 8_000).With(StatKind.AttackDown, 3_000).AttackMilli);
            Assert.Equal(0, new DamageBench().With(StatKind.AttackDown, 15_000).AttackMilli);
        }

        [Fact]
        public void Defense()
        {
            Assert.Equal(BigDamage * 8_333 / 10_000, Bench(defense: 1_000).Damage);
            Assert.Equal(BigDamage / 2, Bench(defense: 5_000).Damage);
            Assert.Equal(BigDamage / 2, Bench(defense: 4_000).Against(StatKind.DefenseUp, 5_000).Against(StatKind.DefenseDown, 2_500).Damage);
            Assert.Equal(BigDamage / 2, Bench(defense: 10_000).With(StatKind.IgnoreDefense, 5_000).Damage);
            Assert.Equal(BigDamage, Bench(defense: 1_000).With(StatKind.IgnoreDefense, 12_000).Damage);
            Assert.Equal(BigDamage, Bench(defense: 1_000).Against(StatKind.DefenseDown, 12_000).Damage);

            // Two shares under 0 do not turn into defense again.
            Assert.Equal(BigDamage, Bench(defense: 9_000).Against(StatKind.DefenseDown, 20_000).With(StatKind.IgnoreDefense, 20_000).Damage);
        }

        [Fact]
        public void Buckets()
        {
            DamageBench Magic() => Bench().Uses(ActionSlot.Skill, Big, type: DamageType.Magic).With(StatKind.MagicDamageUp, 2_000);
            Assert.Equal(Times(1.56m), Magic().Against(StatKind.DamageTakenUp, 3_000).Damage);
            Assert.Equal(Times(1.50m), Magic().With(StatKind.DamageUp, 3_000).Damage);

            // Reductions add too, and never turn a hit into healing.
            Assert.Equal(Times(0.90m), Bench().Against(StatKind.DamageTakenUp, 3_000).Against(StatKind.DamageTakenDown, 4_000).Damage);
            Assert.Equal(1, Bench().Against(StatKind.DamageTakenDown, 20_000).Damage);
        }

        [Fact]
        public void EveryBonusCountsOnlyForItsKind()
        {
            foreach (DamageType type in new[] { DamageType.Physical, DamageType.Magic })
            {
                foreach (Element element in Enum.GetValues<Element>())
                {
                    long Up(StatKind kind) => Bench().Uses(ActionSlot.Skill, Big, element, type).With(kind, 3_000).Damage;
                    long Taken(StatKind kind) => Bench().Uses(ActionSlot.Skill, Big, element, type).Against(kind, 3_000).Damage;

                    foreach (DamageType other in Enum.GetValues<DamageType>())
                    {
                        Assert.Equal(Times(other == type ? 1.3m : 1m), Up(StatKinds.DamageUp(other)));
                        Assert.Equal(Times(other == type ? 1.3m : 1m), Taken(StatKinds.ResistDown(other)));
                        Assert.Equal(Times(other == type ? 0.7m : 1m), Taken(StatKinds.ResistUp(other)));
                    }

                    foreach (Element other in Enum.GetValues<Element>())
                    {
                        Assert.Equal(Times(other == element ? 1.3m : 1m), Up(StatKinds.DamageUp(other)));
                        Assert.Equal(Times(other == element ? 1.3m : 1m), Taken(StatKinds.ResistDown(other)));
                        Assert.Equal(Times(other == element ? 0.7m : 1m), Taken(StatKinds.ResistUp(other)));
                    }
                }
            }
        }

        [Fact]
        public void ArtsDamageUpCoversAllThreeArts()
        {
            foreach (ActionSlot slot in Enum.GetValues<ActionSlot>())
            {
                bool arts = slot is ActionSlot.Arts or ActionSlot.TrueArts or ActionSlot.SuperArts;
                Assert.Equal(Times(arts ? 1.3m : 1m), Bench().Uses(slot, Big).With(StatKind.ArtsDamageUp, 3_000).Damage);
            }

            DamageRules onlyArts = DamageTestRules.Spec with { ArtsDamageUpSlots = new[] { ActionSlot.Arts } };
            Assert.Equal(BigDamage, Bench(onlyArts).Uses(ActionSlot.TrueArts, Big).With(StatKind.ArtsDamageUp, 3_000).Damage);
        }

        [Fact]
        public void KillersWorkOnTheirRaceInTheBucketOfTheConfig()
        {
            foreach (Race race in Enum.GetValues<Race>())
                foreach (Race target in Enum.GetValues<Race>())
                    Assert.Equal(Times(race == target ? 1.3m : 1m), Bench(race: target).With(StatKinds.Killer(race), 3_000).Damage);

            DamageBench In(DamageBucket bucket) => Bench(DamageTestRules.Spec with { KillerBucket = bucket })
                .With(StatKind.HumanKiller, 5_000).With(StatKind.DamageUp, 2_000).Against(StatKind.DamageTakenUp, 3_000);
            Assert.Equal(Times(1.7m * 1.3m), In(DamageBucket.DamageDealt).Damage);
            Assert.Equal(Times(1.2m * 1.8m), In(DamageBucket.DamageTaken).Damage);
            Assert.Equal((long)(477_272 * 1.56m), In(DamageBucket.Atk).Damage);
        }

        [Fact]
        public void Critical()
        {
            DamageResult hit = CriticalBench(defense: 5_000).Hit();
            Assert.Equal((Times(1.25m), HitFlags.Critical), (hit.Amount, hit.Flags));
            Assert.Equal(Times(1.55m), CriticalBench().With(StatKind.CriticalDamageUp, 3_000).Damage);

            // Super only when granted, and it still has to be a critical hit first.
            hit = CriticalBench(defense: 5_000).With(StatKind.SuperCritical, 1).Hit();
            Assert.Equal((Times(3m), HitFlags.Critical | HitFlags.SuperCritical), (hit.Amount, hit.Flags));
            Assert.Equal(Times(3.3m), CriticalBench().With(StatKind.SuperCritical, 1).With(StatKind.CriticalDamageUp, 3_000).Damage);
            hit = Bench().With(StatKind.SuperCritical, 1).Hit();
            Assert.Equal((BigDamage, HitFlags.None), (hit.Amount, hit.Flags));

            // The questions the spec leaves to the config.
            Assert.Equal(Times(0.625m), CriticalBench(DamageTestRules.Spec with { CriticalIgnoresDefense = false }, 5_000).Damage);
            Assert.Equal(
                Times(1.625m),
                CriticalBench(DamageTestRules.Spec with { CriticalDamageUpAdds = false }).With(StatKind.CriticalDamageUp, 3_000).Damage);
            Assert.Equal(
                Times(3m),
                CriticalBench(DamageTestRules.Spec with { CriticalDamageUpOnSuper = false })
                    .With(StatKind.SuperCritical, 1).With(StatKind.CriticalDamageUp, 3_000).Damage);
        }

        [Theory]
        [InlineData(-5_000, 0, 0, 0)]
        [InlineData(3_000, 4_000, 0, 0)]
        [InlineData(10_000, 0, 10_000, 10_000)]
        [InlineData(25_000, 5_000, 10_000, 10_000)]
        [InlineData(5_000, 2_000, 2_800, 3_200)]
        public void CriticalChance(long rate, long resist, int least, int most)
        {
            DamageBench bench = Bench().With(StatKind.CriticalRate, rate).Against(StatKind.CriticalResist, resist);
            int critical = Enumerable.Range(0, 10_000).Count(_ => (bench.Hit().Flags & HitFlags.Critical) != 0);
            Assert.InRange(critical, least, most);
        }

        [Fact]
        public void CriticalChanceLimitsComeFromTheConfig()
        {
            DamageRules rules = DamageTestRules.Spec with { CriticalChanceMinBp = 2_000, CriticalChanceMaxBp = 4_000 };
            foreach ((long rate, int least, int most) in new[] { (0L, 1_800, 2_200), (10_000L, 3_800, 4_200) })
            {
                DamageBench bench = Bench(rules).With(StatKind.CriticalRate, rate);
                Assert.InRange(Enumerable.Range(0, 10_000).Count(_ => bench.Hit().Flags == HitFlags.Critical), least, most);
            }
        }

        // One draw for every hit, whatever the chance: a buff on one unit does not move the rolls of the others.
        [Fact]
        public void EveryHitDrawsOnceAndOnlyFromCrit()
        {
            foreach (long rate in new[] { 0L, 5_000L, 10_000L })
            {
                DamageBench bench = Bench().With(StatKind.CriticalRate, rate);
                var expected = new RngStreams(1);
                expected.Crit.NextUInt();
                bench.Hit();
                Assert.Equal(expected.Crit.NextUInt(), bench.Context.Rng.Crit.NextUInt());
                Assert.Equal(expected.Status.NextUInt(), bench.Context.Rng.Status.NextUInt());
                Assert.Equal(expected.Ether.NextUInt(), bench.Context.Rng.Ether.NextUInt());
                Assert.Equal(expected.Enemy.NextUInt(), bench.Context.Rng.Enemy.NextUInt());
            }
        }

        [Fact]
        public void BrokenAndContent()
        {
            DamageResult hit = Bench().Break().Hit();
            Assert.Equal((Times(1.25m), HitFlags.TargetBroken), (hit.Amount, hit.Flags));
            Assert.Equal(Times(1.1m), new DamageBench(contentBp: 11_000).Uses(ActionSlot.Skill, Big).Damage);
        }

        // Results worked out apart from the code, with whole numbers of any size. In these rows every swap of two neighbouring
        // factors of the formula changes the result in at least one row, so another order cannot pass.
        [Theory]
        [InlineData(5_590, 16, true, 6_611, 7_182, 5_501, 1_249, 12_545, 1_960)]
        [InlineData(341, 3_194, true, 19_280, 7_477, 6_805, 4_766, 12_739, 1_160)]
        [InlineData(754, 60, false, 54_822, 1_231, 819, 588, 12_327, 1_509)]
        public void RoundsDownAfterEachStepInThePrintedOrder(
            long attack, long defense, bool critical, long rate, long dealt, long taken, long criticalUp, int content, long damage)
        {
            DamageBench bench = new DamageBench(attack, defense, contentBp: content, targetElement: Element.Earth)
                .Uses(ActionSlot.Skill, rate, Element.Fire)
                .With(StatKind.DamageUp, dealt).Against(StatKind.DamageTakenUp, taken)
                .With(StatKind.CriticalRate, critical ? 10_000 : 0).With(StatKind.CriticalDamageUp, criticalUp).Break();
            Assert.Equal(damage, bench.Damage);
        }

        [Fact]
        public void NoOverflow()
        {
            // 180,000% and +1,000% from every bonus there is, on absurd attack.
            const long Bonus = 100_000;
            DamageBench bench = new DamageBench(attack: 1_000_000_000, contentBp: 100_000, targetElement: Element.Earth)
                .Uses(ActionSlot.SuperArts, 18_000_000, Element.Fire).Break();
            foreach (StatKind kind in new[]
                     {
                         StatKind.AttackUp, StatKind.DamageUp, StatKind.ArtsDamageUp, StatKind.PhysicalDamageUp, StatKind.FireDamageUp,
                         StatKind.HumanKiller, StatKind.CriticalRate, StatKind.CriticalDamageUp, StatKind.SuperCritical,
                     })
                bench.With(kind, Bonus);
            foreach (StatKind kind in new[] { StatKind.DamageTakenUp, StatKind.PhysicalResistDown, StatKind.FireResistDown })
                bench.Against(kind, Bonus);

            BigInteger expected = new BigInteger(11_000_000_000L) * 700_000 / 11_000_003_500L;
            foreach (int factor in new[] { 18_000_000, 510_000, 310_000, 130_000, 12_000, 12_500, 100_000 })
                expected = expected * factor / 10_000;
            Assert.Equal((long)(expected / 1_000), bench.Damage);
        }

        // The plain product does not fit into 64 bits, the result does: the factors are split. One case for each kind of factor.
        [Fact]
        public void NoOverflowWhereTheResultFits()
        {
            // 411,764 thousandths of attack with a hit of 10,000,000,000 times: 4 * 10^19 on the way, 4 * 10^15 at the end.
            const long Power = 411_764, Rate = 100_000_000_000_000;
            Assert.True(new BigInteger(Power) * Rate > ulong.MaxValue);
            Assert.Equal((long)(new BigInteger(Power) * Rate / 10_000 / 1_000), new DamageBench().Uses(ActionSlot.Skill, Rate).Damage);

            foreach (StatKind kind in new[] { StatKind.DamageUp, StatKind.CriticalDamageUp, StatKind.DamageTakenUp })
            {
                DamageBench bench = kind == StatKind.DamageTakenUp ? new DamageBench().Against(kind, Rate) : new DamageBench().With(kind, Rate);
                if (kind == StatKind.CriticalDamageUp) bench.With(StatKind.CriticalRate, SimInfo.FullBp);
                int plain = kind == StatKind.CriticalDamageUp ? DamageTestRules.Spec.CriticalBp : SimInfo.FullBp;
                Assert.Equal((long)(new BigInteger(Power) * (Rate + plain) / 10_000 / 1_000), bench.Damage);
            }
        }

        /// <summary>
        /// Everything at once that the kits of docs/tickets/first-ten.md have for one blow, all ten on one unit and each bonus that grows at its most, then a hundred
        /// times as much of each: exactly what whole numbers of any size say, so nothing runs over, neither the damage nor what comes back of it.
        /// </summary>
        [Theory]
        [InlineData(1)]
        [InlineData(100)]
        public void Extremes(long times)
        {
            // In percent. Attack: 10 + 25 + 25 + 30 + 25 + 25, and 60 + 75 that grow. The other buckets are rounded up from what stands there.
            var up = new (StatKind Kind, long Bp)[]
            {
                (StatKind.AttackUp, 14_000), (StatKind.DamageUp, 10_000), (StatKind.ArtsDamageUp, 3_500), (StatKind.PhysicalDamageUp, 3_500), (StatKind.FireDamageUp, 1_000),
                (StatKind.HumanKiller, 5_000), (StatKind.CriticalDamageUp, 6_000), (StatKind.SuperCritical, 10_000), (StatKind.IgnoreDefense, 10_000), (StatKind.HealByDamage, 100),
            };
            var against = new[] { (Kind: StatKind.DamageTakenUp, Bp: 2_900L), (StatKind.PhysicalResistDown, 2_500), (StatKind.FireResistDown, 6_000) };
            EffectConfig Buff(StatKind kind, long bp) => new EffectConfig { Id = 1 + (int)kind, Kind = EffectKind.StatBuff, StatKind = kind, RateBp = bp * times, DurationTicks = SimInfo.Forever, CanStack = true, StackGroup = (int)kind };
            const long Health = 1_000_000_000;
            UnitConfig hero = Kit.Unit with
            {
                Element = Element.Fire,
                Attack = 1_000_000_000,
                MaxHealth = Health,
                Passives = up.Select(one => Buff(one.Kind, one.Bp)).Append(Buff(StatKind.AttackUp, 13_500) with { MostAtHealthBp = 3_000 }).Select(one => one with { Target = EffectTarget.Self })
                    .Concat(against.Select(one => Buff(one.Kind, one.Bp) with { Target = EffectTarget.AllEnemies })).ToArray(),
                Actions = new[]
                {
                    Kit.Action(ActionSlot.SuperArts) with
                    {
                        Element = Element.Fire,
                        DurationTicks = 1,
                        Hits = new[] { new HitConfig { RateBp = 18_000_000 } },
                        Bonuses = new[] { Buff(StatKind.CriticalRate, 20_000), Buff(StatKind.CriticalDamageUp, 4_000) },
                    },
                },
            };
            UnitConfig boss = Kit.Boss with { Element = Element.Earth, Race = Race.Human, Defense = 5_000, MaxHealth = long.MaxValue / 20_000 };
            BattleSetup setup = Kit.Setup(new[] { hero }, boss);
            setup = setup with { Players = setup.Players.Select(unit => unit with { ContentBp = 20_000 }).ToArray() };
            Battle battle = Battle.Create(Kit.Config with { Status = Kit.Config.Status with { HealByDamageMaxBp = 500 } }, setup, 1, Kit.Fakes(damage: new DamageModule(), status: new StatusModule()));
            battle.State.Units[0].Health = 1;
            battle.State.Units[1].Break.IsBroken = true;
            battle.Step();
            battle.Step(new[] { new BattleInput(2, 0, 0, InputAction.SuperArts) });
            BattleEvent hit = Assert.Single(battle.Events.All(BattleEventType.Hit));

            BigInteger attack = new BigInteger(1_000_000_000) * (10_000 + (27_500 * times)) / 10_000, expected = attack * 700_000 / (attack + 3_500);
            foreach (long factor in new[] { 18_000_000, 10_000 + (23_000 * times), 10_000 + (11_400 * times), 30_000 + (10_000 * times), 12_000, 12_500, 20_000 })
                expected = expected * factor / 10_000;
            Assert.Equal((long)(expected / 1_000), hit.Extra);
            Assert.True(hit.Extra > 100_000_000);
            // 1% of it, or all of it with a hundred times as much, and one twentieth of the health at most.
            Assert.Equal(1 + Math.Min(Health / 20, hit.Extra * Math.Min(10_000, 100 * times) / 10_000), battle.State.Units[0].Health);
        }

        [Fact]
        public void MinimumOne()
        {
            Assert.Equal(1, new DamageBench(attack: 0).Damage);
            Assert.Equal(1, new DamageBench(attack: 1, defense: 1_000_000).Uses(ActionSlot.Basic, 1).Damage);
            Assert.Equal(1, new DamageBench().With(StatKind.AttackDown, 20_000).With(StatKind.DamageUp, -20_000).Damage);
        }

        [Fact]
        public void ChangesNoUnit()
        {
            DamageBench bench = CriticalBench(defense: 1_000);
            ulong[] before = bench.Context.State.Units.Select(StateHasher.Of).ToArray();
            bench.Hit();
            Assert.Equal(before, bench.Context.State.Units.Select(StateHasher.Of).ToArray());
        }

        private static long Times(decimal factor) => (long)(BigDamage * factor);
    }
}
