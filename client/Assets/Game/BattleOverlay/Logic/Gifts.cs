using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>
    /// What an item or an ability did for us, in green for about a second: what grew stronger, or a barrier. Over the head of the one who got it, or once over the party when everybody did. Two lines at most, the
    /// newest two. They ask for a place after everything else, so they never push a number away, and who finds none says it with the signs on his card alone.
    /// </summary>
    public sealed class Gifts
    {
        public const int Lines = 2;
        public const float Seconds = 1;

        private const float Row = 35, Comes = .14f, Goes = .12f, Over = 10, Rises = 14;
        private const int Barrier = StatKinds.Count, Nothing = -1;

        /// <summary>So many at least are a party. Two have each their own word.</summary>
        private const int FromHere = 3;

        private readonly Fight _fight;
        private readonly string[] _words = new string[Barrier + 1], _forAll = new string[Barrier + 1];
        private readonly float[] _wide = new float[Barrier + 1], _wideForAll = new float[Barrier + 1];
        private readonly One[] _all;
        private readonly One _party = new One(null);
        private float _rim, _above;

        internal Gifts(Fight fight, FightWords words, Func<string, string, float> width)
        {
            _fight = fight;
            for (var i = 0; i < _words.Length; i++)
            {
                var helps = i >= Barrier || Signs.Helps((StatKind)i);
                _words[i] = i == Barrier ? words[TextIds.Barrier] : helps ? words[TextIds.StatOf + (StatKind)i] : "";
                _wide[i] = helps ? width(_words[i], "small") : 0;
                _forAll[i] = helps ? words[TextIds.SubjectOf + "allies"] + ": " + _words[i] : "";
                _wideForAll[i] = helps ? width(_forAll[i], "small") : 0;
            }
            var ours = new List<One>();
            foreach (var figure in fight.Figures)
                if (!figure.IsEnemy) ours.Add(new One(figure));
            _all = ours.ToArray();
        }

        /// <summary>For tests: what stands over whom now.</summary>
        internal IEnumerable<(Figure? Figure, Group Group, string First, string Second)> Shown
        {
            get
            {
                if (_party.Since < Seconds) yield return (null, _party.Group, Word(_party, _party.First), Word(_party, _party.Second));
                foreach (var one in _all)
                    if (one.Since < Seconds) yield return (one.Figure, one.Group, Word(one, one.First), Word(one, one.Second));
            }
        }

        /// <summary>One of them can be read now.</summary>
        internal bool Any => _party.Since < Seconds || Array.Exists(_all, one => one.Since < Seconds);

        internal void Fit(Sheet sheet)
        {
            _rim = sheet.Look.Role("small").OutlineWidth;
            _above = sheet.Glass.Above;
            Fit(sheet, _party, "Gift all");
            foreach (var one in _all) Fit(sheet, one, "Gift " + (one.Figure!.Unit.Index + 1));
        }

        private static void Fit(Sheet sheet, One one, string id)
        {
            one.Group = sheet.Add(id, new Box(0, 0, 10, Row * Lines));
            for (var i = 0; i < Lines; i++)
            {
                one.Rows[i] = one.Group.Word("/" + (i + 1), new Box(0, i * Row, 10, Row), "small");
                one.Rows[i].WordColor = "gain";
            }
            one.Group.On = false;
            one.IsNew = true;
            one.Berth.Leave();
        }

        /// <summary>After each tick of the sim.</summary>
        internal void Read()
        {
            if (_fight.State.Tick <= 1) return; // what each one brings along stands in his book
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var what = WhatOf(events[i]);
                if (what == Nothing || IsSaid(events, i, what)) continue;
                // The same for everybody is one word for the whole party, and not the same word four times.
                int got = 0, ours = 0;
                foreach (var one in _all)
                {
                    if (!one.Figure!.Unit.Present || !one.Figure.Unit.Alive) continue;
                    ours++;
                    if (Gets(events, one.Figure.Unit.Index, what)) got++;
                }
                if (got >= FromHere && got == ours) Say(_party, what);
                else
                    foreach (var one in _all)
                        if (Gets(events, one.Figure!.Unit.Index, what)) Say(one, what);
            }
        }

        /// <summary>What it says, or nothing. Healing has its green number already.</summary>
        private static int WhatOf(in BattleEvent e) => e.Target < 0 || e.Amount <= 0 ? Nothing
            : e.Type == BattleEventType.BarrierStarted ? Barrier
            : e.Type == BattleEventType.BuffStarted && Signs.Helps((StatKind)e.Kind) ? e.Kind : Nothing;

        private static bool Gets(EventLog events, int unit, int what)
        {
            for (var i = 0; i < events.Count; i++)
                if (events[i].Target == unit && WhatOf(events[i]) == what) return true;
            return false;
        }

        private static bool IsSaid(EventLog events, int before, int what)
        {
            for (var i = 0; i < before; i++)
                if (WhatOf(events[i]) == what) return true;
            return false;
        }

        /// <summary>For tests.</summary>
        /// <param name="what">A StatKind, or the one behind them.</param>
        internal void Say(int unit, int what)
        {
            foreach (var one in _all)
                if (one.Figure!.Unit.Index == unit) Say(one, what);
        }

        private static void Say(One one, int what)
        {
            if (one.Since >= Seconds)
            {
                (one.First, one.Second, one.Since) = (what, Nothing, 0);
                one.Berth.Leave();
            }
            else if (one.First == what || one.Second == what) one.Since = Math.Min(one.Since, Comes); // the same again: it stays longer
            else (one.First, one.Second, one.Since) = one.Second == Nothing ? (one.First, what, Math.Min(one.Since, Comes)) : (one.Second, what, Math.Min(one.Since, Comes));
            one.IsNew = true;
        }

        /// <param name="isDark">The way to the next battle, or the large word over the field: they wait until it is gone.</param>
        internal void Draw(float seconds, FieldLayout layout, double now, Board board, bool isDark)
        {
            // Not under the notch of the phone.
            var all = board.All;
            var top = Math.Max(all.Y, _above + 4);
            board.All = new Box(all.X, top, all.Width, all.Bottom - top);
            Draw(_party, seconds, layout, now, board, isDark);
            foreach (var one in _all) Draw(one, seconds, layout, now, board, isDark);
            board.All = all;
        }

        private void Draw(One one, float seconds, FieldLayout layout, double now, Board board, bool isDark)
        {
            if (one.Since >= Seconds || isDark || (one.Figure is { } figure && (!figure.Unit.Present || !figure.Unit.Alive)) || !Head(layout, one.Figure, out var x, out var y))
            {
                one.Group.On = false;
                one.Berth.Leave();
                if (one.Since < Seconds && !isDark) one.Since += seconds;
                return;
            }
            var rows = one.Second == Nothing ? 1 : 2;
            var wide = Math.Max(WideOf(one, one.First), rows > 1 ? WideOf(one, one.Second) : 0) + 2 * _rim;
            if (one.IsNew)
            {
                one.IsNew = false;
                one.Rows[0].Say(Word(one, one.First));
                one.Rows[1].On = rows > 1;
                if (rows > 1) one.Rows[1].Say(Word(one, one.Second));
                for (var i = 0; i < Lines; i++) one.Rows[i].Box = new Box(5 - wide / 2, i * Row, wide, Row);
            }
            float high = rows * Row, up = Rises * Math.Min(1, one.Since / Seconds);
            var wants = new Box(x - wide / 2, y - high - Over - up, wide, high);
            // Rather no word than one over a face, or one that seems to be another one's: the sign on the card says it too.
            if (one.Berth.Put(board, wants, now) is { } box && !board.IsSpared(box) && (one.Figure == null || IsHis(layout, one.Figure, box)))
            {
                float comes = Math.Min(1, one.Since / Comes), goes = Math.Min(1, (Seconds - one.Since) / Goes);
                one.Group.On = true;
                one.Group.Scale = (.7f + .3f * comes) * (.6f + .4f * goes);
                // The group is as high as two lines, and grows round its middle.
                (one.Group.X, one.Group.Y) = (box.MiddleX - 5, box.MiddleY - Row - (high / 2 - Row) * one.Group.Scale);
            }
            else
            {
                one.Group.On = false;
                one.Berth.Leave();
            }
            one.Since += seconds;
        }

        /// <summary>Over whom it stands: his head, or the middle of the party over the highest head. False: nobody is there.</summary>
        private bool Head(FieldLayout layout, Figure? figure, out float x, out float y)
        {
            (x, y) = (0, float.PositiveInfinity);
            var count = 0;
            foreach (var one in _all)
            {
                if ((figure != null && one.Figure != figure) || !one.Figure!.Unit.Present || !one.Figure.Unit.Alive) continue;
                var place = _fight.PlaceOnGlass(layout, one.Figure);
                (x, y, count) = (x + place.X, Math.Min(y, place.HeadY), count + 1);
            }
            if (count > 0) x /= count;
            return count > 0;
        }

        /// <summary>No other head is nearer to it than his own.</summary>
        private bool IsHis(FieldLayout layout, Figure own, Box box)
        {
            var far = Far(layout, own, box);
            for (var i = 0; i < _fight.Figures.Count; i++)
            {
                var other = _fight.Figures[i];
                if (other != own && other.Unit.Present && other.Unit.Alive && Far(layout, other, box) < far) return false;
            }
            return true;
        }

        private float Far(FieldLayout layout, Figure figure, Box box)
        {
            var place = _fight.PlaceOnGlass(layout, figure);
            float dx = place.X - box.MiddleX, dy = place.HeadY - box.MiddleY;
            return dx * dx + dy * dy;
        }

        private string Word(One one, int what) => what == Nothing ? "" : (one.Figure == null ? _forAll : _words)[what];
        private float WideOf(One one, int what) => (one.Figure == null ? _wideForAll : _wide)[what];

        private sealed class One
        {
            public One(Figure? figure)
            {
                Figure = figure;
                // A short leash, or nobody knows whose it is. That of the whole party may stand anywhere over them.
                Berth = figure == null ? new Berth(260, 260, 140, false) : new Berth(80, 80, 30, false);
            }

            /// <summary>Null: the whole party.</summary>
            public Figure? Figure { get; }
            public Group Group = null!;
            public readonly Mark[] Rows = new Mark[Lines];
            public readonly Berth Berth;
            public int First = Nothing, Second = Nothing;
            public float Since = float.PositiveInfinity;
            public bool IsNew;
        }
    }
}
