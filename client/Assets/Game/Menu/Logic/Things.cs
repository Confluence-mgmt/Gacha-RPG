using System;
using System.Collections.Generic;
using Game.Config;
using Game.Strings;

namespace Game.Menu
{
    /// <summary>
    /// How a thing of the config is drawn and called, for every screen that lists some. Picture is the one to ask: what is worn
    /// has a picture of its own, the rest the sign of its kind. Those of the heroes: HeroArt.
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
            _ when Begins(id, "enhance_") => "equip",
            _ when Begins(id, "stone_") => "settings",
            _ when Begins(id, "giant_") || id == "raid_core" => "raid",
            // Each currency has a sign of its own, or a price says nothing (T-267). The star is left to the tokens, and to what this app does not know yet.
            "arena_medal" => "arena",
            "guild_mark" => "guild",
            "soul" => "lantern",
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

        /// <summary>
        /// The things to wear that are painted: item_[name].png, which the fight and the menus share (BattleOverlay/Resources). A closed list, as that of HeroArt: a new thing that this app does
        /// not know yet is drawn as the sign of its kind, and not as a fault. A look keeps what it has shown, so at most these are held at once, however long a list is.
        /// </summary>
        public static IReadOnlyCollection<string> Painted => Known;

        private static readonly HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal) { "clapper_spear", "yoke_hammer", "storm_glass", "mending_chime", "warding_bell", "tuning_fork", "cracked_mirror" };

        /// <summary>
        /// The picture of this thing: its own where it is painted, else the sign of its kind in its color. For a part that takes a picture and a tint ("art"). Null as tint: as it is painted.
        /// A worn or a polished one is the same thing.
        /// </summary>
        public static (string Art, string? Tint) Picture(string id) => OwnPicture(id) is { } own ? (own, (string?)null) : ("icon_" + Icon(id), Tint(id));

        /// <summary>Only its own. Null: it has none, and a part that can also draw a sign (Element.Icon) takes that.</summary>
        public static string? OwnPicture(string id)
        {
            if (!Begins(id, "eq_")) return null;
            var name = id.Substring(3);
            foreach (var state in new[] { "worn_", "polished_" })
                if (Begins(name, state)) name = name.Substring(state.Length);
            return Known.Contains(name) ? "item_" + name : null;
        }

        /// <summary>The name of an item, a unit or a piece of equipment. One that the words do not know yet, as the goods of an event that is newer than this app, has words for all of these: nobody reads an id.</summary>
        public static string Name(StringTable words, string id) =>
            words.HasName("item." + id) ? words.Name("item." + id) : words.HasName("unit." + id) ? words.Name("unit." + id) : words.Text(Nameless);

        private const string Nameless = "menu.nameless_thing";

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

        /// <summary>The standing picture of a unit: his own, or a shadow when he is not painted yet (HeroArt).</summary>
        public static string Figure(string unit) => HeroArt.Of(HeroArt.Figure, unit);

        /// <summary>Painted from head to foot, for pages on which he stands beside others: one way of painting for all of them. The whole picture of Halden is an arch that ends at his thighs (FirstSession/Preview~/whole.py).</summary>
        public static string Fighter(string unit) => unit == "u14" ? "whole_u14" : Figure(unit);

        /// <summary>The same for his face.</summary>
        public static string Face(string unit) => HeroArt.Of(HeroArt.Face, unit);

        /// <summary>His head alone, close up and with cut corners: for a small place (ruling R77).</summary>
        public static string Head(string unit) => HeroArt.Of(HeroArt.Head, unit);

        /// <summary>Head and shoulders, for a card that is higher than wide.</summary>
        public static string Bust(string unit) => HeroArt.Of(HeroArt.Bust, unit);

        /// <summary>Real units are u01, or e01 for one of an event (docs/GACHA_RPG_SPEC.md, 21).</summary>
        public static bool IsUnit(string id) => id.Length > 1 && (id[0] == 'u' || id[0] == 'e') && char.IsDigit(id[1]);

        private static bool Begins(string id, string with) => id.StartsWith(with, StringComparison.Ordinal);
    }
}
