using Game.Server.Data;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests;

/// <summary>Must-hold 4 for what no phone asked for: every server runs a job, and each player gets the reward once.</summary>
[Collection(ServerTests.Name)]
public sealed class JobRewardTests(PostgresFixture postgres)
{
    private readonly TestServer _server = postgres.Server;

    [Fact]
    public async Task TwoServersGiveOnce()
    {
        await using var second = await TestServer.StartAsync(_server.Database);
        var players = new List<Guid>();
        for (var i = 0; i < 20; i++) players.Add((await _server.NewPlayerAsync()).Id);
        var name = NewName();

        await Task.WhenAll(new[] { _server, second, _server, second }.Select(s => Task.Run(() => Job(s).RunOnceAsync(name, Today, players, default))));
        await Job(second).RunOnceAsync(name, Today, players, default); // and once more, as after a restart

        foreach (var player in players) Assert.Equal("100 in 1 row", await Has(player));

        // Another day and another job are other rewards.
        await Job(_server).RunOnceAsync(name, Today.AddDays(-1), players[..1], default);
        await Job(_server).RunOnceAsync(NewName(), Today, players[..1], default);
        Assert.Equal("300 in 3 row", await Has(players[0]));
        Assert.Equal("100 in 1 row", await Has(players[1]));
    }

    /// <summary>Answers are forgotten after 7 days. A job that came back for an older day would give a second time.</summary>
    [Fact]
    public async Task DayThatMayBeForgottenIsRefused()
    {
        var player = (await _server.NewPlayerAsync()).Id;
        foreach (var days in new[] { -400, -7, -6, 1 })
            await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() =>
                Job(_server).RunOnceAsync(NewName(), Today.AddDays(days), [player], default));
        Assert.Equal("0 in 0 row", await Has(player));
        await Job(_server).RunOnceAsync(NewName(), Today.AddDays(-5), [player], default);
        Assert.Equal("100 in 1 row", await Has(player));
    }

    /// <summary>With a change of its own a job could give without the player's lock and without a request id.</summary>
    [Fact]
    public async Task OnlyTheHandlerMakesAChange()
    {
        await using var connection = await _server.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        foreach (var key in new[] { null, new object(), _server.Services.GetRequiredService<ChangeHandler>() })
            Assert.Throws<InvalidOperationException>(() => new Change(key!, connection, transaction, Guid.NewGuid(), default));
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static string NewName() => "Test.Gift" + Guid.NewGuid().ToString("N");

    private static GiftJob Job(TestServer server) => ActivatorUtilities.CreateInstance<GiftJob>(server.Services);

    private Task<string> Has(Guid player) => ScalarAsync<string>(_server.Database,
        """
        SELECT coalesce((SELECT sum(amount) FROM wallet WHERE player_id = @id), 0)
            || ' in ' || (SELECT count(*) FROM wallet_ledger WHERE player_id = @id) || ' row'
        """, ("id", player));
}
