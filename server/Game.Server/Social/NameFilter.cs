using System.Globalization;
using System.Text;
using static Game.Server.Social.SocialCheck;

namespace Game.Server.Social;

public enum NameRefusal
{
    TooShort, TooLong,
    /// <summary>It has something in it that nobody can see, for example a mark that turns the direction of the text.</summary>
    HiddenSign,
    /// <summary>The player may look for another letter.</summary>
    SignNotAllowed,
    BadWord,
}

/// <param name="Name">What to save and show. Null when refused.</param>
/// <param name="Key">Two names that look alike have the same one. Save it beside the name and keep it unique.</param>
public sealed record NameAnswer(NameRefusal? Refused, string? Name, string? Key);

/// <summary>
/// Checks the name or the text of a guild. The way of the Unicode standards with what .NET has:
/// NFKC and the rules for spaces from RFC 8266 (nicknames), so wide letters become plain ones.
/// One script only from UTS #39, 5.2, so letters of other scripts that look alike cannot get in. The script is Latin with
/// its accents, because the fonts of the game have no other. .NET cannot tell the script of a letter, so the letters are named here.
/// The skeleton from UTS #39, 4, for what looks alike within Latin.
/// </summary>
public sealed class NameFilter
{
    // From confusables.txt of UTS #39, there with a stroke or a tail where it is left out here. Eszett is written "ss".
    private static readonly Dictionary<char, string> Latin = new()
    {
        ['ß'] = "ss",
        ['æ'] = "ae",
        ['œ'] = "oe",
        ['ø'] = "o",
        ['đ'] = "d",
        ['ð'] = "d",
        ['þ'] = "p",
        ['ł'] = "l",
        ['ħ'] = "h",
        ['ŧ'] = "t",
        ['ŋ'] = "n",
        ['ı'] = "i",
    };

    // The accents that letters of Latin alphabets have. Some letters, like e with a dot below and an accent, are no single sign in Unicode.
    private const string Accents = "\u0300\u0301\u0302\u0303\u0304\u0306\u0307\u0308\u0309\u030A\u030B\u030C\u030F\u0311\u0323\u0324\u0325\u0326\u0327\u0328\u032D\u032E\u0330\u0331";

    // What phones and languages write for an apostrophe.
    private const string Apostrophes = "\u2018\u2019\u02BB\u02BC";

    /// <summary>What a digit can stand for. Only to find bad words: "Wolf 5" and "Wolfs" are two names.</summary>
    private static readonly string[] DigitReads = ["o", "il", "z", "e", "a", "s", "g", "t", "b", "g"];

    private readonly NameRules rules;
    private readonly Func<string, string> compose;
    private readonly WordList[] lists;
    private readonly bool isText;

    /// <param name="words">The real words beside those of the rules: <see cref="WordList.Shipped"/>. Null: only those of the rules.</param>
    /// <param name="isText">Sentences, not a name: harmless words stand beside each other there, so the filter is less strict.</param>
    /// <exception cref="ArgumentException">The rules are nonsense, or this machine cannot do Unicode.</exception>
    public NameFilter(NameRules rules, WordList? words = null, bool isText = false)
        : this(rules, text => text.Normalize(NormalizationForm.FormKC), words, isText)
    {
    }

    /// <param name="compose">NFKC, or in a test what a machine without ICU does.</param>
    internal NameFilter(NameRules rules, Func<string, string> compose, WordList? words = null, bool isText = false)
    {
        // Without ICU, as in some small container images, .NET would leave wide letters as they are or throw.
        Need(compose("\uFF21e\u0301") == "A\u00E9", "this machine has no ICU, names cannot be checked");
        Need(rules.MinLetters >= 0 && rules.MaxLetters >= Math.Max(1, rules.MinLetters) && rules.MaxBytes >= rules.MaxLetters, "the lengths of a name do not fit");
        Need(rules.Marks.All(mark => (char.IsPunctuation(mark) || char.IsSymbol(mark)) && !Apostrophes.Contains(mark) && compose(mark.ToString()) == mark.ToString()), "a mark is no mark, or one that is changed into the straight apostrophe");
        this.rules = rules;
        this.compose = compose;
        Need(rules.BadWords.All(word => word.Word.All(IsLetter)) && rules.AllowedWords.All(word => word.Length > 0 && word.All(IsLetter)), "a bad or allowed word has other signs than letters");
        WordList own = new(rules.BadWords.Select(word => new WordList.Bad(Plain(word.Word), word.WholeOnly)), rules.AllowedWords.Select(word => WordList.Harmless.Of(word, alone: false)));
        this.isText = isText;
        lists = words == null ? [own] : [own, words];
    }

    /// <summary>How often two letters were held against each other. For the test: time depends on the machine.</summary>
    internal long Steps { get; private set; }

    internal static string Plain(string word) => string.Concat(Cells(word).Select(cell => cell.Letter));

    public NameAnswer Check(string? sent)
    {
        sent ??= "";
        // First, so that nothing long is worked on.
        if (Encoding.UTF8.GetByteCount(sent) > rules.MaxBytes) return Refuse(NameRefusal.TooLong);
        foreach (var rune in sent.EnumerateRunes())
        {
            // Normalize would throw: a half of a pair comes as this one, and it takes no number that ends in FFFE or FFFF.
            if (rune == Rune.ReplacementChar || (rune.Value & 0xFFFE) == 0xFFFE) return Refuse(NameRefusal.SignNotAllowed);
            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
                return Refuse(NameRefusal.HiddenSign);
        }

        var parts = string.Concat(compose(sent).Select(sign => char.GetUnicodeCategory(sign) == UnicodeCategory.SpaceSeparator ? ' ' : Apostrophes.Contains(sign) ? '\'' : sign));
        var name = string.Join(' ', parts.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        for (var i = 0; i < name.Length; i++)
        {
            // One accent beside those that are in the letter already. More is a tower and no name.
            var good = Accents.Contains(name[i]) ? i > 0 && IsLetter(name[i - 1]) : name[i] == ' ' || char.IsAsciiDigit(name[i]) || IsLetter(name[i]) || rules.Marks.Contains(name[i]);
            if (!good) return Refuse(NameRefusal.SignNotAllowed);
        }
        if (name.Count(sign => !Accents.Contains(sign)) > rules.MaxLetters || Encoding.UTF8.GetByteCount(name) > rules.MaxBytes) return Refuse(NameRefusal.TooLong);
        if (name.Count(char.IsLetterOrDigit) < rules.MinLetters) return Refuse(NameRefusal.TooShort);
        var cells = Cells(name);
        // In a text these two can stand between words, or for a letter that looks like them.
        var bad = HasBadWord(cells) || (name.AsSpan().ContainsAny('!', '+') && HasBadWord(Cells(name.Replace('!', '1').Replace('+', '7'))));
        return bad ? Refuse(NameRefusal.BadWord) : new(null, name, Key(cells));
    }

    /// <summary>For a name that the server made up.</summary>
    internal static string KeyOf(string name) => Key(Cells(name));

    /// <summary>The beginning of the keys of the names that somebody looks for. Null: no name begins so.</summary>
    public string? Search(string? sent)
    {
        // Everything that is no letter of ours is no part of a key. A bad word finds nothing by itself: no name has it.
        if (sent == null || Encoding.UTF8.GetByteCount(sent) > rules.MaxBytes || sent.EnumerateRunes().Any(rune => rune == Rune.ReplacementChar || (rune.Value & 0xFFFE) == 0xFFFE)) return null;
        var key = Key(Cells(string.Concat(compose(sent).Where(sign => IsLetter(sign) || char.IsAsciiDigit(sign) || sign == ' '))));
        return key.Length == 0 ? null : key;
    }

    private static NameAnswer Refuse(NameRefusal reason) => new(reason, null, null);

    /// <summary>A to Z, also with accents, and the few others of <see cref="Latin"/>.</summary>
    internal static bool IsLetter(char sign) => char.IsLetter(sign) && (char.IsAsciiLetter(Base(sign)) || Latin.ContainsKey(char.ToLowerInvariant(Base(sign))));

    /// <summary>Without its accents. A letter of ours has one base letter, the rest are accents.</summary>
    private static char Base(char sign) => char.IsSurrogate(sign) ? sign : sign.ToString().Normalize(NormalizationForm.FormD)[0];

    /// <summary>Small letters and digits without accents, spaces and marks, and what each can be read as.</summary>
    internal static List<Cell> Cells(string text)
    {
        var cells = new List<Cell>();
        var start = true;
        for (var i = 0; i < text.Length; i++)
        {
            var sign = text[i];
            if (Accents.Contains(sign)) continue;
            if (!char.IsLetterOrDigit(sign))
            {
                start = true;
                if (cells.Count > 0) cells[^1] = cells[^1] with { End = true, Closes = true };
                continue;
            }
            // "Wolf7", "BigWolf" and "THEWolf" have a whole word in them, though no space says so.
            var opens = start || char.IsAsciiDigit(sign) != char.IsAsciiDigit(text[i - 1]) || (char.IsUpper(sign) && (char.IsLower(text[i - 1]) || (i + 1 < text.Length && char.IsLower(text[i + 1]))));
            if (opens && cells.Count > 0) cells[^1] = cells[^1] with { Closes = true };
            var plain = Base(sign);
            var small = char.ToLowerInvariant(plain);
            foreach (var letter in Latin.GetValueOrDefault(small) ?? small.ToString())
            {
                cells.Add(new(letter, ReadAs(letter, plain), char.ToLowerInvariant(sign), start, End: false, opens, Closes: false));
                start = opens = false;
            }
        }
        if (cells.Count > 0) cells[^1] = cells[^1] with { End = true, Closes = true };
        Unframe(cells);
        return cells;

        static string ReadAs(char letter, char plain) => letter switch
        {
            // A big i, a small L and an i without its dot are one line each.
            _ when plain is 'I' or 'l' or 'ı' => "il",
            >= '0' and <= '9' => DigitReads[letter - '0'],
            'v' => "vu",
            'q' => "qg",
            _ => letter.ToString(),
        };
    }

    /// <summary>Players put an x or more around a name: "xXWolfXx". What is inside of them is a whole word too.</summary>
    private static void Unframe(List<Cell> cells)
    {
        for (int from = 0, to; from < cells.Count; from = to + 1)
        {
            to = from;
            while (!cells[to].End) to++;
            var (first, last) = (from, to);
            while (first < to && cells[first].Letter == 'x') first++;
            while (last > from && cells[last].Letter == 'x') last--;
            // On both sides, or two of them on one: "Felix" and "Six" only end with an x.
            if (first > last || first - from + to - last < 2) continue;
            cells[first] = cells[first] with { Opens = true };
            cells[last] = cells[last] with { Closes = true };
        }
    }

    /// <summary>Everything that looks alike is one letter.</summary>
    private static string Key(List<Cell> cells) =>
        string.Concat(cells.Select(cell => cell.Letter switch { 'i' or '1' => 'l', '0' => 'o', _ => cell.Letter })).Replace("rn", "m", StringComparison.Ordinal).Replace("vv", "w", StringComparison.Ordinal);

    /// <summary>One that is not a part of an allowed word.</summary>
    private bool HasBadWord(List<Cell> cells)
    {
        List<(int From, int To)>? allowed = null;
        var (reads, seconds) = Reads(cells);
        var (run, opened) = (false, false); // whether this place is in a run of one letter, and whether a whole word can begin before it in there
        for (var from = 0; from < cells.Count; from++)
        {
            run = from > 0 && !cells[from].Start && cells[from - 1].Reads == cells[from].Reads;
            opened = run && (opened || cells[from - 1].Opens);
            foreach (var first in reads[from])
            {
                foreach (var second in seconds[from])
                {
                    foreach (var list in lists)
                    {
                        if (!list.ByStart.TryGetValue((first, second), out var words)) continue;
                        foreach (var word in words)
                        {
                            if (isText && word.NamesOnly) continue;
                            // From the first place where it can begin in a run, a word finds all that it would from the next ones.
                            if (run && (opened || !cells[from].Opens) && (word.WholeOnly || word.Letters[0] == word.Letters[1])) continue;
                            if (EndOf(cells, from, word) is not { } to) continue;
                            allowed ??= Allowed(cells);
                            if (!allowed.Exists(good => good.From <= from && good.To >= to)) return true;
                        }
                    }
                }
            }
        }
        return false;
    }

    /// <summary>
    /// For each place what can be read there, and what the second letter of a word can be that begins there. The first one may be there
    /// more often, so that is all that comes in the same run of letters, and what comes after it.
    /// </summary>
    private static (string[] Reads, string[] Seconds) Reads(List<Cell> cells)
    {
        var (reads, seconds) = (new string[cells.Count + 3], new string[cells.Count + 3]);
        Array.Fill(reads, "");
        Array.Fill(seconds, "");
        for (var at = cells.Count - 1; at >= 0; at--)
        {
            var cell = cells[at];
            reads[at] = Join($"{cell.Letter}{cell.Sign}{cell.Reads}", Pair(cells, at)?.ToString() ?? "");
            seconds[at] = reads[at + 1];
            if (at + 1 < cells.Count && Same(cell, cells[at + 1])) seconds[at] = Join(seconds[at], seconds[at + 1]);
            if (Pair(cells, at) is not { } pair) continue;
            seconds[at] = Join(seconds[at], reads[at + 2]);
            if (Pair(cells, at + 2) == pair) seconds[at] = Join(seconds[at], seconds[at + 2]);
        }
        return (reads, seconds);

        static string Join(string one, string two) => string.Concat(one.Union(two));
    }

    /// <summary>The letter that two together look like. Null: they do not.</summary>
    private static char? Pair(List<Cell> cells, int at) => at + 1 >= cells.Count ? null : (cells[at].Letter, cells[at + 1].Letter) switch
    {
        ('r', 'n') => 'm',
        ('v', 'v') => 'w',
        _ => null,
    };

    /// <summary>"il" is not one letter twice: "Kilts" has no "kits" in it.</summary>
    private static bool Same(Cell one, Cell two) => one.Letter == two.Letter || one.Reads == two.Reads;

    private List<(int From, int To)> Allowed(List<Cell> cells)
    {
        List<(int From, int To)> found = [];
        foreach (var list in lists)
        {
            foreach (var word in list.HarmlessWords)
            {
                Steps += cells.Count;
                for (var at = 0; at + word.Letters.Length <= cells.Count; at++)
                    if (Stands(cells, at, word)) found.Add((at, at + word.Letters.Length));
            }
        }
        return found;
    }

    /// <summary>An allowed word has to stand there as it is written, with no other spaces: else they could show the bad word in it.</summary>
    private static bool Stands(List<Cell> cells, int at, WordList.Harmless word)
    {
        for (var i = 0; i < word.Letters.Length; i++)
        {
            if ((cells[at + i].Letter != word.Letters[i] && cells[at + i].Sign != word.Letters[i]) || (i > 0 && cells[at + i].Start != word.Starts[i])) return false;
        }
        return !word.Alone || (cells[at].Start && cells[at + word.Letters.Length - 1].End);
    }

    /// <summary>
    /// The bad word itself is taken as it is written, only the name is read in more than one way. Else a word with "rn" would be
    /// found in every name with an "m". A letter may stand there more often than in the bad word, but not less often.
    /// </summary>
    /// <returns>The first place after it. Null: it does not begin here.</returns>
    private int? EndOf(List<Cell> cells, int from, WordList.Bad word)
    {
        if (word.WholeOnly && !cells[from].Opens) return null;
        // All places where the letters so far can end, in order and each only once. Trying one after the other would take the cube of the length.
        List<int> ends = [from];
        for (var i = 0; i < word.Letters.Length; i++)
        {
            List<int> next = [];
            foreach (var end in ends)
            {
                var size = Size(cells, end, word.Letters[i]);
                if (size == 0) continue;
                var at = end + size;
                while (Add(next, at) && (i > 0 || word.WholeOnly) && Size(cells, at, word.Letters[i]) == size && Same(cells[at - size], cells[at])) at += size;
            }
            if (next.Count == 0) return null;
            ends = next;
        }
        foreach (var end in ends)
            if (Counts(cells, from, end, word)) return end;
        return null;

        // Whoever comes to a place that is there already would only go the same way once more.
        static bool Add(List<int> places, int at)
        {
            var place = places.BinarySearch(at);
            if (place < 0) places.Insert(~place, at);
            return place < 0;
        }
    }

    /// <summary>
    /// Whether the letters that were found are the word, or only stand beside each other: "push it" and "the pen is" are harmless.
    /// With spaces between, every letter has to stand alone, or the word has to stand free on both sides. In a text a whole one in only
    /// two pieces must be all there is.
    /// </summary>
    private bool Counts(List<Cell> cells, int from, int to, WordList.Bad word)
    {
        var (opens, closes, spaces) = (cells[from].Opens, cells[to - 1].Closes, 0);
        if (word.WholeOnly && !closes) return false;
        var letters = char.IsAsciiDigit(word.Letters[0]); // "455" is a number, except for a word that is one
        for (var at = from; at < to; at++)
        {
            letters |= !char.IsAsciiDigit(cells[at].Letter);
            if (at > from && cells[at].Start) spaces++;
        }
        if (!letters) return false;
        if (spaces == 0 || spaces == to - from - 1) return true;
        return opens && closes && (!isText || !word.WholeOnly || spaces > 1 || (from == 0 && to == cells.Count));
    }

    /// <summary>How many letters of the name are read as this one here. 0: it does not stand here.</summary>
    private int Size(List<Cell> cells, int at, char letter)
    {
        Steps++;
        if (at >= cells.Count) return 0;
        var cell = cells[at];
        if (cell.Letter == letter || cell.Sign == letter || cell.Reads.Contains(letter)) return 1;
        return Pair(cells, at) == letter ? 2 : 0;
    }

    /// <param name="Reads">What it can stand for.</param>
    /// <param name="Sign">As it was written, with its accent, but small.</param>
    /// <param name="Start">After a space or a mark, or the first.</param>
    /// <param name="Opens">A whole word can begin here, <paramref name="Closes"/> end here: also at a digit or a big letter.</param>
    internal readonly record struct Cell(char Letter, string Reads, char Sign, bool Start, bool End, bool Opens, bool Closes);
}
