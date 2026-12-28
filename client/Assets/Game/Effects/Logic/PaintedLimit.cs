using System;
using Game.BattleView;

namespace Game.Effects
{
    /// <summary>
    /// How strong the painted fire may be in each place of the field, so that the limits of light (rulings R87, R91) and the last gate need not weaken
    /// all of it at once: strong where it hits, for a moment, and everywhere else and later as strong as a place may be. Where there is more, the
    /// broad dark flames give way first and the bright hearts stay, so it looks as strong as it is painted. The limits themselves are in Impact and hold
    /// without this.
    /// </summary>
    internal sealed class PaintedLimit
    {
        // LightLimits in Impact, each a little less: these here round otherwise.
        private const float Around = .33f, Moment = .85f, Glows = .56f, CoreShare = .10f, BossShare = .29f, MomentSeconds = .066f, GlowEnds = .28f, CoreEnds = .45f, CoreRests = .33f;

        /// <summary>No color of the painted pictures is brighter than this, linear.</summary>
        private const float Lightest = .6f;

        /// <summary>
        /// The last gate counts for each place how often it turned from brighter to darker or back within a second, on several grounds, and holds back what
        /// could begin a fourth flash. So where nothing is a place may have turned three times before it gets brighter once more, and twice where something is.
        /// </summary>
        private const int Grounds = 9;
        private const float Bare = .06f;
        private const double Second = 1.08;
        private const float Step = .055f, Back = .045f, Counted = .13f;

        /// <summary>Sparks and lines may take this much of the room in a place, the painted fire has the rest.</summary>
        private const float ForSparks = .6f;

        /// <summary>How bright the color of each element is, linear, in the order of Element: ImpactRows.LightOf has the same, and a test compares them.</summary>
        internal static readonly float[] Tints = { 1, .22f, .26f, .30f, .44f, .20f };

        private readonly LightMap _places = new LightMap(); // only for where they are
        // What is there: the light that came, and how much of what is behind stays. And the same without all that is painted.
        private readonly float[] _adds = new float[LightGate.Places], _stays = new float[LightGate.Places], _addsBefore = new float[LightGate.Places], _staysBefore = new float[LightGate.Places];
        private readonly float[] _mostLight = new float[LightGate.Places], _mostCover = new float[LightGate.Places], _less = new float[LightGate.Places];
        private readonly float[] _heart = new float[LightGate.Places], _body = new float[LightGate.Places], _sparks = new float[LightGate.Places];
        private readonly float[] _light = new float[LightGate.Places], _cover = new float[LightGate.Places]; // of the picture before
        private readonly Eye[] _eyes = new Eye[LightGate.Places * Grounds];
        private readonly (int At, float There, float Hot)[] _on = new (int, float, float)[LightGate.Places];
        private int _found;
        private double _now, _coreAt = double.NegativeInfinity;
        private float _wide = 60, _high = 60, _x, _y, _area, _box;

        public PaintedLimit() => Forget();

        public void Forget()
        {
            for (var i = 0; i < _eyes.Length; i++) _eyes[i] = new Eye { Far = i % Grounds / (Grounds - 1f), From = i % Grounds / (Grounds - 1f), Last = double.NegativeInfinity, Second = double.NegativeInfinity, Third = double.NegativeInfinity, Fourth = double.NegativeInfinity };
            Array.Clear(_light, 0, _light.Length);
            Array.Clear(_cover, 0, _cover.Length);
            _coreAt = double.NegativeInfinity;
        }

        /// <summary>A new picture. The clock is a real one.</summary>
        public void Begin(double now, FieldLayout layout)
        {
            _now = now;
            (_wide, _high) = (layout.Width / LightGate.Columns, layout.FieldHeight / LightGate.Rows);
            _places.Fit(layout.Width, layout.FieldHeight);
            Array.Clear(_adds, 0, _adds.Length);
            for (var i = 0; i < _stays.Length; i++) _stays[i] = 1;
            Array.Clear(_heart, 0, _heart.Length);
            Array.Clear(_body, 0, _body.Length);
            Array.Clear(_sparks, 0, _sparks.Length);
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
            float tint = Tints[(int)quad.Element], light = tint * quad.Light, core = Hot(tint) * quad.Core;
            for (var i = 0; i < _found; i++)
            {
                var (at, there, hot) = _on[i];
                var goes = Math.Min(EffectSheet.HidesAtMost, there * quad.Cover);
                _adds[at] = (_adds[at] * (1 - goes)) + (light * there) + (core * hot);
                _stays[at] *= 1 - goes;
            }
        }

        /// <summary>A spark, a line or a glow wants to be there.</summary>
        public void Sparks(in EffectQuad quad)
        {
            Find(quad);
            float tint = Tints[(int)quad.Element], light = tint * quad.Light, core = Hot(tint) * quad.Core;
            for (var i = 0; i < _found; i++)
            {
                var (at, there, hot) = _on[i];
                _sparks[at] += Math.Max(there * quad.Cover, (light * there) + (core * hot));
            }
        }

        private static float Hot(float tint) => tint + ((1 - tint) * .65f);

        /// <summary>So much of a painted piece wants to be there.</summary>
        public void Wants(in EffectQuad quad, float heart, float body)
        {
            Find(quad);
            for (var i = 0; i < _found; i++)
            {
                // The logarithm of what stays, so that they can be added up.
                var (at, there, _) = _on[i];
                _heart[at] += (float)Math.Log(1 - Math.Min(.99f, heart * there));
                _body[at] += (float)Math.Log(1 - Math.Min(.99f, body * there));
            }
        }

        /// <summary>All of it is there: from here on the two maps say which share of it may be shown.</summary>
        public void Solve(bool isCalm)
        {
            Array.Copy(_adds, _addsBefore, _adds.Length);
            Array.Copy(_stays, _staysBefore, _stays.Length);
            var age = _now - _coreAt;
            var most = age < MomentSeconds ? Moment : age < GlowEnds ? Glows : age < CoreEnds ? Glows + ((Around - Glows) * (float)((age - GlowEnds) / (CoreEnds - GlowEnds))) : Around;
            if (isCalm) most = Around;
            _area = CoreShare * LightGate.Places * _wide * _high;
            if (_box > 0 && age >= MomentSeconds) _area = Math.Min(_area, BossShare * _box);
            for (var i = 0; i < LightGate.Places; i++)
            {
                (_mostLight[i], _mostCover[i], _less[i]) = (1, 1, 1);
                if (_heart[i] == 0 && _body[i] == 0 && _sparks[i] == 0) { (_heart[i], _body[i], _sparks[i]) = (1, 1, 1); continue; }
                float right = ((i % LightGate.Columns) + .5f) * _wide - _x, down = ((i / LightGate.Columns) + .5f) * _high - _y;
                var limit = ((right * right) + (down * down)) * (float)Math.PI < _area ? most : Around;
                if (isCalm) limit *= .6f;
                var (light, cover) = (limit, limit);
                Hold(i, ref light, ref cover);
                (_mostLight[i], _mostCover[i]) = (light, cover);
                var stay = _stays[i];
                var free = Math.Max(0, Math.Min(light - _adds[i], cover - 1 + stay));
                var sparks = Math.Min(_sparks[i], free * (_heart[i] == 0 && _body[i] == 0 ? 1 : ForSparks));
                _sparks[i] = _sparks[i] > 0 ? sparks / _sparks[i] : 1;
                var room = Math.Min(1 - ((1 - cover) / stay), (light - _adds[i] - sparks) / Lightest);
                if (room <= 0) { (_heart[i], _body[i]) = (0, 0); continue; }
                var stays = (float)Math.Log(1 - Math.Min(.99f, room));
                // (1 - a) to the power of f is no more than 1 - f * a, for each piece: so all pieces with this share of theirs stay within the room.
                var heart = _heart[i] < stays ? stays / _heart[i] : 1;
                stays -= _heart[i] * heart;
                (_heart[i], _body[i]) = (heart, _body[i] < stays ? Math.Max(0, stays / _body[i]) : 1);
            }
        }

        /// <summary>
        /// It was laid with these shares, to try. A piece takes them from the places round it, so in some there still is too much: less there, a little less beside
        /// it, and all of it goes again.
        /// </summary>
        /// <returns>All is well.</returns>
        public bool Correct()
        {
            var isWell = true;
            for (var i = 0; i < LightGate.Places; i++)
            {
                _less[i] = 1;
                if (_adds[i] > _mostLight[i] && _adds[i] > _addsBefore[i]) _less[i] = Math.Max(0, (_mostLight[i] - _addsBefore[i]) / (_adds[i] - _addsBefore[i]));
                var least = 1 - _mostCover[i];
                if (_stays[i] < least && _stays[i] < _staysBefore[i]) _less[i] = Math.Min(_less[i], _staysBefore[i] <= least ? 0 : (float)(Math.Log(least / _staysBefore[i]) / Math.Log(_stays[i] / _staysBefore[i])));
                isWell &= _less[i] > .98f;
            }
            if (!isWell)
                for (var row = 0; row < LightGate.Rows; row++)
                    for (var column = 0; column < LightGate.Columns; column++)
                    {
                        var i = (row * LightGate.Columns) + column;
                        var beside = 1f;
                        for (var y = Math.Max(0, row - 1); y <= Math.Min(LightGate.Rows - 1, row + 1); y++)
                            for (var x = Math.Max(0, column - 1); x <= Math.Min(LightGate.Columns - 1, column + 1); x++) beside = Math.Min(beside, _less[(y * LightGate.Columns) + x]);
                        var less = Math.Min(_less[i], (float)Math.Sqrt(beside));
                        (_heart[i], _body[i], _sparks[i]) = (_heart[i] * less, _body[i] * less, _sparks[i] * less);
                    }
            Array.Copy(_addsBefore, _adds, _adds.Length);
            Array.Copy(_staysBefore, _stays, _stays.Length);
            return isWell;
        }

        /// <summary>The share of the two that may be shown here. Between the places it goes over from one to the other.</summary>
        public (float Heart, float Body, float Sparks) At(float x, float y)
        {
            float across = Math.Min(LightGate.Columns - 1.001f, Math.Max(0, (x / _wide) - .5f)), down = Math.Min(LightGate.Rows - 1.001f, Math.Max(0, (y / _high) - .5f));
            int column = (int)across, row = (int)down;
            float right = across - column, low = down - row;
            var i = (row * LightGate.Columns) + column;
            return (Between(_heart, i, right, low), Between(_body, i, right, low), Between(_sparks, i, right, low));
        }

        /// <summary>The picture is as it will be.</summary>
        public void End()
        {
            for (var i = 0; i < LightGate.Places; i++)
            {
                (_light[i], _cover[i]) = (_adds[i], 1 - _stays[i]);
                for (var g = 0; g < Grounds; g++)
                {
                    ref var eye = ref _eyes[(i * Grounds) + g];
                    var light = _adds[i] + (_stays[i] * g / (Grounds - 1));
                    if (eye.Way * (light - eye.Far) >= 0 && eye.Way != 0)
                    {
                        // Further the same way: as late as the moment in which it was large enough for everybody to see.
                        if (light != eye.Far && Math.Abs(eye.Far - eye.From) < Counted) eye.Last = _now;
                        eye.Far = light;
                    }
                    else if (Math.Abs(light - eye.Far) > Step) (eye.Way, eye.From, eye.Far, eye.Fourth, eye.Third, eye.Second, eye.Last) = (Math.Sign(light - eye.Far), eye.Far, light, eye.Third, eye.Second, eye.Last, _now);
                }
            }
        }

        /// <summary>
        /// Where a place turned too often on one ground it does not turn there again: it may go on the way it goes, and back by less than a step. As much
        /// light as that leaves, and as much that covers.
        /// </summary>
        private void Hold(int place, ref float light, ref float cover)
        {
            var isBare = _light[place] < Bare && _cover[place] < Bare;
            for (var g = 0; g < Grounds; g++)
            {
                ref var eye = ref _eyes[(place * Grounds) + g];
                if (_now - (isBare ? eye.Fourth : eye.Third) >= Second) continue;
                var ground = g / (Grounds - 1f);
                // What brings light covers as much at the least. So with this light it is no brighter here than what it may be.
                if (eye.Way < 0 && ground < 1) light = Math.Min(light, Math.Max(_light[place], (eye.Far + Back - ground) / (1 - ground)));
                if (eye.Way > 0 && ground > 0) cover = Math.Min(cover, Math.Max(_cover[place], 1 - ((eye.Far - Back) / ground)));
            }
            (light, cover) = (Math.Max(light, 0), Math.Max(cover, 0));
        }

        private static float Between(float[] map, int at, float right, float low)
        {
            float above = map[at] + ((map[at + 1] - map[at]) * right), below = map[at + LightGate.Columns] + ((map[at + LightGate.Columns + 1] - map[at + LightGate.Columns]) * right);
            return above + ((below - above) * low);
        }

        /// <summary>
        /// Which places a piece lies on, and how much of its shape is there: as LightPainter in Impact counts it, or what is within the limits here is not there.
        /// Something small is all in one of them.
        /// </summary>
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

        /// <summary>How bright a place is on one ground: which way it goes, how far it came, and when it turned the last times.</summary>
        private struct Eye
        {
            public int Way;
            public float Far, From;
            public double Last, Second, Third, Fourth;
        }
    }
}
