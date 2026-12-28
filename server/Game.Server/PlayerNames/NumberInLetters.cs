using Game.Server.Social;

namespace Game.Server.PlayerNames;

/// <summary>
/// A telephone number whose digits are partly words ("12345 onetwo") or letters that look like them ("O17l2E45"). It is soft on purpose:
/// only what stands in one row counts, and letters only where nobody would write a name, so "Elias 2015" and "Null Acht 15" stay good names.
/// </summary>
internal static class NumberInLetters
{
    /// <summary>The shortest telephone number that others can call. player_names.schema.json says the same beside mostDigits.</summary>
    private const int Shortest = 7;

    /// <summary>The digits in the languages of the game, as <see cref="NameFilter.Cells"/> writes them: small and without accents.</summary>
    private static readonly string[] Words =
    [
        .. "zero one two three four five six seven eight nine".Split(' '),
        .. "cero uno dos tres cuatro cinco seis siete ocho nueve".Split(' '),
        .. "un deux trois quatre cinq sept huit neuf".Split(' '), // zero and six as in English
        .. "null eins zwei zwo drei vier funf fuenf sechs sieben acht neun".Split(' '),
        .. "um dois quatro sete oito nove meia".Split(' '), // Brazilians say "meia" for the six of a telephone number
        .. "due tre quattro cinque sei sette otto".Split(' '),
    ];

    public static bool Has(string name)
    {
        var cells = NameFilter.Cells(name);
        // From the end: how long the row is that goes on here, behind a digit or a word.
        var row = new int[cells.Count + 1];
        for (var at = cells.Count - 1; at >= 0; at--)
        {
            var most = IsDigit(cells, at) ? 1 + row[at + 1] : 0;
            foreach (var end in WordsAt(cells, at, row)) most = Math.Max(most, 1 + row[end]);
            for (var size = 1; size <= 2 && at + size <= cells.Count; size++)
                if (Look(cells, at, size)) most = Math.Max(most, size + row[at + size]);
            // Whatever is counted here can begin the row too, but a word or a letter only at the beginning of a word: "Simone12345" has no "one" in it.
            if (most >= Shortest && (IsDigit(cells, at) || cells[at].Opens)) return true;
            row[at] = most;
        }
        return false;
    }

    private static bool IsDigit(List<NameFilter.Cell> cells, int at) => at >= 0 && at < cells.Count && char.IsAsciiDigit(cells[at].Letter);

    /// <summary>Where a word for a digit ends that begins here. Behind it a word must be over, or the row goes on: "Sixtus" is no six.</summary>
    private static IEnumerable<int> WordsAt(List<NameFilter.Cell> cells, int at, int[] row) =>
        from word in Words
        let end = at + word.Length
        where end <= cells.Count && word.Select((letter, i) => cells[at + i].Letter == letter && (i == 0 || !cells[at + i].Start)).All(same => same)
            && (cells[end - 1].Closes || row[end] > 0)
        select end;

    /// <summary>One or two letters that look like digits, between two digits, or at an end of the row when they are an O or a line.</summary>
    private static bool Look(List<NameFilter.Cell> cells, int at, int size)
    {
        var (before, after, alone) = (IsDigit(cells, at - 1), IsDigit(cells, at + size), cells[at].Start && cells[at + size - 1].End);
        var (plain, near, far) = (true, true, true);
        for (var i = at; i < at + size; i++)
        {
            plain &= cells[i] is { Letter: 'o' } or { Reads: "il" };
            near &= "oilzsb".Contains(cells[i].Letter);
            far &= "oilzsbeagtq".Contains(cells[i].Letter);
        }
        if (before && after) return plain || (!alone && (size == 1 ? far : near));
        return plain && ((after && cells[at].Start) || (before && cells[at + size - 1].End));
    }
}
