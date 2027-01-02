using System;
using System.Collections.Generic;
using System.Linq;

namespace Game.Menu
{
    /// <summary>
    /// The closed list of pictures for chapters, stage lists, events, giants, material, training, missions and news (T-216). Which one something gets comes
    /// from its kind and its id, and an id nobody knows gets the picture of its kind. The pictures: client/Assets/Art/Banners, made by the programs in Paint~ there.
    /// </summary>
    public static class BannerArt
    {
        public const string Missions = "banner_missions", Sky = "banner_sky", Join = "banner_join", Town = "banner_town", Arena = "banner_yard", Raid = "banner_giant", Event = "banner_event", Cloud = "ground_cloud";

        /// <summary>The painted ground behind what is to be read, one for each part of the app, by the names of the colors in look.json without "hue_".</summary>
        public static readonly IReadOnlyList<string> Grounds = new[] { "units", "equip", "shop", "quests", "people" };

        /// <summary>The evening sky by night, for the news: its own pictures shine on it, and both blind judges liked it best there.</summary>
        public const string Quiet = "ground_quiet";

        /// <param name="hue">Look.HueOf a page. The raid and the Arena keep the dark stone: their own pictures glow, and five blind judges of five liked them better on black. So do the pages of a summon, whose posters fade into it. So do pages of mere facts, such as the options.</param>
        public static string GroundOf(string? hue)
        {
            var name = hue != null && hue.StartsWith("hue_", StringComparison.Ordinal) ? hue.Substring(4) : "";
            return Grounds.Contains(name) ? "ground_" + name : MenuPage.QuietGround;
        }

        /// <summary>Chapters that are painted, and the places in each. A later one shows them again until its own are there, as the map does.</summary>
        private const int Chapters = 3, Places = 5;

        private static readonly string[] Elements = { "fire", "water", "earth", "light", "dark" };

        /// <summary>By a word in its id: ev_rope_01 and shop sh_rope.</summary>
        private static readonly Dictionary<string, string> Events = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["rope"] = "siege",
            ["choir"] = "choir",
            ["forge"] = "forge",
            ["root"] = "roots",
            ["market"] = "market",
            ["ferry"] = "ferry",
            ["tinker"] = "engines",
            ["kite"] = "flags",
        };

        /// <summary>What comes instead when two of the same would stand below each other.</summary>
        private static readonly string[] Spare = { Sky, Event, Town };

        /// <summary>Who stands before the shrine of an element.</summary>
        private static readonly Dictionary<string, string> Heroes = new Dictionary<string, string>(StringComparer.Ordinal) { ["fire"] = "u01", ["water"] = "u02", ["earth"] = "u07", ["light"] = "u05", ["dark"] = "u15" };

        /// <summary>Not u14: nobody has cut a banner out of his figure yet.</summary>
        private static readonly HashSet<string> CutOut = new HashSet<string>(StringComparer.Ordinal) { "u01", "u02", "u03", "u04", "u05", "u07", "u08", "u10", "u15" };

        /// <summary>What one knows a picture by, from its left end to its right one as parts of its width. Whoever shows it higher than it was painted, and so narrower, keeps that whole (Highest).</summary>
        public static readonly IReadOnlyDictionary<string, (float From, float To)> MainParts = new Dictionary<string, (float, float)>(StringComparer.Ordinal)
        {
            ["banner_tools"] = (.47f, .87f), // bow, sword and shield
            [Missions] = (.84f, .945f), // the lantern
            [Join] = (.3f, .7f), // the fists
            [Raid] = (.3f, .78f), // the face
            [OfPlace(1, 1)] = (.48f, .73f), // the burning gate
        };

        /// <summary>So high may a picture get that fills so much width. All are painted three times as wide as high, and are cut alike at both ends.</summary>
        public static float Highest(string art, float width) => MainParts.TryGetValue(art, out var main) ? width / (3 * 2 * Math.Max(main.To - .5f, .5f - main.From)) : float.MaxValue;

        /// <summary>Every name that anything here can answer. A test looks for the file of each.</summary>
        public static IEnumerable<string> All =>
            Enumerable.Range(1, Chapters).SelectMany(c => Enumerable.Range(1, Places).Select(p => OfPlace(c, p)))
                .Concat(Events.Values.Select(e => "banner_" + e)).Concat(Events.Values.Select(e => "card_" + e)).Append("card_event")
                .Concat(Elements.Select(e => "banner_shrine_" + e)).Concat(CutOut.Select(u => "banner_" + u))
                .Concat(new[] { "banner_giant_fire", "banner_giant_iron", "banner_tools", "banner_gold", Missions, Sky, Join, Town, Arena, Raid, Event, Cloud, Quiet }).Concat(Grounds.Select(g => "ground_" + g));

        /// <summary>From 1, both.</summary>
        public static string OfPlace(int chapter, int place) => "banner_c" + ((Math.Max(1, chapter) - 1) % Chapters + 1) + "_" + ((Math.Max(1, place) - 1) % Places + 1);

        /// <summary>The element of a chapter, as its sign on the map.</summary>
        public static string ElementOfChapter(int chapter) => Elements[(Math.Max(1, chapter) - 1) % Elements.Length];

        public static string OfEvent(string id) => "banner_" + Word(id);

        /// <summary>The same for a card that is as high as wide.</summary>
        public static string CardOfEvent(string id) => "card_" + Word(id);

        /// <param name="element">Of the giant itself: fire. An unknown one is only a face in the smoke.</param>
        public static string OfGiant(string element) => element == "fire" ? "banner_giant_fire" : element == "dark" || element == "earth" ? "banner_giant_iron" : Raid;

        /// <summary>d_evolve_fire, d_xp, d_gold, d_gear.</summary>
        public static string OfDaily(string kind) =>
            ElementIn(kind) is { } element ? "banner_shrine_" + element : kind.Contains("_xp") ? Arena : kind.Contains("_gold") ? "banner_gold" : kind.Contains("_gear") ? "banner_tools" : Sky;

        /// <summary>fire of d_evolve_fire. Null: none.</summary>
        public static string? ElementIn(string id) => Elements.FirstOrDefault(e => id.EndsWith("_" + e, StringComparison.Ordinal));

        /// <summary>The hero of an element, cut out for the right end of a banner. Null: nobody.</summary>
        public static string? HeroOf(string? element) => element != null && Heroes.TryGetValue(element, out var unit) ? Hero(unit) : null;

        /// <summary>Who stands before a daily stage: the hero of its element, and one who trains in the yard. Null: nobody.</summary>
        public static string? HeroOfDaily(string kind) => ElementIn(kind) is { } element ? HeroOf(element) : OfDaily(kind) == Arena ? Hero("u03") : null;

        /// <summary>A hero cut out for the right end of a banner. Null: he is not painted yet, and nobody stands in for him.</summary>
        public static string? Hero(string? unit) => unit != null && CutOut.Contains(unit) ? "banner_" + unit : null;

        /// <summary>The role of the letters of a name: the color of the element, or white.</summary>
        public static string NameIn(string? element) => element != null && Elements.Contains(element) ? "name_" + element : "title";

        /// <summary>The same pictures, but no two alike below each other.</summary>
        public static string[] Apart(IEnumerable<string> pictures)
        {
            var shown = new List<string>();
            foreach (var picture in pictures)
            {
                var last = shown.Count > 0 ? shown[shown.Count - 1] : null;
                shown.Add(picture != last ? picture : Spare.First(s => s != last));
            }
            return shown.ToArray();
        }

        private static string Word(string id) => id.Split('_').Select(w => Events.TryGetValue(w, out var picture) ? picture : null).FirstOrDefault(p => p != null) ?? "event";
    }
}
