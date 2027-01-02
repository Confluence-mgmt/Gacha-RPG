using System;
using System.Collections.Generic;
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

        /// <summary>Nobody waits further ahead of the point where he meets one than this.</summary>
        private const float ArmsLength = 1_400;

        // Two who are close: one of them may be drawn nearer by so much of the way between them, and by so much if the other one is drawn nearer too.
        // Together it is always less than the whole, so nobody is drawn past the other, however close the sim lets them come.
        private const float Alone = 0.95f, Both = 0.47f;

        /// <summary>Whoever is to run past somebody is as near as this when that one begins to go.</summary>
        private const float RunsPast = 1_500;

        private readonly float _homeX, _homeRow;
        private (float X, float Row)? _stand;
        private float _fromX, _fromDepth, _x, _depth, _fromBeside, _beside;
        private Blow? _blow, _lastBlow;
        private bool _lives, _lived;
        private Pose? _action;
        private int _basics;
        private double _hitUntil, _cameAt;
        private bool _seen;

        internal Figure(UnitState unit, string id)
        {
            Unit = unit;
            Id = id;
            Body = Body.Of(id, IsGiant);
            Kind = IsEnemy && !IsGiant ? EnemyFigures.BodyOf(id) : null;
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
        public Body Body { get; private set; }

        /// <summary>Which of the drawn enemies he is. Null: none of them.</summary>
        public EnemyBody? Kind { get; private set; }

        /// <summary>The config knows the captain only as a knight: what hangs over him hangs over his comb. FightOrder says it, before anybody draws.</summary>
        public void WearComb() => (Kind, Body) = (EnemyBody.Captain, Body.Of(EnemyBody.Captain));

        public Pose Pose { get; private set; }

        /// <summary>When the pose began, on <see cref="FightClock.Time"/>.</summary>
        public double PoseSince { get; private set; }

        /// <summary>Stunned or Broken: it does nothing by itself.</summary>
        public bool IsHelpless { get; private set; }

        /// <summary>Only for the picture (T-023): it is drawn so many ticks late and so far from its place, in units of the canvas.</summary>
        public float Late { get; set; }
        public float AsideX { get; set; }
        public float AsideY { get; set; }

        /// <summary>
        /// And so far to the right of there and below it he stands while he works on an Arts, or so that a boss does not hide him, in units of the canvas (Impact.Casting, T-258). Fight.Place has it in it.
        /// </summary>
        public float StageX { get; set; }
        public float StageY { get; set; }

        /// <summary>Above 0: this is his order in the picture, whatever his row (FigurePlace.Order).</summary>
        public int Front { get; set; }

        /// <summary>So much of the light of his after-images is left. Less while the painted blow of another one needs the turns of the light (Motion.BodyShow).</summary>
        public float GhostShare { get; set; } = 1;

        /// <summary>So much of the ways of his ability to the enemy he goes, 0 to 1: only one goes there at a time, and the others strike from their places (Impact.Casting, T-264).</summary>
        public float Goes { get; set; } = 1;

        /// <summary>And so much of his leaps and his steps, when he strikes or casts from there.</summary>
        public float Hops { get; set; } = 1;

        /// <summary>He lands so much sooner, in units of the canvas: beside whom he strikes, and not before his face.</summary>
        public float KeepsOff { get; set; }

        /// <summary>In the sim he walks, and in the picture he stands where he is.</summary>
        public bool StandsStill { get; set; }

        /// <summary>He gathers his strength for this, as far as so many ticks of it, and holds it until the sim begins. Null: he does what the sim says.</summary>
        public (Pose Pose, float Ticks)? Poised { get; set; }

        /// <summary>What he shows, and since how many ticks.</summary>
        /// <param name="time">On <see cref="FightClock.Time"/>, less what he is late.</param>
        public (Pose Pose, float Ticks) ShownAt(double time)
        {
            var ticks = (float)Math.Max(0, time - PoseSince);
            if (Poised == null && StandsStill && (Pose == Pose.Move || Pose == Pose.Idle)) return (Pose.Idle, (float)time);
            return Poised is not { } held ? (Pose, ticks) : Pose == held.Pose ? (Pose, Math.Max(ticks, held.Ticks)) : held;
        }

        /// <summary>Whoever draws the hits shows him as a dark shape now. So a stand-in does not flash white, as it does else when it is struck.</summary>
        public bool IsDark { get; set; }

        /// <summary>For a bar. What is left of the health, 0 to 1.</summary>
        public float HealthShare => Unit.MaxHealth <= 0 ? 0 : (float)((double)Unit.Health / Unit.MaxHealth);

        /// <summary>1/1000 of a field unit, as the sim counts.</summary>
        public float XAt(float blend) => _fromX + ((_x - _fromX) * blend);

        /// <summary>
        /// Units of the canvas to the right of where the sim has him: whoever has a sheet waits so far from the enemy that he can run up (Motion.BodyShow). Fight.Place has it in it.
        /// </summary>
        public float RunUp { get; set; }

        /// <summary>
        /// And so far to the right of Fight.Place he is drawn now, while his sheet leads him to the enemy and back (Motion.BodyShow). Whoever hangs something on him asks Fight.PlaceSeen, which has
        /// both in it. It is that of the last picture until the figures are drawn.
        /// </summary>
        public float Drawn { get; set; }

        /// <summary>And so far below it: who strikes stands on the line of whom he strikes, and not in his own row.</summary>
        public float DrawnLower { get; set; }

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
            if (_stand is not { } stand || !Unit.Alive) return;
            var ahead = IsEnemy ? -1 : 1;
            var share = Math.Min(1 - (Math.Abs(_x - _homeX) / WalksInto), (foe.Nearest - FaceToFace) / (FarEnough - FaceToFace));
            var wanted = (stand.X - _homeX) * Math.Min(1, Math.Max(0, share));
            float walked = _x - _fromX, change = wanted - _beside;
            var most = Math.Max(Unit.Config.Movement.SpeedMilli, Math.Abs(walked));
            var strikes = Unit.Action.Phase == ActionPhase.Performing;
            if (walked * ahead > 0 && _beside * ahead < 0 && Math.Abs(wanted) < Math.Abs(_beside)) most *= Hurry; // he catches up
            if (strikes) change = 0; // whoever strikes keeps his ground
            // Whoever stands does not slide to his stand: he goes there when he walks. And whoever walks is not drawn going the other way.
            else if (Math.Abs(wanted) > Math.Abs(_beside) || change * walked < 0) change = Between(change, -Turns * Math.Abs(walked), Turns * Math.Abs(walked));

            // Nobody is drawn past the one who comes at him. Where they meet in the sim is known, and when. So whoever waits ahead of that point stops,
            // and goes back only when he could not be there in time any more: also in the middle of a blow, for his next one comes a tick after it.
            var tooFar = ((_beside + change) * ahead) - Math.Max(0, foe.Meets * walked * ahead) - Math.Min(ArmsLength, foe.Room);
            if (tooFar > 0 && change * ahead > -Math.Max(0, walked * ahead)) change = Math.Min(change * ahead, -Math.Max(0, Math.Min(walked * ahead, tooFar))) * ahead;
            if (walked * ahead <= 0 && tooFar > most * (foe.Meets - 1)) change = Math.Min(change * ahead, -tooFar) * ahead;

            // One ran past him in the sim and is before his picture still, or is about to.
            if (_beside * ahead < -foe.Passed) change = (-foe.Passed * ahead) - _beside;
            else if (strikes && foe.RunsPastHim && _beside * ahead < 0) change = -_beside;

            if (!strikes && (walked + change) * walked < 0) change = -walked; // he may stop, but does not walk backwards
            _beside += Between(change, -most - walked, most - walked);
        }

        private static float Between(float value, float least, float most) => Math.Min(most, Math.Max(least, value));

        /// <summary>So much of him is away while a large picture stands before the field, 0 to 1 (Impact, a cut-in): else legs show under it. Who he is and where he stands does not change.</summary>
        public float Veil
        {
            get => _veil;
            set
            {
                if (value.Equals(_veil)) return;
                _veil = value;
                Veiled?.Invoke(this);
            }
        }

        /// <summary>The stage has drawn him before the cut-in of the same picture is laid: with this it draws him again, or the field was empty for one picture after each cut-in (T-264).</summary>
        public event Action<Figure>? Veiled;

        private float _veil;

        /// <summary>So far ahead of his place nobody else of the party stands (Impact.Casting), on the canvas. His score sheet may begin and end its ways so much nearer to the enemy.</summary>
        public float RoomAhead { get; set; } = float.PositiveInfinity;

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
            (_fromX, _fromDepth, _fromBeside) = (_x, _depth, _beside); // for a new one the place where it waited
            (_x, _depth) = (Unit.Movement.X, Unit.Movement.Y);
            (_lastBlow, _blow) = (_blow, Blow.Of(Unit));
            (_lived, _lives) = (_lives, Unit.Alive);
        }

        /// <summary>What it does to others: whom it aims at, and whom else it covers there (IMovement.CollectTargets).</summary>
        private readonly struct Blow
        {
            private readonly int _target, _width;
            private readonly AreaShape _shape;

            private Blow(int target, AreaSpec area) => (_target, _shape, _width) = (target, area.Shape, area.WidthMilli);

            /// <summary>Only while a hit of it is still to come.</summary>
            public static Blow? Of(UnitState unit)
            {
                var action = unit.Action;
                if (!unit.Alive || action.Phase == ActionPhase.None || action.Target < 0) return null;
                return unit.Config.ActionIn(action.Slot) is { } config && action.NextHit < config.Hits.Length ? new Blow(action.Target, config.Area) : (Blow?)null;
            }

            public bool Strikes(Figure whom, IReadOnlyList<Figure> all) => whom.Unit.Index == _target || _shape switch
            {
                AreaShape.Single => false,
                AreaShape.Box => 2 * Math.Abs(whom._x - all[_target]._x) <= _width,
                _ => true,
            };
        }

        /// <summary>A hit of his falls on the other one in this tick or is still to come. The last one is over in the state when it falls.</summary>
        private bool Strikes(Figure whom, IReadOnlyList<Figure> all) => (_blow?.Strikes(whom, all) ?? false) || (_lastBlow?.Strikes(whom, all) ?? false);

        /// <summary>He goes to somebody who stands behind this one.</summary>
        private bool RunsTo(Figure past, int ahead, IReadOnlyList<Figure> all) => Unit.Action is { Phase: ActionPhase.Approaching, Target: >= 0 } action &&
            action.Target != past.Unit.Index && (all[action.Target]._x - past._x) * ahead < 0;

        /// <summary>What the enemies mean for the place at which he is drawn.</summary>
        internal readonly struct Foe
        {
            /// <summary>Who is hardly a tenth of a step nearer than before does not come.</summary>
            private const float Comes = 20;

            private Foe(float nearest, float meets, float room, float passed, bool runsPastHim) =>
                (Nearest, Meets, Room, Passed, RunsPastHim) = (nearest, meets, room, passed, runsPastHim);

            /// <summary>How far away the nearest living one is, across the field. None: endlessly far.</summary>
            public float Nearest { get; }

            /// <summary>In so many ticks the first of those ahead of him is before him, as both walk now. 0: he is there. Endless: nobody comes.</summary>
            public float Meets { get; }

            /// <summary>So far ahead of his place he may be drawn and is still before all who are ahead of him.</summary>
            public float Room { get; }

            /// <summary>The same behind his place, for those who ran past him.</summary>
            public float Passed { get; }

            /// <summary>One comes who is to go on past him.</summary>
            public bool RunsPastHim { get; }

            public static readonly Foe None = new Foe(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity, false);

            /// <summary>And this one too. Whoever strikes keeps his ground, so for him only those count whom he strikes or who strike him.</summary>
            public Foe With(Figure me, Figure other, IReadOnlyList<Figure> all)
            {
                if (other.IsEnemy == me.IsEnemy || !other.Unit.Present) return this;
                var strikes = me.Unit.Action.Phase == ActionPhase.Performing;
                var isHit = strikes && (me.Strikes(other, all) || other.Strikes(me, all));
                // Whoever falls from this very hit still has to stand on the right side of it.
                if (!other._lives && !(isHit && other._lived)) return this;
                var ahead = me.IsEnemy ? -1 : 1;
                float away = (other._x - me._x) * ahead, closer = ((me._x - me._fromX) - (other._x - other._fromX)) * ahead, far = Math.Abs(away);
                var nearest = other._lives ? Math.Min(Nearest, far) : Nearest;
                if (strikes && !isHit) return new Foe(nearest, Meets, Room, Passed, RunsPastHim);

                var meets = away <= 0 ? float.PositiveInfinity : away <= FaceToFace ? 0 : closer > Comes ? (away - FaceToFace) / closer : float.PositiveInfinity;
                var comesNearer = Math.Max(0, away >= 0 ? -other._fromBeside * ahead : other._fromBeside * ahead);
                var room = Math.Max(Both * far, (Alone * far) - comesNearer);
                return new Foe(nearest, Math.Min(Meets, meets), away >= 0 ? Math.Min(Room, room) : Room, away < 0 ? Math.Min(Passed, room) : Passed,
                    RunsPastHim || (away >= 0 && away <= RunsPast && closer > Comes && other.RunsTo(me, ahead, all)));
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
