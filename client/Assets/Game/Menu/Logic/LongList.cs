using System;
using System.Collections.Generic;
using System.Linq;
using Game.UiKit;

namespace Game.Menu
{
    /// <summary>
    /// A list of any length with only a few rows: the one that left the window at one end becomes the next one at the other end.
    /// While a finger moves it no screen is built, and as long as no row changes nothing is asked for.
    /// <code>
    /// private readonly LongList _list = new LongList("Unit", 5, new Box(36, 552, 168, 168), 204, 184);
    /// Parts(): foreach (var e in _list.Parts(_units.Count, Card, Pushed)) yield return e;     // Card(3): the fourth, its part and what it says
    /// Tick(): foreach (var e in _list.Walked(Pushed)) Change(e);
    /// Tapped(id): if (_list.IndexOf(id) is { } i) Open(_units[i]);
    /// </code>
    /// </summary>
    public sealed class LongList
    {
        /// <summary>The longest window of a list, on the tallest glass.</summary>
        private const float Tallest = 1700;

        private readonly string _name;
        private readonly int _across, _rows;
        private readonly Box _first;
        private readonly float _right, _down;
        private int _count, _top;
        private Func<int, Element>? _card;

        /// <summary>first: where the first card lies. right and down: from one card to the next. Every card is as large as the first one.</summary>
        public LongList(string name, int across, Box first, float right, float down)
        {
            (_name, _across, _first, _right, _down) = (name, across, first, right, down);
            _rows = (int)Math.Ceiling(Tallest / down) + 2;
        }

        /// <summary>Where the last card ends: what comes below it begins here.</summary>
        public float Bottom(int count) => _first.Y + _down * RowsOf(count);

        /// <summary>For Parts of the page. card brings part, form and words of one card, its id and place come from here.</summary>
        public IReadOnlyList<Element> Parts(int count, Func<int, Element> card, float pushed)
        {
            (_count, _card, _top) = (count, card, TopFor(count, pushed));
            var parts = new List<Element>();
            for (var row = _top; row < Math.Min(_top + _rows, RowsOf(count)); row++) Row(row, parts);
            // Its end stands from the beginning: the way of a finger does not change while rows walk.
            if (count == 0) return parts;
            var end = Make.Room(_name + "/End", Placing.List, Bottom(count) - 10, 10);
            // Where its rows lie, also those that are not drawn: the window ends with a whole one, and is the same one when the page is drawn anew at the end of the list.
            end.Rows = new[] { _first.Y, _first.Height, _down, RowsOf(count) };
            parts.Add(end);
            return parts;
        }

        /// <summary>For Tick of the page: the cards that became others since the last time.</summary>
        public IReadOnlyList<Element> Walked(float pushed)
        {
            var top = _card == null ? _top : TopFor(_count, pushed);
            if (top == _top) return Array.Empty<Element>();
            var before = _top;
            _top = top;
            var parts = new List<Element>();
            for (var row = top; row < top + _rows; row++)
                if (row < before || row >= before + _rows) Row(row, parts);
            return parts;
        }

        /// <summary>Which one a card is now. Null: this is none of its cards.</summary>
        public int? IndexOf(string id)
        {
            if (!id.StartsWith(_name + "/", StringComparison.Ordinal) || !int.TryParse(id.Substring(_name.Length + 1), out var place)) return null;
            var row = place / _across;
            while (row < _top) row += _rows;
            var index = row * _across + place % _across;
            return index < _count ? index : (int?)null;
        }

        /// <summary>The card that shows this one now, or null: it is out of sight.</summary>
        public string? IdOf(int index)
        {
            var row = index / _across;
            return index < 0 || index >= _count || row < _top || row >= _top + _rows ? null : Id(row, index % _across);
        }

        private int RowsOf(int count) => (count + _across - 1) / _across;
        private int TopFor(int count, float pushed) => Math.Max(0, Math.Min((int)(pushed / _down) - 1, RowsOf(count) - _rows));
        private string Id(int row, int column) => _name + "/" + (row % _rows * _across + column);

        private void Row(int row, List<Element> to)
        {
            for (var column = 0; column < _across; column++)
            {
                var (at, index) = (row, row * _across + column);
                if (index >= _count)
                {
                    if (RowsOf(_count) <= _rows) return;
                    // The last row is not full, and this card was in use. It waits above the window, behind the one that lies there.
                    (at, index) = (_top, _top * _across + column);
                }
                var card = _card!(index);
                card.Id = Id(row, column);
                card.At = Placing.List;
                card.Numbers = new[] { _first.X + _right * column, _first.Y + _down * at, _first.Width, _first.Height };
                to.Add(card);
            }
        }
    }
}
