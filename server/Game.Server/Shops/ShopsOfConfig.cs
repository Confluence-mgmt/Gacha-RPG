using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Wallet;

namespace Game.Server.Shops;

/// <summary>The shops and events of one config, proved to fit it: all that a line gives can be given, all that it costs can be paid.</summary>
public sealed class ShopsOfConfig
{
    private readonly GameConfig config;
    private readonly ShopContent content;
    private readonly BoxRules box;
    private readonly HashSet<string> openStages = [];

    /// <exception cref="ArgumentException">Something does not fit together. The message says what.</exception>
    public ShopsOfConfig(ShopContent content, GameConfig config, DateTimeOffset now)
    {
        (this.content, this.config, box) = (content, config, BoxRules.From(config));
        Events = new(content.EventRules, content.Events, content.Stages, now);
        Shops = new(content.Rules, content.Shops, Events,
            config.Tables.UnitTable.All.ToDictionary(unit => unit.Id, unit => new ItemAmount(box.DupeToken, LineOf(unit).Tokens), StringComparer.Ordinal),
            SalesOf(content, config));

        Need(content.UnitLuck >= 0, "a unit begins with less than no Luck");
        Need(WalletItems.IsKnown(config, content.EventRules.Gold), $"no currency or material \"{content.EventRules.Gold}\" for what is left over");
        foreach (var item in content.Rules.MostHeld.Keys)
            Need(IsPlace(item) || WalletItems.IsKnown(config, item), $"a limit for {item}, but only what is counted can have one");
        foreach (var plan in content.Events)
        {
            Need(WalletItems.IsKnown(config, plan.Currency), $"event {plan.Id}: no currency \"{plan.Currency}\" in the config");
            Need(plan.Unit == null || now >= plan.End || config.Tables.UnitTable.TryFindById(plan.Unit, out _), $"event {plan.Id}: no unit \"{plan.Unit}\" in the config");
        }
        foreach (var line in Shops.Shops.Where(shop => !(shop.Closes <= now)).SelectMany(shop => shop.Lines))
        {
            foreach (var (item, _) in line.Price) Need(WalletItems.IsKnown(config, item), $"line {line.Id}: it costs \"{item}\", which is no currency or material");
            foreach (var (item, _) in line.Gives)
            {
                bool[] kinds = [IsPlace(item), WalletItems.IsKnown(config, item), IsUnit(item), IsPiece(item)];
                Need(kinds.Count(kind => kind) == 1, $"line {line.Id}: it gives \"{item}\", which must be one of a currency, a material, a unit, a piece of equipment or a place in the box, and only one");
                Need(!IsPlace(item) || content.Rules.MostHeld.GetValueOrDefault(item, long.MaxValue) <= MostPlaces, $"line {line.Id}: {item} without a limit of at most {MostPlaces}");
            }
            // Else the box would refuse what the page offers.
            var most = Math.Min(content.Rules.MostAtOnce, line.Stock?.Count ?? int.MaxValue);
            Need(line.Gives.All(gain => gain.Count * most <= int.MaxValue), $"line {line.Id}: one purchase can give more than {int.MaxValue} of something");
            Need(line.Gives.Where(gain => IsUnit(gain.Item) || IsPiece(gain.Item)).Sum(gain => gain.Count) * most <= PlayerBox.MostThings,
                $"line {line.Id}: one purchase can give more than {PlayerBox.MostThings} units and pieces of equipment");
        }

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(content));
        }
    }

    /// <summary>What the player gets for one piece of each item. Without a price nobody can sell it.</summary>
    private static Dictionary<string, ItemAmount> SalesOf(ShopContent content, GameConfig config)
    {
        var gold = (config.Equipment?.Stars ?? []).Where(line => line.SellGold > 0).DistinctBy(line => line.Stars).ToDictionary(line => line.Stars, line => line.SellGold);
        return config.Tables.EquipmentTable.All.Where(item => gold.ContainsKey(item.Stars))
            .ToDictionary(item => item.Id, item => new ItemAmount(content.EventRules.Gold, gold[item.Stars]), StringComparer.Ordinal);
    }

    private ShopsOfConfig(ShopsOfConfig before, IEnumerable<string> openStages)
    {
        (content, config, box, Events, Shops) = (before.content, before.config, before.box, before.Events, before.Shops);
        this.openStages = [.. openStages];
    }

    /// <summary>
    /// For a newer config whose shops do not go live. Its new stages must not stay closed because of that: those that no event
    /// owns are open, and earn nothing. Those of an event stay unknown, as the event does.
    /// </summary>
    /// <param name="broken">What the newer config says. Null: that could not even be read.</param>
    internal ShopsOfConfig ButWithStagesOf(GameConfig newer, ShopContent? broken)
    {
        var owned = newer.Tables.GameEventTable.All.SelectMany(e => e.Stages).Select(own => own.Stage)
            .Concat(broken?.Events.SelectMany(plan => plan.Stages).Select(stage => stage.Stage) ?? [])
            .Concat(broken?.Stages.Where(stage => stage.EventOnly).Select(stage => stage.Id) ?? []).ToHashSet(StringComparer.Ordinal);
        return new(this, newer.Tables.StageTable.All.Select(stage => stage.Id).Concat(broken?.Stages.Select(stage => stage.Id) ?? []).Where(stage => !owned.Contains(stage)));
    }

    /// <summary>The events do not know this stage, but it is there and in no event.</summary>
    internal bool IsOpenWithoutEvents(string stage) => openStages.Contains(stage ?? "");

    /// <summary>A copy with so many breaks can take no more, so one more of the unit becomes tokens. Box/Placing.cs does the same.</summary>
    internal bool IsFull(string unit, int breaks) => config.Tables.UnitTable.TryFindById(unit, out var row) && breaks >= LineOf(row).LastBreak;

    private DuplicateLine LineOf(Unit unit) => box.Duplicates.Single(line => line.Type == unit.Tier);

    /// <summary>A limit of the machine: far from what the column can count.</summary>
    public const int MostPlaces = 1_000_000;

    public EventBook Events { get; }

    public ShopBook Shops { get; }

    /// <summary>What goes through the box. Places are not in it.</summary>
    internal Gift[] Gifts(IEnumerable<ItemAmount> gives) => [.. gives.Where(gain => !IsPlace(gain.Item)).SelectMany(gain =>
        IsUnit(gain.Item) ? Enumerable.Range(0, checked((int)gain.Count)).Select(_ => Gift.Unit(gain.Item, content.UnitLuck))
        : IsPiece(gain.Item) ? [Gift.Item(gain.Item, checked((int)gain.Count))]
        : (IEnumerable<Gift>)[Gift.Goods(gain.Item, gain.Count)])];

    private static bool IsPlace(string item) => item is ShopsItems.UnitPlaces or ShopsItems.ItemPlaces;

    private bool IsUnit(string item) => config.Tables.UnitTable.TryFindById(item, out _);

    private bool IsPiece(string item) => config.Tables.EquipmentTable.TryFindById(item, out _);
}
