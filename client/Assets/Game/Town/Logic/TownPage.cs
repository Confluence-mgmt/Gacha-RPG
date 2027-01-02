using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Menu;
using Game.ShopScreens;
using Game.UiKit;

namespace Game.Town
{
    /// <summary>
    /// The town in parts beside each other: the painted town over the clouds, and before it a house on an island of its own for each place that somebody
    /// brings. A finger that moves it, or an arrow, leads to the next part. A place that nobody brings has no house. Measures: README.md of ShopScreens.
    /// </summary>
    public sealed class TownPage : MenuPage
    {
        private const string Before = "Before", After = "After", Side = "Side";

        /// <summary>Unity says it: this player wants less movement, so the islands stand still.</summary>
        public static Func<bool>? Still { get; set; }

        private readonly struct House
        {
            public House(string place, string words, string art, int part, float x, float y, float width, float height, float nameX, float nameY) =>
                (Place, Words, Art, Part, X, Y, Width, Height, NameX, NameY) = (place, words, art, part, x, y, width, height, nameX, nameY);

            public readonly string Place, Words, Art;
            public readonly int Part;
            public readonly float X, Y, Width, Height, NameX, NameY;
        }

        /// <summary>
        /// The middle of the house, its size, and the middle of its name, drawn on a glass of 1080 x 2340. Sides and order are those of the reference; the houses are
        /// larger than there, because they are what one can tap (T-249), and stand further apart for it.
        /// </summary>
        private static readonly House[] Houses =
        {
            new House(TownPlaces.Forge, TextIds.Forge, "town_forge", 0, 390, 670, 620, 530, 390, 978),
            new House(TownPlaces.Alchemist, TextIds.Alchemist, "town_alchemist", 0, 290, 1268, 590, 467, 290, 1545),
            new House("Arena", TextIds.Arena, "town_arena", 0, 866, 800, 430, 290, 866, 988),
            new House("Guild", TextIds.GuildHouse, "town_guild", 0, 745, 1618, 620, 522, 745, 1922),
            new House(TownPlaces.Shrine, TextIds.Shrine, "town_shrine", 1, 552, 1140, 900, 689, 552, 1550),
        };

        private const float NameWide = 320, NameHigh = 70;

        /// <summary>So much more of the picture, the tip of its rock, hangs out below, behind the name. As a share of the height of a house.</summary>
        private const float Hangs = .28f;

        /// <summary>How long an island takes up and down, in milliseconds, and how far.</summary>
        private const float Swing = 5200, Far = 4;
        private float _time;

        /// <summary>Where the picture of the town begins and where the tabs do, as drawn.</summary>
        private const float Top = Placing.DrawnAbove, End = 2044, ArrowY = 1180;

        private readonly TownWaits _waits;
        private readonly SideWay _side = new SideWay();
        private int _part, _gone;

        public TownPage(TownWaits waits) => _waits = waits;

        public override bool HasTopBar => false;
        public override bool HasBack => false;
        public override string? Ground => null;

        /// <summary>So far above the glass the painted town begins that only its roofs stand over our houses.</summary>
        private const float GroundAt = -515;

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
            if (_part > open[0]) yield return Arrow(Before, 72, "icon_before");
            if (_part < open[open.Length - 1]) yield return Arrow(After, 1008, "icon_next");
        }

        private static Element Arrow(string id, float x, string art) =>
            Make.Part(id, "art", "field", x - 45, ArrowY - 50, 90, 100, e => (e.Art, e.Tint, e.HitNumbers) = (art, "ready", new[] { x - 70, ArrowY - 70, 140, 140 }));

        /// <summary>How much of its drawn height the picture has on this glass: the islands get smaller with it, or they would touch their names.</summary>
        private float Share => Desk.GlassHigh > 0 ? Math.Min(1, (Desk.GlassHigh - 196) / (End - Top)) : 1;

        /// <summary>The same without an end: on a taller phone the islands stay as large as drawn, and the names move further from them.</summary>
        private float Spread => Desk.GlassHigh > 0 ? (Desk.GlassHigh - 196) / (End - Top) : 1;

        private static bool IsCalm => Still?.Invoke() == true;

        private IEnumerable<Element> Part(int part, float aside, bool walks)
        {
            // Scenery: high up and less bright, so that the houses before it are what one sees first.
            // Wider than the glass, so that a tablet sees more of it and no edge shows while the parts slide.
            yield return Make.Part("Ground/" + part, "art", "tall", -270 + aside, GroundAt, 1620, 2140 - GroundAt, e => (e.Art, e.Form, e.Tint, e.Held) = (part == 0 ? "town_ground1" : "town_ground2", "cover", "faded", true));
            // The roofs of the painted town lie in the dark, the clouds below it do not.
            if (part == 0) yield return Make.Part("Dark/" + part, "art", "tall", -270 + aside, -140, 1620, 1000, e => (e.Art, e.Turn, e.Held) = ("ground_fade", 180, true));
            foreach (var house in Houses.Where(h => h.Part == part))
            {
                if (!(MenuPlaces.Find(house.Place) is { } place)) continue;
                yield return Island(house, place, aside, walks);
            }
            foreach (var house in Houses.Where(h => h.Part == part && MenuPlaces.Find(h.Place) != null))
                yield return Name(house, aside, walks);
        }

        private Element Name(House house, float aside, bool walks) =>
            Make.Part("Name/" + house.Place, "name-plate", "field", house.NameX - NameWide / 2 + aside, house.NameY - NameHigh / 2, NameWide, NameHigh, e =>
            {
                (e.Text, e.Role, e.Still) = (Desk.Words.Text(house.Words), "button", walks);
                // The red sign stands on the plate: the corner of the picture itself is bare air.
                if (!Desk.Player.Loaded || !(MenuPlaces.Find(house.Place) is { } place) || Desk.WhyNot(place) != null) return;
                e.Mark = place.Mark?.Invoke(Desk.Player) ?? (_waits.In(Desk.Server.Player, house.Place) ? "!" : null);
            });

        private Element Island(House house, MenuPlace place, float aside, bool walks)
        {
            var (wide, high) = (house.Width * Share, house.Height * Share);
            var swing = IsCalm ? 0 : Far * (float)Math.Sin((_time / Swing + house.X / 700) * 2 * Math.PI);
            return Make.Part("House/" + house.Place, "icon-button", "field", house.X - wide / 2 + aside, house.Y - high / 2 + swing, wide, high, e =>
            {
                (e.Form, e.Art, e.Value, e.Swipe, e.Still) = ("picture", house.Art, Hangs, Side, walks);
                // The air round it takes no tap, and its name does.
                var (left, right) = (Math.Min(-wide * .34f, house.NameX - house.X - NameWide / 2), Math.Max(wide * .34f, house.NameX - house.X + NameWide / 2));
                var foot = (house.NameY - house.Y) * Spread + NameHigh / 2 + 3 * Far;
                e.HitNumbers = new[] { house.X + aside + left, e.Numbers[1] + high * .2f, right - left, foot + high * .3f };
                Desk.Sign(e, place);
                e.Mark = null; // it stands on the name
            });
        }

        public override async Task LoadAsync()
        {
            await _waits.LoadAsync(Desk);
            if (!_side.Walks) Show();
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
            _time += milliseconds;
            if (!_side.Walks)
            {
                if (IsCalm) return;
                foreach (var e in Part(_part, 0, false))
                    if (e.Id.StartsWith("House/", StringComparison.Ordinal)) Change(e);
                return;
            }
            if (_side.Tick(milliseconds, Desk.Look))
            {
                Show();
                return;
            }
            foreach (var e in Part(_gone, _side.Goes, true).Concat(Part(_part, _side.Comes, true))) Change(e);
        }
    }
}
