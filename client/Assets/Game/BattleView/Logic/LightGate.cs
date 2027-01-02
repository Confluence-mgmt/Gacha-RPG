using System;

namespace Game.BattleView
{
    /// <summary>What can cover a large part of the field, each a sheet of its own, from the back to the front as they are drawn.</summary>
    public enum LightSheet
    {
        /// <summary>The dark behind an Arts.</summary>
        Dark,
        /// <summary>The light of an element over the whole field.</summary>
        Element,
        /// <summary>The after-images of whoever leaps (Motion).</summary>
        Bodies,
        /// <summary>The after-images of whoever moves by code (FramePlayer).</summary>
        Afterimages,
        /// <summary>The dark shape and the rim of whoever is struck.</summary>
        Struck,
        /// <summary>What flies from somebody to whom he strikes (FramePlayer).</summary>
        Bolts,
        /// <summary>All that burns on the ones who are hit.</summary>
        Target,
        /// <summary>White over the field, or round its edge.</summary>
        Flash,
        /// <summary>The dark on the way to the next battle.</summary>
        Way,
        /// <summary>The band with the line of the battles.</summary>
        WayBand,
        /// <summary>A panel, a figure and the band of a name.</summary>
        CutIn,
        /// <summary>The big words, and the dark at the end.</summary>
        Words,
    }

    /// <summary>
    /// The last gate of all light and dark (ruling R85). Whoever wants to cover the field paints his sheet here before he shows it, and shows it
    /// only when the gate says yes. If it says no, what he showed in the last picture stays. The gate knows for each place of the field how bright
    /// it really was in the last second, on several grounds. So it does not matter who wants what, why, how fast the fight runs or how long a picture
    /// took: the begin of a fourth flash (WCAG 2.3.1: a tenth brighter and darker again, or the other way round) never comes to more than
    /// <see cref="FlashGuard.Area"/> of the glass within one second.
    /// <para>
    /// It counts twice. Once it looks at the middle of each place, and there it plans ahead: a change comes only if there is room for the way back too. Then it counts all light with its
    /// real share in each place, also a line that lies between the middles (T-239): there it has no plan and only the rule itself, that no fourth flash begins on more than the area.
    /// </para>
    /// <para>
    /// Why that is so whatever comes: a picture that changes nothing makes no flash, and it is always there to fall back on.
    /// </para>
    /// </summary>
    public sealed class LightGate
    {
        /// <summary>The field in so many places.</summary>
        public const int Columns = 18, Rows = 18, Places = Columns * Rows;

        /// <summary>
        /// Three flashes are six changes, and the seventh begins a fourth one: it never comes. Only a cut-in that was alone and leaves may use the
        /// sixth: for all others that is too many already, so what this coarse picture of the field does not see has room for one more.
        /// </summary>
        private const int TooMany = 7;

        // Changes that must be free for what comes: its own, its way back, and one that nobody planned. Then one more for what it comes on top of,
        // for that has to go again too. What only gets less needs the first two. A cut-in beside which nothing else shone
        // for a second knows all that comes: it needs none for what nobody planned, and just its own when it leaves for good.
        private const int Leaves = 1, GetsLess = 2, Comes = 3, ComesOnTop = 4;

        // A little more than a second: the time of a picture is only known afterwards, and it can come to the glass one or two later.
        private const double Second = 1.05;

        // WCAG counts from a tenth on. A little less, for what the places and grounds here do not see. What was far more than a tenth has been counted.
        private const float Step = .07f, Counted = .12f;

        // Whoever counts all light with its real share misses less: only how several lights lie over each other within one place.
        private const float StepOfAll = .09f;

        // Above .8 WCAG counts nothing any more.
        private const float Brightest = .9f;

        private static readonly float[] Grounds = { 0, .125f, .25f, .375f, .5f, .625f, .75f, .875f, 1 };
        private static readonly int Sheets = Enum.GetValues(typeof(LightSheet)).Length;

        private readonly LightMap[] _shown = new LightMap[Sheets], _wanted = new LightMap[Sheets];
        private readonly bool[] _isWanted = new bool[Sheets];
        private readonly Eyes _middles = new Eyes(false), _all = new Eyes(true);
        private double _now, _otherAt = double.NegativeInfinity; // when something came or went that is no cut-in
        private bool _isNew; // the picture is another one than the eyes saw last

        public LightGate()
        {
            for (var i = 0; i < Sheets; i++) (_shown[i], _wanted[i]) = (new LightMap { HasShares = true }, new LightMap { HasShares = true });
        }

        /// <summary>How often somebody was held back since the beginning.</summary>
        public int Held { get; private set; }

        /// <summary>
        /// Within a second the great painted blow of an Arts falls (T-264). A place has three flashes in a second, and the blows, after-images and rims before it used them all up: so what is lighter comes
        /// without a light of its own until then.
        /// </summary>
        public bool IsSaving { get; set; }

        /// <summary>How the camera shows the field. What lies in the field is painted in places of the field all the same, and the gate finds it on the glass.</summary>
        public FieldView View { get; set; }

        /// <summary>The field has another size. What happened in a place stays with it.</summary>
        public void Fit(FieldLayout layout)
        {
            foreach (var map in _shown) map.Fit(layout.Width, layout.FieldHeight);
            foreach (var map in _wanted) map.Fit(layout.Width, layout.FieldHeight);
        }

        /// <summary>An empty sheet to paint on. It counts when somebody asks <see cref="Shows"/>.</summary>
        public LightMap Paint(LightSheet sheet)
        {
            _isWanted[(int)sheet] = true;
            var map = _wanted[(int)sheet];
            map.Clear();
            map.See(sheet <= LightSheet.Flash ? View : default); // the others lie over the field
            return map;
        }

        /// <summary>
        /// Everything that was painted since the last question, all of it or nothing. Yes: it must be in this picture. No: what is on the glass
        /// has to stay there as it is, each piece of these sheets.
        /// </summary>
        /// <param name="isLeaving">Whoever asks is on his way out, also where a piece of it moves over a new place. He needs only this one change, when nobody else shone beside him.</param>
        /// <param name="spare">So many changes more must be free in nearly all places: for whoever wants to come step by step and can come at once as well. The rule itself is asked as ever.</param>
        public bool Shows(bool isLeaving = false, int spare = 0)
        {
            var isAny = false;
            var isOther = false;
            for (var i = 0; i < Sheets; i++)
            {
                if (!_isWanted[i] || _wanted[i].Is(_shown[i])) continue; // most pictures change nothing
                isAny = true;
                isOther |= i != (int)LightSheet.CutIn && i != (int)LightSheet.Dark; // the dark behind an Arts belongs to its cut-in
            }
            var isAlone = _isWanted[(int)LightSheet.CutIn] && _otherAt < _now - Second;
            isAlone &= !isOther;
            var fits = !isAny || Fits(isAlone, isAlone && isLeaving, spare, isLeaving);
            if (fits && isOther) _otherAt = _now;
            for (var i = 0; i < Sheets; i++)
            {
                if (!_isWanted[i]) continue;
                _isWanted[i] = false;
                if (fits) (_shown[i], _wanted[i]) = (_wanted[i], _shown[i]);
            }
            if (!fits) Held++;
            else _isNew |= isAny;
            return fits;
        }

        /// <summary>What is on the glass of this sheet now comes over what is in the map already: for whoever works out himself how much room there is and did not draw it.</summary>
        public void Lay(LightSheet sheet, LightMap over)
        {
            var map = _shown[(int)sheet];
            if (map.IsEmpty) return;
            for (var i = 0; i < Places; i++) over.Lay(i % Columns, i / Columns, 1 - map.Stays[i], map.Adds[i]);
        }

        /// <summary>How much of what lies behind this place of the glass is hidden by a sheet now, 0 to 1. For whoever wants to be seen and waits until it is gone.</summary>
        public float Hides(LightSheet sheet, in LightBox place)
        {
            var map = _shown[(int)sheet];
            if (map.IsEmpty) return 0;
            var ((left, right), (top, bottom)) = (map.Across(place.Left, place.Right), map.Down(place.Top, place.Bottom));
            float hidden = 0;
            for (var row = top; row <= bottom; row++)
                for (var column = left; column <= right; column++) hidden += 1 - map.Stays[(row * Columns) + column];
            return right < left || bottom < top ? 0 : hidden / ((right - left + 1) * (bottom - top + 1));
        }

        /// <summary>It is gone from the glass, and nobody could ask: whoever drew it has failed or was taken away.</summary>
        public void Drop(LightSheet sheet)
        {
            _shown[(int)sheet].Clear();
            _isNew = true;
        }

        /// <summary>The next picture. What is on the glass now has been seen, and it was seen when it came.</summary>
        public void Pass(float seconds)
        {
            if (_isNew)
            {
                _middles.See(this);
                _all.See(this);
            }
            _isNew = false;
            if (seconds > 0) _now += seconds; // also for a time that is no number
        }

        /// <summary>
        /// Whether the places with too many changes stay small together. What only gets less there may use the last change: what comes and could not
        /// go again would stand there until there is room.
        /// </summary>
        private bool Fits(bool isAlone, bool isLeaving, int spare, bool goes)
        {
            var most = (int)(FlashGuard.Area / _shown[0].AreaOnGlass);
            return _middles.Fits(this, most, isAlone, isLeaving, 0) && _all.Fits(this, most, isAlone, true, 0)
                // These are a guess at what is to come, on top of the rule: a few places without room do not stop him. But whoever begins to go with the last of the room stays half closed.
                && (spare == 0 || _middles.Fits(this, most * 2, isAlone, isLeaving, spare))
                && (spare == 0 || !goes || isAlone || _middles.Fits(this, most * 4 / 5, isAlone, isLeaving, 0));
        }

        /// <summary>None of the sheets that ask takes more away in this place than it did, or adds more.</summary>
        private bool IsLess(int place)
        {
            for (var s = 0; s < Sheets; s++)
                if (_isWanted[s] && (_wanted[s].Stays[place] < _shown[s].Stays[place] || _wanted[s].Adds[place] > _shown[s].Adds[place])) return false;
            return true;
        }

        private static float Light(float black, float part, int ground) => Math.Min(Brightest, black + (part * Grounds[ground]));

        /// <returns>1: brighter than where it turned last, -1: darker, 0: neither.</returns>
        private static int TurnOf(in Eye eye, float light, float step) => eye.Way >= 0 && light < eye.Far - step ? -1 : eye.Way <= 0 && light > eye.Far + step ? 1 : 0;

        /// <summary>What was seen in each place in the last second, on each ground.</summary>
        private sealed class Eyes
        {
            private readonly bool _isAll;
            private readonly float _step;
            private readonly float[] _black = new float[Places], _part = new float[Places]; // of the picture that they saw last
            private readonly float[] _nextBlack = new float[Places], _nextPart = new float[Places];
            private readonly Eye[] _eyes = new Eye[Places * Grounds.Length];
            private readonly double[] _changes = new double[Places * Grounds.Length * TooMany]; // a ring for each eye
            private readonly double[] _usedUntil = new double[Places], _fullUntil = new double[Places]; // six changes within a second, and seven

            /// <param name="isAll">All light with its real share, and not only what is in the middle of a place.</param>
            public Eyes(bool isAll)
            {
                (_isAll, _step) = (isAll, isAll ? StepOfAll : Step);
                for (var i = 0; i < Places; i++) (_part[i], _usedUntil[i], _fullUntil[i]) = (1, double.NegativeInfinity, double.NegativeInfinity);
                for (var i = 0; i < _changes.Length; i++) _changes[i] = double.NegativeInfinity;
                for (var i = 0; i < _eyes.Length; i++) _eyes[i].Far = _eyes[i].From = Grounds[i % Grounds.Length];
            }

            public bool Fits(LightGate gate, int left, bool isAlone, bool isLeaving, int spare)
            {
                LayTogether(gate);
                var now = gate._now;
                for (var i = 0; i < Places; i++)
                {
                    var isFull = (isLeaving ? _fullUntil[i] : _usedUntil[i]) > now;
                    var changes = Math.Min(TooMany - 1, (isLeaving ? Leaves : gate.IsLess(i) ? GetsLess : isAlone || IsBare(i) ? Comes : ComesOnTop) + spare);
                    if (!isFull && (_nextBlack[i] != _black[i] || _nextPart[i] != _part[i]))
                        for (var g = 0; g < Grounds.Length && !isFull; g++)
                        {
                            var at = (i * Grounds.Length) + g;
                            ref var eye = ref _eyes[at];
                            var light = Light(_nextBlack[i], _nextPart[i], g);
                            if (TurnOf(eye, light, _step) == 0) continue;
                            // The one so many changes ago. With this one there are too many when it is still within the second.
                            isFull = _changes[(at * TooMany) + ((eye.Next + changes) % TooMany)] > now - Second;
                        }
                    if (isFull && --left < 0) return false;
                }
                return true;
            }

            public void See(LightGate gate)
            {
                LayTogether(gate);
                var now = gate._now;
                for (var i = 0; i < Places; i++)
                {
                    if (_nextBlack[i] == _black[i] && _nextPart[i] == _part[i]) continue;
                    (_black[i], _part[i]) = (_nextBlack[i], _nextPart[i]);
                    for (var g = 0; g < Grounds.Length; g++)
                    {
                        var at = (i * Grounds.Length) + g;
                        ref var eye = ref _eyes[at];
                        var light = Light(_black[i], _part[i], g);
                        var turn = TurnOf(eye, light, _step);
                        if (turn != 0)
                        {
                            (eye.From, eye.Far, eye.Way) = (eye.Far, light, (sbyte)turn);
                            _changes[(at * TooMany) + eye.Next] = now;
                            eye.Next = (byte)((eye.Next + 1) % TooMany);
                            _usedUntil[i] = Math.Max(_usedUntil[i], _changes[(at * TooMany) + ((eye.Next + 1) % TooMany)] + Second);
                            _fullUntil[i] = Math.Max(_fullUntil[i], _changes[(at * TooMany) + eye.Next] + Second);
                        }
                        else if ((light - eye.Far) * eye.Way > 0)
                        {
                            // The same change goes on. It is as late as the moment in which it was large enough for everybody to see.
                            if (Math.Abs(eye.Far - eye.From) < Counted) _changes[(at * TooMany) + ((eye.Next + TooMany - 1) % TooMany)] = now;
                            eye.Far = light;
                        }
                    }
                }
            }

            /// <summary>Each place in the light that it would have. A sheet takes a part of what is behind it away and adds its own.</summary>
            private void LayTogether(LightGate gate)
            {
                Array.Clear(_nextBlack, 0, Places);
                for (var i = 0; i < Places; i++) _nextPart[i] = 1;
                for (var s = 0; s < Sheets; s++)
                {
                    var map = gate._isWanted[s] ? gate._wanted[s] : gate._shown[s];
                    if (map.IsEmpty) continue;
                    float[] adds = _isAll ? map.AllAdds : map.Adds, stays = _isAll ? map.AllStays : map.Stays;
                    for (var i = 0; i < Places; i++)
                    {
                        _nextBlack[i] = (_nextBlack[i] * stays[i]) + adds[i];
                        _nextPart[i] *= stays[i];
                    }
                }
            }

            /// <summary>Nothing worth a change lies over this place now.</summary>
            private bool IsBare(int place) => _part[place] > 1 - Step && _black[place] < Step;
        }

        private struct Eye
        {
            /// <summary>How far it came in the way it goes, and where it turned to go there.</summary>
            public float Far, From;

            /// <summary>1: it got brighter, -1: darker, 0: nothing happened yet.</summary>
            public sbyte Way;

            /// <summary>Where its next change is written, over the oldest.</summary>
            public byte Next;
        }
    }

    /// <summary>One sheet for <see cref="LightGate"/>: for each place how much of what is behind it stays, and what light it adds. Light is linear, 0 to 1.</summary>
    public sealed class LightMap
    {
        private static readonly float[] Untouched = Untouch();

        private float _wide, _high;
        private FieldView _view;

        /// <summary>For whoever wants to know how strong something is before it comes. The gate has its own.</summary>
        public LightMap()
        {
            Clear();
            Fit(1080, 1085);
        }

        /// <summary>For each place, row after row from the top: the light that comes, and how much of what is behind it stays.</summary>
        public float[] Adds { get; } = new float[LightGate.Places];
        public float[] Stays { get; } = new float[LightGate.Places];

        /// <summary>Somebody asks for the real shares below. Only the gate does, and to find them is by far the most work, so whoever lays thin things leaves them out where this is not said.</summary>
        public bool HasShares { get; set; }

        /// <summary>The same with all light at its real share, also of what lies between the middles of the places. Only where <see cref="HasShares"/> is said.</summary>
        public float[] AllAdds { get; } = new float[LightGate.Places];
        public float[] AllStays { get; } = new float[LightGate.Places];
        internal bool IsEmpty { get; private set; }

        internal bool Is(LightMap other) => (IsEmpty && other.IsEmpty) || (IsSame(Adds, other.Adds) && IsSame(Stays, other.Stays) && IsSame(AllAdds, other.AllAdds) && IsSame(AllStays, other.AllStays));

        // Mono has no fast way for the numbers of a Span, and this is asked many times for each picture.
        private static bool IsSame(float[] one, float[] other)
        {
            for (var i = 0; i < one.Length; i++)
                if (one[i] != other[i] && !one[i].Equals(other[i])) return false;
            return true;
        }

        /// <summary>How large a place is, in units of the field: when the camera is near, less of the field lies in it.</summary>
        public float Wide => _wide / _view.Zoom;
        public float High => _high / _view.Zoom;
        public float PlaceArea => Wide * High;
        internal float AreaOnGlass => _wide * _high;

        /// <summary>From now on every place that is said here, or asked for, is one of the field, seen like this.</summary>
        public void See(in FieldView view)
        {
            if (_view.Is(view)) return;
            _view = view;
            FindMiddles();
        }

        /// <summary>The first and the last place, across, whose middle is between the two. The last one may be before the first.</summary>
        public (int First, int Last) Across(float left, float right) => Within(_view.OnGlass(left, 0).X / _wide, _view.OnGlass(right, 0).X / _wide, LightGate.Columns);

        /// <summary>The same from the top down.</summary>
        public (int First, int Last) Down(float top, float bottom) => Within(_view.OnGlass(0, top).Y / _high, _view.OnGlass(0, bottom).Y / _high, LightGate.Rows);

        /// <summary>The middle of a place.</summary>
        public (float X, float Y) MiddleOf(int column, int row) => (MiddlesX[column], MiddlesY[row]);

        /// <summary>Across it is the same in every row, and down in every column. So they are found once, and not for each piece of light that lies there. Only for reading.</summary>
        public float[] MiddlesX { get; } = new float[LightGate.Columns];
        public float[] MiddlesY { get; } = new float[LightGate.Rows];

        private void FindMiddles()
        {
            for (var i = 0; i < MiddlesX.Length; i++) MiddlesX[i] = _view.InField((i + .5f) * _wide, 0).X;
            for (var i = 0; i < MiddlesY.Length; i++) MiddlesY[i] = _view.InField(0, (i + .5f) * _high).Y;
        }

        /// <summary>This much of what is there goes, and this light comes.</summary>
        public void Lay(int column, int row, float goes, float light)
        {
            LayMiddle(column, row, goes, light);
            LayShare(column, row, goes, light);
        }

        /// <summary>Of something that lies between the middles of the places: only what is found in the middle. <see cref="LayShare"/> has the rest.</summary>
        public void LayMiddle(int column, int row, float goes, float light)
        {
            var i = (row * LightGate.Columns) + column;
            Adds[i] = (Adds[i] * (1 - goes)) + light;
            Stays[i] *= 1 - goes;
            IsEmpty = false;
        }

        /// <summary>What it brings to this place in truth, in the mean over all of it.</summary>
        public void LayShare(int column, int row, float goes, float light)
        {
            var i = (row * LightGate.Columns) + column;
            AllAdds[i] = (AllAdds[i] * (1 - goes)) + light;
            AllStays[i] *= 1 - goes;
            IsEmpty = false;
        }

        /// <summary>A plain box in one color.</summary>
        public void Lay(in LightBox box, float light, float alpha)
        {
            if (!(alpha > 0)) return;
            var ((left, right), (top, bottom)) = (Across(box.Left, box.Right), Down(box.Top, box.Bottom));
            for (var row = top; row <= bottom; row++)
                for (var column = left; column <= right; column++) Lay(column, row, alpha, light * alpha);
        }

        public void Fit(float width, float height)
        {
            (_wide, _high) = (width / LightGate.Columns, height / LightGate.Rows);
            FindMiddles();
        }

        public void Clear()
        {
            if (IsEmpty) return;
            IsEmpty = true;
            Array.Clear(Adds, 0, LightGate.Places);
            Array.Copy(Untouched, Stays, LightGate.Places);
            Array.Clear(AllAdds, 0, LightGate.Places);
            Array.Copy(Untouched, AllStays, LightGate.Places);
        }

        private static float[] Untouch()
        {
            var all = new float[LightGate.Places];
            for (var i = 0; i < all.Length; i++) all[i] = 1;
            return all;
        }

        private static (int, int) Within(float from, float to, int most) => (Math.Max(0, (int)Math.Ceiling(Math.Max(-1, from) - .5f)), Math.Min(most, (int)Math.Ceiling(Math.Min(most + 1, to) - .5f)) - 1);
    }
}
