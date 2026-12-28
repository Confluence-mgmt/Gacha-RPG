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
        private const int Grounds = 9, Comes = 4, ComesOnTop = 3, Turns = 4;
        private const float Step = .07f, Counted = .12f, Brightest = .9f, StaysBelow = .055f, GetsLess = .97f;
        public const double Second = 1.07;

        /// <summary>A blow comes and goes.</summary>
        private const int Saved = 2;

        /// <summary>What is weaker than this would only use up what the next great blow needs.</summary>
        private const float WorthATurn = .12f;

        /// <summary>The gate lets 27 places go on whatever happens there: a few less.</summary>
        private const int First = 22, FirstInTheDark = 8;

        /// <summary>So much can be seen of what burns behind a boss.</summary>
        private const float Behind = .25f;

        /// <summary>So little of a place's own is nothing that could be made less.</summary>
        private const float HardlyAny = .005f;

        /// <summary>A place where nothing may be takes no more than this from those beside it in one round, or they all go out with it.</summary>
        private const float MostAtOnce = .85f;

        /// <summary>So often the shares are looked at again.</summary>
        private const int Rounds = 6, Looks = 3;

        /// <summary>A line is looked at so many times along its way at the most.</summary>
        private const int MostAlong = 64;

        private readonly LightMap _places = new LightMap(); // only for where they are
        private readonly Item[] _items;
        private readonly Entry[] _entries;
        private readonly Map _counted = new Map(), _real = new Map();
        private readonly float[] _mostLight = new float[LightGate.Places], _mostCover = new float[LightGate.Places], _less = new float[LightGate.Places], _share = new float[LightGate.Places], _next = new float[LightGate.Places];
        private readonly float[] _lightWas = new float[LightGate.Places], _coverWas = new float[LightGate.Places]; // in the picture before
        private readonly Eye[] _eyes = new Eye[LightGate.Places * Grounds];
        private readonly double[] _turns = new double[LightGate.Places * Grounds * Turns]; // the last ones first
        private readonly (int At, float There, float Hot)[] _on = new (int, float, float)[LightGate.Places];
        private readonly float[] _seen = new float[LightGate.Places]; // how much fire a player would see there
        private readonly float[] _ghost = new float[LightGate.Places], _ghostWas = new float[LightGate.Places];
        private readonly int[] _shape = new int[LightGate.Places], _shapeWas = new int[LightGate.Places];
        private readonly int[] _rank = new int[LightGate.Places]; // 0: none of the first ones
        private readonly float[] _corners = new float[8]; // of one piece: the shares of its rims, and of the rest
        private int _found, _count, _end;
        private double _now, _coreAt = double.NegativeInfinity, _usedUntil = double.NegativeInfinity, _newUntil = double.NegativeInfinity;
        private float _wide = 60, _high = 60, _left, _top, _shareWas = 1;
        private LightBox _boss;
        private bool _saves, _isDark, _allTurn;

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
            Fill(_share, 1);
            Array.Clear(_coverWas, 0, _coverWas.Length);
            Array.Clear(_shapeWas, 0, _shapeWas.Length);
            Array.Clear(_ghostWas, 0, _ghostWas.Length);
            _counted.Clear();
            (Shown, IsShown) = (1, true);
            (_coreAt, _usedUntil, _newUntil, _shareWas) = (double.NegativeInfinity, double.NegativeInfinity, double.NegativeInfinity, 1);
        }

        /// <summary>A new picture. The clock is a real one.</summary>
        /// <param name="view">The places are those of the glass, as for the gate: when the camera is near, less of the field lies in each.</param>
        public void Begin(double now, FieldLayout layout, in FieldView view)
        {
            (_now, _count, _end, _boss, _saves, _isDark, _allTurn) = (now, 0, 0, default, false, false, false);
            _places.Fit(layout.Width, layout.FieldHeight);
            _places.See(view);
            (_wide, _high) = (_places.Wide, _places.High);
            var (left, top) = _places.MiddleOf(0, 0);
            (_left, _top) = (left - (_wide / 2), top - (_high / 2));
            _counted.Clear();
            _real.Clear();
            Array.Clear(_seen, 0, _seen.Length);
        }

        /// <summary>Whether a new core may begin now, so many seconds after the one before.</summary>
        public bool HasCore => _now - _coreAt >= CoreEnds + CoreRests;

        /// <summary>Now is the moment of the core.</summary>
        public void Core() => _coreAt = _now;

        /// <summary>A greater blow comes within a second: until then each place comes and goes only once, so that it still may.</summary>
        public void Save() => _saves = true;

        /// <summary>There is a dark behind it, so for the gate each place has something on it already.</summary>
        /// <param name="goes">It gets less in this picture, and with it every place turns. The gate wants more room for one where something comes besides: only a few may have that.</param>
        public void Dark(bool goes) => (_isDark, _allTurn) = (true, goes);

        /// <summary>A boss stands here.</summary>
        public void Boss(in LightBox box) => _boss = box;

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
            item = new Item { A = SpotAt(quad.X, quad.Y), IsSpark = true, IsGlow = IsGlow(quad), Picture = -1, Counted = _end };
            var (light, core) = LightOf(quad);
            for (var i = 0; i < _found; i++)
                _entries[_end++] = new Entry { At = _on[i].At, RimCover = Math.Min(EffectSheet.HidesAtMost, _on[i].There * quad.Cover), RimLight = (light * _on[i].There) + (core * _on[i].Hot) };
            item.Real = _end;
            var shape = EffectAtlas.CoarseOf(quad.Cell);
            var share = quad.Width * quad.Height * quad.Flat / (_wide * _high);
            for (var i = item.Counted; i < item.Real; i++) _seen[_entries[i].At] += _entries[i].RimCover;
            if (share >= 1 && quad.Width > _wide)
            {
                for (var i = item.Counted; i < item.Real; i++) _entries[_end++] = _entries[i];
            }
            else
            {
                // A line lies on all the places that it goes through, a bit of it on each.
                var looks = Math.Max(1, Math.Min(MostAlong, (int)(quad.Height / (_wide * .3f)) + 1));
                var turn = quad.Turn * (float)Math.PI / 180;
                float aside = -(float)Math.Sin(turn) * quad.Height, up = (float)Math.Cos(turn) * quad.Height * quad.Flat;
                for (var i = 0; i < looks; i++)
                {
                    var along = ((i + .5f) / looks) - .5f;
                    // As thick as it is there: a blade has a broad middle and thin ends.
                    float there = 0, hot = 0;
                    int first = i * EffectAtlas.Fine / looks, last = Math.Max(first + 1, (i + 1) * EffectAtlas.Fine / looks);
                    for (var k = first * EffectAtlas.Fine; k < last * EffectAtlas.Fine; k++) (there, hot) = (there + shape[k * 2], hot + shape[(k * 2) + 1]);
                    var part = share / looks / ((last - first) * EffectAtlas.Fine);
                    (there, hot) = (there * part, hot * part);
                    if (PlaceAt(quad.X + (aside * along), quad.Y - (up * along)) is var at && at >= 0) _entries[_end++] = new Entry { At = at, RimCover = there * quad.Cover, RimLight = (light * there) + (core * hot) };
                }
            }
            item.End = _end;
            return true;
        }

        /// <summary>It is no line and no spark.</summary>
        public static bool IsGlow(in EffectQuad quad) => quad.Cell != EffectCell.Ember;

        /// <summary>A painted piece wants to be there.</summary>
        /// <param name="picture">Pieces of one picture lie beside each other, those of two over each other.</param>
        /// <param name="rim">How much of the piece the rims cover, and what light they bring: as Impact counts it, and really.</param>
        /// <param name="quarters">For the upper left one, the upper right, the lower left and the lower right, how many times as much of it is there as on the whole.</param>
        /// <returns>As for a spark.</returns>
        public bool Wants(in EffectQuad quad, int picture, in Amount rim, in Amount rest, float[] quarters)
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
                if (PlaceAt(x, y) is not (var at and >= 0)) continue;
                Add(i, at, share * quarters[i], rim.Cover, rest.Cover, rim.Light, rest.Light);
                _seen[at] += share * quarters[i] * (rim.Cover + rest.Cover) * (p.A.Rim + p.B.Rim + p.C.Rim + p.D.Rim) / 4 * (quad.IsBetween || !IsOnBoss(at) ? 1 : Behind);
            }
            item.End = _end;
            return true;

            void Add(int quarter, int at, float there, float rimCover, float restCover, float rimLight, float restLight) =>
                _entries[_end++] = new Entry { Quarter = quarter, At = at, RimCover = there * rimCover, RestCover = there * restCover, RimLight = there * rimLight, RestLight = there * restLight };
        }

        private int PlaceAt(float x, float y)
        {
            int column = (int)Math.Floor((x - _left) / _wide), row = (int)Math.Floor((y - _top) / _high);
            return column < 0 || column >= LightGate.Columns || row < 0 || row >= LightGate.Rows ? -1 : (row * LightGate.Columns) + column;
        }

        /// <summary>All of it is there: from here on the map says which share of it may be shown.</summary>
        public void Solve(bool isCalm)
        {
            TurnWithTheOthers();
            _counted.Keep();
            _real.Keep();
            // From the picture before a little more, so that a fire is no other one in each picture. When a great one begins it is all, to begin with.
            for (var i = 0; i < _share.Length; i++) _share[i] = _now < _newUntil || (_lightWas[i] < .01f && _coverWas[i] < .01f) ? 1 : Math.Min(1, (_share[i] * 1.2f) + .02f);
            Limit(isCalm);
            for (var look = 0; look < Looks; look++)
            {
                for (var round = 0; round < Rounds; round++)
                {
                    Try();
                    if (Correct()) break;
                    if (round == Rounds - 1) Try();
                }
                if (look == Looks - 1 || !HoldWhatTurnsTooOften(look > 0)) return;
            }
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
            for (var i = 0; i < _count; i++)
            {
                ref var item = ref _items[i];
                float rim, rest = 0;
                if (item.IsSpark) rim = item.IsGlow ? RestOf(Of(item.A)) : SparksOf(Of(item.A));
                else
                {
                    Corner(0, item.Strong.A, item.A);
                    Corner(1, item.Strong.B, item.B);
                    Corner(2, item.Strong.C, item.C);
                    Corner(3, item.Strong.D, item.D);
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
                }
            }
            _real.Close();
        }

        /// <summary>Blades, lines and sparks are small and tell most: they come before the fire. Then its burning rims, then the rest, and with that the soft
        /// glows: they lie over many places, and would leave no light for the fire itself.</summary>
        private static float SparksOf(float share) => Math.Min(1, share * 4);
        private static float RimOf(float share) => Math.Min(1, share * 2);
        private static float RestOf(float share) => Math.Max(0, (share * 2) - 1);

        /// <summary>Each corner has its own share, and between them it goes over from one to the other.</summary>
        private void Corner(int at, float strong, in Spot spot)
        {
            var share = Of(spot);
            (_corners[at], _corners[at + 4]) = (Math.Min(EffectSheet.HidesAtMost, strong * RimOf(share)), Math.Min(EffectSheet.HidesAtMost, strong * RestOf(share)));
        }

        /// <summary>The share in the middle of a quarter of a piece: the upper left one, the upper right, the lower left and the lower right.</summary>
        private float Quarter(int first, int quarter)
        {
            float a = quarter % 2 == 0 ? .25f : .75f, d = quarter < 2 ? .25f : .75f;
            return (((_corners[first] * (1 - a)) + (_corners[first + 3] * a)) * (1 - d)) + (((_corners[first + 1] * (1 - a)) + (_corners[first + 2] * a)) * d);
        }

        /// <summary>The places where most fire can be seen, the first one first: they are the core when it is time for one, whatever shape the fire has.</summary>
        private void Choose()
        {
            const int most = (int)(CoreShare * LightGate.Places);
            var onBoss = 0;
            for (var i = 0; i < LightGate.Places; i++) onBoss += IsOnBoss(i) ? 1 : 0;
            onBoss = (int)(BossShare * onBoss);
            // Whoever was one stays one, or it would come and go.
            for (var i = 0; i < LightGate.Places; i++) (_seen[i], _rank[i]) = (_seen[i] * (_rank[i] > 0 ? 1.5f : 1), 0);
            for (var rank = 1; rank <= most; rank++)
            {
                var best = -1;
                for (var i = 0; i < LightGate.Places; i++)
                    if (_rank[i] == 0 && _seen[i] > .05f && (best < 0 || _seen[i] > _seen[best]) && (onBoss > 0 || !IsOnBoss(i))) best = i;
                if (best < 0) return;
                _rank[best] = rank;
                if (IsOnBoss(best)) onBoss--;
            }
        }

        /// <summary>An enemy with the soft dark round him, who is all dark himself when he is struck. Where that comes or goes in a deep dark, also because the camera moves, a place turns.</summary>
        public void Shape(in LightBox box, bool isStruck)
        {
            for (var i = 0; i < LightGate.Places; i++)
                if (IsIn(box, i)) _shape[i] += isStruck ? 2 : 1;
        }

        /// <summary>An after-image of whoever leaps: it is light, and comes and goes with him.</summary>
        public void Ghost(in LightBox box, float light)
        {
            for (var i = 0; i < LightGate.Places; i++)
                if (IsIn(box, i)) _ghost[i] += light;
        }

        private void TurnWithTheOthers()
        {
            for (var i = 0; i < LightGate.Places; i++)
            {
                var isTurn = _shape[i] != _shapeWas[i] || Math.Abs(_ghost[i] - _ghostWas[i]) > Step;
                for (var g = 0; g < Grounds && _isDark && isTurn; g++) Turn(((i * Grounds) + g) * Turns);
                if (isTurn) (_shapeWas[i], _ghostWas[i]) = (_shape[i], _ghost[i]);
                (_shape[i], _ghost[i]) = (0, 0);
            }
        }

        /// <param name="first">Of the turns of one eye.</param>
        private void Turn(int first)
        {
            for (var k = Turns - 1; k > 0; k--) _turns[first + k] = _turns[first + k - 1];
            _turns[first] = _now;
        }

        private bool IsOnBoss(int place) => IsIn(_boss, place);

        private bool IsIn(in LightBox box, int place)
        {
            var (x, y) = _places.MiddleOf(place % LightGate.Columns, place / LightGate.Columns);
            return x > box.Left && x < box.Right && y > box.Top && y < box.Bottom;
        }

        /// <summary>How much may be in each place, light or cover.</summary>
        private void Limit(bool isCalm)
        {
            var age = _now - _coreAt;
            var most = age < MomentSeconds ? Moment : age < GlowEnds ? Glows : age < CoreEnds ? Glows + ((Around - Glows) * (float)((age - GlowEnds) / (CoreEnds - GlowEnds))) : Around;
            Choose();
            for (var i = 0; i < LightGate.Places; i++)
            {
                var limit = _rank[i] > 0 ? most : Around;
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
                if (_allTurn && (_rank[i] == 0 || _rank[i] > FirstInTheDark))
                {
                    (_mostLight[i], _mostCover[i], isAny) = (_lightWas[i] * GetsLess, _coverWas[i] * GetsLess, true);
                    continue;
                }
                var isBare = _coverWas[i] < Step && _lightWas[i] < Step;
                var may = (isBare && !_isDark ? Comes : ComesOnTop) - (_saves ? Saved : 0);
                var isUsed = _now < _usedUntil && (_rank[i] == 0 || _rank[i] > First);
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
                if (!isTurn || (!isOften && (isBare || _now < _newUntil) && Math.Max(light, cover) >= WorthATurn)) continue;
                (_mostLight[i], _mostCover[i]) = (Math.Min(_mostLight[i], Math.Max(_lightWas[i] * GetsLess, light * most)), Math.Min(_mostCover[i], Math.Max(_coverWas[i] * GetsLess, cover * most)));
                isAny = true;
            }
            return isAny;
        }

        private float LightOn(int place, int ground) => Math.Min(Brightest, _counted.Light[place] + (_counted.Stays[place] * ground / (Grounds - 1)));

        private static int TurnOf(in Eye eye, float light) => eye.Way >= 0 && light < eye.Far - Step ? -1 : eye.Way <= 0 && light > eye.Far + Step ? 1 : 0;

        /// <summary>
        /// A piece takes its shares from the places round it, so in some there still is too much: less there, a little less beside it, and all of it goes again.
        /// </summary>
        /// <returns>All is well.</returns>
        private bool Correct()
        {
            var isWell = true;
            for (var i = 0; i < LightGate.Places; i++)
            {
                _less[i] = Math.Min(1, Math.Min(_counted.Less(i, _mostLight[i], _mostCover[i]), _real.Less(i, _mostLight[i], _mostCover[i])));
                isWell &= _less[i] > .98f;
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
                            if (_less[from] < beside && _share[from] < HardlyAny) beside = _less[from];
                        }
                    _next[i] = _share[i] * Math.Min(_less[i], Math.Max(MostAtOnce, (float)Math.Sqrt(beside)));
                }
            Array.Copy(_next, _share, _share.Length);
            return false;
        }

        /// <summary>The share that may be shown here. Between the places it goes over from one to the other.</summary>
        public (float Rim, float Body, float Sparks) At(float x, float y)
        {
            var share = Of(SpotAt(x, y));
            return (RimOf(share), RestOf(share), SparksOf(share));
        }

        private Spot SpotAt(float x, float y)
        {
            float across = Math.Min(LightGate.Columns - 1.001f, Math.Max(0, ((x - _left) / _wide) - .5f)), down = Math.Min(LightGate.Rows - 1.001f, Math.Max(0, ((y - _top) / _high) - .5f));
            int column = (int)across, row = (int)down;
            return new Spot { At = (row * LightGate.Columns) + column, Right = across - column, Low = down - row };
        }

        private float Of(in Spot spot)
        {
            var map = _share;
            int at = spot.At, below = at + LightGate.Columns;
            float above = map[at] + ((map[at + 1] - map[at]) * spot.Right), under = map[below] + ((map[below + 1] - map[below]) * spot.Right);
            return above + ((under - above) * spot.Low);
        }

        /// <summary>How much of the picture came to the glass after all, and whether any of it did.</summary>
        public float Shown = 1;
        public bool IsShown = true;

        /// <summary>A great fire begins. Only then may a place get brighter again before it is dark: else each fire flickers its turns away before the next one comes.</summary>
        public void Begins() => _newUntil = _now + .1;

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
                        Turn(at * Turns);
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
            public bool IsSpark, IsGlow;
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
