using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Game.Strings;

namespace Game.News
{
    /// <summary>
    /// What a word of the server stands for on this phone. The server sends no picture, no address and no code, only words out of closed lists: one
    /// that is not in here does nothing. A test holds these lists and those of news.schema.json against each other.
    /// </summary>
    public static class Looks
    {
        private const float Island = 1024 / 736f;
        private static readonly (string, float)[] Nobody = Array.Empty<(string, float)>();

        /// <summary>The ground, and who stands before it, with the width for a height of 1. Pictures of the look.</summary>
        public static readonly IReadOnlyDictionary<string, (string Ground, (string Art, float Wide)[] Who)> Pictures = new Dictionary<string, (string, (string, float)[])>(StringComparer.Ordinal)
        {
            ["alliance"] = ("land", Nobody),
            ["champions"] = ("place", new[] { ("story_u01", 913 / 1240f), ("story_u07", 1260 / 1240f) }),
            ["forest"] = ("sea", new[] { ("land3", Island) }),
            ["gate"] = ("stage_gate", Nobody),
            ["giant"] = ("sea", new[] { ("boss", 1f) }),
            ["harbor"] = ("sea", new[] { ("land2", Island) }),
            ["siege"] = ("sea", new[] { ("land", Island) }),
            ["skies"] = ("place", Nobody),
            ["town"] = ("land2", Nobody),
            ["voyage"] = ("land3", Nobody),
        };

        /// <summary>Places of the menus (Menu/README.md).</summary>
        public static readonly IReadOnlyDictionary<string, string> Places = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["arena"] = "Arena",
            ["equip"] = "Equip",
            ["exploring"] = "Exploring",
            ["guild"] = "Guild",
            ["join"] = "Join",
            ["missions"] = "Missions",
            ["raid"] = "Raid",
            ["shop"] = "Shop",
            ["summon"] = "Summon",
            ["units"] = "Units",
        };

        private static readonly Regex Name = new Regex(@"\{name:([a-z0-9_.]+)\}", RegexOptions.CultureInvariant);

        public static (string Ground, (string Art, float Wide)[] Who) Picture(string word) => Pictures.TryGetValue(word, out var there) ? there : Pictures["skies"];

        /// <summary>Null: the news lead nowhere, or to a place that this app does not have.</summary>
        public static string? Place(string? word) => word != null && Places.TryGetValue(word, out var place) ? place : null;

        /// <summary>Words of the server with the names of the game in them. Null: a name is newer than this app, so it cannot say this.</summary>
        public static string? Say(StringTable words, string text)
        {
            var knows = true;
            var said = Name.Replace(text, found =>
            {
                if (words.HasName(found.Groups[1].Value)) return words.Name(found.Groups[1].Value);
                knows = false;
                return "";
            });
            return knows ? said : null;
        }
    }
}
