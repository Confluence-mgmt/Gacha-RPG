using Game.Server.Social;

namespace Game.Server.PlayerNames;

/// <summary>
/// The names that nobody can have: "Player" and a number is whoever has no name, and the others are us. One comparison for all disguises:
/// digits are read as letters, i and l are one letter, a letter that is there more often is there once, and the number at the end does not count.
/// It is made for every whole word of the name and for words that stand behind each other, so for the name as one word too.
/// </summary>
internal sealed class ReservedNames(IEnumerable<string> words)
{
    // Behind a word with fewer letters an l or an o alone is a part of another name: "Modo", "Gmoll".
    private const int LongEnough = 4;

    private readonly (string Letters, bool Long)[] words = [.. words.Select(word => (Once(NameFilter.Plain(word)), word.Length >= LongEnough))];

    public bool Has(string name)
    {
        var cells = NameFilter.Cells(name);
        for (var from = 0; from < cells.Count; from++)
        {
            if (!cells[from].Opens) continue;
            foreach (var (letters, isLong) in words)
                if (Ends(cells, from, letters).Any(end => OnlyNumberBehind(cells, end, isLong))) return true;
        }
        return false;
    }

    /// <summary>The places after the word, if it begins here. There can be more than one, because an l can be its last letter or a 1 behind it.</summary>
    private static IEnumerable<int> Ends(List<NameFilter.Cell> cells, int from, string letters)
    {
        SortedSet<int> ends = [from];
        foreach (var letter in letters)
        {
            SortedSet<int> next = [];
            foreach (var end in ends)
                for (var at = end + Size(cells, end, letter); at > end && next.Add(at) && Size(cells, at, letter) is > 0 and var more;) at += more;
            ends = next;
        }
        return ends;
    }

    /// <summary>How many signs are this letter here. 0: it does not stand here.</summary>
    private static int Size(List<NameFilter.Cell> cells, int at, char letter)
    {
        if (at >= cells.Count) return 0;
        if (cells[at].Letter == letter || Same(cells[at].Letter) == letter || cells[at].Reads.Any(read => Same(read) == letter)) return 1;
        return at + 1 < cells.Count && (cells[at].Letter, cells[at + 1].Letter, letter) is ('r', 'n', 'm') or ('v', 'v', 'w') ? 2 : 0;
    }

    /// <summary>Whether a whole word ends here, or after what is or looks like a number.</summary>
    private static bool OnlyNumberBehind(List<NameFilter.Cell> cells, int end, bool isLong)
    {
        if (cells[end - 1].Closes) return true;
        var (digits, lines, others, strange) = (false, true, false, false);
        for (var at = end; at < cells.Count; at++)
        {
            var cell = cells[at];
            if (char.IsAsciiDigit(cell.Letter)) digits = true;
            else if (!"oilzeasgtbq".Contains(cell.Letter)) return false;
            else
            {
                others |= Same(cell.Letter) is not ('l' or 'o');
                // An i with its dot is no 1: "Modi 12" is somebody else.
                strange |= !digits && cell is not ({ Letter: 'o' } or { Reads: "il" });
                lines &= Same(cell.Letter) is 'l' or 'o' && Same(cell.Letter) == Same(cells[end].Letter);
            }
            if (!cell.Closes) continue;
            // "Players" and "Mode" have only letters behind the word. A digit among them makes a number of them: "Playerl2E4S".
            if (isLong ? digits || !others : digits ? !strange : lines && at > end) return true;
        }
        return false;
    }

    private static char Same(char letter) => letter == 'i' ? 'l' : letter;

    private static string Once(string word) => string.Concat(word.Select(Same).Where((letter, at) => at == 0 || letter != Same(word[at - 1])));
}
