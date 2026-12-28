using Game.Contracts;
using Game.Server.Wallet;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using static Game.Server.Tests.CrystalsOwedTests;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

[Collection(ServerTests.Name)]
public sealed class LedgerProofTests(PostgresFixture postgres)
{
    [Fact]
    public async Task CountsWhatIsOwed()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log);
        var (one, two) = (await server.NewPlayerAsync(), await server.NewPlayerAsync());
        foreach (var player in new[] { one, two })
        {
            using var phone = server.Connect(player.Token);
            await TradeAsync(phone, buy: 10, give: 5);
            await RefundAsync(phone, Guid.NewGuid(), 40);
            await TradeAsync(phone, give: 5);
        }
        Assert.Empty(await ProofAsync(server));

        // Forgiven by hand, made larger by hand, gone, and one that no history explains.
        await ExecuteAsync(server.Database, "UPDATE crystals_owed SET amount = 0 WHERE player_id = @me", ("me", one.Id));
        Assert.Equal([new WrongBalance(one.Id, "crystals_owed", 0, 20)], await ProofAsync(server));
        Assert.Contains(log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains($"player {one.Id} has 0 crystals_owed, the ledger says 20", StringComparison.Ordinal));
        await ExecuteAsync(server.Database, "UPDATE crystals_owed SET amount = 21 WHERE player_id = @me", ("me", one.Id));
        Assert.Equal([new WrongBalance(one.Id, "crystals_owed", 21, 20)], await ProofAsync(server));
        await ExecuteAsync(server.Database, "DELETE FROM crystals_owed WHERE player_id = @me", ("me", one.Id));
        Assert.Equal([new WrongBalance(one.Id, "crystals_owed", 0, 20)], await ProofAsync(server));
        await ExecuteAsync(server.Database, "INSERT INTO crystals_owed VALUES (@me, 20)", ("me", one.Id));
        Assert.Empty(await ProofAsync(server));
        var three = await server.NewPlayerAsync();
        await ExecuteAsync(server.Database, "INSERT INTO crystals_owed VALUES (@me, 1)", ("me", three.Id));
        Assert.Equal([new WrongBalance(three.Id, "crystals_owed", 1, 0)], await ProofAsync(server));
        await ExecuteAsync(server.Database, "DELETE FROM crystals_owed WHERE player_id = @me", ("me", three.Id));

        // Each sum is right, and still nobody may have both.
        await ExecuteAsync(server.Database,
            """
            UPDATE wallet SET amount = 3 WHERE player_id = @me AND item = 'crystals_free';
            INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id) VALUES (@me, 'crystals_free', 3, 3, 'test', gen_random_uuid())
            """, ("me", two.Id));
        Assert.Equal([new WrongBalance(two.Id, "crystals_beside_a_debt", 3, 0)], await ProofAsync(server));
    }

    internal static Task<IReadOnlyList<WrongBalance>> ProofAsync(TestServer server) =>
        server.Services.GetServices<IHostedService>().OfType<LedgerProof>().Single().RunOnceAsync(default);
}
