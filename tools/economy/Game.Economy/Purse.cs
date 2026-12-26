using Game.Sim;

namespace Game.Economy;

/// <summary>What one player has a number of, and a book of where it came from and went. The wallet of the server is SQL, so this is ours: it refuses the same, a balance below zero.</summary>
public sealed class Purse(int months)
{
    public const string Bought = "bought for money";

    private readonly Dictionary<string, long> _held = new(StringComparer.Ordinal);
    private readonly Dictionary<(string Item, string Why), long[]> _in = [], _out = [];

    /// <summary>Counted from 0.</summary>
    public int Month { get; set; }

    public long Held(string item) => _held.GetValueOrDefault(item);

    public void Get(string item, long count, string from)
    {
        if (count == 0) return;
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        _held[item] = Held(item) + count;
        Book(_in, item, from)[Month] += count;
    }

    public void Pay(string item, long count, string what)
    {
        if (count == 0) return;
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        var left = Held(item) - count;
        if (left < 0) throw new InvalidOperationException($"{what} costs {count} {item}, and there are only {Held(item)}: a rule said yes that should have said no");
        _held[item] = left;
        Book(_out, item, what)[Month] += count;
    }

    public long Came(string item, int month) => Sum(_in, item, month);

    public long Went(string item, int month) => Sum(_out, item, month);

    /// <summary>For each source, in one month.</summary>
    public IEnumerable<(string From, long Count)> Sources(string item, int month) => _in.Where(line => line.Key.Item == item && line.Value[month] > 0).Select(line => (line.Key.Why, line.Value[month]));

    public long Spent(string item, string what, int month) => _out.TryGetValue((item, what), out var line) ? line[month] : 0;

    public IEnumerable<string> Items => _held.Keys;

    private long[] Book(Dictionary<(string, string), long[]> book, string item, string why)
    {
        if (!book.TryGetValue((item, why), out var line)) book[(item, why)] = line = new long[months];
        return line;
    }

    private static long Sum(Dictionary<(string Item, string Why), long[]> book, string item, int month) => book.Where(line => line.Key.Item == item).Sum(line => line.Value[month]);
}

/// <summary>The dice of one player, so that nobody's luck hangs on who is played first. The generator is that of the fights (Pcg32).</summary>
public sealed class Dice(ulong seed, ulong player)
{
    private Pcg32 _numbers = new(seed, player);

    /// <summary>From 0 to one less: what the server wants of its dice.</summary>
    public int Below(int end) => _numbers.NextBelow(end);

    public bool Percent(int chance) => Below(100) < chance;

    public Guid Id()
    {
        Span<byte> bytes = stackalloc byte[16];
        for (var i = 0; i < bytes.Length; i++) bytes[i] = (byte)Below(256);
        return new(bytes);
    }
}
