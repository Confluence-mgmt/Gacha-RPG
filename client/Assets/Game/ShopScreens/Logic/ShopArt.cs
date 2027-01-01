using System;
using System.Collections.Generic;
using System.Linq;
using Game.Menu;
using Game.UiKit;

namespace Game.ShopScreens
{
    /// <summary>
    /// The pictures of the shop, all of them ours already: one place behind each group, one thing for each offer. What a thing looks like is said here and nowhere else in
    /// this folder, so that the one function for all screens (T-244) has one place to go in.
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

        /// <summary>Icon, tint, and a small sign in the corner that says what it is for.</summary>
        private static readonly (string Begins, string Icon, string? Tint, string? Sign)[] Known =
        {
            ("unit_places", "units", null, null),
            ("item_places", "equip", null, null),
            ("break_stone", "heart", null, null),
            ("soul", "lantern", null, null),
            ("stone_physical", "blade", null, "up"),
            ("stone_magic", "staff", null, "up"),
            ("stone_defense", "shield", null, "up"),
            ("stone_heal", "potion", "gain", "up"),
            ("stone_support", "guild", null, "up"),
            ("enhance_large", "equip", null, "star"),
            ("enhance_", "equip", null, "up"),
            ("boost_hp", "potion", null, "heal"),
            ("boost_atk", "potion", null, "state"),
            ("boost_def", "potion", null, "guard"),
            // What the events are paid with: none of them looks like gold, like an ember or like another one.
            ("market_bell", "masters", null, null),
            ("reed_lantern", "hooded", null, null),
            ("choir_sheet", "news", null, null),
            ("tinker_button", "settings", "support", null),
            ("kite_ribbon", "horn", null, null),
            ("rope_strand", "ring_item", null, null),
            ("forge_nail", "boots", null, null),
            ("root_acorn", "gift", null, null),
        };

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

        public static string Icon(string id) => Look(id)?.Icon ?? Things.Icon(id);

        public static string Tint(string id) => Look(id) is { } it ? it.Tint ?? "sign" : Things.Tint(id);

        /// <summary>The thing in a square, and its sign over the lower right corner, where it has one.</summary>
        public static IEnumerable<Element> Parts(string name, string at, float x, float y, float size, string id, bool dull = false)
        {
            // A portrait fills its square to the edge, so it gets the frame of a card.
            if (size > 100 && Things.IsUnit(id)) yield return Make.Part(name + "/Frame", "art", at, x - 8, y - 8, size + 16, size + 16, e => (e.Art, e.Tint) = ("card", "edge"));
            yield return Make.Part(name, "art", at, x, y, size, size, e =>
            {
                if (Things.IsUnit(id)) (e.Art, e.Tint) = (Things.Face(id), dull ? "off" : null);
                else (e.Art, e.Tint) = ("icon_" + Icon(id), dull ? "off" : Tint(id));
            });
            if (Look(id)?.Sign is { } sign) yield return Make.Part(name + "/Sign", "art", at, x + size * .6f, y + size * .6f, size * .4f, size * .4f, e => (e.Art, e.Tint) = ("icon_" + sign, dull ? "off" : "sign"));
        }

        private static (string Begins, string Icon, string? Tint, string? Sign)? Look(string id)
        {
            foreach (var known in Known)
                if (id.StartsWith(known.Begins, StringComparison.Ordinal)) return known;
            return null;
        }
    }
}
