using System.Collections.Concurrent;
using System.Diagnostics;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Purchases;
using Game.Server.Wallet;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

/// <summary>What a refund cannot take back is owed (R68). Each test names the balance as "paid, free, owed".</summary>
[Collection(ServerTests.Name)]
public sealed partial class CrystalsOwedTests(PostgresFixture postgres)
{
    private readonly TestServer _server = postgres.Server;

    [Fact]
    public async Task TakesPaidThenFreeThenOwes()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await TradeAsync(phone, buy: 20, give: 10);

        var some = await RefundAsync(phone, Guid.NewGuid(), 5);
        Assert.Equal((5, 0, 0, true, "15, 10, 0"), (some.Paid, some.Free, some.Owed, some.IsNew, Show(some.Now)));
        var both = await RefundAsync(phone, Guid.NewGuid(), 18);
        Assert.Equal((15, 3, 0, "0, 7, 0"), (both.Paid, both.Free, both.Owed, Show(both.Now)));
        var more = await RefundAsync(phone, Guid.NewGuid(), 50);
        Assert.Equal((0, 7, 43, "0, 0, 43"), (more.Paid, more.Free, more.Owed, Show(more.Now)));
        var all = await RefundAsync(phone, Guid.NewGuid(), 2);
        Assert.Equal((0, 0, 2, "0, 0, 45"), (all.Paid, all.Free, all.Owed, Show(all.Now)));
        Assert.Equal("43 = 43 Test.Refund, 2 = 45 Test.Refund", await DebtsAsync(player.Id));

        // In one change: what fails afterwards undoes all of it.
        var before = await RowsAsync(_server.Database, player.Id);
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => RefundAsync(phone, new() { Id = Guid.NewGuid(), Count = 9, FailsAtTheEnd = true }));
        foreach (var count in new[] { -1, long.MaxValue }) // nothing to take, and a debt that cannot be counted
            await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => RefundAsync(phone, Guid.NewGuid(), count));
        Assert.Equal(before, await RowsAsync(_server.Database, player.Id));
    }

    /// <summary>A step in the middle fails, and the caller swallows it. Half a refund must not stay: the whole change is undone all the same.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NobodyCanSwallowHalfARefund(bool undo)
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database);
        var player = await server.NewPlayerAsync();
        using var phone = server.Connect(player.Token);
        await TradeAsync(phone, buy: 10);
        var id = Guid.NewGuid();
        if (undo) await RefundAsync(phone, id, 15);
        // The crystals have moved, and the debt cannot be written. Not in Postgres, or that alone would undo everything: the row is only left out.
        await ExecuteAsync(database, "CREATE FUNCTION skip() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN RETURN NULL; END $$; CREATE TRIGGER skip BEFORE INSERT OR UPDATE ON crystals_owed FOR EACH ROW EXECUTE FUNCTION skip()");
        var before = await RowsAsync(database, player.Id);
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => RefundAsync(phone, new() { Id = id, Count = undo ? 0 : 15, Swallows = true }));
        Assert.Equal(before, await RowsAsync(database, player.Id));
    }

    [Fact]
    public async Task TheSameRefundTakesOnce()
    {
        var (player, other) = (await _server.NewPlayerAsync(), await _server.NewPlayerAsync());
        using var phone = _server.Connect(player.Token);
        using var stranger = _server.Connect(other.Token);
        await TradeAsync(phone, buy: 10);
        var id = Guid.NewGuid();
        var replies = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => RefundAsync(phone, id, 15)));
        Assert.Equal(1, replies.Count(reply => reply.IsNew));
        Assert.All(replies, reply => Assert.Equal((10, 0, 5, "0, 0, 5"), (reply.Paid, reply.Free, reply.Owed, Show(reply.Now))));

        // Another number under the same id, or another player: a fault of ours, and nothing moves.
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => RefundAsync(phone, id, 16));
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => RefundAsync(stranger, id, 15));
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => RefundAsync(stranger, id));
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => RefundAsync(phone, Guid.NewGuid())); // never taken
        Assert.Equal(("0, 0, 5", "0, 0, 0"), (await HasAsync(phone), await HasAsync(stranger)));

        // Undone once, and the notice of the refund that comes late takes nothing again.
        replies = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => RefundAsync(phone, id)));
        Assert.Equal((10, 0, 5), replies.Where(reply => reply.IsNew).Select(reply => (reply.Paid, reply.Free, reply.Owed)).Single());
        Assert.False((await RefundAsync(phone, id, 15)).IsNew);
        Assert.Equal("10, 0, 0", await HasAsync(phone));
    }

    /// <summary>Every way into the wallet, and then the features themselves.</summary>
    [Fact]
    public async Task EveryNewCrystalPaysFirst()
    {
        // Whoever adds a way to give finds this red, and proves it here.
        Assert.Equal(["ExchangeAsync", "GiveAsync", "GivePaidCrystalsAsync", "TakeAsync", "TakeBackCrystalsAsync", "UndoTakeBackAsync"],
            typeof(PlayerWallet).GetMethods(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(method => !method.IsPrivate).Select(method => method.Name).Distinct().Order(StringComparer.Ordinal));

        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await RefundAsync(phone, Guid.NewGuid(), 20);
        Assert.Equal("0, 0, 14", Show(await TradeAsync(phone, give: 6)));
        Assert.Equal("0, 0, 10", Show(await TradeAsync(phone, buy: 4)));
        var withGold = await TradeAsync(phone, new() { Give = [new() { Item = "gold", Count = 8 }, new() { Item = "crystals", Count = 1 }] });
        Assert.Equal(("0, 0, 9", "gold", 8), (Show(withGold), withGold.Items.Single().Item, withGold.Items.Single().Count));
        Assert.Equal("0, 0, 7", Show(await TradeAsync(phone, new() { Take = [new() { Item = "gold", Count = 8 }], Give = [new() { Item = "crystals", Count = 2 }] })));

        // Nothing can be bought with them, and whatever costs none goes on.
        await Refusal.IsAsync(StatusCode.FailedPrecondition, WalletErrorCodes.NotEnough, () => TradeAsync(phone, take: 1));
        await Refusal.IsAsync(StatusCode.FailedPrecondition, WalletErrorCodes.NotEnough, () => TradeAsync(phone, take: 1, give: 9));
        Assert.Equal("0, 0, 7", Show(await TradeAsync(phone, new() { Give = [new() { Item = "gold", Count = 3 }] })));

        // What is left over arrives, as the kind that it is.
        Assert.Equal("0, 3, 0", Show(await TradeAsync(phone, give: 10)));
        await RefundAsync(phone, Guid.NewGuid(), 5);
        Assert.Equal("4, 0, 0", Show(await TradeAsync(phone, buy: 6)));
        Assert.Equal("10 Test.Trade, -7 Wallet.DebtPaid", await ScalarAsync<string>(_server.Database,
            "SELECT string_agg(change || ' ' || reason, ', ' ORDER BY id) FROM (SELECT * FROM wallet_ledger WHERE player_id = @me AND request_id = (SELECT request_id FROM wallet_ledger WHERE player_id = @me AND change = 10)) l",
            ("me", player.Id)));
        Assert.EndsWith("-7 = 0 Test.Trade, 2 = 2 Test.Refund, -2 = 0 Test.Buy", await DebtsAsync(player.Id));
        Assert.DoesNotContain(await LedgerProofTests.ProofAsync(_server), wrong => wrong.Player == player.Id);
    }

    [Fact]
    public async Task EveryFeatureThatGivesPaysFirst()
    {
        var daily = new DailyServer(postgres);
        await daily.InitializeAsync();
        try
        {
            (daily.Now, daily.Knobs.Rules) = (ServerSamples.Noon, ServerSamples.Odd);
            using var player = await daily.PlayerAsync();
            await RefundAsync(player.Phone, Guid.NewGuid(), 1000);
            Assert.Equal("0, 0, 994", Show((await player.LoginAsync()).Received.Balances));
            await player.ReportAsync(MissionKinds.StageWon, 4);
            Assert.Equal("0, 0, 983", Show((await player.ClaimAsync("today")).Received.Balances));
            Assert.Equal("0, 0, 980", Show((await player.Phone.GiveAsync(Gift.Goods("crystals", 3))).Balances)); // battles, raids, Arena, story, guilds
            await player.Phone.RunAsync(new() { Mail = MailContents.Write([Gift.Goods("crystals", 80)]) });
            Assert.Equal("0, 0, 980", await HasAsync(player.Phone)); // it waits in the mail
            Assert.Equal("0, 0, 900", Show((await player.Phone.ClaimAsync((await player.Phone.MailAsync()).Single().Id)).Received.Balances));

            await using var scope = daily.Server.Services.CreateAsyncScope();
            await daily.Server.Services.GetRequiredService<ChangeHandler>().RunForJobAsync("Test.Owed", DateOnly.FromDateTime(daily.Now.UtcDateTime), player.Id, (change, request) =>
                scope.ServiceProvider.GetRequiredService<PlayerWallet>().GiveAsync(change, request, "Test.Owed", new Amount(WalletItems.Crystals, 100)), default);
            Assert.Equal("0, 0, 800", await HasAsync(player.Phone));
            Assert.Empty(await LedgerProofTests.ProofAsync(daily.Server));
        }
        finally
        {
            await daily.DisposeAsync();
        }

        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        await RefundAsync(buyer.Player.Phone, Guid.NewGuid(), 30);
        var receipt = await buyer.DeliverAsync(await buyer.PayAsync());
        Assert.Equal((PurchaseOutcome.Given, 26), (receipt.Outcome, receipt.Crystals)); // the first of its size is doubled
        Assert.Equal("0, 0, 4", await HasAsync(buyer.Player.Phone));
        await buyer.DeliverAsync(await buyer.PayAsync());
        Assert.Equal("9, 0, 0", await HasAsync(buyer.Player.Phone));
    }

    [Fact]
    public async Task HoldsUnderARace()
    {
        const int Runs = 60;
        await using var one = await TestServer.StartAsync(await postgres.NewDatabaseAsync());
        await using var two = await TestServer.StartAsync(one.Database); // a lock inside one server would not be enough
        var (paid, refused) = (0, 0);
        await Parallel.ForEachAsync(Enumerable.Range(0, Runs), new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (run, _) =>
        {
            var player = await one.NewPlayerAsync();
            using var left = one.Connect(player.Token);
            using var right = two.Connect(player.Token);
            await TradeAsync(left, buy: 10, give: 10);
            await right.Player.GetState(); // connected before the race begins
            var (first, second, pulls) = (Guid.NewGuid(), Guid.NewGuid(), 0);
            await RefundAsync(left, second, 1);
            var random = new Random(run);
            await Task.WhenAll(new Func<Task>[]
            {
                () => PullAsync(left), () => PullAsync(right), () => PullAsync(left), () => PullAsync(right),
                () => RefundAsync(left, first, 15), () => RefundAsync(right, first, 15), // the notice and the nightly job
                () => TradeAsync(left, give: 3), () => TradeAsync(right, buy: 4),
                () => RefundAsync(right, second), () => RefundAsync(left, second),
            }.OrderBy(_ => random.Next()).Select(call => Task.Run(call)));

            var now = await left.Service<IWalletService>().GetWallet();
            Assert.Equal(20 - 15 + 3 + 4 - (7 * pulls), now.CrystalsPaid + now.CrystalsFree - now.CrystalsOwed);
            Assert.True(now.CrystalsOwed == 0 || now.CrystalsPaid + now.CrystalsFree == 0, Show(now));
            var after = (await RefundAsync(right, first)).Now;
            Assert.Equal((20 + 3 + 4 - (7 * pulls), 0L), (after.CrystalsPaid + after.CrystalsFree, after.CrystalsOwed));

            async Task PullAsync(TestClient phone)
            {
                try
                {
                    await TradeAsync(phone, take: 7);
                    Interlocked.Increment(ref pulls);
                    Interlocked.Increment(ref paid);
                }
                catch (RpcException e) when (e.Status.Detail == WalletErrorCodes.NotEnough)
                {
                    Interlocked.Increment(ref refused);
                }
            }
        });
        Assert.True(paid > Runs / 2 && refused > Runs / 2, $"{paid} paid, {refused} refused: the test no longer tries both");
        Assert.Empty(await LedgerProofTests.ProofAsync(one));
    }

    /// <summary>
    /// Many histories by chance, each against a book of its own that is kept here in the simplest way: a list of what happened,
    /// counted anew from the start without the refunds that were undone.
    /// </summary>
    [Fact]
    public async Task UndoGivesBackExactly()
    {
        var (undone, spentBetween) = (0, 0);
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync());
        await Parallel.ForEachAsync(Enumerable.Range(0, 40), new ParallelOptions { MaxDegreeOfParallelism = 8 }, async (seed, _) =>
        {
            using var phone = server.Connect((await server.NewPlayerAsync()).Token);
            var random = new Random(seed);
            var book = new List<(char What, int Count, Guid Id)>();
            for (var i = 0; i < 40; i++)
            {
                var (count, id) = (random.Next(1, 30), Guid.NewGuid());
                var taken = book.FindAll(line => line.What == 'r');
                var what = "gbsssrru"[random.Next(8)];
                if (what == 'u' && taken.Count == 0) continue;
                try
                {
                    switch (what)
                    {
                        case 'g': await TradeAsync(phone, give: count); break;
                        case 'b': await TradeAsync(phone, buy: count); break;
                        case 's': await TradeAsync(phone, take: count); break;
                        case 'r': await RefundAsync(phone, id, count); break;
                        default:
                            var back = taken[random.Next(taken.Count)];
                            var place = book.FindIndex(line => line.Id == back.Id);
                            if (book.Skip(place).Any(line => line.What == 's')) Interlocked.Increment(ref spentBetween);
                            var reply = await RefundAsync(phone, back.Id);
                            Assert.Equal(back.Count, reply.Paid + reply.Free + reply.Owed);
                            Assert.True(reply is { Paid: >= 0, Free: >= 0, Owed: >= 0 });
                            book.RemoveAt(place);
                            Interlocked.Increment(ref undone);
                            break;
                    }
                    if (what != 'u') book.Add((what, count, id));
                }
                catch (RpcException e) when (what == 's' && e.Status.Detail == WalletErrorCodes.NotEnough)
                {
                }
                Assert.Equal(Count(book), await HasAsync(phone));
            }
            foreach (var line in book.Where(line => line.What == 'r').OrderBy(_ => random.Next()).ToArray()) await RefundAsync(phone, line.Id);
            book.RemoveAll(line => line.What == 'r');
            Assert.Equal(Count(book), await HasAsync(phone));
            Assert.EndsWith(", 0", Count(book));
        });
        Assert.True(undone > 60 && spentBetween > 30, $"{undone} undone, {spentBetween} with a price in between: the test no longer tries it");
        Assert.Empty(await LedgerProofTests.ProofAsync(server));

        static string Count(List<(char What, int Count, Guid Id)> book)
        {
            // One crystal at a time.
            var (paid, free, owed) = (0, 0, 0);
            foreach (var (what, count, _) in book)
                for (var i = 0; i < count; i++)
                {
                    if (what is 'g' or 'b' && owed > 0) owed--;
                    else if (what == 'g') free++;
                    else if (what == 'b') paid++;
                    else if (what == 's' && free > 0) free--;
                    else if (what == 's') paid--;
                    else if (paid > 0) paid--;
                    else if (free > 0) free--;
                    else owed++;
                }
            return $"{paid}, {free}, {owed}";
        }
    }

    /// <summary>A balance that somebody changed by hand: nobody knows then what is right, so nothing is given back until a person looked.</summary>
    [Fact]
    public async Task NothingIsUndoneOnAWrongHistory()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var id = Guid.NewGuid();
        await RefundAsync(phone, id, 15);
        await ExecuteAsync(_server.Database, "UPDATE crystals_owed SET amount = 10 WHERE player_id = @me", ("me", player.Id));
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => RefundAsync(phone, id));
        await ExecuteAsync(_server.Database, "UPDATE crystals_owed SET amount = 15 WHERE player_id = @me", ("me", player.Id));
        Assert.Equal("0, 0, 0", Show((await RefundAsync(phone, id)).Now));
    }

    [Fact]
    public async Task TheCallSaysIt()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        await TradeAsync(phone, buy: 2, give: 3);
        Assert.Equal("2, 3, 0", await HasAsync(phone));
        await RefundAsync(phone, Guid.NewGuid(), 9);
        var now = await phone.Service<IWalletService>().GetWallet();
        Assert.Equal(("0, 0, 4", 0), (Show(now), now.Items.Length));

        // An app from before the field, and an answer from before it, such as one that is stored for a repeat.
        var old = MessagePackSerializer.Deserialize<OldBalances>(MessagePackSerializer.Serialize(new Balances { CrystalsPaid = 1, CrystalsFree = 2, Items = [new() { Item = "gold", Count = 3 }], CrystalsOwed = 4 }, Hosting.Wire.Options), Hosting.Wire.Options);
        Assert.Equal((1, 2, "gold", 3), (old.CrystalsPaid, old.CrystalsFree, old.Items.Single().Item, old.Items.Single().Count));
        Assert.Equal("1, 2, 0", Show(MessagePackSerializer.Deserialize<Balances>(MessagePackSerializer.Serialize(old, Hosting.Wire.Options), Hosting.Wire.Options)));
    }

    [Fact]
    public void NobodyElseMayTakeBack()
    {
        // The wallet itself, and the code of purchases and refunds. No other folder comes here.
        string[] may = ["Wallet", "Purchases", "Refunds"];
        var root = Path.GetFullPath(FeatureTests.ServerSource());
        var files = Directory.EnumerateFiles(root, "*.cs", SearchOption.AllDirectories)
            .Select(file => (Folder: Path.GetRelativePath(root, file).Split(Path.DirectorySeparatorChar)[0], Name: file, Text: File.ReadAllText(file)))
            .Where(file => file.Folder is not ("obj" or "bin")).ToArray();
        Assert.True(files.Count(file => TakesBack().IsMatch(file.Text)) >= 1);
        Assert.Empty(files.Where(file => TakesBack().IsMatch(file.Text) && !may.Contains(file.Folder)).Select(file => file.Name));
        Assert.Empty(files.Where(file => Tables().IsMatch(file.Text) && file.Folder != "Wallet").Select(file => file.Name));
        foreach (var name in new[] { "TakeBackCrystalsAsync", "UndoTakeBackAsync" }) // not for another project either
            Assert.True(typeof(PlayerWallet).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)!.IsAssembly);
        foreach (var file in Directory.GetFiles(Path.Combine(root, "Migrations")).Where(file => Path.GetFileName(file) != "0024_crystals_owed.sql"))
            Assert.DoesNotMatch(Tables(), File.ReadAllText(file));
    }

    /// <summary>The replay leaves the lines of the wallet itself out. A feature that wrote one like them would falsify every undo.</summary>
    [Theory]
    [InlineData("Wallet.TakenBack")]
    [InlineData("Wallet.Anything")]
    public async Task TheLinesOfTheWalletAreItsOwn(string reason)
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => RefundAsync(phone, new() { Id = Guid.NewGuid(), Count = 1, Reason = reason }));
        await using var scope = _server.Services.CreateAsyncScope();
        var (wallet, handler) = (scope.ServiceProvider.GetRequiredService<PlayerWallet>(), _server.Services.GetRequiredService<ChangeHandler>());
        foreach (var give in new Func<Change, IChangeRequest, Task<Balances>>[]
            { (change, request) => wallet.GiveAsync(change, request, reason, new Amount("crystals", 1)), (change, request) => wallet.GivePaidCrystalsAsync(change, request, reason, 1) })
            await Assert.ThrowsAsync<ArgumentException>(() => handler.RunForJobAsync("Test." + Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), player.Id, give, default));
        Assert.Equal("0, 0, 0", await HasAsync(phone));
    }

    /// <summary>Whoever catches the error of a taking back, or of its undo, must not go on and commit the rest.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ACaughtErrorUndoesTheChange(bool takes)
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await using var scope = _server.Services.CreateAsyncScope();
        var (wallet, handler) = (scope.ServiceProvider.GetRequiredService<PlayerWallet>(), _server.Services.GetRequiredService<ChangeHandler>());
        var caught = false;
        await Assert.ThrowsAnyAsync<Exception>(() => handler.RunForJobAsync("Test." + Guid.NewGuid(), DateOnly.FromDateTime(DateTime.UtcNow), player.Id, async (change, request) =>
        {
            await wallet.GiveAsync(change, request, "Test.Give", new Amount("crystals", 5));
            try
            {
                await (takes ? wallet.TakeBackCrystalsAsync(change, request, "Test.Refund", Guid.NewGuid(), 0) : wallet.UndoTakeBackAsync(change, request, "Test.Refund", Guid.NewGuid()));
            }
            catch (Exception e) when (e is ArgumentOutOfRangeException or InvalidOperationException)
            {
                caught = true;
            }
            return true;
        }, default));
        Assert.True(caught);
        Assert.Equal("0, 0, 0", await HasAsync(phone));
    }

    /// <summary>Tried as the owner of the tables and superuser.</summary>
    [Theory]
    [InlineData("UPDATE crystals_owed_ledger SET change = 5")]
    [InlineData("DELETE FROM crystals_owed_ledger")]
    [InlineData("TRUNCATE crystals_owed_ledger")]
    [InlineData("SET session_replication_role = replica; DELETE FROM crystals_owed_ledger")]
    [InlineData("DELETE FROM crystals_taken_back")]
    [InlineData("TRUNCATE crystals_taken_back")]
    [InlineData("UPDATE crystals_taken_back SET count = count + 1, owed = owed + 1, undone_at = now() WHERE player_id = @me AND undone_at IS NULL")]
    [InlineData("UPDATE crystals_taken_back SET undone_at = NULL WHERE player_id = @me AND undone_at IS NOT NULL")]
    [InlineData("SET session_replication_role = replica; UPDATE crystals_taken_back SET undone_at = NULL WHERE player_id = @me AND undone_at IS NOT NULL")]
    public async Task TheHistoryOnlyGrows(string attack)
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var id = Guid.NewGuid();
        await RefundAsync(phone, id, 5);
        await RefundAsync(phone, Guid.NewGuid(), 6);
        await RefundAsync(phone, id);
        var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_server.Database, attack, ("me", player.Id)));
        Assert.Equal(PostgresErrorCodes.RestrictViolation, e.SqlState);
    }

    [Fact]
    public async Task ExportAndDeletion()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        await buyer.Player.CrystalsAsync(free: 1, paid: 2);
        await RefundAsync(buyer.Player.Phone, Guid.NewGuid(), 10);
        var file = await buyer.Player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        var parts = JObject.Parse(Encoding.UTF8.GetString((await buyer.Player.Privacy.GetExportPart(new() { Id = file.Id })).Content))["parts"]!.ToDictionary(part => (string)part["name"]!, part => part["entries"]!);
        Assert.Equal(7, (int)parts["crystals_owed"].Single()["amount"]!);
        Assert.Equal((7, 7, "Test.Refund"), ((int)parts["crystals_owed_ledger"].Single()["change"]!, (int)parts["crystals_owed_ledger"].Single()["balance_after"]!, (string)parts["crystals_owed_ledger"].Single()["reason"]!));
        Assert.Equal((10, 2, 1, 7), ((int)parts["crystals_taken_back"].Single()["count"]!, (int)parts["crystals_taken_back"].Single()["paid"]!, (int)parts["crystals_taken_back"].Single()["free"]!, (int)parts["crystals_taken_back"].Single()["owed"]!));

        // The book stays as it was, the proof still adds up, and the next account on this phone owes nothing.
        var before = await RowsAsync(shop.Server.Database, buyer.Id);
        Assert.True((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        Assert.Equal(before, await RowsAsync(shop.Server.Database, buyer.Id));
        Assert.Empty(await LedgerProofTests.ProofAsync(shop.Server));
        using var next = await buyer.Player.AgainAsync();
        Assert.NotEqual(buyer.Id, next.Id);
        Assert.Equal("0, 0, 0", await HasAsync(next.Phone));
    }

    /// <summary>25 to 29 were on main before 24. A database that has them still gets it, and what is in the wallet stays.</summary>
    [Fact]
    public async Task ALaterMigrationDoesNotHideThisOne()
    {
        var database = await postgres.NewDatabaseAsync();
        await using (var server = await TestServer.StartAsync(database))
        {
            var player = await server.NewPlayerAsync();
            using var phone = server.Connect(player.Token);
            await TradeAsync(phone, buy: 5, give: 6);
            await ExecuteAsync(database, "DROP TABLE crystals_owed, crystals_owed_ledger, crystals_taken_back; DELETE FROM schemaversions WHERE scriptname LIKE '%0024_crystals_owed.sql'");
        }
        Assert.True(await ScalarAsync<long>(database, "SELECT count(*) FROM schemaversions WHERE scriptname ~ '00(25|26|27|28|29)_'") >= 5);
        await using var again = await TestServer.StartAsync(database);
        Assert.Equal(1, await ScalarAsync<long>(database, "SELECT count(*) FROM schemaversions WHERE scriptname LIKE '%0024_crystals_owed.sql'"));
        using var back = again.Connect((await again.NewPlayerAsync()).Token);
        Assert.Equal("0, 0, 3", Show((await RefundAsync(back, Guid.NewGuid(), 3)).Now));
        Assert.Empty(await LedgerProofTests.ProofAsync(again));
        Assert.Equal(11m, await ScalarAsync<decimal>(database, "SELECT sum(amount) FROM wallet"));
    }

    /// <summary>A backup of the database, put into an empty one: the debt is there, can be paid and undone, and its history is as guarded as before.</summary>
    [Fact]
    public async Task ABackupKnowsTheDebt()
    {
        var (from, to) = (await postgres.NewDatabaseAsync(), await postgres.NewDatabaseAsync());
        var id = Guid.NewGuid();
        TestPlayer player;
        await using (var server = await TestServer.StartAsync(from))
        {
            player = await server.NewPlayerAsync();
            using var phone = server.Connect(player.Token);
            await TradeAsync(phone, buy: 10, give: 10);
            await RefundAsync(phone, id, 15);
            await TradeAsync(phone, take: 5);
            await RefundAsync(phone, Guid.NewGuid(), 4);
        }
        await CopyAsync(from, to);

        await using var restored = await TestServer.StartAsync(to);
        using var again = restored.Connect(player.Token);
        Assert.Equal("0, 0, 4", await HasAsync(again));
        Assert.Equal(await RowsAsync(from, player.Id), await RowsAsync(to, player.Id));
        Assert.Equal("16, 0, 0", Show(await TradeAsync(again, buy: 20)));
        Assert.Equal("26, 5, 0", Show((await RefundAsync(again, id)).Now)); // 10 and 10, minus 5, minus 4 bought ones, plus 20
        Assert.Empty(await LedgerProofTests.ProofAsync(restored));
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(to, "SET session_replication_role = replica; DELETE FROM crystals_owed_ledger"));
    }

    internal static async Task<Balances> TradeAsync(TestClient phone, long buy = 0, long take = 0, long give = 0) => await TradeAsync(phone, new()
    {
        Buy = buy,
        Take = take == 0 ? [] : [new() { Item = "crystals", Count = take }],
        Give = give == 0 ? [] : [new() { Item = "crystals", Count = give }],
    });

    /// <param name="count">Zero: the refund is taken back.</param>
    internal static Task<TestOwedReply> RefundAsync(TestClient phone, Guid id, long count = 0) => RefundAsync(phone, new() { Id = id, Count = count });

    private static async Task<TestOwedReply> RefundAsync(TestClient phone, TestOwedRequest request) => await phone.Service<ITestOwedService>().Refund(request);

    private static async Task<Balances> TradeAsync(TestClient phone, TradeRequest request)
    {
        request.RequestId = Guid.NewGuid();
        return await phone.Service<ITestWalletService>().Trade(request);
    }

    private static string Show(Balances now) => $"{now.CrystalsPaid}, {now.CrystalsFree}, {now.CrystalsOwed}";

    private static async Task<string> HasAsync(TestClient phone) => Show(await phone.Service<IWalletService>().GetWallet());

    private Task<string> DebtsAsync(Guid player) => ScalarAsync<string>(_server.Database,
        "SELECT string_agg(change || ' = ' || balance_after || ' ' || reason, ', ' ORDER BY id) FROM crystals_owed_ledger WHERE player_id = @me", ("me", player));

    private static Task<string> RowsAsync(string database, Guid player) => ScalarAsync<string>(database,
        """
        SELECT concat_ws(' / ',
            (SELECT string_agg(w::text, ' ' ORDER BY w::text) FROM wallet w WHERE player_id = @me), (SELECT string_agg(l::text, ' ' ORDER BY id) FROM wallet_ledger l WHERE player_id = @me),
            (SELECT o::text FROM crystals_owed o WHERE player_id = @me), (SELECT string_agg(l::text, ' ' ORDER BY id) FROM crystals_owed_ledger l WHERE player_id = @me),
            (SELECT string_agg(t::text, ' ' ORDER BY id) FROM crystals_taken_back t WHERE player_id = @me))
        """, ("me", player));

    /// <summary>pg_dump and psql lie beside the server that temp-postgres.sh starts.</summary>
    private static async Task CopyAsync(string from, string to)
    {
        var (source, target) = (new NpgsqlConnectionStringBuilder(from), new NpgsqlConnectionStringBuilder(to));
        var bin = new[] { Environment.GetEnvironmentVariable("PG_BIN") ?? "", "/usr/lib/postgresql/16/bin", "/usr/pgsql-16/bin", "/opt/homebrew/opt/postgresql@16/bin", "/usr/local/opt/postgresql@16/bin" }
            .FirstOrDefault(folder => File.Exists(Path.Combine(folder, "pg_dump"))) ?? "";
        using var copy = Process.Start(new ProcessStartInfo("bash")
        {
            RedirectStandardError = true,
            ArgumentList =
            {
                "-c", """set -o pipefail; "$1" -h "$3" -U game "$4" | "$2" -h "$3" -U game -d "$5" -q -v ON_ERROR_STOP=1 -o /dev/null""", "copy",
                Path.Combine(bin, "pg_dump"), Path.Combine(bin, "psql"), source.Host!, source.Database!, target.Database!,
            },
        })!;
        var errors = await copy.StandardError.ReadToEndAsync();
        await copy.WaitForExitAsync();
        Assert.True(copy.ExitCode == 0, errors);
    }

    [GeneratedRegex(@"\b(TakeBackCrystals|UndoTakeBack)Async\b")]
    private static partial Regex TakesBack();

    [GeneratedRegex(@"\bcrystals_(owed(_ledger)?|taken_back)\b")]
    private static partial Regex Tables();

    /// <summary>What an app from before the debts knows.</summary>
    [MessagePackObject]
    public sealed class OldBalances
    {
        [Key(0)] public long CrystalsPaid { get; set; }
        [Key(1)] public long CrystalsFree { get; set; }
        [Key(2)] public ItemCount[] Items { get; set; } = [];
    }
}
