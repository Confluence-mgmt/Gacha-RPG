using System;
using Game.BattleView;
using Game.Sim;

namespace Game.Motion
{
    /// <summary>
    /// How each enemy with drawings stands in this picture. What he does himself comes from the sim: he winds up as long as it lets him, and strikes with its hit. How he
    /// takes a blow comes from the sheet of whoever strikes him, and without a sheet from how heavy the blow is. It changes nothing in the fight.
    /// The numbers are those of the film (tools/motion/play.py, giant_state and draw_giant): R98, change both.
    /// </summary>
    public sealed class EnemyShow
    {
        /// <summary>So many seconds he takes to his place aside, where an edge of the glass is near, for so many units. A longer way takes longer, or he would jump.</summary>
        private const float GoesAside = .14f, AsideInOne = 250;

        /// <summary>How soon he gives way when others push his fist beyond the edge in the middle of a blow: in three pictures nearly all of it.</summary>
        private const float GivesWay = 40;

        /// <summary>He strikes so many ticks before the hit, and holds it so long: "punch" at .50 and the hit at .55, back at .98.</summary>
        private const float StrikesBefore = 1.5f, HoldsStrike = 13, LeastStrike = 5;

        /// <summary>A blow of an ability that is at least this share of it is a heavy one, or one that counts. Heavy is also whatever a sheet has him lean under.</summary>
        private const float Heavy = .4f, Counts = .1f;

        /// <summary>Without a sheet: so long he reels after a heavy one, and so he leans. That of "skill" in the film.</summary>
        private const float Reels = .6f, LeansFor = .35f, LeanRot = -4, LeanX = -.02f, LeanSink = .02f;

        private const float LeanIn = .12f, LeanOut = .45f;

        /// <summary>What was cut off goes in this time, like all that flies: SheetPlay.BurnsOutTicks.</summary>
        private const float Burns = SheetPlay.BurnsOutTicks / SimInfo.TicksPerSecond;

        /// <summary>He leans so far back while he warns, deeper from second to second, and trembles at the end.</summary>
        private const float WarnRot = -4, WarnX = -.05f, WarnDeeper = -3, StrikeRot = 3, StrikeX = .13f;

        /// <summary>Walking: he has no drawing for it, so he treads from one foot to the other.</summary>
        private const float Tread = 1.4f, TreadHigh = 10, TreadsASecond = 2.2f;

        /// <summary>
        /// In the film there is room for him above his ground. The rows of the app begin higher on the glass, so there he stands as much lower as his tallest drawing needs to keep its head on it,
        /// with so much to spare for a stretch, but never by more than this.
        /// </summary>
        private const float Spare = 30, MostLower = 160;

        private readonly Fight _fight;
        private readonly MotionShow _show;
        private readonly Seat?[] _seats;
        private FieldLayout? _layout;
        private bool _isOld = true;

        /// <param name="parts">By Figure.Id. Null: he has no drawings, and stays as he is.</param>
        public EnemyShow(Fight fight, MotionShow show, Func<string, EnemyParts?> parts)
        {
            _fight = fight;
            _show = show;
            _seats = new Seat?[fight.Figures.Count];
            for (var i = 0; i < _seats.Length; i++)
                if (fight.Figures[i].IsEnemy && parts(fight.Figures[i].Id) is { } his) _seats[i] = new Seat(fight.Figures[i], his, _seats.Length, fight.Clock.Time);
            fight.Ticked += Tick;
            fight.Passed += Pass;
        }

        /// <summary>He wants less shaking: a blow does not throw him, he only leans and shows it. And he does not tremble.</summary>
        public bool ReducedShake { get; set; }

        /// <summary>For the size of the glass. Cheap when nothing changed.</summary>
        public void Fit(FieldLayout layout) => _layout = layout;

        /// <summary>Null: this one has no drawings. Ask after Fight.Pass and <see cref="Fit"/>.</summary>
        /// <param name="figure">The place in Fight.Figures.</param>
        public EnemyShot? Of(int figure)
        {
            if (_seats[figure] == null) return null;
            if (_isOld) Work();
            return _seats[figure]!.Shot;
        }

        public void Stop()
        {
            _fight.Ticked -= Tick;
            _fight.Passed -= Pass;
            foreach (var seat in _seats)
                if (seat != null) seat.Figure.Drawn = 0;
        }

        private void Pass() => _isOld = true;

        /// <summary>Which blows fell. A tick that nobody saw throws nobody.</summary>
        private void Tick()
        {
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var what = events[i];
                if (what.Type != BattleEventType.Hit || what.Target < 0 || what.Source < 0) continue;
                // On the clock of the display: the blow that beats the party is the last tick there is, and it is seen like every other.
                if (_seats[what.Source] is { } his && what.ActionSerial == his.Figure.Unit.Action.Serial) his.StrikesUntil = _fight.Clock.Time + HoldsStrike - StrikesBefore;
                if ((what.Flags & (HitFlags.Missed | HitFlags.Immune)) != 0) continue;
                if (_seats[what.Target] is not { } seat) continue;
                var source = _fight.Figures[what.Source].Unit;
                var play = _show.Of(what.Source) ?? _show.Leaving(what.Source);
                if (play != null && (play.Serial != what.ActionSerial || play.Sheet.Ability == null)) play = null;
                var (share, isBasic) = WeightOf(source, what.ActionSerial, what.HitIndex);
                var isHeavy = !isBasic && (share >= Heavy || (play != null && HasLean(play.Sheet, what.HitIndex)));
                if (play != null) seat.Remember(what.Source, play, what.HitIndex);
                else if (isHeavy) (seat.ReelsAge, seat.IsReeling) = (0, true);
                seat.Throw(isHeavy ? .08f : isBasic ? .03f : share >= Counts ? .05f : what.HitIndex % 2 == 0 ? .02f : -.02f);
            }
        }

        /// <summary>How much of its ability this blow is, and whether it is a plain attack. What no longer runs, like a burn, is a small thing.</summary>
        private static (float Share, bool IsBasic) WeightOf(UnitState source, int serial, int hit)
        {
            if (source.Action.Serial != serial || source.Config.ActionIn(source.Action.Slot) is not { } action || hit < 0 || hit >= action.Hits.Length) return (0, false);
            double all = 0;
            foreach (var one in action.Hits) all += one.RateBp;
            return (all > 0 ? (float)(action.Hits[hit].RateBp / all) : 0, action.Slot == ActionSlot.Basic);
        }

        /// <summary>The film has him lean under this one: it is a great one, however the config shares the damage.</summary>
        private static bool HasLean(MotionSheet sheet, int hit)
        {
            foreach (var line in sheet.Lean)
                if (line.Hit == hit) return true;
            return false;
        }

        private void Work()
        {
            _isOld = false;
            foreach (var seat in _seats)
                if (seat != null) Move(seat);
            foreach (var seat in _seats)
            {
                if (seat == null) continue;
                seat.Shot = Draw(seat, seat.Passed);
                seat.Figure.Drawn = seat.Onto; // numbers and light go along when he winds up elsewhere, but not with each jolt: README
            }
        }

        private void Move(Seat seat)
        {
            var figure = seat.Figure;
            // His own time: a hit-stop holds him, and he catches up.
            var time = _fight.Clock.Time - figure.Late;
            var passed = (float)(Math.Max(0, time - seat.Time) / SimInfo.TicksPerSecond);
            seat.Time = Math.Max(seat.Time, time);
            seat.Pass(passed);
            // What he does himself waits for no hit-stop.
            var acted = (float)Math.Max(0, _fight.Clock.Time - seat.ActTime) / SimInfo.TicksPerSecond;
            (seat.ActTime, seat.Passed) = (_fight.Clock.Time, acted);

            var hurt = EnemyDrawing.Stand;
            float rot = 0, x = 0, sink = 0;
            for (var i = 0; i < seat.Taken.Length; i++)
            {
                ref var taken = ref seat.Taken[i];
                if (taken.Sheet == null) continue;
                Follow(ref taken, i / 2, figure.Late, passed);
                if (taken.Sheet == null) continue;
                foreach (var line in taken.Sheet.Enemy)
                    if (taken.Has(line, out var age) && age < line.Lasts) hurt = Stronger(hurt, DrawingOf(line.Pose));
                foreach (var line in taken.Sheet.Lean)
                {
                    if (!taken.Has(line, out var age)) continue;
                    var much = Lean(age, line.Lasts) * Math.Max(0, 1 - (taken.CutFor / Burns));
                    (rot, x, sink) = (Widest(rot, line.Rot * much), Widest(x, line.X * much), Math.Max(sink, line.Sink * much));
                }
            }
            if (seat.IsReeling)
            {
                if (seat.ReelsAge < Reels) hurt = Stronger(hurt, EnemyDrawing.Hurt);
                var much = Lean(seat.ReelsAge, LeansFor);
                (rot, x, sink) = (Widest(rot, LeanRot * much), Widest(x, LeanX * much), Math.Max(sink, LeanSink * much));
                seat.IsReeling = seat.ReelsAge < LeansFor + LeanOut || seat.ReelsAge < Reels;
            }

            seat.Turn(Does(seat, hurt, acted), acted - passed);
            (seat.Rot, seat.X, seat.Sink) = (rot, x, sink);
        }

        /// <summary>What he shows: beaten, broken, the warning, helpless, his own blow, and then what others do to him. In the sim a blow does not stop his own either.</summary>
        private EnemyDrawing Does(Seat seat, EnemyDrawing hurt, float passed)
        {
            var figure = seat.Figure;
            var unit = figure.Unit;
            var action = unit.Action;
            var config = action.Phase == ActionPhase.Performing ? unit.Config.ActionIn(action.Slot) : null;
            var isGreat = config != null && action.Slot == ActionSlot.BossAttack;
            var orbs = _fight.Rules.Break.OrbsToCast;
            var isDown = !unit.Alive || unit.Break.IsBroken;
            var warns = !isDown && !_fight.IsOver && unit.Present && orbs > 0 && unit.Break.Orbs >= orbs;
            // Not held by a hit-stop: his fist is down when the damage comes. A blow that has begun is held, whatever ends meanwhile.
            var mayStrike = !isDown && !figure.IsHelpless;
            var strike = !mayStrike || config == null || _fight.IsOver ? EnemyDrawing.Stand : StrikeOf(config, _fight.State.Tick + _fight.Clock.Blend - action.StartTick);
            var left = seat.StrikesUntil - _fight.Clock.Time;
            // He may begin something new right after his hit. The blow is seen for a moment all the same.
            if (mayStrike && left > (strike == EnemyDrawing.Stand ? 0 : HoldsStrike - StrikesBefore - LeastStrike)) strike = EnemyDrawing.Punch;

            seat.Warns = warns || (isGreat && strike == EnemyDrawing.Windup);
            seat.WarnAge = seat.Warns ? seat.WarnAge + passed : Math.Max(0, Math.Min(2, seat.WarnAge) - (passed * 14));
            // Stunned in the middle of it his fist is still to be seen for a moment: as long as it is he does not draw back.
            var isForth = strike == EnemyDrawing.Punch || (strike == EnemyDrawing.Stand && seat.Shown == EnemyDrawing.Punch);
            (seat.Winds, seat.Strikes) = (seat.Warns || strike == EnemyDrawing.Windup, isForth);
            // He leans into it by degrees, whatever drawing it is.
            seat.Back = Towards(seat.Back, strike == EnemyDrawing.Windup || seat.Warns ? 1 : 0, passed / .14f);
            seat.Forth = Towards(seat.Forth, isForth ? 1 : 0, passed / (isForth ? .06f : .3f));
            seat.Slump = Towards(seat.Slump, unit.Alive ? 0 : 1, passed / .7f);
            seat.Walks = Towards(seat.Walks, figure.Pose == Pose.Move ? 1 : 0, passed / .15f);

            if (isDown) return EnemyDrawing.Knee;
            if (warns) return EnemyDrawing.Windup;
            if (figure.IsHelpless) return EnemyDrawing.Knee;
            return strike != EnemyDrawing.Stand ? strike : hurt;
        }

        /// <summary>He winds up until just before a hit, holds the blow, and winds up again when there is time before the next one.</summary>
        private static EnemyDrawing StrikeOf(ActionConfig action, float ticks)
        {
            var last = float.NegativeInfinity;
            foreach (var hit in action.Hits)
            {
                var at = hit.AtTick - StrikesBefore;
                if (ticks < at) return ticks < last + HoldsStrike ? EnemyDrawing.Punch : EnemyDrawing.Windup;
                last = at;
            }
            return ticks < last + HoldsStrike ? EnemyDrawing.Punch : EnemyDrawing.Stand;
        }

        /// <summary>
        /// Once struck he takes it, whatever the hero does next: whoever fights at arm's length walks home before the sheet has him on his knee. Only an ability that was cut off
        /// before its last hit lets him go: what had begun is over in .2 s, and nothing new comes.
        /// </summary>
        private void Follow(ref Taken taken, int source, float late, float passed)
        {
            var play = _show.Of(source);
            if (!taken.IsLeft && play != null && play.Serial == taken.Serial && play.Sheet == taken.Sheet)
            {
                taken.Seconds = Math.Max(taken.Seconds, play.SecondsAt(late));
                taken.IsDone |= !play.IsPending(_fight.State.Tick);
            }
            else
            {
                taken.IsLeft = true;
                if (!taken.IsDone) taken.CutFor += passed;
                taken.Seconds += passed;
            }
            if (taken.CutFor >= Burns || taken.Seconds >= taken.Until) taken = default;
        }

        private EnemyShot Draw(Seat seat, float passed)
        {
            var seconds = seat.Time / SimInfo.TicksPerSecond;
            var push = ReducedShake ? 0 : seat.Push * (float)Math.Exp(-seat.PushAge * (seat.Push > .06f ? 5 : 9));
            var deep = Math.Min(1, seat.WarnAge / 2);
            var walk = seconds * TreadsASecond * Math.PI;
            // What he does himself, and then the jolt of a blow, which the way aside does not follow.
            var x = (seat.X + (WarnX * Smooth(seat.Back) * (1 - seat.Forth)) + (StrikeX * Smooth(seat.Forth))) * BodyShow.Width;
            var rot = seat.Rot + (WarnRot * Smooth(seat.Back) * (1 - seat.Forth)) + (WarnDeeper * deep) + (StrikeRot * Smooth(seat.Forth));
            // Where he winds up he strikes from: only afterwards he goes back to his place, or his blow would lead him away from whom he strikes.
            // He may wind up again before he is back: he goes on from where he is. It is reckoned from the raised fist alone, for in a warning he strikes other blows too.
            if (seat.Winds)
            {
                var there = OntoTheGlass(seat, (seat.X + WarnX) * BodyShow.Width, seat.Rot + WarnRot + (WarnDeeper * deep));
                if (!seat.WasWinding) (seat.OntoFrom, seat.OntoAge, seat.OntoFor) = (seat.Onto, 0, GoesAside * Math.Max(1, Math.Abs(there - seat.Onto) / AsideInOne));
                seat.OntoAge += passed;
                seat.Onto = seat.OntoFrom + ((there - seat.OntoFrom) * Smooth(seat.OntoAge / seat.OntoFor));
            }
            else if (!seat.Strikes) seat.Onto *= (float)Math.Exp(-passed * 9);
            else if (_layout != null) seat.Onto += Math.Min(0, RoomForTheBlow(seat) - seat.Onto) * (1 - (float)Math.Exp(-passed * GivesWay)); // pushed in the middle of his blow (T-237)
            seat.WasWinding = seat.Winds;
            x += seat.Onto - (push * (1 + (.35f * (float)Math.Sin(seat.PushAge * 48))) * BodyShow.Width);
            rot += (Tread * seat.Walks * (float)Math.Sin(walk)) + (5 * Smooth(seat.Slump)) - (push * 1.6f * 57.29578f);
            if (seat.Shown == EnemyDrawing.Hurt) x += .035f * BodyShow.Width;
            if (seat.Warns && !ReducedShake) x += 2 * deep * deep * (float)Math.Sin(seconds * 53);
            // He breathes, a new drawing comes a little stretched, and what sinks gets broader.
            var tall = (.006f * (float)Math.Sin(seconds * 2.1)) + (.03f * (float)Math.Exp(-seat.ShownFor * 16)) - seat.Sink - (.09f * Smooth(seat.Slump));
            return new EnemyShot(seat.Shown, x, TreadHigh * seat.Walks * (float)Math.Abs(Math.Sin(walk)), rot, 1 - tall, 1 + tall, LowerBy(seat));
        }

        /// <summary>
        /// The fist he raises is the warning. Heroes press him to the edge of the glass, and there it would be cut off: he winds up so far to the right that it is seen. And when the blow that
        /// follows would lead his fist beyond the other edge, he winds up further to the left.
        /// </summary>
        /// <param name="x">Of the raised fist, without any way aside.</param>
        private float OntoTheGlass(Seat seat, float x, float rot)
        {
            if (_layout == null) return 0;
            var here = _fight.Place(_layout, seat.Figure).X;
            var up = seat.Parts.Of(EnemyDrawing.Windup);
            var left = here + x - (up.WholeWidth * seat.Parts.Pixel / 2) - (up.WholeHeight * seat.Parts.Pixel * (float)Math.Sin(Math.Max(0, -rot) / 57.29578f));
            return Math.Max(-left, Math.Min(0, RoomForTheBlow(seat))); // the raised fist counts more
        }

        /// <summary>What is left between his fist, when it is down, and the right edge. Less than 0: it would be beyond.</summary>
        private float RoomForTheBlow(Seat seat) =>
            _layout!.Width - (_fight.Place(_layout, seat.Figure).X + ((seat.X + StrikeX) * BodyShow.Width) + (seat.Parts.Of(EnemyDrawing.Punch).WholeWidth * seat.Parts.Pixel / 2));

        private float LowerBy(Seat seat) => _layout == null ? 0 : Math.Min(MostLower, Math.Max(0, seat.Parts.Tallest + Spare - _fight.Place(_layout, seat.Figure).FeetY));

        private static EnemyDrawing DrawingOf(string pose) => pose switch
        {
            "hurt" => EnemyDrawing.Hurt,
            "knee" => EnemyDrawing.Knee,
            "struck" => EnemyDrawing.Struck,
            "sink" => EnemyDrawing.Sink,
            _ => EnemyDrawing.Stand,
        };

        /// <summary>Struck by two at once the stronger one wins.</summary>
        private static EnemyDrawing Stronger(EnemyDrawing one, EnemyDrawing other) => Rank(other) > Rank(one) ? other : one;

        private static int Rank(EnemyDrawing drawing) => drawing switch { EnemyDrawing.Knee => 4, EnemyDrawing.Sink => 3, EnemyDrawing.Hurt => 2, EnemyDrawing.Struck => 1, _ => 0 };

        private static float Widest(float one, float other) => Math.Abs(other) > Math.Abs(one) ? other : one;
        private static float Lean(double age, double lasts) => Smooth((float)(age / LeanIn)) * (1 - Smooth((float)((age - lasts) / LeanOut)));
        private static float Towards(float value, float wanted, float step) => value < wanted ? Math.Min(wanted, value + step) : Math.Max(wanted, value - step);

        private static float Smooth(float share)
        {
            share = Math.Min(1, Math.Max(0, share));
            return share * share * (3 - (2 * share));
        }

        /// <summary>One action of somebody that struck him, and what of its sheet he still shows.</summary>
        private struct Taken
        {
            public MotionSheet? Sheet;
            public int Serial, Hits;
            public double Seconds, Until;
            public float CutFor;

            /// <summary>The last hit has fallen: what comes now cannot be stopped.</summary>
            public bool IsDone;

            /// <summary>The hero does something else.</summary>
            public bool IsLeft;

            public bool Has(SheetLine line, out double age)
            {
                age = Math.Max(0, Seconds - line.At);
                return Seconds >= line.At && line.Hit >= 0 && (Hits & (1 << line.Hit)) != 0;
            }
        }

        private sealed class Seat
        {
            public Seat(Figure figure, EnemyParts parts, int figures, double time) => (Figure, Parts, Taken, Time, ActTime) = (figure, parts, new Taken[2 * figures], time, time);

            public Figure Figure { get; }
            public EnemyParts Parts { get; }

            /// <summary>Two for each figure: what it does, and what it did before.</summary>
            public Taken[] Taken { get; }
            public EnemyShot Shot;
            public double Time, ActTime;
            public EnemyDrawing Shown { get; private set; }
            public float ShownFor = 9, ReelsAge, Push, PushAge, Rot, X, Sink, Back, Forth, Slump, Walks, WarnAge;
            public bool IsReeling, Warns, Winds, WasWinding, Strikes;

            /// <summary>So far beside his place he winds up and strikes, for the edges of the glass.</summary>
            public float Onto, OntoFrom, OntoAge, OntoFor = GoesAside, Passed;

            /// <summary>On FightClock.Time.</summary>
            public double StrikesUntil;

            private bool _isThrown;

            public void Pass(float passed)
            {
                ShownFor += passed;
                ReelsAge += passed;
                // A blow is seen whole in its first picture, however long that took.
                (PushAge, _isThrown) = (_isThrown ? 0 : PushAge + passed, false);
            }

            /// <param name="held">So long a hit-stop held him in this picture.</param>
            public void Turn(EnemyDrawing wanted, float held)
            {
                if (wanted == EnemyDrawing.Windup || wanted == EnemyDrawing.Punch) ShownFor += Math.Max(0, held);
                // The fist does not wait: a hit-stop would hold it up beyond the damage.
                if (Shown == wanted || (ShownFor < EnemyDrawings.Least(Shown) && wanted != EnemyDrawing.Punch)) return;
                (Shown, ShownFor) = (EnemyDrawings.Next(Shown, wanted), 0);
            }

            public void Throw(float push)
            {
                // Of two at once the harder one counts: what is left of a heavy blow is not ended by a light one.
                if (Math.Abs(push) >= Math.Abs(Push) * Math.Exp(-PushAge * (Push > .06f ? 5 : 9))) (Push, PushAge, _isThrown) = (push, 0, true);
            }

            public void Remember(int source, SheetPlay play, int hit)
            {
                ref var now = ref Taken[2 * source];
                if (now.Sheet != play.Sheet || now.Serial != play.Serial)
                {
                    if (now.Sheet != null)
                    {
                        Taken[(2 * source) + 1] = now;
                        Taken[(2 * source) + 1].IsLeft = true;
                    }
                    now = new Taken { Sheet = play.Sheet, Serial = play.Serial };
                    foreach (var line in play.Sheet.Enemy) now.Until = Math.Max(now.Until, line.At + line.Lasts);
                    foreach (var line in play.Sheet.Lean) now.Until = Math.Max(now.Until, line.At + line.Lasts + LeanOut);
                }
                if (hit < 0 || hit >= play.Sheet.Hits.Length) return;
                now.Hits |= 1 << hit;
                now.Seconds = Math.Max(now.Seconds, play.Sheet.Hits[hit]);
                now.IsDone |= hit == play.Sheet.Hits.Length - 1;
            }
        }
    }
}
