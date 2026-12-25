using System.Numerics;

namespace Game.Server.Shops;

/// <summary>
/// The simplex method in whole numbers, so nothing is ever rounded. It begins with what seems to bring most, which is
/// fast but could run in circles. So after a number of steps Bland's rule takes over (New finite pivoting rules for the simplex
/// method, 1977): of all that could go in or out always the first one, and it surely ends. Each row may have a scale of its own
/// above 0 and is divided by what its numbers have in common, which keeps them short.
/// </summary>
internal static class Simplex
{
    private const int QuickStepsForEach = 10; // of rows and amounts together

    /// <param name="Endless">There is no most. Then Used names what can be raised together for ever.</param>
    /// <param name="Used">Which amounts are above 0.</param>
    public sealed record Result(bool Endless, BigInteger Up, BigInteger Down, int[] Used);

    /// <summary>The most of gain * x, where no x is below 0 and no row * x is above its limit.</summary>
    /// <param name="rows">No limit is below 0, so buying nothing is a start.</param>
    public static Result Maximize(BigInteger[] gain, IReadOnlyList<(BigInteger[] Parts, BigInteger Limit)> rows)
    {
        var (count, width) = (gain.Length, gain.Length + rows.Count);
        // Each row: the amounts, what is left of each limit, the limit, and the share of the sum that is looked for.
        var (limit, sum) = (width, width + 1);
        var table = new BigInteger[rows.Count + 1][];
        for (var i = 0; i < rows.Count; i++)
        {
            table[i] = new BigInteger[width + 2];
            rows[i].Parts.CopyTo(table[i], 0);
            (table[i][count + i], table[i][limit]) = (BigInteger.One, rows[i].Limit);
        }
        var goal = table[^1] = new BigInteger[width + 2];
        for (var x = 0; x < count; x++) goal[x] = -gain[x];
        goal[sum] = BigInteger.One;

        int[] holds = [.. Enumerable.Range(count, rows.Count)]; // which amount each row stands for
        for (var step = 0; ; step++)
        {
            var into = Array.FindIndex(goal, 0, width, part => part.Sign < 0);
            for (var x = into + 1; into >= 0 && step < QuickStepsForEach * width && x < width; x++)
                if (goal[x] < goal[into]) into = x;
            if (into < 0) return new(false, goal[limit], goal[sum], [.. holds.Where((x, i) => x < count && table[i][limit].Sign > 0).Order()]);
            var tightest = -1;
            for (var i = 0; i < rows.Count; i++)
            {
                if (table[i][into].Sign <= 0) continue;
                var order = tightest < 0 ? -1 : (table[i][limit] * table[tightest][into]).CompareTo(table[tightest][limit] * table[i][into]);
                if (order < 0 || (order == 0 && holds[i] < holds[tightest])) tightest = i;
            }
            if (tightest < 0) return new(true, 0, 1, [.. holds.Where((_, i) => table[i][into].Sign < 0).Append(into).Where(x => x < count).Order()]);

            holds[tightest] = into;
            for (var i = 0; i < table.Length; i++)
                if (i != tightest && !table[i][into].IsZero) TakeOut(table[i], table[tightest], into);
        }
    }

    private static void TakeOut(BigInteger[] row, BigInteger[] other, int at)
    {
        var common = BigInteger.GreatestCommonDivisor(row[at], other[at]);
        var (mine, theirs) = (other[at] / common, row[at] / common); // mine is above 0
        common = BigInteger.Zero;
        for (var i = 0; i < row.Length; i++)
        {
            if (!mine.IsOne && !row[i].IsZero) row[i] *= mine;
            if (!other[i].IsZero) row[i] -= theirs * other[i];
            if (!common.IsOne && !row[i].IsZero) common = BigInteger.GreatestCommonDivisor(common, row[i]);
        }
        if (common.IsOne || common.IsZero) return;
        for (var i = 0; i < row.Length; i++)
            if (!row[i].IsZero) row[i] /= common;
    }
}
