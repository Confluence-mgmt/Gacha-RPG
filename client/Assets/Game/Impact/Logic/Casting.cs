using System;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using static Game.Impact.ImpactRows;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    /// <summary>
    /// Who stands where in the picture (T-258, T-264). In the sim everybody at arm's length stands on nearly one spot, a third of him inside a boss. Here it is a stage: each hero has a place of his own in the right half, the enemies have
    /// the left one, and between them is room for one. He whose blow falls next goes there, before the one he strikes, and home when it has fallen. All others strike and cast from their own places. Only where they are drawn: the sim never hears of it.
    /// </summary>
    internal sealed class Casting
    {
        /// <summary>The boss may hide this part of somebody, and another one who works on his Arts as well.</summary>
        public const float Hidden = .15f;

        /// <summary>So far apart are two who work on an Arts, in units of the canvas.</summary>
        public const float Apart = 120;

        // In seconds on a real clock, for the clock of the fight stands while a cut-in runs: out in a dash, and home a little slower.
        private const float Dash = .13f, Home = .24f, TooFar = .1f, Lands = .35f;

        /// <summary>He gathers his strength as far as this picture of his Arts, and holds it until he may begin. In ticks, and how long he takes.</summary>
        private const float Gathers = 5, GathersFor = .2f;

        /// <summary>Above all who wait, and below all light that lies over the field (EffectPainter, FieldPainter).</summary>
        public const int FirstOrder = 12_000;
        private const int Rows = 200;

        /// <summary>Whoever is done goes home before those who wait, and behind all who work.</summary>
        private const int GoesHome = FirstOrder - 40;

        /// <summary>Whoever leads is drawn over all.</summary>
        private const int LeadsOrder = FirstOrder + (Rows * 10) + 40;

        /// <summary>
        /// The places of the party, from the right edge of what is seen and up from the lower edge of the band: two rows over the right half of the glass, the front one a little lower. With the ten heroes there are, as they are
        /// drawn with ring, scythe and glaive, nobody is hidden by more than a quarter there, in no team, and no face is (WholeTests). When the camera is near there is less room, and they move together.
        /// </summary>
        private static readonly (float X, float Up)[] Back = { (110, 80), (160, 340) }, Front = { (495, 12), (430, 290) };
        private const float FromTheRight = 110, NearTogether = .72f, HerRow = 80, NearFrom = 1.15f, NearTo = 1.35f, HigherAtMost = 75, GlidesDown = 200;

        /// <summary>
        /// While an Arts strikes the stage is his alone (T-264): the three others step back into the wing at the right edge, one over the other. Her own place is the first of
        /// them, because her film begins and ends there (R98), and while she leads all have their usual places, which were measured with her film. Who strikes from afar comes out of it to the middle.
        /// </summary>
        private static readonly (float X, float Up)[] Wing = { (110, 80), (165, 300), (155, 545) };
        private static readonly (float X, float Up)[] HerWing = { (110, 80), (110, 500), (370, 560), (330, 300) };
        private static readonly (float X, float Up) Alone = (345, 20);

        /// <summary>On a lower field the wing is lower too: else a raised staff passes the upper edge.</summary>
        private const float HighEnough = 1285;

        /// <summary>Nobody has struck with an Arts for so long: then all of them come back to their places.</summary>
        private const float ComeBack = .35f, RoomToPass = 150;

        /// <summary>A giant needs more of the middle than anybody else.</summary>
        private const float ForAGiant = 30;

        /// <summary>Whoever acts has a place alone: who waits just there goes aside, so far and no further.</summary>
        private const float RoomOfTheLead = 170, InHisRow = 190, LeastFromTheRight = 280, UsualBehind = 130;

        /// <summary>Her film leaps, and hangs over the place behind her: as long as she leads, he who has it stands beside.</summary>
        private const float BesideHerLeap = 245, OnHerLine = 110;

        /// <summary>So much of the glass is the party's and the room for the one who strikes.</summary>
        private const float OfTheParty = 600;

        /// <summary>So much of his leaps is left to whoever does not lead: he moves, and stays on his place.</summary>
        private const float Little = .12f;

        /// <summary>And so much to him who does: now that each one leads his whole Arts, the fist of Rusk hung before the face of the giant for more than half a second.</summary>
        private const float LeadsHops = .75f;

        /// <summary>He strikes from so far before the edge of the one he strikes, in parts of his own width, and so far before his feet.</summary>
        private const float Stands = .5f, ABlow = 60, BeforeHisFeet = 30, RoomForOne = .8f, Beyond = .7f, FromTheEdge = 50, HeroWide = 130, BurnsOn = .5f;

        /// <summary>He whose climax comes within so many seconds may send another one home, and who has struck stays so long: one sees that it was he.</summary>
        private const float Comes = .3f, Stays = .1f;

        /// <summary>And so far before everybody else there is still ground to stand on.</summary>
        private const float Before = 40;

        /// <summary>So much of their own color goes from those who do not lead, while an Arts is on.</summary>
        public const float Shaded = .3f;
        private const float Shades = .15f;

        /// <summary>
        /// So far the fight may push a boss back from where all of them stand, as he is drawn. The wings of a herald reach much farther than any body: they were cut off for two seconds and more
        /// (T-264, WholeTests.ABossIsWhole). All others are whole at their edge.
        /// </summary>
        private static float PushedBack(Figure figure) => figure.Id.StartsWith("en_dawn_herald", StringComparison.Ordinal) ? 20 : float.PositiveInfinity;

        // So much of a boss's width is painted, and so fast somebody is moved a second.
        private const float Painted = .9f, Glides = 900, StepsBack = 2600, GlidesOfThem = 700, Walks = 40;

        /// <summary>Two who wait stand so far apart that no more than this of the smaller one is hidden. Whoever moved for another one stays there until he is free by himself, and a little more.</summary>
        private const float OverAnother = .1f, FreeAgain = .03f;
        private const float StepAside = 50, StepDown = 40;

        /// <summary>Half of a drawing with its weapon, beside half of the body, and how far the feet stay from the lower edge of what is seen.</summary>
        private const float WithHisWeapon = 1f, AboveTheEdge = 24;

        private readonly Fight _fight;
        private readonly Seat[] _seats;
        private int _newest;
        private float _leadStays;

        public Casting(Fight fight)
        {
            _fight = fight;
            _seats = new Seat[fight.Figures.Count];
        }

        /// <summary>Whoever has a score sheet has ways of his own (Motion): he is only lifted before the others.</summary>
        public BodyShow? Bodies { get; set; }

        /// <summary>Whose blow falls now or next. At every moment it is one. Below 0: nobody strikes.</summary>
        public int Lead { get; private set; } = -1;

        /// <summary>So much darker he is, 0 to 1 of <see cref="Shaded"/>: another one leads with an Arts.</summary>
        public float ShadeOf(int figure) => _seats[figure].Shade;

        public bool Casts(int figure) => _seats[figure].Casts;

        /// <summary>Of those who work on an Arts, the one in front of whom all the others stand: one place before him nobody is. None: below 0.</summary>
        public int Lowest { get; private set; } = -1;

        /// <summary>The order of the large light of an Arts: over whoever is struck and whoever waits, and behind all who work on one.</summary>
        public int Behind => Lowest < 0 ? FirstOrder - 1 : Lowest - 1;

        /// <summary>How often somebody was called since this one was: 0 for the newest. Below 0: he works on none.</summary>
        public int AgeOf(int figure)
        {
            if (!_seats[figure].Casts) return -1;
            var age = 0;
            foreach (var seat in _seats)
                if (seat.Casts && seat.Number > _seats[figure].Number) age++;
            return age;
        }

        /// <summary>A flick, or Auto, has called his Arts.</summary>
        public void Call(int figure, ActionSlot level)
        {
            ref var seat = ref _seats[figure];
            seat.IsCalled = true;
            seat.Level = level;
            if (!seat.Casts) Begin(figure);
        }

        public void Drop(int figure) => _seats[figure].IsCalled = false;

        public void Clear()
        {
            Array.Clear(_seats, 0, _seats.Length);
            (Lowest, Lead, _leadStays, _quiet, _isCleared, _hurries) = (-1, -1, 0, float.PositiveInfinity, false, 0);
            foreach (var figure in _fight.Figures) (figure.StageX, figure.StageY, figure.Front, figure.Poised, figure.Goes, figure.Hops, figure.KeepsOff, figure.StandsStill) = (0, 0, 0, null, 1, 1, 0, false);
        }

        /// <summary>One works on an Arts, and another one who was asked for it waits for him; and then until the heaviest blow of the last one.</summary>
        internal bool HasQueue { get; private set; }

        private void Queues()
        {
            bool works = false, waits = false, isComing = false;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (!_seats[i].Casts) continue;
                (works, waits) = (works || !_seats[i].IsCalled, waits || _seats[i].IsCalled);
                isComing |= !_seats[i].IsCalled && BattleOverlay.Climax.Left(_fight, _fight.Figures[i].Unit) != null;
            }
            HasQueue = works && (waits || (HasQueue && isComing));
        }

        /// <summary>Before anything asks for a place: the time of the fight has passed.</summary>
        /// <param name="seconds">On a real clock.</param>
        public void Pass(float seconds, FieldLayout layout)
        {
            var figures = _fight.Figures;
            var isOver = _fight.IsOver;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (figures[i].IsEnemy) continue;
                ref var seat = ref _seats[i];
                var unit = figures[i].Unit;
                var works = unit.Action.Phase != ActionPhase.None && IsArts(unit.Action.Slot);
                if (works) (seat.IsCalled, seat.Level) = (false, unit.Action.Slot);
                var casts = (works || seat.IsCalled) && unit.Alive && !isOver;
                if (casts && !seat.Casts) Begin(i);
                else if (!casts && seat.Casts) (seat.Casts, seat.Since) = (false, 0);
                seat.Since += seconds;
            }
            (_left, _right, _low) = (_fight.Gate.View.InField(0, 0).X, _fight.Gate.View.InField(layout.Width, 0).X, _fight.Gate.View.InField(0, layout.FieldHeight).Y - AboveTheEdge);
            Queues();
            Assign();
            _hasGiant = false;
            foreach (var figure in figures) _hasGiant |= figure.IsGiant && figure.Unit.Present && figure.Unit.Alive;
            for (var i = 0; i < _seats.Length; i++)
            {
                var figure = figures[i];
                if (!figure.IsEnemy || !figure.IsGiant || !figure.Unit.Present) continue;
                float x = Bare(figure, layout).X, middle = (layout.Width / 2) + SheetCamera.GiantFromTheMiddle;
                figure.StageX = Math.Max(middle - PushedBack(figure) - (x - figure.RunUp), Math.Min(0, middle - x));
            }
            // The enemies first: a hero who waits makes room for them.
            for (var i = 0; i < _seats.Length; i++)
            {
                var figure = figures[i];
                if (!figure.IsEnemy || figure.IsGiant || !figure.Unit.Present || !figure.Unit.Alive) continue;
                ref var seat = ref _seats[i];
                var isNew = !seat.HasPlace;
                seat.HasPlace = true;
                var (x, y) = ApartFromAll(i, layout);
                var step = isNew ? float.PositiveInfinity : GlidesOfThem * seconds;
                figure.StageX += Math.Min(step, Math.Max(-step, x - figure.StageX));
                figure.StageY += Math.Min(step, Math.Max(-step, y - figure.StageY));
                // The edge of the glass never passes him: when the camera comes faster than he glides, he goes with it.
                var (low, high) = Reach(figure, _fight.Place(layout, figure), layout);
                var sims = Sims(figure, layout);
                figure.StageX = Math.Max(low - sims, Math.Min(high - sims, figure.StageX));
                // He walks on in the sim, and here he is where he wanted to be already.
                var stood = figure.StageX + Sims(figure, layout);
                figure.StandsStill = !isNew && Math.Abs(stood - seat.Stood) <= Walks * seconds;
                seat.Stood = stood;
            }
            Choose(seconds);
            StepBack(seconds);
            // Her sheet has her on the line of the enemy from its first picture on. So the lower place behind is on that line, and the others stand round it.
            if (TargetOf(figures[0], layout) is { } struck)
            {
                var wanted = Math.Min(HigherAtMost, Math.Max(0, layout.BandBottom - HerRow - _fight.Place(layout, struck).FeetY - BeforeHisFeet));
                _higher = figures[0].StageX == 0 ? wanted : _higher + Within(wanted - _higher, GlidesDown * seconds);
            }
            var faster = Math.Max(1, _fight.Clock.Speed * _fight.Pace); // a blow comes sooner then, and he has to be there for it
            var isShaded = Lead >= 0 && _seats[Lead].Casts;
            Lowest = -1;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (figures[i].IsEnemy) continue;
                ref var seat = ref _seats[i];
                var figure = figures[i];
                var hasWays = Bodies?.Of(i) != null;
                var isClose = IsClose(figure);
                // Her film holds her at the enemy to its last blow, also when the heaviest one was before it (R98), and while it burns there. Unless another one comes.
                if (hasWays && (Lead < 0 || Lead == i) && seat.Goes >= 1 && figure.Unit.Action.Phase == ActionPhase.Performing && figure.Unit.RunningAction is { } runs && figure.Unit.Action.NextHit < runs.Hits.Length) seat.Held = BurnsOn;
                else seat.Held = Lead < 0 || Lead == i ? Math.Max(0, seat.Held - seconds) : 0;
                var isHeld = seat.Held > 0;
                seat.Goes = Part(seat.Goes + (isHeld || (i == Lead && (isClose || hasWays)) ? seconds * faster / Dash : -seconds / Home));
                seat.Shade = Part(seat.Shade + ((isShaded && i != Lead ? seconds : -seconds) / Shades));
                // Her film begins with her first step, and nobody was there before her: nothing of it is cut short (R98).
                if (hasWays && i == Lead && seat.LeadsAlone) seat.Goes = 1;
                // Home he runs a little too far, and back: so he lands.
                figure.Goes = Smooth(seat.Goes) - (i == Lead || hasWays ? 0 : TooFar * (float)Math.Sin(Math.PI * Math.Min(1, seat.Goes / Lands)));
                seat.Hops = Math.Min(i == Lead ? LeadsHops : 1, Math.Max(Little, seat.Hops + ((i == Lead ? seconds : -seconds) / Dash)));
                figure.Hops = seat.Hops;
                if (figure.Unit.Present) Stand(ref seat, figure, hasWays, seconds, layout);
                // It glides: when the one before her falls, she does not jump.
                if (hasWays) figure.RoomAhead = float.IsPositiveInfinity(figure.RoomAhead) ? RoomAhead(i, layout) : figure.RoomAhead + Within(RoomAhead(i, layout) - figure.RoomAhead, Glides * seconds);
                var ground = hasWays ? Bodies!.Of(i)!.Value.Ground : _fight.Place(layout, figure).FeetY;
                seat.Order = FirstOrder + ((int)(Part((ground - layout.BandTop) / (layout.BandBottom + Before - layout.BandTop)) * Rows) * 10) + i;
                // Among themselves whoever stands lower is nearer, as everywhere on the field. He who leads is before them all.
                // That holds for those who only stand there as well: who gathers behind another one is not before his face.
                figure.Front = i == Lead ? LeadsOrder : !seat.Casts && seat.Goes > 0 && !hasWays ? GoesHome + i : seat.Order;
                if (seat.Casts && (Lowest < 0 || figure.Front < Lowest)) Lowest = figure.Front;
                if (!hasWays) Pose(ref seat, figure);
            }
        }

        /// <summary>From his place to where the next one stands who is nearer to the enemy, without the width of a hero.</summary>
        private float RoomAhead(int at, FieldLayout layout)
        {
            var room = layout.Width;
            for (var i = 0; i < _seats.Length; i++)
                if (i != at && !_fight.Figures[i].IsEnemy && _fight.Figures[i].Unit.Present && _seats[i].HasPlace && _seats[i].X < _seats[at].X) room = Math.Min(room, _seats[at].X - _seats[i].X - HeroWide);
            return Math.Max(0, room);
        }

        /// <summary>Home he has his own place, whatever the sim walks him to. From there he goes to the one he strikes, as far as he leads.</summary>
        private void Stand(ref Seat seat, Figure figure, bool hasWays, float seconds, FieldLayout layout)
        {
            var bare = Bare(figure, layout);
            var (x, y) = HomeOf(seat, figure, layout);
            if (_isCleared && seat.Wing == 0 && seat.HasPlace && !IsFree(x, y, figure.Unit.Index)) (x, y) = (seat.X, seat.Y);
            var (homeX, homeY) = (x, y);
            if (seat.HasPlace && _isCleared && !hasWays) (x, y) = AroundThem(figure.Unit.Index, x, y);
            var step = seat.HasPlace ? (_hurries > 0 ? StepsBack : Glides) * seconds : float.PositiveInfinity; // the camera comes near, and he stays on the glass
            (seat.X, seat.Y) = (seat.HasPlace ? seat.X + Within(x - seat.X, step) : x, seat.HasPlace ? seat.Y + Within(y - seat.Y, step) : y);
            if (!hasWays) seat.X = Math.Min(seat.X, Math.Min(layout.Width, _right) - RoomBehind(figure)); // the camera can come near in one picture, and he with it
            seat.HasPlace = true;
            seat.IsThere = Math.Abs(seat.X - homeX) + Math.Abs(seat.Y - homeY) < 2;
            figure.StandsStill = true;
            if (hasWays)
            {
                // Her own ways lead from where she stands and waits: her run-up comes on top of it (Motion.BodyShow).
                (figure.StageX, figure.StageY) = (seat.X - (bare.X - figure.RunUp), seat.Y - bare.FeetY);
                return;
            }
            if (figure.Unit.Index == Lead && Spot(figure, bare, layout) is { } spot)
            {
                var far = seat.Goes > .5f ? Glides * 2 * seconds : float.PositiveInfinity; // the next one falls, and the blows that are left go to another
                (seat.FrontX, seat.FrontY) = (seat.FrontX + Within(spot.X - seat.FrontX, far), seat.FrontY + Within(spot.Y - seat.FrontY, far));
            }
            else if (seat.Goes == 0) (seat.FrontX, seat.FrontY) = (seat.X, seat.Y);
            (figure.StageX, figure.StageY) = (seat.X + ((seat.FrontX - seat.X) * figure.Goes) - bare.X, seat.Y + ((seat.FrontY - seat.Y) * figure.Goes) - bare.FeetY);
        }

        /// <summary>
        /// Up or down the wing he does not walk through who stands there already: first to the side of the enemy, then past him (T-264). The ring and the staff of two heroes were one heap for a third of a second.
        /// </summary>
        private (float X, float Y) AroundThem(int at, float x, float y)
        {
            ref var seat = ref _seats[at];
            for (var i = 0; i < _seats.Length; i++)
            {
                ref var other = ref _seats[i];
                if (i == at || i == Lead || !other.IsThere || _fight.Figures[i].IsEnemy || !_fight.Figures[i].Unit.Present) continue;
                var isBetween = (other.Y - seat.Y) * (y - other.Y) > 0;
                var isBeside = Math.Abs(other.Y - seat.Y) < RoomToPass;
                if (!isBetween && !isBeside) continue;
                var aside = other.X - RoomToPass;
                if (Math.Min(seat.X, x) >= aside + RoomToPass * 2) continue;
                // Level with him he keeps his distance until he is past.
                if (isBeside && !isBetween && Math.Abs(y - seat.Y) < 2) continue;
                var keeps = other.Y - (Math.Sign(y - seat.Y) * RoomToPass);
                var isFree = seat.X <= aside + (RoomToPass / 5);
                return (aside, isFree ? y : isBetween && !isBeside ? keeps : seat.Y);
            }
            return (x, y);
        }

        /// <summary>He goes out when the others have left the middle, and not through them.</summary>
        private bool IsFree(float x, float y, int but)
        {
            for (var i = 0; i < _seats.Length; i++)
                if (i != but && !_fight.Figures[i].IsEnemy && _fight.Figures[i].Unit.Present && Math.Abs(_seats[i].X - x) < RoomToPass && Math.Abs(_seats[i].Y - y) < RoomToPass) return false;
            return true;
        }

        private static float Within(float way, float most) => Math.Min(most, Math.Max(-most, way));

        private static float Smooth(float t) => t * t * (3 - (2 * t));

        private static bool IsClose(Figure figure) => figure.Unit.Config.Movement.Style is MovementStyle.Melee or MovementStyle.Dash;

        /// <summary>
        /// Who strikes from afar stands behind, and the others before them, lower: from there it is the shortest way. She who has a sheet has the column behind for herself, for her film leaps and hangs over her place.
        /// </summary>
        private void Assign()
        {
            var figures = _fight.Figures;
            int heroes = 0, hers = 0;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (figures[i].IsEnemy) continue;
                heroes++;
                if (Bodies?.Of(i) != null) hers++;
            }
            var behind = Math.Max(hers, heroes / 2);
            int before = 0, back = 0;
            // Of those who strike near, whoever reaches farthest behind him with his weapon comes last: behind he would have no room for it.
            for (var i = 0; i < _seats.Length; i++) _seats[i].IsPlaced = figures[i].IsEnemy;
            for (var turn = 0; turn < 3; turn++)
                while (true)
                {
                    var i = -1;
                    for (var k = 0; k < _seats.Length; k++)
                        if (!_seats[k].IsPlaced && (Bodies?.Of(k) != null ? 0 : IsClose(figures[k]) ? 2 : 1) == turn && (i < 0 || (turn == 2 && RoomBehind(figures[k]) < RoomBehind(figures[i])))) i = k;
                    if (i < 0) break;
                    _seats[i].IsPlaced = true;
                    ref var seat = ref _seats[i];
                    seat.IsBack = back < behind;
                    (seat.Row, seat.Rows) = seat.IsBack ? (back++, behind) : (before++, heroes - behind);
                }
        }

        /// <summary>
        /// Who steps back takes the place in the wing with which all of them together have the shortest way: then no two ways cross. As long as Arts follow each other they keep them,
        /// until somebody comes back from the enemy.
        /// </summary>
        private void StepBack(float seconds)
        {
            var isHers = Lead >= 0 && Bodies?.Of(Lead) != null;
            _quiet = Lead >= 0 && _seats[Lead].Casts ? 0 : _quiet + seconds;
            _isCleared = _quiet <= 0 || (_isCleared && _quiet <= ComeBack);
            _hurries = _isCleared ? ComeBack : Math.Max(0, _hurries - seconds);
            var wing = Lead < 0 || !_seats[Lead].Casts ? _wing : isHers ? HerWing : Wing;
            var isOther = wing != _wing;
            var isNew = isOther;
            _wing = wing;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (_fight.Figures[i].IsEnemy) continue;
                if (!_isCleared || IsOut(i)) _seats[i].Wing = 0;
                else isNew |= _seats[i].Wing == 0;
            }
            if (!isNew || !_isCleared) return;
            if (!isOther && TakesWhatIsFree()) return;
            _shortest = float.PositiveInfinity;
            Try(0, 0, 0);
        }

        /// <summary>Whoever stands in the wing stays there, and who comes home takes the place that the next one has left: so nobody walks through those who wait.</summary>
        private bool TakesWhatIsFree()
        {
            int came = -1, taken = 0;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (_fight.Figures[i].IsEnemy || IsOut(i)) continue;
                if (_seats[i].Wing > 0) taken |= 1 << (_seats[i].Wing - 1);
                else if (came >= 0) return false;
                else came = i;
            }
            if (came < 0 || Bodies?.Of(came) != null) return false;
            var best = float.PositiveInfinity;
            for (var place = 0; place < _wing.Length; place++)
            {
                if ((taken >> place & 1) != 0) continue;
                float aside = _right - _wing[place].X - _seats[came].X, up = _low - _wing[place].Up - _seats[came].Y, way = (aside * aside) + (up * up);
                if (way < best) (best, _seats[came].Wing) = (way, place + 1);
            }
            return _seats[came].Wing > 0;
        }

        /// <param name="taken">A bit for each place in the wing.</param>
        private void Try(int figure, int taken, float way)
        {
            if (way >= _shortest) return;
            while (figure < _seats.Length && (_fight.Figures[figure].IsEnemy || IsOut(figure))) figure++;
            if (figure >= _seats.Length)
            {
                _shortest = way;
                for (var i = 0; i < _seats.Length; i++) _seats[i].Wing = _seats[i].Tries;
                return;
            }
            var isHers = Bodies?.Of(figure) != null;
            for (var place = 0; place < (isHers ? 1 : _wing.Length); place++)
            {
                if ((taken >> place & 1) != 0) continue;
                float aside = _right - _wing[place].X - _seats[figure].X, up = _low - _wing[place].Up - _seats[figure].Y;
                _seats[figure].Tries = place + 1;
                Try(figure + 1, taken | 1 << place, isHers ? way : way + (aside * aside) + (up * up));
            }
            _seats[figure].Tries = 0;
        }

        /// <summary>Her film begins and ends on her place in the wing, so it stays hers also while she leads.</summary>
        private bool IsOut(int figure) => figure == Lead && _seats[figure].Casts && Bodies?.Of(figure) == null;

        private (float X, float Up)[] _wing = Wing;
        private float _shortest, _hurries;
        private float _quiet = float.PositiveInfinity;
        private bool _isCleared;

        private (float X, float Y) HomeOf(in Seat seat, Figure figure, FieldLayout layout)
        {
            if (_isCleared)
            {
                var place = seat.Wing > 0 ? _wing[seat.Wing - 1] : Alone;
                return (Math.Min(layout.Width, _right) - Math.Max(RoomBehind(figure), FromTheRight + ((place.X - FromTheRight) * Together(layout))), Math.Min(layout.BandBottom - _higher, _low) - (place.Up * Math.Min(1, layout.FieldHeight / HighEnough)));
            }
            var (x, up) = (seat.IsBack ? Back : Front)[Math.Min(1, seat.Row)];
            if (!seat.IsBack && seat.Row > 0 && _hasGiant) x -= ForAGiant; // the lower one stands under his hand
            var isHerLeap = Lead >= 0 && Bodies?.Of(Lead) != null;
            var right = Math.Min(layout.Width, _right);
            if (seat.IsBack && seat.Row > 0 && isHerLeap)
            {
                // Her enemy stands far behind, so her film plays on the line of this one: then he takes the place that she has left.
                if (Math.Abs(Bodies!.Of(Lead)!.Value.Ground - (Math.Min(layout.BandBottom - _higher, _low) - up)) < OnHerLine) (x, up) = Back[0];
                else x = BesideHerLeap;
            }
            var (atX, atY) = (right - FromTheRight - ((x - FromTheRight) * Together(layout)), Math.Min(layout.BandBottom - _higher, _low) - up);
            // She runs there with a plain attack too, on the way of her own sheet.
            var (leadX, leadY) = Lead < 0 ? (0, 0) : isHerLeap ? (Bodies!.Of(Lead)!.Value.X, Bodies.Of(Lead)!.Value.Ground) : (_seats[Lead].FrontX, _seats[Lead].FrontY);
            if (!seat.IsBack && Lead >= 0 && !(isHerLeap && _seats[Lead].Casts) && (_seats[Lead].IsBack || _seats[Lead].Row != seat.Row) && IsClose(_fight.Figures[Lead]) && Math.Abs(leadY - atY) < InHisRow)
                atX = Math.Max(atX, Math.Min(leadX + RoomOfTheLead, right - LeastFromTheRight - Math.Max(0, RoomBehind(figure) - UsualBehind)));
            return (Math.Min(atX, right - RoomBehind(figure)), atY);
        }

        /// <summary>
        /// So far he reaches behind him while he rests, with his coat and his weapon, and a little more: whoever waits is whole on the glass. In pixels of the art, as the drawings have it
        /// (WholeTests.EachOneStandsWhereHisDrawingHasRoom measures them again). Whoever is not here has less than any place leaves him.
        /// </summary>
        internal static float RoomBehind(Figure figure) => (figure.Id switch { "u01" => 70, "u02" => 77, "u03" => 124, "u04" => 90, "u05" => 58, "u07" => 92, "u08" => 83, "u10" => 83, "u14" => 59, "u15" => 60, _ => 50 } + 8) * FieldLayout.ArtPixel;

        private float Together(FieldLayout layout) => Mix(1, NearTogether, Part(((layout.Width / Math.Max(1, _right - _left)) - NearFrom) / (NearTo - NearFrom)));

        /// <summary>The right edge of the half that the enemies have: then comes the room for one, and then the party.</summary>
        private float EndOfTheirs(FieldLayout layout)
        {
            return Math.Min(layout.Width, _right) - OfTheParty;
        }

        /// <summary>
        /// One at every moment: the one whose heaviest blow falls next, of all who work on an Arts. Without an Arts it is he who began to strike first. He stays until it has fallen, and a moment longer.
        /// </summary>
        private void Choose(float seconds)
        {
            var figures = _fight.Figures;
            int next = -1;
            float soonest = float.PositiveInfinity;
            var isArts = false;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (figures[i].IsEnemy || !figures[i].Unit.Alive || !(Left(figures[i].Unit) is { } left)) continue;
                var arts = _seats[i].Casts;
                if (arts == isArts ? left >= soonest : isArts) continue;
                (next, soonest, isArts) = (i, left, arts);
            }
            // Between the blows of an Arts and between two of them nobody runs through with a plain attack: he strikes from his place.
            // After his last one, with nobody waiting, the field is free again: who strikes then has the time to go there.
            if (!isArts && Lead >= 0 && figures[Lead].Unit.Alive && _seats[Lead].Casts && (HasQueue || BattleOverlay.Climax.LastLeft(_fight, figures[Lead].Unit) != null)) next = Lead;
            if (Lead >= 0 && figures[Lead].Unit.Alive)
            {
                if (next == Lead) _leadStays = Stays;
                else if (Left(figures[Lead].Unit) is { } his)
                {
                    _leadStays = Stays;
                    var isLess = isArts && !_seats[Lead].Casts;
                    if (!isLess && !(isArts && soonest < Math.Min(his, Comes))) return;
                }
                else if ((_leadStays -= seconds) > 0) return;
            }
            if (next == Lead) return;
            if (next >= 0) _seats[next].LeadsAlone = Lead < 0 || _seats[Lead].Goes <= 0;
            (Lead, _leadStays) = (next, Stays);
        }

        /// <summary>In seconds, until the heaviest blow of his Arts, or the last one of a plain attack. Null: no blow is left that strikes an enemy.</summary>
        private float? Left(UnitState unit)
        {
            var does = unit.Action;
            var perSecond = SimInfo.TicksPerSecond * _fight.Clock.Speed;
            if (does.Phase != ActionPhase.None && IsArts(does.Slot)) return BattleOverlay.Climax.Left(_fight, unit) is { } left ? (left - _fight.Clock.Blend) / perSecond : (float?)null;
            if (does.Phase != ActionPhase.Performing || does.Target < 0 || !_fight.Figures[does.Target].IsEnemy || unit.RunningAction is not { } action || does.NextHit >= action.Hits.Length) return null;
            return (action.Hits[action.Hits.Length - 1].AtTick - (_fight.State.Tick - does.StartTick) - _fight.Clock.Blend) / perSecond;
        }

        /// <summary>Before the one he strikes, on his line and beside him: nothing of the one is hidden by the other.</summary>
        private (float X, float Y)? Spot(Figure me, in FigurePlace bare, FieldLayout layout)
        {
            if (TargetOf(me, layout) is not { } foe) return null;
            var his = _fight.Place(layout, foe);
            var edge = foe.IsGiant ? Math.Max((BodyShow.Edge * his.Width / 2) + FromTheEdge, ((his.Width * Painted) + (bare.Width * Beyond)) / 2) : Drawn(foe).Right + (bare.Width * Stands) + ABlow;
            me.KeepsOff = foe.IsGiant ? 30 : Math.Max(0, edge - 40 - (BodyShow.Edge * his.Width / 2));
            var most = Math.Min(layout.Width, _right) - FromTheRight - ((Front[1].X - ForAGiant - FromTheRight - 60) * Together(layout)) - (bare.Width * RoomForOne);
            return (Math.Min(Math.Max(most, _left + bare.Width), his.X + edge), Math.Min(_low, his.FeetY + BeforeHisFeet));
        }

        /// <summary>
        /// He shows how he gathers his strength, and holds it: while the clock stands for a cut-in, while he walks in the sim, and while he waits for his turn. His Arts goes on from there.
        /// </summary>
        private static void Pose(ref Seat seat, Figure figure)
        {
            if (!seat.Casts) figure.Poised = null;
            else figure.Poised = (Poses.Of(seat.Level, 0), Gathers * Part(seat.Since / GathersFor));
        }

        private void Begin(int at)
        {
            ref var seat = ref _seats[at];
            (seat.Casts, seat.Since, seat.Number) = (true, 0, ++_newest);
        }

        /// <summary>Where he would be drawn without all of this.</summary>
        private FigurePlace Bare(Figure figure, FieldLayout layout)
        {
            var (x, y, front) = (figure.StageX, figure.StageY, figure.Front);
            (figure.StageX, figure.StageY, figure.Front) = (0, 0, 0);
            var place = _fight.Place(layout, figure);
            (figure.StageX, figure.StageY, figure.Front) = (x, y, front);
            return place;
        }

        /// <summary>
        /// Two enemies never stand before each other, and none of them in the half of the party (T-264). He goes up or down the field, or aside, no further than he must.
        /// </summary>
        private (float X, float Y) ApartFromAll(int at, FieldLayout layout)
        {
            ref var seat = ref _seats[at];
            var figure = _fight.Figures[at];
            if (!figure.Unit.Alive || !figure.Unit.Present) return default;
            var me = Bare(figure, layout);
            float x = me.X, y = me.FeetY;
            if (Costs(0, 0, at, x, y, me, layout) <= ((seat.AsideX, seat.AsideY) == (0, 0) ? OverAnother : FreeAgain)) (seat.AsideX, seat.AsideY) = (0, 0);
            else if ((seat.AsideX, seat.AsideY) == (0, 0) || Costs(seat.AsideX, seat.AsideY, at, x, y, me, layout) > OverAnother)
            {
                var best = float.PositiveInfinity;
                const int back = -1; // to his own side
                for (var column = -4; column <= 6; column++)
                    for (var row = -6; row <= 8; row++)
                    {
                        float aside = column * StepAside * back, down = row * StepDown;
                        if (y + down < layout.BandTop || y + down > Math.Max(y, layout.BandBottom + Before)) continue;
                        var costs = (Costs(aside, down, at, x, y, me, layout) * 5_000) + Math.Abs(aside) + (Math.Abs(down) * .8f);
                        if (costs < best) (best, seat.AsideX, seat.AsideY) = (costs, aside, down);
                    }
            }
            var (low, high) = Reach(figure, me, layout);
            return (Math.Max(low, Math.Min(high, x + seat.AsideX)) - Sims(figure, layout), Math.Min(_low, y + seat.AsideY) - me.FeetY);
        }

        /// <summary>How much of the smaller one is hidden when he stands so far aside: behind a friend, or before a boss.</summary>
        private float Costs(float aside, float down, int at, float fromX, float fromY, in FigurePlace me, FieldLayout layout)
        {
            var (low, high) = Reach(_fight.Figures[at], me, layout);
            float x = Math.Max(low, Math.Min(high, fromX + aside)), y = Math.Min(_low, fromY + down);
            var most = 0f;
            for (var i = 0; i < _seats.Length; i++)
            {
                var other = _fight.Figures[i];
                if (i == at || !other.IsEnemy || !other.Unit.Alive || !other.Unit.Present) continue;
                if (other.IsGiant) most = Math.Max(most, Covers(x, y, me, _fight.Place(layout, other)));
                else if (i < at)
                {
                    var (hisX, hisY) = HeStands(other, layout);
                    most = Math.Max(most, Overlap(_fight.Figures[at], x, y, other, hisX, hisY));
                }
            }
            return most;
        }

        /// <summary>A hard blow pushes the camera nearer by so much in one picture, after all have their places.</summary>
        private const float AtTheEdge = 24;

        /// <summary>So far he may be drawn to both sides. An enemy keeps the glass that his blows need (<see cref="Body.Needs"/>), and of the field only what the camera shows now.</summary>
        private (float Low, float High) Reach(Figure figure, in FigurePlace place, FieldLayout layout)
        {
            var half = place.Width / 2;
            var (low, high) = figure.Body.Needs is var (back, front) && back + front > 0 ? (Math.Max(0, _left + AtTheEdge) + (back * FieldLayout.ArtPixel), Math.Min(layout.Width, _right - AtTheEdge) - (front * FieldLayout.ArtPixel)) : (_left + half, _right - half);
            return (low, Math.Max(low, Math.Min(high, EndOfTheirs(layout) - Drawn(figure).Right)));
        }

        /// <summary>Where the sim has him, also when that is so near to the edge that he is drawn further in.</summary>
        private float Sims(Figure figure, FieldLayout layout) => layout.Place(figure.ColumnAt(_fight.Clock.Blend), 0, true, default, 0, figure.RunUp).X;

        /// <summary>How much of the smaller one lies over the other, by what is drawn of them while they stand: a hound is long and low.</summary>
        private static float Overlap(Figure me, float x, float y, Figure other, float hisX, float hisY)
        {
            var ((back, front, high), (hisBack, hisFront, hisHigh)) = (Armed(me), Armed(other));
            float across = Math.Min(x + front, hisX + hisFront) - Math.Max(x - back, hisX - hisBack), down = Math.Min(y, hisY) - Math.Max(y - high, hisY - hisHigh);
            return Part(across / Math.Min(back + front, hisBack + hisFront)) * Part(down / Math.Min(high, hisHigh));
        }

        /// <summary>With his weapon and his wings, which nobody has measured: so much more than the body.</summary>
        private static (float Left, float Right, float High) Armed(Figure figure)
        {
            var (left, right, high) = Drawn(figure);
            return (left * WithWeapon, right * WithWeapon, high * WithWeapon);
        }

        private const float WithWeapon = 1.2f;

        /// <summary>To the left of his feet, to the right, and up.</summary>
        internal static (float Left, float Right, float High) Drawn(Figure figure)
        {
            if (figure.IsEnemy && EnemyFigures.BodyOf(figure.Id) is { } body)
            {
                var (back, front) = EnemyFigures.EdgesOf(body, EnemyPose.Stand);
                return (back * FieldLayout.ArtPixel, front * FieldLayout.ArtPixel, EnemyFigures.RowsOf(body) * FieldLayout.ArtPixel);
            }
            var high = figure.Body.Rows * FieldLayout.ArtPixel;
            return (high * .31f, high * .31f, high);
        }

        private (float X, float Y) HeStands(Figure other, FieldLayout layout)
        {
            var place = _fight.Place(layout, other);
            return (place.X, place.FeetY);
        }

        private float _higher;
        private bool _hasGiant;
        private float _left, _right, _low; // what of the field is seen now

        /// <summary>How much of the one he strikes he would stand before: who is struck is half of the picture.</summary>
        private static float Covers(float x, float y, in FigurePlace me, in FigurePlace foe)
        {
            var across = Part((((me.Width + foe.Width) / 2) - Math.Abs(x - foe.X)) / Math.Min(me.Width, foe.Width));
            return Math.Max(0, (across * Part((Math.Min(y, foe.FeetY) - Math.Max(y - me.Height, foe.HeadY)) / Math.Min(me.Height, foe.Height))) - Hidden);
        }

        private Figure? TargetOf(Figure me, FieldLayout layout)
        {
            if (me.Unit.Action.Phase != ActionPhase.None && me.Unit.Action.Target >= 0 && _fight.Figures[me.Unit.Action.Target] is { IsEnemy: true } meant) return meant;
            Figure? near = null;
            var far = float.PositiveInfinity;
            var x = Bare(me, layout).X;
            for (var i = 0; i < _fight.Figures.Count; i++)
            {
                var other = _fight.Figures[i];
                if (!other.IsEnemy || !other.Unit.Alive || !other.Unit.Present) continue;
                var away = Math.Abs(_fight.Place(layout, other).X - x);
                if (away < far) (near, far) = (other, away);
            }
            return near;
        }

        private struct Seat
        {
            public bool IsCalled, Casts, HasPlace, IsBack, IsPlaced, LeadsAlone, IsThere;
            public ActionSlot Level;
            public int Number, Order, Row, Rows;

            /// <summary>Of <see cref="Casting.Wing"/>, from 1. 0: none.</summary>
            public int Wing, Tries;

            public float Since, X, Y, Up, FrontX, FrontY, Goes, Hops, Shade, Stood, AsideX, AsideY, Held;
        }
    }
}
