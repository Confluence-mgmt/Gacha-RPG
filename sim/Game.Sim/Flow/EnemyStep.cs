namespace Game.Sim
{
    /// <summary>Step 3. The boss gauge first, then every enemy whose skill is ready uses it on a random player's unit.</summary>
    public sealed class EnemyStep : IEnemyStep
    {
        public void ChooseForEnemies(BattleContext ctx)
        {
            ctx.Modules.Break.AdvanceBossGauge(ctx);
            for (int i = ctx.State.PlayerCount; i < ctx.State.Units.Length; i++)
            {
                UnitState enemy = ctx.State.Units[i];
                if (!enemy.Present || ctx.Modules.Actions.Check(ctx, enemy, ActionSlot.Skill) != ActionRefusal.None) continue;
                UnitState? target = RandomPlayer(ctx);
                if (target != null) ctx.Modules.Actions.TryStart(ctx, enemy, ActionSlot.Skill, target);
            }
        }

        private static UnitState? RandomPlayer(BattleContext ctx)
        {
            int count = 0;
            for (int i = 0; i < ctx.State.PlayerCount; i++)
                if (ctx.State.Units[i].Targetable) count++;
            if (count == 0) return null;
            int left = ctx.Rng.Enemy.NextBelow(count);
            for (int i = 0; ; i++)
                if (ctx.State.Units[i].Targetable && left-- == 0) return ctx.State.Units[i];
        }
    }
}
