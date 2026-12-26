using System.Runtime.CompilerServices;
using Game.Config;

namespace Game.Server.Selling;

/// <summary>What the config says about selling: the gold for an item, by its stars and by nothing else.</summary>
public sealed record SellingTerms(IReadOnlyDictionary<int, int> GoldByStars)
{
    private static readonly ConditionalWeakTable<GameConfig, SellingTerms> Known = [];

    /// <exception cref="InvalidOperationException">The config is from before its equipment had rules or a price.</exception>
    public static SellingTerms From(GameConfig config) => Known.GetValue(config, static config =>
    {
        var lines = config.Equipment?.Stars ?? throw new InvalidOperationException("equipment.json has no \"rules\", so no item has a price");
        if (lines.FirstOrDefault(line => line.SellGold < 1) is { } free) throw new InvalidOperationException($"equipment.json has no sellGold for {free.Stars} stars");
        // A number of stars that stands there twice is refused by ItemWorkshop at the start, and by the validator.
        return new(lines.DistinctBy(line => line.Stars).ToDictionary(line => line.Stars, line => line.SellGold));
    });

    public int GoldFor(int stars) =>
        GoldByStars.TryGetValue(stars, out var gold) ? gold : throw new InvalidOperationException($"equipment.json has no line for {stars} stars");
}
