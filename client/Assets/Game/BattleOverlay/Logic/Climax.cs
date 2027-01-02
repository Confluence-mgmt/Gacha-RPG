using System;
using Game.BattleView;
using Game.Sim;

namespace Game.BattleOverlay
{
    /// <summary>When the heaviest blow of an Arts falls. It is the moment that the eye waits for, and two of them in one moment are none (T-258).</summary>
    public static class Climax
    {
        /// <summary>In ticks: so long after the heaviest blow of one Arts that of the next one falls at the soonest (T-264): a third of a second. Each tick more is one in which the enemy strikes.</summary>
        public static int TicksApart(float speed) => speed > 1 ? 16 : 12;

        /// <summary>Its hit with the most power, and of equals the last. -1: it strikes nobody.</summary>
        public static int HitOf(ActionConfig action)
        {
            var heaviest = -1;
            for (var i = 0; i < action.Hits.Length; i++)
                if (heaviest < 0 || action.Hits[i].RateBp >= action.Hits[heaviest].RateBp) heaviest = i;
            return heaviest;
        }

        /// <summary>In so many ticks, if he were to begin in the next one. Null: it strikes nobody.</summary>
        public static float? Of(Fight fight, UnitState unit, ActionSlot slot)
        {
            if (unit.Config.ActionIn(slot) is not { } action || HitOf(action) is not (>= 0 and var hit)) return null;
            return 1 + Walk(fight, unit, action) + action.Hits[hit].AtTick;
        }

        /// <summary>In so many ticks, of the Arts that he works on. Null: he does not, or it has fallen.</summary>
        public static float? Left(Fight fight, UnitState unit)
        {
            var does = unit.Action;
            if (does.Phase == ActionPhase.None || does.Slot < ActionSlot.Arts || does.Slot > ActionSlot.SuperArts || unit.RunningAction is not { } action || HitOf(action) is not (>= 0 and var hit)) return null;
            if (does.Phase == ActionPhase.Approaching) return Walk(fight, unit, action) + action.Hits[hit].AtTick;
            return does.NextHit > hit ? (float?)null : action.Hits[hit].AtTick - (fight.State.Tick - does.StartTick);
        }

        /// <summary>In so many ticks his first blow falls, if he were to begin in the next one. Null: it strikes nobody.</summary>
        public static float? First(Fight fight, UnitState unit, ActionSlot slot) =>
            unit.Config.ActionIn(slot) is { Hits: { Length: > 0 } } action ? 1 + Walk(fight, unit, action) + action.Hits[0].AtTick : (float?)null;

        /// <summary>In so many ticks the last one falls of the Arts that he would begin in the next one. Null: it strikes nobody.</summary>
        public static float? LastOf(Fight fight, UnitState unit, ActionSlot slot) =>
            unit.Config.ActionIn(slot) is { Hits: { Length: > 0 } } action ? 1 + Walk(fight, unit, action) + action.Hits[action.Hits.Length - 1].AtTick : (float?)null;

        /// <summary>In so many ticks the last blow falls of the Arts that he works on. Null: he does not, or it has fallen.</summary>
        public static float? LastLeft(Fight fight, UnitState unit)
        {
            var does = unit.Action;
            if (does.Phase == ActionPhase.None || does.Slot < ActionSlot.Arts || does.Slot > ActionSlot.SuperArts || unit.RunningAction is not { } action || action.Hits.Length == 0) return null;
            var last = action.Hits[action.Hits.Length - 1].AtTick;
            if (does.Phase == ActionPhase.Approaching) return Walk(fight, unit, action) + last;
            return does.NextHit >= action.Hits.Length ? (float?)null : last - (fight.State.Tick - does.StartTick);
        }

        /// <summary>How long he walks until he is near enough, as the sim will have him walk. The enemy may come towards him or go: it is an estimate.</summary>
        private static float Walk(Fight fight, UnitState unit, ActionConfig action)
        {
            if (action.Area.Shape == AreaShape.All || unit.Config.Movement.SpeedMilli <= 0) return 0;
            var rules = fight.Rules.Movement;
            var isClose = unit.Config.Movement.Style is MovementStyle.Melee or MovementStyle.Dash;
            long reach = action.ReachMilli > 0 ? action.ReachMilli : isClose ? rules.MeleeReachMilli : rules.RangedHoldMaxMilli;
            var nearest = float.PositiveInfinity;
            foreach (var other in fight.State.Units)
            {
                if (other.Side == unit.Side || !other.Targetable) continue;
                float across = Math.Max(0, Math.Abs(other.Movement.X - unit.Movement.X) - unit.Config.Movement.HalfWidthMilli - other.Config.Movement.HalfWidthMilli), rows = rules.DepthMatters ? other.Movement.Y - unit.Movement.Y : 0;
                nearest = Math.Min(nearest, (float)Math.Sqrt((across * across) + (rows * rows)));
            }
            return float.IsPositiveInfinity(nearest) ? 0 : Math.Max(0, nearest - reach) / unit.Config.Movement.SpeedMilli;
        }
    }
}
