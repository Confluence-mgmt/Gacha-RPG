using System;
using Game.Sim;

namespace Game.BattleView
{
    /// <summary>One unit as the screen shows it. It reads the state of the sim after each tick and keeps where the unit was before.</summary>
    public sealed class Figure
    {
        /// <summary>A new enemy fades in, a fallen one fades out. A fallen unit of the player stays: it can be called back.</summary>
        public const float FadeTicks = 8, LieTicks = 14, ArriveTicks = 14;

        /// <summary>So much of the way to another row is drawn.</summary>
        public const float Lean = 0.04f;

        /// <summary>In the Arena some wait behind their place in the sim. On the way to the enemies they walk so much faster, or the enemy they are to meet would have run past them first.</summary>
        public const float Hurry = 1.5f;

        private const float WalksInto = 4_500;

        // The nearest living enemy, in the sim. A wave comes 9,000 before the front of the party, and whoever bites stands 1,500 to 2,000 away.
        private const float FarEnough = 9_000, FaceToFace = 2_500;

        /// <summary>On his way home he turns aside to his stand no faster than this part of his walk, so he is never drawn walking the wrong way.</summary>
        private const float Turns = 0.75f;

        /// <summary>Who comes closer than this stands before the other, and is drawn so.</summary>
        private const float ArmsLength = 1_000;

        private readonly float _homeX, _homeRow;
        private (float X, float Row)? _stand;
        private float _fromX, _fromDepth, _x, _depth, _fromBeside, _beside;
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
        /// of a team keeps to his row of <see cref="Stands"/> and leans only a little of the way that he goes. The closest rows are 604
        /// apart (Arena), and the two who stand there can lean 200 towards each other at most. So two of them are never closer than 404, that is 48 pixels,
        /// in whatever fight. Without a team on the other side it is 667 - 200, 56 pixels.
        /// </summary>
        public float RowAt(float blend) => _stand is { } stand ? stand.Row + ((DepthAt(blend) - _homeRow) * Lean) : DepthAt(blend);

        /// <summary>
        /// Where to draw it across. A team waits further apart than in the sim, or a large one would hide who stands behind him. On the way to the
        /// enemies that goes away, and also when an enemy comes to him: whoever fights is where the sim says, and nobody is drawn past the one he fights.
        /// </summary>
        public float ColumnAt(float blend) => XAt(blend) + _fromBeside + ((_beside - _fromBeside) * blend);

        internal void StandAt((float X, float Row) stand)
        {
            _stand = stand;
            _fromBeside = _beside = stand.X - _homeX;
        }

        /// <summary>
        /// How far beside its place it is drawn after this tick. Two things that games do: fighters do not pass through each other (the push box of
        /// fighting games), and what is only a shift of the picture is worked off little by little, never at once (the mesh offset of Unreal's
        /// character movement). In one tick the figure is never drawn further than it can walk in it, or than the sim itself moved it (but <see cref="Hurry"/>).
        /// </summary>
        private void StepAside(in Foe foe)
        {
            _fromBeside = _beside;
            if (_stand is not { } stand || !Unit.Alive) return;
            var ahead = IsEnemy ? -1 : 1;
            var share = Math.Min(1 - (Math.Abs(_x - _homeX) / WalksInto), (foe.Nearest - FaceToFace) / (FarEnough - FaceToFace));
            var wanted = (stand.X - _homeX) * Math.Min(1, Math.Max(0, share));
            float walked = _x - _fromX, change = wanted - _beside;
            var most = Math.Max(Unit.Config.Movement.SpeedMilli, Math.Abs(walked));
            if (walked * ahead > 0 && _beside * ahead < 0 && Math.Abs(wanted) < Math.Abs(_beside)) most *= Hurry; // he catches up
            if (Unit.Action.Phase == ActionPhase.Performing) change = 0; // whoever strikes keeps his ground
            // Whoever stands does not slide to his stand: he goes there when he walks. And whoever walks is not drawn going the other way.
            else if (Math.Abs(wanted) > Math.Abs(_beside) || change * walked < 0) change = Between(change, -Turns * Math.Abs(walked), Turns * Math.Abs(walked));

            // Nobody is drawn past the one who comes at him. Where they meet in the sim is known, and when. So whoever waits ahead of that point stops,
            // and goes back only when he could not be there in time any more: also in the middle of a blow, for his next one comes a tick after it.
            float tooFar = ((_beside + change) * ahead) - Math.Max(0, foe.Meets * walked * ahead) - ArmsLength;
            if (tooFar > 0 && change * ahead > -Math.Max(0, walked * ahead)) change = Math.Min(change * ahead, -Math.Max(0, Math.Min(walked * ahead, tooFar))) * ahead;
            if (walked * ahead <= 0 && tooFar > most * (foe.Meets - 1)) change = Math.Min(change * ahead, -tooFar) * ahead;
            if (_beside * ahead < -foe.Passed) change = -_beside; // one ran past him in the sim, and is before his picture still
            _beside += Between(change, -most - walked, most - walked);
        }

        private static float Between(float value, float least, float most) => Math.Min(most, Math.Max(least, value));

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
        internal void Read(EventLog events, in Foe foe, double now, double comesAt, bool isMoment, BattleOutcome outcome)
        {
            var isNew = Unit.Present && !_seen;
            if (isNew)
            {
                _seen = true;
                _cameAt = comesAt;
            }
            StepAside(foe);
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
                : _action ?? (now < _hitUntil ? Pose.Hit : !isMoment && (_x + _beside != _fromX + _fromBeside || _depth != _fromDepth) ? Pose.Move : Pose.Idle);
            if (pose == Pose && !(began && pose == _action)) return;
            Pose = pose;
            PoseSince = now;
        }

        /// <summary>First of all in each tick, for everybody: so all of them ask the same places of each other.</summary>
        internal void Go()
        {
            (_fromX, _fromDepth) = (_x, _depth); // for a new one the place where it waited
            (_x, _depth) = (Unit.Movement.X, Unit.Movement.Y);
        }

        /// <summary>What the enemies mean for the place at which he is drawn.</summary>
        internal readonly struct Foe
        {
            /// <summary>Who is hardly a tenth of a step nearer than before does not come.</summary>
            private const float Comes = 20;

            private Foe(float nearest, float meets, float passed) => (Nearest, Meets, Passed) = (nearest, meets, passed);

            /// <summary>How far away the nearest living one is, across the field. None: endlessly far.</summary>
            public float Nearest { get; }

            /// <summary>In so many ticks the first of those ahead of him is before him, as both walk now. 0: he is there. Endless: nobody comes.</summary>
            public float Meets { get; }

            /// <summary>How far behind him the nearest of those is that ran past him.</summary>
            public float Passed { get; }

            public static readonly Foe None = new Foe(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);

            /// <summary>And this one too.</summary>
            public Foe With(Figure me, Figure other)
            {
                if (other.IsEnemy == me.IsEnemy || !other.Unit.Present || !other.Unit.Alive) return this;
                var ahead = me.IsEnemy ? -1 : 1;
                float away = (other._x - me._x) * ahead, closer = ((me._x - me._fromX) - (other._x - other._fromX)) * ahead;
                var meets = away <= 0 ? float.PositiveInfinity : away <= FaceToFace ? 0 : closer > Comes ? (away - FaceToFace) / closer : float.PositiveInfinity;
                return new Foe(Math.Min(Nearest, Math.Abs(away)), Math.Min(Meets, meets), away < 0 ? Math.Min(Passed, -away) : Passed);
            }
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
