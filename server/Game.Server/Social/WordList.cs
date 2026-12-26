using System.Collections.Frozen;
using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

/// <summary>
/// Bad words, ready to be looked for: a <see cref="NameFilter"/> is made for every call, this only once. The real ones stand in
/// /config/words, one file for each language, and go into the program of the server only: no phone and no version of the config has them.
/// </summary>
public sealed class WordList
{
    internal const char Any = '\0';

    private const string Folder = "words/";

    private static readonly Lazy<WordList> All = new(() =>
    {
        var program = typeof(WordList).Assembly;
        string[] files = [.. program.GetManifestResourceNames().Where(name => name.StartsWith(Folder, StringComparison.Ordinal))];
        Need(files.Length > 0, "the program was built without /config/words");
        return Read(files.Select(name =>
        {
            using var reader = new StreamReader(program.GetManifestResourceStream(name)!);
            return (name[Folder.Length..], reader.ReadToEnd());
        }));
    });

    internal WordList(IEnumerable<Bad> bad, IEnumerable<Harmless> harmless)
    {
        Bad[] all = [.. bad];
        HarmlessWords = [.. harmless];
        // One letter alone, also a repeated one, would be found nearly everywhere.
        Need(Array.TrueForAll(all, word => word.Letters.Distinct().Count() >= 2), "a bad word has only one letter");
        // "who re" is harmless, and in one piece it is not.
        Need(!all.Select(word => word.Letters).Intersect(HarmlessWords.Where(word => !word.Starts.Skip(1).Contains(true)).Select(word => word.Letters)).Any(), "a word is bad and allowed");
        Count = all.Length;
        ByStart = all.SelectMany(word => new[] { (Key: (word.Letters[0], word.Letters[1]), Word: word), (Key: (word.Letters[0], Any), Word: word) })
            .GroupBy(pair => pair.Key, pair => pair.Word).ToFrozenDictionary(group => group.Key, group => group.ToArray());
    }

    /// <summary>All of /config/words.</summary>
    /// <exception cref="ArgumentException">Something in there cannot be used.</exception>
    public static WordList Shipped => All.Value;

    /// <summary>By their first two letters, and by the first one and <see cref="Any"/>, so that a filter looks at few of them.</summary>
    internal FrozenDictionary<(char First, char Second), Bad[]> ByStart { get; }

    internal int Count { get; }

    internal Harmless[] HarmlessWords { get; }

    /// <summary>What config/words/README.md says about the files.</summary>
    internal static WordList Read(IEnumerable<(string Name, string Text)> files)
    {
        List<Bad> bad = [];
        List<Harmless> harmless = [];
        foreach (var (name, text) in files)
        {
            var part = "";
            foreach (var line in text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Where(line => line[0] != '#'))
            {
                if (line[0] == '[')
                {
                    Need(line is "[inside]" or "[whole]" or "[accents]" or "[harmless]", $"{name}: there is no part {line}");
                    part = line;
                    continue;
                }
                Need(part.Length > 0, $"{name}: the first word stands before a part");
                foreach (var word in line.Split(part == "[harmless]" ? ',' : ' ', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    Need(word.All(sign => char.IsLetterOrDigit(sign) || (sign == ' ' && part == "[harmless]")), $"{name}: a word has other signs than letters and digits");
                    if (part == "[harmless]") harmless.Add(Harmless.Of(word, alone: true));
                    else bad.Add(new(part == "[accents]" ? word.ToLowerInvariant() : NameFilter.Plain(word), part != "[inside]"));
                }
            }
        }
        return new(bad, harmless);
    }

    /// <param name="Letters">Small ones. One with an accent has to stand in the name with it.</param>
    /// <param name="WholeOnly">Not as a part of a longer word.</param>
    internal readonly record struct Bad(string Letters, bool WholeOnly);

    /// <param name="Letters">As those of <see cref="Bad"/>.</param>
    /// <param name="Starts">For each letter whether a new word begins with it.</param>
    /// <param name="Alone">Not as a part of a longer word.</param>
    internal sealed record Harmless(string Letters, bool[] Starts, bool Alone)
    {
        public static Harmless Of(string text, bool alone)
        {
            var cells = NameFilter.Cells(text);
            // Alone it is as exact as it is written: in Turkish a dot makes a harmless word a bad one.
            return new(string.Concat(cells.Select(cell => alone && cell.Sign > 'z' ? cell.Sign : cell.Letter)), [.. cells.Select(cell => cell.Start)], alone);
        }
    }
}
