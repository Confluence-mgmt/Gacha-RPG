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
        ['ı'] = "l",
        ['i'] = "l",
        ['0'] = "o",
        ['1'] = "l",
    };

    // Digits that are read as letters. Only to find bad words: "Wolf 5" and "Wolfs" are two names.
    private static readonly Dictionary<char, char> Digits = new() { ['3'] = 'e', ['4'] = 'a', ['5'] = 's', ['7'] = 't', ['8'] = 'b', ['9'] = 'g' };

    private readonly NameRules rules;
    private readonly (List<Run> Runs, bool WholeOnly)[] badWords;

    /// <exception cref="ArgumentException">The rules are nonsense, or this machine cannot do Unicode.</exception>
    public NameFilter(NameRules rules)
    {
        // Without ICU, as in some small container images, .NET would leave wide letters as they are or throw.
        Need("\uFF21e\u0301".Normalize(NormalizationForm.FormKC) == "A\u00E9", "this machine has no ICU, names cannot be checked");
        Need(rules.MinLetters >= 0 && rules.MaxLetters >= Math.Max(1, rules.MinLetters) && rules.MaxBytes >= rules.MaxLetters, "the lengths of a name do not fit");
        Need(rules.Marks.All(mark => (char.IsPunctuation(mark) || char.IsSymbol(mark)) && mark.ToString().Normalize(NormalizationForm.FormKC) == mark.ToString()), "a mark is no mark");
        this.rules = rules;
        badWords = [.. rules.BadWords.Select(word => (Runs(word.Word), word.WholeOnly))];
        // One letter alone, also a repeated one, would be found nearly everywhere.
        Need(rules.BadWords.All(word => word.Word.All(IsLetter)) && Array.TrueForAll(badWords, word => word.Runs.Count >= 2), "a bad word has other signs than letters, or only one letter");
    }

    public NameAnswer Check(string? sent)
    {
        sent ??= "";
        // First, so that nothing long is worked on.
        if (sent.Length > rules.MaxBytes || Encoding.UTF8.GetByteCount(sent) > rules.MaxBytes) return Refuse(NameRefusal.TooLong);
        foreach (var rune in sent.EnumerateRunes())
        {
            // A half of a pair comes as this one, and Normalize would throw.
            if (rune == Rune.ReplacementChar) return Refuse(NameRefusal.SignNotAllowed);
            if (Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator)
                return Refuse(NameRefusal.HiddenSign);
        }

        var plain = sent.Normalize(NormalizationForm.FormKC);
        var parts = string.Concat(plain.Select(sign => char.GetUnicodeCategory(sign) == UnicodeCategory.SpaceSeparator ? ' ' : sign));
        var name = string.Join(' ', parts.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (!name.All(sign => sign == ' ' || char.IsAsciiDigit(sign) || IsLetter(sign) || rules.Marks.Contains(sign))) return Refuse(NameRefusal.SignNotAllowed);
        // Every sign is one char by now.
        if (name.Length > rules.MaxLetters || Encoding.UTF8.GetByteCount(name) > rules.MaxBytes) return Refuse(NameRefusal.TooLong);
        if (name.Count(char.IsLetterOrDigit) < rules.MinLetters) return Refuse(NameRefusal.TooShort);
        var runs = Runs(name);
        if (Array.Exists(badWords, word => Has(runs, word.Runs, word.WholeOnly))) return Refuse(NameRefusal.BadWord);
        return new(null, name, string.Concat(Fold(name, digits: false).Select(cell => cell.Letter)));
    }

    private static NameAnswer Refuse(NameRefusal reason) => new(reason, null, null);

    /// <summary>A to Z, also with accents, and the few others of <see cref="Latin"/>.</summary>
    private static bool IsLetter(char sign) => char.IsLetter(sign) && (char.IsAsciiLetter(Base(sign)) || Latin.ContainsKey(Base(sign)));

    /// <summary>Small and without its accents. A letter of ours has one base letter, the rest are accents.</summary>
    private static char Base(char sign) => char.IsSurrogate(sign) ? sign : char.ToLowerInvariant(sign.ToString().Normalize(NormalizationForm.FormD)[0]);

    /// <summary>The letters as one sees them, without spaces and marks.</summary>
    private static List<Cell> Fold(string text, bool digits)
    {
        var cells = new List<Cell>();
        var start = true;
        foreach (var sign in text)
        {
            if (!char.IsLetterOrDigit(sign))
            {
                start = true;
                if (cells.Count > 0) cells[^1] = cells[^1] with { End = true };
                continue;
            }
            var letter = Base(sign);
            foreach (var one in Latin.GetValueOrDefault(letter) ?? letter.ToString())
            {
                var cell = new Cell(digits ? Digits.GetValueOrDefault(one, one) : one, start, End: false);
                start = false;
                // Two letters that look like one.
                char? both = cells.Count == 0 ? null : (cells[^1].Letter, cell.Letter) switch { ('r', 'n') => 'm', ('v', 'v') => 'w', _ => null };
                if (both is { } seen) cells[^1] = cells[^1] with { Letter = seen, End = false };
                else cells.Add(cell);
            }
        }
        if (cells.Count > 0) cells[^1] = cells[^1] with { End = true };
        return cells;
    }

    private static List<Run> Runs(string text)
    {
        var runs = new List<Run>();
        foreach (var cell in Fold(text, digits: true))
        {
            var run = runs.Count > 0 && runs[^1].Letter == cell.Letter ? runs[^1] : new(cell.Letter, 0, 0, 0);
            var count = run.Count + 1;
            // Counted from the first start of a word in the run, and up to the last end.
            var next = run with { Count = count, FromStart = run.FromStart > 0 || cell.Start ? run.FromStart + 1 : 0, ToEnd = cell.End ? count : run.ToEnd };
            if (run.Count > 0) runs[^1] = next;
            else runs.Add(next);
        }
        return runs;
    }

    /// <summary>A letter may stand there more often than in the bad word, but not less often.</summary>
    private static bool Has(List<Run> name, List<Run> word, bool wholeOnly)
    {
        for (var at = 0; at + word.Count <= name.Count; at++)
        {
            var found = true;
            for (var i = 0; found && i < word.Count; i++) found = name[at + i].Letter == word[i].Letter && name[at + i].Count >= word[i].Count;
            if (found && (!wholeOnly || (name[at].FromStart >= word[0].Count && name[at + word.Count - 1].ToEnd >= word[^1].Count))) return true;
        }
        return false;
    }

    private readonly record struct Cell(char Letter, bool Start, bool End);

    private readonly record struct Run(char Letter, int Count, int FromStart, int ToEnd);
}
