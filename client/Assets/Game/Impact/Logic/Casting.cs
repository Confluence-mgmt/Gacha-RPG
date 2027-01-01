using System;
using Game.BattleView;
using Game.Motion;
using Game.Sim;
using static Game.Impact.ImpactRows;
using ActionSlot = Game.Sim.ActionSlot;

namespace Game.Impact
{
    /// <summary>
    /// Who stands where in the picture (T-258). In the sim everybody at arm's length stands on nearly one spot, a third of him inside a boss. So here whoever works on an Arts steps out of the crowd: before the
    /// boss and before all who only wait, on a place of his own. And whoever waits behind a boss waits beside him. Only where they are drawn: the sim never hears of it.
    /// </summary>
    internal sealed class Casting
    {
        /// <summary>The boss may hide this part of somebody, and another one who works on his Arts as well.</summary>
        public const float Hidden = .15f;

        /// <summary>So far apart are two who work on an Arts, in units of the canvas.</summary>
        public const float Apart = 120;

        // In seconds on a real clock, for the clock of the fight stands while a cut-in runs: out in a dash, and home a little slower. Then he goes a little too far and comes back: that is the landing.
        private const float Dash = .13f, Home = .28f, Lands = .1f;
        private const float TooFar = 10;

        /// <summary>He gathers his strength as far as this picture of his Arts, and holds it until he may begin. In ticks, and how long he takes.</summary>
        private const float Gathers = 5, GathersFor = .2f;

        /// <summary>Above all who wait, and below all light that lies over the field (EffectPainter, FieldPainter).</summary>
        public const int FirstOrder = 12_000;
        private const int Rows = 200;

        /// <summary>Whoever is done goes home before those who wait, and behind all who work.</summary>
        private const int GoesHome = FirstOrder - 40;

        /// <summary>He strikes from so far before the edge of the one he strikes, and the next column of places is so much further back.</summary>
        private const float Beyond = .7f, FromTheEdge = 30, Column = 150, Row = 20;
        private const int Nearer = 5;

        /// <summary>And so far before everybody else there is still ground to stand on.</summary>
        private const float Before = 40;

        /// <summary>So long he stays at least where he is before he steps aside, in seconds.</summary>
        private const float Rests = .25f;

        /// <summary>Found with CastingTests, with the ways of T-259. A stroke carries the drawing so far towards the enemy, and back: that much of the lane is his as well.</summary>
        private const float Lunges = 90;

        /// <summary>And so far over his place he may be: some float, and some hop.</summary>
        private const float Rises = 60;

        /// <summary>So much of two bodies may lie over each other and costs nothing.</summary>
        private const float Spare = .03f;

        // So much of a boss's width is painted, and as near to him one who waits beside him may go a second.
        private const float Painted = .9f, Glides = 900, GlidesOfThem = 700;

        /// <summary>
        /// A giant walks into the party in the sim, and half the glass is he. In the picture he stays on his side, where the film has him (SheetCamera.GiantFromTheMiddle), and the party has the other half.
        /// Whoever strikes him at arm's length goes along, from so far away on.
        /// </summary>
        private const float GoesAlong = 420;

        /// <summary>Two who wait stand so far apart that no more than this of the smaller one is hidden. Whoever moved for another one stays there until he is free by himself, and a little more.</summary>
        private const float OverAnother = .2f, FreeAgain = .05f;
        private const float StepAside = 50, StepDown = 40;

        /// <summary>Half of a drawing with its weapon, beside half of the body, and how far the feet stay from the lower edge of what is seen.</summary>
        private const float WithHisWeapon = 1f, AboveTheEdge = 24;

        private readonly Fight _fight;
        private readonly Seat[] _seats;
        private int _newest;

        public Casting(Fight fight)
        {
            _fight = fight;
            _seats = new Seat[fight.Figures.Count];
        }

        /// <summary>Whoever has a score sheet has ways of his own (Motion): he is only lifted before the others.</summary>
        public BodyShow? Bodies { get; set; }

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
            Lowest = -1;
            foreach (var figure in _fight.Figures) (figure.StageX, figure.StageY, figure.Front, figure.Poised) = (0, 0, 0, null);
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
                else if (!casts && seat.Casts) (seat.Casts, seat.Since, seat.FromX, seat.FromY, seat.HasPlace) = (false, 0, figures[i].StageX, figures[i].StageY, false);
                seat.Since += seconds;
            }
            (_left, _right, _low) = (_fight.Gate.View.InField(0, 0).X, _fight.Gate.View.InField(layout.Width, 0).X, _fight.Gate.View.InField(0, layout.FieldHeight).Y - AboveTheEdge);
            for (var i = 0; i < _seats.Length; i++)
            {
                var figure = figures[i];
                if (!figure.IsEnemy || !figure.IsGiant || !figure.Unit.Present) continue;
                figure.StageX = Math.Min(0, (layout.Width / 2) + SheetCamera.GiantFromTheMiddle - Bare(figure, layout).X);
            }
            // The enemies first: a hero who waits makes room for them.
            for (var i = 0; i < _seats.Length; i++)
            {
                var figure = figures[i];
                if (!figure.IsEnemy || figure.IsGiant || !figure.Unit.Present || !figure.Unit.Alive) continue;
                ref var seat = ref _seats[i];
                var isNew = !seat.HasPlace;
                seat.HasPlace = true;
                var (x, y) = ApartFromAll(i, default, layout);
                var step = isNew ? float.PositiveInfinity : GlidesOfThem * seconds;
                figure.StageX += Math.Min(step, Math.Max(-step, x - figure.StageX));
                figure.StageY += Math.Min(step, Math.Max(-step, y - figure.StageY));
            }
            Lowest = -1;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (figures[i].IsEnemy) continue;
                ref var seat = ref _seats[i];
                var figure = figures[i];
                var hasWays = Bodies?.Of(i) != null;
                if (seat.Casts && seat.HasPlace && !hasWays && seat.Since > Rests && IsInTheWay(seat, i, layout))
                    (seat.HasPlace, seat.IsOnHisWay, seat.Since, seat.FromX, seat.FromY) = (false, true, 0, figure.StageX, figure.StageY);
                if (seat.Casts && seat.HasPlace && !hasWays && seat.Since > Settles && !seat.HasMoved && FindsRoom(seat, i, layout))
                    (seat.HasPlace, seat.HasMoved, seat.IsOnHisWay, seat.Since, seat.FromX, seat.FromY) = (false, true, true, 0, figure.StageX, figure.StageY);
                if (seat.Casts && !seat.HasPlace && !hasWays) Choose(ref seat, i, layout);
                // Among themselves whoever stands lower is nearer, as everywhere on the field.
                if (seat.Casts) seat.Order = FirstOrder + ((int)(Part(((hasWays ? Bodies!.Of(i)!.Value.Ground : seat.Y) - layout.BandTop) / (layout.BandBottom - layout.BandTop)) * Rows) * 10) + i;
                figure.Front = seat.Casts ? seat.Order : seat.IsOnHisWay && seat.Since < Home ? GoesHome + i : 0;
                if (seat.Casts && (Lowest < 0 || figure.Front < Lowest)) Lowest = figure.Front;
                if (hasWays) continue;
                Pose(ref seat, figure);
                var (x, y) = seat.Casts ? (seat.X, seat.Y) : ApartFromAll(i, Beside(i, layout), layout);
                if (!seat.IsOnHisWay)
                {
                    // He waits. What a boss needs for himself he leaves him, step by step.
                    var step = Glides * seconds;
                    figure.StageX += Math.Min(step, Math.Max(-step, x - figure.StageX));
                    figure.StageY += Math.Min(step, Math.Max(-step, y - figure.StageY));
                    continue;
                }
                var place = Bare(figure, layout);
                if (seat.Casts) (x, y) = (x - place.X, y - place.FeetY); // on his spot, wherever the sim walks him meanwhile
                var (goes, lands) = (seat.Casts ? Dash : Home, Part((seat.Since - (seat.Casts ? Dash : Home)) / Lands));
                var share = Ease(Part(seat.Since / goes));
                var over = seat.Since > goes && lands < 1 ? (float)Math.Sin(lands * Math.PI) * TooFar * Math.Sign(x - seat.FromX) * Part(Math.Abs(x - seat.FromX) / 60) : 0;
                (figure.StageX, figure.StageY) = (seat.FromX + ((x - seat.FromX) * share) + over, seat.FromY + ((y - seat.FromY) * share));
                // Wherever the camera goes meanwhile, he stays on the glass with it.
                var half = place.Width * .2f; // an arm and his weapon may go over the edge for a moment: pushed further in he would stand before another one
                figure.StageX = Math.Max(_left + half - place.X, Math.Min(_right - half - place.X, figure.StageX));
                figure.StageY = Math.Min(_low - place.FeetY, figure.StageY);
                if (!seat.Casts && lands >= 1) seat.IsOnHisWay = false;
            }

            static float Ease(float t) => 1 - ((1 - t) * (1 - t) * (1 - t));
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
            (seat.Casts, seat.Since, seat.HasPlace, seat.HasMoved, seat.IsOnHisWay, seat.Number) = (true, 0, false, false, true, ++_newest);
            (seat.FromX, seat.FromY) = (_fight.Figures[at].StageX, _fight.Figures[at].StageY);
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

        /// <summary>Whoever waits near a boss waits at his side.</summary>
        private (float X, float Y) Beside(int at, FieldLayout layout)
        {
            var figures = _fight.Figures;
            if (!figures[at].Unit.Alive) return default;
            var place = Bare(figures[at], layout);
            var most = 0f;
            var isClose = figures[at].Unit.Config.Movement.Style is MovementStyle.Melee or MovementStyle.Dash;
            for (var i = 0; i < figures.Count; i++)
            {
                if (!figures[i].IsEnemy || !figures[i].IsGiant || !figures[i].Unit.Present || !figures[i].Unit.Alive) continue;
                var boss = _fight.Place(layout, figures[i]);
                float stood = boss.X - figures[i].StageX, half = boss.Width * Painted / 2, free = half + (place.Width / 2) - (Hidden * place.Width);
                if (isClose) most = figures[i].StageX * Part(1 - ((Math.Abs(place.X - stood) - half) / GoesAlong));
                // In the sim some run through him. Here he has his half of the glass and they have theirs, and all of them look at him.
                most += Math.Max(0, free - (place.X + most - boss.X));
            }
            var edge = layout.Width - (place.Width / 2);
            return (most == 0 ? 0 : Math.Max((place.Width / 2) - place.X, Math.Min(edge - place.X, most)), 0);
        }

        /// <summary>
        /// Two enemies, and two of us who wait, never stand before each other, and nobody stands half beyond the edge while the camera is near (T-264). He goes up or down the field, or aside, no further than he must.
        /// </summary>
        /// <param name="from">So far from his place in the sim he stands already, beside a boss.</param>
        private (float X, float Y) ApartFromAll(int at, (float X, float Y) from, FieldLayout layout)
        {
            ref var seat = ref _seats[at];
            var figure = _fight.Figures[at];
            if (!figure.Unit.Alive || !figure.Unit.Present) return from;
            var me = Bare(figure, layout);
            float x = me.X + from.X, y = me.FeetY + from.Y;
            if (Costs(0, 0, at, x, y, me, layout) <= ((seat.AsideX, seat.AsideY) == (0, 0) ? OverAnother : FreeAgain)) (seat.AsideX, seat.AsideY) = (0, 0);
            else if ((seat.AsideX, seat.AsideY) == (0, 0) || Costs(seat.AsideX, seat.AsideY, at, x, y, me, layout) > OverAnother)
            {
                var best = float.PositiveInfinity;
                var back = figure.IsEnemy ? -1 : 1; // each to his own side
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
            return (Math.Max(low, Math.Min(high, x + seat.AsideX)) - (figure.IsEnemy ? Sims(figure, layout) : me.X), Math.Min(_low, y + seat.AsideY) - me.FeetY);
        }

        /// <summary>How much of the smaller one is hidden when he stands so far aside: behind a friend who waits or works, or before a boss.</summary>
        private float Costs(float aside, float down, int at, float fromX, float fromY, in FigurePlace me, FieldLayout layout)
        {
            var (low, high) = Reach(_fight.Figures[at], me, layout);
            float x = Math.Max(low, Math.Min(high, fromX + aside)), y = Math.Min(_low, fromY + down);
            var most = 0f;
            var isEnemy = _fight.Figures[at].IsEnemy;
            for (var i = 0; i < _seats.Length; i++)
            {
                var other = _fight.Figures[i];
                if (i == at || !other.Unit.Alive || !other.Unit.Present) continue;
                if (other.IsEnemy)
                {
                    if (other.IsGiant) most = Math.Max(most, Covers(x, y, me, _fight.Place(layout, other)));
                    else if (!isEnemy || i < at)
                    {
                        var (hisX, hisY) = HeStands(other, layout);
                        most = Math.Max(most, Overlap(_fight.Figures[at], x, y, other, hisX, hisY));
                    }
                    continue;
                }
                if (isEnemy) continue;
                // Of two who wait the later one makes room, or both would go. Who works is there already.
                if (!_seats[i].Casts && i > at && Bodies?.Of(i) == null) continue;
                var place = _seats[i].Casts && _seats[i].HasPlace ? (_seats[i].X, _seats[i].Y) : Bodies?.Of(i) is { } shot ? (shot.HomeX, shot.Ground) : HeStands(other, layout);
                most = Math.Max(most, Shares(me, x, y, other, place.Item1, place.Item2, 0));
            }
            return most;
        }

        /// <summary>So far he may be drawn to both sides. An enemy keeps the glass that his blows need (<see cref="Body.Needs"/>), whatever the camera does.</summary>
        private (float Low, float High) Reach(Figure figure, in FigurePlace place, FieldLayout layout)
        {
            if (figure.Body.Needs is var (back, front) && back + front > 0) return (back * FieldLayout.ArtPixel, layout.Width - (front * FieldLayout.ArtPixel));
            var half = place.Width / 2 * WithHisWeapon;
            return (_left + half, _right - half);
        }

        /// <summary>Where the sim has him, also when that is so near to the edge that he is drawn further in.</summary>
        private float Sims(Figure figure, FieldLayout layout) => layout.Place(figure.ColumnAt(_fight.Clock.Blend), 0, true, default, 0, figure.RunUp).X;

        /// <summary>How much of the smaller one lies over the other, by what is drawn of them while they stand: a hound is long and low.</summary>
        private static float Overlap(Figure me, float x, float y, Figure other, float hisX, float hisY)
        {
            var ((back, front, high), (hisBack, hisFront, hisHigh)) = (Drawn(me), Drawn(other));
            float across = Math.Min(x + front, hisX + hisFront) - Math.Max(x - back, hisX - hisBack), down = Math.Min(y, hisY) - Math.Max(y - high, hisY - hisHigh);
            return Part(across / Math.Min(back + front, hisBack + hisFront)) * Part(down / Math.Min(high, hisHigh));
        }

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

        private float _left, _right, _low; // what of the field is seen now

        /// <summary>The camera came near, or a friend came home, and now another one stands before him or he before that one. Then he goes, but only to where it is clearly better.</summary>
        private bool FindsRoom(Seat seat, int at, FieldLayout layout)
        {
            var (x, y) = Seen(at, seat.X, seat.Y, layout);
            var now = Stacks(at, x, y, layout);
            if (now <= OverAnother) return false;
            var had = Stacks(at, x, y, layout, true);
            Choose(ref seat, at, layout);
            return Stacks(at, seat.X, seat.Y, layout, true) < had - Better;
        }

        /// <summary>How much of the smaller one is hidden between him and another one who works on an Arts beside him, without the ways that any of them goes.</summary>
        /// <param name="withHer">She who has a score sheet counts too, where she is now.</param>
        private float Stacks(int at, float x, float y, FieldLayout layout, bool withHer = false)
        {
            var me = Bare(_fight.Figures[at], layout);
            var most = 0f;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (i == at || !_seats[i].Casts || (!_seats[i].HasPlace && Bodies?.Of(i) == null) || !_fight.Figures[i].Unit.Alive) continue;
                var shot = Bodies?.Of(i);
                if (shot != null && !withHer) continue;
                var (hisX, hisY) = shot is { } her ? (her.X, her.Ground) : Seen(i, _seats[i].X, _seats[i].Y, layout);
                most = Math.Max(most, Shares(me, x, y, _fight.Figures[i], hisX, hisY, 0));
            }
            return most;
        }

        /// <summary>A place on the field, as far as the camera lets him have it.</summary>
        private (float X, float Y) Seen(int at, float x, float y, FieldLayout layout)
        {
            var half = Bare(_fight.Figures[at], layout).Width / 2 * WithHisWeapon;
            return (Math.Max(_left + half, Math.Min(_right - half, x)), Math.Min(_low, y));
        }

        private const float Settles = .6f, Better = .15f;

        /// <summary>The free place nearest to where he stands: one of two columns before the enemy he strikes. Whoever strikes from afar keeps his distance.</summary>
        private void Choose(ref Seat seat, int at, FieldLayout layout)
        {
            var figures = _fight.Figures;
            var me = figures[at];
            var bare = Bare(me, layout);
            seat.HasPlace = true;
            var foe = TargetOf(me, layout);
            if (foe == null)
            {
                (seat.X, seat.Y) = (bare.X, bare.FeetY);
                return;
            }
            var his = _fight.Place(layout, foe);
            var side = foe.IsGiant || bare.X >= his.X ? 1 : -1;
            var edge = his.X + (side * Math.Max((BodyShow.Edge * his.Width / 2) + FromTheEdge, ((his.Width * Painted) + (bare.Width * Beyond)) / 2));
            var isClose = me.Unit.Config.Movement.Style is MovementStyle.Melee or MovementStyle.Dash;
            float best = float.PositiveInfinity, half = bare.Width / 2 * WithHisWeapon, low = _left + half, high = _right - half;
            // At the edge of the glass there is no room behind the first column: then sooner before the one he strikes than before a friend.
            for (var column = foe.IsGiant ? 0 : -Nearer; column < 7; column++)
                for (var y = layout.BandTop; y <= Math.Min(_low, layout.BandBottom + Before); y += Row)
                {
                    var x = Math.Min(high, Math.Max(low, edge + (side * column * Column / 2)));
                    var wanted = isClose ? edge : Math.Max(edge, bare.X);
                    var costs = (Math.Abs(x - wanted) * (isClose ? 1 : .6f)) + (Math.Abs(y - bare.FeetY) * .5f) + (Crowds(at, x, y, bare, edge, his, foe.IsGiant, layout) * 20_000) + (Covers(x, y, bare, his) * 6_000);
                    if (costs < best) (best, seat.X, seat.Y) = (costs, x, y);
                }
        }

        /// <summary>How much of a place others take who work on an Arts. She who has a score sheet has hers at the feet of the enemy, and may come at any time.</summary>
        private float Crowds(int at, float x, float y, in FigurePlace me, float edge, in FigurePlace foe, bool isGiant, FieldLayout layout)
        {
            var most = 0f;
            for (var i = 0; i < _seats.Length; i++)
            {
                if (i == at || _fight.Figures[i].IsEnemy || !_fight.Figures[i].Unit.Alive) continue;
                if (Bodies?.Of(i) is { } shot)
                {
                    if (_seats[i].Casts) Takes(i, shot.X, shot.Ground, me); // where she is now, and in the air
                    if (_seats[i].Casts) Takes(i, shot.X, shot.Y, me);
                    // She begins where she waits, and then runs along the lane of the enemy: wherever somebody stands in it, he stands before her for a moment.
                    var home = Bare(_fight.Figures[i], layout);
                    Takes(i, home.X + _fight.Figures[i].RunUp, home.FeetY, me);
                    Takes(i, Math.Min(Math.Max(home.X, edge), Math.Max(Math.Min(home.X, edge), x)), isGiant ? foe.FeetY + BodyShow.BeforeItsFeet : home.FeetY, me);
                }
                else if (_seats[i].Casts && _seats[i].HasPlace)
                {
                    var (hisX, hisY) = Seen(i, _seats[i].X, _seats[i].Y, layout);
                    Takes(i, hisX, hisY, me);
                }
            }
            return most;

            void Takes(int i, float hisX, float hisY, in FigurePlace me)
            {
                var between = Math.Max(0, Math.Abs(hisX - x) - Lunges);
                most = Math.Max(most, Shares(me, x, y, _fight.Figures[i], hisX, hisY, Lunges) - Spare);
                if ((between * between) + ((hisY - y) * (hisY - y)) < Apart * Apart) most = Math.Max(most, 1);
            }
        }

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

        /// <summary>She who runs her own ways is right there and works on her Arts. Then he steps aside once, and she goes on.</summary>
        private bool IsInTheWay(in Seat seat, int at, FieldLayout layout)
        {
            if (Bodies == null) return false;
            var me = Bare(_fight.Figures[at], layout);
            for (var i = 0; i < _seats.Length; i++)
                if (i != at && _seats[i].Casts && Bodies.Of(i) is { } shot && Math.Max(Shares(me, seat.X, seat.Y, _fight.Figures[i], shot.X, shot.Ground, 0), Shares(me, seat.X, seat.Y, _fight.Figures[i], shot.X, shot.Y, 0)) > Hidden * .8f) return true;
            return false;
        }

        /// <summary>How much of the smaller one of two lies over the other, 0 to 1, or before him when his drawing is so much further aside than his place.</summary>
        private static float Shares(in FigurePlace me, float x, float y, Figure other, float hisX, float hisY, float aside)
        {
            var high = other.Body.Rows * FieldLayout.ArtPixel;
            var across = Part(1 - (Math.Max(0, Math.Abs(hisX - x) - aside) / ((high * .62f / 2) + (me.Width / 2))));
            var rises = aside > 0 ? Rises : 0;
            return across * Part((Math.Min(y, hisY) - Math.Max(y - me.Height, hisY - high) + rises) / Math.Min(me.Height, high));
        }

        private struct Seat
        {
            public bool IsCalled, Casts, HasPlace, HasMoved, IsOnHisWay;
            public ActionSlot Level;
            public int Number, Order;
            public float Since, X, Y, FromX, FromY, AsideX, AsideY;
        }
    }
}
