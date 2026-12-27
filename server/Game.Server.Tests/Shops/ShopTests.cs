using Game.Contracts;
using Game.Server.Box;
using Game.Server.Shops;
using Game.Server.Tests.Box;
using Grpc.Core;
using MessagePack;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Shops.ShopContents;
using static Game.Server.Tests.Shops.ShopSamples;

namespace Game.Server.Tests.Shops;

/// <summary>Looking and buying, through real calls and a real database.</summary>
[Collection(ServerTests.Name)]
public sealed class ShopTests : IClassFixture<ShopServer>, IDisposable
{
    private readonly TestServer _server;

    public ShopTests(ShopServer shops) => _server = shops.Server;

    private DateTimeOffset Now
    {
        set => _server.Clock().Now = value;
    }

    public void Dispose()
    {
        Now = Noon;
        GoLive(_server, Normal);
    }

    /// <summary>Two servers, sixteen phones, all at one moment, each with a request id of its own. Whoever was too late looks again.</summary>
    [Fact]
    public async Task StockHolds()
    {
        await using var second = await StartAsync(_server.Database, Noon);
        using var player = await _server.PlayerAsync(("medal", 10_000), ("mark", 10_000));
        foreach (var (line, stock, medals) in new[] { ("a_week", 3, 30), ("a_day", 5, 4), ("a_month", 2, 90), ("a_ever", 4, 60) })
        {
            var phones = Enumerable.Range(0, 16).Select(i => player.On(i % 2 == 0 ? _server : second)).ToArray();
            var requests = await Task.WhenAll(phones.Select(phone => phone.RequestAsync("arena", line)));
            Assert.Single(requests.Select(request => request.Seen).Distinct());
            var before = await MedalsAsync();
            var ended = await TogetherAsync(phones.Select((phone, i) => (Func<Task>)(() => phone.KeepBuyingAsync(requests[i]))));

            Assert.Equal((stock, 16 - stock), (ended.Count(how => how == "ok"), ended.Count(how => how == "shops_sold_out")));
            Assert.Equal(before - (stock * medals), await MedalsAsync());
            Assert.Equal((0, "shops_sold_out"), await LeftAsync(line));
            Assert.Equal(string.Join(',', Enumerable.Range(0, stock)), await ScalarAsync<string>(_server.Database,
                "SELECT string_agg(bought_before::text, ',' ORDER BY id) FROM shop_purchases WHERE player_id = @me AND line = @line", ("me", player.Id), ("line", line)));
            foreach (var phone in phones) phone.Dispose();
        }
        Assert.Equal(8, (await player.Phone.BoxAsync()).Items.Length); // four times two

        // One tick before the new day, week and month nothing is new, at the moment itself all of it. What is once for ever never is.
        foreach (var (line, again, stock) in new[] { ("a_day", "2027-01-08T04:00Z", 5L), ("a_week", "2027-01-11T04:00Z", 3L), ("a_month", "2027-02-01T04:00Z", 2L) })
        {
            Now = At(again).AddTicks(-1);
            Assert.Equal(0, (await LeftAsync(line)).Left);
            await player.RefusedAsync("shops_sold_out", await player.RequestAsync("arena", line));
            Now = At(again);
            Assert.Equal((stock, null), await LeftAsync(line));
            Assert.Equal(stock - 1, (await player.BuyAsync("arena", line)).Shop.Lines.Single(shown => shown.Id == line).Left);
        }
        Now = At("2037-01-07T12:00Z");
        Assert.Equal((0, "shops_sold_out"), await LeftAsync("a_ever"));

        async Task<(long Left, string? Refused)> LeftAsync(string line) => await player.LineAsync("arena", line) is var shown ? (shown.Left, shown.Refused) : default;
        async Task<long> MedalsAsync() => await ScalarAsync<long>(_server.Database, "SELECT amount FROM wallet WHERE player_id = @me AND item = 'medal'", ("me", player.Id));
    }

    /// <summary>All of them saw one page. Only the first may buy: the others would pay for a stock that is no longer the one they saw.</summary>
    [Fact]
    public async Task OnePageIsBoughtFromOnce()
    {
        await using var second = await StartAsync(_server.Database, Noon);
        using var player = await _server.PlayerAsync(("medal", 1_000));
        foreach (var line in new[] { "a_day", "a_gold" }) // also without a stock: a second tap is no second purchase
        {
            var phones = Enumerable.Range(0, 12).Select(i => player.On(i % 2 == 0 ? _server : second)).ToArray();
            var requests = await Task.WhenAll(phones.Select(phone => phone.RequestAsync("arena", line, 2)));
            var ended = await TogetherAsync(phones.Select((phone, i) => (Func<Task>)(() => phone.BuyAsync(requests[i]))));
            Assert.Equal((1, 11), (ended.Count(how => how == "ok"), ended.Count(how => how == "shops_changed")));
            foreach (var phone in phones) phone.Dispose();
        }
        Assert.Equal("gold 48, medal 982", await player.HasAsync()); // 2 x 11 + 2 x 13, 2 x 4 + 2 x 5
    }

    [Fact]
    public async Task TheSameRequestIsOnePurchase()
    {
        await using var second = await StartAsync(_server.Database, Noon);
        using var player = await _server.PlayerAsync(("medal", 100));
        using var there = player.On(second);
        var request = await player.RequestAsync("arena", "a_day", 2);
        var replies = await Task.WhenAll(Enumerable.Range(0, 12).Select(i => (i % 2 == 0 ? player : there).BuyAsync(request)));
        foreach (var reply in replies) Assert.Equivalent(replies[0], reply, strict: true);
        Assert.Equal("gold 22, medal 92", await player.HasAsync());

        // Also when the price is another one by now, and when the shop of an event has closed.
        GoLive(_server, With("a_day", line => line with { Price = [new("medal", 8)] }));
        Assert.Equivalent(replies[0], await player.BuyAsync(request), strict: true);
        await player.GiveAsync(("snowflake", 5));
        var last = await player.RequestAsync("snow_shop", "w_gold");
        var first = await player.BuyAsync(last);
        Now = At("2028-01-01T00:00Z");
        Assert.Equivalent(first, await player.BuyAsync(last), strict: true);
        Assert.Equal("gold 142, medal 92", await player.HasAsync());

        // One id with other content is no repeat.
        Now = Noon;
        foreach (var change in new Action<BuyRequest>[] { r => r.Count = 1, r => r.Line = "a_gold", r => r.Shop = "space", r => r.Seen = "x" })
        {
            var other = new BuyRequest { RequestId = request.RequestId, Shop = request.Shop, Line = request.Line, Count = request.Count, Seen = request.Seen };
            change(other);
            await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, () => player.BuyAsync(other));
        }
        Assert.Equal("gold 142, medal 92", await player.HasAsync());
    }

    /// <summary>Nobody pays anything else, gets anything else or uses up another stock than the page said.</summary>
    [Fact]
    public async Task PriceChanged()
    {
        using var player = await _server.PlayerAsync(("medal", 1_000), ("mark", 1_000));
        using var stranger = await _server.PlayerAsync(("medal", 50));
        var before = (await EverythingAsync(_server, player.Id), await EverythingAsync(_server, stranger.Id));
        var changes = new Func<ShopLine, ShopLine>[]
        {
            line => line with { Price = [new("medal", 31), new("mark", 7)] }, line => line with { Price = [new("medal", 29), new("mark", 7)] }, line => line with { Price = [new("medal", 30)] },
            line => line with { Gives = [new("break_stone", 1)] }, line => line with { Gives = [new("soul", 2)] },
            line => line with { Stock = new(2, StockPer.Week) }, line => line with { Stock = new(3, StockPer.Ever) }, line => line with { Stock = new(3, StockPer.Month) }, line => line with { Stock = null },
        };
        foreach (var change in changes)
        {
            GoLive(_server, Normal);
            var request = await player.RequestAsync("arena", "a_week");
            GoLive(_server, With("a_week", change));
            var refused = await player.RefusedAsync("shops_changed", request);
            Assert.Equivalent(await player.LineAsync("arena", "a_week"), refused!.Line, strict: true);
            Assert.NotEqual(request.Seen, refused.Line!.Seen);
            GoLive(_server, Normal);
        }
        // Another line may change. And without a page nobody buys.
        var good = await player.RequestAsync("arena", "a_week");
        foreach (var nonsense in new[] { "", "x", null!, new string('x', 20_000) })
            await player.RefusedAsync("shops_changed", new() { RequestId = Guid.NewGuid(), Shop = "arena", Line = "a_week", Count = 1, Seen = nonsense });
        Assert.Equal(before, (await EverythingAsync(_server, player.Id), await EverythingAsync(_server, stranger.Id)));
        GoLive(_server, With("a_day", line => line with { Price = [new("medal", 6)] }));
        await player.BuyAsync(good);
        Assert.Equal("break_stone 2, mark 993, medal 970", await player.HasAsync());

        // The new price is paid by whoever has seen it.
        await player.BuyAsync("arena", "a_day");
        Assert.Equal("break_stone 2, gold 11, mark 993, medal 964", await player.HasAsync());

        // The page is from yesterday: that stock is over, although as many are left.
        var old = await player.RequestAsync("snow_shop", "w_stone");
        var today = await player.RequestAsync("arena", "a_week");
        Now = At("2027-01-11T04:00Z");
        Assert.Equal(At("2027-01-18T04:00Z").ToUnixTimeMilliseconds(), (await player.RefusedAsync("shops_changed", today))!.Line!.NewStockAtMs);
        await player.RefusedAsync("wallet_not_enough", old); // one for the whole event did not change
    }

    [Fact]
    public async Task EveryFieldOfTheAnswer()
    {
        using var player = await _server.PlayerAsync(("medal", 100), ("mark", 15));
        await player.BuyAsync("arena", "a_day", 2);
        Now = Noon.AddMilliseconds(5);
        var reply = await player.BuyAsync("arena", "a_week", 2);

        Assert.Equal("Goods break_stone 4", BoxSamples.Show(reply.Received));
        Assert.Equal("break_stone 4, mark 1, medal 32", Show(reply.Received.Balances.Items));
        Assert.Equal((1_000, 1_000), (reply.UnitPlaces, reply.ItemPlaces));
        var page = reply.Shop;
        Assert.Equal((Noon.ToUnixTimeMilliseconds() + 5, "arena", 0L, 37), (page.NowMs, page.Shop.Id, page.Shop.ClosesAtMs, page.MostAtOnce));
        Assert.Equal(["a_week", "a_day", "a_month", "a_ever", "a_gold"], page.Lines.Select(line => line.Id));
        Assert.Equal([3, 5, 2, 4, 0], page.Lines.Select(line => line.Stock));
        Assert.Equal([StockEvery.Week, StockEvery.Day, StockEvery.Month, StockEvery.Ever, StockEvery.Day], page.Lines.Select(line => line.StockEvery));
        Assert.Equal([1L, 3L, 2L, 4L, 0L], page.Lines.Select(line => line.Left));
        Assert.Equal([Ms("2027-01-11T04:00Z"), Ms("2027-01-08T04:00Z"), Ms("2027-02-01T04:00Z"), 0L, 0L], page.Lines.Select(line => line.NewStockAtMs));
        Assert.Equal(["wallet_not_enough", null, "wallet_not_enough", "wallet_not_enough", null], page.Lines.Select(line => line.Refused));
        Assert.Equal(["mark 6", "", "medal 58", "medal 28", ""], page.Lines.Select(line => Show(line.Missing)));
        Assert.Equal(["medal 30, mark 7", "medal 4", "medal 90", "medal 60", "medal 5"], page.Lines.Select(line => Show(line.Price)));
        Assert.Equal(["break_stone 2", "gold 11", "crystals 3", "eq_1 2", "gold 13"], page.Lines.Select(line => Show(line.Gives)));
        Assert.Equal(5, page.Lines.Select(line => line.Seen).Distinct().Count());
        Assert.Equivalent(await player.PageAsync("arena"), page, strict: true); // the page says the same

        Assert.Equal("1 arena a_day 2027-01-07 2 0 [{\"Item\": \"medal\", \"Count\": 8}] [{\"Item\": \"gold\", \"Count\": 22}]; 2 arena a_week 2027-01-07 2 0 [{\"Item\": \"medal\", \"Count\": 60}, {\"Item\": \"mark\", \"Count\": 14}] [{\"Item\": \"break_stone\", \"Count\": 4}]",
            await ScalarAsync<string>(_server.Database,
                "SELECT string_agg(concat_ws(' ', id, shop, line, day, count, bought_before, costs, gives), '; ' ORDER BY id) FROM shop_purchases WHERE player_id = @me", ("me", player.Id)));
        Assert.Equal("Shops.Buy", await ScalarAsync<string>(_server.Database,
            "SELECT DISTINCT reason FROM wallet_ledger WHERE player_id = @me AND item IN ('gold', 'break_stone')", ("me", player.Id)));

        // An event shop says when it closes, and promises no stock for after that.
        var last = await player.PageAsync("kaeda_shop");
        Assert.Equal(("kaeda_shop", Ms(LastOfKaeda)), (last.Shop.Id, last.Shop.ClosesAtMs));
        Assert.Equal([(StockEvery.Event, 0L), (StockEvery.Day, Ms("2027-01-08T04:00Z"))], last.Lines.Select(line => (line.StockEvery, line.NewStockAtMs)));
        Now = At("2027-01-25T04:00Z");
        Assert.Equal(0, (await player.LineAsync("kaeda_shop", "k_soul")).NewStockAtMs);
    }

    [Fact]
    public async Task PlacesInTheBox()
    {
        using var player = await _server.PlayerAsync(("crystals", 30));
        using var stranger = await _server.PlayerAsync();
        var units = await player.BuyAsync("space", "s_units", 3);
        Assert.Equal((1_015, 1_000, 24L, ""), (units.UnitPlaces, units.ItemPlaces, units.Received.Balances.CrystalsFree, BoxSamples.Show(units.Received)));
        var items = await player.BuyAsync("space", "s_items", 2);
        Assert.Equal((1_015, 1_006, 8L, "Goods soul 2"), (items.UnitPlaces, items.ItemPlaces, items.Received.Balances.CrystalsFree, BoxSamples.Show(items.Received)));

        // 23 at most: 15 and 10 would be too many, 15 and 5 are not.
        Assert.Equal("unit_places", (await player.RefusedAsync("shops_no_room", await player.RequestAsync("space", "s_units", 2)))!.Full);
        Assert.Equal(1_020, (await player.BuyAsync("space", "s_units")).UnitPlaces);
        Assert.Equal("shops_no_room", (await player.LineAsync("space", "s_units")).Refused);
        var box = await player.Phone.BoxAsync();
        Assert.Equal((1_020, 1_006), (box.UnitPlaces, box.ItemPlaces));
        Assert.Equal("crystals_free 6, soul 2", await player.HasAsync());
        Assert.Equal(1_000, (await stranger.Phone.BoxAsync()).UnitPlaces);

        // They are real places.
        await BoxSamples.FillAsync(_server, player.Id, units: 1_019);
        Assert.Equal("Unit u4 1, UnitInMail u4 1", BoxSamples.Show(await player.Phone.GiveAsync(Gift.Unit("u4", 1), Gift.Unit("u4", 1))));
    }

    /// <summary>What does not fit waits in the mail. Nothing is paid for that does not arrive.</summary>
    [Fact]
    public async Task AFullBoxGoesToTheMail()
    {
        using var player = await _server.PlayerAsync(("medal", 200), ("kaeda_token", 200));
        await BoxSamples.FillAsync(_server, player.Id, units: 999, items: 997);
        var request = await player.RequestAsync("arena", "a_ever", 2);
        var reply = await player.BuyAsync(request);
        Assert.Equal("Item eq_1 1, Item eq_1 1, Item eq_1 1, ItemInMail eq_1 1", BoxSamples.Show(reply.Received));
        var mail = Assert.Single(await player.Phone.MailAsync());
        Assert.Equal(("Shops.Buy", mail.Id), (mail.Reason, reply.Received.Lines[3].MailId));
        await player.BuyAsync(request);

        var units = await player.BuyAsync("kaeda_shop", "k_copy", 3);
        Assert.Equal("Unit u4 1, UnitInMail u4 1, UnitInMail u4 1", BoxSamples.Show(units.Received));
        Assert.Equal((4, 1, 1), (units.Received.Lines[0].Unit!.Luck, units.Received.Lines[0].Unit!.Level, units.Received.Lines[0].Unit!.Tier)); // 4 stars
        Assert.Equal("kaeda_token 80, medal 80", await player.HasAsync());

        await ExecuteAsync(_server.Database, "DELETE FROM units WHERE player_id = @me AND unit = 'u4b'; DELETE FROM equipment WHERE player_id = @me AND item = 'eq_2'", ("me", player.Id));
        Assert.Empty((await player.Phone.ClaimAsync([.. (await player.Phone.MailAsync()).Select(m => m.Id)])).Left);
        var box = await player.Phone.BoxAsync();
        Assert.Equal((3, 4), (box.Units.Length, box.Items.Length));
    }

    /// <summary>One more of a unit that has every break is only tokens. Nobody pays for that without having seen it.</summary>
    [Fact]
    public async Task ACopyThatBecomesTokensIsSaidBefore()
    {
        using var player = await _server.PlayerAsync(("late_token", 9));
        await player.Phone.GiveAsync(Gift.Unit("u5", 1), Gift.Unit("u4", 1));
        Now = At("2027-02-11T00:00Z");
        await BreaksAsync(4);
        var before = await player.RequestAsync("late_shop", "late_copy");
        Assert.Empty((await player.LineAsync("late_shop", "late_copy")).Becomes);
        await BreaksAsync(5);
        // One that ascended before has room for two more, and the page does not call the copy tokens.
        await TierAsync(4);
        Assert.Empty((await player.LineAsync("late_shop", "late_copy")).Becomes);
        await TierAsync(2);
        var now = (await player.RefusedAsync("shops_changed", before))!.Line!;
        Assert.Equal("u5: dupe_token 30", string.Join(", ", now.Becomes.Select(unit => $"{unit.Unit}: {Show([unit.Gives])}"))); // 3 x 10
        var reply = await player.BuyAsync("late_shop", "late_copy");
        Assert.Equal("UnitAsTokens u5 10, UnitAsTokens u5 10, UnitAsTokens u5 10", BoxSamples.Show(reply.Received));
        Assert.Equal("dupe_token 30, late_token 7", await player.HasAsync());

        Task TierAsync(short tier) => ExecuteAsync(_server.Database, "UPDATE units SET tier = @tier WHERE player_id = @me AND unit = 'u5'", ("me", player.Id), ("tier", tier));

        Task BreaksAsync(int breaks) => ExecuteAsync(_server.Database, "UPDATE units SET breaks = @breaks WHERE player_id = @me AND unit = 'u5'", ("me", player.Id), ("breaks", breaks));
    }

    [Fact]
    public async Task EveryRefusalHasItsCodeAndChangesNothing()
    {
        using var player = await _server.PlayerAsync(("medal", 95), ("mark", 7), ("crystals", 100));
        using var stranger = await _server.PlayerAsync(("medal", 77));
        await player.BuyAsync("arena", "a_day", 3); // 12
        await player.BuyAsync("space", "s_items", 6); // 48, and 18 of 19 places
        var before = (await EverythingAsync(_server, player.Id), await EverythingAsync(_server, stranger.Id));
        var now = Noon.ToUnixTimeMilliseconds();

        foreach (var count in new[] { 0, -1, int.MinValue }) Assert.Equal("a_day", (await Try("shops_bad_count", "arena", "a_day", count))!.Line!.Id);
        foreach (var count in new[] { 38, int.MaxValue }) Assert.Equal("a_day", (await Try("shops_too_many_at_once", "arena", "a_day", count))!.Line!.Id);
        var left = (await Try("shops_not_enough_left", "arena", "a_day", 3))!;
        Assert.Equal((2L, now, 0, null), (left.Line!.Left, left.NowMs, left.Missing.Length, left.Full));
        var room = (await Try("shops_no_room", "space", "s_items", 1))!;
        Assert.Equal(("item_places", "shops_no_room", 0), (room.Full, room.Line!.Refused, room.Missing.Length));
        Assert.Equal("medal 7, mark 14", Show((await Try("wallet_not_enough", "arena", "a_week", 3))!.Missing)); // 83 of 90, 7 of 21
        Assert.Equal("medal 37", Show((await Try("wallet_not_enough", "arena", "a_ever", 2))!.Missing));
        var gone = (await Try("shops_line_gone", "arena", "s_units", 1, "x"))!;
        Assert.Equal((null, now), (gone.Line, gone.NowMs));
        Assert.Equal(now, (await Try("shops_closed", "gone", "gone_soul", 1, "x"))!.NowMs);
        Assert.Null(await Try("not_found", "nowhere", "a_day", 1, "x"));
        Assert.Null(await Try("not_found", null!, null!, 1, "x"));
        await Try("shops_line_gone", "arena", null!, 1, "x");
        await Refusal.IsAsync(StatusCode.NotFound, "not_found", () => player.PageAsync("nowhere"));
        await Refusal.IsAsync(StatusCode.InvalidArgument, "bad_request", () => player.PageAsync(null!));
        await Refusal.IsAsync(StatusCode.InvalidArgument, "bad_request", async () => await player.Shops.GetShop(null!));
        await Refusal.IsAsync(StatusCode.InvalidArgument, "bad_request", async () => await player.Shops.Buy(null!));
        await Refusal.IsAsync(StatusCode.FailedPrecondition, "shops_closed", () => player.PageAsync("gone"));
        Assert.Equal(before, (await EverythingAsync(_server, player.Id), await EverythingAsync(_server, stranger.Id)));

        await player.BuyAsync("arena", "a_day", 2);
        Assert.Equal(before.Item2, await EverythingAsync(_server, stranger.Id));
        Assert.Equal((0L, Ms("2027-01-08T04:00Z")), (await Try("shops_sold_out", "arena", "a_day", 1)) is { Line: { } line } ? (line.Left, line.NewStockAtMs) : default);
        Assert.Equal((5L, 0), ((await stranger.LineAsync("arena", "a_day")).Left, (await stranger.Phone.BoxAsync()).Items.Length));

        async Task<ShopsRefused?> Try(string code, string shop, string line, int count, string? seen = null) =>
            await player.RefusedAsync(code, new() { RequestId = Guid.NewGuid(), Shop = shop, Line = line, Count = count, Seen = seen ?? (await player.LineAsync(shop, line)).Seen });
    }

    /// <summary>Nobody finds out what is coming: neither from a list nor by guessing names.</summary>
    [Fact]
    public async Task WhatIsNotOpenYetIsNotThere()
    {
        using var player = await _server.PlayerAsync(("medal", 5), ("ice", 50));
        Assert.Equal(["arena 0", "space 0", $"kaeda_shop {Ms(LastOfKaeda)}", $"snow_shop {Ms("2027-01-26T15:30Z")}"], await ListAsync());
        Assert.Equal(Noon.ToUnixTimeMilliseconds(), (await player.Shops.GetShops()).NowMs);
        var opens = At("2027-01-09T09:30Z");
        foreach (var now in new[] { Noon, opens.AddTicks(-1) })
        {
            Now = now;
            foreach (var (shop, line) in new[] { ("soon", "soon_soul"), ("ice_shop", "ice_gold"), ("late_shop", "late_copy"), ("nowhere", "x") })
            {
                await Refusal.IsAsync(StatusCode.NotFound, "not_found", () => player.PageAsync(shop));
                Assert.Null(await player.RefusedAsync("not_found", new() { RequestId = Guid.NewGuid(), Shop = shop, Line = line, Count = 1, Seen = "x" }));
                Assert.Null((await player.RefusedAsync("shops_line_gone", new() { RequestId = Guid.NewGuid(), Shop = "arena", Line = line, Count = 1, Seen = "x" }))!.Line);
            }
            Assert.Equal(4, (await ListAsync()).Length);
        }
        Now = opens;
        Assert.Contains($"soon {Ms("2027-01-12T21:15Z")}", await ListAsync());
        await player.BuyAsync("soon", "soon_soul");
        Now = At("2027-01-12T21:15Z").AddTicks(-1);
        var late = await player.RequestAsync("soon", "soon_soul");
        await player.BuyAsync("soon", "soon_soul");
        Now = At("2027-01-12T21:15Z");
        await player.RefusedAsync("shops_closed", late);
        Assert.DoesNotContain(await ListAsync(), shop => shop.StartsWith("soon", StringComparison.Ordinal));
        Assert.Equal("ice 50, medal 3, soul 2", await player.HasAsync());

        async Task<string[]> ListAsync() => [.. (await player.Shops.GetShops()).Shops.Select(shop => $"{shop.Id} {shop.ClosesAtMs}")];
    }

    /// <summary>It was sent in time, but the player's lock came free only after the shop had closed. What counts is when it is done.</summary>
    [Fact]
    public async Task ItClosesWhileThePurchaseWaits()
    {
        using var player = await _server.PlayerAsync(("snowflake", 100));
        Now = At("2027-01-26T15:30Z").AddTicks(-1);
        var request = await player.RequestAsync("snow_shop", "w_gold");
        var before = await EverythingAsync(_server, player.Id);
        await using var source = NpgsqlDataSource.Create(_server.Database);
        await using var connection = await source.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("SELECT 1 FROM players WHERE id = @me FOR UPDATE", connection, transaction) { Parameters = { new("me", player.Id) } })
            await hold.ExecuteScalarAsync();
        var buying = player.BuyAsync(request);
        while (!buying.IsCompleted && await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM pg_locks WHERE NOT granted") == 0) await Task.Delay(20);
        Assert.False(buying.IsCompleted, "it did not wait, so this test proves nothing");
        Now = At("2027-01-26T15:30Z");
        await transaction.CommitAsync();
        await BoxSamples.RefusedAsync("shops_closed", () => buying);
        Assert.Equal(before, await EverythingAsync(_server, player.Id));

        Now = At("2027-01-26T15:30Z").AddTicks(-1);
        await player.BuyAsync(request); // the id is free again
        Assert.Equal("gold 120, snowflake 95", await player.HasAsync());
    }

    /// <summary>Something breaks after paying and before the end: a purchase that counts the same stock is already there.</summary>
    [Fact]
    public async Task WhatCannotBeRecordedIsNotCharged()
    {
        using var player = await _server.PlayerAsync(("medal", 100));
        await player.BuyAsync("arena", "a_day");
        await ExecuteAsync(_server.Database,
            """
            INSERT INTO shop_purchases (player_id, id, request_id, shop, line, seen, day, count, bought_before, costs, gives)
            VALUES (@me, 7, gen_random_uuid(), 'arena', 'a_gold', 'x', '2027-01-07', 1, 1, '[]', '[]')
            """, ("me", player.Id));
        var before = await EverythingAsync(_server, player.Id);
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => player.BuyAsync("arena", "a_gold"));
        Assert.Equal(before, await EverythingAsync(_server, player.Id));
        foreach (var sql in new[] { "UPDATE shop_purchases SET count = 9", "DELETE FROM shop_purchases", "TRUNCATE shop_purchases", "DELETE FROM event_leftovers", "UPDATE event_books SET kept_at = now()", "DELETE FROM event_books", "TRUNCATE event_books" })
            Assert.Equal(PostgresErrorCodes.RestrictViolation, (await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_server.Database, sql))).SqlState);
    }

    /// <summary>A refusal must fit into what a phone takes: hyper, which the app's network uses, reads 16 KB of trailers.</summary>
    [Fact]
    public async Task ARefusalIsSmall()
    {
        using var player = await _server.PlayerAsync();
        var refused = await player.RefusedAsync("wallet_not_enough", await player.RequestAsync("arena", "a_week"));
        Assert.InRange(MessagePackSerializer.Serialize(refused).Length, 1, 1_000);
    }

    private static long Ms(string time) => At(time).ToUnixTimeMilliseconds();
}
