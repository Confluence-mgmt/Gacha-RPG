using System;

namespace Game.Sim
{
    /// <summary>Section 6.2 of the spec: where units go by themselves, whom they pick and what an area covers.</summary>
    public sealed class MovementModule : BattleModule, IMovement
    {
        public override void OnBattleStart(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
            {
                MovementState at = unit.Movement;
                PlaceAt(ctx, at, unit.Setup.StartX, unit.Setup.StartY);
                at.HomeX = at.X;
                at.HomeY = at.Y;
            }
        }

        /// <summary>It lies where it fell.</summary>
        public override void OnDeath(BattleContext ctx, UnitState unit) => unit.Movement.RecoverUntil = 0;

        public void MoveUnits(BattleContext ctx)
        {
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.Targetable) continue;
                if (ctx.Tick <= unit.Movement.RecoverUntil) Recover(ctx, unit.Movement); // stunned or not
                else if (unit.CanAct && unit.Action.Phase != ActionPhase.Performing) FollowStyle(ctx, unit);
            }
        }

        public UnitState? PickTarget(BattleContext ctx, UnitState unit, ActionConfig? action = null)
        {
            bool tauntCounts = action == null || action.Area.Shape == AreaShape.Single;
            UnitState? best = null;
            long bestDistance = 0;
            foreach (UnitState other in ctx.State.Units)
            {
                if (!other.Targetable || other.Side == unit.Side) continue;
                long distance = DistanceSquared(ctx, unit, other);
                // Units come in the order of their slots, so among equals the first one stays.
                bool better = best == null || (!tauntCounts || other.Status.IsTaunting == best.Status.IsTaunting
                    ? distance < bestDistance
                    : other.Status.IsTaunting);
                if (!better) continue;
                best = other;
                bestDistance = distance;
            }

            return best;
        }

        public bool InReach(BattleContext ctx, UnitState unit, UnitState target, ActionConfig action)
        {
            long reach = ReachOf(ctx, unit, action);
            return DistanceSquared(ctx, unit, target) <= reach * reach;
        }

        // Every area is centred on the target, so a unit always covers what it aims at. Edges belong to the area.
        public void CollectTargets(BattleContext ctx, UnitState source, UnitState target, AreaSpec area, RefList<int> result)
        {
            MovementRules rules = ctx.Config.Movement;
            long lineDepth = area.DepthMilli > 0 ? area.DepthMilli : rules.LineAreaDepthMilli;
            foreach (UnitState other in ctx.State.Units)
            {
                if (!other.Targetable || other.Side == source.Side) continue;
                if (area.IsGround && rules.FloatIgnoresGroundAreas && other.Config.Movement.Style == MovementStyle.Float) continue;
                long across = 2 * Math.Abs((long)other.Movement.X - target.Movement.X);
                long rows = 2 * RowsBetween(ctx, other, target);
                bool covered = area.Shape switch
                {
                    AreaShape.Single => other == target,
                    AreaShape.Line => rows <= lineDepth,
                    AreaShape.Box => across <= area.WidthMilli && rows <= area.DepthMilli,
                    AreaShape.All => true,
                    _ => throw new ArgumentOutOfRangeException(nameof(area)),
                };
                if (covered) result.Add(other.Index);
            }
        }

        public void Push(BattleContext ctx, UnitState source, UnitState target, long distanceMilli)
        {
            MovementState at = target.Movement;
            int before = at.X;
            int direction = Math.Sign(at.X - source.Movement.X);
            if (direction == 0) direction = OwnSide(target);
            long distance = Math.Clamp(distanceMilli, 0, ctx.Config.Movement.FieldWidthMilli);
            PlaceAt(ctx, at, at.X + direction * distance, at.Y);
            if (at.X == before) return;

            // Pushed again on the way back: it still returns to where it stood before the first push.
            if (ctx.Tick >= at.RecoverUntil) at.RecoverX = before;
            at.RecoverUntil = Ticks.After(ctx.Tick, ctx.Config.Movement.PushRecoverTicks);
            ctx.Emit(new BattleEvent(BattleEventType.Pushed, source.Index, target.Index) { Amount = Math.Abs(at.X - before) });
        }

        /// <summary>An equal part of the way in each tick that is left.</summary>
        private static void Recover(BattleContext ctx, MovementState at) =>
            at.X += (at.RecoverX - at.X) / (at.RecoverUntil - ctx.Tick + 1);

        private static void FollowStyle(BattleContext ctx, UnitState unit)
        {
            // Nothing to do, and no distance to keep: home, wherever the enemies are.
            if (unit.Action.Phase == ActionPhase.None && IsClose(unit))
            {
                StepTo(ctx, unit, unit.Movement.HomeX, unit.Movement.HomeY);
                return;
            }

            UnitState? target = null;
            ActionConfig? action = null;
            if (unit.Action.Phase == ActionPhase.Approaching)
            {
                action = unit.RunningAction;
                if (unit.Action.Target != ActionState.NoTarget) target = ctx.State.Units[unit.Action.Target];
            }

            if (target == null || !target.Targetable) target = ctx.Modules.Movement.PickTarget(ctx, unit, action);

            if (target != null && !IsClose(unit)) HoldDistance(ctx, unit, target, ReachOf(ctx, unit, action));
            else if (target != null && action != null) GoIntoReach(ctx, unit, target, ReachOf(ctx, unit, action));
            else StepTo(ctx, unit, unit.Movement.HomeX, unit.Movement.HomeY);
        }

        /// <summary>Melee and dash: straight at the target, up to where the reach begins.</summary>
        private static void GoIntoReach(BattleContext ctx, UnitState unit, UnitState target, long reach)
        {
            long squared = DistanceSquared(ctx, unit, target);
            if (squared <= reach * reach) return;
            long distance = RootUp(squared);
            MovementState at = unit.Movement, to = target.Movement;
            long rows = ctx.Config.Movement.DepthMatters ? to.Y + (at.Y - to.Y) * reach / distance : at.Y;
            long gap = Gap(unit, target), side = Math.Sign((long)at.X - to.X);
            // Already beside the body: only the row is too far.
            long goal = gap == 0 ? at.X : to.X + side * (Bodies(unit, target) + gap * reach / distance);
            StepTo(ctx, unit, goal, rows);
        }

        /// <summary>Ranged and float: neither too near nor too far, and in the own row as long as the reach allows it.</summary>
        private static void HoldDistance(BattleContext ctx, UnitState unit, UnitState target, long far)
        {
            MovementState at = unit.Movement, to = target.Movement;
            long near = Math.Min(ctx.Config.Movement.RangedHoldMinMilli, far);
            long row = at.HomeY, rows = 0;
            if (ctx.Config.Movement.DepthMatters)
            {
                rows = Math.Clamp(at.HomeY - to.Y, -far, far);
                row = to.Y + rows;
            }

            // In its own row, where it mostly is, a root would only undo the square.
            bool inRow = rows == 0 && near >= 0;
            long nearest = inRow ? near : RootUp(Math.Max(0, near * near - rows * rows));
            long farthest = inRow ? far : Root(far * far - rows * rows);
            // Always on the own side of the target. Whoever backs off to either side swings between two enemies for ever.
            long bodies = Bodies(unit, target);
            long across = Math.Clamp(((long)at.X - to.X) * OwnSide(unit), bodies + Math.Min(nearest, farthest), bodies + farthest);
            StepTo(ctx, unit, to.X + across * OwnSide(unit), row);
        }

        /// <summary>One tick in a straight line, never past the goal.</summary>
        private static void StepTo(BattleContext ctx, UnitState unit, long x, long y)
        {
            MovementState at = unit.Movement;
            x = Math.Clamp(x, 0, ctx.Config.Movement.FieldWidthMilli);
            y = Math.Clamp(y, 0, ctx.Config.Movement.FieldDepthMilli);
            long dx = x - at.X, dy = y - at.Y;
            if (dx == 0 && dy == 0) return;
            long speed = Math.Max(0, unit.Config.Movement.SpeedMilli * (SimInfo.FullBp + unit.Stats[StatKind.MoveSpeedUp]) / SimInfo.FullBp);
            long squared = dx * dx + dy * dy;
            speed = Math.Min(speed, int.MaxValue); // its square has room
            if (squared > speed * speed)
            {
                long distance = RootUp(squared);
                x = at.X + DivideRounded(dx * speed, distance);
                y = at.Y + DivideRounded(dy * speed, distance);
            }

            PlaceAt(ctx, at, x, y);
        }

        /// <summary>The only way to a new place, so nobody can leave the field.</summary>
        private static void PlaceAt(BattleContext ctx, MovementState at, long x, long y)
        {
            at.X = (int)Math.Clamp(x, 0, ctx.Config.Movement.FieldWidthMilli);
            at.Y = (int)Math.Clamp(y, 0, ctx.Config.Movement.FieldDepthMilli);
        }

        /// <summary>Fights at arm's length and goes home in between. The others keep away.</summary>
        private static bool IsClose(UnitState unit) =>
            unit.Config.Movement.Style == MovementStyle.Melee || unit.Config.Movement.Style == MovementStyle.Dash;

        private static long ReachOf(BattleContext ctx, UnitState unit, ActionConfig? action)
        {
            if (action != null && action.ReachMilli > 0) return action.ReachMilli;
            return IsClose(unit) ? ctx.Config.Movement.MeleeReachMilli : ctx.Config.Movement.RangedHoldMaxMilli;
        }

        /// <summary>The way back: players came from the left, enemies from the right.</summary>
        private static int OwnSide(UnitState unit) => unit.Side == Side.Players ? -1 : 1;

        private static long RowsBetween(BattleContext ctx, UnitState a, UnitState b) =>
            ctx.Config.Movement.DepthMatters ? Math.Abs((long)a.Movement.Y - b.Movement.Y) : 0;

        /// <summary>Across the field, what lies between the edges of their bodies. 0 when they overlap.</summary>
        private static long Gap(UnitState a, UnitState b) => Math.Max(0, Math.Abs((long)a.Movement.X - b.Movement.X) - Bodies(a, b));

        private static long Bodies(UnitState a, UnitState b) => (long)a.Config.Movement.HalfWidthMilli + b.Config.Movement.HalfWidthMilli;

        /// <summary>From edge to edge. Squared, so that comparing needs no root and rounds nothing.</summary>
        private static long DistanceSquared(BattleContext ctx, UnitState a, UnitState b)
        {
            long across = Gap(a, b);
            long rows = RowsBetween(ctx, a, b);
            return across * across + rows * rows;
        }

        /// <summary>To the nearest whole number, the same on both sides of 0. Cutting off would hold very slow units for ever.</summary>
        private static long DivideRounded(long value, long by) => (value + Math.Sign(value) * (by / 2)) / by;

        /// <summary>The whole-number square root, rounded down. Newton's method from above.</summary>
        internal static long Root(long value)
        {
            if (value < 2) return value;
            // The first power of 2 that is not under the root. From half of the value it took ten steps more, each with a division.
            int bits = 0;
            for (long rest = value; rest > 0; rest >>= 2) bits++;
            long root = 1L << bits;
            for (long next = (root + value / root) / 2; next < root; next = (root + value / root) / 2) root = next;
            return root;
        }

        private static long RootUp(long value)
        {
            long root = Root(value);
            return root * root < value ? root + 1 : root;
        }
    }
}
