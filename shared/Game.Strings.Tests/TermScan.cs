using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Game.Strings.Tests
{
    internal static class Repo
    {
        public static readonly string Root = FindRoot();

        public static string Read(string path) => File.ReadAllText(Path.Combine(Root, path));

        /// <summary>kind: names or text. The first file is the common one, each other belongs to a feature.</summary>
        public static IReadOnlyList<string> TextFiles(string kind)
        {
            var own = Path.Combine(Root, "strings", kind);
            var files = Directory.Exists(own) ? Directory.GetFiles(own, "*.en.json").Select(f => $"strings/{kind}/{Path.GetFileName(f)}").OrderBy(f => f, StringComparer.Ordinal) : Enumerable.Empty<string>();
            return files.Prepend($"strings/{kind}.en.json").ToList();
        }

        private static string FindRoot()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "strings", "names.en.json"))) return dir.FullName;
            throw new DirectoryNotFoundException("No folder above the tests holds strings/names.en.json");
        }
    }

    internal sealed class BannedList
    {
        public bool Enforced { get; }
        public IReadOnlyList<string> Words { get; }

        private BannedList(bool enforced, IReadOnlyList<string> words) { Enforced = enforced; Words = words; }

        public static BannedList Load(string json)
        {
            using var doc = JsonDocument.Parse(json);
            return new BannedList(
                doc.RootElement.GetProperty("enforced").GetBoolean(),
                doc.RootElement.GetProperty("words").EnumerateArray().Select(w => w.GetString()!).ToList());
        }
    }

    /// <summary>
    /// Finds display terms, not plain ids. A term of several words counts in any letter case when real spaces stand
    /// between the words, so snake_case, PascalCase and kebab-case ids pass. A term of one word counts when it is
    /// written as a player would see it, with a capital: all lower case is an id.
    /// </summary>
    internal sealed class TermScan
    {
        public static readonly string[] Folders = { "client", "sim", "shared", "server", "config" };

        // JSON and C# write \u0020, XML such as Unity's UXML writes &#32;. The next two lines take both ways as well.
        private const string EscapedSpace = @"\\u0020|\\u00[aA]0|&nbsp;|&#(?:0*(?:32|160)|[xX]0*(?:20|[aA]0));";
        private const string Space = @"(?:[^\S\r\n]|" + EscapedSpace + ")+";
        // Also over a line end, real or escaped, because Unity wraps long texts. Then the capitals must fit too:
        // "enabled: true" above "arts: 3" is no term.
        private const string SpaceOrLineEnd = @"(?:\s|\\[nrt]|\\u000[9aAdD]|&#(?:0*(?:9|10|13)|[xX]0*[9aAdD]);|" + EscapedSpace + ")+";
        // Straight, curly, escaped, doubled as in Unity's YAML, or left out.
        private const string Apostrophe = @"(?:\\?['’]{1,2}|\\u0027|\\u2019|&apos;|&rsquo;|&#(?:0*(?:39|8217)|[xX]0*(?:27|2019));)?";
        // In "\nWord" the n belongs to the escape, not to the word. The same for the digits of \u0022.
        private const string AfterEscape = @"(?<=(?<!\\)\\(?:[nrt]|u[0-9a-fA-F]{4}))";

        private readonly List<(string Term, Regex Pattern)> _terms;

        public TermScan(IEnumerable<string> terms) => _terms = terms.Select(t => (t, Pattern(t))).ToList();

        public List<string> Find(string text) =>
            _terms.Where(t => t.Pattern.IsMatch(text)).Select(t => t.Term).ToList();

        /// <summary>Looks at the path and the content of each file. Paths are relative to the root.</summary>
        public List<string> FindInFiles(string root, IEnumerable<string> files)
        {
            var hits = new List<string>();
            foreach (var file in files)
            {
                hits.AddRange(Find(file).Select(term => $"{file}: the file name holds \"{term}\""));
                var bytes = File.ReadAllBytes(Path.Combine(root, file));
                if (Array.IndexOf(bytes, (byte)0, 0, Math.Min(bytes.Length, 8000)) >= 0) continue; // not text
                var text = Encoding.UTF8.GetString(bytes);
                foreach (var (term, pattern) in _terms)
                    foreach (Match m in pattern.Matches(text))
                        hits.Add($"{file}:{text.AsSpan(0, m.Index).Count('\n') + 1}: \"{term}\"");
            }
            return hits;
        }

        /// <summary>What git would take from the scanned folders, new files included. A folder that does not exist yet is empty.</summary>
        public static List<string> FilesOf(string root)
        {
            var info = new ProcessStartInfo("git") { WorkingDirectory = root, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
            foreach (var arg in new[] { "ls-files", "-co", "--exclude-standard", "-z", "--" }.Concat(Folders)) info.ArgumentList.Add(arg);
            using var git = Process.Start(info)!;
            var output = git.StandardOutput.ReadToEnd();
            git.WaitForExit();
            if (git.ExitCode != 0) throw new InvalidOperationException($"git ls-files ended with {git.ExitCode}");
            return output.Split('\0', StringSplitOptions.RemoveEmptyEntries).Distinct()
                .Where(f => File.Exists(Path.Combine(root, f))).ToList();
        }

        private static Regex Pattern(string term)
        {
            var words = term.Split(' ');
            if (words.Length > 1)
            {
                var anyCase = string.Join(Space, words.Select(Escape));
                var wrapped = string.Join(SpaceOrLineEnd, words.Select(Escape));
                var wrappedCapitals = string.Join(SpaceOrLineEnd, words.Select(w => Escape(w.ToUpperInvariant())));
                return new Regex($@"(?:(?<!\p{{L}})|{AfterEscape})(?:(?i:{anyCase}s?)|{wrapped}s?|{wrappedCapitals}S?)(?!\p{{L}})", RegexOptions.CultureInvariant);
            }
            return new Regex($@"(?:(?<![\p{{L}}\p{{N}}_])|{AfterEscape})(?:{Escape(term)}s?|{Escape(term.ToUpperInvariant())}S?)(?![\p{{L}}\p{{N}}_])");
        }

        private static string Escape(string word) => Regex.Escape(word).Replace("'", Apostrophe);
    }
}
