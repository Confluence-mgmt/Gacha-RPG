using System.Collections.Frozen;
using System.Numerics;
using System.Security.Cryptography;
using System.Text.Json;

namespace Game.Server.Shops;

/// <summary>
/// Works out every purchase and what happens to left-over event currency. No database and no clock in here, and nothing is
/// changed: the same call is the preview and the change. What a player can ask wrongly is refused with a reason. An exception
/// means broken content or a broken caller. "held" says how many of an item the player has.
/// For the service: read "held" and what was bought after the player's lock is taken, else two phones buy the same last piece.
/// </summary>
public sealed class ShopBook
{
    private readonly ShopRules rules;
    private readonly EventBook events;
    private readonly FrozenDictionary<string, Shop> shops; // those of events with the times of their event
    private readonly string[] order;
    private readonly FrozenDictionary<string, ItemAmount> copies;

    /// <param name="copies">For each unit what one more of it becomes when a copy has every break it can have (spec 7.5).</param>
    /// <param name="sales">For each item of the box that can be sold what one piece brings (ruling R61).</param>
    /// <exception cref="ArgumentException">The rules, shops and events do not fit together.</exception>
    public ShopBook(ShopRules rules, IEnumerable<Shop> shops, EventBook events, IReadOnlyDictionary<string, ItemAmount>? copies = null, IReadOnlyDictionary<string, ItemAmount>? sales = null)
    {
        this.copies = (copies ?? new Dictionary<string, ItemAmount>()).ToFrozenDictionary(StringComparer.Ordinal);
        this.rules = rules with { MostHeld = rules.MostHeld.ToFrozenDictionary(StringComparer.Ordinal) };
        this.events = events;
        Shop[] all = [.. shops.Select(shop => shop with { Lines = [.. shop.Lines.Select(Copy)] })];
        ShopLine[] lines = [.. all.SelectMany(shop => shop.Lines)];
        var (now, gold) = (events.LoadedAt, events.Rules.Gold);
        var owners = events.Plans.ToDictionary(plan => plan.Shop, StringComparer.Ordinal);
        var currencies = events.Plans.ToDictionary(plan => plan.Currency, StringComparer.Ordinal);
        // A shop that is closed for good is only a memory: it is not compared with the numbers of today.
        Shop[] open = [.. all.Where(shop => !((owners.TryGetValue(shop.Id, out var plan) ? events.ShopCloses(plan) : shop.Closes) <= now))];
        Need(rules.MostAtOnce >= 1 && rules.MostHeld.Values.All(most => most >= 1), "a limit is below 1");
        Need(all.All(shop => !string.IsNullOrWhiteSpace(shop.Id)) && Unique(all.Select(shop => shop.Id)), "a shop has no id or that of another");
        Need(lines.All(line => !string.IsNullOrWhiteSpace(line.Id)) && Unique(lines.Select(line => line.Id)), "a line has no id or that of another");
        foreach (var line in lines)
        {
            Need(Good(line.Price), $"line {line.Id}: no price or a broken one");
            Need(Good(line.Gives), $"line {line.Id}: it gives nothing or something broken");
            Need(!line.Price.Any(cost => line.Gives.Any(gain => gain.Item == cost.Item)), $"line {line.Id}: it gives what it costs");
            Need(line.Stock is null or { Count: >= 1 }, $"line {line.Id}: a stock below 1");
            Need(line.Stock is null || Enum.IsDefined(line.Stock.Per), $"line {line.Id}: there is no such time for a stock");
        }
        foreach (var line in open.SelectMany(shop => shop.Lines)) Need(line.Gives.All(gain => gain.Count <= Most(gain.Item)), $"line {line.Id}: nobody could hold it");
        foreach (var item in rules.MostHeld.Keys) Need(!currencies.ContainsKey(item), $"{item} is the currency of an event and has a limit, so it is something else too");

        foreach (var shop in all)
        {
            var owner = owners.GetValueOrDefault(shop.Id);
            Need(shop.Lines.Count > 0, $"shop {shop.Id}: it sells nothing");
            Need(owner == null || (shop.Opens == null && shop.Closes == null), $"shop {shop.Id}: the event says when it is open");
            Need(shop.Opens == null || shop.Closes == null || shop.Opens < shop.Closes, $"shop {shop.Id}: it closes before it opens");
            Need(owner != null || shop.Lines.All(line => line.Stock?.Per != StockPer.Event), $"shop {shop.Id}: a stock for the event, but no event");
            foreach (var item in shop.Lines.SelectMany(line => line.Price.Concat(line.Gives)).Select(amount => amount.Item))
                Need(!currencies.TryGetValue(item, out var home) || home == owner, $"shop {shop.Id}: {item} belongs to another shop's event");
        }
        foreach (var plan in events.Plans)
        {
            var shop = Array.Find(all, shop => shop.Id == plan.Shop);
            Need(shop != null, $"event {plan.Id}: its shop is not there");
            if (shop != null && now < plan.End) CheckTemplate(plan, shop);
        }

        // Left-over currency is a trade too: gold for currency, wait, and more gold. So is a unit of which a copy has every break, and an item that is sold.
        Trade[] trades =
        [
            .. open.SelectMany(shop => shop.Lines).Select(line => new Trade(line.Id, line.Price, line.Gives)),
            .. events.Plans.Where(plan => now < events.ShopCloses(plan)).Select(plan => new Trade($"left-over {plan.Currency}", [new(plan.Currency, 1)], [new(gold, plan.LeftoverGold)])),
            .. open.SelectMany(shop => shop.Lines).SelectMany(line => line.Gives).Select(gain => gain.Item).Distinct(StringComparer.Ordinal)
                .Where(this.copies.ContainsKey).Select(unit => new Trade($"one more {unit}", [new(unit, 1)], [this.copies[unit]])),
            .. open.SelectMany(shop => shop.Lines).SelectMany(line => line.Gives).Select(gain => gain.Item).Distinct(StringComparer.Ordinal)
                .Where(item => sales?.ContainsKey(item) == true).Select(item => new Trade($"selling {item}", [new(item, 1)], [sales![item]])),
        ];
        var loop = ShopLoops.Find(trades);
        Need(loop == null, $"buying in a loop makes more out of nothing: {string.Join(" + ", loop ?? [])}");
        foreach (var plan in events.Plans.Where(plan => now < plan.End)) CheckGold(plan);

        order = [.. all.Select(shop => shop.Id)];
        this.shops = all.ToFrozenDictionary(
            shop => shop.Id,
            shop => owners.TryGetValue(shop.Id, out var plan) ? shop with { Opens = plan.Start, Closes = events.ShopCloses(plan) } : shop,
            StringComparer.Ordinal);

        void CheckTemplate(EventPlan plan, Shop shop)
        {
            if (plan.Template == EventTemplate.Unit)
            {
                ShopLine[] copies = [.. shop.Lines.Where(line => line.Gives.Any(gain => gain.Item == plan.Unit))];
                var others = copies.Where(line => line.Price.Any(cost => cost.Item != plan.Currency)).ToArray();
                var count = copies.Except(others).Sum(line => (decimal)TimesNew(line.Stock, plan.End - plan.Start) * line.Gives.First(gain => gain.Item == plan.Unit).Count);
                var why = others.Length == 0 ? "" : $". Not counted, because they do not cost {plan.Currency} alone: {string.Join(", ", others.Select(line => line.Id))}";
                Need(count >= events.Rules.UnitCopies, $"event {plan.Id}: its shop has {count} copies of the unit, full Limit Break needs {events.Rules.UnitCopies}{why}");
            }
            else
            {
                var last = shop.Lines[^1];
                Need(last.Stock == null && last.Gives.Count == 1 && last.Gives[0].Item == gold && last.Price.Count == 1 && last.Price[0].Item == plan.Currency,
                    $"event {plan.Id}: the last line of its shop is not gold without end for its currency");
            }
        }

        // How many copies a player surely gets in this time, who may come on any day of the week or month.
        static long TimesNew(Stock? stock, TimeSpan length) => stock == null ? int.MaxValue : stock.Count * (long)Math.Max(1, stock.Per switch
        {
            StockPer.Day => length.Days,
            StockPer.Week => length.Days / 7,
            StockPer.Month => length.Days / 31,
            _ => 1,
        });

        // Else the event would be a better place for gold than the game itself. By any chain of lines, in all shops.
        void CheckGold(EventPlan plan)
        {
            var (most, one, with) = ShopLoops.MostGold(trades, plan.Currency, gold);
            Fits(most, one, string.Join(" + ", with));
            // The chain leaves out a line that also costs what the currency cannot buy. Its gold still counts in full.
            foreach (var line in trades.Where(line => line.Price.Any(cost => cost.Item == plan.Currency)))
                Fits(line.NetOf(gold), -line.NetOf(plan.Currency), line.Name);

            void Fits(BigInteger gives, BigInteger costs, string name)
            {
                foreach (var (stage, currency) in events.Sources(plan))
                    Need(currency * gives <= stage.GoldWorth * costs, $"event {plan.Id}, {name}: the currency of stage {stage.Id} is worth more gold than the stage");
            }
        }

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(shops));
        }

        static ShopLine Copy(ShopLine line) => line with { Gives = [.. line.Gives], Price = [.. line.Price] };

        static bool Unique(IEnumerable<string> ids) => ids.GroupBy(id => id, StringComparer.Ordinal).All(same => same.Count() == 1);

        // With amounts that fit an int, no number of pieces below can overflow a long.
        static bool Good(IReadOnlyList<ItemAmount> list) =>
            list.Count > 0 && list.All(line => !string.IsNullOrWhiteSpace(line.Item) && line.Count is >= 1 and <= int.MaxValue) && Unique(list.Select(line => line.Item));
    }

    internal ShopRules Rules => rules;

    /// <summary>All of them in the order of the config, those of events with the times of their event.</summary>
    internal IEnumerable<Shop> Shops => order.Select(id => shops[id]);

    /// <summary>The times of those that are in no event. What players saw of the others is in the events.</summary>
    internal IEnumerable<ShopEnd> Ends => Shops.Where(shop => !events.Plans.Any(plan => plan.Shop == shop.Id)).Select(shop => new ShopEnd(shop.Id, shop.Opens, shop.Closes));

    /// <summary>
    /// The same as EventBook.CheckFollows, for the shops too: an end that players have seen never moves earlier (ruling R52).
    /// Where none was shown, none was promised: such a shop may get one, or go.
    /// </summary>
    /// <exception cref="ArgumentException">The new shops or events break a promise of the old ones.</exception>
    internal void CheckFollows(EventBook before, IEnumerable<ShopEnd> ends, DateTimeOffset now)
    {
        events.CheckFollows(before, now);
        foreach (var old in ends.Where(shop => !(now < shop.Opens) && now < shop.Closes))
        {
            if (!shops.TryGetValue(old.Id, out var shop)) throw Broken("it is open and gone");
            if (now < shop.Opens) throw Broken("it is open and would open later");
            if (shop.Closes < old.Closes) throw Broken("players have seen its end, which may only move later");

            ArgumentException Broken(string problem) => new($"shop {old.Id}: {problem}", nameof(ends));
        }
    }

    /// <summary>Those that sell something at this moment.</summary>
    public IReadOnlyList<Shop> Open(DateTimeOffset now) => [.. Shops.Where(shop => Shut(shop, now) == null)];

    /// <summary>Everything the screen shows of a shop. Null: there is no such shop.</summary>
    /// <param name="bought">All that the player ever bought. What this shop does not have does no harm.</param>
    /// <param name="full">Whether the player has a copy of this unit with every break it can have. Then one more becomes something else.</param>
    public ShopPage? Show(string id, IEnumerable<Bought> bought, Func<string, long> held, ShopTime time, Func<string, bool>? full = null)
    {
        if (!shops.TryGetValue(id ?? "", out var shop)) return null;
        var refused = Shut(shop, time.Now);
        if (refused != null) return new(shop.Id, refused, shop.Opens, shop.Closes, []);
        Bought[] rows = [.. bought];
        return new(shop.Id, null, shop.Opens, shop.Closes, [.. shop.Lines.Select(line => new ShownLine(
            line.Id, line.Gives, line.Price, MarkOf(shop, line, rows, time, full), line.Stock, LeftOf(line, rows, time), NewStock(shop, line, time),
            Buy(new(shop.Id, line.Id, 1, MarkOf(shop, line, rows, time, full)), rows, held, time, full), Becomes(line, full)))]);
    }

    /// <param name="bought">All that the player ever bought. Lines that are gone do no harm.</param>
    /// <param name="full">As in Show.</param>
    public ShopAnswer Buy(ShopOrder order, IEnumerable<Bought> bought, Func<string, long> held, ShopTime time, Func<string, bool>? full = null)
    {
        if (!shops.TryGetValue(order.Shop ?? "", out var shop)) return new(ShopRefusal.UnknownShop, null);
        if (Shut(shop, time.Now) is { } shut) return new(shut, null) { ComesBack = shut == ShopRefusal.NotOpenYet ? shop.Opens : null };
        var line = shop.Lines.FirstOrDefault(line => line.Id == order.Line);
        if (line == null) return new(ShopRefusal.UnknownLine, null);
        if (order.Count < 1) return new(ShopRefusal.BadCount, null);
        if (order.Count > rules.MostAtOnce) return new(ShopRefusal.TooManyAtOnce, null);
        Bought[] rows = [.. bought];
        if (order.Mark != MarkOf(shop, line, rows, time, full)) return new(ShopRefusal.PriceChanged, null);

        var left = LeftOf(line, rows, time);
        if (left < order.Count) return new(left == 0 ? ShopRefusal.SoldOut : ShopRefusal.NotEnoughLeft, null) { Left = left, ComesBack = NewStock(shop, line, time) };
        var gives = Times(line.Gives, order.Count);
        if (Arrives(gives, full).FirstOrDefault(gain => held(gain.Item) > Most(gain.Item) - gain.Count) is { } over) return new(ShopRefusal.NoRoom, null) { Full = over.Item };
        var costs = Times(line.Price, order.Count);
        ItemAmount[] missing = [.. costs.Select(cost => cost with { Count = cost.Count - held(cost.Item) }).Where(cost => cost.Count > 0)];
        return new(missing.Length > 0 ? ShopRefusal.NotEnough : null, new(costs, gives, new(line.Id, time.Day, order.Count), left - order.Count)) { Missing = missing };
    }

    /// <summary>
    /// Turns the currency of every event whose shop is closed into gold. Call it as often as you like: it always takes what it
    /// pays for, so the second time there is nothing left, and currency that came late (a long battle, a letter) turns too.
    /// </summary>
    public IReadOnlyList<Leftover> TurnLeftovers(Func<string, long> held, DateTimeOffset now)
    {
        var hasGold = held(events.Rules.Gold);
        var turned = new List<Leftover>();
        foreach (var plan in events.Plans.Where(plan => events.ShopCloses(plan) <= now))
        {
            if (Turn(plan, held(plan.Currency), hasGold) is not { } left) continue;
            turned.Add(left);
            hasGold += left.Gives.Count;
        }
        return turned;
    }

    /// <summary>For one event whose shop is closed. Null: there is nothing to turn, or no room for it.</summary>
    internal Leftover? Turn(EventPlan plan, long has, long hasGold)
    {
        // What does not fit stays as currency, until there is room.
        var (gold, room) = (events.Rules.Gold, Most(events.Rules.Gold) - hasGold);
        var count = Math.Min(has, room / plan.LeftoverGold);
        return count <= 0 ? null : new(plan.Id, new(plan.Currency, count), new(gold, count * plan.LeftoverGold));
    }

    private Becoming[] Becomes(ShopLine line, Func<string, bool>? full) => full == null ? [] :
        [.. line.Gives.Where(gain => copies.ContainsKey(gain.Item) && full(gain.Item)).Select(gain => new Becoming(gain.Item, copies[gain.Item] with { Count = copies[gain.Item].Count * gain.Count }))];

    /// <summary>What the player has more of in the end.</summary>
    private IEnumerable<ItemAmount> Arrives(IEnumerable<ItemAmount> gives, Func<string, bool>? full) => gives
        .Select(gain => full != null && copies.TryGetValue(gain.Item, out var other) && full(gain.Item) ? other with { Count = other.Count * gain.Count } : gain)
        .GroupBy(gain => gain.Item, StringComparer.Ordinal).Select(same => new ItemAmount(same.Key, same.Sum(gain => gain.Count)));

    private static ShopRefusal? Shut(Shop shop, DateTimeOffset now) =>
        now < shop.Opens ? ShopRefusal.NotOpenYet : now >= shop.Closes ? ShopRefusal.Closed : null;

    private static ItemAmount[] Times(IReadOnlyList<ItemAmount> amounts, int count) => [.. amounts.Select(amount => amount with { Count = amount.Count * count })];

    /// <summary>
    /// Stands for all that the player sees of a line: price, goods and what they become, stock, what is left of it and until when,
    /// and how many they ever bought. The way of ETag and If-Match (RFC 9110, 13.1.1). So nobody pays from another stock than the one on the
    /// screen, and a second tap buys nothing. It protects no secret: a wrong one is only refused.
    /// </summary>
    private string MarkOf(Shop shop, ShopLine line, IReadOnlyList<Bought> bought, ShopTime time, Func<string, bool>? full) =>
        Convert.ToHexStringLower(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new
        {
            line.Price,
            line.Gives,
            Becomes = Becomes(line, full),
            line.Stock,
            Left = LeftOf(line, bought, time),
            Until = NewStock(shop, line, time),
            Ever = EverBought(line.Id, bought),
        })))[..16];

    /// <summary>Of this line, on all days.</summary>
    internal static long EverBought(string line, IEnumerable<Bought> bought) => bought.Where(row => row.Line == line).Sum(row => row.Count);

    /// <summary>
    /// Counts the days of now, whatever the stock was called when something was bought. So a change from a week to a day, or
    /// back, gives nobody a second stock. A later day counts too: another server's clock may be a little ahead.
    /// </summary>
    private static long? LeftOf(ShopLine line, IEnumerable<Bought> bought, ShopTime time)
    {
        if (line.Stock is not { } stock) return null;
        var since = stock.Per switch
        {
            StockPer.Day => time.Day,
            StockPer.Week => DateOnly.FromDateTime(time.WeekStart.UtcDateTime),
            StockPer.Month => FirstOfMonth(time.Day),
            _ => DateOnly.MinValue,
        };
        long count = 0;
        foreach (var row in bought.Where(row => row.Line == line.Id))
        {
            if (row.Count < 1) throw new ArgumentException($"{row} cannot be", nameof(bought));
            if (row.Day >= since) count = checked(count + row.Count);
        }
        return Math.Max(0, stock.Count - count); // below 0: the stock was made smaller later
    }

    private static DateTimeOffset? NewStock(Shop shop, ShopLine line, ShopTime time)
    {
        DateTimeOffset? next = line.Stock?.Per switch
        {
            StockPer.Day => time.DayStart.AddDays(1),
            StockPer.Week => time.WeekStart.AddDays(7),
            StockPer.Month => time.DayStart.AddDays(FirstOfMonth(time.Day).AddMonths(1).DayNumber - time.Day.DayNumber),
            _ => null,
        };
        return next >= shop.Closes ? null : next;
    }

    private static DateOnly FirstOfMonth(DateOnly day) => new(day.Year, day.Month, 1);

    private long Most(string item) => rules.MostHeld.GetValueOrDefault(item, long.MaxValue);
}
