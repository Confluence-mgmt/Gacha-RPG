using Game.Server.Shops;
using static Game.Server.Tests.Shops.ShopSamples;

namespace Game.Server.Tests.Shops;

public sealed class EventRulesTests
{
    /// <summary>Both templates again with other names, lengths and amounts: records only, no code.</summary>
    [Fact]
    public void OnlyConfig()
    {
        var rules = new EventRules(TimeSpan.FromHours(50), "money", 2, 0, 11);
        StageFacts[] stages = [new("l1", 3, 90, EventOnly: true), new("l2", 4, 80, EventOnly: true), new("any", 7, 700)];
        EventPlan unit = new("e1", EventTemplate.Unit, Noon, Noon.AddHours(5), "shop1", "t1", 9, [new("l1", 10), new("l2", 8)], Unit: "u9");
        EventPlan collect = new("e2", EventTemplate.Collection, Noon.AddHours(1), Noon.AddDays(3), "shop2", "t2", 6, [], CurrencyPerEnergy: 3);
        var events = new EventBook(rules, [unit, collect], stages, Noon);
        var book = new ShopBook(Rules,
            [
                new("shop1", [new("copies", [new("u9", 4)], [new("t1", 2)], new(3, StockPer.Event))]),
                new("shop2", [new("money", [new("money", 13)], [new("t2", 2)])]),
            ], events);

        Assert.Equal([new("e1", new("t1", 10))], events.Enter("l1", Noon).Earns);
        Assert.Equal([new("e1", new("t1", 8)), new("e2", new("t2", 12))], events.Enter("l2", Noon.AddHours(1)).Earns);
        Assert.Equal([new("e2", new("t2", 21))], events.Enter("any", Noon.AddHours(1)).Earns);
        Assert.Equal([new("u9", 12)], book.Buy("shop1", "copies", 3, Noon.AddHours(55) - Tick).Change!.Gives);
        Assert.Equal(ShopRefusal.Closed, book.Show("shop1", [], Rich, Time(Noon.AddHours(55)))!.Refused);
        Assert.Equal([new("e1", new("t1", 7), new("money", 63))], book.TurnLeftovers(Has(("t1", 7), ("t2", 1)), Noon.AddHours(55)));
        Assert.Equal([new("e2", new("t2", 5), new("money", 30))], book.TurnLeftovers(Has(("t2", 5)), Noon.AddDays(3).AddHours(50)));
    }

    /// <summary>Ruling R57: what was not paid counts for the first win only. Never more than the stage costs.</summary>
    [Fact]
    public void WhatWasReallyPaid()
    {
        var events = new EventBook(new(TimeSpan.FromHours(50), "money", 1, 0, 11),
            [
                new("e1", EventTemplate.Unit, Noon, Noon.AddHours(5), "shop1", "t1", 9, [new("own", 10)], Unit: "u9"),
                new("e2", EventTemplate.Collection, Noon, Noon.AddDays(3), "shop2", "t2", 6, [], CurrencyPerEnergy: 3),
            ], [new("own", 4, 80, EventOnly: true), new("any", 7, 700), new("nothing", 0, 700)], Noon);

        Assert.Equal([new("e1", new("t1", 10), true), new("e2", new("t2", 12), true)], events.Enter("own", Noon, 0).Earns);
        Assert.Equal([new("e2", new("t2", 21), true)], events.Enter("any", Noon, 0).Earns);
        Assert.Equal([new("e2", new("t2", 6)), new("e2", new("t2", 15), true)], events.Enter("any", Noon, 2).Earns);
        foreach (var paid in new int?[] { null, 7, 8 }) Assert.Equal([new("e2", new("t2", 21))], events.Enter("any", Noon, paid).Earns);
        Assert.Equal([new("e1", new("t1", 10)), new("e2", new("t2", 12))], events.Enter("own", Noon, 4).Earns);
        Assert.Empty(events.Enter("nothing", Noon, 0).Earns);
    }

    [Fact]
    public void Edges()
    {
        var (events, book) = (Events(Kaeda, Snow), Everything());
        var stays = TimeSpan.FromDays(7);
        foreach (var (plan, stage, earned) in new[] { (Kaeda, "kaeda_3", 7), (Snow, "farm", 20) })
        {
            ItemAmount earning = new(plan.Currency, earned);
            Assert.DoesNotContain(earning, Earned(plan.Start - Tick));
            Assert.Contains(earning, Earned(plan.Start));
            Assert.Contains(earning, Earned(plan.End - Tick)); // however long the battle then takes
            Assert.DoesNotContain(earning, Earned(plan.End));

            Assert.Equal([ShopRefusal.NotOpenYet, null, null, null, ShopRefusal.Closed],
                new[] { plan.Start - Tick, plan.Start, plan.End, plan.End + stays - Tick, plan.End + stays }.Select(now => book.Show(plan.Shop, [], Rich, Time(now))!.Refused));
            var page = book.Show(plan.Shop, [], Rich, Time(plan.End))!;
            Assert.Equal((plan.Start, plan.End + stays), (page.Opens, page.Closes));

            // Not one moment in which it can be spent and is turned, and none with neither.
            var held = Has((plan.Currency, 3));
            Assert.Empty(book.TurnLeftovers(held, plan.End + stays - Tick));
            var turned = Assert.Single(book.TurnLeftovers(held, plan.End + stays));
            Assert.Equal(new(plan.Id, new(plan.Currency, 3), new("gold", 3 * plan.LeftoverGold)), turned);

            Assert.Equal([false, true, true, false, false],
                new[] { plan.Start - Tick, plan.Start, plan.End - Tick, plan.End, plan.End + stays }.Select(now => events.Pages(now).Any(shown => shown.Event.Id == plan.Id && shown.Earning)));
            Assert.Equal([false, true, true, false],
                new[] { plan.Start - Tick, plan.Start, plan.End + stays - Tick, plan.End + stays }.Select(now => events.Pages(now).Any(shown => shown.Event.Id == plan.Id && shown.ShopCloses == plan.End + stays)));

            IEnumerable<ItemAmount> Earned(DateTimeOffset now) => events.Enter(stage, now).Earns.Select(earning => earning.Gives);
        }
    }

    [Fact]
    public void StagesOfAnEventAreShutOutsideOfIt()
    {
        var events = Events(Kaeda);
        var early = events.Enter("kaeda_1", Kaeda.Start - Tick);
        Assert.Equal((EventRefusal.NotStarted, Kaeda.Start), (early.Refused, early.Starts));
        Assert.Null(events.Enter("kaeda_1", Kaeda.Start).Refused);
        var late = events.Enter("kaeda_1", Kaeda.End);
        Assert.Equal((EventRefusal.Over, null), (late.Refused, late.Starts));
        Assert.Equal(EventRefusal.UnknownStage, events.Enter("nowhere", Noon).Refused);
        Assert.Equal(EventRefusal.UnknownStage, events.Enter(null!, Noon).Refused);
        // Any other stage is open, event or not. One without energy gives no currency.
        var farm = events.Enter("farm", Noon);
        Assert.Equal((null, 0), (farm.Refused, farm.Earns.Count));
        Assert.Empty(Events(Snow).Enter("tutorial", Noon).Earns);

        // The same stages again a month later, as a new event.
        var again = Kaeda with { Id = "again", Start = Kaeda.Start.AddDays(30), End = Kaeda.End.AddDays(30), Shop = "again_shop", Currency = "again_token" };
        var later = again with { Id = "later", Start = Kaeda.Start.AddDays(60), End = Kaeda.End.AddDays(60), Shop = "later_shop", Currency = "later_token" };
        var between = Events(Kaeda, later, again).Enter("kaeda_1", Kaeda.End);
        Assert.Equal((EventRefusal.NotStarted, again.Start), (between.Refused, between.Starts));
        Assert.Equal([new("again", new("again_token", 5))], Events(Kaeda, later, again).Enter("kaeda_1", again.Start).Earns);
    }

    [Fact]
    public void TwoAtOnce()
    {
        var (events, book) = (Events(Kaeda, Snow), Everything());
        Assert.Equal([new("kaeda_farm", new("kaeda_token", 30)), new("snow", new("snowflake", 40))], events.Enter("kaeda_boss", Noon).Earns);
        Assert.Equal([new("snow", new("snowflake", 10))], events.Enter("story_1", Noon).Earns);
        Assert.Equal([new("kaeda_token", 100)], book.Buy("kaeda_shop", "kaeda_copy", 1, Noon, Has(("snowflake", 1_000))).Missing);

        // One is closed, the other not yet: only the currency of the first turns.
        Func<string, long> both = Has(("kaeda_token", 4), ("snowflake", 6));
        Assert.Equal(["kaeda_farm"], book.TurnLeftovers(both, At("2027-01-26T04:00Z")).Select(turned => turned.Event));
        Assert.Equal([new("kaeda_token", 4), new("snowflake", 6)], book.TurnLeftovers(both, At("2027-01-27T10:30Z")).Select(turned => turned.Takes));

        // The same currency would mix, also when one is long over.
        var twin = Snow with { Id = "twin", Shop = "twin_shop", Start = Snow.Start.AddYears(1), End = Snow.End.AddYears(1) };
        Assert.Contains("two events have the same currency", WhyNot(() => Events(Snow, twin)));
        // And no other shop takes or gives it.
        ShopLine takes = new("x", [new("soul", 1)], [new("snowflake", 1)]);
        ShopLine gives = new("x", [new("snowflake", 1)], [new("medal", 1)]);
        foreach (var line in new[] { takes, gives })
        {
            Assert.Contains("shop other: snowflake belongs to another shop's event", WhyNot(() => new ShopBook(Rules, [SnowShop, new("other", [line])], Events(Snow))));
            Assert.Contains("shop kaeda_shop: snowflake belongs to another shop's event",
                WhyNot(() => new ShopBook(Rules, [SnowShop, KaedaShop with { Lines = [.. KaedaShop.Lines, line] }], Events(Kaeda, Snow))));
        }
    }

    [Fact]
    public void LeftoversTurnOnce()
    {
        var book = Everything();
        var after = At("2027-02-20T00:00Z");
        var wallet = new Dictionary<string, long> { ["snowflake"] = 7, ["kaeda_token"] = 2, ["gold"] = 1 };
        Assert.Equal(2, Turn().Count);
        Assert.Equal((0, 0, 1 + 140 + 20), (wallet["snowflake"], wallet["kaeda_token"], wallet["gold"]));
        Assert.Empty(Turn());
        // Something came late, for example out of a letter: it does not vanish either.
        wallet["snowflake"] = 1;
        Assert.Equal([new("snow", new("snowflake", 1), new("gold", 20))], Turn());
        Assert.Equal(181, wallet["gold"]);

        IReadOnlyList<Leftover> Turn()
        {
            var turned = book.TurnLeftovers(item => wallet.GetValueOrDefault(item), after);
            foreach (var (_, takes, gives) in turned)
            {
                wallet[takes.Item] -= takes.Count;
                wallet[gives.Item] += gives.Count;
            }
            return turned;
        }
    }

    [Fact]
    public void LeftoversThatDoNotFitStay()
    {
        var after = At("2027-02-20T00:00Z");
        var small = new ShopBook(new(100, new Dictionary<string, long> { ["gold"] = 1_000 }), [KaedaShop, SnowShop], Events(Kaeda, Snow));
        // Room for 65: 5 tokens at 10 leave 15, not enough for one snowflake at 20. Then room for 95.
        Assert.Equal([new("kaeda_farm", new("kaeda_token", 5), new("gold", 50))], small.TurnLeftovers(Has(("gold", 935), ("kaeda_token", 5), ("snowflake", 9)), after));
        Assert.Equal([new("kaeda_farm", new("kaeda_token", 5), new("gold", 50)), new("snow", new("snowflake", 2), new("gold", 40))],
            small.TurnLeftovers(Has(("gold", 905), ("kaeda_token", 5), ("snowflake", 9)), after));
        Assert.Empty(small.TurnLeftovers(Has(("gold", 1_050), ("kaeda_token", 5)), after)); // over a limit that was lowered
        // The most that can be counted.
        var much = Assert.Single(Everything().TurnLeftovers(Has(("snowflake", long.MaxValue)), after));
        Assert.Equal((long.MaxValue / 20, long.MaxValue / 20 * 20), (much.Takes.Count, much.Gives.Count));
    }

    [Fact]
    public void AnEventMayChangeWhileItRuns()
    {
        var now = At("2027-01-15T00:00Z");
        Assert.Null(Change(Snow, Snow, now));
        Assert.Null(Change(Snow, Snow with { End = Snow.End.AddDays(9) }, now));
        // An end that players have seen never moves earlier (ruling R52), not even by one tick.
        const string seen = "event snow: players have seen its end, which may only move later";
        Assert.Contains(seen, Change(Snow, Snow with { End = Snow.End - Tick }, Snow.Start));
        Assert.Null(Change(Snow, Snow with { End = Snow.End - Tick }, Snow.Start - Tick));
        Assert.Contains(seen, Change(Snow, Snow with { End = now }, now));
        Assert.Contains(seen, Change(Snow, Snow with { End = now - Tick }, now));
        Assert.Null(Change(Snow, Snow with { LeftoverGold = 21, CurrencyPerEnergy = 1 }, now));
        Assert.Contains("event snow: what is left over would be worth less", Change(Snow, Snow with { LeftoverGold = 19 }, now));

        const string fixedNow = "event snow: it has begun, only its end, stages and amounts may change";
        Assert.Contains(fixedNow, Change(Snow, Snow with { Start = Snow.Start.AddDays(1) }, now));
        Assert.Contains(fixedNow, Change(Snow, Snow with { Currency = "ice" }, now));
        Assert.Contains(fixedNow, Change(Snow, Snow with { Shop = "ice_shop" }, now));
        Assert.Contains(fixedNow, Change(Snow, Kaeda with { Id = "snow", Start = Snow.Start, End = Snow.End, Shop = Snow.Shop, Currency = Snow.Currency, LeftoverGold = 20 }, now));
        Assert.Contains("event kaeda_farm: it has begun, only", Change(Kaeda, Kaeda with { Unit = "unit_other" }, now));
        Assert.Contains("event snow: it has begun and is gone", Change(Snow, null, Snow.Start));
        Assert.Contains("event snow: it has begun and is gone", Change(Snow, null, now.AddYears(3)));

        // Before its first moment nobody saw it: everything may change.
        Assert.Null(Change(Snow, null, Snow.Start - Tick));
        Assert.Null(Change(Snow, Snow with { Currency = "ice", Start = Snow.Start.AddDays(2) }, Snow.Start - Tick));

        // Over, the shop still open: it may go on, but not have ended earlier. Closed: it stays closed.
        Assert.Null(Change(Snow, Snow with { End = Snow.End.AddDays(30) }, Snow.End));
        Assert.Contains(seen, Change(Snow, Snow with { End = Snow.End - Tick }, Snow.End.AddDays(1)));
        var closed = Snow.End.AddDays(7);
        Assert.Null(Change(Snow, Snow, closed));
        Assert.Contains("event snow: its shop is closed and would open again", Change(Snow, Snow with { End = Snow.End + Tick }, closed));

        // The days of the shop after the event are promised too.
        const string shop = "event snow: players have seen when its shop closes, which may only move later";
        Assert.Contains(shop, Change(Snow, Snow, Snow.End, days: 6));
        Assert.Contains(shop, Change(Snow, Snow with { End = Snow.End.AddDays(1) - Tick }, now, days: 6));
        Assert.Null(Change(Snow, Snow with { End = Snow.End.AddDays(1) }, Snow.End, days: 6));
        Assert.Contains(seen, Change(Snow, Snow with { End = now }, now, days: 30));
        Assert.Null(Change(Snow, Snow, now, days: 8));

        static string? Change(EventPlan old, EventPlan? plan, DateTimeOffset now, int days = 7)
        {
            var after = new EventBook(SevenDays with { ShopStaysOpen = TimeSpan.FromDays(days) }, plan == null ? [] : [plan], Stages, Noon);
            return Record.Exception(() => after.CheckFollows(Events(old), now))?.Message;
        }
    }

    /// <summary>Longer or shorter: what was bought still counts, and a battle keeps what it was promised when it began.</summary>
    [Fact]
    public void AChangedEndGivesNoSecondStock()
    {
        var bought = Everything().Buy("snow_shop", "snow_stone", 4, Noon).Change!.Bought;
        foreach (var days in new[] { -10, 200 })
        {
            var book = new ShopBook(Rules, [SnowShop], Events(Snow with { End = Snow.End.AddDays(days) }));
            var answer = book.Buy("snow_shop", "snow_stone", 1, Snow.End.AddDays(days + 7) - Tick, null, bought);
            Assert.Equal((ShopRefusal.SoldOut, null), (answer.Refused, answer.ComesBack));
        }
    }

    [Fact]
    public void AStockOfTheEventEndsWithIt()
    {
        var bought = new Bought("snow_week", new(2027, 1, 25), 1);
        var last = Everything().Buy("snow_shop", "snow_week", 1, At("2027-01-26T12:00Z"), null, bought);
        Assert.Equal((ShopRefusal.SoldOut, null), (last.Refused, last.ComesBack));
        Assert.Equal(At("2027-01-25T04:00Z"), Everything().Buy("snow_shop", "snow_week", 1, At("2027-01-24T12:00Z"), null, bought).ComesBack);
    }

    [Fact]
    public void BrokenEventsAreRefusedWhenLoading()
    {
        Is("the shop closes before the event ends", () => new EventBook(SevenDays with { ShopStaysOpen = -Tick }, [], [], Noon));
        Is("gold has no name", () => new EventBook(SevenDays with { Gold = "" }, [], [], Noon));
        foreach (var broken in new[] { SevenDays with { UnitLevels = 0 }, SevenDays with { UnitBosses = -1 }, SevenDays with { UnitCopies = 0 } })
            Is("the numbers of a unit event are too low", () => new EventBook(broken, [], [], Noon));
        foreach (var broken in new StageFacts[] { new(" ", 1, 1), new("x", -1, 1), new("x", 1, -1) })
            Is("a stage has no id or a number below 0", () => new EventBook(SevenDays, [], [broken], Noon));
        Is("a stage is there twice", () => new EventBook(SevenDays, [], [Stages[0], Stages[0]], Noon));

        foreach (var broken in new[] { Snow with { Shop = "" }, Snow with { Currency = " " } }) Is("event snow: a name is missing", () => Events(broken));
        Is("event : a name is missing", () => Events(Snow with { Id = "" }));
        Is("event snow: it ends before it starts", () => Events(Snow with { End = Snow.Start }));
        Is("event snow: gold is its currency", () => Events(Snow with { Currency = "gold" }));
        Is("event snow: what is left over would vanish", () => Events(Snow with { LeftoverGold = 0 }));
        Is("event snow: there is no such template", () => Events(Snow with { Template = (EventTemplate)7 }));
        Is("event snow: a collection event gives no currency", () => Events(Snow with { CurrencyPerEnergy = 0 }));
        Is("event snow: a collection event has no stages or unit of its own", () => Events(Snow with { Unit = "unit_kaeda" }));
        Is("event snow: a collection event has no stages or unit of its own", () => Events(Snow with { Stages = Kaeda.Stages }));

        Is("event kaeda_farm: a unit event without a unit", () => Events(Kaeda with { Unit = null }));
        Is("event kaeda_farm: a unit event gives currency only in its own stages", () => Events(Kaeda with { CurrencyPerEnergy = 1 }));
        Is("event kaeda_farm: it needs 4 levels", () => Events(Kaeda with { Stages = [.. Kaeda.Stages.Skip(1)] }));
        Is("event kaeda_farm: it needs 1 co-op bosses", () => Events(Kaeda with { Stages = [.. Kaeda.Stages.SkipLast(1)] }));
        Is("event kaeda_farm: a stage gives no currency", () => Events(Kaeda with { Stages = [new("kaeda_1", 0), .. Kaeda.Stages.Skip(1)] }));
        Is("event kaeda_farm: stage nowhere is not there", () => Events(Kaeda with { Stages = [new("nowhere", 1), .. Kaeda.Stages.Skip(1)] }));
        Is("event kaeda_farm: it has a stage twice", () => Events(Kaeda with { Stages = [Kaeda.Stages[1], .. Kaeda.Stages.Skip(1)] }));

        Is("an event is there twice", () => Events(Snow, Snow with { Shop = "b", Currency = "b" }));
        Is("two events have the same shop", () => Events(Snow, Snow with { Id = "b", Currency = "b" }));
        Is("two events have the same currency", () => Events(Snow, Snow with { Id = "b", Shop = "b" }));

        Is("event snow: its shop is not there", () => new ShopBook(Rules, [Medals], Events(Snow)));
        Is("shop snow_shop: the event says when it is open", () => new ShopBook(Rules, [SnowShop with { Opens = Noon }], Events(Snow)));
        Is("shop snow_shop: the event says when it is open", () => new ShopBook(Rules, [SnowShop with { Closes = Noon }], Events(Snow)));
        var copy = KaedaShop.Lines[0];
        Is("event kaeda_farm: its shop has 5 copies of the unit, full Limit Break needs 6", () => Copies(copy with { Stock = new(5, StockPer.Event) }));
        Copies(copy with { Stock = null });
        Copies(copy with { Stock = new(3, StockPer.Ever), Gives = [new("unit_kaeda", 2)] });

        static void Copies(ShopLine line) => _ = new ShopBook(Rules, [KaedaShop with { Lines = [line] }], Events(Kaeda));
        static void Is(string reason, Action load) => Assert.StartsWith(reason + " (", WhyNot(load));
    }
}
