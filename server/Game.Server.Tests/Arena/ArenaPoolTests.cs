using Game.Server.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>The one job that keeps a connection while its work opens others: README.md of Arena/ says why it may.</summary>
[Collection(ServerTests.Name)]
public sealed class ArenaPoolTests(PostgresFixture postgres)
{
    [Fact]
    public async Task ASeasonEndsWithTwoConnections()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var arena = await ArenaServer.StartAsync(postgres, null, (ServerApp.DatabaseVariable, database + ";Maximum Pool Size=4;Timeout=10"));
        using var master = await arena.NewMasterAsync(1_400);
        var others = await Task.WhenAll(Enumerable.Range(0, 9).Select(_ => arena.NewAsync(defense: false)));
        foreach (var one in others) await one.SetAsync("season_fights = 1, season_wins = 1");

        arena.Now = ArenaSamples.T("2026-04-10 21:00");
        await using (await OneAsync())
        await using (await OneAsync())
            Assert.True(await arena.Job().RunOnceAsync(default));
        Assert.Empty(arena.Faults);
        Assert.Equal(10, await ScalarAsync<long>(database, "SELECT count(*) FROM arena_paid"));
        Assert.True(await ScalarAsync<bool>(database, "SELECT done_at IS NOT NULL AND masters = 1 FROM arena_seasons"));
        foreach (var one in others) one.Dispose();

        ValueTask<NpgsqlConnection> OneAsync() => arena.Server.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
    }
}
