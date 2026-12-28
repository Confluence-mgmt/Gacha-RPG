using System;
using System.Collections.Generic;
using System.Linq;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;
using NUnit.Framework;

namespace Game.BattleOverlay.Tests
{
    /// <summary>T-180: a sign is there only while what it stands for gives something, and what it says is so. Everything is given by the sim itself.</summary>
    public sealed class SignsTests
    {
        private static EffectConfig Buff(StatKind stat, long bp = 2000) => new EffectConfig { Kind = EffectKind.StatBuff, StatKind = stat, RateBp = bp, DurationTicks = 300, Target = EffectTarget.Self };
        private static EffectConfig Cover(int ticks) => new EffectConfig { Kind = EffectKind.Cover, DurationTicks = ticks, Target = EffectTarget.OtherAllies };
        private static EffectConfig Barrier(long amount, int ticks = 300) => new EffectConfig { Kind = EffectKind.Barrier, Amount = amount, DurationTicks = ticks, CanStack = true, StackGroup = 5 };
        private static EffectConfig Ails(StatusKind status, int level = 1) => new EffectConfig { Kind = EffectKind.Ailment, StatusKind = status, Level = level, DurationTicks = 300 };

        /// <summary>The signs of a hero, and what a finger that rests on his card reads. Both say the same number of things.</summary>
        private static string Shows(Desk desk, int hero)
        {
            var unit = desk.Fight.State.Units[hero];
            var signs = OverlayTests.SignsOf(desk, desk.Overlay.Cards[hero].Group);
            var lines = desk.Words.Running(unit, desk.Fight.State.Tick, desk.Fight.State.Units, desk.Fight.Rules).ToArray();
            Assert.AreEqual(signs == "", lines.Length == 0, "{0}: {1}", signs, string.Join(" | ", lines));
            return signs;
        }

        [Test]
        public void NothingForNothing()
        {
            var desk = OverlayTests.Signed(out var boss);
            var units = desk.Fight.State.Units;
            void Clear() { desk.TakeAllAway(); boss.Break.IsBroken = false; boss.Health = boss.MaxHealth; Assert.AreEqual("", Shows(desk, 0) + Shows(desk, 1) + Shows(desk, 2)); }

            // A bonus against some enemies: only while one of them is so. The sim is asked too.
            foreach (var (condition, makes) in new (EffectCondition, Action)[]
            {
                (new EffectCondition { Kind = ConditionKind.EnemyBroken }, () => boss.Break.IsBroken = true),
                (new EffectCondition { Kind = ConditionKind.EnemyHealthUnder, ShareBp = 5000 }, () => boss.Health = boss.MaxHealth * 4999 / 10_000),
                (new EffectCondition { Kind = ConditionKind.EnemyHasStatus, StatusKind = StatusKind.Seal, Level = 1 }, () => desk.Give(units[0], boss, Ails(StatusKind.Seal))),
                (new EffectCondition { Kind = ConditionKind.EnemyHasStatus, StatusKind = StatusKind.Bleed, Level = 2 }, () => desk.Give(units[0], boss, Ails(StatusKind.Bleed, 2))),
            })
            {
                desk.Give(units[1], units[1], Buff(StatKind.AttackUp) with { OnlyIf = condition });
                long Worth() => new StatsAgainst(units[1], boss)[StatKind.AttackUp];
                if (condition.Level > 1) desk.Give(units[0], boss, Ails(StatusKind.Bleed) with { Level = 0 });
                if (condition.Level > 1) boss.Status.Running[0].Level = 1;
                Assert.AreEqual((0L, ""), (Worth(), Shows(desk, 1)), "{0}", condition);
                makes();
                Assert.AreEqual((2000L, "up"), (Worth(), Shows(desk, 1)), "{0}", condition);
                StringAssert.Contains(", against enemies that are ", desk.Words.Running(units[1], desk.Fight.State.Tick, units).Single());
                boss.Health = 0;
                Assert.AreEqual("", Shows(desk, 1), "whoever has fallen is nobody to strike");
                Clear();
            }

            // Nobody can resist this one, and the other he can.
            desk.Give(units[1], units[1], Buff(StatKind.FaintResist));
            Assert.AreEqual("", Shows(desk, 1));
            desk.Give(units[1], units[1], Buff(StatKind.FreezeResist));
            Assert.AreEqual("guard", Shows(desk, 1));
            Clear();

            // The gauge of two categories fills only while its unit is well.
            foreach (var (category, spoils) in new (GaugeCategory, Action)[] { (GaugeCategory.Hp50, () => units[1].Health = units[1].MaxHealth / 2 - 1), (GaugeCategory.NoAilment, () => desk.Give(boss, units[1], Ails(StatusKind.Seal))) })
            {
                var gauge = new EffectConfig { Kind = EffectKind.GaugePerSecond, Amount = 1500, GaugeCategory = category, DurationTicks = 300 };
                new GaugeModule().AddGenerator(new BattleContext(desk.Fight.Rules, desk.Fight.Setup, desk.Fight.State, new BattleModules()), units[1], units[1], gauge);
                Assert.AreEqual("energy", Shows(desk, 1), "{0}", category);
                StringAssert.StartsWith("1.5 gauge each second, while ", desk.Words.Running(units[1], desk.Fight.State.Tick, units).Single());
                spoils();
                StringAssert.DoesNotContain("energy", Shows(desk, 1), "{0}", category);
                units[1].Health = units[1].MaxHealth;
                Clear();
            }

            // Covered twice: the last one takes the hits, the first one none. When the last one falls, the first one does.
            desk.Give(units[0], units[1], Cover(300));
            desk.Give(units[2], units[1], Cover(60));
            Assert.AreEqual(("", "cover", "taunt"), (Shows(desk, 0), Shows(desk, 1), Shows(desk, 2)));
            CollectionAssert.AreEqual(new[] { "Cover, 2 s left" }, desk.Words.Running(units[1], desk.Fight.State.Tick, units));
            units[2].Health = 0;
            Assert.AreEqual(("taunt", "cover"), (Shows(desk, 0), Shows(desk, 1)));
            CollectionAssert.AreEqual(new[] { "Cover, 10 s left" }, desk.Words.Running(units[1], desk.Fight.State.Tick, units));
            units[1].Health = 0;
            Assert.AreEqual("", Shows(desk, 0), "nobody has to be covered any more");
            units[1].Health = units[2].Health = 1000;
            Clear();
        }

        /// <summary>At exactly half health the gauge still fills, so its sign is there. The sim is asked too.</summary>
        [Test]
        public void TheGaugeAtExactlyHalf()
        {
            var desk = OverlayTests.Signed(out _);
            var unit = desk.Fight.State.Units[1];
            unit.MaxHealth = 1000;
            var gauge = new GaugeModule();
            var ctx = new BattleContext(desk.Fight.Rules, desk.Fight.Setup, desk.Fight.State, new BattleModules());
            gauge.AddGenerator(ctx, unit, unit, new EffectConfig { Kind = EffectKind.GaugePerSecond, Amount = 1500, GaugeCategory = GaugeCategory.Hp50, DurationTicks = 300 });
            foreach (var health in new[] { 500, 499 })
            {
                unit.Health = health;
                gauge.OnRevive(ctx, unit); // it counts anew what comes each second
                Assert.AreEqual((health == 500 ? 1500L : 0, health == 500 ? "energy" : ""), (unit.Gauge.PerSecondMilli, Shows(desk, 1)));
            }
        }

        /// <summary>As long as it works there is no "0 s left".</summary>
        [Test]
        public void TheLastPartOfASecond()
        {
            var desk = OverlayTests.Signed(out _);
            var unit = desk.Fight.State.Units[1];
            desk.Give(unit, unit, Buff(StatKind.AttackUp) with { DurationTicks = 60 });
            foreach (var (left, says) in new[] { (60, 2), (59, 1), (30, 1), (29, 1), (1, 1) })
                CollectionAssert.AreEqual(new[] { "Attack up (20%), " + says + " s left" }, desk.Words.Running(unit, desk.Fight.State.Tick + 60 - left), "{0} ticks", left);
        }

        /// <summary>Of three that he covers the last one is the longest: so long he takes hits for somebody.</summary>
        [Test]
        public void ACoverLastsUntilTheLastOneIsOver()
        {
            var desk = OverlayTests.Signed(out _);
            var units = desk.Fight.State.Units;
            desk.Give(units[0], units[1], Cover(60));
            desk.Give(units[0], units[2], Cover(240));
            desk.Give(units[0], units[3], Cover(90));
            CollectionAssert.AreEqual(new[] { "Takes the hits of allies, 8 s left" }, desk.Words.Running(units[0], desk.Fight.State.Tick, units));
            // Without the others nobody knows that, and whom it covers is told as it was given.
            CollectionAssert.IsEmpty(desk.Words.Running(units[0], desk.Fight.State.Tick));
            CollectionAssert.AreEqual(new[] { "Cover, 2 s left" }, desk.Words.Running(units[1], desk.Fight.State.Tick));
        }

        /// <summary>The bar says what is left of all that was there. It falls with each blow, also when one of two is used up, and it is full again only with a new one.</summary>
        [Test]
        public void TwoBarriers()
        {
            // Two that add up, and two of which the larger one counts first: the other one comes when that is used up.
            foreach (var second in new[] { Barrier(500), Barrier(500, SimInfo.Forever) with { CanStack = false, StackGroup = 0 } })
            {
                var desk = OverlayTests.Signed(out _);
                var unit = desk.Fight.State.Units[0];
                var status = new StatusModule();
                var ctx = new BattleContext(desk.Fight.Rules, desk.Fight.Setup, desk.Fight.State, new BattleModules { Status = status });
                int Bar() => int.Parse(OverlayTests.SignsOf(desk, desk.Overlay.Cards[0].Group).Split(' ')[0].Replace("barrier=", "").TrimEnd('%'));
                desk.Give(unit, unit, second.CanStack ? Barrier(1000) : second with { Amount = 1000, DurationTicks = 300 });
                desk.Give(unit, unit, second);
                Assert.AreEqual(100, Bar());
                var bars = new List<int>();
                for (var blow = 0; blow < 14; blow++)
                {
                    Assert.AreEqual(0, status.AbsorbWithBarrier(ctx, unit, 100));
                    bars.Add(Bar());
                }
                for (var i = 0; i < bars.Count; i++) Assert.AreEqual((1400 - i * 100) / 15.0, bars[i], 1, "each blow is a fifteenth of both"); // the bar moves in halves of a pixel
                desk.Give(unit, unit, Barrier(1500));
                Assert.AreEqual(80, Bar(), 1, "a new one: 1,600 of 2,000");
                status.AbsorbWithBarrier(ctx, unit, 1_000_000);
                Assert.AreEqual("", OverlayTests.SignsOf(desk, desk.Overlay.Cards[0].Group));
                desk.TakeAllAway();
                desk.Give(unit, unit, Barrier(200));
                Assert.AreEqual(100, Bar(), "what was used up long ago does not count");
            }
        }

        /// <summary>He falls behind a large one and stands up again with a small one: it is whole.</summary>
        [Test]
        public void ABarrierIsForgottenWithAFall()
        {
            var desk = OverlayTests.Signed(out _);
            var unit = desk.Fight.State.Units[0];
            desk.Give(unit, unit, Barrier(1000));
            Assert.AreEqual("barrier=100%", Shows(desk, 0));
            (unit.Health, unit.Alive) = (0, false);
            desk.TakeAllAway();
            desk.Overlay.Draw(0);
            (unit.Health, unit.Alive) = (unit.MaxHealth, true);
            desk.Give(unit, unit, Barrier(100));
            Assert.AreEqual("barrier=100%", Shows(desk, 0));
        }

        /// <summary>Ten and more of one kind, and ten and more that have no place.</summary>
        [Test]
        public void WideNumbers()
        {
            for (var glass = 0; glass < 3; glass++)
            {
                var desk = new Desk(Fights.WithAState(), glass);
                desk.Until(() => desk.Overlay.Bosses[0].IsShown);
                desk.TakeAllAway();
                var boss = desk.Fight.Figures.Single(f => f.IsGiant).Unit;
                var hero = desk.Fight.State.Units[0];
                foreach (var unit in new[] { hero, boss })
                {
                    foreach (var status in new[] { StatusKind.Freeze, StatusKind.Seal, StatusKind.Burn }) desk.Give(hero, unit, Ails(status));
                    for (var i = 0; i < 12; i++) desk.Give(hero, unit, Buff(StatKind.DefenseDown) with { CanStack = true });
                    desk.Give(hero, unit, Barrier(100));
                    for (var i = 0; i < 44; i++) desk.Give(hero, unit, Buff(StatKind.AttackUp) with { CanStack = true });
                }
                foreach (var group in new[] { desk.Overlay.Cards[0].Group, desk.Group("Boss") })
                {
                    Assert.AreEqual("dazed sealed burn down:12 barrier=100% +44", OverlayTests.SignsOf(desk, group));
                    foreach (var mark in Enumerable.Range(1, 5).Select(i => group["/Number " + i]).Append(group["/More"]).Where(m => m.On))
                    {
                        Assert.LessOrEqual(Desk.Width(mark.Text, mark.Role), mark.Box.Width, "{0}: {1}", mark.Id, mark.Text);
                        Assert.LessOrEqual(mark.Box.Right, group.Box.Right, "on the card");
                        foreach (var sign in Enumerable.Range(1, 5).Select(i => group["/Sign " + i]).Where(s => mark.Id.EndsWith("/More")))
                            Assert.IsNull(mark.Box.Within(sign.Box.Grown(-.5f)), "{0} lies on {1}", mark.Id, sign.Id);
                    }
                }
            }
        }

        /// <summary>What nobody noticed when it was broken (review of T-135).</summary>
        [Test]
        public void EachIsWhatItIs()
        {
            // No items: that stops a unit like a seal does, and it is no weaker for it. And what costs health is no help.
            Assert.AreEqual(SignKind.Lock, Signs.KindOf(Ails(StatusKind.Curse)));
            Assert.AreEqual(SignKind.Down, Signs.KindOf(new EffectConfig { Kind = EffectKind.Drain }));

            // A dead boss has none.
            var desk = OverlayTests.Signed(out var boss);
            desk.Give(boss, boss, Buff(StatKind.AttackUp));
            Assert.AreEqual("up", OverlayTests.SignsOf(desk, desk.Group("Boss")));
            boss.Alive = false;
            Assert.AreEqual("", OverlayTests.SignsOf(desk, desk.Group("Boss")));

            // A state that comes with a moment: its bar is as long as that says.
            var stance = new EffectConfig { Kind = EffectKind.Stance, Target = EffectTarget.Self, DurationTicks = 400 };
            var unit = new UnitState(0, Side.Players, 0, 0, new UnitSetup { Unit = new UnitConfig { MaxHealth = 1, Moments = new[] { new MomentConfig { When = Game.Sim.Moment.WasHit, Effects = new[] { stance } } } } }, true);
            (unit.Stance.Stage, unit.Stance.Until) = (1, 100);
            var found = new Sign[Signs.Most];
            Assert.AreEqual(1, new Signs(unit, new[] { unit }, desk.Fight.Rules).Read(0, found, out _));
            Assert.AreEqual((SignKind.State, .25f), (found[0].Kind, found[0].Rest));
        }
    }
}
