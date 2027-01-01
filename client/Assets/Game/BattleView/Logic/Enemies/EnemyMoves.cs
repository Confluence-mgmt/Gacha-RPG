using System;
using Game.Sim;

namespace Game.BattleView
{
    /// <summary>
    /// Which of his drawings an enemy shows, and how far he is from his place: whole pixels of the art, so that every pixel stays as large as those of the heroes (R75). It reads the same state as all other pictures and decides nothing.
    /// </summary>
    public static class EnemyMoves
    {
        /// <summary>He strikes so many ticks before the hit, so the blow is seen when the damage comes, and holds it so long.</summary>
        private const float StrikesBefore = 1.5f, HoldsStrike = 9;

        private const float BreathTicks = 45, HopTicks = 9, FloatTicks = 80, FallsFor = 4;
        private const int Hop = 5, Floats = 3, Back = 5, Forth = 12, Thrown = 7;

        /// <summary>How far from his place a drawing may be shown, back and forth, in pixels of the art.</summary>
        internal static (int Back, int Forth) StepsIn(EnemyPose pose) => pose switch { EnemyPose.Windup => (Back, 0), EnemyPose.Strike => (0, Forth), EnemyPose.Struck => (Thrown, 0), _ => (0, 0) };

        /// <summary>What he shows in this picture. Only for <see cref="Figure.Kind"/>.</summary>
        public static (EnemyPose Pose, int Forward, int Up) Now(Fight fight, Figure figure) =>
            Of(fight, figure, figure.Kind!.Value, figure.Pose, (float)Math.Max(0, fight.Clock.Time - figure.Late - figure.PoseSince));

        /// <summary>Forward: to whom he fights. Up: from his ground. Both in pixels of the art.</summary>
        public static (EnemyPose Pose, int Forward, int Up) Of(Fight fight, Figure figure, EnemyBody body, Pose pose, float ticks)
        {
            var unit = figure.Unit;
            if (!unit.Alive || pose == Pose.Ko) return ticks < FallsFor ? (EnemyPose.Struck, -Thrown, 0) : (EnemyPose.Down, 0, 0);
            var up = body == EnemyBody.Mage ? (int)Math.Round(Floats * Math.Sin((fight.Clock.Time + (unit.Index * 17)) / FloatTicks * 2 * Math.PI)) : 0;
            if (unit.Break.IsBroken || figure.IsHelpless) return (EnemyPose.Struck, 0, 0);

            var strikes = StrikeOf(fight, unit);
            if (strikes == EnemyPose.Strike) return (EnemyPose.Strike, Forth, up);
            // The last orb is full: the great blow comes. He holds it up until then, whatever is done to him.
            var orbs = fight.Rules.Break.OrbsToCast;
            if (strikes == EnemyPose.Windup || (!fight.IsOver && unit.Present && orbs > 0 && unit.Break.Orbs >= orbs)) return (EnemyPose.Windup, -Back, up);

            if (pose == Pose.Hit)
            {
                var left = 1 - Math.Min(1, Math.Max(0, ticks / Poses.Ticks(Pose.Hit)));
                return (EnemyPose.Struck, -(int)Math.Round(Thrown * left), up);
            }
            if (pose == Pose.Move && body != EnemyBody.Mage)
            {
                // Nobody has a drawing for walking: he comes in small hops, and nobody slides.
                var hop = Math.Abs(Math.Sin(ticks / HopTicks * Math.PI));
                return (hop > .5 ? EnemyPose.Stand : EnemyPose.Breath, 0, (int)Math.Round(Hop * hop));
            }
            var breathes = ((fight.Clock.Time / BreathTicks) + (unit.Index * .37)) % 1 > .5;
            return (breathes ? EnemyPose.Breath : EnemyPose.Stand, 0, up);
        }

        /// <summary>Up until just before each hit of what he does now, and down with it. Stand: he strikes nobody.</summary>
        private static EnemyPose StrikeOf(Fight fight, UnitState unit)
        {
            var action = unit.Action;
            if (fight.IsOver || action.Phase != ActionPhase.Performing || unit.Config.ActionIn(action.Slot) is not { } config || config.Hits.Length == 0) return EnemyPose.Stand;
            var ticks = fight.State.Tick + fight.Clock.Blend - action.StartTick;
            var last = float.NegativeInfinity;
            foreach (var hit in config.Hits)
            {
                var at = hit.AtTick - StrikesBefore;
                if (ticks < at) return ticks < last + HoldsStrike ? EnemyPose.Strike : EnemyPose.Windup;
                last = at;
            }
            return ticks < last + HoldsStrike ? EnemyPose.Strike : EnemyPose.Stand;
        }
    }
}
