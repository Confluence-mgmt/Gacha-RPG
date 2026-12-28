using System;
using System.Collections.Generic;
using System.Linq;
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
        private const string Before = "Before", After = "After", Side = "Side", Smoke = "Smoke/";

        /// <summary>Unity says it: this player wants less movement, so the islands and the smoke stand still.</summary>
        public static Func<bool>? Still { get; set; }

        private readonly struct House
        {
            public House(string place, string words, string art, int part, float x, float y, float width, float height, float nameX, float nameY) =>
                (Place, Words, Art, Part, X, Y, Width, Height, NameX, NameY) = (place, words, art, part, x, y, width, height, nameX, nameY);

            public readonly string Place, Words, Art;
            public readonly int Part;
            public readonly float X, Y, Width, Height, NameX, NameY;
        }

        /// <summary>The middles of the house and of its name as in the reference, measured from the top of its picture. The sizes are those of our pictures.</summary>
        private static readonly House[] Houses =
        {
            new House(TownPlaces.Forge, TextIds.Forge, "town_forge", 0, 491, 755, 442, 378, 491, 928),
            new House(TownPlaces.Alchemist, TextIds.Alchemist, "town_alchemist", 0, 174, 1020, 448, 355, 174, 1236),
            new House("Arena", TextIds.Arena, "town_arena", 0, 900, 715, 317, 214, 897, 817),
            new House("Guild", TextIds.GuildHouse, "town_guild", 0, 661, 1233, 475, 400, 674, 1417),
            new House(TownPlaces.Shrine, TextIds.Shrine, "town_shrine", 1, 903, 477, 392, 300, 915, 684),
        };

        /// <summary>The islands hang a little higher than the middle of a house of the reference, so that the name stands clear of the house itself.</summary>
        private const float Lifted = 26;

        /// <summary>So much more of the picture, the tip of its rock, hangs out below, behind the name. As a share of the height of a house.</summary>
        private const float Hangs = .28f;

        /// <summary>How long an island takes up and down, how far, and how long a puff of smoke rises. Milliseconds and units.</summary>
        private const float Swing = 5200, Far = 4, Rises = 4200;
        private const int Puffs = 5;
        private float _time;

        /// <summary>The picture of the reference ends where its tabs begin. Ours is higher, and the houses keep their share of it.</summary>
        private const float Top = Placing.DrawnAbove, Stretch = (2044 - Top) / 1668f;

        private readonly SideWay _side = new SideWay();
        private int _part, _gone;

        public override bool HasTopBar => false;
        public override bool HasBack => false;
        public override string? Ground => null;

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

        /// <summary>How much of its drawn height the picture has on this glass: the islands get smaller with it, or they would touch their names.</summary>
        private float Share => Desk.GlassHigh > 0 ? Math.Min(1, (Desk.GlassHigh - 196) / (2044 - Top)) : 1;

        private static bool IsCalm => Still?.Invoke() == true;

        private IEnumerable<Element> Part(int part, float aside, bool walks)
        {
            // Wider than the glass, so that a tablet sees more of it and no edge shows while the parts slide.
            yield return Make.Part("Ground/" + part, "art", "tall", -270 + aside, -200, 1620, 2340, e => (e.Art, e.Form, e.Held) = (part == 0 ? "town_ground1" : "town_ground2", "cover", true));
            foreach (var house in Houses.Where(h => h.Part == part))
            {
                if (!(MenuPlaces.Find(house.Place) is { } place)) continue;
                yield return Island(house, place, aside, walks);
                if (house.Place == TownPlaces.Forge)
                    for (var i = 0; i < Puffs; i++) yield return Puff(i, house, aside, walks);
            }
            foreach (var house in Houses.Where(h => h.Part == part && MenuPlaces.Find(h.Place) != null))
                yield return Make.Part("Name/" + house.Place, "name-plate", "field", house.NameX - 130 + aside, At(house.NameY) - 28, 260, 56, e => (e.Text, e.Role, e.Still) = (Desk.Words.Text(house.Words), "label", walks));
        }

        private Element Island(House house, MenuPlace place, float aside, bool walks)
        {
            var (wide, high) = (house.Width * Share, house.Height * Share);
            var swing = IsCalm ? 0 : Far * (float)Math.Sin((_time / Swing + house.X / 700) * 2 * Math.PI);
            return Make.Part("House/" + house.Place, "icon-button", "field", house.X - wide / 2 + aside, At(house.Y) - Lifted * Share - high / 2 + swing, wide, high, e =>
            {
                (e.Form, e.Art, e.Value, e.Swipe, e.Still) = ("picture", house.Art, Hangs, Side, walks);
                // The light round it takes no tap.
                e.HitNumbers = new[] { e.Numbers[0] + wide * .16f, e.Numbers[1] + high * .2f, wide * .68f, high * .8f };
                Desk.Sign(e, place);
            });
        }

        /// <summary>Smoke over the forge: a puff grows as it rises, and is gone when it is thin.</summary>
        private Element Puff(int i, House house, float aside, bool walks)
        {
            var way = IsCalm ? .25f * (i + 1) : (_time / Rises + (float)i / Puffs) % 1;
            var size = 190 * (float)Math.Sin(Math.PI * Math.Min(1, way * .84f + .16f)) + 1;
            // A picture alone gets smaller and moves towards the middle on a low glass (Placing, "field"). The houses do not move, so this goes against it.
            var middle = 540 + (house.X + Share * (76 + 50 * way) + aside - 540) / Share;
            return Make.Part(Smoke + i, "art", "field", middle - size / 2, At(house.Y) - Lifted - 140 - 200 * way - size / 2, size, size, e => (e.Art, e.Still) = ("town_smoke", walks));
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
                    if (e.Id.StartsWith("House/", StringComparison.Ordinal) || e.Id.StartsWith(Smoke, StringComparison.Ordinal)) Change(e);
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
