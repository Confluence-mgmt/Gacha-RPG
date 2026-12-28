using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;

namespace Game.MenuPages
{
    /// <summary>One thing in the app that others have made: Resources/Licences/list.json. LicencePageTests compares the list with what is really in the app.</summary>
    [JsonObject(MemberSerialization.OptIn)]
    public sealed class Licence
    {
        [JsonProperty("name", Required = Required.Always)] public string Name { get; private set; } = "";
        [JsonProperty("by", Required = Required.Always)] public string By { get; private set; } = "";
        [JsonProperty("licence", Required = Required.Always)] public string Kind { get; private set; } = "";

        /// <summary>What of the app it stands for, with the version whose licence this is: nuget:MessagePack@3.1.12, unity:com.unity.burst@1.8.31, font:Grenze-800.ttf, file:sim/Game.Sim/Core/Pcg32.cs.</summary>
        [JsonProperty("covers", Required = Required.Always)] public string[] Covers { get; private set; } = Array.Empty<string>();

        /// <summary>Its texts, word for word as their makers ship them: names of files in any Resources folder, without the ending.</summary>
        [JsonProperty("texts", Required = Required.Always)] public string[] Texts { get; private set; } = Array.Empty<string>();

        public static Licence[] All(Func<string, string> read) => JsonConvert.DeserializeObject<Licence[]>(read("Licences/list"))!;

        /// <summary>
        /// The words of these texts in pages, each a few paragraphs. Their lines were broken for a wide screen, so those of one paragraph are joined.
        /// Not a word is left out or changed.
        /// </summary>
        public static IReadOnlyList<string[]> Pages(IEnumerable<string> texts, int most = 2400)
        {
            var pages = new List<string[]>();
            var page = new List<string>();
            foreach (var paragraph in texts.SelectMany(t => Paragraphs(t)).SelectMany(p => Cut(p, most)))
            {
                if (page.Count > 0 && page.Sum(p => p.Length) + paragraph.Length > most)
                {
                    pages.Add(page.ToArray());
                    page.Clear();
                }
                page.Add(paragraph);
            }
            if (page.Count > 0) pages.Add(page.ToArray());
            return pages;
        }

        private const int BrokenFrom = 56;

        /// <summary>The longest word that has room in a line. An address is longer, and goes on in the next one.</summary>
        private const int LongestWord = 44;

        private static string Broken(string word)
        {
            for (var at = LongestWord; at < word.Length; at += LongestWord + 1) word = word.Insert(at, "\n");
            return word;
        }

        private static IEnumerable<string> Paragraphs(string text)
        {
            var now = "";
            var last = 0;
            foreach (var line in text.Split('\n').Select(l => string.Join(" ", l.Split(new[] { ' ', '\t', '\r' }, StringSplitOptions.RemoveEmptyEntries))).Append(""))
            {
                if (line == "" || line.All(c => "-=* ".IndexOf(c) >= 0))
                {
                    if (now != "") yield return now;
                    now = "";
                }
                // A line that ended early ended on purpose.
                else
                {
                    var words = string.Join(" ", line.Split(' ').Select(Broken));
                    now = now == "" ? words : now + (last >= BrokenFrom ? " " : "\n") + words;
                }
                last = line.Length;
            }
        }

        private static IEnumerable<string> Cut(string paragraph, int most)
        {
            while (paragraph.Length > most)
            {
                var at = paragraph.LastIndexOfAny(new[] { ' ', '\n' }, most);
                if (at <= 0) at = most;
                yield return paragraph.Substring(0, at);
                paragraph = paragraph.Substring(at).TrimStart();
            }
            yield return paragraph;
        }
    }
}
