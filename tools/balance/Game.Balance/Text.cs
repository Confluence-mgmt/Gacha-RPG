using System.Globalization;
using System.Text;

namespace Game.Balance;

/// <summary>Numbers and tables for people, the same on every machine.</summary>
public static class Text
{
    public static string Percent(double bp) => (bp / 100).ToString("0.#", CultureInfo.InvariantCulture) + "%";

    public static string Seconds(double ticks) => (ticks / 30).ToString("0", CultureInfo.InvariantCulture) + " s";

    public static string One(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    /// <summary>Columns under each other. The first one starts at the left, the others end at the right.</summary>
    public static string Table(string[] heads, IEnumerable<string[]> rows)
    {
        var all = rows.Prepend(heads).ToList();
        var widths = heads.Select((_, i) => all.Max(row => row[i].Length)).ToArray();
        var text = new StringBuilder();
        for (var r = 0; r < all.Count; r++)
        {
            text.Append("  ").AppendJoin("  ", all[r].Select((cell, i) => i == 0 ? cell.PadRight(widths[i]) : cell.PadLeft(widths[i]))).Append('\n');
            if (r == 0) text.Append("  ").AppendJoin("  ", widths.Select(w => new string('-', w))).Append('\n');
        }

        return text.ToString();
    }
}
