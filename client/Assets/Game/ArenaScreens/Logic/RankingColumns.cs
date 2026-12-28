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
        private int _count;

        public RankingColumns(float top, float down, float high) =>
            _columns = RankingRow.Columns(high).Select(c => (c.Name, new LongList(c.Name, 1, new Box(ArenaRankingPage.Side + c.Box.X, top + c.Box.Y, c.Box.Width, c.Box.Height), 0, down), c.Fill)).ToArray();

        /// <summary>Where the last row ends.</summary>
        public float Bottom => _columns[0].List.Bottom(_count);

        public IEnumerable<Element> Parts(MenuDesk desk, IReadOnlyList<ArenaRankingPlace> places, bool moves, float pushed)
        {
            _count = places.Count;
            return _columns.SelectMany(c => c.List.Parts(places.Count, i => c.Fill(desk, places[i], moves), System.Math.Max(0, pushed)));
        }

        public IEnumerable<Element> Walked(float pushed) => _columns.SelectMany(c => c.List.Walked(System.Math.Max(0, pushed)));

        /// <summary>Which one of the places a part belongs to, or null.</summary>
        public int? IndexOf(string id) => _columns[0].List.IndexOf(id);
    }
}
