namespace Game.Balance;

/// <summary>
/// What a number of fights says about the game itself. The table shows the average of these fights; the truth lies between Low and High.
/// A limit is broken only when all of that is on the wrong side, so other seeds do not turn a good game red.
/// </summary>
/// <param name="Low">The least it can be.</param>
/// <param name="High">The most it can be.</param>
public readonly record struct Interval(double Low, double High)
{
    /// <summary>For the tool: 95 of 100 such intervals hold the truth.</summary>
    public const double Usual = 1.96;

    /// <summary>The interval of Wilson for "so many of n", in basis points. It stays right near 0% and 100%, where the simple one does not.</summary>
    public static Interval OfWins(int wins, int n, double z)
    {
        double share = (double)wins / n, square = z * z / n;
        double middle = (share + square / 2) / (1 + square);
        var half = z / (1 + square) * Math.Sqrt(share * (1 - share) / n + square / (4 * n));
        return new(10_000 * (middle - half), 10_000 * (middle + half));
    }

    /// <summary>For an average.</summary>
    public static Interval OfAverage(IReadOnlyList<double> values, double z)
    {
        if (values.Count == 0) return new(0, 0);
        var average = values.Average();
        // One value alone says nothing about how far they spread.
        if (values.Count == 1) return new(double.NegativeInfinity, double.PositiveInfinity);
        var half = z * Math.Sqrt(values.Sum(v => (v - average) * (v - average)) / (values.Count - 1) / values.Count);
        return new(average - half, average + half);
    }
}
