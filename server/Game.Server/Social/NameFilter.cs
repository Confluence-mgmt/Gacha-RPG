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
    private readonly (string Letters, bool WholeOnly)[] badWords;
    private readonly string[] allowedWords;

    /// <exception cref="ArgumentException">The rules are nonsense, or this machine cannot do Unicode.</exception>
    public NameFilter(NameRules rules)
        : this(rules, text => text.Normalize(NormalizationForm.FormKC))
    {
    }

    /// <param name="compose">NFKC, or in a test what a machine without ICU does.</param>
    internal NameFilter(NameRules rules, Func<string, string> compose)
    {
        // Without ICU, as in some small container images, .NET would leave wide letters as they are or throw.
        Need(compose("\uFF21e\u0301") == "A\u00E9", "this machine has no ICU, names cannot be checked");
        Need(rules.MinLetters >= 0 && rules.MaxLetters >= Math.Max(1, rules.MinLetters) && rules.MaxBytes >= rules.MaxLetters, "the lengths of a name do not fit");
        Need(rules.Marks.All(mark => (char.IsPunctuation(mark) || char.IsSymbol(mark)) && !Apostrophes.Contains(mark) && compose(mark.ToString()) == mark.ToString()), "a mark is no mark, or one that is changed into the straight apostrophe");
        this.rules = rules;
        this.compose = compose;
        Need(rules.BadWords.All(word => word.Word.All(IsLetter)) && rules.AllowedWords.All(word => word.Length > 0 && word.All(IsLetter)), "a bad or allowed word has other signs than letters");
        badWords = [.. rules.BadWords.Select(word => (Plain(word.Word), word.WholeOnly))];
        allowedWords = [.. rules.AllowedWords.Select(Plain)];
        // One letter alone, also a repeated one, would be found nearly everywhere.
        Need(Array.TrueForAll(badWords, word => word.Letters.Distinct().Count() >= 2), "a bad word has only one letter");
        Need(!badWords.Select(word => word.Letters).Intersect(allowedWords).Any(), "a word is bad and allowed");

        static string Plain(string word) => string.Concat(Cells(word).Select(cell => cell.Letter));
    }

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
        return HasBadWord(cells) ? Refuse(NameRefusal.BadWord) : new(null, name, Key(cells));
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
    private static bool IsLetter(char sign) => char.IsLetter(sign) && (char.IsAsciiLetter(Base(sign)) || Latin.ContainsKey(char.ToLowerInvariant(Base(sign))));

    /// <summary>Without its accents. A letter of ours has one base letter, the rest are accents.</summary>
    private static char Base(char sign) => char.IsSurrogate(sign) ? sign : sign.ToString().Normalize(NormalizationForm.FormD)[0];

    /// <summary>Small letters and digits without accents, spaces and marks, and what each can be read as.</summary>
    private static List<Cell> Cells(string text)
    {
        var cells = new List<Cell>();
        var start = true;
        foreach (var sign in text)
        {
            if (Accents.Contains(sign)) continue;
            if (!char.IsLetterOrDigit(sign))
            {
                start = true;
                if (cells.Count > 0) cells[^1] = cells[^1] with { End = true };
                continue;
            }
            var plain = Base(sign);
            var small = char.ToLowerInvariant(plain);
            foreach (var letter in Latin.GetValueOrDefault(small) ?? small.ToString())
            {
                // A big i, a small L and an i without its dot are one line each.
                cells.Add(new(letter, char.IsAsciiDigit(letter) ? DigitReads[letter - '0'] : plain is 'I' or 'l' or 'ı' ? "il" : letter.ToString(), start, End: false));
                start = false;
            }
        }
        if (cells.Count > 0) cells[^1] = cells[^1] with { End = true };
        return cells;
    }

    /// <summary>Everything that looks alike is one letter.</summary>
    private static string Key(List<Cell> cells) =>
        string.Concat(cells.Select(cell => cell.Letter switch { 'i' or '1' => 'l', '0' => 'o', _ => cell.Letter })).Replace("rn", "m", StringComparison.Ordinal).Replace("vv", "w", StringComparison.Ordinal);

    /// <summary>One that is not a part of an allowed word.</summary>
    private bool HasBadWord(List<Cell> cells)
    {
        List<(int From, int To)>? allowed = null;
        foreach (var (letters, wholeOnly) in badWords)
        {
            for (var from = 0; from < cells.Count; from++)
            {
                if (EndOf(cells, from, letters, wholeOnly) is not { } to) continue;
                allowed ??= [.. allowedWords.SelectMany(word => Enumerable.Range(0, cells.Count).Where(at => Stands(cells, at, word)).Select(at => (at, at + word.Length)))];
                if (!allowed.Exists(good => good.From <= from && good.To >= to)) return true;
            }
        }
        return false;
    }

    /// <summary>An allowed word has to stand there as it is written, in one piece: else spaces could show the bad word in it.</summary>
    private static bool Stands(List<Cell> cells, int at, string word) =>
        at + word.Length <= cells.Count && Enumerable.Range(0, word.Length).All(i => cells[at + i].Letter == word[i] && (i == 0 || !cells[at + i].Start));

    /// <summary>
    /// The bad word itself is taken as it is written, only the name is read in more than one way. Else a word with "rn" would be
    /// found in every name with an "m". A letter may stand there more often than in the bad word, but not less often.
    /// </summary>
    /// <returns>The first place after it. Null: it does not begin here.</returns>
    private static int? EndOf(List<Cell> cells, int from, string word, bool wholeOnly)
    {
        if (wholeOnly && !cells[from].Start) return null;
        SortedSet<int> ends = [from];
        for (var i = 0; i < word.Length; i++)
        {
            var next = new SortedSet<int>();
            foreach (var end in ends)
            {
                var size = Size(cells, end, word[i]);
                if (size == 0) continue;
                var at = end + size;
                next.Add(at);
                // If the first letter is there more often, the word begins at the last of them, except for a whole one.
                while ((i > 0 || wholeOnly) && Size(cells, at, word[i]) == size && Same(cells[at - size], cells[at])) next.Add(at += size);
            }
            ends = next;
        }
        foreach (var end in ends)
        {
            if (!wholeOnly || cells[end - 1].End) return end;
        }
        return null;

        // "il" is not one letter twice: "Kilts" has no "kits" in it.
        static bool Same(Cell one, Cell two) => one.Letter == two.Letter || one.Reads == two.Reads;
    }

    /// <summary>How many letters of the name are read as this one here. 0: it does not stand here.</summary>
    private static int Size(List<Cell> cells, int at, char letter)
    {
        if (at >= cells.Count) return 0;
        if (cells[at].Reads.Contains(letter)) return 1;
        return at + 1 < cells.Count && (cells[at].Letter, cells[at + 1].Letter, letter) is ('r', 'n', 'm') or ('v', 'v', 'w') ? 2 : 0;
    }

    private readonly record struct Cell(char Letter, string Reads, bool Start, bool End);
}
