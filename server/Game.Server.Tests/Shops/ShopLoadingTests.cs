using System.Diagnostics;
using Game.Server.Shops;
using Xunit.Abstractions;
using static Game.Server.Tests.Shops.ShopSamples;

namespace Game.Server.Tests.Shops;

/// <summary>What is compared between shops, events and stages when they are loaded, and what no longer is.</summary>
public sealed class ShopLoadingTests(ITestOutputHelper output)
{
    [Fact]
    public void TwoCostsPayTogether()
    {
        // 1,000 gold and 300 snowflakes for a stone that brings 2,000 gold: each cost alone would look like a present.
        ShopLine buy = Line("buy", "300 snowflake + 1000 gold", "1 break_stone"), sell = Line("sell", "1 break_stone", "2000 gold");
        Assert.Null(Load([buy, sell]));
        Assert.Contains("nothing: buy + sell (", Load([Line("buy", "1000 gold", "1 break_stone"), sell]));
        // With a way to snowflakes for less than the 1,000 gold that are won, it is a loop of three.
        Assert.Null(Load([buy, sell, Line("flakes", "1000 gold", "300 snowflake")]));
        Assert.Contains("nothing: buy + sell + flakes (", Load([buy, sell, Line("flakes", "1000 gold", "301 snowflake")]));
        // Only something else is left over in the end, not the item it began with.
        Assert.Contains("nothing: there + back (", Load([Line("there", "1 a", "1 b"), Line("back", "1 b", "1 a + 1 c")]));
        // The line that has nothing to do with it is not named.
        Assert.Contains("nothing: there + back (", Load([Line("other", "1 a", "1 d"), Line("there", "1 a", "1 b"), Line("back", "1 b", "2 a"), Line("more", "1 d", "1 e")]));
    }

    /// <summary>
    /// With three lines and at most 3 of each item, the smallest loop needs at most 2 x 3 x 3 = 18 of a line: its amounts are
    /// the cross product of two rows of numbers from -3 to 3. So trying 0 to 18 of each line finds a loop if there is one.
    /// </summary>
    [Fact]
    public void LoopsAndGoldAsBruteForceSays()
    {
        var random = new Random(1915);
        var (loops, fair, brings, nothing) = (0, 0, 0, 0);
        string[] items = ["c", "gold", "x", "y"];
        for (var i = 0; i < 3_000; i++)
        {
            var trades = Enumerable.Range(0, 3).Select(n =>
            {
                random.Shuffle(items);
                var (costs, gains) = (random.Next(1, 3), random.Next(1, 3));
                return new Trade($"l{n}", [.. items.Take(costs).Select(Some)], [.. items.Skip(costs).Take(gains).Select(Some)]);
            }).ToArray();
            string[] order = ["c", "gold", "x", "y"];
            var net = order.Select(item => trades.Select(trade => (int)trade.NetOf(item)).ToArray()).ToArray();
            var text = string.Join(" / ", trades.Select(trade => $"{string.Join('+', trade.Price)} -> {string.Join('+', trade.Gives)}"));

            var loop = false;
            var (up, down) = (0, 1);
            for (var a = 0; a <= 18; a++)
                for (var b = 0; b <= 18; b++)
                    for (var c = 0; c <= 18; c++)
                    {
                        int Net(int item) => (net[item][0] * a) + (net[item][1] * b) + (net[item][2] * c);
                        var (currency, gold, x, y) = (Net(0), Net(1), Net(2), Net(3));
                        if (x < 0 || y < 0) continue;
                        loop |= currency >= 0 && gold >= 0 && currency + gold + x + y > 0;
                        if (currency < 0 && gold * down > up * -currency) (up, down) = (gold, -currency);
                    }

            var found = ShopLoops.Find(trades);
            Assert.True(found != null == loop, $"loop: {loop}, found: {found != null}. {text}");
            if (loop)
            {
                loops++;
                // The named lines are the loop: they alone are one, and without any of them there is none.
                Assert.NotNull(ShopLoops.Find(trades.Where(trade => found!.Contains(trade.Name))));
                Assert.All(found!, name => Assert.Null(ShopLoops.Find(trades.Where(trade => found!.Contains(trade.Name) && trade.Name != name))));
                continue;
            }
            fair++;
            var most = ShopLoops.MostGold(trades, "c", "gold");
            Assert.True(most.Gold * down == up * most.For, $"{up}/{down}, found {most.Gold}/{most.For}. {text}");
            if (up > 0) brings++;
            else nothing++;
        }
        Assert.True(loops > 300 && fair > 300 && brings > 100 && nothing > 100, $"{loops} loops, {fair} fair, {brings} bring gold, {nothing} do not");

        ItemAmount Some(string item) => new(item, random.Next(1, 4));
    }

    /// <summary>Two hundred lines that all trade with each other in 30 items, with fair prices: no line can be left out.</summary>
    [Fact]
    public void TheLargestShopsLoad()
    {
        var random = new Random(7);
        var worth = Enumerable.Range(0, 30).Select(_ => random.Next(1, 500)).ToArray();
        ShopLine[] lines =
        [
            .. Enumerable.Range(0, 200).Select(n =>
            {
                var picked = Enumerable.Range(0, 30).OrderBy(_ => random.Next()).Take(4).ToArray();
                var (one, two) = (random.Next(1, 50), random.Next(1, 50));
                var value = (one * worth[picked[0]]) + (two * worth[picked[1]]);
                var half = value / 2 / worth[picked[2]];
                var gives = half == 0 ? new ItemAmount[] { new($"i{picked[3]}", Math.Max(1, value / worth[picked[3]])) } : [new($"i{picked[2]}", half), new($"i{picked[3]}", Math.Max(1, value / 2 / worth[picked[3]]))];
                return new ShopLine($"l{n}", gives, [new($"i{picked[0]}", one), new($"i{picked[1]}", two)]);
            }).Where(line => line.Gives.Sum(gain => gain.Count * worth[int.Parse(gain.Item[1..])]) <= line.Price.Sum(cost => cost.Count * worth[int.Parse(cost.Item[1..])])),
        ];
        Assert.True(lines.Length > 180);
        var watch = Stopwatch.StartNew();
        Assert.Null(Load(lines));
        output.WriteLine($"{lines.Length} fair lines, all in reach of each other: {watch.ElapsedMilliseconds} ms");
        watch.Restart();
        Assert.Contains("loop", Load([.. lines, Line("trick", "1 i0", "1000000 i1")]));
        output.WriteLine($"with a loop: {watch.ElapsedMilliseconds} ms");
        // As a real game has it: what is sold is hardly ever a currency.
        watch.Restart();
        _ = new ShopBook(Rules,
            [
                SnowShop, KaedaShop, new("gold_shop", [Line("gold_medal", "100000 gold", "1 medal")]),
                .. Enumerable.Range(0, 20).Select(s => new Shop($"s{s}", [.. Enumerable.Range(0, 20).Select(n => Line($"s{s}_{n}", $"{n + 1} mark{s} + 5 medal", $"{n + 2} thing{n}"))])),
            ], Events(Kaeda, Snow));
        output.WriteLine($"400 lines of a real kind: {watch.ElapsedMilliseconds} ms");
    }

    /// <summary>When a copy has every break, each more of the unit is tokens, for ever. So that is a trade like any other.</summary>
    [Fact]
    public void AUnitIsAlsoItsTokens()
    {
        var copies = new Dictionary<string, ItemAmount> { ["unit_a"] = new("token", 50), ["unit_none_sells"] = new("token", 1_000) };
        Assert.Null(Load(Line("copy", "50 token", "1 unit_a")));
        Assert.Contains("nothing: copy + one more unit_a (", Load(Line("copy", "49 token", "1 unit_a")));
        Assert.Contains("nothing: copies + one more unit_a (", Load(Line("copies", "149 token", "3 unit_a")));
        Assert.Contains("nothing: stone + copy + one more unit_a (", Load(Line("stone", "10 token", "1 a"), Line("copy", "4 a", "1 unit_a")));
        // And into gold: story_1 gives 10 snowflakes and is worth 1,000 gold, at most 100 gold for one.
        Assert.Null(Load(Line("flakes", "1 snowflake", "1 unit_a"), Line("gold", "5 token", "10 gold")));
        Assert.Contains("worth more gold", Load(Line("flakes", "1 snowflake", "1 unit_a"), Line("gold", "5 token", "11 gold")));

        string? Load(params ShopLine[] lines)
        {
            var event_ = lines.Where(line => line.Price.Any(cost => cost.Item == "snowflake")).ToArray();
            return Failure(() => new ShopBook(Rules,
                [new("s", [.. lines.Except(event_), Line("other", "1 medal", "1 soul")]), SnowShop with { Lines = [.. event_, .. SnowShop.Lines] }], Events(Snow), copies));
        }
    }

    /// <summary>R61: items can be sold. So a way over an item to gold is a trade like any other.</summary>
    [Fact]
    public void AnItemIsAlsoItsGold()
    {
        var sales = new Dictionary<string, ItemAmount> { ["spear"] = new("gold", 200), ["not_for_sale_here"] = new("gold", 9_999) };
        // Currency -> equipment -> gold -> currency.
        ShopLine[] Ring(int gold) => [Line("spear_for_medals", "4 medal", "1 spear"), Line("medals_for_gold", $"{gold} gold", "4 medal")];
        Assert.Null(Load(Ring(200)));
        Assert.Contains("nothing: spear_for_medals + medals_for_gold + selling spear (", Load(Ring(199)));
        // And the currency of an event: story_1 gives 10 snowflakes and is worth 1,000 gold, at most 100 gold for one.
        Assert.Null(Load([Line("flakes", "2 snowflake", "1 spear")]));
        Assert.Contains("flakes + selling spear: the currency of stage story_1 is worth more gold than the stage (", Load([Line("flakes", "1 snowflake", "1 spear")]));

        string? Load(ShopLine[] lines)
        {
            var event_ = lines.Where(line => line.Price.Any(cost => cost.Item == "snowflake")).ToArray();
            return Failure(() => new ShopBook(Rules,
                [new("s", [.. lines.Except(event_), Line("other", "1 token", "1 soul")]), SnowShop with { Lines = [.. event_, .. SnowShop.Lines] }], Events(Snow), null, sales));
        }
    }

    [Fact]
    public void GoldByADetour()
    {
        // story_1 gives 10 snowflakes and is worth 1,000 gold: at most 100 gold for one.
        const string reason = "event snow, flakes + medals: the currency of stage story_1 is worth more gold than the stage (";
        Assert.Null(Snowy([Line("flakes", "1 snowflake", "100 medal")], Line("medals", "10 medal", "10 gold")));
        Assert.Contains(reason, Snowy([Line("flakes", "1 snowflake", "100 medal")], Line("medals", "10 medal", "11 gold")));
        Assert.Contains(reason, Snowy([Line("flakes", "1 snowflake", "100 medal")], Line("medals", "10 medal", "1000 gold")));
        // A stock changes nothing.
        Assert.Contains(reason, Snowy([Line("flakes", "1 snowflake", "100 medal") with { Stock = new(1, StockPer.Ever) }], Line("medals", "10 medal", "11 gold")));
        // Gold that goes in on the way is taken off again.
        Assert.Null(Snowy([Line("flakes", "10 snowflake + 1000 gold", "1 a")], Line("sell", "1 a", "2000 gold")));
        Assert.Contains("event snow, flakes + sell: ", Snowy([Line("flakes", "10 snowflake + 1000 gold", "1 a")], Line("sell", "1 a", "2001 gold")));
        // Two halves of one line that both become gold.
        Assert.Null(Snowy([Line("flakes", "1 snowflake", "1 a + 1 b")], Line("a", "1 a", "50 gold"), Line("b", "1 b", "50 gold")));
        Assert.Contains("event snow, flakes + a + b: ", Snowy([Line("flakes", "1 snowflake", "1 a + 1 b")], Line("a", "1 a", "50 gold"), Line("b", "1 b", "51 gold")));
        // A medal on top does not hide it.
        Assert.Contains("event snow, flakes: ", Snowy([Line("flakes", "1 snowflake + 1 medal", "101 gold")]));
        Assert.Null(Snowy([Line("flakes", "1 snowflake + 1 medal", "100 gold")]));
    }

    [Fact]
    public void TheGoldCheckDoesNotOverflow()
    {
        var most = int.MaxValue;
        var plan = Snow with { CurrencyPerEnergy = most, LeftoverGold = 1 };
        Assert.Equal([new("snow", new("snowflake", (long)most * most))], new EventBook(SevenDays, [plan], [new("s", most, 5)], Noon).Enter("s", Noon).Earns);
        Assert.Contains("worth more gold", Load(new("s", most, most), plan, most));
        // 3 x 1,431,655,766 is 2 more than 2^32, so it would pass as 2.
        Assert.Contains("worth more gold", Load(new("s", 1, 100), Snow with { CurrencyPerEnergy = 3, LeftoverGold = 1 }, 1_431_655_766));
        Assert.Null(Load(new("s", 1, most), Snow with { CurrencyPerEnergy = 1, LeftoverGold = 1 }, most));

        static string? Load(StageFacts stage, EventPlan plan, int gold) =>
            Failure(() => new ShopBook(Rules, [new("snow_shop", [new("g", [new("gold", gold)], [new("snowflake", 1)])])], new EventBook(SevenDays, [plan], [stage], Noon)));
    }

    [Fact]
    public void SmallestNumbersLoad()
    {
        // Closed at the end, no gold worth where no currency is, one gold for what is left.
        var events = new EventBook(SevenDays with { ShopStaysOpen = TimeSpan.Zero }, [Snow with { LeftoverGold = 1 }], [new("free", 0, 0), new("s", 1, 100)], Noon);
        var book = new ShopBook(Rules, [SnowShop], events);
        Assert.Null(book.Show("snow_shop", [], Rich, Time(Snow.End - Tick))!.Refused);
        Assert.Equal(ShopRefusal.Closed, book.Show("snow_shop", [], Rich, Time(Snow.End))!.Refused);
        Assert.Equal([new("snow", new("snowflake", 5), new("gold", 5))], book.TurnLeftovers(Has(("snowflake", 5)), Snow.End));
    }

    [Fact]
    public void GoldHasTheNameOfTheRules()
    {
        var coins = SevenDays with { Gold = "coin" };
        Assert.Null(Load(Line("x", "50 coin", "1 snowflake")));
        Assert.Contains("nothing: x + ", Load(Line("x", "49 coin", "1 snowflake")));
        Assert.Contains("nothing: x + left-over snowflake (", Load(Line("x", "29 coin", "1 snowflake"), "1 snowflake", "1 coin"));
        Assert.Contains("gold is its currency", WhyNot(() => new EventBook(coins, [Snow with { Currency = "coin" }], Stages, Noon)));
        _ = new EventBook(coins, [Snow with { Currency = "gold" }], Stages, Noon);

        string? Load(ShopLine line, string price = "1 snowflake", string gives = "50 coin") =>
            Failure(() => new ShopBook(Rules, [new("snow_shop", [line, Line("last", price, gives)])], new EventBook(coins, [Snow with { LeftoverGold = 30 }], Stages, Noon)));
    }

    [Fact]
    public void AnEventThatIsOverHoldsNothingUp()
    {
        StageFacts[] later = [new("new", 100, 1), new("kaeda_1", 1, 0, EventOnly: true)]; // worth little, the others are gone
        var rules = SevenDays with { UnitLevels = 9, UnitBosses = 3, UnitCopies = 99 };
        var small = Rules with { MostHeld = new Dictionary<string, long> { ["break_stone"] = 1, ["unit_kaeda"] = 1 } };
        Shop[] shops = [KaedaShop with { Lines = [Line("many", "1 kaeda_token", "2 unit_kaeda")] }, SnowShop with { Lines = [Line("odd", "1 snowflake", "9 break_stone")] }];

        Assert.Contains("stage kaeda_2 is not there", Failure(() => Load(Kaeda.End - Tick)));
        Assert.Contains("event snow, ", Failure(() => new ShopBook(Rules, [SnowShop], new EventBook(rules, [Snow], later, Snow.End - Tick))));
        _ = new ShopBook(Rules, [SnowShop], new EventBook(rules, [Snow], later, Snow.End));
        _ = new ShopBook(Rules, [KaedaShop], new EventBook(rules, [Kaeda], later, Kaeda.End));
        // Until the shop closes nobody may be sold too much.
        Assert.Contains("nobody could hold it", Failure(() => Load(Snow.End.AddDays(7) - Tick)));
        var book = Load(Snow.End.AddDays(7));
        Assert.Equal([new("kaeda_farm", new("kaeda_token", 2), new("gold", 20)), new("snow", new("snowflake", 1), new("gold", 20))],
            book.TurnLeftovers(Has(("kaeda_token", 2), ("snowflake", 1)), Snow.End.AddYears(5)));

        // A loop through a shop counts until it is closed.
        ShopLine back = Line("back", "1 break_stone", "301 snowflake");
        Assert.Contains("nothing: snow_stone + back (", Failure(() => Loop(Snow.End.AddDays(7) - Tick)));
        Loop(Snow.End.AddDays(7));
        Shop old = new("old", [Line("a_b", "1 a", "1 b")], Closes: Noon), now = new("now", [Line("b_a", "1 b", "2 a")]);
        Assert.Null(Failure(() => Book(old, now)));
        Assert.Contains("loop", Failure(() => Book(old with { Closes = Noon + Tick }, now)));

        // What it needs itself is still checked, or what is left over could not be turned.
        Assert.Contains("would vanish", Failure(() => new EventBook(SevenDays, [Snow with { LeftoverGold = 0 }], [], Noon.AddYears(5))));
        Assert.Contains("gold is its currency", Failure(() => new EventBook(SevenDays, [Snow with { Currency = "gold" }], [], Noon.AddYears(5))));

        ShopBook Load(DateTimeOffset now) => new(small, shops, new EventBook(rules, [Kaeda, Snow], later, now));
        void Loop(DateTimeOffset now) => _ = new ShopBook(Rules, [SnowShop with { Lines = [.. SnowShop.Lines, back] }], new EventBook(SevenDays, [Snow], Stages, now));
    }

    [Fact]
    public void OnlyCopiesForTheCurrencyCount()
    {
        var token = Line("token", "100 kaeda_token", "1 unit_kaeda");
        var crystals = Line("crystals", "1 crystals", "1 unit_kaeda");
        var both = Line("both", "1 kaeda_token + 1 crystals", "3 unit_kaeda");
        Assert.Contains("its shop has 0 copies of the unit, full Limit Break needs 6. Not counted, because they do not cost kaeda_token alone: crystals (", Copies(6, crystals));
        Assert.Contains("its shop has 5 copies of the unit, full Limit Break needs 6. Not counted, because they do not cost kaeda_token alone: crystals, both (",
            Copies(6, crystals, token with { Stock = new(5, StockPer.Event) }, both));
        Assert.Null(Copies(6, token, crystals));
        Assert.Null(Copies(5, token with { Stock = new(5, StockPer.Ever) }));

        // Fourteen days: 14 times by day, 2 by week, once by month. What gives two counts two.
        foreach (var (per, times) in new[] { (StockPer.Day, 14), (StockPer.Week, 2), (StockPer.Month, 1), (StockPer.Event, 1), (StockPer.Ever, 1) })
        {
            var line = Line("token", "1 kaeda_token", "2 unit_kaeda") with { Stock = new(3, per) };
            Assert.Null(Copies(6 * times, line));
            Assert.Contains($"has {6 * times} copies of the unit, full Limit Break needs {(6 * times) + 1} (", Copies((6 * times) + 1, line));
        }
        // Thirteen days have only one whole week.
        Assert.Contains("has 3 copies", Copies(4, token with { Stock = new(3, StockPer.Week) }, Kaeda with { End = Kaeda.End.AddDays(-1) }));
        Assert.Contains("alone: medals (", Copies(6, Line("medals", "1 medal", "9 unit_kaeda")));
        // Shorter than a day or week is still once.
        Assert.Null(Copies(3, token with { Stock = new(3, StockPer.Week) }, Kaeda with { End = Kaeda.Start.AddHours(5) }));

        static string? CopiesOf(int needs, EventPlan plan, ShopLine[] lines) =>
            Failure(() => new ShopBook(Rules, [KaedaShop with { Lines = lines }], new EventBook(SevenDays with { UnitCopies = needs }, [plan], Stages, Kaeda.Start)));
        static string? Copies(int needs, params object[] rest) =>
            CopiesOf(needs, rest.OfType<EventPlan>().SingleOrDefault() ?? Kaeda, [.. rest.OfType<ShopLine>()]);
    }

    [Fact]
    public void TooManyStagesAreRefusedToo()
    {
        StageFacts[] stages = [.. Stages, new("kaeda_5", 10, 9_000, EventOnly: true)];
        Assert.Contains("event kaeda_farm: it needs 4 levels", Load(new("kaeda_5", 1)));
        Assert.Contains("event kaeda_farm: it needs 1 co-op bosses", Load(new("kaeda_5", 1, CoopBoss: true)));

        string? Load(EventStage more) => Failure(() => new EventBook(SevenDays, [Kaeda with { Stages = [.. Kaeda.Stages, more] }], stages, Noon));
    }

    [Fact]
    public void AStageOfAnEventIsNeverOpenToAll()
    {
        Assert.Contains("event kaeda_farm: stage farm is not only for events", Failure(() => Events(Kaeda with { Stages = [new("farm", 1), .. Kaeda.Stages.Skip(1)] })));
        Assert.Equal(EventRefusal.NoEvent, Events(Snow).Enter("kaeda_1", Noon).Refused);

        StageFacts[] stages = [.. Stages, new("kaeda_5", 10, 9_000, EventOnly: true)];
        var without = Kaeda with { Stages = [new("kaeda_5", 5), .. Kaeda.Stages.Skip(1)] };
        var after = new EventBook(SevenDays, [without], stages, Noon);
        Assert.Equal(EventRefusal.NoEvent, after.Enter("kaeda_1", Noon).Refused);
        Assert.Contains("event kaeda_farm: stage kaeda_1 was taken out while it runs", Failure(() => after.CheckFollows(Events(Kaeda), Kaeda.End - Tick)));
        after.CheckFollows(Events(Kaeda), Kaeda.End);
        after.CheckFollows(Events(Kaeda), Kaeda.Start - Tick);
    }

    [Fact]
    public void GoldStaysGold()
    {
        var after = new EventBook(SevenDays with { Gold = "coin" }, [Snow], Stages, Noon);
        Assert.Contains("would turn into something else than gold", Failure(() => after.CheckFollows(Events(Snow), Snow.Start)));
        after.CheckFollows(Events(Snow), Snow.Start - Tick);
    }

    [Fact]
    public void AnEndNearTheLastDate()
    {
        const string reason = "event snow: its end is too late to count (";
        var last = DateTimeOffset.MaxValue.AddDays(-7);
        Assert.Contains(reason, Failure(() => Events(Snow with { End = DateTimeOffset.MaxValue })));
        Assert.Contains(reason, Failure(() => Events(Snow with { End = last.AddTicks(1) })));
        var plan = Snow with { End = last.AddHours(3).ToOffset(TimeSpan.FromHours(9)).AddHours(-3) }; // the same moment in Tokyo
        Assert.Equal(DateTimeOffset.MaxValue, Events(plan).ShopCloses(Events(plan).Pages(Noon)[0].Event));
        Assert.Contains(reason, Failure(() => new EventBook(SevenDays with { ShopStaysOpen = TimeSpan.MaxValue }, [Snow], Stages, Noon)));
        // Also the comparison with the old one.
        Events(plan).CheckFollows(Events(plan), Noon);
        Events(plan).CheckFollows(Events(plan), last);
    }

    [Fact]
    public void TheCurrencyOfAnEventIsNothingElse()
    {
        Assert.Contains("the currency of an event is the unit of one", Failure(() => Events(Kaeda, Snow with { Currency = "unit_kaeda" })));
        Assert.Contains("snowflake is the currency of an event and has a limit, so it is something else too",
            Failure(() => new ShopBook(Rules with { MostHeld = new Dictionary<string, long> { ["snowflake"] = 9_999 } }, [SnowShop], Events(Snow))));
    }

    /// <summary>a > b + c and a + b > c have the same parts in the same order.</summary>
    [Fact]
    public void TheMarkKnowsWhichSideAPartIsOn() =>
        Assert.NotEqual(MarkOf(Line("x", "1 a", "1 b + 1 c")), MarkOf(Line("x", "1 a + 1 b", "1 c")));

    [Fact]
    public void WhoChangesTheStagesLaterChangesNothing()
    {
        List<EventStage> stages = [.. Kaeda.Stages];
        var events = Events(Kaeda with { Stages = stages });
        stages[0] = new("kaeda_1", 1_000);
        Assert.Equal(5, events.Enter("kaeda_1", Noon).Earns[0].Gives.Count);
    }

    private static string MarkOf(ShopLine line) => Book(new Shop("s", [line])).Show("s", [], Rich, Time(Noon))!.Lines[0].Mark;

    private static string? Failure(Action load)
    {
        var failure = Record.Exception(load);
        if (failure != null) Assert.IsType<ArgumentException>(failure);
        return failure?.Message;
    }

    private static string? Load(ShopLine[] lines) => Failure(() => Book([.. lines.Select((line, i) => new Shop($"s{i}", [line]))]));

    private static string? Snowy(ShopLine[] own, params ShopLine[] others) =>
        Failure(() => new ShopBook(Rules, [SnowShop with { Lines = [.. own, .. SnowShop.Lines] }, new("other", [Line("none", "1 nothing", "1 none"), .. others])], Events(Snow)));

    /// <summary>For example Line("x", "300 snowflake + 1000 gold", "1 break_stone").</summary>
    private static ShopLine Line(string id, string price, string gives)
    {
        return new(id, Amounts(gives), Amounts(price));

        static ItemAmount[] Amounts(string text) => [.. text.Split(" + ").Select(part => part.Split(' ')).Select(part => new ItemAmount(part[1], long.Parse(part[0])))];
    }
}
