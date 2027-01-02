using System;
using System.Collections.Generic;
using System.Linq;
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
        /// <summary>
        /// Each thing has a sign of its own on every page, in the shop too: no two things share a picture, not even under two names of one file (ThingsTests, ruling R120). Those that are not among
        /// the painted ones of the kit come out of UiKit/Paint~/things.py, and since T-261 most of them out of painted sheets (art-src/items/into_app.py). Books, stones and fragments have one file for each element, in its color and with its badge: whoever draws the sign cannot forget that (T-272). What this app does not know yet has the sign of its kind.
        /// </summary>
        public static string Icon(string id) => id switch
        {
            "gold" => "gold",
            "crystals" => "crystal",
            "soul" => "lantern",
            "dupe_token" => "star",
            "arena_medal" => "medal_arena",
            "guild_mark" => "mark_guild",
            "market_bell" => "coin_war",
            "reed_lantern" => "lantern_black",
            "choir_sheet" => "hymn",
            "tinker_button" => "gear_brass",
            "kite_ribbon" => "ribbon",
            "rope_strand" => "rope",
            "forge_nail" => "nails",
            "root_acorn" => "acorn",
            "xp_big" => "books",
            "break_stone" => "heart",
            "enhance_small" => "powder",
            "enhance_large" => "ingots",
            "stone_physical" or "stone_magic" or "stone_defense" or "stone_heal" or "stone_support" => id,
            "boost_hp" or "boost_atk" or "boost_def" or "boost_hp_king" or "boost_atk_king" or "boost_def_king" => "seed_" + id.Substring(6),
            "raid_core" => "core",
            _ when Begins(id, "xp_") => "book" + Of(id),
            _ when Begins(id, "boost_") => "potion",
            _ when Begins(id, "eq_") => "blade",
            _ when Begins(id, "enhance_") || Begins(id, "stone_") => "settings",
            _ when Begins(id, "giant_") => "shard" + Of(id),
            _ when id.EndsWith("_token", StringComparison.Ordinal) || id.EndsWith("_medal", StringComparison.Ordinal) || id.EndsWith("_mark", StringComparison.Ordinal) => "star",
            _ when IsUnit(id) => "units",
            _ when Begins(id, "small_") => "gem_small" + Of(id),
            _ when Begins(id, "medium_") => "gem_medium" + Of(id),
            _ when Begins(id, "large_") => "gem_large" + Of(id),
            _ => "chest",
        };

        private static readonly string[] Elements = { "fire", "water", "earth", "light", "dark" };

        /// <summary>"_fire" for what is of fire. Nothing for what is of no element, or of one that this app has no pictures for.</summary>
        private static string Of(string id)
        {
            foreach (var element in Elements)
                if (id.EndsWith("_" + element, StringComparison.Ordinal) || id.Contains("_" + element + "_")) return "_" + element;
            return "";
        }

        /// <summary>For the sign itself: a name of the look, or "sign", as it is painted.</summary>
        public static string Tint(string id) => Icon(id) is "gold" or "crystal" ? Icon(id) : "sign";

        /// <summary>For the card behind the sign: what is of an element has its color there too.</summary>
        public static string Card(string id) => Of(id) is { Length: > 0 } element ? "element" + element : Tint(id);

        /// <summary>
        /// The things to wear that are painted: item_[name].png, which the fight and the menus share (BattleOverlay/Resources). A closed list, as that of HeroArt: a new thing that this app does
        /// not know yet is drawn as the sign of its kind, and not as a fault. A look keeps what it has shown, so at most these are held at once, however long a list is.
        /// </summary>
        public static IReadOnlyCollection<string> Painted => Known;

        private static readonly HashSet<string> Known = new HashSet<string>(StringComparer.Ordinal)
        {
            "clapper_spear", "yoke_hammer", "storm_glass", "mending_chime", "warding_bell", "tuning_fork", "cracked_mirror",
            "worn_clapper_spear", "worn_storm_glass", "worn_mending_chime", "worn_warding_bell", "worn_tuning_fork",
            "polished_clapper_spear", "polished_storm_glass", "polished_mending_chime", "polished_warding_bell", "polished_tuning_fork",
        };

        private static readonly string[] States = { "worn_", "polished_" };

        /// <summary>The thing itself, old, polished or not: what it does is the same. "storm_glass" for eq_worn_storm_glass. "": it is nothing to wear.</summary>
        public static string Plainly(string id)
        {
            if (!Begins(id, "eq_")) return "";
            var name = id.Substring(3);
            foreach (var state in States)
                if (Begins(name, state)) return name.Substring(state.Length);
            return name;
        }

        /// <summary>
        /// The picture of this thing: its own where it is painted, else the sign of its kind in its color. For a part that takes a picture and a tint ("art"). Null as tint: as it is painted.
        /// An old and a polished one have pictures of their own, or three things would look alike (ruling R120).
        /// </summary>
        public static (string Art, string? Tint) Picture(string id) => OwnPicture(id) is { } own ? (own, (string?)null) : ("icon_" + Icon(id), Tint(id));

        /// <summary>
        /// Onto a part that can draw the thing itself (list-row, item-card): its own picture and, for the small corner, what kind it is. One that has none: its sign. A page asks for this or for Picture and
        /// never for the sign alone: then every weapon was a sword and every hero a helmet (T-283, OwnPicturesTests).
        /// </summary>
        public static void Show(GameConfig config, UiKit.Element e, string id) => (e.Art, e.Icon) = (OwnPicture(id), OwnPicture(id) != null && KindOf(config, id) is { } kind ? kind : Icon(id));

        private static string? KindOf(GameConfig config, string id) => config.Tables.EquipmentTable.TryFindById(id, out var row) ? Kind((Contracts.ItemType)row.Type) : null;

        /// <summary>The sign of a kind of equipment, as in the fight.</summary>
        public static string Kind(Contracts.ItemType type) => type switch
        {
            Contracts.ItemType.Physical => "blade",
            Contracts.ItemType.Magic => "staff",
            Contracts.ItemType.Defense => "shield",
            Contracts.ItemType.Heal => "heal",
            _ => "horn",
        };

        /// <summary>Only its own: what is worn, and the face of a hero. Null: it has none, and a part that can also draw a sign (Element.Icon) takes that.</summary>
        public static string? OwnPicture(string id)
        {
            if (IsUnit(id)) // in a small cell the head alone: of a face with its shoulders little is left there (T-282)
                return new[] { HeroArt.Head, HeroArt.Face }.Select(kind => HeroArt.Of(kind, id)).FirstOrDefault(art => !art.EndsWith(HeroArt.Nobody, StringComparison.Ordinal));
            if (!Begins(id, "eq_")) return null;
            var name = id.Substring(3);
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

        /// <summary>The event that has this as its coin. Null: it is none.</summary>
        public static GameEvent? EventOf(GameConfig config, string id) => config.Tables.GameEventTable.All.FirstOrDefault(e => e.Currency == id);

        /// <summary>What a thing is for, in a sentence. Null: nobody has written one yet.</summary>
        public static string? About(StringTable words, GameConfig config, string id) => Words(words, "home.about.", EventOf(config, id) != null ? "event" : id);

        /// <summary>fire, water, earth, light or dark, as the look calls them. A unit that this app does not know yet: neutral.</summary>
        public static string ElementOf(GameConfig config, string unit) =>
            (config.Tables.UnitTable.TryFindById(unit, out var row) ? row.Element : Element.Neutral).ToString().ToLowerInvariant();

        /// <summary>The standing picture of a unit: his own, or a shadow when he is not painted yet (HeroArt).</summary>
        public static string Figure(string unit) => HeroArt.Of(HeroArt.Figure, unit);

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
