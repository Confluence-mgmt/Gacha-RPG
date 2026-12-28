using System;
using Game.BattleView;

namespace Game.Effects
{
    /// <summary>
    /// How strong painted fire may be (ruling R103: film 7 sets the limits, and passes them unchanged). It has drawing in it, dark beside bright: so the whole counts and not a single
    /// place, as an even veil does. Film 7 has at the most .32 of light over the field, .41 over a half of it, and 34 of 324 places nearly white. How much of the field is hidden has
    /// no limit: at the end of the Super Arts the film hides .98 of it behind the enemy, and he can be made out. What lies before him is thinned (PaintedShow, Shield).
    /// </summary>
    public static class FireLimits
    {
        /// <summary>The light of all places together, of all that they could have: over the whole field, and over each half of it.</summary>
        public const float OverTheField = .35f, OverAHalf = .45f;

        /// <summary>So many of the places may be nearly white, and from here on they are: luminance, linear.</summary>
        public const float WhiteShare = .12f, NearlyWhite = .8f;
    }

    /// <summary>
    /// How much of the painted fire may be in each place of the glass, so that the last gate (ruling R85) and the limits of light (R87, R103) need not hold back or weaken
    /// all of it at once: nearly everywhere all of it, and only where a fourth flash would begin as much as was there before. The gate says yes or no to a whole
    /// picture. So this asks its question place for place, with the same numbers and the same eyes, before the picture is made. The limits and the gate hold without it.
    /// </summary>
    internal sealed class PaintedLimit
    {
        // LightGate: change both. On how many grounds it looks, from how much on it is a turn from brighter to darker or back, until when a turn still goes on, and which of
        // the turns before must be older than a second: for what gets less, for what comes where nothing is, and for what comes on top of something. The last one: it is used up.
        private const int Grounds = 9, GetsLess = 4, Comes = 3, ComesOnTop = 2, IsUsedUp = 5, Turns = 6;
        private const float Step = .07f, Counted = .12f, Brightest = .9f;
        private const double Second = 1.06; // the gate has 1.05

        /// <summary>
        /// The gate lets so many places have a fourth flash, all together no larger than <see cref="FlashGuard.Area"/>. <see cref="Kept"/> of them the fire does not
        /// give away by itself, for what turns whatever it does. And <see cref="Others"/> are never used: Impact lays other things there too.
        /// </summary>
        private const int Kept = 7, Others = 5;

        /// <summary>A place that would lose less than this needs none of them.</summary>
        private const float WorthOne = .3f;

        /// <summary>Fire flickers. What is less than this and goes back on what came within the last second waits, so that the next blow still has its turn.</summary>
        private const float WorthATurn = .2f;

        /// <summary>With fewer flashes no place gets stronger than this, by light or cover.</summary>
        private const float Calm = .2f;

        /// <summary>A piece takes its shares from the places round it. So a place that may have nothing asks for less than that, and one beside it for more than all, until each has what it may.</summary>
        private const float Least = -4, Most = 2.5f;
        private const float Faster = 1.8f;
        private const int Rounds = 14, Patience = 3, Steps = 12;

        private readonly Item[] _items;
        private readonly Entry[] _entries;
        private readonly Map _map = new Map(), _all = new Map(), _held = new Map();
        private readonly LightMap _places = new LightMap(); // only for where they are
        private readonly float[] _share = new float[LightGate.Places], _may = new float[LightGate.Places], _loses = new float[LightGate.Places], _full = new float[LightGate.Places];
        private readonly float[] _black = new float[LightGate.Places], _part = new float[LightGate.Places]; // what the eyes saw last, all together
        private readonly Lights _behind = new Lights(), _over = new Lights(), _on = new Lights();
        private readonly Eye[] _eyes = new Eye[LightGate.Places * Grounds];
        private readonly double[] _turns = new double[LightGate.Places * Grounds * Turns]; // the last ones first
        private readonly bool[] _isFree = new bool[LightGate.Places], _isHeld = new bool[LightGate.Places], _isWrong = new bool[LightGate.Places], _isSharp = new bool[LightGate.Places];
        private readonly (int At, float There, float Hot)[] _found = new (int, float, float)[LightGate.Places];
        private int _finds, _count, _end, _most;
        private double _now;
        private float _wide = 60, _high = 60, _left, _top;

        public PaintedLimit(int most)
        {
            (_items, _entries) = (new Item[most], new Entry[most * 8]);
            Forget();
        }

        public void Forget()
        {
            for (var i = 0; i < _eyes.Length; i++) _eyes[i] = new Eye { Far = i % Grounds / (Grounds - 1f), From = i % Grounds / (Grounds - 1f) };
            for (var i = 0; i < _turns.Length; i++) _turns[i] = double.NegativeInfinity;
            Array.Clear(_black, 0, _black.Length);
            Fill(_part, 1);
            Fill(_share, 1);
            _behind.Forget();
            _over.Forget();
            _on.Forget();
        }

        /// <summary>A new picture. The clock is a real one.</summary>
        /// <param name="view">The places are those of the glass, as for the gate: when the camera is near, less of the field lies in each.</param>
        /// <param name="behind">The dark and all else that lies behind the fire in this picture.</param>
        /// <param name="on">What else lies on the ones who are hit. The fire comes over it.</param>
        /// <param name="over">What lies over the fire.</param>
        public void Begin(double now, FieldLayout layout, in FieldView view, LightMap behind, LightMap on, LightMap over)
        {
            (_now, _count, _end) = (now, 0, 0);
            _places.Fit(layout.Width, layout.FieldHeight);
            _most = (int)(FlashGuard.Area * LightGate.Places / (layout.Width * layout.FieldHeight));
            _places.See(view);
            (_wide, _high) = (_places.Wide, _places.High);
            var (left, top) = _places.MiddleOf(0, 0);
            (_left, _top) = (left - (_wide / 2), top - (_high / 2));
            _behind.Wants(behind);
            _over.Wants(over);
            _on.Wants(on);
        }

        /// <summary>A spark, a line or a glow wants to be there.</summary>
        /// <param name="x">Its share is that of this place, and <paramref name="y"/>: pieces that are one shape have one.</param>
        /// <returns>No: there is no room to count it, so it must not be shown.</returns>
        public bool Sparks(in EffectQuad quad, float x, float y, bool isKept = false)
        {
            if (!HasRoom()) return false;
            Find(quad);
            var tint = EffectSheet.Tints[(int)quad.Element];
            float light = tint * quad.Light, core = (tint + ((1 - tint) * .65f)) * quad.Core;
            _items[_count++] = new Item { A = SpotAt(x, y), IsSpark = true, IsKept = isKept, IsBetween = quad.IsBetween, First = _end, End = _end + _finds, Own = 1 };
            for (var i = 0; i < _finds; i++) _entries[_end++] = new Entry { At = _found[i].At, Cover = _found[i].There * quad.Cover, Light = (light * _found[i].There) + (core * _found[i].Hot) };
            return true;
        }

        /// <summary>A painted piece wants to be there.</summary>
        /// <param name="cover">How much of the piece is covered when all of it is there, and what light it brings as Impact counts it.</param>
        /// <returns>As for a spark.</returns>
        public bool Wants(in EffectQuad quad, float cover, float light, bool isKept = false)
        {
            if (!HasRoom()) return false;
            Find(quad);
            ref readonly var p = ref quad.Painted;
            _items[_count++] = new Item
            {
                A = SpotAt(p.A.X, p.A.Y),
                B = SpotAt(p.B.X, p.B.Y),
                C = SpotAt(p.C.X, p.C.Y),
                D = SpotAt(p.D.X, p.D.Y),
                Middle = MiddleOf(quad.X, quad.Y),
                IsSmall = IsSmall(quad),
                IsKept = isKept,
                IsBetween = quad.IsBetween,
                StrongA = p.A.Rim,
                StrongB = p.B.Rim,
                StrongC = p.C.Rim,
                StrongD = p.D.Rim,
                First = _end,
                End = _end + _finds,
                Own = 1,
            };
            for (var i = 0; i < _finds; i++) _entries[_end++] = new Entry { At = _found[i].At, Cover = _found[i].There * cover, Light = _found[i].There * light };
            return true;
        }

        private bool HasRoom() => _count < _items.Length && _entries.Length - _end >= LightGate.Places;

        /// <summary>All of it is there: from here on <see cref="At"/> and <see cref="Stays"/> say how much of it may be shown.</summary>
        public void Solve(bool isCalm)
        {
            Fill(_share, 1);
            Array.Clear(_isHeld, 0, _isHeld.Length);
            Array.Clear(_isSharp, 0, _isSharp.Length);
            Lay(_all, false, true);
            for (var i = 0; i < _isHeld.Length; i++) _isHeld[i] = true;
            Lay(_held, true, false);
            Array.Clear(_isHeld, 0, _isHeld.Length);
            if (!Allow(isCalm))
            {
                // Something that comes behind it turns too much alone. Then the gate holds that back, and the fire comes without it.
                _behind.StaysAsItWas();
                Array.Clear(_isHeld, 0, _isHeld.Length);
                Allow(isCalm);
            }
            for (var i = 0; i < _share.Length; i++) _share[i] = _isHeld[i] ? 0 : _may[i];
            for (var round = 0; round < Rounds; round++)
            {
                Lay(_map, true, true);
                if (!Correct(round)) return;
            }
            // Nothing helps: then nothing new comes.
            for (var i = 0; i < _share.Length; i++) (_isHeld[i], _share[i]) = (true, 0);
        }

        /// <summary>
        /// What may be in each place: all that wants to be there, or as much of it as the gate allows, or else what is there from the picture before.
        /// </summary>
        /// <returns>False: more places than may have a fourth flash get one whatever the fire does.</returns>
        private bool Allow(bool isCalm)
        {
            for (var i = 0; i < LightGate.Places; i++) _may[i] = isCalm ? Math.Min(1, Calm / Math.Max(Calm, _all.StrongAt(i))) : 1;
            FitTheField();
            var free = _most - Kept;
            for (var i = 0; i < LightGate.Places; i++)
            {
                (_loses[i], _isFree[i]) = (0, false);
                if (IsUsed(i))
                {
                    (_isFree[i], free) = (true, free - 1);
                    continue;
                }
                if (IsWell(i, _may[i]))
                {
                    _isHeld[i] = Change(i, _may[i]) < WorthATurn && IsATurn(i, _may[i]);
                    continue;
                }
                var most = _may[i];
                var least = Math.Max(_held.Light[i] / Math.Max(.001f, _all.Light[i]), (1 - _held.Stays[i]) / Math.Max(.001f, 1 - _all.Stays[i])); // less than there was is no better than to stay
                var isFound = false;
                for (var k = Steps - 1; k > 0 && !isFound && most * k / Steps > least; k--)
                    if (IsWell(i, most * k / Steps)) (_may[i], isFound) = (most * k / Steps, true);
                if (!isFound)
                {
                    // Something else turns here, whatever the fire does.
                    if (!IsWell(i, _held.Light[i], 1 - _held.Stays[i]))
                    {
                        (_isFree[i], free) = (true, free - 1);
                        continue;
                    }
                    _isHeld[i] = true;
                }
                _loses[i] = isFound ? (most - _may[i]) * _all.StrongAt(i) : Change(i, most);
                _full[i] = most;
            }
            var isWell = free >= -Kept;
            // Those that would lose most are let go on.
            for (; free > 0; free--)
            {
                var best = 0;
                for (var i = 1; i < LightGate.Places; i++)
                    if (_loses[i] > _loses[best]) best = i;
                if (_loses[best] < WorthOne) break;
                (_may[best], _loses[best], _isFree[best], _isHeld[best]) = (_full[best], 0, true, false);
            }
            return isWell;
        }

        /// <summary>No nearly white screen: the light of the whole field and of each half of it, and how many places are nearly white (<see cref="FireLimits"/>).</summary>
        private void FitTheField()
        {
            var share = 1f;
            for (var half = 0; half < 5; half++)
            {
                float light = 0, places = 0;
                for (var i = 0; i < LightGate.Places; i++)
                {
                    if ((half == 1 && i % LightGate.Columns >= LightGate.Columns / 2) || (half == 2 && i % LightGate.Columns < LightGate.Columns / 2) || (half == 3 && i >= LightGate.Places / 2) || (half == 4 && i < LightGate.Places / 2)) continue;
                    (light, places) = (light + (_all.Light[i] * _may[i]), places + 1);
                }
                share = Math.Min(share, (half > 0 ? FireLimits.OverAHalf : FireLimits.OverTheField) * places / Math.Max(.001f, light));
            }
            var white = 0;
            for (var i = 0; i < LightGate.Places; i++)
            {
                _may[i] *= share;
                if (_all.Light[i] * _may[i] <= FireLimits.NearlyWhite || ++white <= (int)(FireLimits.WhiteShare * LightGate.Places)) continue;
                _may[i] = FireLimits.NearlyWhite / _all.Light[i];
            }
        }

        /// <summary>Brings each place nearer to what it may have. A piece lies on more than one, so none gets it at once.</summary>
        /// <returns>False: all is well.</returns>
        private bool Correct(int round)
        {
            var full = 0;
            for (var i = 0; i < LightGate.Places; i++)
            {
                float has = _map.Light[i] + 1 - _map.Stays[i], all = _all.Light[i] + 1 - _all.Stays[i], should = _isHeld[i] ? _held.Light[i] + 1 - _held.Stays[i] : all * _may[i];
                var isFull = IsUsed(i) || !IsWell(i, _map.Light[i], 1 - _map.Stays[i]);
                if (isFull) full++;
                _isWrong[i] = isFull && !_isFree[i];
                if (_isSharp[i] || _isHeld[i] || all <= .001f || (!_isWrong[i] && has >= should)) continue;
                _share[i] = Math.Min(Most, Math.Max(Least, _share[i] + (Faster * (should - has) / all)));
            }
            // Better a few more than nothing new at all.
            if (full <= (round > Patience + 5 ? _most : _most - Others)) return round < 2;
            if (round < Patience) return true;
            for (var i = 0; i < LightGate.Places; i++)
            {
                if (!_isWrong[i]) continue;
                if (!_isSharp[i]) (_isSharp[i], _share[i]) = (true, _isHeld[i] ? 0 : _may[i]);
                else if (round > Patience + 2 && !_isHeld[i]) Hold(i);
            }
            Dampen(round > Patience + 4 ? 0 : .5f);
            return true;

            void Hold(int place) => (_isHeld[place], _share[place]) = (true, 0);
        }

        /// <summary>What is larger than a place, as a glow is, has a share of its own too: where one of its places may not have it, it gets weaker as a whole.</summary>
        private void Dampen(float share)
        {
            for (var i = 0; i < _count; i++)
            {
                ref var item = ref _items[i];
                if (item.IsKept || item.End - item.First < 2) continue;
                for (var k = item.First; k < item.End; k++)
                {
                    if (!_isWrong[_entries[k].At] || (_entries[k].Cover + _entries[k].Light) * item.Own < Step / 4) continue;
                    item.Own *= share;
                    break;
                }
            }
        }

        /// <summary>What is left of something larger than a place, beside the share of its places.</summary>
        /// <param name="item">Counted from <see cref="Begin"/> on.</param>
        public float Own(int item) => _items[item].Own;

        /// <summary>Six turns within a second: such a place counts for the gate whatever happens there.</summary>
        private bool IsUsed(int place)
        {
            for (var g = 0; g < Grounds; g++)
                if (_now - _turns[(((place * Grounds) + g) * Turns) + IsUsedUp] < Second) return true;
            return false;
        }

        /// <summary>The question of the gate, for one place with such a share of all that wants to be there.</summary>
        private bool IsWell(int place, float share) => IsWell(place, _all.Light[place] * share, (1 - _all.Stays[place]) * share);

        private float Change(int place, float share) =>
            Math.Max(Math.Abs((_all.Light[place] * share) - _held.Light[place]), Math.Abs(((1 - _all.Stays[place]) * share) - 1 + _held.Stays[place]));

        /// <summary>Here it would turn back what turned within the last second.</summary>
        private bool IsATurn(int place, float share)
        {
            float cover = (1 - _all.Stays[place]) * share, black = (((_behind.Light[place] * (1 - cover)) + (_all.Light[place] * share)) * _over.Stays[place]) + _over.Light[place], part = _behind.Stays[place] * (1 - cover) * _over.Stays[place];
            for (var g = 0; g < Grounds; g++)
            {
                var at = (place * Grounds) + g;
                if (_now - _turns[at * Turns] < Second && TurnOf(_eyes[at], LightOn(black, part, g)) != 0) return true;
            }
            return false;
        }

        private bool IsWell(int place, float light, float cover)
        {
            var isLess = light <= _on.LightWas[place] + 1e-6f && 1 - cover >= _on.StaysWas[place] - 1e-6f && _behind.IsLess(place) && _over.IsLess(place);
            var isBare = _part[place] > 1 - Step && _black[place] < Step;
            var must = isLess ? GetsLess : isBare ? Comes : ComesOnTop;
            var black = (((_behind.Light[place] * (1 - cover)) + light) * _over.Stays[place]) + _over.Light[place];
            var part = _behind.Stays[place] * (1 - cover) * _over.Stays[place];
            for (var g = 0; g < Grounds; g++)
            {
                var at = (place * Grounds) + g;
                if (TurnOf(_eyes[at], LightOn(black, part, g)) != 0 && _now - _turns[(at * Turns) + must] < Second) return false;
            }
            return true;
        }

        private static float LightOn(float black, float part, int ground) => Math.Min(Brightest, black + (part * ground / (Grounds - 1)));

        private static int TurnOf(in Eye eye, float light) => eye.Way >= 0 && light < eye.Far - Step ? -1 : eye.Way <= 0 && light > eye.Far + Step ? 1 : 0;

        /// <summary>This picture is on the glass, whatever the gate or the limits did to it.</summary>
        public void See(LightMap behind, LightMap on, LightMap over)
        {
            _behind.Was(behind);
            _on.Was(on);
            _over.Was(over);
            for (var i = 0; i < LightGate.Places; i++)
            {
                _black[i] = (((behind.Adds[i] * on.Stays[i]) + on.Adds[i]) * over.Stays[i]) + over.Adds[i];
                _part[i] = behind.Stays[i] * on.Stays[i] * over.Stays[i];
                for (var g = 0; g < Grounds; g++)
                {
                    var at = (i * Grounds) + g;
                    ref var eye = ref _eyes[at];
                    var light = LightOn(_black[i], _part[i], g);
                    var turn = TurnOf(eye, light);
                    if (turn != 0)
                    {
                        (eye.From, eye.Far, eye.Way) = (eye.Far, light, turn);
                        for (var k = Turns - 1; k > 0; k--) _turns[(at * Turns) + k] = _turns[(at * Turns) + k - 1];
                        _turns[at * Turns] = _now;
                    }
                    else if ((light - eye.Far) * eye.Way > 0)
                    {
                        // Further the same way: as late as the moment in which it was large enough for everybody to see.
                        if (Math.Abs(eye.Far - eye.From) < Counted) _turns[at * Turns] = _now;
                        eye.Far = light;
                    }
                }
            }
        }

        private static void Fill(float[] map, float with)
        {
            for (var i = 0; i < map.Length; i++) map[i] = with;
        }

        /// <summary>All of it, with the shares as they are now: what lies behind the enemy, and then what lies before him.</summary>
        private void Lay(Map map, bool isKept, bool isNew)
        {
            for (var i = 0; i < LightGate.Places; i++) (map.Light[i], map.Stays[i]) = (_on.Light[i], _on.Stays[i]);
            for (var i = 0; i < _count * 2; i++)
            {
                ref var item = ref _items[i % _count];
                if (item.IsBetween != (i >= _count) || !(item.IsKept ? isKept : isNew)) continue;
                var share = item.IsSpark ? Of(item, item.A) * item.Own : ((Strong(item, item.A, item.StrongA) + Strong(item, item.B, item.StrongB) + Strong(item, item.C, item.StrongC) + Strong(item, item.D, item.StrongD)) / 4);
                if (share <= 0) continue;
                for (var k = item.First; k < item.End; k++)
                {
                    ref var entry = ref _entries[k];
                    var goes = Math.Min(item.IsSpark ? EffectSheet.HidesAtMost : EffectSheet.PaintedHidesAtMost, entry.Cover * share);
                    (map.Light[entry.At], map.Stays[entry.At]) = ((map.Light[entry.At] * (1 - goes)) + (entry.Light * share), map.Stays[entry.At] * (1 - goes));
                }
            }
        }

        private float Strong(in Item item, in Spot spot, float strong) => Math.Min(EffectSheet.PaintedHidesAtMost, strong * item.Own * Of(item, spot));

        private float Of(in Item item, in Spot spot) => item.IsKept ? !item.IsSmall ? _isHeld[Nearest(spot)] ? 1 : 0 : _isHeld[Nearest(item.Middle)] ? 1 : _isSharp[Nearest(item.Middle)] ? 0 : HeldIn(spot) : item.IsSmall ? New(item.Middle, spot) : Of(spot);

        private float New(in Spot middle, in Spot spot) => _isSharp[Nearest(middle)] ? Of(middle) : Math.Min(Of(middle), Of(spot));

        private static int Nearest(in Spot spot) => spot.At + (spot.Right > .5f ? 1 : 0) + (spot.Low > .5f ? LightGate.Columns : 0);

        /// <summary>Here the fire of the picture before stays. For each corner it is yes or no: a share of a share would wear it away.</summary>
        public bool Stays(float x, float y) => _isHeld[Nearest(SpotAt(x, y))];

        /// <summary>
        /// Smaller than a place: the gate counts all of it in the one where its middle is. So it has no more than the share of this place, and nothing comes into one that
        /// may have nothing. Its corners fade toward such a place, and what stays there fades out over this one, or one would see where the places end. Where
        /// that alone is a flash too many the edge is sharp.
        /// </summary>
        public bool IsSmall(in EffectQuad quad) => quad.Width * quad.Height * quad.Flat < _wide * _high;

        /// <summary>None of it is on the glass.</summary>
        public bool IsOutside(in EffectQuad quad)
        {
            var reach = (quad.Width + quad.Height) / 2;
            return quad.X + reach < _left || quad.Y + reach < _top || quad.X - reach > _left + (_wide * LightGate.Columns) || quad.Y - reach > _top + (_high * LightGate.Rows);
        }

        /// <summary>A piece this large is small.</summary>
        public float Place => Math.Min(_wide, _high) * .97f;

        /// <summary>The share of a small piece whose middle is at <paramref name="x"/> and <paramref name="y"/>, in one of its corners.</summary>
        public float Small(float x, float y, in PaintedCorner corner, bool isKept) => Of(new Item { IsSmall = true, IsKept = isKept, Middle = MiddleOf(x, y) }, SpotAt(corner.X, corner.Y));

        private Spot MiddleOf(float x, float y)
        {
            var spot = SpotAt(x, y);
            return new Spot { At = spot.At, Right = spot.Right > .5f ? 1 : 0, Low = spot.Low > .5f ? 1 : 0 };
        }

        /// <summary>As <see cref="Stays"/>, but beside the place that stays it fades out.</summary>
        private float HeldIn(in Spot spot)
        {
            int at = spot.At, below = at + LightGate.Columns;
            float above = One(at) + ((One(at + 1) - One(at)) * spot.Right), under = One(below) + ((One(below + 1) - One(below)) * spot.Right);
            return above + ((under - above) * spot.Low);

            float One(int place) => _isHeld[place] ? 1 : 0;
        }

        /// <summary>The share that may be shown here. Between the places it goes over from one to the other.</summary>
        public float At(float x, float y) => Of(SpotAt(x, y));

        /// <summary>From one place to the next it goes over quickly, or every place that may have nothing would take half of those round it.</summary>
        private static float Steep(float part) => Math.Min(1, Math.Max(0, ((part - .5f) * 3) + .5f));

        private Spot SpotAt(float x, float y)
        {
            float across = Math.Min(LightGate.Columns - 1.001f, Math.Max(0, ((x - _left) / _wide) - .5f)), down = Math.Min(LightGate.Rows - 1.001f, Math.Max(0, ((y - _top) / _high) - .5f));
            int column = (int)across, row = (int)down;
            return new Spot { At = (row * LightGate.Columns) + column, Right = Steep(across - column), Low = Steep(down - row) };
        }

        private float Of(in Spot spot)
        {
            var map = _share;
            int at = spot.At, below = at + LightGate.Columns;
            float above = map[at] + ((map[at + 1] - map[at]) * spot.Right), under = map[below] + ((map[below + 1] - map[below]) * spot.Right);
            return Math.Min(1, Math.Max(0, above + ((under - above) * spot.Low)));
        }

        /// <summary>Which places something lies on, and how much of its shape is there: as LightPainter in Impact counts it. Something small is all in one of them.</summary>
        private void Find(in EffectQuad quad)
        {
            _finds = 0;
            var shape = EffectAtlas.CoarseOf(quad.Cell);
            var share = quad.Width * quad.Height * quad.Flat / (_wide * _high);
            if (IsSmall(quad))
            {
                var ((column, last), (row, lowest)) = (_places.Across(quad.X - (_wide / 2), quad.X + (_wide / 2)), _places.Down(quad.Y - (_high / 2), quad.Y + (_high / 2)));
                if (column <= last && row <= lowest) _found[_finds++] = ((row * LightGate.Columns) + column, shape[EffectAtlas.CoarseMean] * share, shape[EffectAtlas.CoarseMean + 1] * share);
                return;
            }
            var turn = quad.Turn * (float)Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), wide = (Math.Abs(cos) * quad.Width) + (Math.Abs(sin) * quad.Height), high = ((Math.Abs(sin) * quad.Width) + (Math.Abs(cos) * quad.Height)) * quad.Flat;
            var ((left, right), (top, bottom)) = (_places.Across(quad.X - (wide / 2), quad.X + (wide / 2)), _places.Down(quad.Y - (high / 2), quad.Y + (high / 2)));
            for (var y = top; y <= bottom; y++)
                for (var x = left; x <= right; x++)
                {
                    var (middleX, middleY) = _places.MiddleOf(x, y);
                    float aside = middleX - quad.X, up = (quad.Y - middleY) / quad.Flat, u = (((aside * cos) + (up * sin)) / quad.Width) + .5f, v = (((up * cos) - (aside * sin)) / quad.Height) + .5f;
                    if (!(u >= 0 && u < 1 && v >= 0 && v < 1)) continue;
                    if (quad.IsMirrored) u = Math.Max(0, .99999f - u);
                    var at = (((int)(v * EffectAtlas.Fine) * EffectAtlas.Fine) + (int)(u * EffectAtlas.Fine)) * 2;
                    if (shape[at] > 0 || shape[at + 1] > 0) _found[_finds++] = ((y * LightGate.Columns) + x, shape[at], shape[at + 1]);
                }
        }

        /// <summary>A piece, and where in the list its places are.</summary>
        private struct Item
        {
            public Spot A, B, C, D, Middle;
            public float StrongA, StrongB, StrongC, StrongD;
            public bool IsSpark, IsKept, IsBetween, IsSmall;
            public int First, End;
            public float Own;
        }

        /// <summary>Between the middles of four places: the upper left one, and how far on to the others.</summary>
        private struct Spot
        {
            public int At;
            public float Right, Low;
        }

        private struct Entry
        {
            public int At;
            public float Cover, Light;
        }

        /// <summary>For each place the light that came and how much of what is behind it stays.</summary>
        private sealed class Map
        {
            public readonly float[] Light = new float[LightGate.Places], Stays = new float[LightGate.Places];

            public float StrongAt(int place) => Math.Max(Light[place], 1 - Stays[place]);
        }

        /// <summary>What others lay on the glass, now and in the picture before.</summary>
        private sealed class Lights
        {
            public readonly float[] Light = new float[LightGate.Places], Stays = new float[LightGate.Places], LightWas = new float[LightGate.Places], StaysWas = new float[LightGate.Places];

            public void Wants(LightMap map) => (_, _) = (Copy(map.Adds, Light), Copy(map.Stays, Stays));
            public void Was(LightMap map) => (_, _) = (Copy(map.Adds, LightWas), Copy(map.Stays, StaysWas));
            public bool IsLess(int place) => Light[place] <= LightWas[place] && Stays[place] >= StaysWas[place];

            public void StaysAsItWas()
            {
                Array.Copy(LightWas, Light, Light.Length);
                Array.Copy(StaysWas, Stays, Stays.Length);
            }

            public void Forget()
            {
                Array.Clear(Light, 0, Light.Length);
                Array.Clear(LightWas, 0, LightWas.Length);
                Fill(Stays, 1);
                Fill(StaysWas, 1);
            }

            private static bool Copy(float[] from, float[] to)
            {
                Array.Copy(from, to, from.Length);
                return true;
            }
        }

        /// <summary>How bright a place is on one ground: which way it goes, how far it came and from where.</summary>
        private struct Eye
        {
            public int Way;
            public float Far, From;
        }
    }
}
