namespace Game.Sim
{
    /// <summary>Step 3. The boss gauge first, then every enemy with a skill that is ready uses it on a random player's unit.
    /// A skill that strikes one unit goes to one that taunts, if there is any. The team of another player had its turn in step 2.</summary>
    public sealed class EnemyStep : IEnemyStep
    {
        private static readonly ActionSlot[] Skills =
        {
            ActionSlot.Skill, ActionSlot.EnemySkill2, ActionSlot.EnemySkill3, ActionSlot.EnemySkill4,
        };

        public void ChooseForEnemies(BattleContext ctx)
        {
            ctx.Modules.Break.AdvanceBossGauge(ctx);
            for (int i = ctx.State.PlayerCount; i < ctx.State.Units.Length; i++)
            {
                UnitState enemy = ctx.State.Units[i];
                // After the warning a boss starts nothing else, or the big attack would have to wait for it.
                if (!enemy.Present || enemy.IsOfTeam || enemy.Action.StopsAll || AllOrbsFull(ctx, enemy) || RandomSkill(ctx, enemy) is not { } skill) continue;
                bool single = skill.Area.Shape == AreaShape.Single;
                UnitState? target = RandomPlayer(ctx, single && AnyTaunts(ctx));
                if (target != null) ctx.Modules.Actions.TryStart(ctx, enemy, skill.Slot, target);
            }
        }

        private static bool AllOrbsFull(BattleContext ctx, UnitState enemy)
        {
            int all = ctx.Config.Break.OrbsToCast;
            return all > 0 && enemy.Break.Orbs >= all;
        }

        /// <summary>One of those that are ready. Draws only when there is a choice.</summary>
        private static ActionConfig? RandomSkill(BattleContext ctx, UnitState enemy)
        {
            int count = 0;
            foreach (ActionSlot slot in Skills)
                if (IsReady(ctx, enemy, slot)) count++;
            if (count == 0) return null;
            int left = count == 1 ? 0 : ctx.Rng.Enemy.NextBelow(count);
            foreach (ActionSlot slot in Skills)
                if (IsReady(ctx, enemy, slot) && left-- == 0) return enemy.ActionIn(slot);
            return null;
        }

        private static bool IsReady(BattleContext ctx, UnitState enemy, ActionSlot slot) =>
            // The wait first: a look at one number, and the answer in most ticks.
            ctx.Tick >= enemy.Action.ReadyAt(slot) && ctx.Modules.Actions.Check(ctx, enemy, slot) == ActionRefusal.None && !(enemy.ActionIn(slot) is { } skill && StanceFlow.IsWasted(enemy, skill));

        private static bool AnyTaunts(BattleContext ctx)
        {
            for (int i = 0; i < ctx.State.PlayerCount; i++)
                if (ctx.State.Units[i].Targetable && ctx.State.Units[i].Status.IsTaunting) return true;
            return false;
        }

        private static UnitState? RandomPlayer(BattleContext ctx, bool tauntingOnly)
        {
            int count = 0;
            for (int i = 0; i < ctx.State.PlayerCount; i++)
                if (IsChoice(ctx.State.Units[i], tauntingOnly)) count++;
            if (count == 0) return null;
            int left = ctx.Rng.Enemy.NextBelow(count);
            for (int i = 0; ; i++)
                if (IsChoice(ctx.State.Units[i], tauntingOnly) && left-- == 0) return ctx.State.Units[i];
        }

        private static bool IsChoice(UnitState unit, bool tauntingOnly) => unit.Targetable && (!tauntingOnly || unit.Status.IsTaunting);
    }
}
