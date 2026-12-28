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
        /// The standing picture of a unit, 5 wide and 6 high. Its own, cut out of its approved painting (art-src/units/portraits.py). Whoever this app has no picture of is a hood, so no hero ever
        /// has the face of another one.
        /// </summary>
        public static string Figure(string unit) => "hero_stand_" + Known(unit);

        /// <summary>The same for its face, on the rays of its element. In all of them the eyes lie at the same height and are equally large.</summary>
        public static string Face(string unit) => "hero_face_" + Known(unit);

        /// <summary>Its head alone, close up and with cut corners: for a small place (ruling R77).</summary>
        public static string Head(string unit) => "hero_head_" + Known(unit);

        /// <summary>Head and shoulders with room above, for a card that is higher than wide.</summary>
        public static string Bust(string unit) => "hero_bust_" + Known(unit);

        /// <summary>Whoever has pictures: UnitPicturesTests holds it against the files.</summary>
        public static readonly string[] WithPictures = { "u01", "u02", "u03", "u04", "u05", "u06", "u07", "u08", "u10", "u14", "u15" };

        private static string Known(string unit) => Array.IndexOf(WithPictures, unit) >= 0 ? unit : "none";

        /// <summary>Real units are u01, or e01 for one of an event (docs/GACHA_RPG_SPEC.md, 21).</summary>
        public static bool IsUnit(string id) => id.Length > 1 && (id[0] == 'u' || id[0] == 'e') && char.IsDigit(id[1]);

        private static bool Begins(string id, string with) => id.StartsWith(with, StringComparison.Ordinal);
    }
}
