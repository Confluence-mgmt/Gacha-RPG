using System;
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

        /// <summary>What shines in the bar at the foot: the nearest place of the bar that lies behind the page in front, or it itself. "": none, as on a page that Home leads to.</summary>
        public string Tab
        {
            get
            {
                if (_pages.Count < 2) return MenuFrame.Home;
                // A page that a page opens over Home belongs to the place of Home, and is not Home (T-281).
                for (var i = _pages.Count - 1; i > 0; i--)
                    if (_pages[i].Place != MenuFrame.Home && (Array.IndexOf(MenuFrame.Tabs, _pages[i].Place) >= 0 || Array.IndexOf(MenuFrame.QuestPlaces, _pages[i].Place) >= 0)) return _pages[i].Place;
                return "";
            }
        }

        public int Depth => _pages.Count;

        /// <summary>One step on.</summary>
        public void Push(string place, MenuPage page) => _pages.Add((place, page));

        /// <summary>A tab is a new beginning: only Home lies behind it, and Back leads there.</summary>
        public void Start(string tab, MenuPage page)
        {
            Forget(tab == MenuFrame.Home ? 0 : 1);
            Push(tab, page);
        }

        /// <summary>False: this is Home, there is nothing behind it.</summary>
        public bool Pop()
        {
            if (_pages.Count < 2) return false;
            Forget(_pages.Count - 1);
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
