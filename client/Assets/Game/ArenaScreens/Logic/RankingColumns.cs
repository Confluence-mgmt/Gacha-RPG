using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ArenaScreens
{
    /// <summary>A thousand rows of many pieces out of a few: for each kind of piece one LongList, and all of them walk together.</summary>
    internal sealed class RankingColumns
    {
        private readonly (string Name, LongList List, System.Func<MenuDesk, ArenaRankingPlace, bool, Element> Fill)[] _columns;
        private readonly List<(Element Part, float[] Own)> _own = new List<(Element, float[])>();
        private int _count;

        public RankingColumns(float top, float down, float high) =>
            _columns = RankingRow.Columns(high, "1,000".Length).Select(c => (c.Name, new LongList(c.Name, 1, new Box(ArenaRankingPage.Side + c.Box.X, top + c.Box.Y, c.Box.Width, c.Box.Height), 0, down), c.Fill)).ToArray();

        /// <summary>Where the last row ends.</summary>
        public float Bottom => _columns[0].List.Bottom(_count);

        public IEnumerable<Element> Parts(MenuDesk desk, IReadOnlyList<ArenaRankingPlace> places, bool moves, float pushed)
        {
            _count = places.Count;
            return _columns.SelectMany(c => Own(() => c.List.Parts(places.Count, i => Known(c.Fill(desk, places[i], moves)), System.Math.Max(0, pushed))));
        }

        public IEnumerable<Element> Walked(float pushed) => _columns.SelectMany(c => Own(() => c.List.Walked(System.Math.Max(0, pushed))));

        /// <summary>LongList gives every card of a column the same box. A digit has a place of its own in there.</summary>
        private IReadOnlyList<Element> Own(System.Func<IReadOnlyList<Element>> list)
        {
            _own.Clear();
            var parts = list();
            foreach (var (part, own) in _own)
            {
                var box = part.Rect;
                part.Numbers = own;
                part.Numbers = RankingRow.Lay(part, box);
            }
            return parts;
        }

        private Element Known(Element part)
        {
            if (part.Numbers.Length == 4) _own.Add((part, part.Numbers));
            return part;
        }

        /// <summary>Which one of the places a part belongs to, or null.</summary>
        public int? IndexOf(string id) => _columns[0].List.IndexOf(id);
    }
}
