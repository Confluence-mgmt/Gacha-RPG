using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using static Game.Sim.Tests.MovementKit;

namespace Game.Sim.Tests
{
    public class MovementTests
    {
        /// <summary>Random fights in the check (ruling R35). Raise it for a long run.</summary>
        private const int Fights = 500;

        private static readonly ActionConfig Strike = Kit.Action(ActionSlot.Basic) with { CooldownTicks = 90 };

        private static long DistanceSquared(UnitState a, UnitState b)
        {
            long x = a.Movement.X - b.Movement.X, y = a.Movement.Y - b.Movement.Y;
            return x * x + y * y;
        }

        private static bool Within(UnitState a, UnitState b, long distance) => DistanceSquared(a, b) <= distance * distance;

        // The style in a real battle: one unit against an enemy that stands still.
        [Theory]
        [InlineData(MovementStyle.Melee, MovementTestRules.Walk)]
        [InlineData(MovementStyle.Dash, MovementTestRules.Dash)]
        [InlineData(MovementStyle.Ranged, MovementTestRules.Walk)]
        [InlineData(MovementStyle.Float, MovementTestRules.Walk)]
        public void EachStyle(MovementStyle style, int speed)
        {
            var setup = new BattleSetup
            {
                Players = new[] { At(2_000, 3_000, Styled(style, speed) with { Actions = new[] { Strike with { CooldownTicks = 200 } } }) },
                Waves = new[] { new WaveSetup { Enemies = new[] { At(18_000, 1_000, Kit.Boss) } } },
            };
            Battle battle = Battle.Create(Kit.Config, setup, 1, Kit.Fakes(movement: new MovementModule()));
            UnitState unit = battle.State.Units[0], enemy = battle.State.Units[1];
            var starts = new List<int>();
            bool homeBetween = false;
            for (int tick = 1; tick <= 420; tick++)
            {
                (int X, int Y) before = unit.Place();
                bool wasPerforming = unit.Action.Phase == ActionPhase.Performing;
                battle.Step();
                Assert.InRange(Math.Abs(unit.Movement.X - before.X), 0, speed);
                if (wasPerforming) Assert.Equal(before, unit.Place());
                if (battle.Events.All(BattleEventType.ActionStarted).Any())
                {
                    starts.Add(tick);
                    Assert.True(Within(unit, enemy, style <= MovementStyle.Dash ? 1_500 : 12_000));
                }

                if (starts.Count == 1 && unit.Place() == (2_000, 3_000)) homeBetween = true;
                if (style >= MovementStyle.Ranged && starts.Count > 0)
                {
                    Assert.True(Within(unit, enemy, 12_000) && !Within(unit, enemy, 7_999), $"tick {tick}");
                    Assert.Equal(3_000, unit.Movement.Y); // it keeps its row
                }
            }

            Assert.True(starts.Count >= 2, "it strikes again and again");
            Assert.Equal(style <= MovementStyle.Dash, homeBetween); // goes in, strikes, returns
            int path = style <= MovementStyle.Dash ? 14_500 : 4_100;
            Assert.InRange(starts[0], path / speed, path / speed + 4); // no detour, a dash is four times as fast
        }

        [Fact]
        public void RangedStepsBackFromSomebodyNear()
        {
            BattleContext ctx = Field(new[] { At(6_000, 0, Styled(MovementStyle.Ranged)), At(18_000, 0) }, new[] { At(9_000, 1_000), At(9_000, 0, Styled(MovementStyle.Float)) });
            UnitState unit = ctx.State.Units[0], enemy = ctx.State.Units[2], floating = ctx.State.Units[3];
            floating.Present = false;
            ctx.Move();
            Assert.Equal((5_800, 0), unit.Place());
            ctx.Move(60);
            Assert.Equal((1_062, 0), unit.Place()); // 8 away, counting the row: at least 7,937.3 across
            Assert.False(Within(unit, enemy, 7_999));

            // With the back to the wall it stays there and can still fight.
            enemy.Movement.X = 5_000;
            ctx.Move(60);
            Assert.Equal((0, 0), unit.Place());
            Assert.True(ctx.Modules.Movement.InReach(ctx, unit, enemy, Strike));
        }

        [Theory]
        [InlineData(MovementStyle.Melee, 0, 1_500)]
        [InlineData(MovementStyle.Dash, 0, 1_500)]
        [InlineData(MovementStyle.Ranged, 0, 12_000)]
        [InlineData(MovementStyle.Float, 0, 12_000)]
        [InlineData(MovementStyle.Melee, 5_000, 5_000)]
        [InlineData(MovementStyle.Ranged, 5_000, 5_000)]
        [InlineData(MovementStyle.Ranged, 500, 500)]
        [InlineData(MovementStyle.Ranged, 15_000, 15_000)]
        public void ReachIsThatOfTheActionOrTheStyle(MovementStyle style, int reach, int expected)
        {
            ActionConfig action = Strike with { ReachMilli = reach };
            BattleContext ctx = Field(new[] { At(1_000, 4_000, Styled(style) with { Actions = new[] { action } }) }, new[] { At(19_000, 0) });
            UnitState unit = ctx.State.Units[0], enemy = ctx.State.Units[1];
            unit.Movement.Y = 0;
            unit.Movement.X = 19_000 - expected;
            Assert.True(ctx.Modules.Movement.InReach(ctx, unit, enemy, action));
            unit.Movement.X--;
            Assert.False(ctx.Modules.Movement.InReach(ctx, unit, enemy, action));
            unit.Movement.X++;
            unit.Movement.Y++;
            Assert.False(ctx.Modules.Movement.InReach(ctx, unit, enemy, action));

            // And it always gets there, from another row too.
            (unit.Movement.X, unit.Movement.Y) = (1_000, 4_000);
            unit.Approach(enemy);
            ctx.Move(120);
            Assert.True(ctx.Modules.Movement.InReach(ctx, unit, enemy, action));
            (int X, int Y) there = unit.Place();
            ctx.Move();
            Assert.Equal(there, unit.Place());
        }

        // The smallest steps still arrive: rounding never holds anybody.
        [Fact]
        public void SlowUnitsArrive()
        {
            for (int row = 0; row <= 4_000; row += 500)
            {
                BattleContext ctx = Field(new[] { At(16_000, row, Styled(MovementStyle.Melee, 1)) }, new[] { At(18_000, 2_000) });
                UnitState unit = ctx.State.Units[0];
                unit.Approach(ctx.State.Units[1]);
                ctx.Move(2_500);
                Assert.True(ctx.Modules.Movement.InReach(ctx, unit, ctx.State.Units[1], Strike));
                unit.Action.Phase = ActionPhase.None;
                ctx.Move(2_500);
                Assert.Equal((16_000, row), unit.Place());
            }
        }

        [Fact]
        public void BothSidesMoveAlike()
        {
            BattleContext ctx = Field(
                new[] { At(1_000, 700, Styled(MovementStyle.Melee, 333)) }, new[] { At(19_000, 700, Styled(MovementStyle.Melee, 333)), At(9_000, 3_000), });
            UnitState player = ctx.State.Units[0], enemy = ctx.State.Units[1];
            for (int i = 0; i < 20; i++)
            {
                // Each goes for a point of its own, the mirror of the other's.
                (player.Movement.HomeX, player.Movement.HomeY) = (9_000, 3_000);
                (enemy.Movement.HomeX, enemy.Movement.HomeY) = (11_000, 3_000);
                ctx.Move();
                Assert.Equal((20_000 - player.Movement.X, player.Movement.Y), enemy.Place());
            }
        }

        [Fact]
        public void StunnedBrokenAndFallenStandStill()
        {
            UnitSetup walker = At(2_000, 0, Styled(MovementStyle.Melee));
            BattleContext ctx = Field(new[] { walker, walker, walker, walker }, new[] { At(18_000, 0) });
            UnitState[] units = ctx.State.Units;
            foreach (UnitState unit in units.Take(4)) unit.Approach(units[4]);
            units[1].Status.Set(StatusKind.Freeze, true);
            units[2].Break.IsBroken = true;
            units[3].Alive = false;
            ctx.Move(3);
            Assert.Equal(new[] { 2_600, 2_000, 2_000, 2_000 }, units.Take(4).Select(unit => unit.Movement.X));
        }

        // Enemies on both sides must not send it back and forth.
        [Theory]
        [InlineData(MovementStyle.Ranged)]
        [InlineData(MovementStyle.Float)]
        public void RangedComesToRestBetweenEnemies(MovementStyle style)
        {
            BattleContext between = Field(new[] { At(8_000, 0, Styled(style)) }, new[] { At(4_000, 0), At(12_000, 0) });
            between.Move(100);
            Assert.Equal((0, 0), between.State.Units[0].Place()); // back to its own side, away from the nearer one

            BattleContext mirrored = Field(new[] { At(16_000, 0), At(8_000, 0) }, new[] { At(12_000, 0, Styled(style)) });
            mirrored.Move(100);
            Assert.Equal((20_000, 0), mirrored.State.Units[2].Place());

            for (int number = 0; number < Fights; number++)
            {
                var random = new Random(number);
                UnitSetup Anywhere(UnitConfig? unit = null) => At(random.Next(20_001), random.Next(4_001), unit);
                BattleContext ctx = Field(
                    new[] { Anywhere(Styled(style)) }, Enumerable.Range(0, random.Next(1, 5)).Select(_ => Anywhere()).ToArray());
                ctx.Move(250);
                (int X, int Y) rest = ctx.State.Units[0].Place();
                for (int tick = 0; tick < 4; tick++)
                {
                    ctx.Move();
                    Assert.True(rest == ctx.State.Units[0].Place(), $"field {number}: {rest} to {ctx.State.Units[0].Place()}");
                }
            }
        }

        /// <summary>Somebody who stands behind the enemy goes back to the nearest good place on his own side, and not to the farthest.</summary>
        [Theory]
        [InlineData(MovementStyle.Ranged, MovementTestRules.Walk)]
        [InlineData(MovementStyle.Float, MovementTestRules.Walk)]
        [InlineData(MovementStyle.Ranged, 30_000)] // there in one tick: whoever walks passes the enemy and is put right on the way
        public void WrongSideNearestSpot(MovementStyle style, int speed)
        {
            // Both wait 10 beyond. The first also stands well inside its reach there.
            BattleContext ctx = Field(new[] { At(20_000, 0, Styled(style, speed)) }, new[] { At(10_000, 0) });
            ctx.Move(100);
            Assert.Equal((2_000, 0), ctx.State.Units[0].Place());
            BattleContext mirrored = Field(new[] { At(10_000, 0) }, new[] { At(0, 0, Styled(style, speed)) });
            mirrored.Move(100);
            Assert.Equal((18_000, 0), mirrored.State.Units[1].Place());
        }

        // An action can be aimed at somebody who is not the nearest.
        [Theory]
        [InlineData(MovementStyle.Melee, 16_500, 60, 14_000, 13_500)]
        [InlineData(MovementStyle.Dash, 16_500, 60, 14_000, 13_500)]
        [InlineData(MovementStyle.Ranged, 6_000, 15, 5_000, 4_000)]
        [InlineData(MovementStyle.Float, 6_000, 15, 5_000, 4_000)]
        public void WalksToTheChosenTargetUntilItFalls(MovementStyle style, int atChosen, int ticks, int halfway, int atNearest)
        {
            BattleContext Walk()
            {
                BattleContext ctx = Field(new[] { At(2_000, 0, Styled(style)) }, new[] { At(12_000, 0), At(18_000, 0) });
                ctx.State.Units[0].Approach(ctx.State.Units[2]);
                return ctx;
            }

            BattleContext arrives = Walk();
            arrives.Move(100);
            Assert.Equal(atChosen, arrives.State.Units[0].Movement.X);

            BattleContext falls = Walk();
            falls.Move(ticks);
            Assert.Equal(halfway, falls.State.Units[0].Movement.X); // already past the place it takes for the nearest one
            falls.State.Units[2].Health = 0;
            falls.Move(100);
            Assert.Equal(atNearest, falls.State.Units[0].Movement.X);
        }

        [Theory]
        [InlineData(MovementStyle.Melee, 0, 16_500)]
        [InlineData(MovementStyle.Dash, 0, 16_500)]
        [InlineData(MovementStyle.Ranged, 0, 6_000)]
        [InlineData(MovementStyle.Ranged, 500, 17_500)]
        [InlineData(MovementStyle.Float, 500, 17_500)]
        public void WalksInItsRowWhenRowsDoNotCount(MovementStyle style, int reach, int expected)
        {
            UnitConfig config = Styled(style) with { Actions = new[] { Strike with { ReachMilli = reach } } };
            BattleContext ctx = Field(new[] { At(2_000, 3_000, config) }, new[] { At(18_000, 0) }, MovementTestRules.Spec with { DepthMatters = false });
            UnitState unit = ctx.State.Units[0];
            unit.Approach(ctx.State.Units[1]);
            for (int tick = 0; tick < 100; tick++)
            {
                ctx.Move();
                Assert.Equal(3_000, unit.Movement.Y);
            }

            Assert.Equal(expected, unit.Movement.X);
        }

        // Its way is measured to the edge, not to a point beyond: it gets back into its row while it steps back.
        [Fact]
        public void CorneredUnitTakesTheStraightWay()
        {
            BattleContext ctx = Field(new[] { At(500, 0, Styled(MovementStyle.Ranged)) }, new[] { At(5_000, 0) });
            UnitState unit = ctx.State.Units[0];
            unit.Movement.Y = 2_000;
            ctx.Move();
            Assert.Equal((452, 1_806), unit.Place()); // 200 long, towards (0, 0)
        }

        [Fact]
        public void MoveSpeedUpCounts()
        {
            BattleContext ctx = Field(new[] { At(2_000, 0, Styled(MovementStyle.Melee)) }, new[] { At(18_000, 0) });
            UnitState unit = ctx.State.Units[0];
            unit.Approach(ctx.State.Units[1]);
            unit.Stats[StatKind.MoveSpeedUp] = 5_000;
            ctx.Move();
            Assert.Equal(2_300, unit.Movement.X);
            unit.Stats[StatKind.MoveSpeedUp] = -20_000;
            ctx.Move();
            Assert.Equal(2_300, unit.Movement.X); // slowed by more than all it has: it stands, it does not walk backwards
        }

        [Theory]
        [InlineData(ActionPhase.None, false)]
        [InlineData(ActionPhase.Performing, false)]
        [InlineData(ActionPhase.Approaching, true)]
        public void RecoversInOneSecond(ActionPhase phase, bool stunned)
        {
            BattleContext ctx = Field(new[] { At(9_000, 1_000, Styled(MovementStyle.Ranged)) }, new[] { At(18_000, 0, Kit.Boss) });
            UnitState unit = ctx.State.Units[0], boss = ctx.State.Units[1];
            unit.Approach(boss);
            unit.Action.Phase = phase;
            unit.Status.Set(StatusKind.Faint, stunned);
            ctx.Move();
            Assert.Equal(9_000, unit.Movement.X);

            ctx.Modules.Movement.Push(ctx, boss, unit, 5_000);
            Assert.Equal((4_000, 1_000), unit.Place());
            BattleEvent pushed = Assert.Single(ctx.Events.All());
            Assert.Equal((BattleEventType.Pushed, 1, 0, 5_000L), (pushed.Type, pushed.Source, pushed.Target, pushed.Amount));

            int last = 4_000;
            for (int tick = 1; tick <= 30; tick++)
            {
                ctx.Move();
                Assert.InRange(unit.Movement.X - last, 1, 5_000 / 30 + 1); // it slides, it does not jump
                last = unit.Movement.X;
            }

            Assert.Equal((9_000, 1_000), unit.Place());
            ctx.Move(5);
            Assert.Equal((9_000, 1_000), unit.Place());
        }

        [Fact]
        public void PushedAgainWhileRecovering()
        {
            BattleContext ctx = Field(new[] { At(9_000, 0) }, new[] { At(18_000, 0, Kit.Boss) });
            UnitState unit = ctx.State.Units[0];
            ctx.Modules.Movement.Push(ctx, ctx.State.Units[1], unit, 3_000);
            ctx.Move(10);
            ctx.Modules.Movement.Push(ctx, ctx.State.Units[1], unit, 3_000);
            Assert.Equal(4_000, unit.Movement.X);
            ctx.Move(30);
            Assert.Equal(9_000, unit.Movement.X); // where it stood before the first push
        }

        [Fact]
        public void PushedFromBehind()
        {
            BattleContext ctx = Field(new[] { At(9_000, 0) }, new[] { At(5_000, 0, Kit.Boss) });
            UnitState unit = ctx.State.Units[0];
            ctx.Modules.Movement.Push(ctx, ctx.State.Units[1], unit, 2_000);
            Assert.Equal(11_000, unit.Movement.X); // away from the source, not towards the own side
            ctx.Move(30);
            Assert.Equal(9_000, unit.Movement.X);
        }

        [Fact]
        public void PushEndsAtTheEdge()
        {
            BattleContext ctx = Field(new[] { At(2_000, 0), At(9_000, 0) }, new[] { At(9_000, 0) });
            UnitState[] units = ctx.State.Units;
            IMovement movement = ctx.Modules.Movement;
            movement.Push(ctx, units[2], units[0], long.MaxValue);
            Assert.Equal(0, units[0].Movement.X);
            movement.Push(ctx, units[2], units[0], 1_000); // nowhere to go: nothing happens
            Assert.Equal(new[] { 2_000L }, ctx.Events.All().Select(e => e.Amount));

            movement.Push(ctx, units[2], units[1], 500); // in the same spot: back to the own side
            Assert.Equal(8_500, units[1].Movement.X);
            movement.Push(ctx, units[1], units[2], 50_000);
            Assert.Equal(20_000, units[2].Movement.X);
        }

        [Fact]
        public void FallEndsTheRecovery()
        {
            BattleContext ctx = Field(new[] { At(9_000, 0) }, new[] { At(18_000, 0) });
            UnitState unit = ctx.State.Units[0];
            ctx.Modules.Movement.Push(ctx, ctx.State.Units[1], unit, 3_000);
            unit.Alive = false;
            ctx.Modules.Movement.OnDeath(ctx, unit);
            ctx.Move(5);
            Assert.Equal(6_000, unit.Movement.X); // lies where it fell
            unit.Alive = true;
            ctx.Modules.Movement.OnRevive(ctx, unit);
            ctx.Move(5);
            Assert.Equal(6_000, unit.Movement.X); // from there on by its own legs, and these have speed 0
        }

        [Fact]
        public void EverybodyGoesHomeWhenNobodyIsLeft()
        {
            BattleContext ctx = Field(new[] { At(2_000, 1_000, Styled(MovementStyle.Ranged)), At(2_000, 0, Styled(MovementStyle.Melee)) }, new[] { At(18_000, 0) });
            ctx.Move(60);
            Assert.NotEqual(2_000, ctx.State.Units[0].Movement.X);
            ctx.State.Units[2].Health = 0;
            ctx.Move(60);
            Assert.Equal((2_000, 1_000), ctx.State.Units[0].Place());
            Assert.Equal((2_000, 0), ctx.State.Units[1].Place());
        }

        [Fact]
        public void StaysInField()
        {
            const int Ticks = 120;
            long pushes = 0, moves = 0, starts = 0;
            for (int number = 0; number < Fights; number++)
            {
                var random = new Random(number);
                BattleSetup setup = RandomSetup(random);
                Battle battle = Battle.Create(Kit.Config, setup, (ulong)number, Kit.Fakes(movement: new MovementModule()));
                UnitState[] units = battle.State.Units;
                for (int tick = 0; tick <= Ticks; tick++)
                {
                    int before = units[0].Movement.X;
                    if (tick > 0) battle.Step();
                    if (units[0].Movement.X != before) moves++;
                    foreach (UnitState unit in units)
                        if (unit.Movement.X is < 0 or > 20_000 || unit.Movement.Y is < 0 or > 4_000)
                            Assert.Fail($"fight {number} tick {tick}: unit {unit.Index} at {unit.Place()}");
                    for (int i = 0; i < battle.Events.Count; i++)
                    {
                        if (battle.Events[i].Type == BattleEventType.Pushed) pushes++;
                        if (battle.Events[i].Type == BattleEventType.ActionStarted) starts++;
                    }
                }
            }

            // Only worth something when a lot happens in these fights.
            Assert.True(pushes > Fights && starts > Fights && moves > Fights * 10, $"{pushes} pushes, {starts} actions, {moves} moves");
        }

        // Anywhere, some even outside of the field, at any speed, and most hits push.
        private static BattleSetup RandomSetup(Random random)
        {
            UnitSetup[] Side(int count) => Enumerable.Range(0, count).Select(slot =>
                new UnitSetup
                {
                    UnitSlot = slot,
                    StartX = random.Next(-2_000, 22_001),
                    StartY = random.Next(-1_000, 5_001),
                    Unit = Styled((MovementStyle)random.Next(4), random.Next(0, 1_500)) with
                    {
                        Actions = new[]
                        {
                            Strike with
                            {
                                CooldownTicks = random.Next(5, 60),
                                ReachMilli = random.Next(3) == 0 ? random.Next(1, 20_000) : 0,
                                Area = new AreaSpec { Shape = (AreaShape)random.Next(4), WidthMilli = 3_000, DepthMilli = 1_000 },
                                Hits = new[]
                                {
                                    new HitConfig
                                    {
                                        AtTick = 3,
                                        Effects = new[] { new EffectConfig { Kind = EffectKind.Push, Amount = random.Next(0, 9_000) } },
                                    },
                                },
                            },
                        },
                    },
                }).ToArray();
            return new BattleSetup { Players = Side(4), Waves = new[] { new WaveSetup { Enemies = Side(random.Next(1, 4)) } } };
        }
    }
}
