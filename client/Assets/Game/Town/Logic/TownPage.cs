using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.ShopScreens;
using Game.UiKit;

namespace Game.Town
{
    /// <summary>
    /// The town in parts beside each other, with a house for each place that somebody brings. A finger that moves a house, or an arrow, leads to the next
    /// part. A house without a place has nothing to tap and no name. Measures: README.md.
    /// </summary>
    public sealed class TownPage : MenuPage
    {
        private const string Before = "Before", After = "After", Side = "Side";

        private readonly struct House
        {
            public House(string place, string words, string icon, string tint, int part, float x, float y, float width, float height, float nameX, float nameY) =>
                (Place, Words, Icon, Tint, Part, X, Y, Width, Height, NameX, NameY) = (place, words, icon, tint, part, x, y, width, height, nameX, nameY);

            public readonly string Place, Words, Icon, Tint;
            public readonly int Part;
            public readonly float X, Y, Width, Height, NameX, NameY;
        }

        /// <summary>Places as in the reference, measured from the top of its picture: the house, then the middle of its name.</summary>
        private static readonly House[] Houses =
        {
            new House(TownPlaces.Forge, TextIds.Forge, "blade", "physical", 0, 353, 617, 276, 276, 491, 928),
            new House(TownPlaces.Alchemist, TextIds.Alchemist, "potion", "support", 0, 77, 840, 191, 361, 174, 1236),
            new House("Arena", TextIds.Arena, "arena", "", 0, 768, 650, 265, 130, 897, 817),
            new House("Guild", TextIds.GuildHouse, "guild", "heal", 0, 502, 1084, 319, 298, 674, 1417),
            new House(TownPlaces.Shrine, TextIds.Shrine, "lantern", "", 1, 815, 306, 200, 342, 915, 684),
        };

        /// <summary>The picture of the reference ends where its tabs begin. Ours is higher, and the houses keep their share of it.</summary>
        private const float Top = Placing.DrawnAbove, Stretch = (2044 - Top) / 1668f;

        private readonly SideWay _side = new SideWay();
        private int _part, _gone;

        public override bool HasTopBar => false;
        public override bool HasBack => false;

        /// <summary>Only parts where somebody lives.</summary>
        private static int[] Open => Houses.Where(h => MenuPlaces.Find(h.Place) != null).Select(h => h.Part).Distinct().OrderBy(p => p).ToArray();

        public override IEnumerable<Element> Parts()
        {
            if (_side.Walks)
                foreach (var e in Part(_gone, _side.Goes, true)) yield return e;
            foreach (var e in Part(_part, _side.Walks ? _side.Comes : 0, _side.Walks)) yield return e;
            var open = Open;
            if (open.Length < 2) yield break;
            // An arrow only where something is: the parts have two ends.
            if (_part > open[0]) yield return Arrow(Before, 130, "icon_before");
            if (_part < open[open.Length - 1]) yield return Arrow(After, 953, "icon_next");
        }

        private static float At(float y) => Top + y * Stretch;

        private static Element Arrow(string id, float x, string art) =>
            Make.Part(id, "art", "field", x - 45, At(928) - 50, 90, 100, e => (e.Art, e.Tint, e.HitNumbers) = (art, "ready", new[] { x - 70, At(928) - 70, 140, 140 }));

        private IEnumerable<Element> Part(int part, float aside, bool walks)
        {
            foreach (var house in Houses)
            {
                if (house.Part != part || !(MenuPlaces.Find(house.Place) is { } place)) continue;
                var middle = At(house.Y + house.Height / 2);
                yield return Make.Part("House/" + house.Place, "icon-button", "field", house.X + aside, middle - house.Height / 2, house.Width, house.Height, e =>
                {
                    (e.Icon, e.Tint, e.Swipe, e.Still) = (house.Icon, house.Tint == "" ? null : house.Tint, Side, walks);
                    Desk.Sign(e, place);
                });
                yield return Make.Part("Name/" + house.Place, "name-plate", "field", house.NameX - 130 + aside, At(house.NameY) - 28, 260, 56, e => (e.Text, e.Role, e.Still) = (Desk.Words.Text(house.Words), "label", walks));
            }
        }

        public override void Tapped(string id)
        {
            if (_side.Walks) return;
            if (id == Before) Turn(-1);
            else if (id == After) Turn(1);
            else if (id.StartsWith("House/", StringComparison.Ordinal)) Desk.Go(id.Substring("House/".Length));
        }

        public override void Swiped(string name, int way) => Turn(way);

        private void Turn(int way)
        {
            var open = Open;
            var next = Array.IndexOf(open, _part) + way;
            if (_side.Walks || next < 0 || next >= open.Length) return;
            (_gone, _part) = (_part, open[next]);
            _side.Start(way);
            Show();
        }

        public override void Tick(float milliseconds)
        {
            if (!_side.Walks) return;
            if (_side.Tick(milliseconds, Desk.Look))
            {
                Show();
                return;
            }
            foreach (var e in Part(_gone, _side.Goes, true).Concat(Part(_part, _side.Comes, true))) Change(e);
        }
    }
}
