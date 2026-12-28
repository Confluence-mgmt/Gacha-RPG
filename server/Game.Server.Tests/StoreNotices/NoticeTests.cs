using System.Net;
using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Box;
using Game.Server.Purchases;
using Game.Server.Refunds;
using Game.Server.StoreNotices;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Purchases;
using Game.Server.Tests.StoreApple;
using Game.Server.Tests.StoreGoogle;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.StoreNotices;

/// <summary>What the stores tell comes late, twice, in any order, to any server. In the end the player has what was paid, once.</summary>
[Collection(ServerTests.Name)]
public sealed class NoticeTests(PostgresFixture postgres)
{
    [Fact]
    public async Task KeptThenHandledOnce()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Shop.Server.Database, NoticeShop.SettingsOf(shop.Apple, shop.Google));
        using var buyer = await shop.Shop.BuyerAsync();

        // What cannot be kept is not called heard.
        var paid = await shop.PayAppleAsync(buyer);
        var body = shop.Apple.Notice("ONE_TIME_CHARGE", paid);
        await ExecuteAsync(shop.Shop.Server.Database, "ALTER TABLE store_notices RENAME TO gone");
        Assert.Equal(HttpStatusCode.ServiceUnavailable, await shop.KnockAsync(body));
        await ExecuteAsync(shop.Shop.Server.Database, "ALTER TABLE gone RENAME TO store_notices");

        // Once it is heard it is there, before anybody asked Apple, and the player never opens the app.
        var free = new TaskCompletionSource();
        shop.Apple.Trouble = async _ =>
        {
            await free.Task;
            return false;
        };
        Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(body));
        Assert.Equal((1, 0), (await shop.OpenAsync(), await shop.Shop.CountAsync("purchase_payments")));
        free.SetResult();
        shop.Apple.Trouble = null;

        // The same one, again and again, at both servers.
        var otherDoor = second.Server.Services.GetRequiredService<AppleDoor>().Address!;
        foreach (var answer in await Task.WhenAll(Enumerable.Range(0, 10).Select(i => shop.KnockAsync(body, door: i % 2 == 0 ? otherDoor : shop.Door)))) Assert.Equal(HttpStatusCode.OK, answer);
        await Task.WhenAll(shop.Notices.RunOnceAsync(default), second.Server.Services.GetRequiredService<NoticeJob>().RunOnceAsync(default));
        await shop.SettleAsync();
        Assert.Equal((1, 1), (await shop.CountAsync(), shop.Apple.Calls.Count(call => call.StartsWith("get", StringComparison.Ordinal))));
        await NoticeShop.HasAsync(buyer, 26, 499);
        await shop.Shop.AllToldAsync();
        Assert.Contains($"finish real {StandInApple.IdOf(paid)}", shop.Apple.Calls);

        // The app comes at last, and gets the first answer.
        Assert.Equal((PurchaseOutcome.Given, 26), await buyer.DeliverAsync(shop.Apple.Proof(paid), PurchaseStore.Apple) is var receipt ? (receipt.Outcome, receipt.Crystals) : default);
        await NoticeShop.HasAsync(buyer, 26, 499);
        // Nobody can bring an old notice back to life.
        shop.Now += TimeSpan.FromDays(9);
        await ExecuteAsync(shop.Shop.Server.Database, "DELETE FROM requests; DELETE FROM store_notices");
        Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(body));
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 26, 0); // another month
    }

    /// <summary>After each table that a notice writes the connection is gone, as if the server had died there. A part of the money went back before.</summary>
    [Theory]
    [InlineData("refunds")]
    [InlineData("purchase_payments")]
    [InlineData("purchase_starts")]
    [InlineData("privacy_purchases")]
    [InlineData("wallet")]
    [InlineData("purchase_closings")]
    [InlineData("requests")]
    [InlineData("refund_parts")]
    [InlineData("store_notices")]
    public async Task CrashAnywhereGivesOnce(string table)
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var paid = await shop.PayAppleAsync(buyer);
        shop.Apple.Refund(paid, 50_000);
        var repair = await shop.CrashAtAsync(table);
        Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(shop.Apple.Notice("REFUND", paid)));
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Shop.Log.Lines.Any(line => line.Contains("could not be handled", StringComparison.Ordinal)
            || line.Contains("could not be settled", StringComparison.Ordinal) || line.Contains("were not all handled", StringComparison.Ordinal))), "the crash");
        await repair();
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 13, 250);
        Assert.Equal((1, 1), (await shop.Shop.CountAsync("purchase_payments"), await shop.Shop.CountAsync("refund_parts")));
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Shop.Server));
    }

    /// <summary>
    /// The store goes from one state to the next, and tells of each: twice, in any order, some only when all is over, to two servers of which one
    /// has a clock that is ahead. The app brings the purchase at some moment, or never. The end is always what the last state says.
    /// </summary>
    [Theory]
    [InlineData(PurchaseStore.Apple, 109)]
    [InlineData(PurchaseStore.Google, 110)]
    public async Task AnyOrderSameEnd(PurchaseStore name, int seed)
    {
        var random = new Random(seed);
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:LookEverySeconds", "3600"));
        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Server.Database, ("Purchases:LookEverySeconds", "3600"));
        var ahead = TimeSpan.FromSeconds(20);
        second.Server.Services.GetRequiredService<DailyKnobs>().Off = ahead;
        using var buyer = await shop.BuyerAsync();
        await buyer.Player.Phone.GiveAsync(Gift.Goods("crystals", 1000));
        var store = shop.Store(name);
        // Both servers ask one and the same store.
        second.Store(name).Instead = store;
        PurchaseServer[] servers = [shop, second];
        await GivesAsync(await buyer.PayAsync(store: name)); // the double one
        for (var run = 0; run < 40; run++)
        {
            var (before, used) = (await HeldAsync(buyer), await buyer.UsedAsync());
            const int Pieces = 3;
            await buyer.SparedAsync();
            var id = await buyer.StartAsync(store: name);
            var isWaiting = name == PurchaseStore.Google && random.Next(2) == 0;
            var proof = store.Sell("crystals_13", id, shop.Now, isWaiting ? StoreState.Waits : StoreState.Paid, Pieces);
            var key = store.Of(proof).Key;
            var states = new List<(StoreState State, int Left)>();
            if (isWaiting) states.Add((StoreState.Waits, Pieces));
            if (isWaiting && random.Next(4) == 0) states.Add((StoreState.Over, 0)); // never paid
            else
                for (var i = random.Next(1, 5); i > 0; i--) states.Add(random.Next(4) switch { 0 => (StoreState.Paid, 1), 1 => (StoreState.Paid, 2), 2 => (StoreState.Over, 0), _ => (StoreState.Paid, Pieces) });

            var told = new List<StoreNotice>();
            foreach (var (state, left) in states)
            {
                shop.Now = second.Now += TimeSpan.FromSeconds(random.Next(1, 15));
                store.Now(proof, one => one with
                {
                    State = state,
                    PaidBack = name == PurchaseStore.Apple && state == StoreState.Paid ? (Pieces - left) * 33_333 : 0,
                    PiecesLeft = name == PurchaseStore.Google && state == StoreState.Paid && left < Pieces ? left : null,
                });
                // One says what it is about, and is right, but another one tells only that something is.
                var notice = new StoreNotice(name, $"{Guid.NewGuid()}", told.Count == 0 ? (name == PurchaseStore.Apple ? "ONE_TIME_CHARGE" : "one_time_1") : "REFUND", shop.Now) { Key = key.Key, Sandbox = name == PurchaseStore.Apple ? false : null };
                told.AddRange([notice, notice]);
                for (var i = random.Next(3); i > 0 && told.Count > 0; i--) await StepAsync();
            }
            while (told.Count > 0) await StepAsync();
            for (var tries = 0; await OpenAsync() > 0; tries++)
            {
                Assert.True(tries < 60, "a notice is never done");
                shop.Now = second.Now += TimeSpan.FromMinutes(1);
                foreach (var server in servers) await JobOf(server).RunOnceAsync(default);
            }
            for (var tries = 0; await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM refunds JOIN purchase_payments p USING (store, sandbox, key) WHERE turn > done_turn AND p.step = 1") > 0; tries++)
            {
                // The time has to go on: said by the server that is ahead, it is due only in twenty seconds.
                Assert.True(tries < 60, "a refund was not settled");
                foreach (var server in servers) await server.Server.Services.GetRequiredService<RefundJob>().RunOnceAsync(default);
                await Task.Delay(20);
                shop.Now = second.Now += TimeSpan.FromMinutes(1);
            }

            var (end, stays) = states[^1];
            var (crystals, cents) = end != StoreState.Paid ? (0, end == StoreState.Waits ? 499 * Pieces : 0) : name == PurchaseStore.Google ? (13 * stays, 499 * stays)
                : (39 - (39 * (Pieces - stays) * 33_333 / 100_000), 1497 - (1497 * (Pieces - stays) * 33_333 / 100_000));
            Assert.True((before + crystals, used + cents) == (await HeldAsync(buyer), await buyer.UsedAsync()),
                $"run {run}: {string.Join(", ", states)} gave {await HeldAsync(buyer) - before} crystals for {await buyer.UsedAsync() - used} cents and not {crystals} for {cents}");

            async Task StepAsync()
            {
                var i = random.Next(told.Count);
                await JobOf(servers[random.Next(2)]).KeepAsync([told[i]], default);
                told.RemoveAt(i);
                if (random.Next(2) == 0) await JobOf(servers[random.Next(2)]).RunOnceAsync(default);
                if (random.Next(6) == 0) await buyer.DeliverAsync(proof, name);
            }
        }
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));

        Task<long> OpenAsync() => ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM store_notices WHERE done_at IS NULL");

        async Task GivesAsync(string proof) => Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(proof)).Outcome);
    }

    /// <summary>
    /// One server asked while the money was gone, and is slow to say so. Another one asks after it came back, and nothing is known yet. That
    /// "nothing is paid back" has to be kept, or the slow word would take the crystals for good.
    /// </summary>
    [Fact]
    public async Task ASlowWordDoesNotUndoANewerOne()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var paid = await shop.PayAppleAsync(buyer);
        await buyer.DeliverAsync(shop.Apple.Proof(paid), PurchaseStore.Apple);
        var before = shop.Now;
        shop.Now += TimeSpan.FromSeconds(5);
        Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(shop.Apple.Notice("REFUND_REVERSED", paid)));
        await shop.SettleAsync();
        await shop.Shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfShare(new(PurchaseStore.Apple, false, StandInApple.IdOf(paid)), StoreRefund.Whole, before), default);
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 26, 499);
    }

    /// <summary>The store is away for four days. Nothing is lost, it is not asked all the time, somebody is called, and the other store goes on.</summary>
    [Fact]
    public async Task AStoreThatIsAwayForDays()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        shop.Apple.Trouble = async http =>
        {
            await StandInApple.SayAsync(http, 503, "");
            return true;
        };
        List<JsonObject> paid = [];
        for (var i = 0; i < 7; i++)
        {
            paid.Add(await shop.PayAppleAsync(buyer));
            Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(shop.Apple.Notice("ONE_TIME_CHARGE", paid[^1])));
        }
        await Data.Waits.UntilAsync(() => Task.FromResult(!shop.Apple.Calls.IsEmpty), "the first try");
        for (var hour = 0; hour < 96; hour++)
        {
            shop.Now += TimeSpan.FromHours(1);
            await shop.Notices.RunOnceAsync(default);
            if (hour == 22) Assert.DoesNotContain(shop.Shop.Log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
        }
        Assert.InRange(shop.Apple.Calls.Count, 96 * 5, (96 * 5) + 20); // five of them each hour
        Assert.Equal(7, await shop.OpenAsync());
        Assert.InRange(shop.Shop.Log.Lines.Count(line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("notices of Apple", StringComparison.Ordinal)), 70, 75);

        var token = await shop.PayGoogleAsync(buyer, "crystals_5");
        shop.Google.Tell(StandInGoogle.Bought(token, 1, shop.Now));
        Assert.Equal(1, await shop.Fetch.RunOnceAsync(default));
        await Data.Waits.UntilAsync(async () => await shop.OpenAsync() == 7, "Google's");
        shop.Apple.Trouble = null;
        shop.Now += TimeSpan.FromHours(1);
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 10 + 26 + (6 * 13), 199 + (7 * 499));
    }

    /// <summary>The account is gone and nobody brings a phone. Google gives the money back, Apple's is written down for support, and nobody gets anything.</summary>
    [Fact]
    public async Task ForAnAccountThatIsGone()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var (apple, google) = (await shop.PayAppleAsync(buyer), await shop.PayGoogleAsync(buyer, "crystals_5"));
        shop.Now += TimeSpan.FromMinutes(61);
        await shop.Shop.Starts.RunOnceAsync(default);
        Assert.True((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        var wallet = await buyer.Player.RowAsync("wallet_ledger");
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(shop.Apple.Notice("ONE_TIME_CHARGE", apple)));
            shop.Google.Tell(StandInGoogle.Bought(google, 1, shop.Now));
            await shop.Fetch.RunOnceAsync(default);
            await shop.SettleAsync();
        }
        Assert.Equal("1 2 4, 2 3 4", await ScalarAsync<string>(shop.Shop.Server.Database, "SELECT string_agg(store || ' ' || step || ' ' || reason, ', ' ORDER BY store) FROM purchase_payments"));
        await shop.Shop.AllToldAsync();
        Assert.Equal("CANCELLED", shop.Google.Of(google).State);
        Assert.Equal((wallet, ""), (await buyer.Player.RowAsync("wallet_ledger"), await buyer.Player.RowAsync("privacy_purchases")));
        Assert.DoesNotContain(shop.Apple.Calls, call => call.StartsWith("finish", StringComparison.Ordinal));
    }

    /// <summary>Tests without money give nothing, but to testers.</summary>
    [Fact]
    public async Task TheSandboxGivesNothing()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(shop.Apple.Notice("ONE_TIME_CHARGE", await shop.PayAppleAsync(buyer, sandbox: true))));
        var test = shop.Google.Sell("crystals_5", await buyer.StartAsync("crystals_5"), shop.Now, test: true);
        shop.Google.Tell(StandInGoogle.Bought(test, 1, shop.Now));
        await shop.Fetch.RunOnceAsync(default);
        await shop.SettleAsync();
        await NoticeShop.HasAsync(buyer, 0, 499 + 199);
        Assert.Equal(0, await shop.Shop.CountAsync("purchase_payments"));
        Assert.Contains(shop.Apple.Calls, call => call.StartsWith("get sandbox", StringComparison.Ordinal));
    }

    /// <summary>Only "this proves nothing" ends a notice. Any other no is a fault of ours or of the moment: the money was taken, so it is tried again.</summary>
    [Fact]
    public async Task AnotherNoDoesNotEndIt()
    {
        await using var shop = await NoticeShop.StartAsync(postgres, RefusingPulls.On);
        using var buyer = await shop.Shop.BuyerAsync();
        // What it gives refuses with the same status as the desk does for what proves nothing.
        var paid = await shop.PayAppleAsync(buyer, "pull_1");
        Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(shop.Apple.Notice("ONE_TIME_CHARGE", paid)));
        await shop.Notices.RunOnceAsync(default);
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Shop.Log.Lines.Any(line => line.Contains("could not be handled, try 1", StringComparison.Ordinal))), "the first try");
        Assert.Equal((1, 0), (await shop.OpenAsync(), await shop.Shop.CountAsync("purchase_payments")));
    }

    /// <summary>A notice of which nobody knows the player stays free: the look at them locks only those of which it is known by now.</summary>
    [Fact]
    public async Task NobodysNoticesAreNotLocked()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var (nobodys, known) = (shop.Google.Sell("crystals_13", null, shop.Now, order: false), shop.Google.Sell("crystals_5", null, shop.Now, order: false));
        foreach (var token in new[] { nobodys, known }) shop.Google.Tell(StandInGoogle.Bought(token, 1, shop.Now));
        await shop.Fetch.RunOnceAsync(default);
        await shop.SettleAsync();
        await buyer.DeliverAsync(known, PurchaseStore.Google);
        // Whoever was locked or written anew shows it in the row: xmax is the transaction that locked it, and ctid is its place in the table.
        const string Row = "SELECT ctid::text || ' ' || xmax::text FROM store_notices ORDER BY number LIMIT 1", Known = "SELECT string_agg((player_id IS NOT NULL)::text, ', ' ORDER BY number) FROM store_notices";
        await ExecuteAsync(shop.Shop.Server.Database, "CREATE TABLE copied AS SELECT * FROM store_notices; DELETE FROM store_notices; INSERT INTO store_notices OVERRIDING SYSTEM VALUE SELECT * FROM copied; UPDATE store_notices SET player_id = NULL; DROP TABLE copied");
        await ExecuteAsync(shop.Shop.Server.Database, "VACUUM FULL store_notices");
        var before = await ScalarAsync<string>(shop.Shop.Server.Database, Row);
        Assert.Equal("false, false", await ScalarAsync<string>(shop.Shop.Server.Database, Known));
        await shop.Notices.RunOnceAsync(default);
        Assert.Equal(("false, true", before), (await ScalarAsync<string>(shop.Shop.Server.Database, Known), await ScalarAsync<string>(shop.Shop.Server.Database, Row)));
    }

    /// <summary>Without our id only the app can say whose it is. Until then nothing is given and nothing goes back.</summary>
    [Fact]
    public async Task WithoutOurIdItWaitsForTheApp()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var token = shop.Google.Sell("crystals_13", null, shop.Now, order: false);
        shop.Google.Tell(StandInGoogle.Bought(token, 1, shop.Now));
        await shop.Fetch.RunOnceAsync(default);
        await shop.SettleAsync();
        Assert.Equal((0, "PURCHASED"), (await shop.Shop.CountAsync("purchase_payments"), shop.Google.Of(token).State));
        Assert.Equal(PurchaseOutcome.Given, (await buyer.DeliverAsync(token, PurchaseStore.Google)).Outcome);
        await NoticeShop.HasAsync(buyer, 26, 499);
    }

    /// <summary>No phone is there that could say a country, so "not from here" is not known: it is held for the app and not paid back for good.</summary>
    [Fact]
    public async Task WithoutAPhoneNobodyKnowsTheCountry()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync(country: "BR"); // nothing random there. The player may have come home since
        var id = await buyer.StartAsync();
        await buyer.DeliverAsync(shop.Google.Sell("crystals_13", id, shop.Now), PurchaseStore.Google);
        var token = shop.Google.Sell("pull_1", id, shop.Now); // a second one with one id: the gate is asked
        shop.Google.Tell(StandInGoogle.Bought(token, 1, shop.Now));
        await shop.Fetch.RunOnceAsync(default);
        await shop.SettleAsync();
        Assert.Equal((2, 8), (await PaymentAsync("step"), await PaymentAsync("reason")));
        Assert.Equal("PURCHASED", shop.Google.Of(token).State);
        Assert.Equal(PurchaseOutcome.MoneyBack, (await buyer.DeliverAsync(token, PurchaseStore.Google)).Outcome); // here is one, and it is still there

        Task<int> PaymentAsync(string column) => ScalarAsync<int>(shop.Shop.Server.Database, $"SELECT {column}::int FROM purchase_payments WHERE key = @key", ("key", token));
    }

    /// <summary>The card and the starter pack come without the app too. Of the pack a second one is one too many, and its money goes back.</summary>
    [Fact]
    public async Task TheCardAndTheStarterPackArrive()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var (card, pack) = (await shop.PayGoogleAsync(buyer, "monthly_card"), await shop.PayGoogleAsync(buyer, "starter_pack"));
        await TellAsync(card, pack);
        await NoticeShop.HasAsync(buyer, 10 + 30, 2 * 499);
        Assert.Equal((1, 1), (await shop.Shop.CountAsync("monthly_cards"), await shop.Shop.CountAsync("starter_packs")));

        var second = shop.Google.Sell("starter_pack", null, shop.Now);
        shop.Google.Now(second, one => one["obfuscatedExternalAccountId"] = $"{(string?)PurchaseOf(pack)["obfuscatedExternalAccountId"]}");
        await TellAsync(second);
        await shop.Shop.AllToldAsync();
        Assert.Equal("CANCELLED", shop.Google.Of(second).State);
        await NoticeShop.HasAsync(buyer, 40, 2 * 499);

        async Task TellAsync(params string[] tokens)
        {
            foreach (var token in tokens) shop.Google.Tell(StandInGoogle.Bought(token, 1, shop.Now));
            await shop.Fetch.RunOnceAsync(default);
            await shop.SettleAsync();
        }

        JsonObject PurchaseOf(string token)
        {
            JsonObject? found = null;
            shop.Google.Now(token, one => found = one);
            return found!;
        }
    }

    [Fact]
    public async Task NoPlayDataLeaves()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var paid = await shop.PayAppleAsync(buyer);
        await buyer.DeliverAsync(shop.Apple.Proof(paid), PurchaseStore.Apple);
        var id = await buyer.StartAsync("crystals_5");
        await buyer.DeliverAsync(shop.Google.Sell("crystals_5", id, shop.Now), PurchaseStore.Google);
        await shop.Shop.AllToldAsync();
        var (apple, google) = (shop.Apple.Calls.ToArray(), shop.Google.Calls.ToArray());

        Assert.Equal(HttpStatusCode.OK, await shop.KnockAsync(shop.Apple.Notice("CONSUMPTION_REQUEST", paid, says => says["data"]!["consumptionRequestReason"] = "UNINTENDED_PURCHASE")));
        shop.Google.Tell(StandInGoogle.Notice(shop.Now, "pendingRefundReviewNotification", new()
        {
            ["version"] = "1.0",
            ["pendingRefundToken"] = "a-secret-word",
            ["orderId"] = "GPA.1234-5678-9012-34567",
            ["refundReason"] = 7,
            ["obfuscatedAccountId"] = id.ToString(),
        }));
        await shop.Fetch.RunOnceAsync(default);
        await shop.SettleAsync();
        shop.Now += TimeSpan.FromDays(2); // Apple waits 12 hours for an answer, Google 24
        await shop.Notices.RunOnceAsync(default);

        Assert.Equal(apple, shop.Apple.Calls); // not even asked, and nothing sent
        Assert.Equal((0, 0), (shop.Apple.Lost.Count, shop.Google.Calls.Except(google).Count(call => call is not ("pull " or "ack "))));
        await using var scope = shop.Shop.Server.Services.CreateAsyncScope();
        var panel = scope.ServiceProvider.GetServices<IPlayerPanel>().Single(one => one.Title == "Questions of the stores");
        var rows = (await panel.ReadAsync(buyer.Id, long.MaxValue, default)).Rows;
        Assert.Equal([("Google", "refund_review", "GPA.1234-5678-9012-34567", "crystals_5"), ("Apple", "CONSUMPTION_REQUEST", "UNINTENDED_PURCHASE", "crystals_13")],
            rows.Select(row => (row[1], row[2], row[3], row[4])));
        Assert.DoesNotContain("a-secret-word", await ScalarAsync<string>(shop.Shop.Server.Database, "SELECT string_agg(n::text, ' ') FROM store_notices n"), StringComparison.Ordinal);
        await NoticeShop.HasAsync(buyer, 36, 698);
    }

    /// <summary>
    /// The loops of the job run beside each other, each with one connection. Here the watch waits for an old row that somebody holds while a store
    /// begins its next round: the watch for a second connection must not take the two for one piece of work. It speaks when the server ends.
    /// </summary>
    [Fact]
    public async Task EachLoopHasOneConnection()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        await shop.Notices.KeepAsync([new(PurchaseStore.Apple, "old", "TEST", shop.Now)], default);
        await shop.SettleAsync();
        await ExecuteAsync(shop.Shop.Server.Database, "UPDATE store_notices SET done_at = '2000-01-01Z'");
        await using var other = new Npgsql.NpgsqlConnection(shop.Shop.Server.Database + ";Pooling=false");
        await other.OpenAsync();
        await using (var hold = new Npgsql.NpgsqlCommand("BEGIN; SELECT FROM store_notices FOR UPDATE", other)) await hold.ExecuteNonQueryAsync();

        await using var second = await PurchaseServer.OwnAsync(postgres, shop.Shop.Server.Database, ("Purchases:LookEverySeconds", "3600"));
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Shop.Server.Database,
            "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE 'DELETE FROM store_notices%'") == 1, "the watch waits");
        await JobOf(second).KeepAsync([new(PurchaseStore.Google, "new", "TEST", shop.Now)], default);
        await Data.Waits.UntilAsync(async () => await shop.OpenAsync() == 0, "the store goes on meanwhile");
    }

    /// <summary>
    /// The account is deleted and its notices with it. The job then fetches the last day once more: the deleted player must not come back with
    /// them, and one that slipped in at the moment of the deletion goes at night.
    /// </summary>
    [Fact]
    public async Task ADeletedPlayerDoesNotComeBack()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var paid = await shop.PayAppleAsync(buyer);
        await shop.KnockAsync(shop.Apple.Notice("ONE_TIME_CHARGE", paid));
        await shop.SettleAsync();
        Assert.Equal(1, await shop.CountAsync("player_id IS NOT NULL"));
        Assert.True((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        Assert.Equal(0, await shop.CountAsync());

        shop.Now += TimeSpan.FromHours(6);
        await shop.CatchUp.RunOnceAsync(default);
        await shop.SettleAsync();
        await shop.Notices.RunOnceAsync(default);
        Assert.Equal((1, 0), (await shop.CountAsync("kind = 'ONE_TIME_CHARGE'"), await shop.CountAsync("player_id IS NOT NULL")));

        await ExecuteAsync(shop.Shop.Server.Database, "UPDATE store_notices SET player_id = @me", ("me", buyer.Id));
        shop.Now += TimeSpan.FromDays(1);
        await shop.Notices.RunOnceAsync(default);
        Assert.Equal(0, await shop.CountAsync("player_id IS NOT NULL"));
    }

    /// <summary>Handled when nobody knew whose it was. Later the app brings the purchase, and the notice is that player's, in the export too.</summary>
    [Fact]
    public async Task ItsPlayerIsKnownLater()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        using var buyer = await shop.Shop.BuyerAsync();
        var token = shop.Google.Sell("crystals_13", null, shop.Now);
        shop.Google.Tell(StandInGoogle.Bought(token, 1, shop.Now));
        await shop.Fetch.RunOnceAsync(default);
        await shop.SettleAsync();
        await shop.Notices.RunOnceAsync(default);
        Assert.Equal(1, await shop.CountAsync("player_id IS NULL"));
        await buyer.DeliverAsync(token, PurchaseStore.Google);
        await shop.Notices.RunOnceAsync(default);
        Assert.NotEqual("", await buyer.Player.RowAsync("store_notices"));
    }

    /// <summary>
    /// A server whose clock is ahead asks while half is paid back, and its answer is slow. Meanwhile all is paid back, and another server asks and
    /// says so. The slow one must not count as the newer word because of its clock: all servers go by the clock of the database.
    /// </summary>
    [Fact]
    public async Task AClockThatIsAheadDoesNotMakeAnOldWordNew()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:LookEverySeconds", "3600"));
        await using var ahead = await PurchaseServer.OwnAsync(postgres, shop.Server.Database, ("Purchases:LookEverySeconds", "3600"));
        ahead.Server.Services.GetRequiredService<DailyKnobs>().Off = TimeSpan.FromSeconds(20);
        ahead.Apple.Instead = shop.Apple;
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync(store: PurchaseStore.Apple);
        await buyer.DeliverAsync(proof);
        var key = shop.Apple.Of(proof).Key.Key;

        var (hasAnswer, goOn) = (new TaskCompletionSource(), new TaskCompletionSource());
        ahead.Apple.OnTheWay = async () =>
        {
            hasAnswer.TrySetResult();
            await goOn.Task;
        };
        shop.Apple.Now(proof, one => one with { PaidBack = 50_000 });
        await JobOf(ahead).KeepAsync([About(key, "half", "REFUND", shop)], default);
        await hasAnswer.Task.WaitAsync(Data.Waits.Soon);
        shop.Now = ahead.Now += TimeSpan.FromSeconds(1);
        shop.Apple.Now(proof, one => one with { State = StoreState.Over, PaidBack = 0 });
        await JobOf(shop).KeepAsync([About(key, "all", "REFUND", shop)], default);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM refunds WHERE share = 100000") == 1, "the newer word");
        shop.Now = ahead.Now += TimeSpan.FromSeconds(1); // or the upper limit in SayAsync would hide a wrong clock
        goOn.SetResult();
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM store_notices WHERE id = 'half' AND done_at IS NOT NULL") == 1
            || ahead.Log.Lines.Any(line => line.Contains("could not be handled", StringComparison.Ordinal)), "the slow one");
        Assert.Equal(100_000, await ScalarAsync<int>(shop.Server.Database, "SELECT share FROM refunds"));
        shop.Now = ahead.Now += TimeSpan.FromMinutes(2);
        await JobOf(ahead).RunOnceAsync(default);
        Assert.Equal((100_000, 0L), (await ScalarAsync<int>(shop.Server.Database, "SELECT share FROM refunds"), await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM store_notices WHERE done_at IS NULL")));
    }

    /// <summary>The other way round: what a server says whose clock is behind is not pushed below an older word.</summary>
    [Fact]
    public async Task AClockThatIsBehindDoesNotMakeANewWordOld()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:LookEverySeconds", "3600"));
        await using var behind = await PurchaseServer.OwnAsync(postgres, shop.Server.Database, ("Purchases:LookEverySeconds", "3600"));
        behind.Server.Services.GetRequiredService<DailyKnobs>().Off = TimeSpan.FromSeconds(-20);
        behind.Apple.Instead = shop.Apple;
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync(store: PurchaseStore.Apple);
        await buyer.DeliverAsync(proof);
        var key = shop.Apple.Of(proof).Key;
        await shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfShare(key, 50_000, shop.Now), default);
        shop.Now = behind.Now += TimeSpan.FromSeconds(1);
        shop.Apple.Now(proof, one => one with { State = StoreState.Over });
        await JobOf(behind).KeepAsync([About(key.Key, "all", "REFUND", shop)], default);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<int>(shop.Server.Database, "SELECT share FROM refunds") == 100_000, "the newer word");
    }

    /// <summary>What comes while the store is being asked may tell of something newer than the answer. So the store is asked once more.</summary>
    [Fact]
    public async Task WhatComesMeanwhileIsAskedAnew()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:LookEverySeconds", "3600"));
        using var buyer = await shop.BuyerAsync();
        var key = shop.Apple.Of(await buyer.PayAsync(store: PurchaseStore.Apple)).Key.Key;
        var looks = 0;
        shop.Apple.Before = async (what, _) =>
        {
            if (what == "look" && Interlocked.Increment(ref looks) == 1) await JobOf(shop).KeepAsync([About(key, "second", "REFUND", shop)], default);
        };
        await JobOf(shop).KeepAsync([About(key, "first", "REFUND", shop)], default);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM store_notices WHERE done_at IS NULL") == 0, "both");
        Assert.Equal(2, looks);
    }

    /// <summary>One answer settles all notices of a purchase, but not one about money that went back, which is heard in another way.</summary>
    [Fact]
    public async Task APurchaseDoesNotSettleARefund()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:LookEverySeconds", "3600"));
        using var buyer = await shop.BuyerAsync();
        var (proof, before) = (await buyer.PayAsync(store: PurchaseStore.Apple), shop.Now);
        shop.Now += TimeSpan.FromSeconds(5);
        var key = shop.Apple.Of(proof).Key;
        await JobOf(shop).KeepAsync([About(key.Key, "1", "ONE_TIME_CHARGE", shop), About(key.Key, "2", "REFUND_REVERSED", shop)], default);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM store_notices WHERE done_at IS NULL") == 0, "both");
        await shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfShare(key, StoreRefund.Whole, before), default); // slow, and older
        await shop.Server.Services.GetRequiredService<RefundJob>().RunOnceAsync(default);
        await NoticeShop.HasAsync(buyer, 26, 499);
    }

    /// <summary>Many that fail each time do not stand in the way of a new one.</summary>
    [Fact]
    public async Task ThoseThatFailWaitBehindTheNew()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:LookEverySeconds", "3600"));
        using var buyer = await shop.BuyerAsync();
        var key = shop.Apple.Of(await buyer.PayAsync(store: PurchaseStore.Apple)).Key.Key;
        shop.Apple.Before = (what, _) => what == "look" ? throw new HttpRequestException("503") : Task.CompletedTask;
        await JobOf(shop).KeepAsync([.. Enumerable.Range(0, 20).Select(i => About($"bad{i}", $"bad{i}", "REFUND", shop))], default);
        for (var i = 0; i < 6; i++) await JobOf(shop).RunOnceAsync(default);
        Assert.Equal(20, await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM store_notices WHERE tries = 1"));
        shop.Now += TimeSpan.FromHours(1);
        shop.Apple.Before = null;
        shop.Apple.Fails = other => other.StartsWith("bad", StringComparison.Ordinal);
        await JobOf(shop).KeepAsync([About(key, "new", "ONE_TIME_CHARGE", shop)], default); // one look, which gives up after five
        await Data.Waits.UntilAsync(async () => (await buyer.CrystalsAsync()).Paid == 26, "the new one");
    }

    /// <summary>The sandbox and the real shop can have the same number. An answer about the other side is none.</summary>
    [Fact]
    public async Task AnAnswerAboutTheOtherSideIsNone()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, ("Purchases:LookEverySeconds", "3600"));
        using var buyer = await shop.BuyerAsync();
        var key = shop.Apple.Of(await buyer.PayAsync(store: PurchaseStore.Apple)).Key.Key;
        await JobOf(shop).KeepAsync([About(key, "test", "ONE_TIME_CHARGE", shop) with { Sandbox = true }], default);
        await Data.Waits.UntilAsync(() => Task.FromResult(shop.Log.Lines.Any(line => line.Contains("could not be handled", StringComparison.Ordinal))), "the try");
        Assert.Equal((0, 1), (await shop.CountAsync("purchase_payments"), await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM store_notices WHERE done_at IS NULL")));
    }

    private static StoreNotice About(string key, string id, string kind, PurchaseServer shop) => new(PurchaseStore.Apple, id, kind, shop.Now) { Key = key, Sandbox = false };

    /// <summary>A parent took a permission back. Apple names no purchase, so nobody is known for it: support reads it on the page of all purchases.</summary>
    [Fact]
    public async Task AQuestionWithoutAPlayerIsSeenToo()
    {
        await using var shop = await NoticeShop.StartAsync(postgres, ("Admin:Secret", Admin.AdminServer.Secret), ("Admin:Port", "0"));
        await shop.KnockAsync(shop.Apple.Notice("RESCIND_CONSENT", null, says =>
        {
            says.Remove("data");
            says["appData"] = new JsonObject { ["bundleId"] = StandInApple.App, ["environment"] = "Production" };
        }));
        await shop.SettleAsync();
        Assert.Equal(1, await shop.CountAsync("is_question AND player_id IS NULL AND kind = 'RESCIND_CONSENT'"));
        using var browser = await Admin.AdminSteps.LoggedInAsync(shop.Shop.Server);
        var page = await browser.GetAsync("/Purchases");
        Assert.Contains("<td>RESCIND_CONSENT</td>", page.Text, StringComparison.Ordinal);
    }

    /// <summary>A server without the settings of the stores takes no notice from the one that has them. What is about no purchase it can do.</summary>
    [Fact]
    public async Task AServerWithoutTheStoreTakesNothing()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, (StandInStoresFeature.On.Name, null!), ("Purchases:LookEverySeconds", "3600"));
        await JobOf(shop).KeepAsync([About("1", "purchase", "REFUND", shop), new(PurchaseStore.Apple, "test", "TEST", shop.Now)], default);
        await Data.Waits.UntilAsync(async () => await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM store_notices WHERE done_at IS NOT NULL") == 1, "the test");
        await JobOf(shop).RunOnceAsync(default);
        Assert.Equal("purchase 0", await ScalarAsync<string>(shop.Server.Database, "SELECT id || ' ' || tries FROM store_notices WHERE done_at IS NULL"));
    }

    /// <summary>What was handled goes after Apple's own history has forgotten it. What is open stays, however old.</summary>
    [Fact]
    public async Task OldOnesGo()
    {
        await using var shop = await NoticeShop.StartAsync(postgres);
        await shop.Notices.KeepAsync([new(PurchaseStore.Apple, "done", "TEST", shop.Now)], default);
        await shop.SettleAsync();
        await shop.Notices.KeepAsync([new(PurchaseStore.Apple, "open", "ONE_TIME_CHARGE", shop.Now) { Key = "1", Sandbox = false }, new(PurchaseStore.Apple, "test", "ONE_TIME_CHARGE", shop.Now) { Key = "2", Sandbox = true }], default);
        shop.Now += TimeSpan.FromDays(179);
        await shop.Notices.RunOnceAsync(default);
        Assert.Equal("done open", await ScalarAsync<string>(shop.Shop.Server.Database, "SELECT string_agg(id, ' ' ORDER BY id) FROM store_notices"));
        shop.Now += TimeSpan.FromDays(2);
        await shop.Notices.RunOnceAsync(default);
        Assert.Equal("open", await ScalarAsync<string>(shop.Shop.Server.Database, "SELECT string_agg(id, ' ' ORDER BY id) FROM store_notices"));
    }

    private static NoticeJob JobOf(PurchaseServer shop) => shop.Server.Services.GetRequiredService<NoticeJob>();

    /// <summary>Crystals that are owed count against it.</summary>
    private static async Task<long> HeldAsync(Buyer buyer)
    {
        var now = await buyer.Player.Phone.Service<IWalletService>().GetWallet();
        return now.CrystalsPaid + now.CrystalsFree - now.CrystalsOwed;
    }
}
