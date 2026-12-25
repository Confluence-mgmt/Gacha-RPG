using System.Reflection;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;
using Npgsql;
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

    [Theory]
    [InlineData(5)]
    [InlineData(1001)]
    public async Task WalletWorkThatIsNotAwaitedIsRefused(int price)
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log);
        var (player, phone) = await RichPlayer(server);
        using var _ = phone;

        // The table is locked until the change has long ended, so that the wallet is surely still at work then.
        await using var other = new NpgsqlConnection(server.Database);
        await other.OpenAsync();
        await using var transaction = await other.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("LOCK TABLE wallet", other, transaction)) await hold.ExecuteNonQueryAsync();
        var call = Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, async () =>
            await phone.Service<ITestShopService>().ForgetToWait(Request(price, 0)));
        while (!call.IsCompleted && await ScalarAsync<long>(server.Database, "SELECT count(*) FROM pg_locks WHERE NOT granted") == 0)
            await Task.Delay(20);
        await Task.Delay(300);
        await transaction.CommitAsync();
        await call;

        await NothingChanged(player, server);
        Assert.Contains(log.Lines, l => l.Contains("is not awaited", StringComparison.Ordinal));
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
        await Fill(server.Database);
        var slow = await Player(server.Database, 100);
        var (besideIt, behindIt) = (await Player(server.Database, 150), await Player(server.Database, 900));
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
        Assert.Collection(Critical(log),
            line => Assert.Contains($"player {slow} is not proved", line),
            line => Assert.Contains($"Wrong balance: player {besideIt} has 31 gold, the ledger says 30", line),
            line => Assert.Contains($"Wrong balance: player {behindIt} has 31 gold, the ledger says 30", line),
            line => Assert.Contains("incomplete: 1 of 1000 players", line));
    }

    /// <summary>A group that fails for a reason that is not about one player, such as a locked table.</summary>
    [Fact]
    public async Task FailingGroupLosesNoFinding()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log);
        await Fill(server.Database);
        var (before, failing, behind) =
            (await Player(server.Database, 100), await Player(server.Database, 300), await Player(server.Database, 900));
        foreach (var player in new[] { before, behind })
            await ExecuteAsync(server.Database, "UPDATE wallet SET amount = 31 WHERE player_id = @id", ("id", player));
        await ExecuteAsync(server.Database,
            $"""
            CREATE FUNCTION fail() RETURNS boolean LANGUAGE plpgsql AS 'BEGIN RAISE EXCEPTION USING ERRCODE = ''lock_not_available''; END';
            ALTER TABLE wallet_ledger RENAME TO rows;
            CREATE VIEW wallet_ledger AS SELECT * FROM rows WHERE player_id <> '{failing}' OR fail()
            """);

        var wrong = await server.Services.GetServices<IHostedService>().OfType<LedgerProof>().Single().RunOnceAsync(default);

        Assert.Equal([before, behind], wrong.Select(w => w.Player));
        Assert.Collection(Critical(log),
            line => Assert.Contains($"Wrong balance: player {before} has 31 gold", line),
            line => Assert.Contains("are not proved", line),
            line => Assert.Contains($"Wrong balance: player {behind} has 31 gold", line),
            line => Assert.Contains("incomplete: 200 of 1000 players", line));
    }

    [Fact]
    public async Task ProofRunsEveryNightAndSaysWhatIsWrong()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database);
        var player = (await server.NewPlayerAsync()).Id;
        await ExecuteAsync(database, "INSERT INTO wallet VALUES (@id, 'gold', 7)", ("id", player));
        var log = new LogCatcher();
        using var logs = LoggerFactory.Create(b => b.AddProvider(log));
        var clock = new Clock(new DateTimeOffset(2026, 12, 25, 1, 0, 0, TimeSpan.Zero));
        using var proof = ProofAtThree(server, logs, clock);
        await proof.StartAsync(default);

        await clock.SomebodyWaits();
        clock.Advance(new TimeSpan(1, 59, 59));
        Assert.Empty(log.Lines); // 02:59:59
        for (var night = 1; night <= 2; night++)
        {
            clock.Advance(night == 1 ? TimeSpan.FromSeconds(1) : TimeSpan.FromDays(1));
            await clock.SomebodyWaits(); // for the next night, so this one is done
            Assert.Equal(night, Critical(log).Length);
            Assert.All(Critical(log), line => Assert.Contains($"Wrong balance: player {player} has 7 gold, the ledger says 0", line));
        }
        await proof.StopAsync(default);
    }

    [Fact]
    public async Task ProofThatBreaksOffIsTriedAgainAfterAnHour()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database);
        var player = (await server.NewPlayerAsync()).Id;
        await ExecuteAsync(database, "INSERT INTO wallet VALUES (@id, 'gold', 7); ALTER TABLE players RENAME TO away", ("id", player));
        var log = new LogCatcher();
        using var logs = LoggerFactory.Create(b => b.AddProvider(log));
        var clock = new Clock(new DateTimeOffset(2026, 12, 25, 2, 0, 0, TimeSpan.Zero));
        using var proof = ProofAtThree(server, logs, clock);
        await proof.StartAsync(default);

        await clock.SomebodyWaits();
        clock.Advance(TimeSpan.FromHours(1));
        await clock.SomebodyWaits();
        Assert.Contains("incomplete: it broke off after 0 players", Assert.Single(Critical(log)));

        await ExecuteAsync(database, "ALTER TABLE away RENAME TO players");
        clock.Advance(new TimeSpan(0, 59, 59));
        Assert.Single(Critical(log));
        clock.Advance(TimeSpan.FromSeconds(1));
        await clock.SomebodyWaits();
        Assert.Contains($"Wrong balance: player {player} has 7 gold", Critical(log)[1]);
        await proof.StopAsync(default);
    }

    /// <summary>A fault that hits everybody must not write a million lines, and must not look like a finished proof.</summary>
    [Fact]
    public async Task ProofStopsWhenAlmostEverythingIsWrong()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log);
        await Fill(server.Database);
        await ExecuteAsync(server.Database, "UPDATE wallet SET amount = 31");

        var wrong = await server.Services.GetServices<IHostedService>().OfType<LedgerProof>().Single().RunOnceAsync(default);

        Assert.Equal(200, wrong.Count); // the first group
        Assert.Equal(201, Critical(log).Length);
        Assert.Contains("incomplete: it stopped after 200 wrong balances", Critical(log)[^1]);
    }

    private static LedgerProof ProofAtThree(TestServer server, ILoggerFactory logs, TimeProvider clock) => new(
        server.Services.GetRequiredService<NpgsqlDataSource>(), Options.Create(new ServerSettings { LedgerProofHourUtc = 3 }),
        logs.CreateLogger<LedgerProof>(), clock);

    private static string[] Critical(LogCatcher log) =>
        [.. log.Lines.Where(l => l.StartsWith("Critical ", StringComparison.Ordinal))];

    /// <summary>1,000 players with 30 gold each: five groups.</summary>
    private static Task Fill(string database) => ExecuteAsync(database,
        """
        INSERT INTO players (id) SELECT gen_random_uuid() FROM generate_series(1, 1000);
        INSERT INTO wallet SELECT id, 'gold', 30 FROM players;
        INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id)
        SELECT player_id, item, 30, 30, 'test', gen_random_uuid() FROM wallet
        """);

    private static Task<Guid> Player(string database, int place) =>
        ScalarAsync<Guid>(database, $"SELECT id FROM players ORDER BY id OFFSET {place} LIMIT 1");

    private static TestShopRequest Request(int price, int count) => new() { RequestId = Guid.NewGuid(), Price = price, Count = count };

    private async Task<(TestPlayer Player, TestClient Phone)> RichPlayer(TestServer? server = null)
    {
        server ??= postgres.Server;
        var player = await server.NewPlayerAsync();
        var phone = server.Connect(player.Token);
        await phone.Service<ITestWalletService>().Trade(new TradeRequest
        {
            RequestId = Guid.NewGuid(),
            Give = [new ItemCount { Item = "crystals", Count = 1000 }],
        });
        return (player, phone);
    }

    private async Task NothingChanged(TestPlayer player, TestServer? server = null) => Assert.Equal("crystals_free 1000, 1 row", await ScalarAsync<string>(
        (server ?? postgres.Server).Database,
        """
        SELECT (SELECT string_agg(item || ' ' || amount, ', ') FROM wallet WHERE player_id = @id)
            || ', ' || (SELECT count(*) FROM wallet_ledger WHERE player_id = @id) || ' row'
        """, ("id", player.Id)));

    /// <summary>A clock that stands still until told, and knows when the job has gone to sleep.</summary>
    private sealed class Clock(DateTimeOffset start) : FakeTimeProvider(start)
    {
        private readonly SemaphoreSlim _sleeps = new(0);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            var timer = base.CreateTimer(callback, state, dueTime, period);
            _sleeps.Release();
            return timer;
        }

        public async Task SomebodyWaits() => Assert.True(await _sleeps.WaitAsync(TimeSpan.FromSeconds(30)), "the job does not wait for the night");
    }
}
