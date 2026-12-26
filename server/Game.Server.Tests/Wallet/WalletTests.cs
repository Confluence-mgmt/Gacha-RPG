using System.Collections.Concurrent;
using Game.Contracts;
using Game.Server.Wallet;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class WalletTests(PostgresFixture postgres)
{
    private readonly TestServer _server = postgres.Server;

    [Fact]
    public async Task PaidAndFree()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        Assert.Equal("paid 0, free 0", Show(await phone.Service<IWalletService>().GetWallet()));

        Assert.Equal("paid 20, free 30, gold 7", Show(await Trade(phone, buy: 20, give: [("crystals", 30), ("gold", 7)])));
        Assert.Equal("paid 20, free 5", Show(await Trade(phone, take: [("crystals", 25)])));
        Assert.Equal("paid 10, free 0", Show(await Trade(phone, take: [("crystals", 15)])));
        Assert.Equal("paid 10, free 0, gold 0", Show(await Trade(phone, take: [("gold", 7)]))); // the app must learn of the zero
        Assert.Equal("paid 10, free 0", Show(await phone.Service<IWalletService>().GetWallet()));

        // What is given does not help to pay, and nobody can ask for one kind.
        await NotEnough(phone, take: [("crystals", 11)], give: [("crystals", 100)]);
        foreach (var kind in new[] { WalletItems.CrystalsPaid, WalletItems.CrystalsFree, "golb" })
            await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, async () => await Trade(phone, give: [(kind, 1)]));
        Assert.Equal("paid 10, free 0", Show(await phone.Service<IWalletService>().GetWallet()));
    }

    [Fact]
    public async Task CountsWhatTheConfigNames()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), TestConfig.With(
            ("growth", """{ "materials": [{ "id": "ma_01", "unearnable": "test" }], "steps": [] }"""),
            ("shop", """{ "currencies": [{ "id": "crystals" }, { "id": "arena_medals" }], "shops": [] }""")));
        using var phone = server.Connect((await server.NewPlayerAsync()).Token);
        Assert.Equal("paid 0, free 0, arena_medals 2, ma_01 3", Show(await Trade(phone, give: [("ma_01", 3), ("arena_medals", 2)])));
        Assert.Equal("paid 0, free 0, ma_01 1", Show(await Trade(phone, take: [("ma_01", 2)])));
    }

    [Fact]
    public async Task RefusalLeavesNothingBehind()
    {
        var (a, b) = (await _server.NewPlayerAsync(), await _server.NewPlayerAsync());
        using var phoneA = _server.Connect(a.Token);
        using var phoneB = _server.Connect(b.Token);
        await Trade(phoneA, give: [("gold", 10)]);
        await Trade(phoneB, give: [("crystals", 10), ("gold", 100)]);

        // Enough gold, no crystals. B's do not count. Bought ones in the same change are undone with it.
        await NotEnough(phoneA, buy: 4, take: [("gold", 10), ("crystals", 5)]);

        Assert.Equal("paid 0, free 0, gold 10", Show(await phoneA.Service<IWalletService>().GetWallet()));
        Assert.Equal(1, await LedgerRows(a));
        Assert.Equal("paid 0, free 10, gold 100", Show(await phoneB.Service<IWalletService>().GetWallet()));
    }

    [Fact]
    public async Task LedgerSaysWhy()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await Trade(phone, give: [("gold", 10)]);
        var request = Request(0, [("gold", 4)], []);
        await phone.Service<ITestWalletService>().Trade(request);

        Assert.Equal("gold -4 = 6, Test.Trade", await ScalarAsync<string>(_server.Database,
            """
            SELECT format('%s %s = %s, %s', item, change, balance_after, reason)
            FROM wallet_ledger WHERE player_id = @me AND request_id = @request
            """, ("me", player.Id), ("request", request.RequestId)));
    }

    [Fact]
    public async Task LedgerAlwaysAddsUp()
    {
        const int Players = 40, LoopsEach = 2, ChangesEach = 125; // 10,000
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync());
        var (done, refused) = (0, 0);
        await Parallel.ForEachAsync(Enumerable.Range(0, Players), new ParallelOptions { MaxDegreeOfParallelism = 20 }, async (seed, _) =>
        {
            using var phone = server.Connect((await server.NewPlayerAsync()).Token);
            var expected = new ConcurrentDictionary<string, long>();
            await Task.WhenAll(Enumerable.Range(0, LoopsEach).Select(async loop =>
            {
                var random = new Random((seed * LoopsEach) + loop);
                for (var i = 0; i < ChangesEach; i++)
                {
                    var buy = random.Next(4) == 0 ? random.Next(20) : 0;
                    var (take, give) = (random.Next(2) == 0 ? [] : Some(random, 60), Some(random, 20));
                    try
                    {
                        await Trade(phone, buy, take, give);
                    }
                    catch (RpcException e) when (e.Status.Detail == WalletErrorCodes.NotEnough)
                    {
                        Interlocked.Increment(ref refused);
                        continue;
                    }
                    Interlocked.Increment(ref done);
                    foreach (var (item, count) in take.Select(t => (t.Item, -t.Count)).Concat(give).Append(("crystals", buy)))
                        expected.AddOrUpdate(item, count, (_, before) => before + count);
                }
            }));

            var wallet = await phone.Service<IWalletService>().GetWallet();
            Assert.Equal(expected["crystals"], wallet.CrystalsPaid + wallet.CrystalsFree);
            Assert.Equal(expected["gold"], wallet.Items.SingleOrDefault()?.Count ?? 0);
        });
        Assert.Equal(Players * LoopsEach * ChangesEach, done + refused);
        Assert.True(done > 3000 && refused > 1000, $"{done} done, {refused} refused: the test no longer tries both");

        // Not with the server's own proof, which could be wrong in the same way.
        Assert.Equal(0, await ScalarAsync<long>(server.Database,
            """
            SELECT count(*) FROM wallet w
            WHERE amount <> (SELECT sum(change) FROM wallet_ledger l WHERE (l.player_id, l.item) = (w.player_id, w.item))
               OR amount <> (SELECT balance_after FROM wallet_ledger l WHERE (l.player_id, l.item) = (w.player_id, w.item) ORDER BY id DESC LIMIT 1)
            """));
        Assert.Equal(
            await ScalarAsync<long>(server.Database, "SELECT count(*) FROM wallet"),
            await ScalarAsync<long>(server.Database, "SELECT count(*) FROM (SELECT DISTINCT player_id, item FROM wallet_ledger) l"));
        Assert.Empty(await Proof(server).RunOnceAsync(default));

        var below = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(server.Database, "UPDATE wallet SET amount = -1"));
        Assert.Equal(PostgresErrorCodes.CheckViolation, below.SqlState);

        static (string Item, long Count)[] Some(Random random, int most) =>
            [("crystals", random.Next(most)), ("gold", random.Next(most)), ("gold", random.Next(3))];
    }

    /// <summary>Tried as the owner of the table and superuser, who may do more than any server of ours.</summary>
    [Theory]
    [InlineData("UPDATE wallet_ledger SET change = 5")]
    [InlineData("UPDATE wallet_ledger SET reason = 'x' WHERE false")]
    [InlineData("DELETE FROM wallet_ledger")]
    [InlineData("TRUNCATE wallet_ledger")]
    [InlineData("TRUNCATE players CASCADE")]
    [InlineData("SET session_replication_role = replica; DELETE FROM wallet_ledger")]
    [InlineData("MERGE INTO wallet_ledger l USING players p ON l.player_id = p.id WHEN MATCHED THEN DELETE")]
    [InlineData("INSERT INTO wallet_ledger OVERRIDING SYSTEM VALUE SELECT * FROM wallet_ledger ON CONFLICT (id) DO UPDATE SET change = 5")]
    public async Task LedgerIsAppendOnly(string attack)
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await Trade(phone, give: [("gold", 10)]);

        var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_server.Database, attack));

        Assert.Equal((PostgresErrorCodes.RestrictViolation, "wallet_ledger is append-only"), (e.SqlState, e.MessageText.Split(':')[0]));
        Assert.Equal(1, await LedgerRows(player));
    }

    [Fact]
    public async Task PlayerWithALedgerCannotVanish()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await Trade(phone, give: [("gold", 10)]);
        var e = await Assert.ThrowsAsync<PostgresException>(() =>
            ExecuteAsync(_server.Database, "DELETE FROM players WHERE id = @id", ("id", player.Id)));
        Assert.Equal(PostgresErrorCodes.ForeignKeyViolation, e.SqlState);
    }

    [Fact]
    public async Task RepeatChargesOnce()
    {
        await using var second = await TestServer.StartAsync(_server.Database);
        var player = await _server.NewPlayerAsync();
        var phones = await Phones(20, player, _server, second);
        await Trade(phones[0], give: [("crystals", 100)]);

        var request = Request(0, [("crystals", 30)], []);
        var answers = await Task.WhenAll(phones.Select(async p => Show(await p.Service<ITestWalletService>().Trade(request))));

        Assert.All(answers, answer => Assert.Equal("paid 0, free 70", answer));
        Assert.Equal(2, await LedgerRows(player));

        // Later, when the balance is another one, it is still the first answer.
        await Trade(phones[0], take: [("crystals", 70)]);
        Assert.Equal("paid 0, free 70", Show(await phones[1].Service<ITestWalletService>().Trade(request)));
        Assert.Equal("paid 0, free 0", Show(await phones[0].Service<IWalletService>().GetWallet()));
        foreach (var phone in phones) phone.Dispose();
    }

    [Fact]
    public async Task NoDoubleSpend()
    {
        await using var second = await TestServer.StartAsync(_server.Database); // a lock inside one server would not be enough
        var player = await _server.NewPlayerAsync();
        var phones = await Phones(20, player, _server, second);
        await Trade(phones[0], buy: 15, give: [("crystals", 20)]);

        // Enough for three of the twenty.
        var paid = await Task.WhenAll(phones.Select(async phone =>
        {
            try
            {
                await Trade(phone, take: [("crystals", 10)]);
                return true;
            }
            catch (RpcException e) when (e.Status.Detail == WalletErrorCodes.NotEnough)
            {
                return false;
            }
        }));

        Assert.Equal(3, paid.Count(p => p));
        Assert.Equal("paid 5, free 0", Show(await phones[0].Service<IWalletService>().GetWallet()));
        foreach (var phone in phones) phone.Dispose();
    }

    [Fact]
    public async Task NightlyProofFindsIt()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync());
        await ExecuteAsync(server.Database,
            """
            INSERT INTO players (id) SELECT gen_random_uuid() FROM generate_series(1, 1000);
            INSERT INTO wallet SELECT id, item, 30 FROM players, unnest('{crystals_free,gold}'::text[]) item;
            INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id)
            SELECT player_id, item, change, 30, 'test', gen_random_uuid() FROM wallet, unnest('{50,-20}'::bigint[]) change
            """);
        Assert.Empty(await Proof(server).RunOnceAsync(default));

        // One in the first group and one in the last.
        var player = await ScalarAsync<Guid>(server.Database, "SELECT id FROM players ORDER BY id DESC LIMIT 1");
        var first = await ScalarAsync<Guid>(server.Database, "SELECT id FROM players ORDER BY id LIMIT 1");
        await Set(player, 31);
        Assert.Equal([new WrongBalance(player, "gold", 31, 30)], await Proof(server).RunOnceAsync(default));
        await Set(first, 29);
        Assert.Equal(
            [new WrongBalance(first, "gold", 29, 30), new WrongBalance(player, "gold", 31, 30)], await Proof(server).RunOnceAsync(default));
        await Set(first, 30);

        // The balance itself is gone, and one that no ledger row explains.
        await ExecuteAsync(server.Database, "DELETE FROM wallet WHERE player_id = @id AND item = 'gold'", ("id", player));
        await ExecuteAsync(server.Database, "INSERT INTO wallet VALUES (@id, 'ma_01', 1)", ("id", player));
        Assert.Equal(
            [new WrongBalance(player, "gold", 0, 30), new WrongBalance(player, "ma_01", 1, 0)],
            (await Proof(server).RunOnceAsync(default)).OrderBy(w => w.Item));

        Task Set(Guid id, int gold) => ExecuteAsync(server.Database,
            "UPDATE wallet SET amount = @gold WHERE player_id = @id AND item = 'gold'", ("id", id), ("gold", gold));
    }

    private static LedgerProof Proof(TestServer server) => server.Services.GetServices<IHostedService>().OfType<LedgerProof>().Single();

    private static async Task<TestClient[]> Phones(int count, TestPlayer player, params TestServer[] servers)
    {
        var phones = Enumerable.Range(0, count).Select(i => servers[i % servers.Length].Connect(player.Token)).ToArray();
        await Task.WhenAll(phones.Select(async p => await p.Player.GetState())); // connected before the race begins
        return phones;
    }

    private static async Task<Balances> Trade(
        TestClient phone, long buy = 0, (string Item, long Count)[]? take = null, (string Item, long Count)[]? give = null) =>
        await phone.Service<ITestWalletService>().Trade(Request(buy, take ?? [], give ?? []));

    private static Task NotEnough(
        TestClient phone, long buy = 0, (string Item, long Count)[]? take = null, (string Item, long Count)[]? give = null) =>
        Refusal.IsAsync(StatusCode.FailedPrecondition, WalletErrorCodes.NotEnough, () => Trade(phone, buy, take, give));

    private static TradeRequest Request(long buy, (string Item, long Count)[] take, (string Item, long Count)[] give) => new()
    {
        RequestId = Guid.NewGuid(),
        Buy = buy,
        Take = [.. take.Select(t => new ItemCount { Item = t.Item, Count = t.Count })],
        Give = [.. give.Select(g => new ItemCount { Item = g.Item, Count = g.Count })],
    };

    private static string Show(Balances b) =>
        string.Concat($"paid {b.CrystalsPaid}, free {b.CrystalsFree}", string.Concat(b.Items.Select(i => $", {i.Item} {i.Count}")));

    private Task<long> LedgerRows(TestPlayer player) =>
        ScalarAsync<long>(_server.Database, "SELECT count(*) FROM wallet_ledger WHERE player_id = @id", ("id", player.Id));
}
