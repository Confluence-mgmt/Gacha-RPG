using System.Reflection;
using Game.Contracts;
using Game.Server.Wallet;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

/// <summary>What the attack on T-042 found: mistakes of a feature must not make money, and one player must not stop the proof.</summary>
[Collection(ServerTests.Name)]
public sealed class WalletMistakeTests(PostgresFixture postgres)
{
    [Fact]
    public async Task PriceThatDoesNotFitIsRefused()
    {
        var (player, phone) = await RichPlayer();
        using var _ = phone;
        // 300 x 14,316,558 is 4,294,967,400. With 32 bits that would be 104.
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, async () =>
            await phone.Service<ITestShopService>().BuyMany(Request(300, 14_316_558)));
        await NothingChanged(player);
        Assert.Equal(400, (await phone.Service<ITestShopService>().BuyMany(Request(300, 2))).CrystalsFree);
    }

    /// <summary>The test above proves it for the project of the tests. The server's own project must say the same.</summary>
    [Fact]
    public void ServerIsBuiltToNoticeOverflow() => Assert.Contains(
        "<CheckForOverflowUnderflow>true</CheckForOverflowUnderflow>",
        File.ReadAllText(Path.Combine(FeatureTests.ServerSource(), "Game.Server.csproj")));

    [Theory]
    [InlineData(1001, StatusCode.FailedPrecondition, WalletErrorCodes.NotEnough)]
    [InlineData(-1, StatusCode.Internal, ErrorCodes.Internal)]
    public async Task RefusalThatIsCaughtStillUndoesAll(int price, StatusCode status, string code)
    {
        var (player, phone) = await RichPlayer();
        using var _ = phone;
        var request = Request(price, 0);
        for (var i = 0; i < 2; i++) // no answer was stored either
            await Refusal.IsAsync(status, code, async () => await phone.Service<ITestShopService>().GiveAndIgnore(request));
        await NothingChanged(player);
    }

    [Fact]
    public async Task EmptyListOfCostsIsRefused()
    {
        var (player, phone) = await RichPlayer();
        using var _ = phone;
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, async () =>
            await phone.Service<ITestShopService>().ForgetThePrice(Request(0, 0)));
        await NothingChanged(player);
    }

    /// <summary>TakeAsync(change, request, "x") must not compile: a list with "params" may be left out.</summary>
    [Fact]
    public void AmountsCannotBeLeftOut()
    {
        var methods = typeof(PlayerWallet).GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);
        Assert.Equal(["ExchangeAsync", "GiveAsync", "TakeAsync"], methods.Select(m => m.Name).Distinct().Order());
        foreach (var parameters in methods.Select(m => m.GetParameters()))
        {
            Assert.DoesNotContain(parameters, p => p.IsOptional);
            if (parameters[^1].GetCustomAttributes().Any(a => a.GetType().Name.StartsWith("ParamArray", StringComparison.Ordinal)
                || a.GetType().Name.StartsWith("ParamCollection", StringComparison.Ordinal)))
                Assert.Equal(typeof(Amount), parameters[^2].ParameterType);
        }
    }

    [Fact]
    public async Task ForgedItemNameCannotWriteALogLine()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log);
        using var phone = server.Connect((await server.NewPlayerAsync()).Token);
        var forged = "x\r\ncrit: Wrong balance\u2028" + new string('y', 5000);
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, async () =>
            await phone.Service<ITestWalletService>().Trade(new TradeRequest
            {
                RequestId = Guid.NewGuid(),
                Give = [new ItemCount { Item = forged, Count = 1 }],
            }));

        var line = Assert.Single(log.Lines, l => l.Contains("knows no currency", StringComparison.Ordinal));
        Assert.Contains(@"x\u000D\u000Acrit\u003A", line);
        Assert.DoesNotContain("\ncrit", line);
        Assert.DoesNotContain('\u2028', line);
        Assert.DoesNotContain(new string('y', 64), line);
    }

    [Fact]
    public async Task OnePlayerCannotStopTheProof()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log,
            ("Game:LedgerProofBiteSeconds", "2"), ("Game:LedgerProofPlayerSeconds", "2"));
        await ExecuteAsync(server.Database,
            """
            INSERT INTO players (id) SELECT gen_random_uuid() FROM generate_series(1, 1000);
            INSERT INTO wallet SELECT id, 'gold', 30 FROM players;
            INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id)
            SELECT player_id, item, 30, 30, 'test', gen_random_uuid() FROM wallet
            """);
        var slow = await Player(100);
        var (besideIt, behindIt) = (await Player(150), await Player(900));
        foreach (var player in new[] { besideIt, behindIt })
            await ExecuteAsync(server.Database, "UPDATE wallet SET amount = 31 WHERE player_id = @id", ("id", player));

        // Takes the place of the many millions of rows that would make one player this slow.
        await ExecuteAsync(server.Database,
            $"""
            ALTER TABLE wallet_ledger RENAME TO rows;
            CREATE VIEW wallet_ledger AS SELECT * FROM rows WHERE player_id <> '{slow}' OR pg_sleep(60) IS NOT NULL
            """);

        var wrong = await server.Services.GetServices<IHostedService>().OfType<LedgerProof>().Single().RunOnceAsync(default);

        Assert.Equal([new WrongBalance(besideIt, "gold", 31, 30), new WrongBalance(behindIt, "gold", 31, 30)], wrong);
        var critical = log.Lines.Where(l => l.StartsWith("Critical ", StringComparison.Ordinal)).ToArray();
        Assert.Equal(3, critical.Length);
        Assert.Single(critical, m => m.Contains(slow.ToString(), StringComparison.Ordinal) && m.Contains("not proved", StringComparison.Ordinal));

        Task<Guid> Player(int place) => ScalarAsync<Guid>(server.Database, $"SELECT id FROM players ORDER BY id OFFSET {place} LIMIT 1");
    }

    private static TestShopRequest Request(int price, int count) => new() { RequestId = Guid.NewGuid(), Price = price, Count = count };

    private async Task<(TestPlayer Player, TestClient Phone)> RichPlayer()
    {
        var player = await postgres.Server.NewPlayerAsync();
        var phone = postgres.Server.Connect(player.Token);
        await phone.Service<ITestWalletService>().Trade(new TradeRequest
        {
            RequestId = Guid.NewGuid(),
            Give = [new ItemCount { Item = "crystals", Count = 1000 }],
        });
        return (player, phone);
    }

    private async Task NothingChanged(TestPlayer player) => Assert.Equal("crystals_free 1000, 1 row", await ScalarAsync<string>(
        postgres.Shared,
        """
        SELECT (SELECT string_agg(item || ' ' || amount, ', ') FROM wallet WHERE player_id = @id)
            || ', ' || (SELECT count(*) FROM wallet_ledger WHERE player_id = @id) || ' row'
        """, ("id", player.Id)));
}
