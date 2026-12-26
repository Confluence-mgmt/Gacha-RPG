using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Game.Strings
{
    /// <summary>
    /// Every word a player sees. Names (strings/names.en.json) are the terms of the game, texts (strings/text.en.json) are
    /// sentences. A feature has files of its own beside them: strings/names/quests.en.json, strings/text/quests.en.json. A text may hold {amount}, filled by the caller, and {name:true_arts}, filled from the names, so a rename
    /// changes one file. After loading nothing here throws: what is missing shows as [[missing:id]] and goes to onProblem.
    /// </summary>
    public sealed class StringTable
    {
        private const string NamePrefix = "name:";

        private readonly Dictionary<string, string> _names;
        private readonly Dictionary<string, List<Part>> _texts;
        private readonly Action<string>? _onProblem;

        private StringTable(Dictionary<string, string> names, Dictionary<string, List<Part>> texts, Action<string>? onProblem)
        {
            _names = names;
            _texts = texts;
            _onProblem = onProblem;
        }

        /// <summary>Takes the content of the two files. Throws FormatException when one of them is broken.</summary>
        public static StringTable Load(string namesJson, string textJson, Action<string>? onProblem = null) =>
            Load(new[] { ("names", namesJson) }, new[] { ("text", textJson) }, onProblem);

        /// <summary>
        /// The same from many files: each feature has its own, so that two people never write in one file. They count as one: an id
        /// that is in two of them is an error that names both. File is only for such words.
        /// </summary>
        public static StringTable Load(IEnumerable<(string File, string Json)> names, IEnumerable<(string File, string Json)> texts, Action<string>? onProblem = null)
        {
            var sentences = new Dictionary<string, List<Part>>(StringComparer.Ordinal);
            foreach (var pair in Together(texts)) sentences.Add(pair.Key, Split(pair.Key, pair.Value));
            return new StringTable(Together(names), sentences, onProblem);
        }

        private static Dictionary<string, string> Together(IEnumerable<(string File, string Json)> files)
        {
            var all = new Dictionary<string, string>(StringComparer.Ordinal);
            var from = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (file, json) in files)
                foreach (var pair in FlatJson.Read(json, file))
                {
                    if (!all.TryAdd(pair.Key, pair.Value)) throw new FormatException($"'{pair.Key}' is in two files: {from[pair.Key]} and {file}");
                    from.Add(pair.Key, file);
                }
            return all;
        }

        public IEnumerable<string> TextIds => _texts.Keys;

        /// <summary>For something that may come with no name yet, such as a unit of a newer version.</summary>
        public bool HasName(string id) => _names.ContainsKey(id);

        public bool HasText(string id) => _texts.ContainsKey(id);

        /// <summary>The display name of a plain id, such as true_arts.</summary>
        public string Name(string id)
        {
            if (id != null && _names.TryGetValue(id, out var name)) return name;
            return Missing(id, $"There is no name '{id}'");
        }

        /// <summary>A sentence with its placeholders filled. A number is written the same way on every phone.</summary>
        public string Text(string id, params (string Key, object? Value)[] values)
        {
            if (id == null || !_texts.TryGetValue(id, out var parts)) return Missing(id, $"There is no text '{id}'");
            var result = new StringBuilder();
            foreach (var part in parts)
            {
                if (part.Kind == PartKind.Plain) result.Append(part.Value);
                else if (part.Kind == PartKind.Name) result.Append(Name(part.Value));
                else result.Append(Find(part.Value, values) ?? Missing(part.Value, $"Text '{id}' got no value for '{part.Value}'"));
            }
            return result.ToString();
        }

        private static string? Find(string key, (string Key, object? Value)[]? values)
        {
            if (values == null) return null;
            foreach (var pair in values)
                if (pair.Key == key && pair.Value != null) return Convert.ToString(pair.Value, CultureInfo.InvariantCulture);
            return null;
        }

        private string Missing(string? id, string problem)
        {
            _onProblem?.Invoke(problem);
            return $"[[missing:{id}]]";
        }

        private static List<Part> Split(string id, string text)
        {
            var parts = new List<Part>();
            var at = 0;
            while (at < text.Length)
            {
                var open = text.IndexOfAny(Braces, at);
                if (open < 0) { parts.Add(new Part(PartKind.Plain, text.Substring(at))); break; }
                if (open > at) parts.Add(new Part(PartKind.Plain, text.Substring(at, open - at)));
                var close = text.IndexOfAny(Braces, open + 1);
                var inside = text[open] == '{' && close > 0 && text[close] == '}' ? text.Substring(open + 1, close - open - 1) : "";
                var isName = inside.StartsWith(NamePrefix, StringComparison.Ordinal);
                if (isName) inside = inside.Substring(NamePrefix.Length);
                if (inside.Length == 0) throw new FormatException($"Text '{id}' has a broken placeholder: {text}");
                parts.Add(new Part(isName ? PartKind.Name : PartKind.Value, inside));
                at = close + 1;
            }
            return parts;
        }

        private static readonly char[] Braces = { '{', '}' };

        private enum PartKind { Plain, Name, Value }

        private readonly struct Part
        {
            public readonly PartKind Kind;
            public readonly string Value;
            public Part(PartKind kind, string value) { Kind = kind; Value = value; }
        }
    }
}
