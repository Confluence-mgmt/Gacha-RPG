namespace Game.Sim
{
    /// <summary>Step 3. The boss gauge first, then every enemy whose skill is ready uses it on a random player's unit.
    /// A skill that strikes one unit goes to one that taunts, if there is any.</summary>
    public sealed class EnemyStep : IEnemyStep
    {
        public void ChooseForEnemies(BattleContext ctx)
        {
            ctx.Modules.Break.AdvanceBossGauge(ctx);
            for (int i = ctx.State.PlayerCount; i < ctx.State.Units.Length; i++)
            {
                UnitState enemy = ctx.State.Units[i];
                ActionConfig? skill = enemy.Config.ActionIn(ActionSlot.Skill);
                if (!enemy.Present || skill == null || ctx.Modules.Actions.Check(ctx, enemy, ActionSlot.Skill) != ActionRefusal.None) continue;
                bool single = skill.Area.Shape == AreaShape.Single;
                UnitState? target = RandomPlayer(ctx, single && AnyTaunts(ctx));
                if (target != null) ctx.Modules.Actions.TryStart(ctx, enemy, ActionSlot.Skill, target);
            }
        }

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
