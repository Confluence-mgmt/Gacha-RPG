using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Game.Strings;

namespace Game.App
{
    /// <summary>
    /// Which files the words of the game lie in. Two are common to all: strings/names.en.json and strings/text.en.json. A feature
    /// puts its own beside them, strings/text/quests.en.json, and changes nothing here: whoever loads the words finds it.
    /// </summary>
    public static class WordFiles
    {
        /// <summary>In a build nobody can look what is in a folder. This list is made for it.</summary>
        public const string ListFile = "strings/files.txt";

        private const string End = ".en.json";
        private static readonly string[] Kinds = { "names", "text" };

        /// <summary>From the root of the repo, the common ones first.</summary>
        public static IReadOnlyList<string> In(string repo)
        {
            var files = new List<string>();
            foreach (var kind in Kinds)
            {
                files.Add("strings/" + kind + End);
                var own = Path.Combine(repo, "strings", kind);
                if (!Directory.Exists(own)) continue;
                files.AddRange(Directory.GetFiles(own, "*" + End).Select(f => "strings/" + kind + "/" + Path.GetFileName(f)).OrderBy(f => f, StringComparer.Ordinal));
            }
            return files;
        }

        /// <summary>A word that is in two files is an error, and so is a file that cannot be read.</summary>
        public static async Task<StringTable> LoadAsync(IEnumerable<string> files, Func<string, Task<string>> read, Action<string>? onProblem = null)
        {
            var kinds = Kinds.ToDictionary(k => k, _ => new List<(string, string)>());
            foreach (var file in files) kinds[file.Split('/')[1].Split('.')[0]].Add((file, await read(file)));
            return StringTable.Load(kinds["names"], kinds["text"], onProblem);
        }
    }
}
