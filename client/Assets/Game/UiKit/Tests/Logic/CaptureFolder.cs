using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Game.UiKit.Tests
{
    /// <summary>
    /// One capture on the disk, as tools/ui/README.md describes it. A scene without any KitScreen has no list of what is where, so tools/ui
    /// cannot check it: it gets its picture and its words, and no captures.json. client/ci/pictures.py says so.
    /// </summary>
    public static class CaptureFolder
    {
        private static readonly string[] States = { "normal", "loading", "empty", "error", "locked" };

        public static void Write(string root, string screen, string glass, string state, string words, IReadOnlyList<(string Name, string Layout)> layouts,
            byte[]? picture, byte[]? bare, string tokens, string exceptions)
        {
            if (!Regex.IsMatch(screen, "^[a-z0-9]+(-[a-z0-9]+)*$")) throw new ArgumentException("small letters, digits and dashes only: " + screen, nameof(screen));
            if (!States.Contains(state)) throw new ArgumentException("one of " + string.Join(", ", States) + ": " + state, nameof(state));
            var home = Path.Combine(root, screen);
            var folder = Path.Combine(home, glass + "-" + state);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "words.txt"), words);
            if (picture != null) File.WriteAllBytes(Path.Combine(folder, "picture.png"), picture);
            if (bare != null) File.WriteAllBytes(Path.Combine(folder, "bare.png"), bare);
            if (layouts.Count == 0) return;
            var whole = Whole(layouts);
            if (picture != null && bare != null) whole["sha256"] = CaptureFile.Sums(picture, bare);
            var text = whole.ToString(Formatting.Indented);
            File.WriteAllText(Path.Combine(folder, "layout.json"), text);
            File.Copy(tokens, Path.Combine(home, "tokens.json"), true);
            var there = Directory.GetDirectories(home).Select(d => Path.GetFileName(d)!).ToArray();
            File.WriteAllText(Path.Combine(home, "captures.json"), Describe(screen, there, exceptions));
        }

        /// <summary>captures.json. A state that no test shows yet is named there, and goes when its captures come.</summary>
        public static string Describe(string screen, IReadOnlyCollection<string> captures, string exceptions)
        {
            var all = JArray.Parse(exceptions);
            foreach (var state in States.Skip(1).Where(s => !captures.Any(c => c.EndsWith("-" + s, StringComparison.Ordinal))))
                all.Add(new JObject { ["check"] = "missing", ["id"] = "*-" + state, ["reason"] = "no test shows this state yet" });
            return new JObject { ["screen"] = screen, ["tokens"] = "tokens.json", ["exceptions"] = all }.ToString(Formatting.Indented);
        }

        /// <summary>
        /// One layout.json for all that lies on each other, the first at the back. Each id is there once: where two screens both have a "Back",
        /// everything of the one on top gets its name in front, so that parents and children still find each other.
        /// </summary>
        public static string Join(IReadOnlyList<(string Name, string Layout)> layouts) => Whole(layouts).ToString(Formatting.Indented);

        private static JObject Whole(IReadOnlyList<(string Name, string Layout)> layouts)
        {
            var whole = JObject.Parse(layouts[0].Layout);
            var elements = (JArray)whole["elements"]!;
            var ids = new HashSet<string>(elements.Select(e => (string)e["id"]!), StringComparer.Ordinal);
            foreach (var (name, layout) in layouts.Skip(1))
            {
                var more = ((JArray)JObject.Parse(layout)["elements"]!).ToArray();
                var before = "";
                for (var turn = 1; more.Any(e => ids.Contains(before + (string)e["id"]!)); turn++) before = name + (turn == 1 ? "" : " " + turn) + ": ";
                foreach (var element in more)
                {
                    element["id"] = before + (string)element["id"]!;
                    ids.Add((string)element["id"]!);
                    elements.Add(element);
                }
            }
            return whole;
        }
    }
}
