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
    /// How much of the painted fire may come, so that the last gate (ruling R85) and the limits of light (R87, R103) need not hold back or weaken any of it. The sheets are laid so that
    /// a row of blows is one longer glow (<see cref="PaintedShow"/>, StaysFor), and then hardly anything is too much. What still is gets one answer for the whole fire (ruling R107): all of
    /// it comes, or less of all of it, or what was there stays. Never one place and not the one beside it: that is seen as squares. This asks the question of the gate, with the same
    /// numbers and the same eyes, before the picture is made. The limits and the gate hold without it.
    /// </summary>
    internal sealed class PaintedLimit
    {
        // LightGate: change both. On how many grounds it looks, from how much on it is a turn from brighter to darker or back, until when a turn still goes on, and which of
        // the turns before must be older than a second: for what gets less, for what comes where nothing is, and for what comes on top of something. The last one: it is used up.
        private const int Grounds = 9, GetsLess = 4, Comes = 3, ComesOnTop = 2, IsUsedUp = 5, Turns = 6;
        private const float Step = .07f, Counted = .12f, Brightest = .9f;
        private const double Second = 1.06; // the gate has 1.05

        /// <summary>
        /// The gate lets so many places have a fourth flash, all together no larger than <see cref="FlashGuard.Area"/>. <see cref="Others"/> of them the fire leaves alone:
        /// Impact lays other things there too. When there are fewer than that whatever the fire does it can take from those, but <see cref="Spare"/> always stay free.
        /// </summary>
        private const int Others = 5, Spare = 3;

        /// <summary>Of each piece the place of its middle is counted: on the glass it can be so much more.</summary>
        private const float Unseen = .02f;

        /// <summary>With fewer flashes no place gets stronger than this, by light or cover.</summary>
        private const float Calm = .18f;

        /// <summary>When all of it is too much, the fire tries these shares of it. The last ones only when a new blow would else have none.</summary>
        private static readonly float[] Less = { 1, .8f, .65f, .5f, .35f }, LessOfABlow = { .25f, .15f, .08f };

        /// <summary>Weaker at once, and stronger again so much in each picture: else it would flutter.</summary>
        private const float Recovers = .04f, FireRecovers = .25f;

        /// <summary>A line is weakened until it is well, at most so often.</summary>
        private const int Rounds = 3, Parts = 8;

        private readonly Item[] _items;
        private readonly Entry[] _entries;
        private readonly Map _map = new Map(), _fire = new Map();
        private readonly LightMap _places = new LightMap(); // only for where they are
        private readonly float[] _black = new float[LightGate.Places], _part = new float[LightGate.Places]; // what the eyes saw last, all together
        private readonly float[] _sparks = new float[LightGate.Places], _sparksWere = new float[LightGate.Places], _strong = new float[LightGate.Places];
        private readonly Lights _behind = new Lights(), _over = new Lights(), _on = new Lights();
        private readonly Eye[] _eyes = new Eye[LightGate.Places * Grounds];
        private readonly double[] _turns = new double[LightGate.Places * Grounds * Turns]; // the last ones first
        private readonly (int At, float There, float Hot)[] _found = new (int, float, float)[LightGate.Places];
        private int _finds, _count, _end, _most;
        private double _now;
        private float _glow = 1, _glowWas = 1, _share = 1, _shareWas = 1, _ofALight = 1, _ofACut = 1;
        private bool _stays, _isNew;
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
            Fill(_sparks, 1);
            Fill(_sparksWere, 1);
            (_glow, _glowWas, _share, _shareWas) = (1, 1, 1, 1);
            _behind.Forget();
            _over.Forget();
            _on.Forget();
        }

        /// <summary>Within a second another blow comes. Until then no spark uses up a turn.</summary>
        public bool IsSaving { get; set; }

        /// <summary>
        /// How bright a quick row of cuts may be when a great blow comes after it. Together they shine far more than each of them in the film, and go up and down in the same places. A little
        /// cooler all of the row uses fewer turns, and the great blow has them.
        /// </summary>
        public float OfARow { get; set; } = 1;

        /// <summary>A blow has just come. Better less of it than none.</summary>
        public bool IsABlow { get; set; }

        /// <summary>How often what was there stayed, instead of what wanted to come.</summary>
        public int Stood { get; private set; }

        /// <summary>A new picture. The clock is a real one.</summary>
        /// <param name="view">The places are those of the glass, as for the gate: when the camera is near, less of the field lies in each.</param>
        /// <param name="behind">The dark and all else that lies behind the fire in this picture.</param>
        /// <param name="on">What else lies on the ones who are hit. The fire comes over it.</param>
        /// <param name="over">What lies over the fire.</param>
        public void Begin(double now, FieldLayout layout, in FieldView view, LightMap behind, LightMap on, LightMap over)
        {
            (_now, _count, _end, _isNew) = (now, 0, 0, false);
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
        public bool Sparks(in EffectQuad quad)
        {
            if (!HasRoom()) return false;
            Find(quad);
            var tint = EffectSheet.Tints[(int)quad.Element];
            float light = tint * quad.Light, core = (tint + ((1 - tint) * .65f)) * quad.Core;
            _items[_count++] = new Item { IsSpark = true, IsCut = quad.Cell == EffectCell.Leaf, IsBetween = quad.IsBetween, First = _end, End = _end + _finds, Own = 1 };
            for (var i = 0; i < _finds; i++) _entries[_end++] = new Entry { At = _found[i].At, Cover = _found[i].There * quad.Cover, Light = (light * _found[i].There) + (core * _found[i].Hot) };
            return true;
        }

        /// <summary>A painted piece wants to be there. It lies in one place and no more (<see cref="PaintedShow"/>, Put).</summary>
        /// <param name="cover">How much of the piece is covered when all of it is there, and what light it brings as Impact counts it.</param>
        /// <param name="there">So much of all that is there without this limit.</param>
        /// <param name="isKept">It is on the glass since the picture before.</param>
        /// <returns>As for a spark.</returns>
        public bool Wants(in EffectQuad quad, float cover, (float All, float Lost) light, float there, bool isKept = false)
        {
            if (!HasRoom()) return false;
            Find(quad);
            if (_finds != 1) return false;
            _isNew |= !isKept;
            _items[_count++] = new Item { IsKept = isKept, IsBetween = quad.IsBetween, First = _end, End = _end + 1, Own = there };
            _entries[_end++] = new Entry { At = _found[0].At, Cover = _found[0].There * cover, Light = _found[0].There * light.All, Lost = _found[0].There * light.Lost };
            return true;
        }

        private bool HasRoom() => _count < _items.Length && _entries.Length - _end >= LightGate.Places;

        /// <summary>A painted piece wants less than it said.</summary>
        /// <param name="there">So much of it is there now.</param>
        public void Thin(int item, float there) => _items[item].Own = there;

        /// <summary>So much of what wanted to shine in this picture is on the glass, 0 to 1. 0: what was there stayed.</summary>
        public float Shows => _stays ? 0 : _glow * _share;

        /// <summary>One answer for the whole fire.</summary>
        public void Solve(bool isCalm)
        {
            _ofACut = isCalm ? Calm / 2 : 1;
            (_glow, _share, _stays) = (1, 1, false);
            Fill(_sparks, 1);
            Lay(_map, true);
            // What is too bright gets darker and stays closed: thinner it would be a pale mist.
            float most = isCalm ? OfTheCalm() : 1, brightest = OfTheField();
            brightest = Math.Min(brightest, OfARow);
            _ofALight = Math.Min(most, brightest);
            if (!_isNew) (_glowWas, _shareWas) = (1, 1);
            // It comes back slowly, and that goes on with what came before: it is no turn.
            var more = IsABlow ? FireRecovers : .04f;
            float glow = Math.Min(brightest, _glowWas + more), share = Math.Min(most, _shareWas + more);
            if (IsWell(glow, share, _most - Others)) return;
            (_glow, _share, _stays) = (_glowWas, _shareWas, true);
            Lay(_fire, false);
            // Places that are full whatever the fire does count for the gate also when all of it stands still. So to stand still because of them helps nobody.
            var stays = FullForTheGate(_fire);
            // And when they are more than it may have by itself, it comes where it makes them no more (T-264): a great blow had nothing, for the light of others was full in sixteen places.
            var allowed = Math.Max(Math.Max(_most - Others, stays), Math.Min(_most - Spare, stays + 2));
            _stays = false;
            // It cools before it gets thin: a closed body that is red is fire still, and a pale one that one can look through is mist.
            foreach (var less in Less)
                if (IsWell(glow * less, share, allowed)) return;
            foreach (var less in LessOfABlow)
                if ((IsABlow || stays > allowed) && IsWell(glow * less, share, allowed)) return;
            foreach (var less in Less)
                if (IsWell(glow * less, share * less, allowed)) return;
            foreach (var less in LessOfABlow)
                if ((IsABlow || stays > allowed) && IsWell(glow, share * less, allowed)) return;
            (_glow, _share, _stays) = (_glowWas, _shareWas, true);
            Lay(_fire, false);
            Stood++;
            LetTheSparksWait();
            if (FullForTheGate(_map) <= allowed) return;
            // What stays is no flash. So it is the cut of the blade and its sparks, and they come with the fire or not at all.
            _ofACut = 0;
            Fill(_sparks, 0);

            bool IsWell(float light, float there, int allowed)
            {
                (_glow, _share) = (light, there);
                Lay(_fire, false);
                if (FullForTheGate(_fire) > allowed) return false;
                LetTheSparksWait();
                return FullForTheGate(_map) <= allowed;
            }
        }

        /// <summary>
        /// Sparks and glows come and go all the time, and the blows need the turns. So a spark is paler where it would begin a turn: as long as a blow is to come within a second, and else
        /// where there was more than one. It is a line and no part of a picture, so nobody sees where a place ends.
        /// </summary>
        private void LetTheSparksWait()
        {
            for (var i = 0; i < _sparks.Length; i++) _sparks[i] = Math.Min(1, _sparksWere[i] + Recovers);
            Lay(_map, true);
            for (var round = 0; round < Rounds; round++)
            {
                for (var i = 0; i < _sparks.Length; i++)
                {
                    float light = _fire.Light[i], stays = _fire.Stays[i], more = _map.Light[i] - light, less = stays - _map.Stays[i];
                    if (_sparks[i] <= 0 || (Math.Abs(more) < 1e-4f && Math.Abs(less) < 1e-4f)) continue;
                    var part = Parts;
                    while (part > 0 && !IsQuiet(i, light + (more * part / Parts), stays - (less * part / Parts))) part--;
                    _sparks[i] *= part / (float)Parts;
                }
                Lay(_map, true);
            }
        }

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

        /// <summary>
        /// Many fires over each other hide nearly all even when each is thin, so what counts is their sum. The strongest place decides for all.
        /// </summary>
        private float OfTheCalm()
        {
            Array.Clear(_strong, 0, _strong.Length);
            for (var i = 0; i < _count; i++)
            {
                ref var item = ref _items[i];
                if (item.IsKept || item.IsCut) continue;
                for (var k = item.First; k < item.End; k++) _strong[_entries[k].At] += Math.Max(_entries[k].Cover, _entries[k].Light) * item.Own;
            }
            var most = Calm;
            for (var i = 0; i < _strong.Length; i++) most = Math.Max(most, _strong[i]);
            return Calm / most;
        }

        /// <summary>No nearly white screen: the light of the whole field and of each half of it, and how many places are nearly white (<see cref="FireLimits"/>).</summary>
        private float OfTheField()
        {
            var share = 1f;
            for (var half = 0; half < 5; half++)
            {
                float light = 0, places = 0;
                for (var i = 0; i < LightGate.Places; i++)
                {
                    if ((half == 1 && i % LightGate.Columns >= LightGate.Columns / 2) || (half == 2 && i % LightGate.Columns < LightGate.Columns / 2) || (half == 3 && i >= LightGate.Places / 2) || (half == 4 && i < LightGate.Places / 2)) continue;
                    (light, places) = (light + _map.Light[i], places + 1);
                }
                share = Math.Min(share, ((half > 0 ? FireLimits.OverAHalf : FireLimits.OverTheField) - Unseen) * places / Math.Max(.001f, light));
            }
            while (share > .1f && NearlyWhite(share) > (int)(FireLimits.WhiteShare * LightGate.Places)) share -= .05f;
            return share;

            int NearlyWhite(float with)
            {
                var white = 0;
                for (var i = 0; i < LightGate.Places; i++)
                    if (_map.Light[i] * with > FireLimits.NearlyWhite) white++;
                return white;
            }
        }

        // ---- The gate.

        /// <summary>
        /// In so many places a fourth flash would begin. The gate asks each sheet alone when all together are too many, and the shape of whoever is struck can have to wait, or the dark. Then
        /// the fire comes over what was there before. So it is asked for both.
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
                if (!IsWell(i, light, cover, _behind.Light[i], _behind.Stays[i], _behind.IsLess(i))) now++;
                if (!IsWell(i, light, cover, _behind.LightWas[i], _behind.StaysWas[i], true)) was++;
            }
            return Math.Max(now, was);
        }

        /// <summary>Six turns within a second: such a place counts for the gate whatever happens there.</summary>
        private bool IsUsed(int place)
        {
            for (var g = 0; g < Grounds; g++)
                if (_now - _turns[(((place * Grounds) + g) * Turns) + IsUsedUp] < Second) return true;
            return false;
        }

        private bool IsWell(int place, float light, float cover, float behind, float stays, bool isLess)
        {
            isLess &= light <= _on.LightWas[place] + 1e-6f && 1 - cover >= _on.StaysWas[place] - 1e-6f && _over.IsLess(place);
            var isBare = _part[place] > 1 - Step && _black[place] < Step;
            var must = isLess ? GetsLess : isBare ? Comes : ComesOnTop;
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
            (_glowWas, _shareWas) = (_glow, _share);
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
        private void Lay(Map map, bool withSparks)
        {
            for (var i = 0; i < LightGate.Places; i++) (map.Light[i], map.Stays[i]) = (_on.Light[i], _on.Stays[i]);
            for (var i = 0; i < _count * 2; i++)
            {
                ref var item = ref _items[i % _count];
                if (item.IsBetween != (i >= _count) || (item.IsSpark && !withSparks)) continue;
                var share = item.Own * Of(item);
                if (share <= 0) continue;
                var glows = item.IsSpark || item.IsKept ? 1 : _glow;
                for (var k = item.First; k < item.End; k++)
                {
                    ref var entry = ref _entries[k];
                    var goes = Math.Min(item.IsSpark ? EffectSheet.HidesAtMost : EffectSheet.PaintedHidesAtMost, entry.Cover * share);
                    (map.Light[entry.At], map.Stays[entry.At]) = ((map.Light[entry.At] * (1 - goes)) + (((entry.Light * share) - (entry.Lost * share * share)) * glows), map.Stays[entry.At] * (1 - goes));
                }
            }
        }

        /// <summary>
        /// So much of it comes to the glass. The cut of a blow is there or not: a pale one would be a stain. A line can cross several places, and has what the poorest of them allows.
        /// </summary>
        private float Of(in Item item)
        {
            if (!item.IsSpark) return item.IsKept ? _stays ? 1 : 0 : _stays ? 0 : _share;
            if (item.IsCut) return _ofACut;
            var share = _ofALight;
            for (var k = item.First; k < item.End; k++)
                if (_entries[k].Light + _entries[k].Cover > .01f) share = Math.Min(share, _ofALight * _sparks[_entries[k].At]);
            return share;
        }

        /// <summary>How much of what wanted to be there may be shown.</summary>
        /// <param name="item">Counted from <see cref="Begin"/> on.</param>
        public float Share(int item) => Of(_items[item]);

        /// <summary>So much of its light the fire that comes has left.</summary>
        public float Glow => _glow;

        /// <summary>The gate counts all of it in one place, however large it is there.</summary>
        public bool IsInOnePlace(int item) => _items[item].End - _items[item].First == 1;

        /// <summary>The places, in the field: how large each is and where the first one begins.</summary>
        public (float Wide, float High, float Left, float Top) Grid => (_wide, _high, _left, _top);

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
            public bool IsSpark, IsKept, IsBetween, IsCut;
            public int First, End;
            public float Own;
        }

        private struct Entry
        {
            public int At;
            public float Cover, Light, Lost;
        }

        /// <summary>For each place the light that came and how much of what is behind it stays.</summary>
        private sealed class Map
        {
            public readonly float[] Light = new float[LightGate.Places], Stays = new float[LightGate.Places];
        }

        /// <summary>What others lay on the glass, now and in the picture before.</summary>
        private sealed class Lights
        {
            public readonly float[] Light = new float[LightGate.Places], Stays = new float[LightGate.Places], LightWas = new float[LightGate.Places], StaysWas = new float[LightGate.Places];

            public void Wants(LightMap map)
            {
                Array.Copy(map.Adds, Light, Light.Length);
                Array.Copy(map.Stays, Stays, Stays.Length);
            }

            public void Was(LightMap map)
            {
                Array.Copy(map.Adds, LightWas, Light.Length);
                Array.Copy(map.Stays, StaysWas, Stays.Length);
            }

            public bool IsLess(int place) => Light[place] <= LightWas[place] && Stays[place] >= StaysWas[place];

            public void Forget()
            {
                Array.Clear(Light, 0, Light.Length);
                Array.Clear(LightWas, 0, LightWas.Length);
                Fill(Stays, 1);
                Fill(StaysWas, 1);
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
