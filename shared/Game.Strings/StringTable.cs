using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Game.Strings
{
    /// <summary>
    /// Every word a player sees. Names (strings/names.en.json) are the terms of the game, texts (strings/text.en.json) are
    /// sentences. A text may hold {amount}, filled by the caller, and {name:true_arts}, filled from the names, so a rename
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
        public static StringTable Load(string namesJson, string textJson, Action<string>? onProblem = null)
        {
            var texts = new Dictionary<string, List<Part>>(StringComparer.Ordinal);
            foreach (var pair in FlatJson.Read(textJson, "text")) texts.Add(pair.Key, Split(pair.Key, pair.Value));
            return new StringTable(FlatJson.Read(namesJson, "names"), texts, onProblem);
        }

        public IEnumerable<string> TextIds => _texts.Keys;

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
