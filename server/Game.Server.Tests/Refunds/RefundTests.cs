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
            var (before, proof) = (await HeldAsync(buyer), await buyer.PayAsync());
            var key = _shop.Google.Of(proof).Key;
            var at = _shop.Now;
            var said = Enumerable.Range(1, 5).Select(i => StoreRefund.OfShare(key, random.Next(4) * 33_333, at.AddSeconds(i))).ToArray();
            _shop.Now = at.AddSeconds(6);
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
        await SayAsync(proof, 10_000); // 2
        await TradeAsync(buyer, take: 14);
        await SayAsync(proof, 100_000);
        await SayAsync(proof, 60_000);
        await SayAsync(proof, 0);
        var mail = await buyer.Player.Phone.MailAsync();
        Assert.Equal(
            ["Refunds.Taken: crystals 2, taken 2, owed 0", "Refunds.Owed: crystals 24, taken 10, owed 14", "Refunds.StillOwed: crystals 11, taken 0, owed 3", "Refunds.Back: crystals 15, taken 0, owed 0"],
            mail.Reverse().Select(one => $"{one.Reason}: {string.Join(", ", one.Facts.Select(fact => $"{fact.Name} {fact.Count}"))}"));
        Assert.All(mail, one => Assert.Equal(("gold", 1L), (one.Things.Single().Id, one.Things.Single().Count))); // the mailbox carries none without a thing
        await buyer.Player.Phone.ClaimAsync([.. mail.Select(one => one.Id)]);

        // A share that is less than one crystal takes nothing, so there is nothing to tell.
        await SayAsync(proof, 1);
        Assert.Empty(await buyer.Player.Phone.MailAsync());

        // Every language that the app has says each of them, with its numbers.
        var files = Directory.GetFiles(Path.Combine(FeatureTests.ServerSource(), "..", "..", "strings"), "*.json", SearchOption.AllDirectories);
        var languages = files.Select(file => Path.GetFileName(file).Split('.')[^2]).Distinct().ToArray();
        Assert.Contains("en", languages);
        foreach (var language in languages)
        {
            var texts = files.Where(file => file.EndsWith($".{language}.json", StringComparison.Ordinal)).Select(File.ReadAllText).ToArray();
            foreach (var (reason, numbers) in new[] { ("taken", "crystals"), ("owed", "crystals owed"), ("stillowed", "crystals owed"), ("back", "crystals") })
            {
                var line = texts.Select(text => Regex.Match(text, $"\"home\\.gift\\.refunds_{reason}\": \"(.*)\"")).Single(match => match.Success).Groups[1].Value;
                Assert.Equal(numbers.Split(' '), Placeholder().Matches(line).Select(match => match.Groups[1].Value).Order());
            }
        }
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

    /// <summary>What a pull gives cannot go back, so its price in crystals does. T-111 brings the real one.</summary>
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
