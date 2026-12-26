using Game.Config;
using Game.Contracts;
using Game.Server.Wallet;

namespace Game.Server.Shops;

/// <summary>What /config says about shops and events.</summary>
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

    /// <summary>Events with the mark "closed", each with its reason. Their shops and stages stay closed too.</summary>
    public IReadOnlyList<string> Closed { get; init; } = [];

    /// <summary>shop.json and events.json. The day and the week of a stock are those of the energy (ShopTimes).</summary>
    /// <exception cref="InvalidOperationException">The config is from before these files had rules.</exception>
    public static ShopContent From(GameConfig config)
    {
        var numbers = config.Shops ?? throw Before("shop.json");
        var rules = config.Events ?? throw Before("events.json");
        var events = config.Tables.GameEventTable.All.ToArray();
        var closed = events.Where(e => e.Closed != null).ToArray();
        return new()
        {
            Rules = new(numbers.MostAtOnce, MostHeld(config, numbers)),
            // The shop of an event that nobody can play is no shop for every day.
            Shops = [.. config.Tables.ShopRowTable.All.Where(row => !closed.Any(e => e.Shop == row.Id)).Select(row => new Shop(row.Id, [.. row.Lines.Select(LineOf)], TimeOf(row.OpensAt), TimeOf(row.ClosesAt)))],
            EventRules = new(TimeSpan.FromDays(rules.ShopDays), WalletItems.Gold, rules.UnitLevels, rules.UnitBosses, rules.UnitCopies),
            Events = [.. events.Except(closed).Select(PlanOf)],
            Stages = [.. config.Tables.StageTable.All.Select(stage => new StageFacts(stage.Id, stage.Energy, checked(stage.Energy * rules.GoldWorthPerEnergy), events.Any(e => e.Has(stage.Id))))],
            UnitLuck = numbers.UnitLuck,
            Closed = [.. closed.Select(e => $"{e.Id} ({e.Closed})")],
        };

        static InvalidOperationException Before(string file) => new($"{file} has no \"rules\": this version is from before them, and nobody can buy with it");
    }

    private static DateTimeOffset? TimeOf(string? text) => text == null ? null : Moment.Read(text);

    private static ShopLine LineOf(ShopRowLine line) => new(line.Id,
        [.. line.Gives.Select(gain => new ItemAmount(ItemOf(gain), gain.Count))],
        [.. line.Price.Select(cost => new ItemAmount(cost.Id, cost.Count))],
        line.Stock is { } stock ? new(stock.Count, Enum.Parse<StockPer>(stock.Per.ToString())) : null);

    private static string ItemOf(Reward gain) => gain.Kind switch
    {
        RewardKind.UnitPlaces => ShopsItems.UnitPlaces,
        RewardKind.ItemPlaces => ShopsItems.ItemPlaces,
        _ => gain.Id ?? throw new InvalidOperationException($"shop.json gives {gain.Kind} without an id"),
    };

    private static EventPlan PlanOf(GameEvent e)
    {
        return new(e.Id, Enum.Parse<EventTemplate>(Need(e.Template, "template").ToString()), Moment.Read(Text(e.StartsAt, "startsAt")), Moment.Read(Text(e.EndsAt, "endsAt")),
            Text(e.Shop, "shop"), Text(e.Currency, "currency"), Need(e.LeftoverGold, "leftoverGold"),
            [.. e.Stages.Select(own => new EventStage(own.Stage, Need(own.Currency, "currency of a stage"), own.CoopBoss))], e.CurrencyPerEnergy ?? 0, e.Unit);

        T Need<T>(T? value, string key) where T : struct => value ?? throw Missing(key);
        string Text(string? value, string key) => value ?? throw Missing(key);
        InvalidOperationException Missing(string key) => new($"events.json, {e.Id}: {key} is missing");
    }

    /// <summary>Of each currency and material the "limit" in shop.json or growth.json. What an event counts goes away with it and has none.</summary>
    private static Dictionary<string, long> MostHeld(GameConfig config, ShopNumbers numbers)
    {
        var most = new Dictionary<string, long>(StringComparer.Ordinal) { [ShopsItems.UnitPlaces] = numbers.MostUnitPlaces, [ShopsItems.ItemPlaces] = numbers.MostItemPlaces };
        foreach (var currency in config.Tables.CurrencyTable.All)
            if (currency.Kind != CurrencyKind.Event && currency.Limit is { } limit) most.Add(currency.Id, limit);
        foreach (var material in config.Tables.MaterialTable.All)
            if (material.Limit is { } limit) most.Add(material.Id, limit);
        return most;
    }
}

/// <summary>Where the shops and events of any config come from.</summary>
public sealed record ShopContentOf(Func<GameConfig, ShopContent> Config);
