using System.Collections.Generic;

namespace Game.Menu
{
    /// <summary>
    /// The pages that lie behind each other. Home is always the first. It lives as long as the app: who comes back from a fight
    /// stands where he left. A page keeps what was on it, so that Back shows it as it was.
    /// </summary>
    public sealed class MenuWay
    {
        private readonly List<(string Place, MenuPage Page)> _pages = new List<(string, MenuPage)>();

        public MenuPage? Now => _pages.Count == 0 ? null : _pages[_pages.Count - 1].Page;

        /// <summary>The place that the page in front belongs to. A page that a page opened belongs to the place of that one.</summary>
        public string Place => _pages.Count == 0 ? "" : _pages[_pages.Count - 1].Place;

        /// <summary>What shines in the bar at the foot: the last one that was tapped there, or Home.</summary>
        public string Tab { get; private set; } = MenuFrame.Home;

        public int Depth => _pages.Count;

        /// <summary>One step on.</summary>
        public void Push(string place, MenuPage page) => _pages.Add((place, page));

        /// <summary>A tab is a new beginning: only Home lies behind it, and Back leads there.</summary>
        public void Start(string tab, MenuPage page)
        {
            Forget(tab == MenuFrame.Home ? 0 : 1);
            Tab = tab;
            Push(tab, page);
        }

        /// <summary>False: this is Home, there is nothing behind it.</summary>
        public bool Pop()
        {
            if (_pages.Count < 2) return false;
            Forget(_pages.Count - 1);
            if (_pages.Count == 1) Tab = MenuFrame.Home;
            return true;
        }

        public void Forget(int keep = 0)
        {
            while (_pages.Count > keep)
            {
                _pages[_pages.Count - 1].Page.Left();
                _pages.RemoveAt(_pages.Count - 1);
            }
        }
    }
}
