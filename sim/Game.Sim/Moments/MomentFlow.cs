using System;

namespace Game.Sim
{
    /// <summary>
    /// Things that happen by themselves. A moment is no action: no stun stops it, it costs nothing and cancels nothing. What it brings makes
    /// no other moment in the same tick, because no effect hits or fells anybody. So there is no chain without an end.
    /// </summary>
    internal static class MomentFlow
    {
        public static void CheckSetup(BattleState state)
        {
            foreach (UnitState unit in state.Units)
                if (unit.Config.Moments.Length > MomentState.Most) throw new ArgumentException("A unit has more moments than MomentState.Most.", nameof(state));
        }

        /// <summary>The end of step 6. All hits of the tick have landed; who is at 0 health by now gets nothing for them.</summary>
        public static void AfterHits(BattleContext ctx)
        {
            for (int i = 0; i < ctx.LandedHits.Count; i++)
            {
                UnitState unit = ctx.State.Units[ctx.LandedHits[i].Target];
                if (unit.Targetable && Has(unit, Moment.WasHit) && IsFirstOf(ctx, unit, ctx.LandedHits[i].ActionSerial)) Come(ctx, unit, Moment.WasHit);
            }
        }

        /// <summary>
        /// Step 10, when everybody at 0 has fallen and those whom an action called back stand. First the last breaths, then those who
        /// stood through this tick see who fell. Each time by the order of the units, so of two who fell the lowest slot comes first.
        /// </summary>
        /// <param name="fallen">Places of those who fell in this tick, also of those who stand again.</param>
        public static void AfterFalls(BattleContext ctx, RefList<int> fallen)
        {
            for (int i = 0; i < fallen.Count; i++) Come(ctx, ctx.State.Units[fallen[i]], Moment.SelfFell);
            foreach (UnitState unit in ctx.State.Units)
            {
                if (!unit.Targetable || !Has(unit, Moment.AllyFell) || Contains(fallen, unit.Index)) continue;
                for (int i = 0; i < fallen.Count; i++)
                {
                    UnitState ally = ctx.State.Units[fallen[i]];
                    if (ally.Side == unit.Side) Come(ctx, unit, Moment.AllyFell, ally);
                }
            }
        }

        private static void Come(BattleContext ctx, UnitState unit, Moment when, UnitState? ally = null)
        {
            MomentConfig[] moments = unit.Config.Moments;
            for (int i = 0; i < moments.Length; i++)
            {
                long bit = 1L << i;
                if (moments[i].When != when || (unit.Moments.Spent & bit) != 0 || !IsOfUse(ctx, unit, moments[i], ally)) continue;
                if (moments[i].OncePerFight) unit.Moments.Spent |= bit;
                foreach (EffectConfig effect in moments[i].Effects)
                {
                    ctx.Modules.Effects.Apply(ctx, unit, unit, effect, ally);
                    // At once, so that whoever is called back gets the rest too. In step 6 step 10 is still to come.
                    if (when != Moment.WasHit) DeathStep.StandUpCalled(ctx);
                }
            }
        }

        /// <summary>One that calls back waits for somebody to call, whatever else it brings. Any other needs somebody who gets something.</summary>
        private static bool IsOfUse(BattleContext ctx, UnitState unit, MomentConfig moment, UnitState? ally)
        {
            bool calls = false, reaches = false;
            foreach (EffectConfig effect in moment.Effects)
            {
                bool now = EffectFlow.Reaches(ctx, unit, effect, ally);
                if (now && effect.Kind == EffectKind.Revive) return true;
                calls |= effect.Kind == EffectKind.Revive;
                reaches |= now;
            }

            return reaches && !calls;
        }

        /// <summary>Has this action not paid yet? Then it has now. Forgets those that cannot strike any more.</summary>
        private static bool IsFirstOf(BattleContext ctx, UnitState unit, int serial)
        {
            RefList<int> paid = unit.Moments.HitBy;
            if (Contains(paid, serial)) return false;
            for (int i = paid.Count - 1; i >= 0; i--)
                if (!IsSomebodys(ctx, paid[i])) paid.RemoveAt(i);
            paid.Add(serial);
            return true;
        }

        /// <summary>A unit has one action at a time, and its number stays until the next one.</summary>
        private static bool IsSomebodys(BattleContext ctx, int serial)
        {
            foreach (UnitState unit in ctx.State.Units)
                if (unit.Present && unit.Action.Serial == serial) return true;
            return false;
        }

        private static bool Has(UnitState unit, Moment when)
        {
            foreach (MomentConfig moment in unit.Config.Moments)
                if (moment.When == when) return true;
            return false;
        }

        private static bool Contains(RefList<int> list, int value)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == value) return true;
            return false;
        }
    }
}
