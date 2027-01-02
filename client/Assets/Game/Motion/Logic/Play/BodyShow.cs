using System;
using Game.BattleView;
using Game.Sim;

namespace Game.Motion
{
    /// <summary>
    /// Where and how each figure with drawings is in this picture: on the path of its sheet, or as the sim has it when it plays none. It changes nothing
    /// in the fight. The rules are those of the film (tools/motion/play.py, body and draw_body): the founder approved it (R98), so change both.
    /// </summary>
    public sealed class BodyShow
    {
        /// <summary>"All lengths are widths of the field" (docs/MOTION.md): of the canvas as the art knows it. On a tablet a figure is not larger either, and leaps no higher.</summary>
        public const float Width = 1080;

        /// <summary>From his place to the enemy's edge in the film. It counts where no enemy is meant: when he is struck, falls or has won.</summary>
        public const float Reach = .28f * Width;

        /// <summary>Of that before somebody who is no larger than a hero: whoever is smaller needs less of a run-up. Before a boss it is the film's.</summary>
        public const float LeastReach = .7f;

        /// <summary>
        /// Where he stands in the film: so much room he leaves to the edge of the glass, for his sword. Only when an enemy has come so close that no run-up is left he goes further back.
        /// </summary>
        public const float FromEdge = .2f * Width, AtTheEdge = 120;

        /// <summary>Whatever the glass, the row and the others allow, he runs up at least so much of <see cref="ReachTo"/>: when the enemy presses him to the edge he strikes deeper into him.</summary>
        public const float LeastOfRunUp = .6f;

        /// <summary>An enemy who ran past him by so much is one behind him.</summary>
        private const float Past = 40;

        /// <summary>He does not wait where another hero hides him: so far beside him, when their rows are so close.</summary>
        private const float Beside = 70, CloseRows = 100;

        /// <summary>He hops back to where he waits, as he does at the end of a blow, and goes forward on his feet. Units a second.</summary>
        private const float Hop = .18f;
        private const float Runs = 700, HopHigh = .06f * Width, Still = 20;

        /// <summary>Whoever has turned round does not turn back sooner, in seconds.</summary>
        private const double Turns = .25;

        /// <summary>The enemy's edge is at this share of half his width, when we have no drawings of him (else EnemyFigures.EdgesOf).</summary>
        public const float Edge = .68f;

        /// <summary>So far beyond the edge, in parts of the enemy's width, a step into him is as long as into a usual body. Further ones lead through him, however long he is.</summary>
        private const float StepIn = .2f;

        /// <summary>So many seconds from what he did to what he does now, where the sheet knows no way: it begins at the enemy, it was cut off, or its enemy fell.</summary>
        public const float Bridge = .12f;

        /// <summary>Over a longer bridge he leaves after-images.</summary>
        private const float Far = 90;

        /// <summary>From here on "up" leads out of the glass, however high the phone is: a leap of the film ends above its upper edge.</summary>
        private const float Leaves = .8f;

        /// <summary>Here his soles pass the upper edge in the film: the ground lies 983 of 1080 below it.</summary>
        private const float TopOfFilm = 983f / 1080;

        /// <summary>He hangs in the air when he rests there for longer than so many seconds. Then there is so much room above a standing head: his own is higher in a leap, and his weapon may go out.</summary>
        private const double Hangs = .1;
        private const float Above = 64;

        /// <summary>A line that begins so shortly before the tail belongs to the way home.</summary>
        private const double Early = .03;

        private const double FirstPhase = .537877, SecondPhase = 1.487170; // of the noise in the film, numpy default_rng(3)

        /// <summary>Before a giant he fights on the ground at its feet, as in the film (T-179): so far before them, and so many seconds from his own row to there, or back.</summary>
        public const float BeforeItsFeet = 6, Steps = .18f;

        /// <summary>To the line of a drawn enemy he steps in so many seconds, and from there to that of another one with so many units a second.</summary>
        private const float FastStep = .05f, FastSteps = 2_400;

        /// <summary>So much further from the edge of a drawn enemy than from that of a stand-in: her own shoulder, or she would hide his jaws and his shield (T-241).</summary>
        private const float Shoulder = 20 * FieldLayout.ArtPixel;

        private readonly Fight _fight;
        private readonly MotionShow _show;
        private readonly Seat?[] _seats;
        private FieldLayout? _layout;
        private float _perUnit;
        private bool _isOld = true;

        /// <param name="sheets">As for MotionShow.</param>
        public BodyShow(Fight fight, MotionShow show, Func<string, MotionSheets?> sheets)
        {
            _fight = fight;
            _show = show;
            _seats = new Seat?[fight.Figures.Count];
            for (var i = 0; i < _seats.Length; i++)
                if (sheets(fight.Figures[i].Id) is { } all) _seats[i] = new Seat(fight.Figures[i], all);
            fight.Passed += Pass;
        }

        /// <summary>He wants fewer flashes (Comfort): no after-images.</summary>
        public bool ReducedFlashes { get; set; }

        /// <summary>The camera shows the field so much lower on the glass (Impact, SheetCamera). So much more room there is above everybody for a leap.</summary>
        public float Room { get; set; }

        /// <summary>For the size of the glass. Cheap when nothing changed: ask in each picture.</summary>
        /// <param name="perUnit">Pixels of the glass for one unit of the canvas.</param>
        public void Fit(FieldLayout layout, float perUnit)
        {
            if (ReferenceEquals(layout, _layout) && perUnit == _perUnit) return;
            (_layout, _perUnit, _isOld) = (layout, perUnit, true);
            foreach (var seat in _seats) seat?.Forget();
        }

        /// <summary>Null: this one has no drawings and moves as ever. Ask after Fight.Pass and <see cref="Fit"/>.</summary>
        /// <param name="figure">The place in Fight.Figures.</param>
        public BodyShot? Of(int figure)
        {
            if (_layout == null || _seats[figure] == null) return null;
            if (_isOld) Work();
            return _seats[figure]!.Shot;
        }

        /// <summary>He has drawings. Nothing is worked out for it.</summary>
        public bool Has(int figure) => _layout != null && _seats[figure] != null;

        /// <summary>
        /// The ground he stood on in the picture before, for whoever moves the places of this one (Impact.Casting). When he asked <see cref="Of"/> and moved her afterwards, her drawing lay as far beside what it says as she had
        /// moved: 16 units at 60 pictures a second and 32 at 30. Null: there was none.
        /// </summary>
        public float? GroundBefore(int figure) => _seats[figure] is { WasDrawn: true } seat ? seat.Shot.Ground : (float?)null;

        public void Stop()
        {
            _fight.Passed -= Pass;
            foreach (var seat in _seats)
                if (seat != null) (seat.Figure.RunUp, seat.Figure.Drawn, seat.Figure.DrawnLower) = (0, 0, 0);
            for (var i = 0; i < _fight.Figures.Count; i++) _fight.Figures[i].GhostShare = 1;
            _fight.Gate.Drop(LightSheet.Bodies);
        }

        /// <summary>Before anybody asks for a place: Fight.Place says where he waits.</summary>
        private void Pass()
        {
            _isOld = true;
            if (_layout == null) return;
            foreach (var seat in _seats)
                if (seat != null) Wait(seat);
            // Those of the others take the same turns from the same places: as faint as hers, for so long (T-264).
            var isNeeded = false;
            foreach (var seat in _seats) isNeeded |= seat is { Figure: { Unit: { Alive: true } } } && BlowNeedsTheLight(seat);
            for (var i = 0; i < _fight.Figures.Count; i++) _fight.Figures[i].GhostShare = isNeeded ? Faint : 1;
        }

        /// <summary>
        /// In the film he waits a run-up away from the enemy, and every way of a sheet begins and ends there. In the sim he stands at arm's length, deeper in a boss than his edge: there
        /// each dash would lead backwards. So he is drawn further back than the sim has him, as long as an enemy is near. The sim never hears of it.
        /// </summary>
        private void Wait(Seat seat)
        {
            var figure = seat.Figure;
            var passed = (float)Math.Max(0, _fight.Clock.Time - seat.WaitTime) / SimInfo.TicksPerSecond;
            seat.WaitTime = _fight.Clock.Time;
            var stood = StandsAt(figure);
            var walked = Math.Abs(stood - seat.Stood);
            seat.Stood = stood;
            // Thrown back he slides through the field, and with the whole run-up beside it he would slide off the glass.
            var least = Math.Min(0, AtTheEdge - stood);
            var most = Math.Max(0, _layout!.Width - AtTheEdge - stood);
            figure.RunUp = Math.Min(most, Math.Max(least, figure.RunUp));
            var play = _show.Of(figure.Unit.Index);
            var strikes = play?.Sheet.Ability != null || seat.GoesHome;
            var begins = play?.Sheet.Ability != null && play.Serial != seat.WaitSerial;
            seat.WaitSerial = play?.Serial ?? -1;
            if (!figure.Unit.Alive || _fight.IsOver || (play != null && !strikes) || (figure.IsHelpless && !begins)) return;
            if (strikes && !begins && play is { IsFinished: false }) return; // he keeps his ground
            seat.IsRunning = false;
            if (_fight.Moment.Kind == MomentKind.Between || !Turn(seat, stood, play, begins, strikes)) return; // nobody is left to run at
            float wanted = RunUpOf(seat, stood) * seat.Away, has = figure.RunUp, step = (Runs * passed) + walked;
            // A blow begins with the whole run-up. Whoever does not have it yet hops there with its first pictures: Bridge.
            if (begins || !seat.WasDrawn) (has, seat.HopAge) = (wanted, 1);
            else if (!strikes && (seat.HopAge < 1 || (wanted - has) * seat.Away > step))
            {
                if (seat.HopAge >= 1 || Math.Abs(wanted - seat.HopTo) > step) (seat.HopAge, seat.HopFrom, seat.HopFor) = (0, has, Hop * Math.Max(1, Math.Abs(wanted - has) / Reach)); // a longer one takes longer
                seat.HopTo = wanted;
                seat.HopAge = Math.Min(1, seat.HopAge + (passed / seat.HopFor));
                has = seat.HopFrom + ((wanted - seat.HopFrom) * (float)(seat.HopAge * seat.HopAge * (3 - (2 * seat.HopAge))));
            }
            else (has, seat.HopAge) = (has + Math.Min(step, Math.Max(-step, wanted - has)), 1);
            if (!strikes && seat.WasDrawn) seat.IsRunning = Math.Abs(has - figure.RunUp) > Still * passed;
            figure.RunUp = has;
        }

        /// <summary>Where the sim has him.</summary>
        private float StandsAt(Figure figure) => _fight.Place(_layout!, figure).X - figure.RunUp;

        /// <summary>
        /// Whom he looks at: the one he strikes, or the nearest. In the sim they run past each other, but he waits so far back that he mostly has him before him still. Only when the glass
        /// has no room for that he turns round. False: there is nobody.
        /// </summary>
        private bool Turn(Seat seat, float stood, SheetPlay? play, bool begins, bool strikes)
        {
            Figure? near = play is { Target: >= 0 } && play.Sheet.Ability != null ? _fight.Figures[play.Target] : null;
            if (near == null)
                for (var i = 0; i < _fight.Figures.Count; i++) // no foreach here: over this list it makes garbage
                {
                    var enemy = _fight.Figures[i];
                    if (enemy.IsEnemy != seat.Figure.IsEnemy && enemy.Unit.Alive && enemy.Unit.Present && (near == null || Math.Abs(StandsAt(enemy) - stood) < Math.Abs(StandsAt(near) - stood))) near = enemy;
                }
            if (near == null) return false;
            seat.Near = near;
            var side = seat.Figure.IsEnemy ? -1 : 1;
            var place = _fight.Place(_layout!, near);
            var least = StandsAt(near) + (side * (EdgeOf(near, place, side, true) + (LeastOfRunUp * ReachTo(near.Body))));
            var room = (side > 0 ? _layout!.Width - least : least) - AtTheEdge;
            // Whoever has turned turns back only when it is clear: near the limit he would be mirrored for a picture or two.
            var away = (stood - StandsAt(near)) * side >= (seat.Away == side ? -Past : Past) || room >= (seat.Away == side ? 0 : Past) ? side : -side;
            if (away == seat.Away) return true;
            // Between two enemies the nearest is now this one and now that one. He makes up his mind once, and not on his hop home. But a blow goes to whom it goes to.
            if (!begins && (strikes || _fight.Clock.Time - seat.TurnedAt < Turns * SimInfo.TicksPerSecond)) return true;
            (seat.Away, seat.TurnedAt) = (away, _fight.Clock.Time);
            return true;
        }

        /// <summary>How far behind his place in the sim he waits. </summary>
        private float RunUpOf(Seat seat, float stood)
        {
            var figure = seat.Figure;
            var away = seat.Away;
            float most = 0, whole = 0;
            for (var i = 0; i < _fight.Figures.Count; i++)
            {
                var enemy = _fight.Figures[i];
                if (enemy.IsEnemy == figure.IsEnemy || !enemy.Unit.Alive || !enemy.Unit.Present) continue;
                var place = _fight.Place(_layout!, enemy);
                var far = (stood - (place.X - enemy.RunUp)) * away;
                if (far < -Past && enemy != seat.Near) continue; // this one ran past him
                var run = ReachTo(enemy.Body);
                if (_seats[enemy.Unit.Index] != null) run /= 2; // he goes back too
                var edge = EdgeOf(enemy, place, away, true);
                if (edge + run - far <= most) continue;
                (most, whole) = (edge + run - far, run);
            }
            var room = away > 0 ? _layout!.Width - stood : stood;
            // With all of it he is at the end of the glass: then at least what a dash needs, as far as there is glass.
            most = Math.Max(0, Math.Min(most, Math.Max(room - FromEdge, Math.Min(room - AtTheEdge, most - ((1 - LeastOfRunUp) * whole)))));
            if (most == 0) return 0;

            var row = _fight.Place(_layout!, figure).FeetY;
            var spot = most;
            for (var i = 0; i < _fight.Figures.Count; i++)
            {
                var other = _fight.Figures[i];
                if (other == figure || other.IsEnemy != figure.IsEnemy || !other.Unit.Alive || (_seats[i] != null && i > figure.Unit.Index)) continue;
                var place = _fight.Place(_layout!, other);
                var his = (place.X - stood) * away;
                if (Math.Abs(place.FeetY - row) < CloseRows && Math.Abs(his - spot) < Beside) spot = his - Beside;
            }
            return spot >= Math.Max(0, most - ((1 - LeastOfRunUp) * whole)) ? spot : most;
        }

        /// <summary>From the edge of an enemy to where he runs up from: that of the film before a boss, less before whoever is smaller.</summary>
        public static float ReachTo(in Body enemy)
        {
            float small = Body.Normal.Rows, large = Body.Of("", true).Rows;
            return Reach * (LeastReach + ((1 - LeastReach) * Part((enemy.Rows - small) / (large - small))));
        }

        /// <summary>All of them at once, for the last gate wants to know all light of a picture.</summary>
        private void Work()
        {
            _isOld = false;
            foreach (var seat in _seats)
                if (seat != null) seat.Shot = Move(seat);
            if (Shine()) return;
            foreach (var seat in _seats)
                if (seat != null) seat.Shot = Draw(seat, seat.Line, seat.IsBare = true);
            Shine();
        }

        /// <summary>After-images are light. When the gate says no, they stay away until his next line.</summary>
        private bool Shine()
        {
            var sheet = _fight.Gate.Paint(LightSheet.Bodies);
            var isDark = true;
            foreach (var seat in _seats)
            {
                if (seat?.Shot is not { Picture: { }, Ghosts: > 0 } shot) continue;
                isDark = false;
                var place = _fight.Place(_layout!, seat.Figure);
                for (var i = 1; i <= shot.Ghosts; i++)
                {
                    var (x, y, alpha) = shot.Ghost(i, _perUnit);
                    var light = BodyLight.OfGhost(alpha);
                    var ((left, right), (top, bottom)) = (sheet.Across(x - (place.Width / 2), x + (place.Width / 2)), sheet.Down(y - place.Height, y));
                    for (var row = top; row <= bottom; row++)
                        for (var column = left; column <= right; column++) sheet.Lay(column, row, 0, light);
                }
            }
            if (_fight.Gate.Shows()) return true;
            if (!isDark) return false;
            _fight.Gate.Drop(LightSheet.Bodies); // they are gone in any case
            return true;
        }

        private BodyShot Move(Seat seat)
        {
            var figure = seat.Figure;
            var passed = Math.Max(0, _fight.Clock.Time - seat.Time) / SimInfo.TicksPerSecond;
            seat.Time = _fight.Clock.Time;
            var was = seat.Row;
            seat.Home = seat.Row = _fight.Place(_layout!, figure);
            if (passed > 0) seat.Walks = seat.WasDrawn ? Math.Abs(seat.Home.X - was.X) + Math.Abs(seat.Home.FeetY - was.FeetY) > Still * passed : figure.Pose == Pose.Move;
            var play = _show.Of(figure.Unit.Index);
            if (play != null && Waits(play)) play = null;
            StepForward(seat, play, passed);

            var before = seat.Sheet;
            var isOther = false;
            if (play != null)
            {
                var seconds = Math.Max(play.SecondsAt(figure.Late), HeldAt(play));
                isOther = before != play.Sheet || seat.Serial != play.Serial || seat.GoesHome || seconds < seat.Seconds - .1;
                // Whoever has struck keeps his place until the tail, although he walks home already in the sim.
                if (isOther || !play.IsFinished)
                {
                    isOther |= seat.Target != play.Target;
                    if (isOther) (seat.Stands, seat.FoeRunUp) = (WithHerWeapon(seat, play.Sheet), play.Target < 0 ? 0 : _fight.Figures[play.Target].RunUp);
                    seat.Meets = Meet(play, seat, isOther ? float.PositiveInfinity : (float)passed * Runs);
                }
                (seat.Sheet, seat.Serial, seat.Target, seat.Seconds, seat.GoesHome) = (play.Sheet, play.Serial, play.Target, seconds, false);
            }
            else if (before != null)
            {
                // The sheet gives way to the walk home in the middle of its last hop. The hop goes on, and lands where the sim has him.
                // Its last second is that of the picture before: at 2x and 30 pictures a second the tail began long after it.
                seat.Seconds += passed;
                seat.GoesHome = seat.Seconds >= before.Tail - Early && before.Ability != null && figure.Unit.Alive && !figure.IsHelpless && (figure.Pose == Pose.Move || figure.Pose == Pose.Idle);
                if (!seat.GoesHome || seat.Seconds >= seat.HomeAt(before))
                {
                    isOther = true;
                    (seat.Sheet, seat.GoesHome) = (null, false);
                }
            }

            var line = seat.Sheet?.BodyAt(seat.Seconds) ?? -1;
            if (line != seat.Line || isOther) seat.IsBare = false;
            seat.Line = line;
            var (x, up, _, _, _) = PlaceOf(seat);
            seat.BridgeAge += passed;
            if (isOther && seat.WasDrawn) (seat.OffX, seat.OffUp, seat.BridgeAge, seat.BridgeFrom) = (seat.X - x, seat.Up - up, passed, (seat.X, seat.Up));
            // To a blow he comes in time. When he was cut off a longer way takes longer.
            if (isOther && seat.WasDrawn) seat.BridgeFor = seat.Sheet?.Ability != null ? Bridge : Bridge * Math.Max(1, Math.Abs(seat.OffX) / Reach);
            seat.WasDrawn = true;
            return Draw(seat, line, seat.IsBare);
        }

        /// <summary>
        /// In the sim he strikes from his own row, however far from the feet of a giant that is: there he would stand in the air beside its hand. And from a row behind or before a drawn enemy he would stand on
        /// his shield or strike over his helmet (T-241). So both stand on one line, he a little nearer. In the Arena both have drawings and both go to the other: there everybody keeps his row.
        /// </summary>
        private void StepForward(Seat seat, SheetPlay? play, double passed)
        {
            var his = play is { Target: >= 0 } && play.Sheet.Ability != null && play.SecondsAt(seat.Figure.Late) < play.Sheet.Tail - Early ? _fight.Figures[play.Target] : null;
            var strikes = his != null && (his.IsGiant || his.Kind != null);
            if (strikes)
            {
                var feet = _fight.Place(_layout!, his!).FeetY + BeforeItsFeet;
                seat.StepsFast = his!.Kind != null;
                // The blows that are left may go to the next one, in another row.
                seat.Feet = seat.StepsFast && seat.Forward > 0 ? seat.Feet + Math.Min(FastSteps * (float)passed, Math.Max(-FastSteps * (float)passed, feet - seat.Feet)) : feet;
            }
            seat.Forward = Part((float)(seat.Forward + ((strikes ? passed : -passed) / (strikes && seat.StepsFast ? FastStep : Steps))));
            if (seat.Forward == 0) return;
            var home = seat.Home;
            // Before a giant he comes from afar, before all others he is soon at the edge: he is on the line first, or he would stand on the shield for a moment.
            var left = 1 - seat.Forward;
            var share = seat.StepsFast ? 1 - (left * left * left) : seat.Forward * seat.Forward * (3 - (2 * seat.Forward));
            seat.Home = new FigurePlace(home.X, home.FeetY + ((seat.Feet - home.FeetY) * share * seat.Figure.Goes), home.Scale, home.PlainScale, home.Height, home.Width, home.Flipped, home.Order);
        }

        /// <summary>
        /// On the way to the next battle the sim waits, up to three seconds, and strikes the next enemy with the blows that are left. Meanwhile he stands on his feet at his place.
        /// When his last blow has ended the battle none is left: it is seen to its end like any other.
        /// </summary>
        private bool Waits(SheetPlay play) => _fight.Moment.Kind == MomentKind.Between && play.Sheet.Ability != null && play.IsPending(_fight.State.Tick);

        /// <summary>
        /// Where he waits with what he has in his hands on the glass: a long sword laid over the shoulder hangs out behind him, and its point was beyond the edge (T-264). By all the
        /// drawings of this sheet, so he does not slide from one to the next.
        /// </summary>
        private float WithHerWeapon(Seat seat, MotionSheet sheet)
        {
            if (seat.Figure.Goes >= .5f) return seat.Home.X; // she goes the ways of her film (R98)
            var out_ = 0f;
            foreach (var line in sheet.Body)
                if (line.Drawing?.Tip is { } tip) out_ = Math.Max(out_, (line.Mirror ? -tip[0] : tip[0]) * FieldLayout.ArtPixel);
            return seat.Away > 0 ? Math.Min(seat.Home.X, _layout!.Width - BesideTheEdge - out_) : Math.Max(seat.Home.X, out_ + BesideTheEdge);
        }

        private const float BesideTheEdge = 12;

        /// <summary>Where he comes from, where he is, and whether he is still on the way. X on the canvas, up from the ground.</summary>
        private (float X, float Up, bool Moves, float FromX, float FromUp) PlaceOf(Seat seat)
        {
            if (seat.Sheet == null)
            {
                var hop = Part((float)seat.HopAge);
                return (seat.Home.X, 4 * HopHigh * hop * (1 - hop), false, 0, 0);
            }

            var body = seat.Sheet.Body;
            var (line, last) = (body[seat.Line], body[Math.Max(0, seat.Line - 1)]);
            var share = line.Go > 0 ? (float)((seat.Seconds - line.At) / line.Go) : 1;
            var eased = line.SlowFirst ? Part(share) * Part(share) : Ease(share);
            float fromX = XOf(seat, last), fromUp = UpOf(seat, last, Room), x = XOf(seat, line), up = UpOf(seat, line, Room);
            return (fromX + ((x - fromX) * eased), fromUp + ((up - fromUp) * eased), share < 1, fromX, fromUp);
        }

        private float XOf(Seat seat, BodyLine line)
        {
            var ahead = -seat.Away;
            if (seat.Sheet!.Ability == null) return seat.Home.X + (ahead * Reach * line.Way);
            // On the way home he goes to where the sim has him by now.
            var (edge, wide) = seat.Meets;
            // Her place may be farther from a boss than in the film (T-264). Inside an ability she goes back as far as the film does, or what burns there would be beside the glass. But not into another one.
            var start = seat.IsFoeDrawn ? seat.Stands : seat.Stands + (ahead * Math.Min(seat.Figure.RoomAhead, Math.Max(0, ((edge - seat.Stands) * ahead) - Reach)) * seat.Figure.Goes);
            var home = line.At >= seat.Sheet.Tail - Early && line.Way < .75f ? seat.Home.X : start;
            if (line.Way <= 1) return home + ((edge - home) * line.Way);
            var beyond = line.Way - 1;
            if (!seat.IsFoeDrawn) return edge + (ahead * wide * beyond); // the film's own way, to the last bit (R98)
            var usual = Edge * seat.Usual;
            return edge + (ahead * (beyond <= StepIn ? usual * beyond : (usual * StepIn) + ((wide - (usual * StepIn)) * (beyond - StepIn) / (1 - StepIn))));
        }

        /// <summary>
        /// How high he is. The film has as much room above him as a leap needs. In the app the rows at the back begin high on the glass: there he would hang beyond its edge. So
        /// where he hangs he is lower there, by as much as his head needs, and from there on up the way ends at the edge of the glass when that of the film does. Beyond it he goes
        /// no further than in the film. So he is gone as long as there, .23 s, and never for more than .30 s (docs/MOTION.md).
        /// </summary>
        private static float UpOf(Seat seat, BodyLine line, float room)
        {
            const float top = TopOfFilm * Width;
            float ground = seat.Home.FeetY + room, up = line.Up * Width;
            var (hangs, leaves) = HangsAt(seat.Sheet!);
            var low = hangs == 0 ? 1 : Math.Min(1, Math.Max(0, seat.Home.HeadY + room - Above) / hangs);
            var isLow = hangs > 0 && leaves && ground < top;
            var (knee, edge) = (isLow ? hangs : Leaves * Width, isLow ? ground : Math.Max(top, ground));
            if (up <= knee) return up * low;
            if (up <= top) return (knee * low) + ((up - knee) / (top - knee) * (edge - (knee * low)));
            return edge + ((up - top) * Math.Min(1, edge / top));
        }

        /// <summary>The highest place at which he rests in the air, in units of the canvas. 0: nowhere. And whether he goes out at the top at all.</summary>
        private static (float Up, bool Leaves) HangsAt(MotionSheet sheet)
        {
            var body = sheet.Body;
            var (highest, leaves) = (0f, false);
            for (var i = 0; i + 1 < body.Length; i++)
            {
                leaves |= body[i].Up > TopOfFilm;
                if (body[i].Up <= Leaves && body[i].Up > highest && body[i + 1].At - body[i].At - body[i].Go > Hangs) highest = body[i].Up;
            }
            return (highest * Width, leaves);
        }

        /// <summary>
        /// How far from the middle of his feet an enemy ends on the side to which he stands. By his drawing in the pose he shows, for a dog is longer than high: before him one would stand in him.
        /// </summary>
        /// <param name="away">1: he who strikes is to the right of him.</param>
        /// <param name="stands">As when he stands: who waits for his turn does not step about with every bite.</param>
        private float EdgeOf(Figure enemy, in FigurePlace place, int away, bool stands)
        {
            if (enemy.Kind is not { } kind) return Edge * place.Width / 2;
            var (pose, forward) = (EnemyPose.Stand, 0);
            if (!stands) (pose, forward, _) = EnemyMoves.Now(_fight, enemy);
            var edges = EnemyFigures.EdgesOf(kind, pose);
            return (place.Scale * (away > 0 == place.Flipped ? edges.Front + forward : edges.Back - forward)) + Shoulder;
        }

        /// <summary>The edge of the one it is aimed at, and how wide he is from there to the other one.</summary>
        /// <param name="most">So far the edge may move since the picture before: a bite presses him back, and he does not jump.</param>
        private (float X, float Wide) Meet(SheetPlay play, Seat seat, float most)
        {
            var (home, ahead) = (seat.Stands, -seat.Away);
            if (play.Target < 0 || play.Sheet.Ability == null)
            {
                seat.IsFoeDrawn = false;
                return (home + (ahead * Reach), Reach);
            }
            var figure = _fight.Figures[play.Target];
            var enemy = _fight.Place(_layout!, figure);
            var (edge, beyond) = (EdgeOf(figure, enemy, seat.Away, false), EdgeOf(figure, enemy, -seat.Away, false));
            seat.FoeEdge = float.IsPositiveInfinity(most) ? edge : seat.FoeEdge + Math.Min(most, Math.Max(-most, edge - seat.FoeEdge));
            (seat.Usual, seat.IsFoeDrawn) = (enemy.Width, figure.Kind != null);
            // Another one who runs up may hop away meanwhile. The blow goes where he stood.
            var way = ((enemy.X - figure.RunUp + seat.FoeRunUp - home) * ahead) - seat.FoeEdge;
            return (home + (ahead * Math.Max(way, LeastOfRunUp * ReachTo(figure.Body)) * seat.Figure.Goes), (seat.FoeEdge + beyond) * seat.Figure.Goes);
        }

        private BodyShot Draw(Seat seat, int at, bool isBare)
        {
            var figure = seat.Figure;
            var (x, up, moves, fromX, fromUp) = PlaceOf(seat);
            var line = seat.Sheet?.Body[at];
            var bridge = 1 - Ease((float)(seat.BridgeAge / seat.BridgeFor));
            (seat.X, seat.Up) = (x + (seat.OffX * bridge), Math.Max(0, up + (seat.OffUp * bridge)));

            var frame = figure.Body.Frame;
            int rows = frame, columns = frame, sway = 0, ghosts = 0;
            float shade = 1, tremble = 0;
            string? picture;
            if (line == null) picture = Plain(seat);
            else
            {
                var (sheet, age) = (seat.Sheet!, Math.Max(0, seat.Seconds - line.At));
                picture = line.Drawing?.Of(sheet.WeaponAt(seat.Seconds))?.At(age);
                rows += (int)Math.Round(frame / 10.0 * Math.Exp(-age * 22) * (line.Punch ?? 1));
                columns = 2 * (int)Math.Round(frame / 2.0 * Math.Sqrt((double)frame / rows));
                var rests = age - line.Go;
                if ((line.Go > 0 || line.Swings) && !line.Stiff && rests >= 0) sway = rests < .05 ? 5 : rests < .10 ? 3 : rests < .15 ? -2 : 0;
                if (moves) ghosts = line.Ghosts;
                shade = line.Shade ?? 1;
                if (line.Look == BodyLook.Tense) tremble = FieldLayout.ArtPixel * (float)Math.Round(1.25 * Noise(seat.Seconds));
            }
            if (bridge > 0 && Math.Abs(seat.OffX) > Far && line != null && !moves) (ghosts, fromX, fromUp) = (4, seat.BridgeFrom.X, seat.BridgeFrom.Up);

            var ground = seat.Home.FeetY;
            figure.DrawnLower = ground - seat.Row.FeetY;
            figure.Drawn = Math.Min(_layout!.Width, Math.Max(0, seat.X)) - seat.Home.X;
            var (footX, footY) = FieldLayout.OnPixels(Math.Min(_layout!.Width, Math.Max(0, seat.X)) + tremble, ground - seat.Up, _perUnit);
            var order = 0;
            if (line != null && seat.Sheet!.Ability != null && seat.Target >= 0)
            {
                // Ten places for each row, and the nearest of them for him.
                var enemy = _fight.Place(_layout, _fight.Figures[seat.Target]).Order / 10 * 10;
                order = line.Behind ? Math.Min(0, enemy - 1 - seat.Home.Order) : Math.Max(0, enemy + 9 - seat.Home.Order);
            }
            order = Math.Max(order, line is { Behind: true } ? order : BeforeTheBoss(seat));
            return new BodyShot(picture, footX, footY, FieldLayout.OnPixels(0, ground, _perUnit).Y, (line?.Mirror ?? false) != (seat.Away < 0), line?.Rot ?? 0, rows, columns, sway,
                line?.Look == BodyLook.Fire, isBare || ReducedFlashes || picture == null ? 0 : ghosts, fromX, ground - fromUp,
                BodyShot.ShadowWide * shade, BodyShot.ShadowStrong * (1 - Part(seat.Up / (.6f * Width))), order, FieldLayout.OnPixels(seat.Row.X, seat.Row.FeetY, _perUnit),
                BlowNeedsTheLight(seat) ? Faint : 1);
        }

        /// <summary>A hit-stop holds him in the drawing of the blow and not in the one before it: the film stops so long after the hit (T-179).</summary>
        private const double Struck = .02;

        private static double HeldAt(SheetPlay play)
        {
            var at = 0d;
            foreach (var hit in play.Sheet.Hits)
                if (hit <= play.Seconds) at = Math.Min(play.Seconds, hit + Struck);
            return at;
        }

        /// <summary>
        /// After-images are light. The painted fire of a blow needs all the turns of the light that a second may have (rulings R85 and R107), and a place that they crossed before it has fewer
        /// left. So in the second before a painted blow, and in a row of blows, they are so faint that they are no turn.
        /// </summary>
        private static bool BlowNeedsTheLight(Seat seat)
        {
            if (seat.Sheet is not { } sheet || sheet.Effects.Length == 0) return false;
            var near = 0;
            foreach (var hit in sheet.Hits)
            {
                if (hit >= seat.Seconds && hit < seat.Seconds + ASecond) return true;
                if (Math.Abs(hit - seat.Seconds) < ASecond) near++;
            }
            return near >= ARow;
        }

        private const int ARow = 4;
        private const double ASecond = 1.05; // as LightGate
        private const float Faint = .35f;

        /// <summary>A boss is so wide that whoever fights him at arm's length would vanish behind him, as soon as his own row lies further back.</summary>
        private int BeforeTheBoss(Seat seat)
        {
            var order = 0;
            for (var i = 0; i < _fight.Figures.Count; i++)
            {
                var other = _fight.Figures[i];
                if (!other.IsGiant || other.IsEnemy == seat.Figure.IsEnemy || !other.Unit.Present) continue;
                var place = _fight.Place(_layout!, other);
                if (Math.Abs(place.X - seat.X) < (place.Width + seat.Home.Width) / 2) order = Math.Max(order, (place.Order / 10 * 10) + 9 - seat.Home.Order);
            }
            return order;
        }

        /// <summary>Without a sheet: the drawing that comes nearest to what he does.</summary>
        private string? Plain(Seat seat)
        {
            var figure = seat.Figure;
            var time = _fight.Clock.Time - figure.Late;
            var comes = figure.ArrivalAt(_fight.Clock.Time);
            var pose = _fight.Moment.Kind == MomentKind.Between && figure.Unit.Alive ? Pose.Idle : !figure.IsEnemy && comes >= 0 && comes < 1 ? Pose.Move : figure.Pose;
            var ticks = Math.Max(0, time - figure.PoseSince);
            // He waits further back than the sim has him: there it still walks, and here he stands. Or he runs after it.
            if (pose == Pose.Move && !seat.Walks) pose = Pose.Idle;
            else if (pose == Pose.Idle && seat.IsRunning) pose = Pose.Move;
            var name = seat.HopAge < 1 ? "rest" : NameOf(pose, figure.IsHelpless, ticks / Poses.Ticks(pose));
            var drawings = seat.Sheets.Drawings;
            if (!drawings.TryGetValue(name, out var drawing)) drawings.TryGetValue("idle", out drawing);
            return drawing?.Of(WeaponState.Whole)?.At(ticks / SimInfo.TicksPerSecond);
        }

        /// <param name="share">Of the usual length of the pose.</param>
        public static string NameOf(Pose pose, bool isHelpless, double share) => pose switch
        {
            Pose.Ko => "lying",
            Pose.Victory => "win",
            Pose.Idle => isHelpless ? "kneel" : "idle",
            Pose.Move => isHelpless ? "kneel" : "run",
            Pose.Hit => "hurt",
            Pose.Guard => "press",
            // A blow whose sheet does not belong to this config: he strikes where he stands.
            _ => share switch { < .35 => "wind_far", < .8 => "hit", < 1 => "haul", _ => "rest" },
        };

        private static double Noise(double seconds) => (Math.Sin((seconds * 53) + FirstPhase) * .6) + (Math.Sin((seconds * 91) + SecondPhase) * .4);

        private static float Ease(float share) => 1 - ((1 - Part(share)) * (1 - Part(share)) * (1 - Part(share)));

        private static float Part(float share) => Math.Min(1, Math.Max(0, share));

        private sealed class Seat
        {
            public Seat(Figure figure, MotionSheets sheets) => (Figure, Sheets, Away) = (figure, sheets, figure.IsEnemy ? -1 : 1);

            public Figure Figure { get; }
            public MotionSheets Sheets { get; }
            public BodyShot Shot;

            /// <summary>What he plays, also when only his hop home is left of it. Null: nothing.</summary>
            public MotionSheet? Sheet;
            public int Serial, Target = -1, Line = -1;
            public double Seconds, Time, BridgeAge = Bridge, BridgeFor = Bridge;
            public bool GoesHome, IsBare, WasDrawn;

            /// <summary>Where the sim had him in the picture before, and his hop back to where he waits.</summary>
            public float Stood, HopFrom, HopTo, HopFor = Hop;
            public double WaitTime, HopAge = 1;
            public int WaitSerial = -1;
            public bool Walks, IsRunning;

            /// <summary>1: the enemy is to the left of him. And who that is.</summary>
            public int Away;
            public double TurnedAt = double.NegativeInfinity;
            public Figure? Near;

            /// <summary>Where the sim has him now, and where he stood when he struck.</summary>
            public FigurePlace Home, Row;

            /// <summary>1: he is at the feet of a giant, and where that is. 0: in his row.</summary>
            public float Forward, Feet;
            public float Stands, FoeRunUp;

            /// <summary>How far from his middle the enemy ends for him by now, and how wide a usual body of his height is.</summary>
            public float FoeEdge, Usual;
            public bool IsFoeDrawn, StepsFast;
            public (float X, float Wide) Meets;

            /// <summary>Where he was drawn last, and what is left of the way from there.</summary>
            public float X, Up, OffX, OffUp;
            public (float X, float Up) BridgeFrom;

            /// <summary>The second at which he has landed and nothing of the way is left.</summary>
            public double HomeAt(MotionSheet sheet)
            {
                var at = sheet.Body.Length - 1;
                while (at > 0 && sheet.Body[at - 1].Way == 0 && sheet.Body[at - 1].Up == 0) at--;
                return sheet.Body[at].At + sheet.Body[at].Go;
            }

            /// <summary>The glass has another size: no way leads from there to here.</summary>
            public void Forget() => (Sheet, WasDrawn, GoesHome, OffX, OffUp, Forward) = (null, false, false, 0, 0, 0);
        }
    }
}
