using System;
using Game.BattleView;

namespace Game.Effects
{
    /// <summary>
    /// How strong the painted fire may be in each place of the field, so that the limits of light (rulings R87, R91) and the last gate need not weaken
    /// all of it at once: strong where it hits, for a moment, and everywhere else and later as strong as a place may be. Where there is more, the
    /// broad pale and dark parts give way first and the burning rims stay, so it looks as strong as it is painted. The limits themselves are in Impact and hold
    /// without this.
    /// <para>
    /// It measures twice: as LightPainter in Impact does, or that would find too much where this finds none, and by how much of each place is really covered.
    /// </para>
    /// </summary>
    internal sealed class PaintedLimit
    {
        // LightLimits in Impact, each a little less: these here round otherwise.
        private const float Around = .33f, Moment = .85f, Glows = .56f, CoreShare = .10f, BossShare = .29f, MomentSeconds = .066f, GlowEnds = .28f, CoreEnds = .45f, CoreRests = .33f;

        /// <summary>With fewer flashes there is no core, and all of it is so much weaker.</summary>
        private const float Calm = .6f;

        // LightGate: from how much on it is a turn from brighter to darker or back, until when a turn still goes on, and how many may have been within a second
        // before the gate says no: to something that comes where nothing is, and that comes on top of something. A place that it would say no to here
        // gets no brighter and no darker than so much, and the gate need not say no to all of them.
        private const int Grounds = 9, Comes = 3, ComesOnTop = 2, Turns = 3;
        private const float Step = .07f, Counted = .12f, Brightest = .9f, StaysBelow = .055f, GetsLess = .97f;
        private const double Second = 1.07;

        /// <summary>What is weaker than this would only use up what the next great blow needs.</summary>
        private const float WorthATurn = .12f;

        /// <summary>The gate lets 27 places go on whatever happens there: a few less.</summary>
        private const int NearTheHit = 22;

        /// <summary>Sparks and lines may take this much of the room in a place, the painted fire has the rest.</summary>
        private const float ForSparks = .6f;

        /// <summary>So little of a place's own is nothing that could be made less.</summary>
        private const float HardlyAny = .1f;

        /// <summary>So often the shares are looked at again.</summary>
        private const int Rounds = 7, Fills = 4, Looks = 3;

        /// <summary>A line is looked at so many times along its way at the most.</summary>
        private const int MostAlong = 24;

        private readonly LightMap _places = new LightMap(); // only for where they are
        private readonly Item[] _items;
        private readonly Entry[] _entries;
        private readonly Map _counted = new Map(), _real = new Map();
        private readonly float[] _mostLight = new float[LightGate.Places], _mostCover = new float[LightGate.Places], _less = new float[LightGate.Places], _rim = new float[LightGate.Places], _rest = new float[LightGate.Places], _sparks = new float[LightGate.Places];
        private readonly float[] _wantsRim = new float[LightGate.Places], _wantsRest = new float[LightGate.Places], _wantsSparks = new float[LightGate.Places];
        private readonly float[] _lightWas = new float[LightGate.Places], _coverWas = new float[LightGate.Places]; // in the picture before
        private readonly Eye[] _eyes = new Eye[LightGate.Places * Grounds];
        private readonly double[] _turns = new double[LightGate.Places * Grounds * Turns]; // the last ones first
        private readonly (int At, float There, float Hot)[] _on = new (int, float, float)[LightGate.Places];
        private readonly float[] _corners = new float[8]; // of one piece: the shares of its rims, and of the rest
        private int _found, _count, _end;
        private double _now, _coreAt = double.NegativeInfinity, _usedUntil = double.NegativeInfinity;
        private float _wide = 60, _high = 60, _shareWas = 1, _x, _y, _area, _box;

        public PaintedLimit(int most)
        {
            (_items, _entries) = (new Item[most], new Entry[most * 16]);
            Forget();
        }

        public void Forget()
        {
            for (var i = 0; i < _eyes.Length; i++) _eyes[i] = new Eye { Far = Math.Min(Brightest, i % Grounds / (Grounds - 1f)), From = Math.Min(Brightest, i % Grounds / (Grounds - 1f)) };
            for (var i = 0; i < _turns.Length; i++) _turns[i] = double.NegativeInfinity;
            Array.Clear(_lightWas, 0, _lightWas.Length);
            Array.Clear(_coverWas, 0, _coverWas.Length);
            _counted.Clear();
            (Shown, IsShown) = (1, true);
            (_coreAt, _usedUntil, _shareWas) = (double.NegativeInfinity, double.NegativeInfinity, 1);
        }

        /// <summary>A new picture. The clock is a real one.</summary>
        public void Begin(double now, FieldLayout layout)
        {
            (_now, _count, _end) = (now, 0, 0);
            (_wide, _high) = (layout.Width / LightGate.Columns, layout.FieldHeight / LightGate.Rows);
            _places.Fit(layout.Width, layout.FieldHeight);
            _counted.Clear();
            _real.Clear();
        }

        /// <summary>Whether a new core may begin now, so many seconds after the one before.</summary>
        public bool HasCore => _now - _coreAt >= CoreEnds + CoreRests;

        /// <summary>It is strongest here for a moment.</summary>
        /// <param name="box">How large a boss is who stands there. 0: it is none.</param>
        public void Core(float x, float y, float box, bool isNew)
        {
            if (isNew) _coreAt = _now;
            (_x, _y, _box) = (x, y, box);
        }

        /// <summary>Light that is there already, or a dark.</summary>
        public void Others(in EffectQuad quad)
        {
            Find(quad);
            var (light, core) = LightOf(quad);
            for (var i = 0; i < _found; i++)
            {
                var (at, there, hot) = _on[i];
                var goes = Math.Min(EffectSheet.HidesAtMost, there * quad.Cover);
                _counted.Lay(at, goes, (light * there) + (core * hot));
                _real.Lay(at, goes, (light * there) + (core * hot));
            }
        }

        private static (float Light, float Core) LightOf(in EffectQuad quad)
        {
            var tint = EffectSheet.Tints[(int)quad.Element];
            return (tint * quad.Light, (tint + ((1 - tint) * .65f)) * quad.Core);
        }

        /// <summary>A spark, a line or a glow wants to be there.</summary>
        /// <returns>No: there is no room to count it, so it must not be shown.</returns>
        public bool Sparks(in EffectQuad quad)
        {
            if (_count == _items.Length || _entries.Length - _end < 2 * LightGate.Places) return false;
            Find(quad);
            ref var item = ref _items[_count++];
            item = new Item { A = SpotAt(quad.X, quad.Y), IsSpark = true, Picture = -1, Counted = _end };
            var (light, core) = LightOf(quad);
            for (var i = 0; i < _found; i++)
                _entries[_end++] = new Entry { At = _on[i].At, RimCover = Math.Min(EffectSheet.HidesAtMost, _on[i].There * quad.Cover), RimLight = (light * _on[i].There) + (core * _on[i].Hot) };
            item.Real = _end;
            var shape = EffectAtlas.CoarseOf(quad.Cell);
            var share = quad.Width * quad.Height * quad.Flat / (_wide * _high);
            if (share >= 1 && quad.Width > _wide)
            {
                for (var i = item.Counted; i < item.Real; i++) _entries[_end++] = _entries[i];
            }
            else
            {
                // A line lies on all the places that it goes through, a bit of it on each.
                var looks = Math.Max(1, Math.Min(MostAlong, (int)(quad.Height / (_high * .6f)) + 1));
                var turn = quad.Turn * (float)Math.PI / 180;
                float aside = -(float)Math.Sin(turn) * quad.Height, up = (float)Math.Cos(turn) * quad.Height * quad.Flat, there = shape[EffectAtlas.CoarseMean] * share / looks, hot = shape[EffectAtlas.CoarseMean + 1] * share / looks;
                for (var i = 0; i < looks; i++)
                {
                    var along = ((i + .5f) / looks) - .5f;
                    if (PlaceAt(quad.X + (aside * along), quad.Y - (up * along)) is var at && at >= 0) _entries[_end++] = new Entry { At = at, RimCover = there * quad.Cover, RimLight = (light * there) + (core * hot) };
                }
            }
            item.End = _end;
            return true;
        }

        /// <summary>A painted piece wants to be there.</summary>
        /// <param name="picture">Pieces of one picture lie beside each other, those of two over each other.</param>
        /// <param name="rim">How much of the piece the rims cover, and what light they bring: as Impact counts it, and really.</param>
        /// <returns>As for a spark.</returns>
        public bool Wants(in EffectQuad quad, int picture, in Amount rim, in Amount rest)
        {
            if (_count == _items.Length || _entries.Length - _end < 2 * LightGate.Places) return false;
            Find(quad);
            ref readonly var p = ref quad.Painted;
            ref var item = ref _items[_count++];
            item = new Item { A = SpotAt(p.A.X, p.A.Y), B = SpotAt(p.B.X, p.B.Y), C = SpotAt(p.C.X, p.C.Y), D = SpotAt(p.D.X, p.D.Y), Strong = new Four(p.A.Rim, p.B.Rim, p.C.Rim, p.D.Rim), Picture = picture, Counted = _end };
            for (var i = 0; i < _found; i++) Add(-1, _on[i].At, _on[i].There, rim.Cover, rest.Cover, rim.Counted, rest.Counted);
            item.Real = _end;
            var share = quad.Width * quad.Height / (_wide * _high) / 4;
            for (var i = 0; i < 4; i++)
            {
                float a = i % 2 == 0 ? .25f : .75f, d = i < 2 ? .25f : .75f;
                float x = ((((p.A.X * (1 - a)) + (p.D.X * a)) * (1 - d)) + (((p.B.X * (1 - a)) + (p.C.X * a)) * d)), y = ((((p.A.Y * (1 - a)) + (p.D.Y * a)) * (1 - d)) + (((p.B.Y * (1 - a)) + (p.C.Y * a)) * d));
                if (PlaceAt(x, y) is var at && at >= 0) Add(i, at, share, rim.Cover, rest.Cover, rim.Light, rest.Light);
            }
            item.End = _end;
            return true;

            void Add(int quarter, int at, float there, float rimCover, float restCover, float rimLight, float restLight) =>
                _entries[_end++] = new Entry { Quarter = quarter, At = at, RimCover = there * rimCover, RestCover = there * restCover, RimLight = there * rimLight, RestLight = there * restLight };
        }

        private int PlaceAt(float x, float y)
        {
            int column = (int)Math.Floor(x / _wide), row = (int)Math.Floor(y / _high);
            return column < 0 || column >= LightGate.Columns || row < 0 || row >= LightGate.Rows ? -1 : (row * LightGate.Columns) + column;
        }

        /// <summary>All of it is there: from here on the maps say which share of it may be shown.</summary>
        public void Solve(bool isCalm)
        {
            _counted.Keep();
            _real.Keep();
            Fill(_rim, 1);
            Fill(_rest, 1);
            Fill(_sparks, 1);
            Try();
            Limit(isCalm);
            Share();
            for (var look = 0; look < Looks; look++)
            {
                Fit();
                if (look == Looks - 1 || !HoldWhatTurnsTooOften(look > 0)) return;
            }
        }

        private void Fit()
        {
            for (var round = 0; round < Rounds; round++)
            {
                Try();
                if (Correct(round < Fills)) return;
            }
            Try();
        }

        private static void Fill(float[] map, float with)
        {
            for (var i = 0; i < map.Length; i++) map[i] = with;
        }

        /// <summary>Laid with the shares as they are now.</summary>
        private void Try()
        {
            _counted.Again();
            _real.Again();
            Array.Clear(_wantsRim, 0, _wantsRim.Length);
            Array.Clear(_wantsRest, 0, _wantsRest.Length);
            Array.Clear(_wantsSparks, 0, _wantsSparks.Length);
            for (var i = 0; i < _count; i++)
            {
                ref var item = ref _items[i];
                float rim, rest = 0;
                if (item.IsSpark) rim = Of(_sparks, item.A);
                else
                {
                    Corners(0, _rim, item);
                    Corners(4, _rest, item);
                    (rim, rest) = ((_corners[0] + _corners[1] + _corners[2] + _corners[3]) / 4, (_corners[4] + _corners[5] + _corners[6] + _corners[7]) / 4);
                }
                if (i > 0 && _items[i - 1].Picture != item.Picture) _real.Close();
                for (var k = item.Counted; k < item.Real; k++)
                {
                    ref var entry = ref _entries[k];
                    _counted.Lay(entry.At, Math.Min(EffectSheet.HidesAtMost, (entry.RimCover * rim) + (entry.RestCover * rest)), (entry.RimLight * rim) + (entry.RestLight * rest));
                }
                for (var k = item.Real; k < item.End; k++)
                {
                    ref var entry = ref _entries[k];
                    if (!item.IsSpark) (rim, rest) = (Quarter(0, entry.Quarter), Quarter(4, entry.Quarter));
                    _real.Beside(entry.At, (entry.RimCover * rim) + (entry.RestCover * rest), (entry.RimLight * rim) + (entry.RestLight * rest));
                    if (item.IsSpark) _wantsSparks[entry.At] += Math.Max(entry.RimCover, entry.RimLight);
                    else (_wantsRim[entry.At], _wantsRest[entry.At]) = (_wantsRim[entry.At] + (entry.RimCover * rim), _wantsRest[entry.At] + (entry.RestCover * rest));
                }
            }
            _real.Close();
        }

        /// <summary>Each corner has its own share, and between them it goes over from one to the other.</summary>
        private void Corners(int first, float[] shares, in Item item)
        {
            _corners[first] = Math.Min(EffectSheet.HidesAtMost, item.Strong.A * Of(shares, item.A));
            _corners[first + 1] = Math.Min(EffectSheet.HidesAtMost, item.Strong.B * Of(shares, item.B));
            _corners[first + 2] = Math.Min(EffectSheet.HidesAtMost, item.Strong.C * Of(shares, item.C));
            _corners[first + 3] = Math.Min(EffectSheet.HidesAtMost, item.Strong.D * Of(shares, item.D));
        }

        /// <summary>The share in the middle of a quarter of a piece: the upper left one, the upper right, the lower left and the lower right.</summary>
        private float Quarter(int first, int quarter)
        {
            float a = quarter % 2 == 0 ? .25f : .75f, d = quarter < 2 ? .25f : .75f;
            return (((_corners[first] * (1 - a)) + (_corners[first + 3] * a)) * (1 - d)) + (((_corners[first + 1] * (1 - a)) + (_corners[first + 2] * a)) * d);
        }

        /// <summary>How much may be in each place, light or cover.</summary>
        private void Limit(bool isCalm)
        {
            var age = _now - _coreAt;
            var most = age < MomentSeconds ? Moment : age < GlowEnds ? Glows : age < CoreEnds ? Glows + ((Around - Glows) * (float)((age - GlowEnds) / (CoreEnds - GlowEnds))) : Around;
            _area = CoreShare * LightGate.Places * _wide * _high;
            if (_box > 0 && age >= MomentSeconds) _area = Math.Min(_area, BossShare * _box);
            for (var i = 0; i < LightGate.Places; i++)
            {
                float right = ((i % LightGate.Columns) + .5f) * _wide - _x, down = ((i / LightGate.Columns) + .5f) * _high - _y;
                var limit = ((right * right) + (down * down)) * (float)Math.PI < _area ? most : Around;
                if (isCalm) limit = Around * Calm;
                _mostLight[i] = _mostCover[i] = limit;
            }
        }

        /// <summary>The question of the last gate, place for place.</summary>
        /// <param name="isStrict">It was not enough to stay that near.</param>
        private bool HoldWhatTurnsTooOften(bool isStrict)
        {
            var isAny = false;
            for (var i = 0; i < LightGate.Places; i++)
            {
                float light = _counted.Light[i], cover = _counted.CoverAt(i);
                if ((light == _lightWas[i] && cover == _coverWas[i]) || (light <= _lightWas[i] && cover <= _coverWas[i])) continue;
                var may = _coverWas[i] < Step && _lightWas[i] < Step ? Comes : ComesOnTop;
                float right = (((i % LightGate.Columns) + .5f) * _wide) - _x, down = (((i / LightGate.Columns) + .5f) * _high) - _y;
                var isUsed = _now < _usedUntil && ((right * right) + (down * down)) * (float)Math.PI > NearTheHit * _wide * _high;
                var (isTurn, isOften, most) = (false, false, 1f);
                for (var g = 0; g < Grounds; g++)
                {
                    var at = (i * Grounds) + g;
                    var on = LightOn(i, g);
                    if (TurnOf(_eyes[at], on) == 0) continue;
                    isTurn = true;
                    // From nothing to all of it the place goes from its ground to there in a line: so much of it is no turn yet. Below 0 it is one without any.
                    float ground = Math.Min(Brightest, g / (Grounds - 1f)), share = (_eyes[at].Far + (Math.Sign(on - _eyes[at].Far) * (isStrict ? StaysBelow / 2 : StaysBelow)) - ground) / (on - ground);
                    if (share >= 0) most = Math.Min(most, share);
                    isOften |= isUsed || _now - _turns[(at * Turns) + may - 1] < Second;
                }
                if (!isTurn || (!isOften && Math.Max(light, cover) >= WorthATurn)) continue;
                (_mostLight[i], _mostCover[i]) = (Math.Min(_mostLight[i], Math.Max(_lightWas[i] * GetsLess, light * most)), Math.Min(_mostCover[i], Math.Max(_coverWas[i] * GetsLess, cover * most)));
                isAny = true;
            }
            return isAny;
        }

        private float LightOn(int place, int ground) => Math.Min(Brightest, _counted.Light[place] + (_counted.Stays[place] * ground / (Grounds - 1)));

        private static int TurnOf(in Eye eye, float light) => eye.Way >= 0 && light < eye.Far - Step ? -1 : eye.Way <= 0 && light > eye.Far + Step ? 1 : 0;

        /// <summary>The first shares: the sparks get a part of the room, then the rims, then the rest.</summary>
        private void Share()
        {
            for (var i = 0; i < LightGate.Places; i++)
            {
                float rim = _wantsRim[i], rest = _wantsRest[i], sparks = _wantsSparks[i];
                if (rim + rest + sparks <= .001f) continue;
                var room = Math.Max(0, Math.Min(_mostLight[i], _mostCover[i]) - Math.Max(_real.CoverBefore(i), _real.LightBefore[i]));
                var forSparks = Math.Min(sparks, room * (rim + rest <= .001f ? 1 : ForSparks));
                room -= forSparks;
                var forRim = Math.Min(rim, room);
                (_sparks[i], _rim[i], _rest[i]) = (sparks > 0 ? forSparks / sparks : 1, rim > 0 ? forRim / rim : 1, rest > 0 ? Math.Min(1, (room - forRim) / rest) : 1);
            }
        }

        /// <summary>
        /// A piece takes its shares from the places round it, so in some there still is too much: less there, a little less beside it, and all of it goes again.
        /// </summary>
        /// <param name="fills">Where there is still room it gets more: the rims first.</param>
        /// <returns>All is well.</returns>
        private bool Correct(bool fills)
        {
            var isWell = true;
            for (var i = 0; i < LightGate.Places; i++)
            {
                _less[i] = Math.Min(_counted.Less(i, _mostLight[i], _mostCover[i]), _real.Less(i, _mostLight[i], _mostCover[i]));
                isWell &= _less[i] > .98f && (!fills || _less[i] < 1.05f || Math.Min(_rim[i], _rest[i]) >= 1);
            }
            if (isWell) return true;
            for (var row = 0; row < LightGate.Rows; row++)
                for (var column = 0; column < LightGate.Columns; column++)
                {
                    var i = (row * LightGate.Columns) + column;
                    var beside = 1f;
                    for (var y = Math.Max(0, row - 1); y <= Math.Min(LightGate.Rows - 1, row + 1); y++)
                        for (var x = Math.Max(0, column - 1); x <= Math.Min(LightGate.Columns - 1, column + 1); x++)
                        {
                            // Where hardly anything is left of its own it is the places beside it that shine into it.
                            var from = (y * LightGate.Columns) + x;
                            if (_less[from] < beside && Math.Max(Math.Max(_rim[from], _rest[from]), _sparks[from]) < HardlyAny) beside = _less[from];
                        }

                    var less = Math.Min(Math.Min(1, _less[i]), (float)Math.Sqrt(beside));
                    if (fills && less == 1)
                    {
                        // Not all at once: it shines into the places beside it.
                        var more = Math.Min(1.5f, 1 + ((_less[i] - 1) * .7f));
                        if (_rim[i] < 1) _rim[i] = Math.Min(1, _rim[i] * more);
                        else _rest[i] = Math.Min(1, (_rest[i] * more) + ((more - 1) * .2f));
                        _sparks[i] = Math.Min(1, _sparks[i] * more);
                        continue;
                    }
                    (_rim[i], _rest[i], _sparks[i]) = (_rim[i] * less, _rest[i] * less, _sparks[i] * less);
                }
            return false;
        }

        /// <summary>The share that may be shown here. Between the places it goes over from one to the other.</summary>
        public (float Rim, float Body, float Sparks) At(float x, float y)
        {
            var spot = SpotAt(x, y);
            return (Of(_rim, spot), Of(_rest, spot), Of(_sparks, spot));
        }

        private Spot SpotAt(float x, float y)
        {
            float across = Math.Min(LightGate.Columns - 1.001f, Math.Max(0, (x / _wide) - .5f)), down = Math.Min(LightGate.Rows - 1.001f, Math.Max(0, (y / _high) - .5f));
            int column = (int)across, row = (int)down;
            return new Spot { At = (row * LightGate.Columns) + column, Right = across - column, Low = down - row };
        }

        private static float Of(float[] map, in Spot spot)
        {
            int at = spot.At, below = at + LightGate.Columns;
            float above = map[at] + ((map[at + 1] - map[at]) * spot.Right), under = map[below] + ((map[below + 1] - map[below]) * spot.Right);
            return above + ((under - above) * spot.Low);
        }

        /// <summary>How much of the picture came to the glass after all, and whether any of it did.</summary>
        public float Shown = 1;
        public bool IsShown = true;

        /// <summary>
        /// The last gate counts what others do too, such as a cut-in that comes and goes, and that cannot be seen here. So for a second after that new light
        /// comes only near the hit: that is no more than the gate lets through whatever was there before.
        /// </summary>
        public void SomethingElseShone(double at) => _usedUntil = at + Second;

        /// <summary>The picture before is on the glass, and this is what the eye saw.</summary>
        public void End()
        {
            var share = Shown;
            var isShown = IsShown;
            (Shown, IsShown) = (1, true);
            if (!isShown || share < _shareWas - .02f) SomethingElseShone(_now);
            if (!isShown) return;
            _shareWas = share;
            for (var i = 0; i < LightGate.Places; i++)
            {
                (_counted.Light[i], _counted.Stays[i]) = (_counted.Light[i] * share, 1 - (_counted.CoverAt(i) * share));
                (_lightWas[i], _coverWas[i]) = (_counted.Light[i], _counted.CoverAt(i));
                for (var g = 0; g < Grounds; g++)
                {
                    var at = (i * Grounds) + g;
                    ref var eye = ref _eyes[at];
                    var light = LightOn(i, g);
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

        /// <summary>Which places something lies on, and how much of its shape is there: as LightPainter in Impact counts it. Something small is all in one of them.</summary>
        private void Find(in EffectQuad quad)
        {
            _found = 0;
            var shape = EffectAtlas.CoarseOf(quad.Cell);
            var share = quad.Width * quad.Height * quad.Flat / (_wide * _high);
            if (share < 1)
            {
                var ((column, last), (row, lowest)) = (_places.Across(quad.X - (_wide / 2), quad.X + (_wide / 2)), _places.Down(quad.Y - (_high / 2), quad.Y + (_high / 2)));
                if (column <= last && row <= lowest) _on[_found++] = ((row * LightGate.Columns) + column, shape[EffectAtlas.CoarseMean] * share, shape[EffectAtlas.CoarseMean + 1] * share);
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
                    if (shape[at] > 0 || shape[at + 1] > 0) _on[_found++] = ((y * LightGate.Columns) + x, shape[at], shape[at + 1]);
                }
        }

        /// <summary>How much of a piece is covered, its light as Impact will count it, and its light.</summary>
        internal readonly struct Amount
        {
            public readonly float Cover, Counted, Light;
            public Amount(float cover, float counted, float light) => (Cover, Counted, Light) = (cover, counted, light);
        }

        /// <summary>A piece, and where in the list its places begin: as Impact counts them, and really.</summary>
        private struct Item
        {
            public Spot A, B, C, D;
            public Four Strong; // at its corners
            public bool IsSpark;
            public int Picture, Counted, Real, End;
        }

        private readonly struct Four
        {
            public readonly float A, B, C, D;
            public Four(float a, float b, float c, float d) => (A, B, C, D) = (a, b, c, d);
        }

        /// <summary>Between the middles of four places: the upper left one, and how far on to the others.</summary>
        private struct Spot
        {
            public int At;
            public float Right, Low;
        }

        private struct Entry
        {
            public int At, Quarter;
            public float RimCover, RestCover, RimLight, RestLight;
        }

        /// <summary>For each place the light that came and how much of what is behind it stays, and the same without all that is painted.</summary>
        private sealed class Map
        {
            public readonly float[] Light = new float[LightGate.Places], Stays = new float[LightGate.Places], LightBefore = new float[LightGate.Places], StaysBefore = new float[LightGate.Places];
            private readonly float[] _light = new float[LightGate.Places], _cover = new float[LightGate.Places];
            private readonly int[] _touched = new int[LightGate.Places];
            private int _touches;

            public float CoverAt(int place) => 1 - Stays[place];
            public float CoverBefore(int place) => 1 - StaysBefore[place];

            public void Clear()
            {
                Array.Clear(Light, 0, Light.Length);
                Fill(Stays, 1);
            }

            public void Keep() => (_, _) = (Copy(Light, LightBefore), Copy(Stays, StaysBefore));
            public void Again() => (_, _) = (Copy(LightBefore, Light), Copy(StaysBefore, Stays));

            private static bool Copy(float[] from, float[] to)
            {
                Array.Copy(from, to, from.Length);
                return true;
            }

            /// <summary>Over all that is there.</summary>
            public void Lay(int place, float goes, float light) => (Light[place], Stays[place]) = ((Light[place] * (1 - goes)) + light, Stays[place] * (1 - goes));

            /// <summary>Beside the other pieces of the same picture, until <see cref="Close"/>.</summary>
            public void Beside(int place, float goes, float light)
            {
                if (_cover[place] == 0 && _light[place] == 0) _touched[_touches++] = place;
                (_cover[place], _light[place]) = (_cover[place] + goes + 1e-9f, _light[place] + light);
            }

            public void Close()
            {
                for (var i = 0; i < _touches; i++)
                {
                    var place = _touched[i];
                    Lay(place, Math.Min(1, _cover[place]), _light[place]);
                    (_cover[place], _light[place]) = (0, 0);
                }
                _touches = 0;
            }

            /// <summary>The share of all that is painted here that would be just as much as this. More than 1: there is room for so much more.</summary>
            public float Less(int place, float mostLight, float mostCover)
            {
                float less = 3, light = Light[place] - LightBefore[place], stays = Math.Max(1e-4f, Stays[place]), before = StaysBefore[place], least = 1 - mostCover;
                if (light > 1e-4f) less = Math.Min(less, Math.Max(0, (mostLight - LightBefore[place]) / light));
                if (stays < before - 1e-4f) less = Math.Min(less, before <= least ? 0 : (float)(Math.Log(least / before) / Math.Log(stays / before)));
                return less;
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
