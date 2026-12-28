namespace Game.Sim
{
    /// <summary>The "if this" of a rule.</summary>
    internal static class AutoConditions
    {
        /// <param name="target">The enemy the condition is about, so that the action goes to it. Null: nobody in particular.</param>
        public static bool Holds(BattleContext ctx, UnitState unit, AutoRule rule, out UnitState? target)
        {
            target = null;
            switch (rule.Condition)
            {
                case AutoCondition.EnemyBroken:
                case AutoCondition.BossOrbsAtLeast:
                case AutoCondition.EnemyHasStatus:
                    target = FirstEnemy(ctx, unit, rule);
                    return target != null;
                case AutoCondition.OwnHealthUnder: return ConditionFlow.IsUnder(unit, rule.Value);
                case AutoCondition.OwnHealthAtLeast: return !ConditionFlow.IsUnder(unit, rule.Value);
                case AutoCondition.AnyAllyHealthUnder: return AnyAllyUnder(ctx, unit, rule.Value);
                case AutoCondition.OwnGaugeAtLeast: return unit.Gauge.Milli >= rule.Value;
                case AutoCondition.WaveIs: return ctx.State.Wave + 1 == rule.Value;
                case AutoCondition.EnemiesAtLeast: return CountEnemies(ctx, unit) >= rule.Value;
                default: return false;
            }
        }

        /// <summary>The first one that this side fights against.</summary>
        public static UnitState? FirstBoss(BattleContext ctx, Side side)
        {
            var (from, end) = ctx.State.PlacesOf(BattleState.Other(side));
            for (int i = from; i < end; i++)
                if (ctx.State.Units[i].Targetable && ctx.State.Units[i].Config.IsBoss) return ctx.State.Units[i];
            return null;
        }

        private static UnitState? FirstEnemy(BattleContext ctx, UnitState unit, AutoRule rule)
        {
            var (from, end) = ctx.State.PlacesOf(BattleState.Other(unit.Side));
            for (int i = from; i < end; i++)
            {
                UnitState enemy = ctx.State.Units[i];
                if (!enemy.Targetable) continue;
                bool fits = rule.Condition switch
                {
                    AutoCondition.EnemyBroken => enemy.Break.IsBroken,
                    AutoCondition.EnemyHasStatus => ConditionFlow.HasStatus(enemy, rule.Status, rule.Level),
                    _ => enemy.Config.IsBoss && enemy.Break.Orbs >= rule.Value,
                };
                if (fits) return enemy;
            }

            return null;
        }

        private static bool AnyAllyUnder(BattleContext ctx, UnitState unit, long shareBp)
        {
            var (from, end) = ctx.State.PlacesOf(unit.Side);
            for (int i = from; i < end; i++)
                if (ctx.State.Units[i].Targetable && ConditionFlow.IsUnder(ctx.State.Units[i], shareBp)) return true;
            return false;
        }

        private static int CountEnemies(BattleContext ctx, UnitState unit)
        {
            var (from, end) = ctx.State.PlacesOf(BattleState.Other(unit.Side));
            int count = 0;
            for (int i = from; i < end; i++)
                if (ctx.State.Units[i].Targetable) count++;
            return count;
        }
    }
}
