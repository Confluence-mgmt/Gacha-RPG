using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;
using Game.UiKit;

namespace Game.ShopScreens
{
    /// <summary>
    /// The pictures of the shop, all of them ours already: one place behind each group, one thing for each offer. What a thing looks like says
    /// Menu/Things, for all screens.
    /// </summary>
    public static class ShopArt
    {
        /// <summary>The counters that never close. Those of an event have the picture of their event.</summary>
        private static readonly Dictionary<string, string> Counters = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["sh_tokens"] = "banner_shrine_light",
            ["sh_arena"] = BannerArt.Arena,
            ["sh_guild"] = BannerArt.Join,
            ["sh_supplies"] = "banner_tools",
            ["sh_smith"] = "banner_gold",
        };

        /// <summary>For groups that this app does not know yet, in turn, so that neighbors differ.</summary>
        private static readonly string[] Others = { BannerArt.Event, "banner_shrine_dark", BannerArt.Town, "banner_shrine_water", "banner_gold", "banner_shrine_earth", BannerArt.Sky, "banner_shrine_fire" };

        /// <summary>One picture for each group, in their order: no two alike as long as there are enough.</summary>
        public static string[] Of(IReadOnlyList<string> shops)
        {
            var used = new HashSet<string>(StringComparer.Ordinal);
            var all = new string[shops.Count];
            for (var i = 0; i < all.Length; i++)
            {
                var own = Counters.TryGetValue(shops[i], out var counter) ? counter : BannerArt.OfEvent(shops[i]);
                if (own != BannerArt.Event && used.Add(own)) all[i] = own;
            }
            for (var (i, next) = (0, 0); i < all.Length; i++)
            {
                if (all[i] != null) continue;
                all[i] = Others.FirstOrDefault(o => !used.Contains(o)) ?? Others[next++ % Others.Length];
                used.Add(all[i]);
            }
            return all;
        }

        /// <summary>Places in the box are no things of the config. All others look as on every other page.</summary>
        public static string Icon(string id) => id == ShopsItems.UnitPlaces ? "units" : id == ShopsItems.ItemPlaces ? "equip" : Things.Icon(id);

        public static string Tint(string id) => Things.Tint(id);

        /// <summary>Itself, or its sign. A hero that is not painted yet is a shadow here, as on his card.</summary>
        public static (string Art, string? Tint) Picture(string id) => Things.IsUnit(id) ? (Things.Face(id), (string?)null) : id == ShopsItems.UnitPlaces || id == ShopsItems.ItemPlaces ? ("icon_" + Icon(id), Tint(id)) : Things.Picture(id);

        /// <summary>The role of a number of which there is too little: in the color of what goes wrong.</summary>
        public const string TooLittle = "low";

        /// <summary>
        /// What one has, or what it costs: the word for it at the left, and each thing with its picture and how many. Both lines have the same places, so each price stands right over what one has of it (T-281: the
        /// two looked alike). One thing alone has room for its name too.
        /// </summary>
        /// <param name="isShort">Of this one there is too little: its number is red.</param>
        /// <param name="first">How wide the word is.</param>
        /// <param name="from">So many things of the same list stand in the rows above: the numbers in the names go on, so nobody who reads the list misses these (T-145).</param>
        public static IEnumerable<Element> Line(MenuDesk desk, string id, string at, Box box, string word, string role, IReadOnlyList<ItemCount> things, Func<ItemCount, bool> isShort, float first = 190, bool isNamed = true, int from = 0)
        {
            yield return Make.Text(from == 0 ? id : id + "/Word/" + from, at, box.X, box.Y, first, box.Height, desk.Words.Text(word), "label");
            var each = (box.Width - first) / Math.Max(1, things.Count);
            var size = Math.Min(56, box.Height - 4);
            for (var i = 0; i < things.Count; i++)
            {
                var (n, thing, x) = (from + i, things[i], box.X + first + each * i);
                foreach (var e in Parts(id + "/" + n + "/Sign", at, x, box.Y + (box.Height - size) / 2, size, thing.Item)) yield return e;
                var number = Written.Number(thing.Count, things.Count > 2 ? 100_000 : 10_000_000);
                var text = Make.Text(id + "/" + n, at, x + size + 10, box.Y, each - size - 22, box.Height, isNamed && things.Count == 1 ? number + " " + ShopWords.Name(desk.Words, thing.Item) : number, isShort(thing) ? TooLittle : role);
                text.Means = thing.Item; // of several only the picture says which it is
                yield return text;
            }
        }

        /// <summary>The thing in a square.</summary>
        public static IEnumerable<Element> Parts(string name, string at, float x, float y, float size, string id, bool dull = false)
        {
            // A portrait fills its square to the edge, so it gets the frame of a card.
            if (size > 100 && Things.IsUnit(id)) yield return Make.Part(name + "/Frame", "art", at, x - 8, y - 8, size + 16, size + 16, e => (e.Art, e.Tint) = ("card", "edge"));
            yield return Make.Part(name, "art", at, x, y, size, size, e =>
            {
                (e.Art, e.Tint) = Picture(id);
                if (dull) e.Tint = "off";
            });
        }
    }
}
