using System.Numerics;

namespace Game.Server.Shops;

/// <summary>
/// Finds a chain of purchases that ends with more of an item than it began with. The usual way to find arbitrage: a longest
/// path that still grows after as many rounds as there are items lies on a loop (Bellman-Ford; Cormen et al., Introduction to
/// Algorithms, problem "Arbitrage"). With exact fractions instead of logarithms, so a loop that gives back exactly
/// what it took is told from one that gives a little more.
/// </summary>
internal static class ShopLoops
{
    /// <summary>
    /// For bundles it is careful: each part counts as if all parts were worth as much as it. So it finds every loop, and with
    /// bundles it may also refuse one that is only nearly a loop.
    /// </summary>
    /// <returns>The items of the loop in order, or null.</returns>
    public static IReadOnlyList<string>? Find(IEnumerable<(IReadOnlyList<ItemAmount> Price, IReadOnlyList<ItemAmount> Gives)> trades)
    {
        Step[] steps =
        [
            .. from trade in trades
               from cost in trade.Price
               from gain in trade.Gives
               select new Step(cost.Item, gain.Item, new BigInteger(gain.Count) * trade.Gives.Count, cost.Count),
        ];
        string[] items = [.. steps.SelectMany(step => new[] { step.From, step.To }).Distinct(StringComparer.Ordinal)];
        var best = items.ToDictionary(item => item, _ => (Up: BigInteger.One, Down: BigInteger.One), StringComparer.Ordinal);
        var from = new Dictionary<string, string>(StringComparer.Ordinal);
        for (var round = 0; round < items.Length; round++)
        {
            var next = new Dictionary<string, (BigInteger Up, BigInteger Down)>(best, StringComparer.Ordinal);
            string? grew = null;
            foreach (var step in steps)
            {
                var (up, down) = (best[step.From].Up * step.Up, best[step.From].Down * step.Down);
                if (up * next[step.To].Down <= next[step.To].Up * down) continue;
                next[step.To] = (up, down);
                from[step.To] = step.From;
                grew = step.To;
            }
            if (grew == null) return null;
            best = next;
            if (round == items.Length - 1) return LoopBefore(grew, from, items.Length);
        }
        return null;
    }

    private static List<string> LoopBefore(string item, Dictionary<string, string> from, int items)
    {
        for (var i = 0; i < items; i++) item = from[item]; // now surely inside the loop
        var loop = new List<string> { item };
        for (var at = from[item]; at != item; at = from[at]) loop.Add(at);
        loop.Add(item);
        loop.Reverse();
        return loop;
    }

    private readonly record struct Step(string From, string To, BigInteger Up, BigInteger Down);
}
