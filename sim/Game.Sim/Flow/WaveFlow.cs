namespace Game.Sim
{
    /// <summary>The start of a battle and of each wave.</summary>
    internal static class WaveFlow
    {
        public static void StartBattle(BattleContext ctx)
        {
            ArtsChainFlow.CheckRules(ctx.Config.Flow);
            MomentFlow.CheckSetup(ctx.State);
            ctx.Modules.OnBattleStart(ctx);
            ctx.Emit(new BattleEvent(BattleEventType.BattleStarted));
            for (int i = 0; i < ctx.State.PlayerCount; i++) ctx.State.Units[i].Present = true;
            StartWave(ctx, 0);
        }

        public static void StartWave(BattleContext ctx, int wave)
        {
            BattleState state = ctx.State;
            state.Wave = wave;
            foreach (UnitState unit in state.Units)
            {
                if (unit.Side == Side.Players)
                {
                    if (ctx.Config.Flow.SkillsReadyAtWaveStart && unit.Action.ReadyAt(ActionSlot.Skill) > state.Tick) unit.Action.SetReadyAt(ActionSlot.Skill, state.Tick);
                    continue;
                }

                unit.Present = unit.Wave == wave;
                if (unit.Present) unit.SpawnTick = state.Tick;
            }

            ctx.Emit(new BattleEvent(BattleEventType.WaveStarted) { Kind = wave });
            ctx.Modules.OnWaveStart(ctx);
            foreach (UnitState unit in state.Units)
            {
                if (!unit.Present) continue;
                // Players came with the first wave, and their passives run on. Only the new enemies do not have them yet.
                bool onlyForEnemies = unit.Side == Side.Players && wave > 0;
                foreach (EffectConfig passive in unit.Config.Passives)
                    if (!onlyForEnemies || passive.Target == EffectTarget.AllEnemies) ctx.Modules.Effects.Apply(ctx, unit, unit, passive);
            }
        }
    }
}
