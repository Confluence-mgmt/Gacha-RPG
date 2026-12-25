using Game.Contracts;

namespace Game.Server.Shops;

/// <summary>What the rules say, as the app reads it. It decides nothing.</summary>
internal static class ShopReplies
{
    public static ShopInfo Info(string shop, DateTimeOffset? closes) => new() { Id = shop, ClosesAtMs = Ms(closes) };

    public static ShopPageInfo Page(ShopPage page, int mostAtOnce, DateTimeOffset now) => new()
    {
        NowMs = now.ToUnixTimeMilliseconds(),
        Shop = Info(page.Id, page.Closes),
        Lines = [.. page.Lines.Select(Line)],
        MostAtOnce = mostAtOnce,
    };

    public static ShopLineInfo Line(ShownLine line) => new()
    {
        Id = line.Id,
        Seen = line.Mark,
        Gives = Counts(line.Gives),
        Price = Counts(line.Price),
        Stock = line.Stock?.Count ?? 0,
        StockEvery = line.Stock?.Per switch
        {
            null or StockPer.Day => StockEvery.Day,
            StockPer.Week => StockEvery.Week,
            StockPer.Month => StockEvery.Month,
            StockPer.Event => StockEvery.Event,
            StockPer.Ever => StockEvery.Ever,
            var other => throw new InvalidOperationException($"a new time for a stock: {other}"),
        },
        Left = line.Left ?? 0,
        NewStockAtMs = Ms(line.NewStock),
        Refused = line.One.Refused is { } reason ? CodeOf(reason) : null,
        Missing = Counts(line.One.Missing),
        Becomes = [.. line.Becomes.Select(unit => new BecomesInfo { Unit = unit.Unit, Gives = new() { Item = unit.Gives.Item, Count = unit.Gives.Count } })],
    };

    /// <summary>One that is not open yet is refused like one that does not exist, so that nobody finds out by guessing what is coming.</summary>
    public static string CodeOf(ShopRefusal reason) => reason switch
    {
        ShopRefusal.UnknownShop or ShopRefusal.NotOpenYet => ErrorCodes.NotFound,
        ShopRefusal.UnknownLine => ShopsErrorCodes.LineGone,
        ShopRefusal.Closed => ShopsErrorCodes.Closed,
        ShopRefusal.BadCount => ShopsErrorCodes.BadCount,
        ShopRefusal.TooManyAtOnce => ShopsErrorCodes.TooManyAtOnce,
        ShopRefusal.PriceChanged => ShopsErrorCodes.Changed,
        ShopRefusal.SoldOut => ShopsErrorCodes.SoldOut,
        ShopRefusal.NotEnoughLeft => ShopsErrorCodes.NotEnoughLeft,
        ShopRefusal.NoRoom => ShopsErrorCodes.NoRoom,
        ShopRefusal.NotEnough => WalletErrorCodes.NotEnough,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "a new reason"),
    };

    public static EventInfo Event(EventPage page, long held) => new()
    {
        Id = page.Event.Id,
        Kind = page.Event.Template switch
        {
            EventTemplate.Unit => EventKind.Unit,
            EventTemplate.Collection => EventKind.Collection,
            var other => throw new InvalidOperationException($"a new template: {other}"),
        },
        StartsAtMs = Ms(page.Event.Start),
        EndsAtMs = Ms(page.Event.End),
        ShopClosesAtMs = Ms(page.ShopCloses),
        Earning = page.Earning,
        Shop = page.Event.Shop,
        Currency = page.Event.Currency,
        Held = held,
        LeftoverGold = page.Event.LeftoverGold,
        CurrencyPerEnergy = page.Event.CurrencyPerEnergy,
        Unit = page.Event.Unit,
        Stages = [.. page.Event.Stages.Select(stage => new EventStageInfo { Stage = stage.Stage, Currency = stage.Currency, CoopBoss = stage.CoopBoss })],
    };

    public static ItemCount[] Counts(IEnumerable<ItemAmount> amounts) => [.. amounts.Select(amount => new ItemCount { Item = amount.Item, Count = amount.Count })];

    private static long Ms(DateTimeOffset? time) => time?.ToUnixTimeMilliseconds() ?? 0;
}
