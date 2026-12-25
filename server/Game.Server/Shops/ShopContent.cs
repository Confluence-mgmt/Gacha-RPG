using Game.Config;
using Game.Contracts;
using Game.Server.Wallet;

namespace Game.Server.Shops;

/// <summary>What /config will say about shops and events.</summary>
public sealed record ShopContent
{
    public required ShopRules Rules { get; init; }

    public required IReadOnlyList<Shop> Shops { get; init; }

    public required EventRules EventRules { get; init; }

    public required IReadOnlyList<EventPlan> Events { get; init; }

    /// <summary>All of the config.</summary>
    public required IReadOnlyList<StageFacts> Stages { get; init; }

    /// <summary>With this Luck a unit from a shop begins. One number and no roll, because the shop shows none.</summary>
    public required int UnitLuck { get; init; }

    /// <summary>Events of the config that nobody can run yet. They and their stages stay closed.</summary>
    public IReadOnlyList<string> Closed { get; init; } = [];

    /// <summary>
    /// The one place to change when the config has these (T-055). Seven days, four levels and a boss: spec 11.1 and 12.2. Six
    /// copies, the first one and five breaks: spec 7.4. The most at once, the places and the Luck are start values of ours.
    /// </summary>
    /// <exception cref="InvalidOperationException">The config has things to sell, which nobody reads yet.</exception>
    public static ShopContent From(GameConfig config)
    {
        if (config.Tables.ShopItemTable.Count > 0)
            throw new InvalidOperationException("shop.json has items, but the server does not read them yet: ShopContent.From, ticket T-055");
        var events = config.Tables.GameEventTable.All;
        return new()
        {
            Rules = new(100, MostHeld(config)),
            Shops = [],
            EventRules = new(TimeSpan.FromDays(7), WalletItems.Gold, UnitLevels: 4, UnitBosses: 1, UnitCopies: 6),
            Events = [],
            // Without its worth in gold a stage keeps every event that gives currency for energy from loading.
            Stages = [.. config.Tables.StageTable.All.Select(stage => new StageFacts(stage.Id, stage.Energy, GoldWorth: 0, events.Any(e => e.Stages.Contains(stage.Id, StringComparer.Ordinal))))],
            UnitLuck = 1,
            Closed = [.. events.Select(e => e.Id)],
        };
    }

    /// <summary>Of each currency and material the "limit" in shop.json or growth.json. What an event counts goes away with it and has none.</summary>
    private static Dictionary<string, long> MostHeld(GameConfig config)
    {
        var most = new Dictionary<string, long>(StringComparer.Ordinal) { [ShopsItems.UnitPlaces] = 1_000, [ShopsItems.ItemPlaces] = 1_000 };
        foreach (var currency in config.Tables.CurrencyTable.All)
            if (currency.Kind != CurrencyKind.Event && currency.Limit is { } limit) most.Add(currency.Id, limit);
        foreach (var material in config.Tables.MaterialTable.All)
            if (material.Limit is { } limit) most.Add(material.Id, limit);
        return most;
    }
}

/// <summary>Where the shops and events of any config come from.</summary>
public sealed record ShopContentOf(Func<GameConfig, ShopContent> Config);
