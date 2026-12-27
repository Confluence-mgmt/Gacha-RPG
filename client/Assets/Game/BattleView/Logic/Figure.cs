using System;
using Game.Sim;

namespace Game.BattleView
{
    /// <summary>One unit as the screen shows it. It reads the state of the sim after each tick and keeps where the unit was before.</summary>
    public sealed class Figure
    {
        /// <summary>A new enemy fades in, a fallen one fades out. A fallen unit of the player stays: it can be called back.</summary>
        public const float FadeTicks = 8, LieTicks = 14, ArriveTicks = 14;

        private const float Lean = 0.04f, WalksInto = 4_500;

        private readonly float _homeX, _homeRow;
        private (float X, float Row)? _stand;
        private float _fromX, _fromDepth, _x, _depth;
        private Pose? _action;
        private int _basics;
        private double _hitUntil, _cameAt;
        private bool _seen;

        internal Figure(UnitState unit, string id)
        {
            Unit = unit;
            Id = id;
            Body = Body.Of(id, IsGiant);
            (_x, _depth) = (_fromX, _fromDepth) = (unit.Movement.X, unit.Movement.Y);
            (_homeX, _homeRow) = (_x, _depth);
        }

        /// <summary>To read: health, gauge, status, cooldowns. Nobody outside the sim changes it.</summary>
        public UnitState Unit { get; }

        /// <summary>The row in the config, "u01" or "en_ember_hound". The look and the name are found by it.</summary>
        public string Id { get; }
        public bool IsEnemy => Unit.Side == Side.Enemies;
        public bool IsGiant => Unit.Config.IsBoss;

        /// <summary>How many rows it has, and its picture.</summary>
        public Body Body { get; }

        public Pose Pose { get; private set; }

        /// <summary>When the pose began, on <see cref="FightClock.Time"/>.</summary>
        public double PoseSince { get; private set; }

        /// <summary>Stunned or Broken: it does nothing by itself.</summary>
        public bool IsHelpless { get; private set; }

        /// <summary>Only for the picture (T-023): it is drawn so many ticks late and so far from its place, in units of the canvas.</summary>
        public float Late { get; set; }
        public float AsideX { get; set; }
        public float AsideY { get; set; }

        /// <summary>For a bar. What is left of the health, 0 to 1.</summary>
        public float HealthShare => Unit.MaxHealth <= 0 ? 0 : (float)((double)Unit.Health / Unit.MaxHealth);

        /// <summary>1/1000 of a field unit, as the sim counts.</summary>
        public float XAt(float blend) => _fromX + ((_x - _fromX) * blend);
        public float DepthAt(float blend) => _fromDepth + ((_depth - _fromDepth) * blend);

        /// <summary>
        /// The depth to draw. In the sim two of a team can stand on nearly one spot, before the same enemy, or change rows. So here everyone
        /// of a team keeps to his row of <see cref="Stands"/> and leans only a little of the way that he goes. The closest rows there are 600 apart
        /// and the field is 4,000 deep, so two of them are never closer than 600 - 160, that is 52 pixels, in whatever fight.
        /// </summary>
        public float RowAt(float blend) => _stand is { } stand ? stand.Row + ((DepthAt(blend) - _homeRow) * Lean) : DepthAt(blend);

        /// <summary>
        /// Where to draw it across. A team waits further apart than in the sim, or a large one would hide who stands behind him. On the way to the
        /// enemies that goes away, so whoever fights is where the sim says.
        /// </summary>
        public float ColumnAt(float blend)
        {
            var real = XAt(blend);
            return _stand is { } stand ? real + ((stand.X - _homeX) * Math.Max(0, 1 - (Math.Abs(real - _homeX) / WalksInto))) : real;
        }

        internal void StandAt((float X, float Row) stand) => _stand = stand;

        /// <summary>0: not to be seen.</summary>
        public float OpacityAt(double time)
        {
            if (!_seen) return 0;
            if (IsEnemy && Pose == Pose.Ko) return Part(1 - ((time - PoseSince - LieTicks) / FadeTicks));
            return Unit.Present ? Part((time - _cameAt) / FadeTicks) : 0;
        }

        /// <summary>For the circle of light: 0 when it comes, 1 when it is there. Below 0: not yet.</summary>
        public float ArrivalAt(double time) => _seen ? (float)Math.Min(1, (time - _cameAt) / ArriveTicks) : -1;

        /// <param name="comesAt">When it is to be seen, if it is new.</param>
        internal void Read(EventLog events, double now, double comesAt, bool isMoment, BattleOutcome outcome)
        {
            var isNew = Unit.Present && !_seen;
            if (isNew)
            {
                _seen = true;
                _cameAt = comesAt;
            }
            (_fromX, _fromDepth) = (_x, _depth); // for a new one the place where it waited
            (_x, _depth) = (Unit.Movement.X, Unit.Movement.Y);
            IsHelpless = Unit.Status.IsStunned || Unit.Break.IsBroken;

            var began = false;
            for (var i = 0; i < events.Count; i++)
            {
                var what = events[i];
                if (what.Source == Unit.Index && what.Type == BattleEventType.ActionStarted)
                {
                    var slot = (ActionSlot)what.Kind;
                    _action = Poses.Of(slot, _basics);
                    if (slot == ActionSlot.Basic) _basics++;
                    began = true;
                }
                else if (what.Source == Unit.Index && (what.Type == BattleEventType.ActionFinished || what.Type == BattleEventType.ActionCancelled)) _action = null;
                else if (what.Target == Unit.Index && what.Type == BattleEventType.Hit && what.Amount > 0 && now >= _hitUntil) _hitUntil = now + Poses.Ticks(Pose.Hit);
            }

            var pose = outcome != BattleOutcome.Running ? AtTheEnd(outcome)
                : !Unit.Alive ? Pose.Ko
                : _action ?? (now < _hitUntil ? Pose.Hit : !isMoment && (_x != _fromX || _depth != _fromDepth) ? Pose.Move : Pose.Idle);
            if (pose == Pose && !(began && pose == _action)) return;
            Pose = pose;
            PoseSince = now;
        }

        private Pose AtTheEnd(BattleOutcome outcome)
        {
            _action = null; // after a Continue it begins anew
            if (!Unit.Alive) return Pose.Ko;
            return outcome == BattleOutcome.Victory && !IsEnemy ? Pose.Victory : Pose.Idle;
        }

        /// <summary>Whoever is still on the way is there.</summary>
        internal void ArriveBy(double now) => _cameAt = Math.Min(_cameAt, now - ArriveTicks);

        private static float Part(double share) => (float)Math.Min(1, Math.Max(0, share));
    }
}
