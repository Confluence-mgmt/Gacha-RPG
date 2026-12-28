using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace Game.Config
{
    /// <summary>The text of the config files of one version, exactly as they came. Nothing in here is checked yet.</summary>
    public sealed class ConfigFiles
    {
        public const string SchemaEnd = ".schema.json";

        private readonly SortedDictionary<string, string> texts;

        public ConfigFiles(IEnumerable<KeyValuePair<string, string>> textByName)
        {
            texts = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var file in textByName) texts.Add(file.Key, file.Value.Replace("\r\n", "\n"));
            Version = Hash();
        }

        /// <summary>Made from the content, so two different configs can never carry the same version.</summary>
        public string Version { get; }

        public IEnumerable<string> Present => texts.Keys;

        public string? Text(string name) => texts.TryGetValue(name, out var text) ? text : null;

        /// <summary>A copy with one file replaced, or taken away when the text is null.</summary>
        public ConfigFiles With(string name, string? text)
        {
            var copy = new SortedDictionary<string, string>(texts, StringComparer.Ordinal);
            if (text == null) copy.Remove(name); else copy[name] = text;
            return new ConfigFiles(copy);
        }

        /// <summary>
        /// What a fight can notice: everything but the news. Else each new one would make all fights other ones, and every unit that is lent out would
        /// drop out until its owner plays again.
        /// </summary>
        public ConfigFiles OfFights() => With("news", null);

        /// <summary>
        /// The names of all files, without ".json", in one fixed order. Each schema in "schemas" is one: there is no other list. A phone has no
        /// folder to look in, so its build writes them down: ConfigIntoTheBuild.
        /// </summary>
        public static IReadOnlyList<string> NamesIn(string folder)
        {
            var names = new List<string>();
            foreach (var path in Directory.GetFiles(Path.Combine(folder, "schemas"), "*" + SchemaEnd)) names.Add(Path.GetFileName(path)[..^SchemaEnd.Length]);
            names.Sort(StringComparer.Ordinal);
            return names;
        }

        public static ConfigFiles FromFolder(string folder)
        {
            var found = new Dictionary<string, string>();
            foreach (var path in Directory.GetFiles(folder, "*.json")) found.Add(Path.GetFileNameWithoutExtension(path), File.ReadAllText(path));
            return new ConfigFiles(found);
        }

        private string Hash()
        {
            // Lengths go in too, so text can never move from one file to the next and give the same version.
            var all = new StringBuilder();
            foreach (var file in texts) all.Append(file.Key).Append(' ').Append(file.Value.Length).Append('\n').Append(file.Value);
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(all.ToString()));
            var hex = new StringBuilder(32);
            for (var i = 0; i < 16; i++) hex.Append(hash[i].ToString("x2"));
            return hex.ToString();
        }
    }
}
