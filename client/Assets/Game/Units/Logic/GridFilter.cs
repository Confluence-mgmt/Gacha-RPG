using System;

namespace Game.Units
{
    /// <summary>What a list of units or items shows. It works at once, and stays while the page is there.</summary>
    public sealed class GridFilter
    {
        /// <summary>The panel is open.</summary>
        public bool Open { get; set; }

        /// <summary>From the left, 0 is all. What they mean says the list.</summary>
        public int First { get; set; }
        public int Second { get; set; }
        public bool Favourites { get; set; }
        public string Search { get; set; } = "";
        public int Order { get; set; }

        public bool Any => First > 0 || Second > 0 || Favourites || Search != "";

        /// <summary>Every word that was typed is somewhere in the name.</summary>
        public bool Fits(string name)
        {
            foreach (var word in Search.Split(' '))
                if (name.IndexOf(word, StringComparison.OrdinalIgnoreCase) < 0) return false;
            return true;
        }
    }
}
