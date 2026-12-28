using Game.Config;

namespace Game.Server.Wallet;

/// <summary>So many of one item. Zero is allowed and does nothing, such as the price of a free stage.</summary>
/// <param name="Item">The id of a currency or a material in the config, or a constant of WalletItems.</param>
public readonly record struct Amount(string Item, long Count);

public static class WalletItems
{
    /// <summary>What prices and rewards say. The wallet counts them in the two below.</summary>
    public const string Crystals = "crystals";

    public const string Gold = "gold";

    internal const string CrystalsPaid = "crystals_paid";
    internal const string CrystalsFree = "crystals_free";

    /// <summary>Not a row of the wallet: the debt after a refund, which has a table of its own. Here it only travels with the others.</summary>
    internal const string CrystalsOwed = "crystals_owed";

    /// <summary>A name with a typing mistake must not become a new currency.</summary>
    internal static bool IsKnown(GameConfig config, string item) =>
        config.Tables.CurrencyTable.TryFindById(item, out _) || config.Tables.MaterialTable.TryFindById(item, out _);

    /// <summary>
    /// For logs and errors. A name may come from a phone, so it must not be able to write a line of its own or fill the log.
    /// </summary>
    internal static string ForText(string? item) => string.Concat((item ?? "").Take(64)
        .Select(c => char.IsAsciiLetterOrDigit(c) || c == '_' ? c.ToString() : $"\\u{(int)c:X4}"));

    /// <summary>Names that would end up in the same row of the wallet.</summary>
    internal static IEnumerable<string> Clashes(GameConfig config)
    {
        var currencies = config.Tables.CurrencyTable.All.Select(c => c.Id).ToArray();
        var materials = config.Tables.MaterialTable.All.Select(m => m.Id).ToArray();
        return currencies.Intersect(materials)
            .Concat(materials.Intersect([Crystals, Gold]))
            .Concat(currencies.Concat(materials).Intersect([CrystalsPaid, CrystalsFree, CrystalsOwed])).Distinct();
    }
}

/// <summary>Which row changes by how much. No database in here.</summary>
internal static class WalletRules
{
    /// <summary>What taking this does to each row: free crystals go before paid ones. Null when there is not enough.</summary>
    public static Amount[]? Take(IReadOnlyDictionary<string, long> has, IEnumerable<Amount> costs)
    {
        var lines = new List<Amount>();
        foreach (var (item, count) in Summed(costs))
        {
            if (item == WalletItems.Crystals)
            {
                var free = Math.Min(count, Has(WalletItems.CrystalsFree));
                lines.Add(new(WalletItems.CrystalsFree, -free));
                lines.Add(new(WalletItems.CrystalsPaid, free - count));
            }
            else
            {
                lines.Add(new(item, -count));
            }
        }
        lines.RemoveAll(line => line.Count == 0);
        return lines.TrueForAll(line => Has(line.Item) >= -line.Count) ? [.. lines] : null;

        long Has(string item) => has.GetValueOrDefault(item);
    }

    /// <summary>Crystals from play are free ones.</summary>
    public static Amount[] Give(IEnumerable<Amount> gains) =>
        [.. Summed(gains).Select(gain => gain.Item == WalletItems.Crystals ? gain with { Item = WalletItems.CrystalsFree } : gain)];

    /// <summary>One line for each item, or the second of two would be checked against a balance the first has already used.</summary>
    private static IEnumerable<Amount> Summed(IEnumerable<Amount> amounts) => amounts
        .Select(a => a.Count >= 0 ? a : throw new ArgumentOutOfRangeException(nameof(amounts), $"{WalletItems.ForText(a.Item)}: {a.Count} is below zero"))
        .GroupBy(a => a.Item, StringComparer.Ordinal)
        .Select(same => new Amount(same.Key, same.Sum(a => a.Count))) // Sum refuses to overflow
        .Where(a => a.Count > 0);
}
