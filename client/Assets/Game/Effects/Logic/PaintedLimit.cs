using System;
using Game.BattleView;

namespace Game.Effects
{
    /// <summary>
    /// How strong painted fire may be (ruling R103: film 7 sets the limits, and passes them unchanged). It has drawing in it, dark beside bright: so the whole counts and not a single
    /// place, as an even veil does. Film 7 has at the most .32 of light over the field, .41 over a half of it, and 34 of 324 places nearly white. How much of the field is hidden has
    /// no limit: at the end of the SuperArts the film hides .98 of it behind the enemy, and he can be made out. What lies before him is thinned (PaintedShow, Shield).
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
        /// Places that turn whatever the fire does can take from those, but <see cref="Spare"/> always stay free.
        /// </summary>
        private const int Kept = 7, Others = 5, OfACrowd = 11, Spare = 3;

        /// <summary>A place that would lose less than this needs none of them.</summary>
        private const float WorthOne = .3f;

        /// <summary>Fire flickers. What is less than this and goes back on what came within the last second waits, so that the next blow still has its turn.</summary>
        private const float WorthATurn = .2f;

        /// <summary>With fewer flashes no place gets stronger than this, by light or cover.</summary>
        private const float Calm = .18f;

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
        private int _finds, _count, _end, _most, _allowed;
        private double _now;
        private float _ofACut = 1;
        private bool _isCalm;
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
            Fill(_sparks, 1);
            Fill(_sparksWere, 1);
            _behind.Forget();
            _over.Forget();
            _on.Forget();
        }

        /// <summary>Within a second the last blow of an ability comes, the strongest one. Of the turns that a place may have so many stay for it.</summary>
        public bool IsSaving { get; set; }

        private const int Saved = 1;

        /// <summary>More than one paints. A piece is counted in one place, and a little of it lies over the next: with many over each other that can be one more flash, so more places are left out.</summary>
        public bool IsCrowd { get; set; }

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
        /// <returns>No: there is no room to count it, so it must not be shown.</returns>
        public bool Sparks(in EffectQuad quad, bool isKept = false)
        {
            if (!HasRoom()) return false;
            Find(quad);
            var tint = EffectSheet.Tints[(int)quad.Element];
            float light = tint * quad.Light, core = (tint + ((1 - tint) * .65f)) * quad.Core;
            _items[_count++] = new Item { A = SpotAt(quad.X, quad.Y), Middle = Found(), IsSmall = _finds == 1, IsSpark = true, IsCut = quad.Cell == EffectCell.Leaf, IsKept = isKept, IsBetween = quad.IsBetween, First = _end, End = _end + _finds, Own = 1 };
            for (var i = 0; i < _finds; i++) _entries[_end++] = new Entry { At = _found[i].At, Cover = _found[i].There * quad.Cover, Light = (light * _found[i].There) + (core * _found[i].Hot) };
            return true;
        }

        /// <summary>A painted piece wants to be there. It lies in one place and no more (<see cref="PaintedShow"/>, Put).</summary>
        /// <param name="cover">How much of the piece is covered when all of it is there, and what light it brings as Impact counts it.</param>
        /// <param name="there">So much of all that is there without this limit.</param>
        /// <param name="isWhole">All of it, in each corner: then it can burn away from an edge.</param>
        /// <param name="isWorn">It stayed before, and its edge has gone out toward what burns beside it. Once more in each picture would wear it away.</param>
        /// <returns>As for a spark.</returns>
        public bool Wants(in EffectQuad quad, float cover, float light, float there, bool isWhole, bool isKept = false, bool isWorn = false)
        {
            if (!HasRoom()) return false;
            Find(quad);
            if (_finds != 1) return false;
            _items[_count++] = new Item { IsSmall = true, IsKept = isKept, IsWorn = isWorn, IsBetween = quad.IsBetween, IsWhole = isWhole, First = _end, End = _end + 1, Own = there };
            _entries[_end++] = new Entry { At = _found[0].At, Cover = _found[0].There * cover, Light = _found[0].There * light };
            return true;
        }

        private bool HasRoom() => _count < _items.Length && _entries.Length - _end >= LightGate.Places;

        /// <summary>One answer for the whole fire (ruling R107): all of it comes, or what was there stays.</summary>
        public void Solve(bool isCalm)
        {
            (_isCalm, _ofACut) = (isCalm, isCalm ? Calm / 2 : 1);
            Fill(_share, 1);
            Fill(_may, 1);
            All(_isSharp, true);
            All(_isHeld, false);
            Lay(_all, false, true);
            if (isCalm) BeCalm();
            FitTheField();
            var share = 1f;
            for (var i = 0; i < _may.Length; i++) share = Math.Min(share, _may[i]);
            _calmShare = share;
            var allowed = _most - Others;
            _fireStays = false;
            var comes = LetTheSparksWait(share, allowed);
            Dbg = Say(comes);
            if (comes <= allowed) return;
            _fireStays = true;
            var stays = LetTheSparksWait(0, allowed);
            Stood++;
            if (comes > Math.Max(allowed, Math.Min(_most - Spare, stays))) return;
            Stood--;
            _fireStays = false;
            LetTheSparksWait(share, allowed);
        }

        private bool _fireStays;
        public string Dbg = "";
        private string Say(int comes)
        {
            int used = 0; var many = new int[8]; var was = 0; var ways = new System.Collections.Generic.List<string>();
            for (var i = 0; i < LightGate.Places; i++)
            {
                if (IsUsed(i)) { used++; continue; }
                float l = _map.Light[i], c = 1 - _map.Stays[i];
                bool a = IsWell(i, l, c, _behind.Light[i], _behind.Stays[i], _behind.IsLess(i), 0), b = IsWell(i, l, c, _behind.LightWas[i], _behind.StaysWas[i], true, 0);
                if (!b && a) was++;
                if (a && b) continue;
                var most = 0;
                for (var g = 0; g < Grounds; g++) { var n = 0; for (var k = 0; k < Turns; k++) if (_now - _turns[(((i * Grounds) + g) * Turns) + k] < Second) n++; most = Math.Max(most, n); }
                many[most]++;
                if (ways.Count < 2) ways.Add($"[{i % 18},{i / 18} l{l:0.00} c{c:0.00} lwas{_on.LightWas[i]:0.00} swas{_on.StaysWas[i]:0.00} b{_behind.Light[i]:0.00}/{_behind.Stays[i]:0.00} was {_behind.LightWas[i]:0.00}/{_behind.StaysWas[i]:0.00} on {_on.Light[i]:0.00}/{_on.Stays[i]:0.00} seen {_black[i]:0.00}/{_part[i]:0.00}]");
            }
            return $"{comes} used {used} onlywas {was} turns {string.Join("/", many)} {string.Join("", ways)}";
        }

        /// <summary>
        /// Sparks and glows come and go all the time, and the blows need the turns. So a spark is paler where it would begin a turn: as long as a blow is to come within a second, and else
        /// where there was more than one. It is a line and no part of a picture, so nobody sees where a place ends.
        /// </summary>
        /// <returns>So many places would have a flash too many.</returns>
        private int LetTheSparksWait(float share, int allowed)
        {
            _ = allowed;
            Fill(_share, share > 0 ? share : 1);
            All(_isHeld, false);
            Fill(_sparks, 0);
            Lay(_held, _fireStays, !_fireStays);
            for (var i = 0; i < _sparks.Length; i++) _sparks[i] = Math.Min(1, _sparksWere[i] + Recovers);
            Lay(_map, true, true);
            for (var round = 0; round < 3; round++)
            {
                for (var i = 0; i < _sparks.Length; i++)
                {
                    float light = _held.Light[i], stays = _held.Stays[i], more = _map.Light[i] - light, less = stays - _map.Stays[i];
                    if (_sparks[i] <= 0 || (Math.Abs(more) < 1e-4f && Math.Abs(less) < 1e-4f)) continue;
                    var part = 8;
                    while (part > 0 && !IsQuiet(i, light + (more * part / 8), stays - (less * part / 8))) part--;
                    _sparks[i] *= part / 8f;
                }
                Lay(_map, true, true);
            }
            return FullForTheGate(_map);
        }

        /// <summary>Pale at once and strong again slowly, or it would flutter.</summary>
        private const float Recovers = .04f;

        private readonly float[] _sparks = new float[LightGate.Places], _sparksWere = new float[LightGate.Places];

        private bool IsQuiet(int place, float light, float staysHere)
        {
            float black = (((_behind.Light[place] * staysHere) + light) * _over.Stays[place]) + _over.Light[place], part = _behind.Stays[place] * staysHere * _over.Stays[place];
            for (var g = 0; g < Grounds; g++)
            {
                var at = (place * Grounds) + g;
                if (TurnOf(_eyes[at], LightOn(black, part, g)) != 0 && (IsSaving || _now - _turns[(at * Turns) + 1] < Second)) return false;
            }
            return true;
        }

        /// <summary>A line can cross several places, and has what the poorest of them allows.</summary>
        private float OfASpark(in Item item)
        {
            var share = 1f;
            for (var k = item.First; k < item.End; k++)
                if (_entries[k].Light + _entries[k].Cover > .01f) share = Math.Min(share, _sparks[_entries[k].At]);
            return share;
        }

        public int Stood { get; private set; }

        private static void All(bool[] map, bool with)
        {
            for (var i = 0; i < map.Length; i++) map[i] = with;
        }

        public void SolveOld(bool isCalm)
        {
            (_isCalm, _ofACut) = (isCalm, isCalm ? Calm / 2 : 1);
            Fill(_share, 1);
            Array.Clear(_isHeld, 0, _isHeld.Length);
            Array.Clear(_isSharp, 0, _isSharp.Length);
            Lay(_all, false, true);
            for (var i = 0; i < _isHeld.Length; i++) _isHeld[i] = true;
            Lay(_held, true, false);
            // Places that are full whatever the fire does count for the gate also when all of it stands still. So to stand still because of them helps nobody.
            _allowed = IsCrowd ? _most - OfACrowd : Math.Max(_most - Others, Math.Min(_most - Spare, FullForTheGate(_held)));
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
            if (isCalm) BeCalm();
            else Fill(_may, 1);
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
                    _isHeld[i] = _all.StrongAt(i) > Step && Change(i, _may[i]) < WorthATurn && IsATurn(i, _may[i]); // a scrap alone does not wait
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

        /// <summary>
        /// Many fires over each other hide nearly all even when each is thin, so what counts is their sum. And a piece can reach over into the next place, so the strongest round it decides.
        /// </summary>
        private void BeCalm()
        {
            Array.Clear(_full, 0, _full.Length);
            for (var i = 0; i < _count; i++)
            {
                ref var item = ref _items[i];
                if (item.IsKept || item.IsCut) continue;
                for (var k = item.First; k < item.End; k++) _full[_entries[k].At] += Math.Max(_entries[k].Cover, _entries[k].Light) * item.Own;
            }
            for (var i = 0; i < LightGate.Places; i++)
            {
                var strong = 0f;
                for (var k = 0; k < 9; k++)
                {
                    int x = (i % LightGate.Columns) + (k % 3) - 1, y = (i / LightGate.Columns) + (k / 3) - 1;
                    if (x >= 0 && y >= 0 && x < LightGate.Columns && y < LightGate.Rows) strong = Math.Max(strong, _full[(y * LightGate.Columns) + x]);
                }
                _may[i] = Calm / Math.Max(Calm, strong);
            }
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
                var isFull = IsUsed(i) || !IsWell(i, _map.Light[i], 1 - _map.Stays[i]);
                if (isFull) full++;
                _isWrong[i] = isFull && !_isFree[i];
            }
            // Better a few more than nothing new at all, and no more than there are when nothing new comes is always well. What was looked at is what comes: nothing changes after this.
            if (round >= 2 && (full <= _allowed || (round > Patience + 2 && FullForTheGate(_map) <= _allowed))) return false;
            for (var i = 0; i < LightGate.Places; i++)
            {
                float has = _map.Light[i] + 1 - _map.Stays[i], all = _all.Light[i] + 1 - _all.Stays[i], should = _isHeld[i] ? _held.Light[i] + 1 - _held.Stays[i] : all * _may[i];
                if (_isCalm || _isSharp[i] || _isHeld[i] || all <= .001f || (!_isWrong[i] && has >= should)) continue;
                _share[i] = Math.Min(Most, Math.Max(Least, _share[i] + (Faster * (should - has) / all)));
            }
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

        /// <summary>
        /// What is saved for the last blow and two backgrounds at once are more than the gate asks for. When there is no room for all of that, its own question decides, for each of the two.
        /// </summary>
        private int FullForTheGate(Map map)
        {
            int now = 0, was = 0;
            for (var i = 0; i < LightGate.Places; i++)
            {
                if (IsUsed(i))
                {
                    (now, was) = (now + 1, was + 1);
                    continue;
                }
                float light = map.Light[i], cover = 1 - map.Stays[i];
                if (!IsWell(i, light, cover, _behind.Light[i], _behind.Stays[i], _behind.IsLess(i), 0)) now++;
                if (!IsWell(i, light, cover, _behind.LightWas[i], _behind.StaysWas[i], true, 0)) was++;
            }
            return Math.Max(now, was);
        }

        /// <summary>What is larger than a place, as a glow is, has a share of its own too: where one of its places may not have it, it gets weaker as a whole.</summary>
        private void Dampen(float share)
        {
            // At last every scrap counts: a place that has to stay, and gets a hair of light all the same, is one that gets brighter.
            var scrap = share > 0 ? Step / 4 : 1e-4f;
            for (var i = 0; i < _count; i++)
            {
                ref var item = ref _items[i];
                if (item.IsKept || item.End - item.First < 2 || (item.IsCut && share > 0)) continue;
                for (var k = item.First; k < item.End; k++)
                {
                    if (!_isWrong[_entries[k].At] || (_entries[k].Cover + _entries[k].Light) * item.Own < scrap) continue;
                    item.Own *= share;
                    break;
                }
            }
        }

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

        /// <summary>
        /// The gate asks each sheet alone when all together are too many, and the shape of whoever is struck can have to wait, or the dark. Then the fire comes over what was there
        /// before. So it must be well over both, or it would have to stand still because of them.
        /// </summary>
        private bool IsWell(int place, float light, float cover) =>
            IsWell(place, light, cover, _behind.Light[place], _behind.Stays[place], _behind.IsLess(place), IsSaving ? Saved : 0) && (_behind.Is(place) || IsWell(place, light, cover, _behind.LightWas[place], _behind.StaysWas[place], true, IsSaving ? Saved : 0));

        private bool IsWell(int place, float light, float cover, float behind, float stays, bool isLess, int saved)
        {
            isLess &= light <= _on.LightWas[place] + 1e-6f && 1 - cover >= _on.StaysWas[place] - 1e-6f && _over.IsLess(place);
            var isBare = _part[place] > 1 - Step && _black[place] < Step;
            var must = (isLess ? GetsLess : isBare ? Comes : ComesOnTop) - saved;
            var black = (((behind * (1 - cover)) + light) * _over.Stays[place]) + _over.Light[place];
            var part = stays * (1 - cover) * _over.Stays[place];
            for (var g = 0; g < Grounds; g++)
            {
                var at = (place * Grounds) + g;
                if (TurnOf(_eyes[at], LightOn(black, part, g)) != 0 && _now - _turns[(at * Turns) + must] < Second) return false;
            }
            return true;
        }

        private static float LightOn(float black, float part, int ground) => Math.Min(Brightest, black + (part * ground / (Grounds - 1)));

        private static int TurnOf(in Eye eye, float light) => eye.Way >= 0 && light < eye.Far - Step ? -1 : eye.Way <= 0 && light > eye.Far + Step ? 1 : 0;

        /// <summary>The gate has said yes to this, though nobody has seen it yet: whether something gets less it now asks against this.</summary>
        /// <param name="behind">Nothing: what lies behind the fire is not settled yet.</param>
        public void IsLetThrough(LightMap on, LightMap? behind)
        {
            _on.Was(on);
            if (behind != null) _behind.Was(behind);
        }

        /// <summary>This picture is on the glass, whatever the gate or the limits did to it.</summary>
        public void See(LightMap behind, LightMap on, LightMap over)
        {
            _behind.Was(behind);
            _on.Was(on);
            _over.Was(over);
            Array.Copy(_sparks, _sparksWere, _sparks.Length);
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
                var share = item.Own * (item.IsSpark ? Of(item, item.A) : Part(item));
                if (share <= 0) continue;
                for (var k = item.First; k < item.End; k++)
                {
                    ref var entry = ref _entries[k];
                    var goes = Math.Min(item.IsSpark ? EffectSheet.HidesAtMost : EffectSheet.PaintedHidesAtMost, entry.Cover * share);
                    (map.Light[entry.At], map.Stays[entry.At]) = ((map.Light[entry.At] * (1 - goes)) + (entry.Light * share), map.Stays[entry.At] * (1 - goes));
                }
            }
        }

        // ---- Painted pieces. Each lies in one place, and where the places meet it is known how much of the fire may be there: more than all of it is all, sooner.

        private const int Nodes = LightGate.Columns + 1;

        /// <summary>From a place that may have nothing the fire comes back within a fifth of the next one.</summary>
        private const float Sure = 5;

        /// <summary>Less than this is nothing, for whoever ends beside it.</summary>
        private const float Bare = .2f;

        /// <summary>
        /// Where the places meet, in places. Not where the gate has it, but up to a quarter of a place beside it: else what stays and what comes would meet in straight
        /// lines, and one would see squares. So a piece lies in one of these bent places, and is counted in the straight one that it belongs to.
        /// </summary>
        private static readonly (float X, float Y)[] Bent = Bend();

        private static (float, float)[] Bend()
        {
            const float most = .36f;
            var nodes = new (float, float)[Nodes * (LightGate.Rows + 1)];
            for (var i = 0; i < nodes.Length; i++)
            {
                int x = i % Nodes, y = i / Nodes;
                var isInside = x > 0 && y > 0 && x < LightGate.Columns && y < LightGate.Rows;
                nodes[i] = isInside ? (x + (most * (EffectShapes.Noise(31, (uint)i) - .5f)), y + (most * (EffectShapes.Noise(32, (uint)i) - .5f))) : (x, y);
            }
            return nodes;
        }

        /// <summary>The corners of a place, one after the other round it, from the upper left down.</summary>
        public static (float X, float Y) CornerOf(int column, int row, int corner) => Bent[((row + (corner is 1 or 2 ? 1 : 0)) * Nodes) + column + (corner >= 2 ? 1 : 0)];

        /// <summary>Where in a bent place something is, 0 to 1.</summary>
        private static (float Right, float Low) Within(int place, float x, float y)
        {
            var node = (place / LightGate.Columns * Nodes) + (place % LightGate.Columns);
            var (a, b, c, d) = (Bent[node], Bent[node + 1], Bent[node + Nodes], Bent[node + Nodes + 1]);
            float right = x - (place % LightGate.Columns), low = y - (place / LightGate.Columns);
            for (var i = 0; i < 4; i++)
            {
                float isX = Mix(Mix(a.X, b.X, right), Mix(c.X, d.X, right), low) - x, isY = Mix(Mix(a.Y, b.Y, right), Mix(c.Y, d.Y, right), low) - y;
                float acrossX = Mix(b.X - a.X, d.X - c.X, low), acrossY = Mix(b.Y - a.Y, d.Y - c.Y, low), downX = Mix(c.X - a.X, d.X - b.X, right), downY = Mix(c.Y - a.Y, d.Y - b.Y, right);
                var all = Math.Max(.1f, (acrossX * downY) - (acrossY * downX));
                (right, low) = (right - (((isX * downY) - (isY * downX)) / all), low - (((acrossX * isY) - (acrossY * isX)) / all));
            }
            return (Math.Min(1, Math.Max(0, right)), Math.Min(1, Math.Max(0, low)));

            static float Mix(float from, float to, float part) => from + ((to - from) * part);
        }

        private readonly float[] _new = new float[Nodes * (LightGate.Rows + 1)], _old = new float[Nodes * (LightGate.Rows + 1)];
        private readonly float[] _newWhole = new float[LightGate.Places], _newThin = new float[LightGate.Places], _oldWhole = new float[LightGate.Places];

        /// <summary>
        /// Where a place that stays as it is meets one that burns, one of them often has nothing. A clean edge there would show the places. So what burns goes out
        /// toward it, not everywhere as soon: the shader takes it away grain by grain.
        /// </summary>
        private void FindTheEdges()
        {
            for (var row = 0; row <= LightGate.Rows; row++)
                for (var column = 0; column <= LightGate.Columns; column++)
                {
                    float all = 0, many = 0, least = Most;
                    bool isWhole = true, isNearHeld = false, isNearBare = false;
                    for (var i = 0; i < 4; i++)
                    {
                        int x = column - (i & 1), y = row - (i >> 1);
                        if (x < 0 || y < 0 || x == LightGate.Columns || y == LightGate.Rows) continue;
                        var place = (y * LightGate.Columns) + x;
                        if (_isHeld[place])
                        {
                            isNearHeld |= _held.StrongAt(place) < Bare;
                            continue;
                        }
                        isNearBare |= _all.StrongAt(place) * _may[place] < Bare;
                        isWhole &= _share[place] >= 1;
                        (all, many, least) = (all + _share[place], many + 1, Math.Min(least, _share[place]));
                    }
                    var node = (row * Nodes) + column;
                    var ragged = .7f * EffectShapes.Noise(77, (uint)node);
                    // With fewer flashes no place may be stronger than it should be, not even at one of its corners.
                    _new[node] = _isCalm ? isNearHeld ? 0 : Math.Max(0, Math.Min(1, least)) : isNearHeld ? ragged : isWhole ? Sure : Math.Max(0, all / many);
                    _old[node] = isNearBare ? ragged : Sure;
                }
            for (var i = 0; i < LightGate.Places; i++)
            {
                (_newWhole[i], _newThin[i], _oldWhole[i]) = (0, 0, 0);
                const int looks = 4;
                for (var k = 0; k < looks * looks; k++)
                {
                    float right = (k % looks + .5f) / looks, low = (k / looks + .5f) / looks;
                    _newWhole[i] += Math.Min(1, Between(_new, i, right, low, false)) / looks / looks;
                    _newThin[i] += Between(_new, i, right, low, true) / looks / looks;
                    _oldWhole[i] += Math.Min(1, Between(_old, i, right, low, false)) / looks / looks;
                }
            }
        }

        private static float Between(float[] nodes, int place, float right, float low, bool isThin)
        {
            var node = ((place / LightGate.Columns) * Nodes) + (place % LightGate.Columns);
            float above = One(node) + ((One(node + 1) - One(node)) * right), under = One(node + Nodes) + ((One(node + Nodes + 1) - One(node + Nodes)) * right);
            return above + ((under - above) * low);

            float One(int at) => isThin ? Math.Min(1, nodes[at]) : nodes[at];
        }

        /// <summary>A painted piece wants less than it said.</summary>
        /// <param name="there">So much of it is there now.</param>
        /// <param name="cover">And of that it covers so much of what it did, and brings so much of the light.</param>
        public void Thin(int item, float there, float cover, float light)
        {
            ref var entry = ref _entries[_items[item].First];
            (_items[item].Own, _items[item].IsWhole) = (there, false);
            (entry.Cover, entry.Light) = (entry.Cover * cover, entry.Light * light);
        }

        /// <summary>How much of a painted piece comes to the glass, on the whole.</summary>
        private float Part(in Item item)
        {
            var place = _entries[item.First].At;
            if (item.IsKept) return _fireStays ? 1 : 0;
            if (_fireStays) return 0;
            return _isSharp[place] ? Math.Min(1, Math.Max(0, _share[place])) : item.IsWhole ? _newWhole[place] : _newThin[place];
        }

        /// <summary>The same for a painted piece that was counted: how much of all that wanted to be there.</summary>
        public float Part(int item) => _items[item].Own <= 0 ? 0 : Part(_items[item]);

        /// <summary>And in one of its corners. It can be more than one: then it is all there before the corner is reached.</summary>
        public float PartAt(int item, float x, float y)
        {
            ref var it = ref _items[item];
            var place = _entries[it.First].At;
            var (right, low) = Within(place, (x - _left) / _wide, (y - _top) / _high);
            if (it.IsKept) return _fireStays ? 1 : 0;
            if (_fireStays) return 0;
            return _isSharp[place] ? Math.Min(1, Math.Max(0, _share[place])) : Between(_new, place, right, low, !it.IsWhole);
        }

        // ---- Lights

        /// <summary>The cut of a blow is there or not: a pale one would be a stain.</summary>
        private float Of(in Item item, in Spot spot) => item.IsCut ? item.IsKept ? 0 : _ofACut : item.IsKept ? 0 : OfASpark(item) * _calmShare;
        private float _calmShare = 1;
        private float OfOld(in Item item, in Spot spot) => item.IsCut ? _ofACut : item.IsKept ? !item.IsSmall ? _isHeld[Nearest(spot)] ? 1 : 0 : _isHeld[Nearest(item.Middle)] ? 1 : _isSharp[Nearest(item.Middle)] ? 0 : HeldIn(spot) : item.IsSmall ? New(item.Middle, spot) : Of(spot);

        private float New(in Spot middle, in Spot spot) => _isSharp[Nearest(middle)] ? Of(middle) : Math.Min(Of(middle), Of(spot));

        private static int Nearest(in Spot spot) => spot.At + (spot.Right > .5f ? 1 : 0) + (spot.Low > .5f ? LightGate.Columns : 0);

        /// <summary>None of it is on the glass.</summary>
        public bool IsOutside(in EffectQuad quad)
        {
            var reach = (quad.Width + quad.Height) / 2;
            return quad.X + reach < _left || quad.Y + reach < _top || quad.X - reach > _left + (_wide * LightGate.Columns) || quad.Y - reach > _top + (_high * LightGate.Rows);
        }

        /// <summary>The places, in the field: how large each is and where the first one begins.</summary>
        public (float Wide, float High, float Left, float Top) Grid => (_wide, _high, _left, _top);

        /// <summary>
        /// How much of a light may be shown. What the gate counts in one place alone has no more than the
        /// share of this place, so nothing comes into one that may have nothing. Its corners fade toward such a place, and what stays there fades out over this one, or
        /// one would see where the places end. Where that alone is a flash too many the edge is sharp. What is there from the picture before is there or not: a share of
        /// a share would wear it away.
        /// </summary>
        /// <param name="item">Counted from <see cref="Begin"/> on.</param>
        public float Share(int item, float x, float y) => _items[item].Own * Of(_items[item], SpotAt(x, y));

        /// <summary>The gate counts all of it in one place, however large it is there.</summary>
        public bool IsInOnePlace(int item) => _items[item].IsSmall;

        /// <summary>The place that the last one was found in, or was the first of.</summary>
        private Spot Found()
        {
            int at = _finds == 0 ? 0 : _found[0].At, right = at % LightGate.Columns == LightGate.Columns - 1 ? 1 : 0, low = at / LightGate.Columns == LightGate.Rows - 1 ? 1 : 0;
            return new Spot { At = at - right - (low * LightGate.Columns), Right = right, Low = low };
        }

        /// <summary>Beside a place that stays it fades out.</summary>
        private float HeldIn(in Spot spot)
        {
            int at = spot.At, below = at + LightGate.Columns;
            float above = One(at) + ((One(at + 1) - One(at)) * spot.Right), under = One(below) + ((One(below + 1) - One(below)) * spot.Right);
            return above + ((under - above) * spot.Low);

            float One(int place) => _isHeld[place] ? 1 : 0;
        }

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
            if (share < 1)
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
            public Spot A, Middle;
            public bool IsSpark, IsKept, IsBetween, IsSmall, IsWhole, IsCut, IsWorn;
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
            public bool Is(int place) => Light[place] == LightWas[place] && Stays[place] == StaysWas[place];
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
