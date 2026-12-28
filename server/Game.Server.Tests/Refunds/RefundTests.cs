using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Box;
using Game.Server.Privacy;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Game.Server.Tests.Box;
using Game.Server.Tests.Configs;
using Game.Server.Tests.Purchases;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Refunds;

/// <summary>When money goes back, what it gave goes back too, once, and nothing else is taken.</summary>
[Collection(ServerTests.Name)]
public sealed partial class RefundTests : IClassFixture<PurchaseServer>
{
    private readonly PurchaseServer _shop;
    private readonly PostgresFixture _postgres;

    public RefundTests(PurchaseServer shop, PostgresFixture postgres)
    {
        (_shop, _postgres) = (shop, postgres);
        (shop.Google.Before, shop.Apple.Before) = (null, null);
        shop.Now += TimeSpan.FromSeconds(1); // whatever is said in a test is newer than what was said before it
    }

    [Theory]
    [InlineData(PurchaseStore.Apple)]
    [InlineData(PurchaseStore.Google)]
    public async Task TakesCrystalsNeverUnits(PurchaseStore store)
    {
        using var buyer = await _shop.BuyerAsync();
        await buyer.Player.Phone.GiveAsync(Gift.Goods("gold", 700), Gift.Goods("crystals", 4), Gift.Unit("u06", 3));
        var units = await buyer.Player.RowAsync("units");
        var proof = await BuyAsync(buyer, store);
        await BuyAsync(buyer, store, "crystals_5"); // another one, 10 with its doubling, which stays
        Assert.Equal("36, 4, 0", await HasAsync(buyer));

        await SayAsync(proof, 100_000);
        Assert.Equal("10, 4, 0", await HasAsync(buyer)); // bought ones first

        // What was spent is owed. Not even now is a unit or gold touched.
        var other = await BuyAsync(buyer, store); // 13
        await TradeAsync(buyer, take: 20);
        Assert.Equal("7, 0, 0", await HasAsync(buyer));
        await SayAsync(other, 100_000);
        Assert.Equal("0, 0, 6", await HasAsync(buyer));
        Assert.Equal(units, await buyer.Player.RowAsync("units"));
        Assert.Equal(700, (await buyer.Player.Phone.Service<IWalletService>().GetWallet()).Items.Single(item => item.Item == "gold").Count);
        Assert.DoesNotContain(await LedgerProofTests.ProofAsync(_shop.Server), wrong => wrong.Player == buyer.Id);
    }

    [Fact]
    public async Task TwiceTakesOnce()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        await using var second = await PurchaseServer.OwnAsync(_postgres, shop.Server.Database); // the job runs on every server
        using var buyer = await shop.BuyerAsync();
        for (var run = 1; run <= 12; run++)
        {
            shop.Now = second.Now += TimeSpan.FromMinutes(1);
            await buyer.SparedAsync();
            var proof = await BuyAsync(buyer, PurchaseStore.Google);
            var (key, given) = (shop.Google.Of(proof).Key, run == 1 ? 26 : 13);
            Assert.Equal($"{given}, 0, 0", await HasAsync(buyer));
            var at = shop.Now;
            await Task.WhenAll(Enumerable.Range(0, 8).Select(i => Task.Run(async () =>
            {
                var job = JobOf(i % 2 == 0 ? shop : second);
                await job.SayAsync(StoreRefund.OfShare(key, 100_000, at.AddMilliseconds(i)), default);
                await job.RunOnceAsync(default);
            })));
            await SettledAsync(shop);
            Assert.Equal("0, 0, 0", await HasAsync(buyer));
            Assert.Equal(run, await CountAsync(shop, buyer, "refund_parts"));
            Assert.Equal(run, (await buyer.Player.Phone.MailAsync()).Length);
        }

        // Long after the request ids of the job are forgotten.
        await ExecuteAsync(shop.Server.Database, "DELETE FROM requests");
        shop.Now += TimeSpan.FromDays(9);
        await JobOf(shop).SayAsync(StoreRefund.OfPiecesLeft(await LastKeyAsync(shop), 0, shop.Now), default);
        await JobOf(shop).RunOnceAsync(default);
        Assert.Equal(("0, 0, 0", 12L), (await HasAsync(buyer), await CountAsync(shop, buyer, "refund_parts")));
    }

    /// <summary>After each table that a refund writes, the connection is gone, as if the server had died there.</summary>
    [Fact]
    public async Task CrashAnywhereTakesOnce()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres, null, ("Purchases:LookEverySeconds", "3600"));
        await ExecuteAsync(shop.Server.Database, "CREATE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_terminate_backend(pg_backend_pid()); PERFORM pg_sleep(1); RETURN NULL; END $$");
        using var buyer = await shop.BuyerAsync();
        foreach (var table in new[] { "privacy_purchases", "refund_parts", "wallet", "wallet_ledger", "crystals_owed", "crystals_taken_back", "mail", "requests", "refunds" })
        {
            shop.Now += TimeSpan.FromMinutes(5);
            await buyer.SparedAsync();
            var proof = await BuyAsync(buyer, PurchaseStore.Google);
            var given = await HeldAsync(buyer); // 26, and from the second on 13
            await shop.AllToldAsync();
            await TradeAsync(buyer, take: given - 5);
            await ExecuteAsync(shop.Server.Database, table == "refunds"
                ? "CREATE TRIGGER crash AFTER UPDATE ON refunds FOR EACH ROW WHEN (NEW.done_turn <> OLD.done_turn) EXECUTE FUNCTION crash()"
                : $"CREATE TRIGGER crash AFTER INSERT OR UPDATE ON {table} FOR EACH STATEMENT EXECUTE FUNCTION crash()");
            var (failed, spent) = (Failed(), await buyer.Player.RowAsync("privacy_purchases"));
            await JobOf(shop).SayAsync(StoreRefund.OfShare(shop.Google.Of(proof).Key, 100_000, shop.Now), default);
            await Data.Waits.UntilAsync(() => Task.FromResult(Failed() == failed + 1), $"the crash at {table}");
            await ExecuteAsync(shop.Server.Database, $"DROP TRIGGER crash ON {table}");
            Assert.Equal(("5, 0, 0", spent), (await HasAsync(buyer), await buyer.Player.RowAsync("privacy_purchases")));

            shop.Now += TimeSpan.FromMinutes(2);
            await JobOf(shop).RunOnceAsync(default);
            await SettledAsync(shop);
            Assert.Equal($"0, 0, {given - 5}", await HasAsync(buyer));
            await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", given - 5)); // paid off, for the next round
        }
        Assert.Equal((9, 9L), ((await buyer.Player.Phone.MailAsync()).Length, await CountAsync(shop, buyer, "refund_parts")));
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));

        int Failed() => shop.Log.Lines.Count(line => line.Contains("could not be settled", StringComparison.Ordinal));
    }

    [Fact]
    public async Task EarlyNoticeWaits()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        await SayAsync(proof, 50_000, settled: false);
        Assert.Equal(0, await JobOf(_shop).RunOnceAsync(default)); // nothing is there to take

        // Nobody calls the job here: the booking wakes it.
        Assert.Equal(26, (await buyer.DeliverAsync(proof)).Crystals);
        await SettledAsync(_shop);
        Assert.Equal("13, 0, 0", await HasAsync(buyer));

        // One that is held gave nothing, so there is nothing to take and nothing to try. Once it is given after all, there is.
        var held = await buyer.PayAsync();
        _shop.Google.Now(held, one => one with { Product = "crystals_999" });
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(held)).Outcome);
        await SayAsync(held, 100_000);
        Assert.Equal(0, await JobOf(_shop).RunOnceAsync(default));
        Assert.Equal((0, true), (await ScalarAsync<int>(_shop.Server.Database, "SELECT tries FROM refunds WHERE key = @key", ("key", _shop.Google.Of(held).Key.Key)),
            await ScalarAsync<bool>(_shop.Server.Database, "SELECT player_id = @me FROM refunds WHERE key = @key", ("key", _shop.Google.Of(held).Key.Key), ("me", buyer.Id))));
        _shop.Google.Now(held, one => one with { Product = "crystals_13" });
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(held)).Outcome);
        await SettledAsync(_shop);
        Assert.Equal("13, 0, 0", await HasAsync(buyer));

        // Apple paid a part back before the app brought it. The rest was paid, so the player gets it, also when it is brought twice.
        var part = await buyer.PayAsync(store: PurchaseStore.Apple);
        _shop.Apple.Now(part, one => one with { PaidBack = 50_000 });
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(part)).Outcome);
            await SettledAsync(_shop);
            Assert.Equal("20, 0, 0", await HasAsync(buyer)); // 7 of 13
        }
        await SayAsync(part, 100_000);
        Assert.Equal("13, 0, 0", await HasAsync(buyer));

        // The word that a refund was taken back can overtake the refund.
        await buyer.SparedAsync();
        var next = await buyer.PayAsync();
        var key = _shop.Google.Of(next).Key;
        await JobOf(_shop).SayAsync(StoreRefund.OfShare(key, 0, _shop.Now), default);
        await JobOf(_shop).SayAsync(StoreRefund.OfShare(key, 100_000, _shop.Now.AddMinutes(-1)), default);
        await buyer.DeliverAsync(next);
        await SettledAsync(_shop);
        Assert.Equal("26, 0, 0", await HasAsync(buyer));

        // A piece that was paid back before the booking was never given, so nothing goes for it. A later one does.
        var pieces = _shop.Google.Sell("crystals_13", await buyer.StartAsync(), _shop.Now, pieces: 2); // two are left of three
        key = _shop.Google.Of(pieces).Key;
        await JobOf(_shop).SayAsync(StoreRefund.OfPiecesLeft(key, 2, _shop.Now), default);
        await buyer.DeliverAsync(pieces);
        await SettledAsync(_shop);
        Assert.Equal("52, 0, 0", await HasAsync(buyer));
        _shop.Now += TimeSpan.FromSeconds(1);
        await JobOf(_shop).SayAsync(StoreRefund.OfPiecesLeft(key, 1, _shop.Now), default);
        await SettledAsync(_shop);
        Assert.Equal("39, 0, 0", await HasAsync(buyer));
    }

    [Fact]
    public async Task PartsAddUp()
    {
        using var buyer = await _shop.BuyerAsync();
        await buyer.DeliverAsync(await buyer.PayAsync());
        var proof = await BuyAsync(buyer, PurchaseStore.Apple); // 13, beside 26 of another one
        foreach (var (share, left) in new[] { (7_692, 39), (7_693, 38), (50_000, 33), (99_999, 27), (100_000, 26) }) // 0.99996, 1.00009, 6.5, 12.99
        {
            await SayAsync(proof, share);
            Assert.Equal($"{left}, 0, 0", await HasAsync(buyer));
        }
        await SayAsync(proof, 100_000);
        Assert.Equal("26, 0, 0", await HasAsync(buyer));
        Assert.Throws<ArgumentOutOfRangeException>(() => StoreRefund.OfShare(_shop.Apple.Of(proof).Key, 100_001, _shop.Now));
        Assert.Throws<ArgumentOutOfRangeException>(() => StoreRefund.OfPiecesLeft(_shop.Apple.Of(proof).Key, -1, _shop.Now));
        Assert.Equal(13, await SumAsync(buyer));
    }

    [Fact]
    public async Task ReversalRestores()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await BuyAsync(buyer, PurchaseStore.Apple); // 26
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 4));
        await TradeAsync(buyer, take: 14); // 16 paid are left
        Assert.Equal("16, 0, 0", await HasAsync(buyer));
        await SayAsync(proof, 40_000); // 10
        await SayAsync(proof, 100_000); // 16 more, 10 of them owed
        Assert.Equal("0, 0, 10", await HasAsync(buyer));
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 3));
        await SayAsync(proof, 0);
        Assert.Equal(("16, 3, 0", 499L), (await HasAsync(buyer), await buyer.UsedAsync()));
        await SayAsync(proof, 0);
        Assert.Equal("16, 3, 0", await HasAsync(buyer));

        // Only a part came back, and then all goes once more: each has a number of its own.
        await SayAsync(proof, 100_000);
        await SayAsync(proof, 40_000);
        Assert.Equal("6, 3, 0", await HasAsync(buyer));
        await SayAsync(proof, 100_000);
        Assert.Equal("0, 0, 7", await HasAsync(buyer));
        await SayAsync(proof, 0);
        Assert.Equal(("16, 3, 0", 0L), (await HasAsync(buyer), await SumAsync(buyer)));
        Assert.DoesNotContain(await LedgerProofTests.ProofAsync(_shop.Server), wrong => wrong.Player == buyer.Id);
    }

    /// <summary>Notices come late, twice and in any order. The newest word of the store counts.</summary>
    [Fact]
    public async Task AnyOrderSameEnd()
    {
        var random = new Random(108);
        using var buyer = await _shop.BuyerAsync();
        await buyer.DeliverAsync(await buyer.PayAsync()); // the double one
        for (var run = 0; run < 25; run++)
        {
            await buyer.SparedAsync();
            var (before, proof) = (await HeldAsync(buyer), await buyer.PayAsync());
            var key = _shop.Google.Of(proof).Key;
            var at = _shop.Now;
            var said = Enumerable.Range(1, 5).Select(i => StoreRefund.OfShare(key, random.Next(4) * 33_333, at.AddSeconds(i))).ToArray();
            _shop.Now = at.AddSeconds(6);
            _shop.Google.Now(proof, one => one with { PaidBack = said[^1].Share!.Value }); // the store tells the app the same
            var steps = said.Concat(said.Take(2)).Select(one => (Func<Task>)(() => JobOf(_shop).SayAsync(one, default)))
                .Append(async () => await buyer.DeliverAsync(proof)).Append(() => JobOf(_shop).RunOnceAsync(default)).OrderBy(_ => random.Next()).ToArray();
            foreach (var step in steps) await step();
            await SettledAsync(_shop);
            Assert.Equal(before + 13 - (13 * said[^1].Share!.Value / 100_000), await HeldAsync(buyer));
        }
    }

    [Fact]
    public async Task NoSecondDouble()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await BuyAsync(buyer, PurchaseStore.Google);
        await SayAsync(proof, 100_000);
        Assert.False((await buyer.OfferAsync()).IsDouble);
        var again = await buyer.DeliverAsync(await buyer.PayAsync());
        Assert.Equal((13, false), (again.Crystals, again.WasDouble));
        await SayAsync(proof, 0);
        Assert.Equal("39, 0, 0", await HasAsync(buyer));
    }

    [Fact]
    public async Task LimitAndDeletedAccounts()
    {
        using var buyer = await _shop.BuyerAsync();
        var (proof, other) = (await BuyAsync(buyer, PurchaseStore.Google), await BuyAsync(buyer, PurchaseStore.Apple, "crystals_5"));
        Assert.Equal(499 + 199, await buyer.UsedAsync());
        await SayAsync(proof, 50_000);
        Assert.Equal(250 + 199, await buyer.UsedAsync()); // 249.5 went back
        await SayAsync(proof, 100_000);
        Assert.Equal(199, await buyer.UsedAsync());
        await SayAsync(proof, 33_333);
        Assert.Equal(333 + 199, await buyer.UsedAsync());

        // The account goes. The book hears of it, and nothing else is written for somebody who is no more.
        await SettledAsync(_shop);
        Assert.True((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        string[] tables = ["wallet", "wallet_ledger", "crystals_owed", "crystals_taken_back", "refund_parts", "mail", "privacy_purchases"];
        var before = await RowsAsync();
        await SayAsync(other, 100_000);
        await SayAsync(proof, 0);
        Assert.Equal(before, await RowsAsync());
        Assert.Equal("100000 1, 0 4", await ScalarAsync<string>(_shop.Server.Database,
            "SELECT string_agg(share || ' ' || done_turn, ', ' ORDER BY store) FROM refunds WHERE player_id = @me AND done_turn = turn", ("me", buyer.Id)));

        async Task<string[]> RowsAsync()
        {
            var rows = new List<string>();
            foreach (var table in tables) rows.Add(await buyer.Player.RowAsync(table));
            return [.. rows];
        }
    }

    [Fact]
    public async Task ThePlayerIsTold()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await BuyAsync(buyer, PurchaseStore.Google);
        var steps = new (int Spend, int Share, string Reason, string Facts, string Says)[]
        {
            (0, 10_000, "Refunds.Taken", "crystals 2, moved 2, owed 0", "Refund: 2 crystals went back"),
            (14, 100_000, "Refunds.PartOwed", "crystals 24, moved 10, owed 14", "Refund: 10 crystals went back. You now owe 14"),
            (0, 60_000, "Refunds.OwedLess", "crystals 11, moved 0, owed 3", "Refund undone: you owe 11 less, now 3"),
            (0, 0, "Refunds.BackAndFree", "crystals 15, moved 12, owed 0", "Refund undone: 12 crystals are back. You owe nothing"),
            (0, 40_000, "Refunds.Taken", "crystals 10, moved 10, owed 0", "Refund: 10 crystals went back"),
            (0, 0, "Refunds.Back", "crystals 10, moved 10, owed 0", "Refund undone: 10 crystals are back"),
            (12, 50_000, "Refunds.AllOwed", "crystals 13, moved 0, owed 13", "Refund: you now owe 13 crystals"),
            (0, 0, "Refunds.Free", "crystals 13, moved 0, owed 0", "Refund undone: you owe nothing any more"),
        };
        var files = Directory.GetFiles(Path.Combine(FeatureTests.ServerSource(), "..", "..", "strings"), "*.json", SearchOption.AllDirectories);
        var languages = files.Select(file => Path.GetFileName(file).Split('.')[^2]).Distinct().ToArray();
        Assert.Contains("en", languages);
        foreach (var (spend, share, reason, facts, says) in steps)
        {
            if (spend > 0) await TradeAsync(buyer, take: spend);
            await SayAsync(proof, share);
            var mail = Assert.Single(await buyer.Player.Phone.MailAsync());
            Assert.Equal((reason, facts), (mail.Reason, string.Join(", ", mail.Facts.Select(fact => $"{fact.Name} {fact.Count}"))));
            Assert.Equal(("gold", 1L), (mail.Things.Single().Id, mail.Things.Single().Count)); // the mailbox carries none without a thing
            Assert.Equal(says, mail.Facts.Aggregate(TextOf("en", reason), (text, fact) => text.Replace($"{{{fact.Name}}}", fact.Count.ToString(), StringComparison.Ordinal)));
            // Every language that the app has says each of them, with the same numbers.
            Assert.All(languages, language => Assert.Equal(Numbers("en"), Numbers(language)));
            await buyer.Player.Phone.ClaimAsync(mail.Id);

            string[] Numbers(string language) => [.. Placeholder().Matches(TextOf(language, reason)).Select(match => match.Value).Order(StringComparer.Ordinal)];
        }

        // A share that is less than one crystal takes nothing, so there is nothing to tell.
        await SayAsync(proof, 1);
        Assert.Empty(await buyer.Player.Phone.MailAsync());

        string TextOf(string language, string reason) => files.Where(file => file.EndsWith($".{language}.json", StringComparison.Ordinal)).Select(File.ReadAllText)
            .Select(text => Regex.Match(text, $"\"home\\.gift\\.{reason.Replace('.', '_').ToLowerInvariant()}\": \"(.*)\"")).Single(match => match.Success).Groups[1].Value;
    }

    /// <summary>Google takes back what it did not hear of for three days. The player had the crystals by then.</summary>
    [Fact]
    public async Task WhatGoogleTakesBackByItselfGoesToo()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        shop.Google.Before = (what, _) => what == "close" ? throw new HttpRequestException("503") : Task.CompletedTask;
        using var buyer = await shop.BuyerAsync();
        var proof = await BuyAsync(buyer, PurchaseStore.Google);
        shop.Now += TimeSpan.FromDays(3);
        await JobOf(shop).SayAsync(StoreRefund.OfPiecesLeft(shop.Google.Of(proof).Key, 0, shop.Now), default);
        await SettledAsync(shop);
        Assert.Equal(("0, 0, 0", 0L), (await HasAsync(buyer), await buyer.UsedAsync()));
        shop.Google.Before = null;
        shop.Now += TimeSpan.FromHours(2);
        await shop.Closings.RunOnceAsync(default);
        await shop.AllToldAsync();
        Assert.Equal("0, 0, 0", await HasAsync(buyer));
    }

    /// <summary>One that cannot be settled is tried again, somebody is called, and the others do not wait for it.</summary>
    [Fact]
    public async Task OneBadOneStopsNobody()
    {
        await using var shop = await PurchaseServer.OwnAsync(_postgres);
        using var buyer = await shop.BuyerAsync();
        using var other = await shop.BuyerAsync();
        var (bad, good) = (await BuyAsync(buyer, PurchaseStore.Google), await BuyAsync(other, PurchaseStore.Google));
        await ExecuteAsync(shop.Server.Database, "UPDATE privacy_purchases SET id = 'gone' WHERE player_id = @me", ("me", buyer.Id));
        foreach (var proof in new[] { bad, good }) await JobOf(shop).SayAsync(StoreRefund.OfShare(shop.Google.Of(proof).Key, 100_000, shop.Now), default);
        for (var i = 1; i <= 7; i++)
        {
            await JobOf(shop).RunOnceAsync(default);
            // The server's own look may have taken it a moment before. Then that one is still at it.
            await Data.Waits.UntilAsync(() => Task.FromResult(shop.Log.Lines.Count(line => line.Contains("could not be settled", StringComparison.Ordinal)) == i), $"try {i}");
            shop.Now += TimeSpan.FromHours(1);
        }
        await Data.Waits.UntilAsync(async () => await HasAsync(other) == "0, 0, 0", "the good one");
        Assert.Equal(("26, 0, 0", "0, 0, 0"), (await HasAsync(buyer), await HasAsync(other)));
        Assert.Contains(shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("could not be settled", StringComparison.Ordinal));
        Assert.DoesNotContain(shop.Log.Lines, line => line.Contains(shop.Google.Of(bad).Key.Key, StringComparison.Ordinal)); // the token is a key

        await ExecuteAsync(shop.Server.Database, "UPDATE privacy_purchases SET id = (SELECT count_id::text FROM purchase_payments WHERE player_id = @me) WHERE player_id = @me", ("me", buyer.Id));
        shop.Now += TimeSpan.FromHours(2);
        await JobOf(shop).RunOnceAsync(default);
        await SettledAsync(shop);
        Assert.Equal("0, 0, 0", await HasAsync(buyer));
    }

    /// <summary>What a pull gives cannot go back, so its price in crystals does.</summary>
    [Fact]
    public async Task EachKindSaysWhatItTakes()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await BuyAsync(buyer, PurchaseStore.Google, "pull_11");
        await SayAsync(proof, 50_000);
        Assert.Equal("0, 0, 25", await HasAsync(buyer));
        await SayAsync(proof, 100_000);
        Assert.Equal("0, 0, 50", await HasAsync(buyer));
    }

    /// <summary>Support sees the refund, and the debt with its history.</summary>
    [Fact]
    public async Task SupportSeesIt()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await BuyAsync(buyer, PurchaseStore.Google);
        await TradeAsync(buyer, take: 20);
        await SayAsync(proof, 100_000);
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 5));
        await using var scope = _shop.Server.Services.CreateAsyncScope();
        var panels = scope.ServiceProvider.GetServices<IPlayerPanel>().ToDictionary(panel => panel.Title);
        var refund = Assert.Single((await panels["Refunds"].ReadAsync(buyer.Id, long.MaxValue, default)).Rows);
        Assert.Equal(["Google", "crystals_13", "26", ""], refund.Skip(1));
        var debt = await panels["Crystals owed"].ReadAsync(buyer.Id, long.MaxValue, default);
        Assert.Equal([("-5", "15"), ("+20", "20")], debt.Rows.Select(row => (row[1], row[2])));
        Assert.Equal("The money was paid back", debt.Rows[1][3]);

        await SayAsync(proof, 0);
        Assert.NotEqual("", Assert.Single((await panels["Refunds"].ReadAsync(buyer.Id, long.MaxValue, default)).Rows)[4]);
        using var other = await _shop.BuyerAsync();
        Assert.All(new[] { "Refunds", "Crystals owed" }, title => Assert.Empty(panels[title].ReadAsync(other.Id, long.MaxValue, default).Result.Rows));
    }

    /// <summary>
    /// Three pieces are held, one is paid back, and two are given. That one was never given, so whatever is said of it, and whenever, takes nothing.
    /// </summary>
    [Theory]
    [InlineData("before the first delivery")]
    [InlineData("before the second delivery")]
    [InlineData("after the booking")]
    public async Task APieceThatWasNeverGivenIsNotTaken(string said)
    {
        using var buyer = await _shop.BuyerAsync();
        var held = _shop.Google.Sell("crystals_999", await buyer.StartAsync(), _shop.Now, pieces: 3);
        var key = _shop.Google.Of(held).Key;
        if (said.Contains("first", StringComparison.Ordinal)) await LeftAsync(2);
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(held)).Outcome);
        if (said.Contains("second", StringComparison.Ordinal)) await LeftAsync(2);
        _shop.Google.Now(held, one => one with { Product = "crystals_13", Pieces = 2 });
        Assert.Equal(39, (await buyer.DeliverAsync(held)).Crystals); // two, and the first one doubled
        if (said.Contains("after", StringComparison.Ordinal)) await LeftAsync(2);
        await SettledAsync(_shop);
        Assert.Equal(("39, 0, 0", 998L), (await HasAsync(buyer), await buyer.UsedAsync()));
        await LeftAsync(1);
        Assert.Equal(("20, 0, 0", 499L), (await HasAsync(buyer), await buyer.UsedAsync()));
        await LeftAsync(0);
        Assert.Equal(("0, 0, 0", 0L), (await HasAsync(buyer), await buyer.UsedAsync()));
        await LeftAsync(2);
        Assert.Equal(("39, 0, 0", 998L), (await HasAsync(buyer), await buyer.UsedAsync()));

        async Task LeftAsync(int left)
        {
            _shop.Now += TimeSpan.FromSeconds(1);
            await JobOf(_shop).SayAsync(StoreRefund.OfPiecesLeft(key, left, _shop.Now), default);
            await SettledAsync(_shop);
        }
    }

    /// <summary>For the export: a word that came before the purchase belongs to somebody once the purchase does, also when that is only held.</summary>
    [Fact]
    public async Task AnEarlyNoticeGetsItsOwner()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        _shop.Google.Now(proof, one => one with { Product = "crystals_999" });
        await SayAsync(proof, 50_000);
        Assert.Equal("", await buyer.Player.RowAsync("refunds"));
        Assert.Equal(PurchaseOutcome.Held, (await buyer.DeliverAsync(proof)).Outcome);
        await JobOf(_shop).RunOnceAsync(default);
        Assert.NotEqual("", await buyer.Player.RowAsync("refunds"));
    }

    /// <summary>What makes no sense is no answer of the store: nothing is booked and nothing kept, and the app comes again.</summary>
    [Theory]
    [InlineData(-1, StoreState.Paid)]
    [InlineData(100_000, StoreState.Paid)]
    [InlineData(1, StoreState.Waits)]
    [InlineData(1, StoreState.Over)]
    public async Task APartThatMakesNoSenseIsLeftAlone(int paidBack, StoreState state)
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        _shop.Google.Now(proof, one => one with { PaidBack = paidBack, State = state });
        await Refusal.IsAsync(StatusCode.Unavailable, PurchasesErrorCodes.StoreAway, () => buyer.DeliverAsync(proof));
        Assert.Equal(("0, 0, 0", "", 0L), (await HasAsync(buyer), await buyer.Player.RowAsync("purchase_payments"),
            await ScalarAsync<long>(_shop.Server.Database, "SELECT count(*) FROM refunds WHERE key = @key", ("key", _shop.Google.Of(proof).Key.Key))));
    }

    /// <summary>Two answers of one moment: the same one counts, whichever comes first.</summary>
    [Theory]
    [InlineData(50_000, 100_000)]
    [InlineData(100_000, 50_000)]
    public async Task OfTwoAtOnceTheSameOneCounts(int first, int second)
    {
        using var buyer = await _shop.BuyerAsync();
        var key = _shop.Google.Of(await BuyAsync(buyer, PurchaseStore.Google)).Key;
        foreach (var share in new[] { first, second }) await JobOf(_shop).SayAsync(StoreRefund.OfShare(key, share, _shop.Now), default);
        await SettledAsync(_shop);
        Assert.Equal("0, 0, 0", await HasAsync(buyer));
    }

    /// <summary>A clock that is ahead must not shut out what the store says later.</summary>
    [Fact]
    public async Task AWordFromTheFutureCountsFromNow()
    {
        using var buyer = await _shop.BuyerAsync();
        var proof = await BuyAsync(buyer, PurchaseStore.Google);
        await JobOf(_shop).SayAsync(StoreRefund.OfShare(_shop.Google.Of(proof).Key, 100_000, _shop.Now.AddDays(400)), default);
        await SettledAsync(_shop);
        await SayAsync(proof, 0);
        Assert.Equal("26, 0, 0", await HasAsync(buyer));
    }

    /// <summary>Tried as the owner of the tables and superuser.</summary>
    [Theory]
    [InlineData("DELETE FROM refunds")]
    [InlineData("TRUNCATE refunds CASCADE")]
    [InlineData("UPDATE refunds SET key = 'another'")]
    [InlineData("UPDATE refunds SET done_turn = 0 WHERE player_id = @me")]
    [InlineData("DELETE FROM refund_parts")]
    [InlineData("UPDATE refund_parts SET crystals = 1 WHERE player_id = @me")]
    public async Task WhatIsWrittenStays(string sql)
    {
        using var buyer = await _shop.BuyerAsync();
        await SayAsync(await BuyAsync(buyer, PurchaseStore.Google), 100_000);
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(_shop.Server.Database, sql, ("me", buyer.Id)));
    }

    private static RefundJob JobOf(PurchaseServer shop) => shop.Server.Services.GetRequiredService<RefundJob>();

    private static async Task<string> BuyAsync(Buyer buyer, PurchaseStore store, string offer = "crystals_13")
    {
        var proof = await buyer.PayAsync(offer, store);
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(proof)).Outcome);
        return proof;
    }

    /// <summary>The store says how much of it is paid back now.</summary>
    private async Task SayAsync(string proof, int share, bool settled = true)
    {
        _shop.Now += TimeSpan.FromSeconds(1);
        await JobOf(_shop).SayAsync(StoreRefund.OfShare(_shop.Store(proof.Contains("Apple", StringComparison.Ordinal) ? PurchaseStore.Apple : PurchaseStore.Google).Of(proof).Key, share, _shop.Now), default);
        if (settled) await SettledAsync(_shop);
    }

    /// <summary>The server does it by itself, a moment later.</summary>
    private static Task SettledAsync(PurchaseServer shop) => Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database,
        "SELECT count(*) FROM refunds JOIN purchase_payments p USING (store, sandbox, key) WHERE turn > done_turn AND p.step = 1") == 0, "a refund was not settled");

    private static async Task<string> HasAsync(Buyer buyer)
    {
        var now = await buyer.Player.Phone.Service<IWalletService>().GetWallet();
        return $"{now.CrystalsPaid}, {now.CrystalsFree}, {now.CrystalsOwed}";
    }

    private static async Task<long> HeldAsync(Buyer buyer) => await buyer.CrystalsAsync() is var (paid, free) ? paid + free : 0;

    private static Task TradeAsync(Buyer buyer, long take) => CrystalsOwedTests.TradeAsync(buyer.Player.Phone, take: take);

    private static Task<long> CountAsync(PurchaseServer shop, Buyer buyer, string table) =>
        ScalarAsync<long>(shop.Server.Database, $"SELECT count(*) FROM {table} WHERE player_id = @me", ("me", buyer.Id));

    private Task<long> SumAsync(Buyer buyer) =>
        ScalarAsync<long>(_shop.Server.Database, "SELECT coalesce(sum(crystals), 0)::bigint FROM refund_parts WHERE player_id = @me AND undone_at IS NULL", ("me", buyer.Id));

    private static async Task<StoreKey> LastKeyAsync(PurchaseServer shop) =>
        new(PurchaseStore.Google, false, await ScalarAsync<string>(shop.Server.Database, "SELECT key FROM refunds ORDER BY said_at DESC LIMIT 1"));

    [GeneratedRegex(@"\{(\w+)\}")]
    private static partial Regex Placeholder();
}
