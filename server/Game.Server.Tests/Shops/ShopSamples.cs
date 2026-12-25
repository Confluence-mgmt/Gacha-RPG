using Game.Server.Shops;

namespace Game.Server.Tests.Shops;

/// <summary>Shops and events as the spec has them, until they are in /config, and a second set in which every number is another one.</summary>
internal static class ShopSamples
{
    /// <summary>A Thursday, 12:00 UTC. The game day began at 04:00, its week on Monday the 4th.</summary>
    public static DateTimeOffset Noon { get; } = At("2027-01-07T12:00Z");

    public static TimeSpan Tick { get; } = TimeSpan.FromMilliseconds(1);

    public static ShopRules Rules { get; } = new(100, new Dictionary<string, long> { ["box_space"] = 400 });

    public static EventRules SevenDays { get; } = new(TimeSpan.FromDays(7), "gold", 4, 1, 6);

    public static StageFacts[] Stages { get; } =
    [
        new("story_1", 5, 1_000), new("farm", 10, 3_000), new("tutorial", 0, 50),
        new("kaeda_1", 10, 2_000, EventOnly: true), new("kaeda_2", 10, 2_500, EventOnly: true), new("kaeda_3", 10, 3_000, EventOnly: true), new("kaeda_4", 10, 3_500, EventOnly: true), new("kaeda_boss", 20, 9_000, EventOnly: true),
    ];

    /// <summary>Two weeks from the 5th, shop until the 26th.</summary>
    public static EventPlan Kaeda { get; } = new(
        "kaeda_farm", EventTemplate.Unit, At("2027-01-05T04:00Z"), At("2027-01-19T04:00Z"), "kaeda_shop", "kaeda_token", 10,
        [new("kaeda_1", 5), new("kaeda_2", 6), new("kaeda_3", 7), new("kaeda_4", 8), new("kaeda_boss", 30, CoopBoss: true)], Unit: "unit_kaeda");

    /// <summary>Two weeks from the 6th, 10:30, shop until the 27th, 10:30.</summary>
    public static EventPlan Snow { get; } = new(
        "snow", EventTemplate.Collection, At("2027-01-06T10:30Z"), At("2027-01-20T10:30Z"), "snow_shop", "snowflake", 20, [], CurrencyPerEnergy: 2);

    public static Shop Medals { get; } = new("arena_shop",
    [
        new("medal_stone", [new("break_stone", 1)], [new("medal", 500)], new(2, StockPer.Week)),
        new("medal_souls", [new("soul", 10), new("gold", 700)], [new("medal", 40), new("mark", 3)], new(5, StockPer.Day)),
        new("medal_gold", [new("gold", 1_000)], [new("medal", 10)]),
        new("medal_month", [new("ticket", 1)], [new("medal", 900)], new(3, StockPer.Month)),
        new("medal_once", [new("frame", 1)], [new("medal", 50)], new(1, StockPer.Ever)),
    ]);

    public static Shop BoxSpace { get; } = new("space_shop", [new("space_5", [new("box_space", 5)], [new("crystals", 1)])]);

    public static Shop KaedaShop { get; } = new("kaeda_shop",
    [
        new("kaeda_copy", [new("unit_kaeda", 1)], [new("kaeda_token", 100)], new(6, StockPer.Event)),
        new("kaeda_souls", [new("soul", 1)], [new("kaeda_token", 20)], new(3, StockPer.Day)),
    ]);

    public static Shop SnowShop { get; } = new("snow_shop",
    [
        new("snow_stone", [new("break_stone", 1)], [new("snowflake", 300)], new(4, StockPer.Event)),
        new("snow_week", [new("soul", 5)], [new("snowflake", 30)], new(1, StockPer.Week)),
        new("snow_gold", [new("gold", 500)], [new("snowflake", 10)]),
    ]);

    public static Func<string, long> Rich { get; } = item => item is "box_space" ? 100 : 1_000_000;

    public static EventBook Events(params EventPlan[] plans) => new(SevenDays, plans, Stages, Noon);

    public static ShopBook Book(params Shop[] shops) => new(Rules, shops, Events());

    public static ShopBook Everything() => new(Rules, [Medals, BoxSpace, KaedaShop, SnowShop], Events(Kaeda, Snow));

    public static DateTimeOffset At(string text) => DateTimeOffset.Parse(text, System.Globalization.CultureInfo.InvariantCulture);

    public static Func<string, long> Has(params (string Item, long Count)[] items) => item => items.Where(has => has.Item == item).Sum(has => has.Count);

    /// <summary>Days from 04:00 UTC, weeks from Monday.</summary>
    public static ShopTime Time(DateTimeOffset now) => Time(now, 4, DayOfWeek.Monday);

    public static ShopTime Time(DateTimeOffset now, int hour, DayOfWeek first)
    {
        var day = new DateTimeOffset(now.UtcDateTime.AddHours(-hour).Date.AddHours(hour), TimeSpan.Zero);
        return new(now, day, day.AddDays(-((day.AddHours(-hour).DayOfWeek - first + 7) % 7)));
    }

    /// <summary>Takes the mark from the page, as the app does.</summary>
    public static ShopAnswer Buy(this ShopBook book, string shop, string line, int count, DateTimeOffset now, Func<string, long>? held = null, params Bought[] bought)
    {
        var mark = book.Show(shop, bought, held ?? Rich, Time(now))!.Lines.Single(shown => shown.Id == line).Mark;
        return book.Buy(new(shop, line, count, mark), bought, held ?? Rich, Time(now));
    }

    public static string WhyNot(Action load) => Assert.Throws<ArgumentException>(load).Message;
}
