using Game.Server.Shops;
using static Game.Server.Tests.Shops.ShopSamples;

namespace Game.Server.Tests.Shops;

public sealed class ShopRulesTests
{
    [Fact]
    public void OneShopForAll()
    {
        var book = Everything();
        Assert.Equal([new("medal", 80), new("mark", 6)], book.Buy("arena_shop", "medal_souls", 2, Noon).Change!.Costs);
        Assert.Equal([new("soul", 20), new("gold", 1_400)], book.Buy("arena_shop", "medal_souls", 2, Noon).Change!.Gives);
        Assert.Equal([new("box_space", 15)], book.Buy("space_shop", "space_5", 3, Noon).Change!.Gives);
        Assert.Equal([new("crystals", 3)], book.Buy("space_shop", "space_5", 3, Noon).Change!.Costs);
        Assert.Equal([new("unit_kaeda", 6)], book.Buy("kaeda_shop", "kaeda_copy", 6, Noon).Change!.Gives);
        Assert.Equal([new("snowflake", 300)], book.Buy("snow_shop", "snow_stone", 1, Noon).Change!.Costs);

        var other = Book(new Shop("tokens", [new("a", [new("x", 13)], [new("y", 17)], new(9, StockPer.Day))]));
        var change = other.Buy("tokens", "a", 7, Noon, null, new Bought("a", new(2027, 1, 7), 1)).Change!;
        Assert.Equal([new("y", 119)], change.Costs);
        Assert.Equal([new("x", 91)], change.Gives);
        Assert.Equal(new Bought("a", new(2027, 1, 7), 7), change.Bought);
        Assert.Equal(1, change.Left);
    }

    [Fact]
    public void WithoutEndIsKeptToo()
    {
        var change = Everything().Buy("arena_shop", "medal_gold", 9, Noon).Change!;
        Assert.Null(change.Left);
        Assert.Equal(new Bought("medal_gold", new(2027, 1, 7), 9), change.Bought);
    }

    [Theory]
    [InlineData(StockPer.Day, "2027-01-07", "2027-01-06", "2027-01-08T04:00Z")]
    [InlineData(StockPer.Week, "2027-01-04", "2027-01-03", "2027-01-11T04:00Z")]
    [InlineData(StockPer.Month, "2027-01-01", "2026-12-31", "2027-02-01T04:00Z")]
    [InlineData(StockPer.Ever, "2020-01-01", null, null)]
    public void StockCountsItsOwnTime(StockPer per, string counts, string? tooOld, string? again)
    {
        var book = Book(Sells(new(5, per)));
        var row = new Bought("a", DateOnly.Parse(counts), 3);
        var part = book.Buy("s", "a", 3, Noon, null, row);
        Assert.Equal((ShopRefusal.NotEnoughLeft, 2L), (part.Refused, part.Left));
        Assert.Equal(again == null ? null : At(again), part.ComesBack);
        Assert.Null(part.Shown);
        Assert.Equal(0, book.Buy("s", "a", 2, Noon, null, row).Change!.Left);
        var none = book.Buy("s", "a", 1, Noon, null, row, row with { Count = 2 });
        Assert.Equal((ShopRefusal.SoldOut, 0L, part.ComesBack), (none.Refused, none.Left, none.ComesBack));
        if (tooOld != null) Assert.Equal(0, book.Buy("s", "a", 5, Noon, null, new Bought("a", DateOnly.Parse(tooOld), 5)).Change!.Left);
    }

    [Fact]
    public void NewStockAtTheExactMoment()
    {
        var book = Book(Sells(new(1, StockPer.Day)));
        var before = At("2027-02-01T04:00Z") - Tick;
        var first = book.Buy("s", "a", 1, before).Change!.Bought;
        Assert.Equal(new(2027, 1, 31), first.Day);
        var sold = book.Buy("s", "a", 1, before, null, first);
        Assert.Equal((ShopRefusal.SoldOut, before + Tick), (sold.Refused, sold.ComesBack));
        var second = book.Buy("s", "a", 1, before + Tick, null, first).Change!.Bought;
        Assert.Equal(new(2027, 2, 1), second.Day);
        Assert.Equal(ShopRefusal.SoldOut, book.Buy("s", "a", 1, before + Tick, null, first, second).Refused);
        // A server whose clock is a moment behind sells the stock of neither day again.
        Assert.Equal(ShopRefusal.SoldOut, book.Buy("s", "a", 1, before, null, second).Refused);
        // Month: the last day of January counts for January, although it is already February by the calendar.
        var month = Book(Sells(new(1, StockPer.Month)));
        Assert.Equal(ShopRefusal.SoldOut, month.Buy("s", "a", 1, before, null, first).Refused);
        Assert.Null(month.Buy("s", "a", 1, before + Tick, null, first).Refused);
    }

    [Fact]
    public void OtherStartOfDayAndWeek()
    {
        // Days from 19:00, weeks from Sunday: at noon it is still the 6th.
        var book = Book(Sells(new(1, StockPer.Day)), Sells(new(1, StockPer.Week), "t", "b"), Sells(new(1, StockPer.Month), "u", "c"));
        var time = Time(Noon, 19, DayOfWeek.Sunday);
        Assert.Equal(new(2027, 1, 6), time.Day);
        Assert.Equal([At("2027-01-07T19:00Z"), At("2027-01-10T19:00Z"), At("2027-02-01T19:00Z")],
            new[] { "s", "t", "u" }.Select(shop => book.Show(shop, [], Rich, time)!.Lines[0].NewStock!.Value));
        Assert.Equal(1, Left("t", new Bought("b", new(2027, 1, 2), 1)));
        Assert.Equal(0, Left("t", new Bought("b", new(2027, 1, 3), 1)));

        long? Left(string shop, Bought row) => book.Show(shop, [row], Rich, time)!.Lines[0].Left;
    }

    /// <summary>The config changes how often the stock is new, in both directions, after 4 of 5 were bought.</summary>
    [Fact]
    public void AnotherPeriodGivesNoSecondStock()
    {
        var monday = new Bought("a", new(2027, 1, 4), 4);
        var today = monday with { Day = new(2027, 1, 7) };
        foreach (var per in new[] { StockPer.Day, StockPer.Week, StockPer.Month, StockPer.Ever })
            Assert.Equal(1, Left(per, today));
        Assert.Equal(1, Left(StockPer.Week, monday));
        Assert.Equal(5, Left(StockPer.Day, monday)); // bought on another day, as the new rule counts
        Assert.Equal(0, Left(StockPer.Week, monday, today));

        static long? Left(StockPer per, params Bought[] rows) => Book(Sells(new(5, per))).Show("s", rows, Rich, Time(Noon))!.Lines[0].Left;
    }

    [Fact]
    public void ALineThatComesBackRemembers()
    {
        var bought = Book(Sells(new(2, StockPer.Ever))).Buy("s", "a", 2, Noon).Change!.Bought;
        var without = Book(Sells(null, "s", "b"));
        Assert.Equal(ShopRefusal.UnknownLine, without.Buy(new("s", "a", 1, ""), [bought], Rich, Time(Noon)).Refused);
        Assert.Null(without.Buy("s", "b", 1, Noon, null, bought).Refused);
        Assert.Equal(ShopRefusal.SoldOut, Book(Sells(new(2, StockPer.Ever))).Buy("s", "a", 1, Noon.AddDays(400), null, bought).Refused);
        Assert.Equal(ShopRefusal.SoldOut, Book(Sells(new(2, StockPer.Ever), "other")).Buy("other", "a", 1, Noon, null, bought).Refused);
        // A smaller stock than was bought is not below zero. A larger one gives only the difference.
        Assert.Equal(0, Book(Sells(new(1, StockPer.Ever))).Buy("s", "a", 1, Noon, null, bought).Left);
        Assert.Equal(1, Book(Sells(new(3, StockPer.Ever))).Buy("s", "a", 2, Noon, null, bought).Left);
        // Without end before, a stock now.
        Assert.Equal(ShopRefusal.SoldOut, Book(Sells(new(8, StockPer.Day))).Buy("s", "a", 1, Noon, null, Book(Sells(null)).Buy("s", "a", 8, Noon).Change!.Bought).Refused);
    }

    [Theory]
    [InlineData(0, ShopRefusal.BadCount)]
    [InlineData(-1, ShopRefusal.BadCount)]
    [InlineData(int.MinValue, ShopRefusal.BadCount)]
    [InlineData(100, null)]
    [InlineData(101, ShopRefusal.TooManyAtOnce)]
    [InlineData(2_000_000_000, ShopRefusal.TooManyAtOnce)]
    public void HowMany(int count, ShopRefusal? refused)
    {
        var answer = Everything().Buy("arena_shop", "medal_gold", count, Noon);
        Assert.Equal(refused, answer.Refused);
        Assert.Equal(refused == null, answer.Change != null);
    }

    [Fact]
    public void TheLargestPriceDoesNotOverflow()
    {
        var book = new ShopBook(new(int.MaxValue, new Dictionary<string, long>()),
            [new("s", [new("a", [new("x", int.MaxValue)], [new("y", int.MaxValue)])])], Events());
        const long all = (long)int.MaxValue * int.MaxValue;
        var answer = book.Buy("s", "a", int.MaxValue, Noon, Has(("y", 5)));
        Assert.Equal(ShopRefusal.NotEnough, answer.Refused);
        Assert.Equal([new("y", all - 5)], answer.Missing);
        Assert.Equal([new("y", all)], book.Buy("s", "a", int.MaxValue, Noon, Has(("y", all))).Change!.Costs);
        // What the player has already may not run over either.
        Assert.Null(book.Buy("s", "a", 1, Noon, Has(("y", all), ("x", long.MaxValue - int.MaxValue))).Refused);
        Assert.Equal(ShopRefusal.NoRoom, book.Buy("s", "a", 1, Noon, Has(("y", all), ("x", long.MaxValue - int.MaxValue + 1))).Refused);
    }

    [Fact]
    public void NotEnoughSaysWhatIsMissing()
    {
        var answer = Everything().Buy("arena_shop", "medal_souls", 2, Noon, Has(("medal", 79), ("mark", 6)));
        Assert.Equal(ShopRefusal.NotEnough, answer.Refused);
        Assert.Equal([new("medal", 1)], answer.Missing);
        Assert.Null(answer.Change);
        Assert.Equal([new("medal", 80), new("mark", 6)], answer.Shown!.Costs);
        Assert.Equal([new("medal", 80), new("mark", 6)], Everything().Buy("arena_shop", "medal_souls", 2, Noon, Has()).Missing);
        Assert.Null(Everything().Buy("arena_shop", "medal_souls", 2, Noon, Has(("medal", 80), ("mark", 6))).Refused);
    }

    [Fact]
    public void NobodyPaysForWhatTheyCannotHold()
    {
        var answer = Everything().Buy("space_shop", "space_5", 2, Noon, Has(("crystals", 9), ("box_space", 391)));
        Assert.Equal((ShopRefusal.NoRoom, "box_space"), (answer.Refused, answer.Full));
        Assert.Null(answer.Change);
        Assert.Null(Everything().Buy("space_shop", "space_5", 2, Noon, Has(("crystals", 9), ("box_space", 390))).Refused);
    }

    /// <summary>Price, goods, stock, and what is left of it: all that the player saw of the line.</summary>
    [Fact]
    public void AnotherPriceThanOnTheScreen()
    {
        var seen = Book(Sells(new(5, StockPer.Day))).Show("s", [], Rich, Time(Noon))!.Lines[0].Mark;
        var line = Sells(new(5, StockPer.Day)).Lines[0];
        Assert.Null(Try(line));
        ShopLine[] changed =
        [
            line with { Price = [new("coin", 6)] }, line with { Price = [new("coin", 8)] }, line with { Price = [new("cap", 7)] },
            line with { Price = [new("coin", 7), new("cap", 1)] }, line with { Gives = [new("thing", 1)] }, line with { Gives = [new("junk", 2)] },
            line with { Stock = new(9, StockPer.Day) }, line with { Stock = new(5, StockPer.Week) }, line with { Stock = new(5, StockPer.Ever) }, line with { Stock = null },
        ];
        Assert.All(changed, other => Assert.Equal(ShopRefusal.PriceChanged, Try(other)));
        Assert.Equal(changed.Length, changed.Select(other => Book(new Shop("s", [other])).Show("s", [], Rich, Time(Noon))!.Lines[0].Mark).Distinct().Count());
        Assert.Equal(ShopRefusal.PriceChanged, Everything().Buy(new("arena_shop", "medal_gold", 1, null!), [], Rich, Time(Noon)).Refused);

        // Bought meanwhile, or another day, also when as many are left.
        foreach (var stock in new[] { new Stock(5, StockPer.Day), null })
        {
            var book = Book(Sells(stock));
            var mark = book.Show("s", [], Rich, Time(Noon))!.Lines[0].Mark;
            Assert.Equal(ShopRefusal.PriceChanged, book.Buy(new("s", "a", 1, mark), [new("a", new(2027, 1, 7), 1)], Rich, Time(Noon)).Refused);
            Assert.Null(book.Buy(new("s", "a", 1, mark), [new("other", new(2027, 1, 7), 1)], Rich, Time(At("2027-01-08T04:00Z") - Tick)).Refused);
            Assert.Equal(stock == null ? null : ShopRefusal.PriceChanged, book.Buy(new("s", "a", 1, mark), [], Rich, Time(At("2027-01-08T04:00Z"))).Refused);
        }

        // The stock is another one, but as many are left and nothing new comes before the shop closes.
        var closes = Noon.AddDays(1);
        var first = new Bought("a", new(2027, 1, 1), 1);
        var ever = Book(Sells(new(5, StockPer.Ever)) with { Closes = closes }).Show("s", [first], Rich, Time(Noon))!.Lines[0];
        var week = Book(Sells(new(4, StockPer.Week)) with { Closes = closes });
        Assert.Equal((4L, 4L, null, null), (ever.Left, week.Show("s", [first], Rich, Time(Noon))!.Lines[0].Left, ever.NewStock, week.Show("s", [first], Rich, Time(Noon))!.Lines[0].NewStock));
        Assert.Equal(ShopRefusal.PriceChanged, week.Buy(new("s", "a", 1, ever.Mark), [first], Rich, Time(Noon)).Refused);

        ShopRefusal? Try(ShopLine now) => Book(new Shop("s", [now])).Buy(new("s", "a", 1, seen), [], Rich, Time(Noon)).Refused;
    }

    [Fact]
    public void UnknownNames()
    {
        var book = Everything();
        Assert.Equal(ShopRefusal.UnknownShop, book.Buy(new("nowhere", "medal_gold", 1, ""), [], Rich, Time(Noon)).Refused);
        Assert.Equal(ShopRefusal.UnknownShop, book.Buy(new(null!, "medal_gold", 1, ""), [], Rich, Time(Noon)).Refused);
        Assert.Equal(ShopRefusal.UnknownLine, book.Buy(new("arena_shop", "space_5", 1, ""), [], Rich, Time(Noon)).Refused);
        Assert.Equal(ShopRefusal.UnknownLine, book.Buy(new("arena_shop", null!, 1, ""), [], Rich, Time(Noon)).Refused);
        Assert.Null(book.Show("nowhere", [], Rich, Time(Noon)));
        Assert.Null(book.Show(null!, [], Rich, Time(Noon)));
    }

    /// <summary>An end that players have seen never moves earlier (ruling R52).</summary>
    [Fact]
    public void AShopMayChangeWhileItIsOpen()
    {
        var old = Medals with { Opens = Noon, Closes = Noon.AddDays(5) };
        var closes = old.Closes!.Value;
        const string seen = "shop arena_shop: players have seen its end, which may only move later";
        Assert.Null(Change(old, old, Noon));
        Assert.Contains(seen, Change(old, old with { Closes = closes - Tick }, Noon));
        Assert.Contains(seen, Change(old, old with { Closes = closes - Tick }, closes - Tick));
        Assert.Null(Change(old, old with { Closes = closes + Tick }, Noon));
        Assert.Null(Change(old, old with { Closes = null }, Noon));
        Assert.Contains("shop arena_shop: it is open and gone", Change(old, null, closes - Tick));
        Assert.Contains("shop arena_shop: it is open and would open later", Change(old, old with { Opens = Noon + Tick }, Noon));
        Assert.Null(Change(old, old with { Opens = null }, Noon));
        // Nobody has seen it yet, or it is over, or it never said when it ends.
        Assert.Null(Change(old, old with { Closes = closes - Tick }, Noon - Tick));
        Assert.Null(Change(old, null, Noon - Tick));
        Assert.Null(Change(old, null, closes));
        Assert.Null(Change(Medals, old, Noon));
        Assert.Null(Change(Medals, null, Noon));
        // The events are compared too.
        var events = new ShopBook(Rules, [KaedaShop with { Lines = [.. KaedaShop.Lines] }], Events(Kaeda));
        Assert.Contains("event kaeda_farm: it has begun and is gone", Record.Exception(() => Book(Medals).CheckFollows(Events(Kaeda), events.Ends, Noon))?.Message);
        Assert.Empty(events.Ends);

        static string? Change(Shop before, Shop? after, DateTimeOffset now) =>
            Record.Exception(() => Book(after == null ? [BoxSpace] : [BoxSpace, after]).CheckFollows(Events(), Book(before).Ends, now))?.Message;
    }

    /// <summary>With a copy that has every break, one more unit is only tokens (spec 7.5). The page says so before.</summary>
    [Fact]
    public void AUnitTooManyBecomesSomethingElse()
    {
        var copies = new Dictionary<string, ItemAmount> { ["unit_a"] = new("token", 7), ["unit_b"] = new("token", 3) };
        Shop shop = new("s", [new("two", [new("unit_a", 2), new("unit_b", 1), new("soul", 4)], [new("coin", 5)])]);
        var book = new ShopBook(new(9, new Dictionary<string, long> { ["token"] = 100 }), [shop], Events(), copies);
        ShownLine Show(Func<string, bool>? full, long tokens = 0) => book.Show("s", [], Has(("coin", 1_000), ("token", tokens)), Time(Noon), full)!.Lines[0];
        Assert.Empty(Show(null).Becomes);
        Assert.Empty(Show(_ => false).Becomes);
        Assert.Equal([new("unit_a", new("token", 14))], Show(unit => unit == "unit_a").Becomes);
        Assert.Equal([new("unit_a", new("token", 14)), new("unit_b", new("token", 3))], Show(_ => true).Becomes);
        // The player saw units, and meanwhile the last break was made.
        Assert.Equal(ShopRefusal.PriceChanged, book.Buy(new("s", "two", 1, Show(null).Mark), [], Rich, Time(Noon), _ => true).Refused);
        // 17 tokens come, for two pieces 34.
        Assert.Null(Show(_ => true, 83).One.Refused);
        Assert.Equal((ShopRefusal.NoRoom, "token"), (Show(_ => true, 84).One.Refused, Show(_ => true, 84).One.Full));
        Assert.Null(Show(null, 84).One.Refused);
        Assert.Equal(ShopRefusal.NoRoom, book.Buy(new("s", "two", 2, Show(_ => true, 67).Mark), [], Has(("coin", 1_000), ("token", 67)), Time(Noon), _ => true).Refused);
        Assert.Null(book.Buy(new("s", "two", 2, Show(_ => true, 66).Mark), [], Has(("coin", 1_000), ("token", 66)), Time(Noon), _ => true).Refused);
    }

    [Fact]
    public void AShopOpensAndClosesAtItsMoment()
    {
        var (opens, closes) = (Noon, Noon.AddDays(3));
        var book = Book(Sells(new(1, StockPer.Day)) with { Opens = opens, Closes = closes });
        var mark = book.Show("s", [], Rich, Time(Noon))!.Lines[0].Mark;
        var early = Try(opens - Tick);
        Assert.Equal((ShopRefusal.NotOpenYet, opens), (early.Refused, early.ComesBack));
        Assert.Null(Try(opens).Refused);
        Assert.Null(Try(closes - Tick).Refused);
        var late = Try(closes);
        Assert.Equal((ShopRefusal.Closed, null), (late.Refused, late.ComesBack));

        Assert.Equal([ShopRefusal.NotOpenYet, null, null, ShopRefusal.Closed],
            new[] { opens - Tick, opens, closes - Tick, closes }.Select(now => book.Show("s", [], Rich, Time(now))!.Refused));
        var soon = book.Show("s", [], Rich, Time(opens - Tick))!;
        Assert.Equal((opens, closes, 0), (soon.Opens, soon.Closes, soon.Lines.Count));

        // On the last day nothing comes back, so nobody is told so.
        var bought = new Bought("a", new(2027, 1, 10), 1);
        Assert.Null(book.Buy("s", "a", 1, closes - Tick, null, bought).ComesBack);
        Assert.Equal(At("2027-01-10T04:00Z"), book.Buy("s", "a", 1, At("2027-01-10T03:59Z"), null, bought with { Day = new(2027, 1, 9) }).ComesBack);
        // Closing at the moment of the new day is before it.
        var sharp = Book(Sells(new(1, StockPer.Day)) with { Closes = At("2027-01-08T04:00Z") });
        Assert.Null(sharp.Show("s", [], Rich, Time(Noon))!.Lines[0].NewStock);

        // With what the page says at that moment, or said last.
        ShopAnswer Try(DateTimeOffset now) =>
            book.Buy(new("s", "a", 1, book.Show("s", [], Rich, Time(now))!.Lines is [var line] ? line.Mark : mark), [], Rich, Time(now));
    }

    [Fact]
    public void ThePageSaysWhy()
    {
        var page = Everything().Show("arena_shop", [new("medal_stone", new(2027, 1, 5), 2), new("medal_month", new(2027, 1, 1), 1)], Has(("medal", 100)), Time(Noon))!;
        Assert.Equal((null, null, null), (page.Refused, page.Opens, page.Closes));
        Assert.Equal(["medal_stone", "medal_souls", "medal_gold", "medal_month", "medal_once"], page.Lines.Select(line => line.Id));
        Assert.Equal([ShopRefusal.SoldOut, ShopRefusal.NotEnough, null, ShopRefusal.NotEnough, null], page.Lines.Select(line => line.One.Refused));
        Assert.Equal([0L, 5L, null, 2L, 1L], page.Lines.Select(line => line.Left));
        Assert.Equal([At("2027-01-11T04:00Z"), At("2027-01-08T04:00Z"), null, At("2027-02-01T04:00Z"), null], page.Lines.Select(line => line.NewStock));
        Assert.Equal(page.Lines[0].NewStock, page.Lines[0].One.ComesBack);
        Assert.Equal([new("mark", 3)], page.Lines[1].One.Missing);
        Assert.Equal(new Stock(3, StockPer.Month), page.Lines[3].Stock);
        Assert.Equal([new("medal", 500)], page.Lines[0].Price);
        Assert.Equal([new("break_stone", 1)], page.Lines[0].Gives);
    }

    [Fact]
    public void EndlessGold()
    {
        var book = Everything();
        var much = book.Buy("snow_shop", "snow_gold", 100, Noon, null, new Bought("snow_gold", new(2027, 1, 7), 1_000_000)).Change!;
        Assert.Equal([new("snowflake", 1_000)], much.Costs);
        Assert.Equal([new("gold", 50_000)], much.Gives);

        // The best stage for it gives 1,000 gold for 5 energy, so 10 snowflakes: 100 gold for one, not a coin more.
        Assert.Null(Load(Gold(1_000, 10)));
        Assert.Contains("snow, snow_gold: the currency of stage story_1 is worth more gold than the stage", Load(Gold(1_001, 10)));
        Assert.Null(Load(Gold(300, 3)));
        Assert.Contains("worth more gold than the stage", Load(Gold(301, 3)));
        Assert.Contains("snow, left-over snowflake: the currency of stage story_1", Load(SnowShop, Snow with { LeftoverGold = 101 }));
        Assert.Contains("worth more gold than the stage", Load(SnowShop, Snow with { CurrencyPerEnergy = 11 }));
        // Not only as the last line, and also in the shop of a unit event. kaeda_boss gives 30 for 9,000: 300 each.
        Assert.Contains("snow, trick: the currency", Load(SnowShop with { Lines = [new("trick", [new("gold", 101)], [new("snowflake", 1)]), .. SnowShop.Lines] }));
        Assert.Null(LoadKaeda(new("trick", [new("gold", 300)], [new("kaeda_token", 1)])));
        Assert.Contains("kaeda_farm, trick: the currency of stage kaeda_boss", LoadKaeda(new("trick", [new("gold", 301)], [new("kaeda_token", 1)])));

        const string not = "the last line of its shop is not gold without end for its currency";
        var last = SnowShop.Lines[^1];
        Assert.Contains(not, Load(With(last with { Stock = new(1_000, StockPer.Day) })));
        Assert.Contains(not, Load(With(last with { Gives = [new("soul", 1)] })));
        Assert.Contains(not, Load(With(last with { Gives = [new("gold", 1), new("soul", 1)] })));
        Assert.Contains(not, Load(With(last with { Price = [new("medal", 1)] })));
        Assert.Contains(not, Load(With(last with { Price = [new("snowflake", 10), new("medal", 1)] })));
        Assert.Contains(not, Load(SnowShop with { Lines = [last, SnowShop.Lines[0]] }));

        static Shop With(ShopLine line) => SnowShop with { Lines = [.. SnowShop.Lines.SkipLast(1), line] };
        static Shop Gold(int gold, int price) => With(new("snow_gold", [new("gold", gold)], [new("snowflake", price)]));
        static string? Load(Shop shop, EventPlan? plan = null) => Record.Exception(() => new ShopBook(Rules, [shop], Events(plan ?? Snow)))?.Message;
        static string? LoadKaeda(ShopLine line) => Record.Exception(() => new ShopBook(Rules, [KaedaShop with { Lines = [.. KaedaShop.Lines, line] }], Events(Kaeda)))?.Message;
    }

    [Fact]
    public void NoLoopMakesMore()
    {
        // Two shops: 10 a buy 5 b, 4 b buy 9 a. One b more is all it takes.
        Assert.Null(Load(Line("a", 10, "b", 5), Line("b", 5, "a", 10)));
        Assert.Contains("buying in a loop makes more out of nothing: a_b + b_a (", Load(Line("a", 10, "b", 5), Line("b", 4, "a", 9)));
        // Three shops, and a way out that is no part of the loop.
        Assert.Null(Load(Line("a", 3, "b", 1), Line("b", 1, "c", 7), Line("c", 7, "a", 3), Line("c", 1, "d", 1_000)));
        Assert.Contains("nothing: a_b + b_c + c_a (", Load(Line("a", 3, "b", 1), Line("b", 1, "c", 7), Line("c", 7, "a", 4), Line("c", 1, "d", 1_000)));
        // Too close for fractions with a point: 2,147,483,647 against 2,147,483,646.
        Assert.Null(Load(Line("a", int.MaxValue, "b", int.MaxValue), Line("b", 1, "a", 1)));
        Assert.NotNull(Load(Line("a", int.MaxValue - 1, "b", int.MaxValue), Line("b", 1, "a", 1)));
        // A bundle: each half gives back 6 of 10, both together 12.
        ShopLine bundle = new("bundle", [new("b", 6), new("c", 6)], [new("a", 10)]);
        Assert.Contains("nothing: bundle + b_a + c_a (", Load(bundle, Line("b", 1, "a", 1), Line("c", 1, "a", 1)));
        // A stock does not make it right.
        Assert.Contains("loop", Load(Line("a", 10, "b", 5) with { Stock = new(1, StockPer.Ever) }, Line("b", 4, "a", 9)));

        static ShopLine Line(string from, int price, string to, int count) => new($"{from}_{to}", [new(to, count)], [new(from, price)]);
        static string? Load(params ShopLine[] lines) => Record.Exception(() => Book([.. lines.Select((line, i) => new Shop($"s{i}", [line]))]))?.Message;
    }

    /// <summary>Trying it out on larger ones: random shops with small numbers, bought at random by a player who wants more.</summary>
    [Fact]
    public void NoLoopEscapes()
    {
        var random = new Random(60);
        var (refused, let) = (0, 0);
        for (var i = 0; i < 400; i++)
        {
            string[] items = ["a", "b", "c", "d"];
            var lines = Enumerable.Range(0, 4).Select(n =>
            {
                random.Shuffle(items);
                var gives = random.Next(1, 3);
                return new ShopLine($"l{n}", [.. items.Skip(1).Take(gives).Select(item => new ItemAmount(item, random.Next(1, 6)))], [new(items[0], random.Next(1, 9))]);
            }).ToArray();
            if (Record.Exception(() => Book(new Shop("s", lines))) != null) refused++;
            else
            {
                let++;
                // From 60 of each, no purchase may lead to 60 of each and more.
                var has = items.ToDictionary(item => item, _ => 60L);
                for (var step = 0; step < 300; step++)
                {
                    var line = lines[random.Next(lines.Length)];
                    if (line.Price.Any(cost => has[cost.Item] < cost.Count)) continue;
                    foreach (var cost in line.Price) has[cost.Item] -= cost.Count;
                    foreach (var gain in line.Gives) has[gain.Item] += gain.Count;
                    Assert.False(has.Values.All(count => count >= 60) && has.Values.Any(count => count > 60), string.Join(" / ", lines.Select(l => $"{string.Join('+', l.Price)} -> {string.Join('+', l.Gives)}")));
                }
            }
        }
        Assert.True(refused > 50 && let > 50, $"{refused} refused, {let} let through");
    }

    [Fact]
    public void LeftOverCurrencyIsPartOfTheLoop()
    {
        ShopLine buys = new("gold_flakes", [new("snowflake", 1)], [new("gold", 50)]);
        Shop shop = SnowShop with { Lines = [buys, .. SnowShop.Lines] };
        _ = new ShopBook(Rules, [shop], Events(Snow with { LeftoverGold = 50 }));
        Assert.Contains("loop", WhyNot(() => new ShopBook(Rules, [shop], Events(Snow with { LeftoverGold = 51 }))));
    }

    [Fact]
    public void BrokenShopsAreRefusedWhenLoading()
    {
        var line = Sells(null).Lines[0];
        Is("a limit is below 1", () => new ShopBook(Rules with { MostAtOnce = 0 }, [], Events()));
        Is("a limit is below 1", () => new ShopBook(new(1, new Dictionary<string, long> { ["x"] = 0 }), [], Events()));
        Is("a shop has no id or that of another", () => Book(Sells(null, " ")));
        Is("a shop has no id or that of another", () => Book(Sells(null), Sells(null, "s", "b")));
        Is("a line has no id or that of another", () => Book(Sells(null, "s", "")));
        Is("a line has no id or that of another", () => Book(new Shop("s", [line, line])));
        Is("a line has no id or that of another", () => Book(Sells(null), Sells(null, "t")));
        Is("shop s: it sells nothing", () => Book(new Shop("s", [])));
        foreach (var broken in new ItemAmount[][] { [], [new("x", 0)], [new("x", -1)], [new("x", int.MaxValue + 1L)], [new(" ", 1)], [new("x", 1), new("x", 1)] })
        {
            Is("line a: no price or a broken one", () => Book(new Shop("s", [line with { Price = broken }])));
            Is("line a: it gives nothing or something broken", () => Book(new Shop("s", [line with { Gives = broken }])));
        }
        Is("line a: it gives what it costs", () => Book(new Shop("s", [line with { Gives = [new("coin", 1)] }])));
        Is("line a: a stock below 1", () => Book(Sells(new(0, StockPer.Day))));
        Is("line a: a stock below 1", () => Book(Sells(new(-3, StockPer.Day))));
        Is("line a: there is no such time for a stock", () => Book(Sells(new(1, (StockPer)9))));
        Is("line a: nobody could hold it", () => Book(new Shop("s", [line with { Gives = [new("box_space", 401)] }])));
        _ = Book(new Shop("s", [line with { Gives = [new("box_space", 400)] }]));
        Is("shop s: it closes before it opens", () => Book(Sells(null) with { Opens = Noon, Closes = Noon }));
        Is("shop s: a stock for the event, but no event", () => Book(Sells(new(1, StockPer.Event))));

        static void Is(string reason, Action load) => Assert.StartsWith(reason + " (", WhyNot(load));
    }

    [Fact]
    public void WhoChangesTheListLaterChangesNothing()
    {
        List<ItemAmount> price = [new("coin", 7)];
        var most = new Dictionary<string, long>();
        var book = new ShopBook(new(9, most), [new("s", [new("a", [new("thing", 2)], price)])], Events());
        price[0] = new("coin", 1);
        most["thing"] = 1;
        Assert.Equal([new("coin", 7)], book.Buy("s", "a", 1, Noon).Change!.Costs);
    }

    [Fact]
    public void ABrokenCallerIsStopped()
    {
        var book = Book(Sells(new(1, StockPer.Day)));
        Assert.Contains("cannot be", WhyNot(() => book.Buy("s", "a", 1, Noon, null, new Bought("a", new(2027, 1, 7), -1))));
        var (day, week) = (At("2027-01-07T04:00Z"), At("2027-01-04T04:00Z"));
        Assert.Contains("is not in the day", WhyNot(() => new ShopTime(day - Tick, day, week)));
        Assert.Contains("is not in the day", WhyNot(() => new ShopTime(day.AddDays(1), day, week)));
        Assert.Contains("is not in the week", WhyNot(() => new ShopTime(Noon, day, day.AddDays(1))));
        Assert.Contains("is not in the week", WhyNot(() => new ShopTime(Noon, day, day.AddDays(-7))));
        Assert.Contains("is not in the week", WhyNot(() => new ShopTime(Noon, day, week.AddHours(1))));
        _ = new ShopTime(day.AddDays(1) - Tick, day, day.AddDays(-6));
        // The same moment, written in another time zone.
        var tokyo = TimeSpan.FromHours(9);
        Assert.Equal(new(2027, 1, 7), new ShopTime(Noon.ToOffset(tokyo), At("2027-01-07T22:00Z").AddHours(-18).ToOffset(tokyo), week.ToOffset(tokyo)).Day);
        Assert.Equal(new(2027, 1, 6), new ShopTime(Noon, At("2027-01-06T19:00Z").ToOffset(tokyo), At("2027-01-06T19:00Z")).Day);
    }

    private static Shop Sells(Stock? stock, string shop = "s", string line = "a") => new(shop, [new(line, [new("thing", 2)], [new("coin", 7)], stock)]);
}
