using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;

namespace Game.BattleOverlay
{
    public enum NumberKind
    {
        /// <summary>What an enemy lost.</summary>
        Dealt,
        /// <summary>What one of the party lost.</summary>
        Taken,
        Healed,
        Missed,
        /// <summary>All that one Arts did, once at its end.</summary>
        Total,
    }

    /// <summary>
    /// The numbers over the field: one for each hit, and never more than eight (R59). Only when all eight are there, or when there is no place for one more, a hit goes into another number at the same
    /// target. The digits come one after another and the last one lands the heaviest. What a hit was is said by size, signs and words, not by color alone. All times are those of the fight, so they stand still with it.
    /// </summary>
    public sealed class Numbers
    {
        public const int Most = 8;

        /// <summary>From the first digit to the last.</summary>
        public const float ComesTicks = 0.3f * SimInfo.TicksPerSecond;

        /// <summary>A number that grew for so long is done: the next hit takes its place and does not go into it. Otherwise a boss would have one for the whole fight.</summary>
        public const float LongestTicks = 30;

        private const float StaysTicks = 30, TotalTicks = 42, SumReadTicks = 24, PopTicks = 5, GoesTicks = 4, Rises = 1.6f, Falls = 0.7f, Moves = 24, Pops = .34f, SumPops = .14f, Lands = .12f, LandTicks = 2.5f;
        private const float Wide = 460, High = 150, SignSize = 44, GreatRow = 54, TotalOver = 150, OverHead = 8, RowAir = 14, Step = 16, SignAir = 5;

        /// <summary>So far from its target a number still is his.</summary>
        private const float ReachAside = 210, ReachUp = 230, ReachDown = 210;

        /// <summary>The column of an enemy ends here: further down a number stands on the bare ground.</summary>
        private const float ColumnDown = 150;

        /// <summary>The middle of a number is at least so far from the sides of the glass, or the last digit would land against the edge.</summary>
        private const float FromEdge = Wide / 2 - 90;

        /// <summary>
        /// The sum of an Arts is at least this part of the field wide, and that of a whole life half as much again: what hits hard is large (T-275). Never more than so many times its letters: two digits would
        /// become a wall.
        /// </summary>
        public const float SumWide = 1 / 3f;

        /// <summary>A tablet is wider, but who fights there is as large as on a phone, and so is what he does.</summary>
        private const float Phone = 1080;
        private const float SumWider = 1.5f, SumLeast = 1.3f, SumMost = 3.3f;

        /// <summary>So far from its place a sum may stand to leave every face free. There is always room in the sky.</summary>
        private const float SumAside = 540, SumUp = 620, SumDown = 260;

        /// <summary>What a sum tries when it comes: so much of its size, with so much air around the faces.</summary>
        private static readonly (float Size, float Air)[] Rooms = { (1, 60), (1, 0), (.9f, 0), (.8f, 0), (.7f, 0), (.6f, 0), (.5f, 0) };

        /// <summary>How high capitals are, in parts of the size of their letters.</summary>
        private const float Capital = .74f;
        private const string Letters = "0123456789,-+!";

        private readonly Number[] _all = new Number[Most];
        private readonly Box[] _bodies = new Box[16];
        private int _bodyCount;
        private readonly Dictionary<int, (long All, long Great, long Super)> _arts = new Dictionary<int, (long, long, long)>();
        private readonly Fight _fight;
        private readonly string _miss, _weak, _resisted, _noEffect, _critical, _superCritical;
        private readonly Func<string, string, float> _width;
        private readonly (float Big, float Small)[] _wide = new (float, float)[128];
        private Look _look = null!;
        private int _born;
        private bool _isFitted;

        internal Numbers(Fight fight, FightWords words, Func<string, string, float> width)
        {
            _fight = fight;
            _width = width;
            (_miss, _weak, _resisted, _noEffect) = (words[TextIds.Miss], words[TextIds.Weak], words[TextIds.Resisted], words[TextIds.NoEffect]);
            (_critical, _superCritical) = (words[TextIds.Critical], words[TextIds.SuperCritical]);
            for (var i = 0; i < Most; i++) _all[i] = new Number();
            foreach (var letter in Letters)
                _wide[letter] = (width(letter.ToString(), "hit"), width(letter.ToString(), "hitSmall"));
        }

        /// <summary>Puts them on this sheet, also those that stand there already. Until the first one they are only counted.</summary>
        internal void Fit(Sheet sheet)
        {
            _look = sheet.Look;
            for (var i = 0; i < Most; i++)
            {
                _all[i].Fit(sheet.Add("Hits/" + (i + 1), new Box(0, 0, Wide, High)));
                if (_all[i].IsOn) Paint(_all[i]);
                if (_all[i].Kind == NumberKind.Total) _all[i].Berth.Leave(); // another glass: where it stood is another place now
            }
            _isFitted = true;
        }

        /// <summary>For tests: what stands there now, from the oldest on.</summary>
        public IEnumerable<(NumberKind Kind, int Target, long Sum, HitFlags Flags, Group Group)> Shown
        {
            get
            {
                var list = new List<Number>(_all);
                list.Sort((a, b) => a.Order.CompareTo(b.Order));
                foreach (var n in list)
                    if (n.IsOn) yield return (n.Kind, n.Target, n.Sum, n.Flags, n.Group);
            }
        }

        /// <summary>One of them can be read now.</summary>
        internal bool Any => Array.Exists(_all, n => n.IsOn);

        /// <summary>After each tick of the sim.</summary>
        internal void Read(double now)
        {
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++) Hear(events[i], now);
        }

        /// <summary>One of them. By itself for tests, which make the blows that the dice seldom give.</summary>
        internal void Hear(in BattleEvent e, double now)
        {
            switch (e.Type)
            {
                case BattleEventType.ActionStarted:
                    if (e.Source >= 0 && !_fight.Figures[e.Source].IsEnemy && e.Kind >= (int)ActionSlot.Arts && e.Kind <= (int)ActionSlot.SuperArts) _arts[e.ActionSerial] = default;
                    break;
                case BattleEventType.ActionFinished:
                case BattleEventType.ActionCancelled:
                    if (!_arts.TryGetValue(e.ActionSerial, out var total)) break;
                    _arts.Remove(e.ActionSerial);
                    if (total.All <= 0) break;
                    // The sum has its last great hit in it: one number says it. It is called critical only when half of it was, and super critical the same way: one scratch among ten blows is no word for all.
                    var flags = total.Super * 2 >= total.All ? HitFlags.Critical | HitFlags.SuperCritical : total.Great * 2 >= total.All ? HitFlags.Critical : HitFlags.None;
                    foreach (var n in _all)
                    {
                        // And all its other hits that can have been read by now: they are in it too.
                        if (n.IsOn && n.Kind == NumberKind.Dealt && n.Action == e.ActionSerial && now - n.Last >= ComesTicks && Weight(n.Kind, n.Flags) < 2) n.Go();
                        if (n.IsOn && n.Kind == NumberKind.Dealt && n.Target == e.Target && Weight(n.Kind, n.Flags) >= 2) n.Go();
                    }
                    Show(NumberKind.Total, e.Target >= 0 ? e.Target : e.Source, total.All, flags, now);
                    break;
                case BattleEventType.Hit when e.Target >= 0:
                    if ((e.Flags & HitFlags.Missed) != 0) Show(NumberKind.Missed, e.Target, 0, HitFlags.Missed, now);
                    else if ((e.Amount > 0 && Counts(e)) || (e.Flags & HitFlags.Immune) != 0) Show(KindOn(e.Target), e.Target, e.Amount, e.Flags, now, e.ActionSerial);
                    if (_arts.TryGetValue(e.ActionSerial, out var sum))
                    {
                        long great = (e.Flags & (HitFlags.Critical | HitFlags.SuperCritical)) != 0 ? e.Amount : 0, super = (e.Flags & HitFlags.SuperCritical) != 0 ? e.Amount : 0;
                        _arts[e.ActionSerial] = (sum.All + e.Amount, sum.Great + great, sum.Super + super);
                    }
                    break;
                case BattleEventType.DamageOverTime when e.Target >= 0 && e.Amount > 0 && Counts(e):
                    Show(KindOn(e.Target), e.Target, e.Amount, HitFlags.None, now);
                    break;
                case BattleEventType.Healed when e.Target >= 0 && e.Amount > 0 && Counts(e):
                    Show(NumberKind.Healed, e.Target, e.Amount, HitFlags.None, now);
                    break;
            }
        }

        /// <summary>What an enemy loses is always said. Of our own only what can be seen in the bar of the card: a scratch or a drop of healing would only cover what matters.</summary>
        private bool Counts(in BattleEvent e) => _fight.Figures[e.Target].IsEnemy ? e.Type != BattleEventType.Healed || e.Amount * Least >= _fight.State.Units[e.Target].MaxHealth : e.Amount * Least >= _fight.State.Units[e.Target].MaxHealth;

        /// <summary>A fiftieth of the health.</summary>
        internal const long Least = 50;

        /// <summary>For tests that look at numbers alone. The overlay does the two steps itself, because something else comes between.</summary>
        internal void Draw(FieldLayout layout, double now, Board? board = null)
        {
            if (board == null) (board = new Board()).Clear(new Box(0, 0, layout.Width, layout.BandBottom));
            Pass(layout, now);
            Put(board, now, true);
            Put(board, now, false);
        }

        /// <summary>How large each one is now, and where it wants to be. Who has been read goes.</summary>
        /// <param name="ahead">1, and 0 while a painting covers the field.</param>
        internal void Pass(FieldLayout layout, double now, float ahead = 1)
        {
            _bodyCount = 0;
            for (var i = 0; i < _fight.Figures.Count; i++)
            {
                var figure = _fight.Figures[i];
                if (figure.IsEnemy || !figure.Unit.Present || !figure.Unit.Alive || _bodyCount == _bodies.Length) continue;
                var at = _fight.PlaceOnGlass(layout, figure);
                _bodies[_bodyCount++] = new Box(at.X - at.Width / 2, at.HeadY, at.Width, at.Height);
            }
            foreach (var n in _all)
            {
                if (!n.IsOn) continue;
                if (n.More > 0) // what found no place of its own
                {
                    (n.Sum, n.Flags, n.Last, n.More, n.MoreFlags) = (n.Sum + n.More, n.Flags | n.MoreFlags, now, 0, HitFlags.None);
                    Paint(n);
                }
                var age = (float)(now - n.Last);
                var stays = n.Kind == NumberKind.Total ? TotalTicks : StaysTicks;
                if (age >= stays)
                {
                    n.Go();
                    continue;
                }
                var life = (float)(now - n.Born);
                var figure = _fight.Figures[n.Target];
                var place = _fight.PlaceOnGlass(layout, figure);
                var pop = Comes(n, life, age);
                // It goes by growing small and only a little thinner: the dark rim must hold as long as there is anything to read.
                var there = Math.Min(1, (stays - age) / GoesTicks);
                n.Group.Scale = (n.Kind == NumberKind.Total ? SizeOfSum(n, figure, layout) * n.Room : 1) * (1 + pop) * (.55f + .45f * there);
                // Its sign goes first, and then the digits grow small: so nothing of it ever lies on another part.
                if (n.IsShort && there < 1) n.Signs[0].On = false;
                if (there < 1) n.Great.On = false; // and the red word of a great one: it has been read, the number is what stays longest
                n.Group.Alpha = n.GaveWay ? 0 : (.75f + .25f * there) * ahead;
                // What an enemy loses stands on his body, under his face. Over our own it stands over the head. Healing rises, damage falls.
                var ink = n.Ink;
                // A great one asks at once for all the room that it needs when its last digit lands. Else each digit would push the name over it a little further.
                var room = Weight(n.Kind, n.Flags) == 2 && life < ComesTicks ? Math.Max(n.Group.Scale, 1 + Pops) : n.Group.Scale;
                float wide = ink.Width * room, high = ink.Height * room;
                var y = n.Kind == NumberKind.Total ? layout.BandTop - TotalOver
                    : !figure.IsEnemy ? place.HeadY - high - OverHead
                    : Math.Max(place.HeadY, place.FeetY - place.Height) + place.Height * (figure.IsGiant ? .45f : Overlay.HeadHigh); // on his body, however high his comb is
                y += n.Kind == NumberKind.Healed ? -Math.Min(Moves, Rises * life) : n.Kind == NumberKind.Total ? 0 : Math.Min(Moves, Falls * life);
                if (!n.HasRow) (n.HasRow, n.Row) = (true, RowFor(n, figure.IsEnemy ? ColumnDown : ReachUp));
                y += figure.IsEnemy ? n.Row : -n.Row; // down his body, and up from our heads
                // A sum stands still on the glass where it came: it is read there, and does not walk over the faces of others with him.
                if (n.Kind == NumberKind.Total && float.IsNaN(n.At)) n.At = place.X / layout.Width;
                n.Wants = new Box((n.Kind == NumberKind.Total ? n.At * layout.Width : place.X) - wide / 2, y, wide, high);
                n.Longer = Longer(figure, place);
            }
        }

        /// <summary>By what it took from him: a third of the field for a scratch, half of it for a whole life.</summary>
        private static float SizeOfSum(Number n, Figure figure, FieldLayout layout)
        {
            var share = Math.Min(1, n.Sum / (float)Math.Max(1, figure.Unit.MaxHealth));
            return Math.Min(SumMost, Math.Max(SumLeast, Math.Min(Phone, layout.Width) * SumWide * (1 + (SumWider - 1) * share) / Math.Max(1, n.Letters)));
        }

        /// <summary>So far his drawing goes beyond the half of a usual body: beside a dog's shoulder or rump a number is still his.</summary>
        private static float Longer(Figure figure, in FigurePlace place)
        {
            if (!figure.IsEnemy || EnemyFigures.BodyOf(figure.Id) is not { } body) return 0;
            var (back, front) = EnemyFigures.EdgesOf(body, EnemyPose.Stand);
            return Math.Max(0, (Math.Min(back, front) * place.Scale) - (place.Width / 2));
        }

        /// <summary>
        /// The heaviest first, and of the same weight the newest. A new one leaves those alone that are being read, if there is room beside them. Who finds no place gives way
        /// and stays away until he is hit again, for whatever comes and goes nobody can read.
        /// </summary>
        /// <summary>
        /// A sum that stands keeps its place as long as it is read, and is asked before everybody: whoever walks or is called something goes around it. Only what stands still itself, as a button or the ring
        /// of the next blow, sends it elsewhere.
        /// </summary>
        internal void Hold(Board board, double now)
        {
            foreach (var n in _all)
            {
                // Somebody walked under it. Once it has been read it goes early, and never lies on a face for long.
                if (n.IsOn && n.Kind == NumberKind.Total && now - n.Last >= SumReadTicks && n.Berth.IsPlaced && board.IsSpared(n.Seen)) n.Leaves(now);
                n.IsHeld = n.IsOn && n.Kind == NumberKind.Total && !n.GaveWay && n.Berth.IsPlaced && board.IsFree(n.Stands, 0);
                if (n.IsHeld) board.Take(n.Stands); // all of it to the end: if it got smaller with the number, the names beside it would tremble
            }
        }

        /// <summary>The Arts Chain came there, which has one place.</summary>
        internal void GiveWayTo(Box chain)
        {
            foreach (var n in _all) n.IsHeld &= n.Stands.Within(chain) == null;
        }

        /// <param name="great">Now the sums of Arts and critical hits, before the names of items. Else the rest, after them.</param>
        internal void Put(Board board, double now, bool great)
        {
            foreach (var n in _all) n.IsPut = !n.IsOn || n.GaveWay || Weight(n.Kind, n.Flags) >= 2 != great;
            while (true)
            {
                Number? next = null;
                foreach (var n in _all)
                    if (!n.IsPut && (next == null || IsBefore(n, next))) next = n;
                if (next == null) return;
                next.IsPut = true;
                if (next.IsHeld)
                {
                    // It only gets smaller, around its middle. Its room is taken already.
                    Lay(next, next.Seen = new Box(next.Stands.MiddleX - next.Wants.Width / 2, next.Stands.MiddleY - next.Wants.Height / 2, next.Wants.Width, next.Wants.Height));
                    continue;
                }
                if (next.Kind == NumberKind.Total) next.Berth.Leave();
                var spared = board.Spared;
                if (!next.Berth.IsPlaced)
                    foreach (var n in _all)
                        if (n != next && n.IsOn && !n.GaveWay && n.Berth.IsPlaced) board.Spare(n.Seen);
                // What an enemy loses leaves our own bodies free, and not only the faces. Where that cannot be, at least the faces.
                var faces = board.Spared;
                if (next.Kind == NumberKind.Dealt)
                    for (var i = 0; i < _bodyCount; i++) board.Spare(_bodies[i]);
                if (next.Kind == NumberKind.Total && !next.Berth.IsPlaced) FindRoom(next, board);
                var all = board.All;
                var side = Math.Max(0, FromEdge - next.Wants.Width / 2 - all.X);
                board.All = new Box(all.X + side, all.Y, all.Width - 2 * side, all.Height);
                if (next.Kind != NumberKind.Total && !next.Berth.Stands(board, next.Wants) && !Climb(next, board) && board.Spared > faces && !HasRoomAside(next, board))
                {
                    board.Spared = faces;
                    Climb(next, board);
                }
                if (next.Berth.Put(board, next.Wants, now, next.Longer) is { } box)
                {
                    Lay(next, next.Seen = next.Stands = box);
                }
                else if (HostOf(next) is { } host)
                {
                    (host.More, host.MoreFlags) = (host.More + next.Sum + next.More, host.MoreFlags | next.Flags);
                    next.Go();
                }
                else (next.GaveWay, next.Group.Alpha) = (true, 0);
                board.Spared = spared;
                board.All = all;
            }
        }

        private static void Lay(Number n, Box at)
        {
            n.Group.X = at.MiddleX - n.Group.Box.MiddleX - (n.Ink.MiddleX - n.Group.Box.MiddleX) * n.Group.Scale;
            n.Group.Y = at.MiddleY - n.Group.Box.MiddleY - (n.Ink.MiddleY - n.Group.Box.MiddleY) * n.Group.Scale;
        }

        /// <summary>A sum that comes is as large as the glass lets it be without lying on a face. Only where the field is low and full, on a tablet with eight heroes, it has to be smaller.</summary>
        private void FindRoom(Number own, Board board)
        {
            // Also when it has to go once more: then it is measured anew.
            var (full, wants) = (own.Group.Scale / own.Room, own.Wants);
            wants = new Box(wants.MiddleX - wants.Width / own.Room / 2, wants.Y, wants.Width / own.Room, wants.Height / own.Room);
            // It stands there for more than a second, and who is near walks: so first with air around the faces and off our bodies, and only then without, and smaller if need be.
            var faces = board.Spared;
            for (var step = 0; step < Rooms.Length; step++)
            {
                var (room, air) = Rooms[step];
                if (air > 0)
                {
                    board.SpareAround(air);
                    for (var i = 0; i < _bodyCount; i++) board.Spare(_bodies[i]); // and the gap over them, where the names of their items stand
                }
                float wide = wants.Width * room, high = wants.Height * room;
                var box = new Box(wants.MiddleX - wide / 2, wants.Y, wide, high);
                var from = board.Inside(box);
                if (board.IsFree(from, Board.Air, true) || board.Find(box, new Box(from.MiddleX - SumAside, from.MiddleY - SumUp, 2 * SumAside, SumUp + SumDown), out _, out _, true))
                {
                    (own.Room, own.Wants, own.Group.Scale) = (room, box, full * room);
                    return; // with the air, if it was found with it: its berth looks at the same
                }
                board.Spared = faces;
            }
        }

        /// <summary>Something else stands in its row: then further along the column of its target, before it goes aside. A column is read at once as his, a crowd round him is not.</summary>
        private bool Climb(Number own, Board board)
        {
            // Up from our heads and down an enemy's body, and then the other way.
            var first = _fight.Figures[own.Target].IsEnemy ? 1 : -1;
            for (var way = first; ; way = -first)
            {
                var most = way < 0 ? ReachUp : first > 0 ? ColumnDown : ReachDown;
                for (float far = 0; (way == first ? own.Row : 0) + far <= most; far += Step)
                {
                    var box = own.Wants.Moved(0, way * far);
                    if (!board.IsFree(board.Inside(box), spares: true)) continue;
                    (own.Row, own.Wants) = (own.Row + first * way * far, box);
                    own.Berth.Leave(); // from now on this is its own place
                    return true;
                }
                if (way != first) return false;
            }
        }

        /// <summary>Beside its column there is a place that is free of bodies and faces: its berth will find it.</summary>
        private static bool HasRoomAside(Number own, Board board)
        {
            float aside = ReachAside + own.Longer, x = own.Wants.MiddleX, y = own.Wants.MiddleY;
            return board.Find(own.Wants, new Box(x - aside, y - ReachUp, 2 * aside, ReachUp + ReachDown), out _, out _, true);
        }

        /// <summary>The first free row in the column of its target, so they stand over each other and not in a crowd. When the column is full it begins anew, and the board finds a place beside it.</summary>
        private float RowFor(Number own, float most)
        {
            if (own.Kind == NumberKind.Total) return 0;
            float row = 0, high = own.Ink.Height + RowAir;
            // Each step passes one of the others for good, so there are never more steps than numbers. Without this count Unity never came back from here (run 53111251341): in the
            // middle of a sum its floats are more exact than in a field, so a number was still in the way of the very row it had just given.
            for (var left = Most; left > 0 && row <= most; left--)
            {
                var ends = EndOver(own, row, high);
                if (ends <= row) break;
                row = ends;
            }
            return row <= most ? row : 0;
        }

        /// <summary>Where the first number ends that is in the way at this row, or the row itself when nothing is.</summary>
        private float EndOver(Number own, float row, float high)
        {
            foreach (var n in _all)
            {
                if (n == own || !n.IsOn || n.GaveWay || n.Target != own.Target || n.Kind == NumberKind.Total || !n.HasRow) continue;
                // Both casts are needed: in the middle of a sum Unity's floats are more exact than in a field, and the row that is compared here came out of a field.
                var ends = (float)(n.Row + n.Ink.Height + RowAir);
                if (n.Row < (float)(row + high) && ends > row) return ends;
            }
            return row;
        }

        /// <summary>
        /// How much larger it is now. While the digits come, each one gives it a small push; the last one a great one, and so does a hit that goes into it later.
        /// </summary>
        private float Comes(Number n, float life, float age)
        {
            var mark = n.Big.On ? n.Big : n.Small.On ? n.Small : n.Green.On ? n.Green : null;
            var count = mark?.Count ?? 1;
            float step = ComesTicks / count, last = step * (count - 1);
            // A cut-in, a lesson or the pause stops the time in the middle of a number. Half a number would be read as another one, so the rest of it is there at once, and stays.
            // So does a Break, which lets the time go at a tenth of its pace: the digits would come at that pace too (T-270).
            n.IsWhole |= (_fight.Clock.IsHeld || _fight.Pace < 1) && life < last;
            // A sum is no hit that is counted: it stands there at once, lands, and is read.
            var isSum = n.Kind == NumberKind.Total;
            var there = n.IsWhole || isSum ? count : Math.Min(count, 1 + (int)Math.Floor(life / step + .001f));
            if (mark != null && there < count && mark.Letters[there - 1] == ',') there++; // a comma at the end would look like a broken number: it comes with the next digit
            if (mark != null && n.There != there)
            {
                // Those that are there stand where they stay: the box ends behind the last of them.
                n.There = there;
                var letters = n.Letters;
                for (var i = there; i < count; i++) letters -= WidthOf(n, mark.Letters[i]);
                var rim = RimOf(mark.Role);
                mark.Seen = there;
                mark.Box = new Box(n.Start - rim, mark.Box.Y, letters + 2 * rim, mark.Box.Height);
            }
            if (n.IsWhole && age < last + PopTicks) return 0; // it came without a push, and has none later
            float since = there < count ? life - step * (there - 1) : isSum ? age : Math.Min(age, life - last), most = there < count ? LandTicks : PopTicks;
            var push = Math.Min(1, Math.Max(0, 1 - since / most));
            return (there < count ? Lands : isSum ? SumPops : Pops) * push * push;
        }

        /// <summary>Who takes over what has no room: the newest that can be read at the same target, one of the same weight if there is one.</summary>
        private Number? HostOf(Number lost)
        {
            if (lost.Sum <= 0 || lost.Kind == NumberKind.Total) return null;
            Number? best = null;
            foreach (var n in _all)
            {
                if (n == lost || !n.IsOn || n.GaveWay || !n.Berth.IsPlaced || n.Kind != lost.Kind || n.Target != lost.Target || n.Sum <= 0) continue;
                if (best == null || IsNearer(n, best, Weight(lost.Kind, lost.Flags))) best = n;
            }
            return best;
        }

        private static bool IsNearer(Number a, Number b, int weight)
        {
            bool x = Weight(a.Kind, a.Flags) == weight, y = Weight(b.Kind, b.Flags) == weight;
            return x != y ? x : a.Order > b.Order;
        }

        private static bool IsBefore(Number a, Number b)
        {
            var (x, y) = (Weight(a.Kind, a.Flags), Weight(b.Kind, b.Flags));
            return x != y ? x > y : a.Order > b.Order;
        }

        private NumberKind KindOn(int target) => _fight.Figures[target].IsEnemy ? NumberKind.Dealt : NumberKind.Taken;

        /// <summary>A new number, or more on one that is there. For Read, and for tests that need a case the dice seldom give.</summary>
        /// <param name="action">The ActionSerial of whose hit it is.</param>
        public void Show(NumberKind kind, int target, long amount, HitFlags flags, double now, int action = -1)
        {
            // One for each hit. Joined only at the limit of eight: then it goes into the newest at the same target, or takes the place of one there that has been read.
            // What one of us loses or gets back is one running number, as the bar of his card: what counts there is how much, and not by how many blows. So his body stays free.
            Number? n = null;
            var isOurs = kind == NumberKind.Healed || kind == NumberKind.Taken;
            if (isOurs)
            {
                foreach (var old in _all)
                    if (old.IsOn && old.Kind == kind && old.Target == target && now - old.Born < LongestTicks && Weight(old.Kind, old.Flags) >= Weight(kind, flags) && (n == null || old.Order > n.Order)) n = old;
            }
            if (n == null && kind != NumberKind.Total && Free() == null)
                foreach (var old in _all)
                    if (old.Kind == kind && old.Target == target && (n == null || IsNearer(old, n, Weight(kind, flags)))) n = old;
            if (n != null && now - n.Born >= LongestTicks)
            {
                n.Go();
                n = null;
            }
            if (n == null)
            {
                n = Free() ?? LeastOf(Weight(kind, flags));
                if (n == null) return;
                (n.IsOn, n.Kind, n.Target, n.Sum, n.Flags, n.Born, n.Order) = (true, kind, target, 0, HitFlags.None, now, ++_born);
                n.Berth.Leave();
                n.Action = action;
                (n.More, n.MoreFlags, n.Row, n.HasRow, n.IsWhole, n.At, n.Room) = (0, HitFlags.None, 0, false, false, float.NaN, 1);
            }
            if (n.Action != action) n.Action = -1; // it says more than one of them
            // Two sums beside each other are a wall, and the names find no way. Who has read the one before looks at the new one.
            if (kind == NumberKind.Total)
                foreach (var old in _all)
                    if (old != n && old.IsOn && old.Kind == NumberKind.Total && now - old.Last >= SumReadTicks) old.Leaves(now);
            n.Sum += amount;
            n.Flags |= flags;
            n.Last = now;
            n.GaveWay = false;
            if (_isFitted) Paint(n);
        }

        /// <summary>One that nobody uses, or that nobody sees because it gave way.</summary>
        private Number? Free()
        {
            foreach (var n in _all)
                if (!n.IsOn || n.GaveWay) return n;
            return null;
        }

        /// <summary>The least important that is no more important than the new one. Null: there is no room for it.</summary>
        private Number? LeastOf(int weight)
        {
            Number? least = null;
            foreach (var n in _all)
            {
                if (Weight(n.Kind, n.Flags) > weight) continue;
                if (least == null || Weight(n.Kind, n.Flags) < Weight(least.Kind, least.Flags) || (Weight(n.Kind, n.Flags) == Weight(least.Kind, least.Flags) && n.Order < least.Order)) least = n;
            }
            return least;
        }

        private static int Weight(NumberKind kind, HitFlags flags) =>
            kind == NumberKind.Total ? 3 : (flags & (HitFlags.SuperCritical | HitFlags.Critical)) != 0 ? 2 : kind == NumberKind.Missed ? 0 : 1;

        private void Paint(Number n)
        {
            var stars = (n.Flags & HitFlags.SuperCritical) != 0 ? 2 : (n.Flags & HitFlags.Critical) != 0 ? 1 : 0; // a super critical has both flags
            var isWeak = (n.Flags & HitFlags.ElementStrong) != 0;
            var isResisted = !isWeak && (n.Flags & HitFlags.ElementWeak) != 0;
            var word = n.Kind == NumberKind.Missed ? _miss : n.Sum == 0 ? _noEffect : isWeak ? _weak : isResisted ? _resisted : "";
            var isBig = n.Kind == NumberKind.Total || stars > 0;
            // What one of us loses is one running number (R119): it has its stars, and no word that would stand there for a second because one blow of five was great.
            var isGreat = stars > 0 && n.Sum > 0 && n.Kind != NumberKind.Taken;
            if (isGreat) word = stars == 2 ? _superCritical : _critical;
            // A small one says it with its sign alone, before the digits: with a number for each hit the same word would stand there five times.
            var isShort = n.IsShort = !isBig && n.Sum > 0;
            if (isShort) word = "";
            n.Group.On = true;
            n.Big.On = n.Sum > 0 && isBig;
            n.Small.On = n.Sum > 0 && !isBig && n.Kind != NumberKind.Healed;
            n.Green.On = n.Sum > 0 && n.Kind == NumberKind.Healed;
            if (n.Big.On) n.Big.Say(n.Sum, n.Kind == NumberKind.Taken ? "-" : "", stars == 2 ? "!!" : stars == 1 ? "!" : "");
            if (n.Small.On) n.Small.Say(n.Sum, n.Kind == NumberKind.Taken ? "-" : "");
            if (n.Green.On) n.Green.Say(n.Sum, "+");
            n.Small.WordColor = n.Big.WordColor = n.Kind == NumberKind.Taken ? "low" : "";
            n.Word.On = word.Length > 0 && !isGreat;
            n.Great.On = isGreat;
            if (n.Word.On) n.Word.Say(word);
            if (isGreat) n.Great.Say(word);

            // The signs and the word stand in the middle over the number.
            var signs = stars + (isWeak || isResisted ? 1 : 0);
            var (role, row) = isGreat ? ("hitSmall", GreatRow) : ("label", SignSize);
            var wide = signs * SignSize + (word.Length > 0 ? _width(word, role) + 8 : 0);
            var x = (Wide - wide) / 2;
            for (var i = 0; i < n.Signs.Length; i++)
            {
                n.Signs[i].On = i < signs;
                if (i >= signs) continue;
                n.Signs[i].Box = new Box(x + i * SignSize, 4 + (row - SignSize) / 2, SignSize, SignSize); // InkOf puts that of a small one before its digits
                (n.Signs[i].Picture, n.Signs[i].Tint) = i < stars ? ("icon_star", "star") : isWeak ? ("icon_up", "sign_up") : ("icon_down", "sign_down");
            }
            if (n.Word.On) n.Word.Box = new Box(x + signs * SignSize + (signs > 0 ? 6 : 0), 4, _width(word, "label") + 4, SignSize);
            if (isGreat) n.Great.Box = new Box(x + signs * SignSize + 6, 4, _width(word, role) + 4, row);
            n.There = -1;
            n.Ink = isShort ? InkOf(n, 0, signs, SignSize, role) : InkOf(n, signs > 0 || word.Length > 0 ? wide : 0, 0, row, role);
        }

        /// <summary>What of it can be seen, without the empty rest of its box: the row above and the letters with their rims.</summary>
        private Box InkOf(Number n, float above, int before, float row, string wordRole)
        {
            var mark = n.Big.On ? n.Big : n.Small.On ? n.Small : n.Green.On ? n.Green : null;
            float wide = above > 0 ? above + 2 * RimOf(wordRole) : 0, top = 4, bottom = 4 + row;
            if (mark != null)
            {
                var letters = 0f;
                for (var i = 0; i < mark.Count; i++) letters += WidthOf(n, mark.Letters[i]);
                var (rim, high) = (RimOf(mark.Role), _look.Role(mark.Role).Size * Capital / 2);
                // The sign before the digits belongs to them: both together stand in the middle.
                n.Start = (Wide - letters + before * (SignSize + SignAir)) / 2;
                mark.Box = new Box(n.Start - rim, 4 + row, letters + 2 * rim, 2 * (high + rim)); // no larger than what is seen, right under its word
                n.Letters = letters;
                if (before > 0) n.Signs[0].Box = new Box(n.Start - rim - SignSize - SignAir, mark.Box.MiddleY - SignSize / 2, SignSize, SignSize);
                wide = Math.Max(wide, letters + 2 * rim + before * (SignSize + SignAir));
                bottom = mark.Box.MiddleY + high + rim;
                if (above <= 0) top = mark.Box.MiddleY - high - rim;
            }
            return new Box((Wide - wide) / 2, top, wide, bottom - top);
        }

        private float WidthOf(Number n, char letter) => n.Big.On ? _wide[letter].Big : _wide[letter].Small;

        private float RimOf(string role) => _look.Role(role) is { Outline: { Length: > 0 } } it ? it.OutlineWidth : 0;

        private sealed class Number
        {
            public void Fit(Group group)
            {
                Group = group;
                group.On = false;
                for (var i = 0; i < Signs.Length; i++) Signs[i] = group.Picture("/Sign " + (i + 1), new Box(0, 0, SignSize, SignSize), "icon_star", "star", "box");
                Word = group.Word("/Word", new Box(0, 0, Wide, SignSize), "label", "left");
                var at = new Box(0, SignSize, Wide, High - SignSize);
                Great = group.Word("/Critical", new Box(0, 0, Wide, GreatRow), "hitSmall", "left");
                Great.WordColor = "danger";
                Big = group.Word("/Big", at, "hit");
                Small = group.Word("/Small", at, "hitSmall");
                Green = group.Word("/Healed", at, "healed");
            }

            public Group Group { get; private set; } = null!;
            public Mark[] Signs { get; } = new Mark[3];
            public Mark Word { get; private set; } = null!;
            public Mark Great { get; private set; } = null!;
            public Mark Big { get; private set; } = null!;
            public Mark Small { get; private set; } = null!;
            public Mark Green { get; private set; } = null!;
            public bool IsOn;
            public NumberKind Kind;
            public int Target, Order, Action;
            public long Sum, More;
            public HitFlags Flags, MoreFlags;
            public double Born, Last;

            /// <summary>How wide all its letters are, and how many of them are there. Under 0: that is to be found out.</summary>
            public float Letters, Start;
            public int There;

            /// <summary>So far from where the first one at this target stands: each new one takes the next free row of the column.</summary>
            public float Row;
            public bool HasRow, IsShort, IsWhole;

            /// <summary>Of a sum: where it came, as a part of the width of the field. NaN: not known yet.</summary>
            public float At;

            /// <summary>Of a sum: so much of its size has room.</summary>
            public float Room = 1;

            /// <summary>In its group, before that is made larger.</summary>
            public Box Ink;

            /// <summary>On the glass: where it wants to be, and where it was seen last.</summary>
            public Box Wants, Seen;

            /// <summary>Of a sum: the room that it took when it came.</summary>
            public Box Stands;
            public float Longer;
            public bool IsPut, GaveWay, IsHeld;
            private readonly Berth _ofAHit = new Berth(ReachAside, ReachUp, ReachDown, false), _ofASum = new Berth(SumAside, SumUp, SumDown, false, true);
            public Berth Berth => Kind == NumberKind.Total ? _ofASum : _ofAHit;

            /// <summary>A sum: now it gets small and goes, as it would a little later.</summary>
            public void Leaves(double now) => Last = Math.Min(Last, now - TotalTicks + GoesTicks);

            public void Go()
            {
                IsOn = false;
                if (Group != null) Group.On = false;
            }
        }
    }
}
