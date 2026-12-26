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
        /// <summary>The 20 files of section 17.1, player_ranks (ruling R56), impact (T-023), and social, rooms and matching (T-055), without ".json".</summary>
        public static readonly IReadOnlyList<string> Names = new[]
        {
            "units", "skills", "effects", "equipment", "enemies", "stages", "bosses", "banners", "drops", "growth",
            "energy", "shop", "missions", "events", "arena", "raids", "status", "combat", "regions", "flags",
            "player_ranks", "impact", "social", "rooms", "matching",
        };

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
