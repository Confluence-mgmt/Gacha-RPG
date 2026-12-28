namespace Game.Sim
{
    /// <summary>Begins, lifts and ends the state of a unit. One clock from the first moment on: neither a second light nor the second stage moves it.</summary>
    internal static class StanceFlow
    {
        public static void Start(BattleContext ctx, UnitState unit, EffectConfig effect)
        {
            if (unit.Stance.Stage > 0) return;
            unit.Stance.Until = Ticks.After(ctx.Tick, effect.DurationTicks);
            Reach(ctx, unit, 1, BattleEventType.StanceStarted, effect.DurationTicks);
        }

        public static void Raise(BattleContext ctx, UnitState unit)
        {
            if (unit.Stance.Stage <= 0 || unit.Stance.Stage >= StanceState.Most) return;
            Reach(ctx, unit, unit.Stance.Stage + 1, BattleEventType.StanceRaised, unit.Stance.Until - ctx.Tick);
        }

        /// <summary>Step 8, before the timers of the modules: what goes with the state pays for its last second and ends in the same tick.</summary>
        public static void AdvanceTimer(BattleContext ctx, UnitState unit)
        {
            if (unit.Stance.Stage > 0 && unit.Stance.Until <= ctx.Tick) End(ctx, unit);
        }

        /// <summary>Its time is over or the unit falls. The modules end what went with it, see <see cref="IsOver"/>.</summary>
        public static void End(BattleContext ctx, UnitState unit)
        {
            if (unit.Stance.Stage == 0) return;
            Tell(ctx, unit, BattleEventType.StanceEnded, 0);
            unit.Stance.Stage = 0;
            unit.Stance.Until = 0;
        }

        /// <summary>
        /// Does this effect go now because the state of its giver is over? Only a passive, which has no end of its own. What an action gave runs
        /// out by itself, and an ailment stays until it is cleansed.
        /// </summary>
        public static bool IsOver(BattleContext ctx, EffectConfig effect, int giver) =>
            effect.Stage > ctx.State.Units[giver].Stance.Stage && effect.SurvivesDeath && effect.Kind != EffectKind.Ailment;

        /// <summary>All that this action is for is the state, and it would change nothing there now: it burns already, or there is nothing to lift. What it costs is no reason to use it.</summary>
        public static bool IsWasted(UnitState unit, ActionConfig action)
        {
            foreach (HitConfig hit in action.Hits)
                if (hit.RateBp > 0 || hit.BreakDamage > 0 || hit.Effects.Length > 0) return false;
            bool isForIt = false;
            foreach (EffectConfig effect in action.Effects)
            {
                bool lights = effect.Kind == EffectKind.Stance, lifts = effect.Kind == EffectKind.StanceUp;
                isForIt |= lights || lifts;
                if (effect.Stage > unit.Stance.Stage || effect.Kind == EffectKind.SpendHealth || effect.Kind == EffectKind.Drain) continue;
                if (lights ? unit.Stance.Stage == 0 : !lifts || unit.Stance.Stage == 1) return false;
            }

            return isForIt;
        }

        /// <summary>A light while the unit is in its state, or a lift without one or at the last stage. Any other effect: no.</summary>
        public static bool IsForNothing(UnitState unit, EffectConfig effect) =>
            effect.Kind == EffectKind.Stance ? unit.Stance.Stage > 0
            : effect.Kind == EffectKind.StanceUp && (unit.Stance.Stage <= 0 || unit.Stance.Stage >= StanceState.Most);

        /// <summary>Would it bring the unit into its state now?</summary>
        public static bool Lights(UnitState unit, ActionConfig action)
        {
            if (unit.Stance.Stage > 0) return false;
            foreach (EffectConfig effect in action.Effects)
                if (effect.Kind == EffectKind.Stance && effect.Stage == 0) return true;
            return false;
        }

        private static void Reach(BattleContext ctx, UnitState unit, int stage, BattleEventType type, int ticks)
        {
            unit.Stance.Stage = stage;
            Tell(ctx, unit, type, ticks);
            foreach (EffectConfig passive in unit.Config.Passives)
                if (passive.Stage == stage) ctx.Modules.Effects.Apply(ctx, unit, unit, passive);
        }

        private static void Tell(BattleContext ctx, UnitState unit, BattleEventType type, int ticks) =>
            ctx.Emit(new BattleEvent(type, unit.Index, unit.Index) { Kind = unit.Stance.Stage, Amount = ticks });
    }
}
