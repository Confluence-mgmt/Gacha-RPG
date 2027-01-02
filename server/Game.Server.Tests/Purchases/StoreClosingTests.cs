using Game.Contracts;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Purchases;

[Collection(ServerTests.Name)]
public sealed class StoreClosingTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData(PurchaseStore.Apple)]
    [InlineData(PurchaseStore.Google)]
    public async Task TriesUntilItWorks(PurchaseStore name)
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        var store = shop.Store(name);
        var (down, tries, bookedFirst) = (true, 0, true);
        store.Before = async (what, _) =>
        {
            if (what == "check") return;
            // Another connection sees it only after the commit.
            if (await shop.CountAsync("purchase_payments") != 1 || await shop.CountAsync("wallet_ledger") != 1) bookedFirst = false;
            tries++;
            if (down) throw new HttpRequestException("503");
        };
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync(store: name);
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(proof)).Outcome); // the player does not wait for that
        await Data.Waits.UntilAsync(() => Task.FromResult(tries == 1), "the first try");

        var paid = shop.Now;
        while (shop.Now < paid.AddHours(23))
        {
            var before = tries;
            shop.Now += TimeSpan.FromMinutes(60); // never longer apart than that
            Assert.Equal(0, await shop.Closings.RunOnceAsync(default));
            await Data.Waits.UntilAsync(() => Task.FromResult(tries == before + 1), "the next try"); // the server's own look may have taken it a moment before
            Assert.Equal(0, await shop.Closings.RunOnceAsync(default)); // and not all the time either
            Assert.Equal(before + 1, tries);
        }
        Assert.Contains(shop.Log.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains("was not told", StringComparison.Ordinal));
        Assert.DoesNotContain(shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
        shop.Now = paid.AddHours(24); // two days before Google takes it back
        await shop.Closings.RunOnceAsync(default);
        Assert.Contains(shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("was not told", StringComparison.Ordinal));

        down = false;
        shop.Now += TimeSpan.FromMinutes(60);
        Assert.Equal(1, await shop.Closings.RunOnceAsync(default));
        Assert.Equal((0, true), (await shop.CountAsync("purchase_closings"), bookedFirst));
        await buyer.DeliverAsync(proof); // brings no new note
        Assert.Equal(1, store.Calls.Count(call => call == $"close {store.Of(proof).Key.Key}"));
        Assert.Equal((26, 0), await buyer.CrystalsAsync());
    }

    /// <summary>The server died after it told the store and before it could note that: the store hears it twice, which does no harm.</summary>
    [Fact]
    public async Task TellsAgainAfterACrash()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        await ExecuteAsync(shop.Server.Database,
            """
            CREATE FUNCTION crash() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_terminate_backend(pg_backend_pid()); PERFORM pg_sleep(1); RETURN NULL; END $$;
            CREATE TRIGGER crash AFTER DELETE ON purchase_closings FOR EACH STATEMENT EXECUTE FUNCTION crash();
            """);
        using var buyer = await shop.BuyerAsync();
        await buyer.DeliverAsync(await buyer.PayAsync());
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Log.Lines.Any(line => line.Contains("not all told", StringComparison.Ordinal))), "the crash");
        Assert.Equal(1, await shop.CountAsync("purchase_closings"));
        await ExecuteAsync(shop.Server.Database, "DROP TRIGGER crash ON purchase_closings");
        shop.Now += TimeSpan.FromHours(1);
        Assert.Equal(1, await shop.Closings.RunOnceAsync(default));
        Assert.Equal((0, 2), (await shop.CountAsync("purchase_closings"), shop.Google.Calls.Count(call => call.StartsWith("close", StringComparison.Ordinal))));
    }

    /// <summary>
    /// The server died between the booking and the telling. The next one finds the note by itself, at its start or at a later look: here nobody buys and nobody
    /// wakes its job. Else the note would lie until the next purchase, and Google takes the money back after three days.
    /// </summary>
    [Fact]
    public async Task ANewServerTellsWhatTheOldOneDidNot()
    {
        string database, close;
        StandInStore google;
        await using (var old = await PurchaseServer.OwnAsync(postgres))
        {
            await old.TellNobodyAsync(); // it dies before it comes to that
            using var buyer = await old.BuyerAsync();
            var proof = await buyer.PayAsync();
            Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(proof)).Outcome);
            (database, google, close) = (old.Server.Database, old.Google, $"close {old.Google.Of(proof).Key.Key}");
            Assert.Equal((1L, 0), (await old.CountAsync("purchase_closings"), google.Calls.Count(call => call == close)));
        }
        await using var next = await PurchaseServer.OwnAsync(postgres, database, ("Purchases:LookEverySeconds", "1"));
        next.Google.Instead = google; // it is the same store. Only now: its look at the start found nobody there, as with a store that is down
        next.Now = DateTimeOffset.UtcNow.AddHours(1); // so the next try is due
        await next.AllToldAsync();
        Assert.Equal(1, google.Calls.Count(call => call == close));
    }

    /// <summary>Two servers look at the same moment, each several times. Every purchase is told once, and by one of them.</summary>
    [Fact]
    public async Task TwoServersTellEachOnce()
    {
        const int Count = 12;
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Server.Database);
        await shop.TellNobodyAsync();
        await second.TellNobodyAsync();
        second.Google.Instead = shop.Google;
        shop.Google.Before = (what, cancel) => what == "close" ? Task.Delay(20, cancel) : Task.CompletedTask; // the others look meanwhile
        using var buyer = await shop.BuyerAsync();
        var closes = new List<string>();
        for (var i = 0; i < Count; i++)
        {
            var proof = await buyer.PayAsync("crystals_5");
            await buyer.DeliverAsync(proof);
            closes.Add($"close {shop.Google.Of(proof).Key.Key}");
        }
        Assert.Equal(Count, await shop.CountAsync("purchase_closings"));

        var told = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => (i % 2 == 0 ? shop : second).Closings.RunOnceAsync(default)));

        Assert.Equal(closes.Order(StringComparer.Ordinal), shop.Google.Calls.Where(call => call.StartsWith("close", StringComparison.Ordinal)).Order(StringComparer.Ordinal));
        Assert.Equal((Count, 0L), (told.Sum(), await shop.CountAsync("purchase_closings")));
    }

    /// <summary>Two servers, and only one has the settings of the stores. The other one takes no turn, which would put off the next try.</summary>
    [Fact]
    public async Task AServerWithoutTheStoreTakesNothing()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:LookEverySeconds", "3600"));
        await using var without = await PurchaseServer.OwnAsync(postgres, shop.Server.Database, (StandInStoresFeature.On.Name, null!), ("Purchases:LookEverySeconds", "3600"));
        shop.Google.Before = (what, _) => what == "close" ? throw new HttpRequestException("503") : Task.CompletedTask;
        using var buyer = await shop.BuyerAsync();
        await buyer.DeliverAsync(await buyer.PayAsync());
        await Data.Waits.UntilAsync(async () => await ScalarAsync<int>(shop.Server.Database, "SELECT tries FROM purchase_closings") == 1, "the first try");
        without.Now = shop.Now += TimeSpan.FromHours(1);
        Assert.Equal(0, await without.Closings.RunOnceAsync(default));
        Assert.Equal(1, await ScalarAsync<int>(shop.Server.Database, "SELECT tries FROM purchase_closings"));
        shop.Google.Before = null;
        Assert.Equal(1, await shop.Closings.RunOnceAsync(default));
        // It still calls somebody, if nobody has the settings.
        shop.Google.Before = (what, _) => what == "close" ? throw new HttpRequestException("503") : Task.CompletedTask;
        await buyer.DeliverAsync(await buyer.PayAsync());
        without.Now += TimeSpan.FromDays(2);
        await without.Closings.RunOnceAsync(default);
        Assert.Contains(without.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("was not told", StringComparison.Ordinal));
    }

    /// <summary>One that can never be told does not stand in the way of the others, and a store that is away is not asked for each of them.</summary>
    [Fact]
    public async Task OneBadOneStopsNobody()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        shop.Google.Before = (what, _) => what == "close" ? throw new HttpRequestException("503") : Task.CompletedTask;
        using var buyer = await shop.BuyerAsync();
        for (var i = 0; i < 7; i++)
        {
            await buyer.DeliverAsync(await buyer.PayAsync());
            await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM purchase_closings WHERE tries = 0") == 0, "each first try");
        }
        shop.Now += TimeSpan.FromHours(1);
        await shop.Closings.RunOnceAsync(default);
        Assert.Equal(5, await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM purchase_closings WHERE tries = 2"));
        await buyer.DeliverAsync(await buyer.PayAsync(store: PurchaseStore.Apple));
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Apple.Calls.Any(call => call.StartsWith("close", StringComparison.Ordinal))), "the other store");
    }

    /// <summary>
    /// Apple is down with 400 purchases, or does not answer at all. Google hears of a new one all the same, and somebody is called because of
    /// Apple, also for what was never tried yet.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ABrokenStoreDelaysNoOther(bool hangs)
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:StoreSeconds", "60"));
        using var buyer = await shop.BuyerAsync();
        // Every purchase makes Apple's line look again, and what it tries gets a new next time: a look between the new time and the alarm hid five of
        // the 400 from it, now and then. So after its failures Apple does not answer any more: its line stands inside that call and changes nothing.
        var (asked, failures) = (0, hangs ? 0 : 5);
        shop.Apple.Before = async (what, cancel) =>
        {
            if (what == "check") return;
            if (Interlocked.Increment(ref asked) > failures) await Task.Delay(Timeout.Infinite, cancel);
            throw new HttpRequestException("503");
        };
        for (var i = 0; i < 400; i++) shop.Apple.Now(shop.Apple.Sell("crystals_5", null, shop.Now), one => one with { Key = one.Key with { Key = $"a{i}" } });
        await ExecuteAsync(shop.Server.Database,
            """
            INSERT INTO purchase_payments (store, sandbox, key, player_id, count_id, product, offer, pieces, step, cents, crystals, doubled, paid_at, booked_at)
            SELECT 1, false, 'a' || i, @me, gen_random_uuid(), 'crystals_5', 'crystals_5', 1, 1, 199, 5, false, @now, @now FROM generate_series(0, 399) i
            """, ("me", buyer.Id), ("now", shop.Now.ToUniversalTime()));
        await ExecuteAsync(shop.Server.Database, "INSERT INTO purchase_closings SELECT store, sandbox, key, player_id, product, false, paid_at, 0, @now FROM purchase_payments", ("now", shop.Now.AddMinutes(-1).ToUniversalTime()));

        shop.Closings.Wake();
        await Data.Waits.UntilAsync(() => Task.FromResult(Volatile.Read(ref asked) >= (hangs ? 1 : 5)), "Apple, until it is enough");
        var proof = await buyer.PayAsync();
        await buyer.DeliverAsync(proof);
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Google.Calls.Contains($"close {shop.Google.Of(proof).Key.Key}")), "Google");
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM purchase_closings WHERE store = 2") == 0, "the note that Google knows"); // else Google rings too

        await Data.Waits.UntilAsync(() => Task.FromResult(Volatile.Read(ref asked) == failures + 1), "Apple's line, until it stands still");

        Assert.DoesNotContain(shop.Log.Lines, IsAlarm);
        shop.Now += TimeSpan.FromHours(24);
        await shop.Closings.AlarmAsync(default);
        var line = Assert.Single(shop.Log.Lines, IsAlarm);
        Assert.Contains("Apple was not told", line);
        Assert.Contains("400 purchases", line);
        await shop.Closings.AlarmAsync(default);
        Assert.Single(shop.Log.Lines, IsAlarm); // not one each minute
        shop.Now += TimeSpan.FromHours(1);
        await shop.Closings.AlarmAsync(default);
        Assert.Equal(2, shop.Log.Lines.Count(IsAlarm));

        static bool IsAlarm(string line) => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("was not told", StringComparison.Ordinal);
    }

    /// <summary>More that can never be told than one look tries: a new one is told all the same.</summary>
    [Fact]
    public async Task ANewOneComesBeforeOldFailures()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        shop.Google.Before = (what, _) => what == "close" ? throw new HttpRequestException("503") : Task.CompletedTask;
        using var buyer = await shop.BuyerAsync();
        var proof = "";
        for (var i = 0; i < 7; i++)
        {
            await buyer.DeliverAsync(proof = await buyer.PayAsync());
            await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM purchase_closings WHERE tries = 0") == 0, "each first try");
        }
        var tries = 0;
        shop.Google.Before = (what, _) => what != "close" ? Task.CompletedTask : Interlocked.Increment(ref tries) == 1 ? Task.CompletedTask : throw new HttpRequestException("400"); // only the first one asked is good
        // The last one is as new as if it had just been booked, and the others are due since longer. In one step, so that no look comes between.
        await ExecuteAsync(shop.Server.Database, "UPDATE purchase_closings SET tries = CASE WHEN key = @key THEN 0 ELSE tries END, next_at = CASE WHEN key = @key THEN @now ELSE @before END",
            ("key", shop.Google.Of(proof).Key.Key), ("now", shop.Now.ToUniversalTime()), ("before", shop.Now.AddMinutes(-1).ToUniversalTime()));
        await shop.Closings.RunOnceAsync(default);
        await Data.Waits.UntilAsync(() => Task.FromResult(Volatile.Read(ref tries) >= 6), "one look");
        Assert.Contains($"close {shop.Google.Of(proof).Key.Key}", shop.Google.Calls);
    }

    /// <summary>A store whose clock is ahead, or that says nonsense, must not put the alarm off.</summary>
    [Fact]
    public async Task ATimeInTheFutureDoesNotSilenceTheAlarm()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        shop.Google.Before = (what, _) => what == "close" ? throw new HttpRequestException("503") : Task.CompletedTask;
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        shop.Google.Now(proof, one => one with { PaidAt = DateTimeOffset.MaxValue });
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(proof)).Outcome);
        Assert.Equal(2, await ScalarAsync<long>(shop.Server.Database, "SELECT (SELECT count(*) FROM purchase_payments WHERE paid_at = @now) + (SELECT count(*) FROM purchase_closings WHERE paid_at = @now)", ("now", shop.Now.ToUniversalTime())));
        shop.Now += TimeSpan.FromHours(24);
        await shop.Closings.RunOnceAsync(default);
        Assert.Contains(shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("was not told", StringComparison.Ordinal));
    }

    /// <summary>The number of a test can be that of a real purchase. That the store knows of one says nothing about the other.</summary>
    [Fact]
    public async Task ASandboxNumberIsAnotherOne()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var test = shop.Apple.Of(shop.Apple.Sell("crystals_5", null, shop.Now, sandbox: true)).Key; // the store knows only this one
        await ExecuteAsync(shop.Server.Database,
            """
            INSERT INTO purchase_payments (store, sandbox, key, player_id, count_id, product, offer, pieces, step, cents, crystals, doubled, paid_at, booked_at)
            SELECT 1, sandbox, @key, @me, gen_random_uuid(), 'crystals_5', 'crystals_5', 1, 1, 199, 5, false, @now, @now FROM unnest(ARRAY[true, false]) AS sandbox
            """, ("key", test.Key), ("me", buyer.Id), ("now", shop.Now.ToUniversalTime()));
        await ExecuteAsync(shop.Server.Database, "INSERT INTO purchase_closings SELECT store, sandbox, key, player_id, product, false, paid_at, 0, @now FROM purchase_payments", ("now", shop.Now.ToUniversalTime()));
        await shop.Closings.RunOnceAsync(default);
        await Data.Waits.UntilAsync(async () => await shop.CountAsync("purchase_closings") == 1, "the one that the store knows");
        Assert.False(await ScalarAsync<bool>(shop.Server.Database, "SELECT sandbox FROM purchase_closings"));
        Assert.Equal($"close {test.Key}", Assert.Single(shop.Apple.Calls));
    }

    /// <summary>
    /// Brought days after it was paid, as when a phone was off. While the store is being told for the first time nobody is called, however
    /// long ago the payment was. If that does not end well soon, somebody is.
    /// </summary>
    [Fact]
    public async Task TheFirstTryIsNotTooLate()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:StoreSeconds", "60"));
        using var buyer = await shop.BuyerAsync();
        var asked = 0;
        shop.Google.Before = async (what, cancel) =>
        {
            if (what == "check") return;
            Interlocked.Increment(ref asked);
            await Task.Delay(Timeout.Infinite, cancel);
        };
        await buyer.DeliverAsync(shop.Google.Sell("crystals_13", null, shop.Now.AddDays(-2)));
        await Data.Waits.UntilAsync(() => Task.FromResult(Volatile.Read(ref asked) == 1), "the first try");
        await shop.Closings.AlarmAsync(default);
        Assert.Equal(0, Rang());
        shop.Now += TimeSpan.FromMinutes(6); // the next try was due after one, and nobody made it
        await shop.Closings.AlarmAsync(default);
        Assert.Equal(1, Rang());

        // The clock was ahead by two hours and is put right. It must not be silent until it was there once more.
        shop.Now -= TimeSpan.FromHours(2);
        await ExecuteAsync(shop.Server.Database, "UPDATE purchase_closings SET tries = 3");
        await shop.Closings.AlarmAsync(default);
        Assert.Equal(2, Rang());
        await shop.Closings.AlarmAsync(default);
        Assert.Equal(2, Rang());

        int Rang() => shop.Log.Lines.Count(line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("was not told", StringComparison.Ordinal));
    }
}
