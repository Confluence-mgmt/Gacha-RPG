namespace Game.Server.Drops;

/// <param name="ChanceBp">The unit of the config: 10,000 is always, 1 is 0.01%.</param>
/// <param name="Main">The item that a boss gives for sure after enough clears without it.</param>
public sealed record DropLine<T>(T Reward, int ChanceBp, bool Main = false);

/// <summary>What the player sees. It is only ever made by the table that rolls.</summary>
public sealed record ShownTable<T>(string Id, IReadOnlyList<ShownLine<T>> Lines);

/// <param name="Percent">For example "2.50", always with two places and a point.</param>
public sealed record ShownLine<T>(T Reward, int ChanceBp, string Percent, bool Main);

public static class DropTable
{
    /// <summary>All chances of a table together, as the validator of the config has it.</summary>
    public const int Whole = 10_000;

    public static bool Happens(Func<int, int> below, int chanceBp) => below(Whole) < chanceBp;

    /// <summary>For example "2.50".</summary>
    public static string Percent(int bp) => FormattableString.Invariant($"{bp / 100}.{bp % 100:00}");
}

/// <summary>
/// One roll gives one line. A table that can give nothing has a line for it, as in /config.
/// Random numbers come from outside, as "a number from 0 up to below the limit, each equally likely". The real source is
/// RandomNumberGenerator.GetInt32: cryptographic, and it draws again instead of taking a remainder, so no number is favoured.
/// </summary>
/// <typeparam name="T">What a reward is. The rules never look inside, so the Reward of the config fits as it is.</typeparam>
public sealed class DropTable<T>
{
    private readonly DropLine<T>[] lines;

    public DropTable(string id, IEnumerable<DropLine<T>> lines)
    {
        Id = id;
        this.lines = [.. lines];
        if (Array.Exists(this.lines, line => line.ChanceBp <= 0)) throw new ArgumentException($"{id}: a chance is not above 0", nameof(lines));
        var sum = this.lines.Sum(line => (long)line.ChanceBp);
        if (sum != DropTable.Whole) throw new ArgumentException($"{id}: the chances add up to {sum}, not {DropTable.Whole}", nameof(lines));
    }

    public string Id { get; }

    public bool HasMain => Array.Exists(lines, line => line.Main);

    public bool IsMain(T reward) => Array.Exists(lines, line => line.Main && EqualityComparer<T>.Default.Equals(line.Reward, reward));

    public DropLine<T> Roll(Func<int, int> below) => Pick(lines, DropTable.Whole, below);

    /// <summary>A roll among the main lines only. Several keep their share of each other.</summary>
    public DropLine<T> RollMain(Func<int, int> below)
    {
        var main = Array.FindAll(lines, line => line.Main);
        if (main.Length == 0) throw new InvalidOperationException($"{Id} has no main item");
        return Pick(main, main.Sum(line => line.ChanceBp), below);
    }

    public ShownTable<T> Show() =>
        new(Id, [.. lines.Select(line => new ShownLine<T>(line.Reward, line.ChanceBp, DropTable.Percent(line.ChanceBp), line.Main))]);

    private static DropLine<T> Pick(DropLine<T>[] from, int whole, Func<int, int> below)
    {
        var number = below(whole);
        ArgumentOutOfRangeException.ThrowIfNegative(number);
        foreach (var line in from)
        {
            if (number < line.ChanceBp) return line;
            number -= line.ChanceBp;
        }
        throw new ArgumentOutOfRangeException(nameof(below), "the source gave a number that is not below the limit");
    }
}
