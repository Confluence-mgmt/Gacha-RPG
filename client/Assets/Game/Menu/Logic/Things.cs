using System;
using Game.Config;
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

        /// <summary>
        /// The words for an id out of the config, or for the kind it is of: "about.xp_fire", else "about.xp". So new things need no new
        /// words, and may have some. Null: neither.
        /// </summary>
        public static string? Words(StringTable words, string prefix, string id, params (string Key, object? Value)[] values)
        {
            for (var at = id; at.Length > 0; at = at.Substring(0, Math.Max(0, at.LastIndexOf('_'))))
                if (words.HasText(prefix + at)) return words.Text(prefix + at, values);
            return null;
        }

        /// <summary>fire, water, earth, light or dark, as the look calls them. A unit that this app does not know yet: neutral.</summary>
        public static string ElementOf(GameConfig config, string unit) =>
            (config.Tables.UnitTable.TryFindById(unit, out var row) ? row.Element : Element.Neutral).ToString().ToLowerInvariant();

        /// <summary>
        /// The standing picture of a unit. Kaeda has a painted one. Three others stand there as they do in a fight, and for Tamsin, who has none yet,
        /// her shadow (FirstSession/Preview~/figures.py). Anybody else borrows one of the plain look, always the same for one unit.
        /// </summary>
        public static string Figure(string unit) => unit == "u01" ? "figure" : HasFighter(unit) ? "hero_" + unit : Pick(unit, "figure", "fighter", "fighter2", "fighter3", "fighter4");

        /// <summary>As he stands in a fight, for pages on which several stand side by side.</summary>
        public static string Fighter(string unit) => HasFighter(unit) ? "hero_" + unit : Figure(unit);

        private static bool HasFighter(string unit) => unit == "u01" || unit == "u02" || unit == "u04" || unit == "u05" || unit == "u06";

        /// <summary>The same for its face.</summary>
        public static string Face(string unit) => unit == "u04" || unit == "u06" ? "face_" + unit : unit == "u05" ? "face4" : Pick(unit, "face", "face2", "face3", "face4");

        /// <summary>Its head alone, close up and with cut corners: for a small place (ruling R77).</summary>
        public static string Head(string unit) => Pick(unit, "head", "head2", "head3", "head4");

        /// <summary>Real units are u01, or e01 for one of an event (docs/GACHA_RPG_SPEC.md, 21).</summary>
        public static bool IsUnit(string id) => id.Length > 1 && (id[0] == 'u' || id[0] == 'e') && char.IsDigit(id[1]);

        /// <summary>Head and shoulders, for a card that is higher than wide. The same one as its head.</summary>
        public static string Bust(string unit) => Pick(unit, "bust", "bust2", "bust3", "bust4");

        private static string Pick(string unit, params string[] from)
        {
            var number = 0;
            foreach (var c in unit)
                if (char.IsDigit(c)) number = number * 10 + c - '0';
            return from[(number + from.Length - 1) % from.Length];
        }

        private static bool Begins(string id, string with) => id.StartsWith(with, StringComparison.Ordinal);
    }
}
