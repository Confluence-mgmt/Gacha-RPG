using System.Numerics;

namespace Game.Server.Shops;

/// <param name="Name">For the message: the line, or what else trades one thing for another.</param>
internal sealed record Trade(string Name, IReadOnlyList<ItemAmount> Price, IReadOnlyList<ItemAmount> Gives)
{
    public long NetOf(string item) => Gives.Where(gain => gain.Item == item).Sum(gain => gain.Count) - Price.Where(cost => cost.Item == item).Sum(cost => cost.Count);
}

/// <summary>What a player can reach with many purchases one after the other. Every line counts as if it had no stock.</summary>
internal static class ShopLoops
{
    /// <summary>
    /// The trades of a loop that ends with more of something and less of nothing, or null. None is there exactly when every
    /// item can have a price above zero at which no trade gains (Stiemke 1915, in finance the theorem of no arbitrage).
    /// </summary>
    /// <returns>Only trades without which there would be no loop.</returns>
    public static IReadOnlyList<string>? Find(IEnumerable<Trade> trades)
    {
        if (AnyLoop(trades) is not { } loop) return null;
        for (var i = loop.Length - 1; i >= 0; i--)
        {
            Trade[] fewer = [.. loop.Where((_, at) => at != i)];
            if (AnyLoop(fewer) != null) loop = fewer;
        }
        return [.. loop.Select(trade => trade.Name)];
    }

    private static Trade[]? AnyLoop(IEnumerable<Trade> trades)
    {
        var usable = Usable(trades, []);
        string[] items = [.. usable.SelectMany(trade => trade.Price).Select(cost => cost.Item).Distinct(StringComparer.Ordinal)];
        var more = usable.Select(trade => (BigInteger)(trade.Gives.Sum(gain => gain.Count) - trade.Price.Sum(cost => cost.Count))).ToArray();
        // The player may begin with one of each item. What that brings has an end, or there is a loop and it goes on for ever.
        var most = Simplex.Maximize(more, [.. items.Select(item => (Needs(usable, item), BigInteger.One))]);
        return most.Endless ? [.. most.Used.Select(x => usable[x])] : null;
    }

    /// <summary>The most gold that one piece of a currency can become, and with which trades. Only without a loop.</summary>
    public static (BigInteger Gold, BigInteger For, IReadOnlyList<string> With) MostGold(IEnumerable<Trade> trades, string currency, string gold)
    {
        var usable = Usable(trades, [currency, gold]);
        string[] items = [.. usable.SelectMany(trade => trade.Price).Select(cost => cost.Item).Where(item => item != gold).Distinct(StringComparer.Ordinal)];
        var most = Simplex.Maximize(
            [.. usable.Select(trade => (BigInteger)trade.NetOf(gold))],
            [.. items.Select(item => (Needs(usable, item), item == currency ? BigInteger.One : BigInteger.Zero))]);
        if (most.Endless) throw new InvalidOperationException("there is a loop");
        return (most.Up, most.Down, [.. most.Used.Select(x => usable[x].Name)]);
    }

    private static BigInteger[] Needs(Trade[] trades, string item) => [.. trades.Select(trade => (BigInteger)(-trade.NetOf(item)))];

    /// <summary>Without the trades that cost something no other one gives. In a real game that leaves only a few.</summary>
    private static Trade[] Usable(IEnumerable<Trade> trades, string[] has)
    {
        Trade[] left = [.. trades];
        while (true)
        {
            var made = left.SelectMany(trade => trade.Gives).Select(gain => gain.Item).Concat(has).ToHashSet(StringComparer.Ordinal);
            Trade[] next = [.. left.Where(trade => trade.Price.All(cost => made.Contains(cost.Item)))];
            if (next.Length == left.Length) return left;
            left = next;
        }
    }
}
