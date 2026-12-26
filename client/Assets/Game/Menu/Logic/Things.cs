using System;
using Game.Strings;

namespace Game.Menu
{
    /// <summary>
    /// How a thing of the config is drawn and called, for every screen that lists some. The pictures are those of the plain look:
    /// a better one for a single thing comes with the look (T-076), and nothing here changes.
    /// </summary>
    public static class Things
    {
        public static string Icon(string id) => id switch
        {
            "gold" => "gold",
            "crystals" => "crystal",
            _ when Begins(id, "xp_") => "book",
            _ when Begins(id, "boost_") => "potion",
            _ when Begins(id, "eq_") => "blade",
            _ when Begins(id, "enhance_") || Begins(id, "stone_") => "settings",
            _ when Begins(id, "giant_") || id == "raid_core" => "raid",
            _ when id.EndsWith("_token", StringComparison.Ordinal) || id.EndsWith("_medal", StringComparison.Ordinal) || id.EndsWith("_mark", StringComparison.Ordinal) => "star",
            _ when IsUnit(id) => "units",
            _ when Begins(id, "small_") || Begins(id, "medium_") || Begins(id, "large_") => "ring_item",
            _ => "chest",
        };

        /// <summary>A name of the look, or "sign".</summary>
        public static string Tint(string id)
        {
            var icon = Icon(id);
            if (icon == "gold" || icon == "crystal") return icon;
            foreach (var element in new[] { "fire", "water", "earth", "light", "dark" })
                if (id.EndsWith("_" + element, StringComparison.Ordinal) || id.Contains("_" + element + "_")) return "element_" + element;
            return "sign";
        }

        /// <summary>The name of an item, a unit or a piece of equipment. One that the words do not know yet shows its id.</summary>
        public static string Name(StringTable words, string id) =>
            words.HasName("item." + id) ? words.Name("item." + id) : words.HasName("unit." + id) ? words.Name("unit." + id) : id;

        /// <summary>Real units are u01, or e01 for one of an event (docs/GACHA_RPG_SPEC.md, 21).</summary>
        public static bool IsUnit(string id) => id.Length > 1 && (id[0] == 'u' || id[0] == 'e') && char.IsDigit(id[1]);

        private static bool Begins(string id, string with) => id.StartsWith(with, StringComparison.Ordinal);
    }
}
