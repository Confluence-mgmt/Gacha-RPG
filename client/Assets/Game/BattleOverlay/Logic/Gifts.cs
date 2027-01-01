using System;
using System.Collections.Generic;
using Game.BattleView;
using Game.Sim;
using Game.UiKit;

namespace Game.BattleOverlay
{
    /// <summary>
    /// What an item or an ability did for one of us, in green over his head for about a second: what grew stronger, a barrier, healing. Two lines at most, the newest two. They ask for a place after
    /// everything else, so they never push a number away, and who finds none says it with the signs on his card alone.
    /// </summary>
    public sealed class Gifts
    {
        public const int Lines = 2;
        public const float Seconds = 1;

        private const float Row = 35, Comes = .14f, Goes = .12f, Over = 10, Rises = 14;
        private const int Healing = StatKinds.Count, Barrier = Healing + 1, Nothing = -1;

        private readonly Fight _fight;
        private readonly string[] _words = new string[Barrier + 1];
        private readonly float[] _wide = new float[Barrier + 1];
        private readonly One[] _all;
        private float _rim;

        internal Gifts(Fight fight, FightWords words, Func<string, string, float> width)
        {
            _fight = fight;
            for (var i = 0; i < _words.Length; i++)
            {
                var helps = i >= Healing || Signs.Helps((StatKind)i);
                _words[i] = i == Healing ? words[TextIds.Heal] : i == Barrier ? words[TextIds.Barrier] : helps ? words[TextIds.StatOf + (StatKind)i] : "";
                _wide[i] = helps ? width(_words[i], "small") : 0;
            }
            var ours = new List<One>();
            foreach (var figure in fight.Figures)
                if (!figure.IsEnemy) ours.Add(new One(figure));
            _all = ours.ToArray();
        }

        /// <summary>For tests: what stands over whom now.</summary>
        internal IEnumerable<(Figure Figure, Group Group, string First, string Second)> Shown
        {
            get
            {
                foreach (var one in _all)
                    if (one.Since < Seconds) yield return (one.Figure, one.Group, Word(one.First), Word(one.Second));
            }
        }

        internal void Fit(Sheet sheet)
        {
            _rim = sheet.Look.Role("small").OutlineWidth;
            foreach (var one in _all)
            {
                one.Group = sheet.Add("Gift " + (one.Figure.Unit.Index + 1), new Box(0, 0, 10, Row * Lines));
                for (var i = 0; i < Lines; i++)
                {
                    one.Rows[i] = one.Group.Word("/" + (i + 1), new Box(0, i * Row, 10, Row), "small");
                    one.Rows[i].WordColor = "gain";
                }
                one.Group.On = false;
                one.Berth.Leave();
            }
        }

        /// <summary>After each tick of the sim.</summary>
        internal void Read()
        {
            if (_fight.State.Tick <= 1) return; // what each one brings along stands in his book
            var events = _fight.Events;
            for (var i = 0; i < events.Count; i++)
            {
                var e = events[i];
                if (e.Target < 0 || e.Amount <= 0) continue;
                if (e.Type == BattleEventType.BarrierStarted) Say(e.Target, Barrier);
                else if (e.Type == BattleEventType.BuffStarted && Signs.Helps((StatKind)e.Kind)) Say(e.Target, e.Kind);
                else if (e.Type == BattleEventType.Healed && e.Amount * Numbers.Least >= _fight.State.Units[e.Target].MaxHealth) Say(e.Target, Healing);
            }
        }

        /// <summary>For Read, and for tests.</summary>
        /// <param name="what">A StatKind, or one of the two behind them.</param>
        internal void Say(int unit, int what)
        {
            foreach (var one in _all)
            {
                if (one.Figure.Unit.Index != unit) continue;
                if (one.Since >= Seconds)
                {
                    (one.First, one.Second, one.Since) = (what, Nothing, 0);
                    one.Berth.Leave();
                }
                else if (one.First == what || one.Second == what) one.Since = Math.Min(one.Since, Comes); // the same again: it stays longer
                else (one.First, one.Second, one.Since) = one.Second == Nothing ? (one.First, what, Math.Min(one.Since, Comes)) : (one.Second, what, Math.Min(one.Since, Comes));
                one.IsNew = true;
                return;
            }
        }

        /// <param name="isDark">The way to the next battle, or the large word over the field: they wait until it is gone.</param>
        internal void Draw(float seconds, FieldLayout layout, double now, Board board, bool isDark)
        {
            foreach (var one in _all)
            {
                if (one.Since >= Seconds || isDark || !one.Figure.Unit.Present || !one.Figure.Unit.Alive)
                {
                    one.Group.On = false;
                    one.Berth.Leave();
                    if (one.Since < Seconds && !isDark) one.Since += seconds;
                    continue;
                }
                var rows = one.Second == Nothing ? 1 : 2;
                var wide = Math.Max(_wide[one.First], rows > 1 ? _wide[one.Second] : 0) + 2 * _rim;
                if (one.IsNew)
                {
                    one.IsNew = false;
                    one.Rows[0].Say(Word(one.First));
                    one.Rows[1].On = rows > 1;
                    if (rows > 1) one.Rows[1].Say(Word(one.Second));
                    for (var i = 0; i < Lines; i++) one.Rows[i].Box = new Box(5 - wide / 2, i * Row, wide, Row);
                }
                var place = _fight.PlaceOnGlass(layout, one.Figure);
                float high = rows * Row, up = Rises * Math.Min(1, one.Since / Seconds);
                var wants = new Box(place.X - wide / 2, place.HeadY - high - Over - up, wide, high);
                if (one.Berth.Put(board, wants, now) is { } box && !board.IsSpared(box)) // rather no word than one over a face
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
        }

        private string Word(int what) => what == Nothing ? "" : _words[what];

        private sealed class One
        {
            public One(Figure figure) => Figure = figure;

            public Figure Figure { get; }
            public Group Group = null!;
            public readonly Mark[] Rows = new Mark[Lines];
            public readonly Berth Berth = new Berth(230, 300, 230, false);
            public int First = Nothing, Second = Nothing;
            public float Since = float.PositiveInfinity;
            public bool IsNew;
        }
    }
}
