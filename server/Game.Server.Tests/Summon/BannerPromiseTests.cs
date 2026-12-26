using Game.Config;
using Game.Contracts;
using Game.Server.Summon;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Summon.SummonContent;

namespace Game.Server.Tests.Summon;

/// <summary>An end that players have seen never moves earlier (ruling R52): when the server starts, and when a config goes live.</summary>
[Collection(ServerTests.Name)]
public sealed class BannerPromiseTests(PostgresFixture postgres)
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

    /// <summary>The banner before was open from Now - 5 to Now + 9.</summary>
    public static TheoryData<string, int?, int?, string> Followers => new()
    {
        { "b", -5, 9, "" }, { "b", -5, 10, "" }, { "b", null, null, "" }, { "b", 0, 9, "" },
        { "b", -5, 8, "only move later" }, { "b", 1, 20, "later start" }, { "other", -5, 9, "gone before that" },
    };

    [Theory, MemberData(nameof(Followers))]
    public void WhatMayFollowABannerThatIsOpen(string id, int? starts, int? ends, string problem)
    {
        BannerTime[] before = [new("b", Now.AddDays(-5), Now.AddDays(9))], after = [new(id, At(starts), At(ends))];
        if (problem.Length == 0) BannerTime.CheckFollow(after, before, Now);
        else Assert.Contains(problem, Assert.Throws<ArgumentException>(() => BannerTime.CheckFollow(after, before, Now)).Message);

        static DateTimeOffset? At(int? days) => days is { } d ? Now.AddDays(d) : null;
    }

    /// <summary>What is over, what has not begun and what never had an end may go. From its first moment on it may not, and at its end it is over.</summary>
    [Fact]
    public void WhatPromisedNothingMayGo()
    {
        BannerTime.CheckFollow([], [new("over", Now.AddDays(-9), Now), new("soon", Now.AddTicks(1), Now.AddDays(3)), new("standard", null, null)], Now);
        Assert.Throws<ArgumentException>(() => BannerTime.CheckFollow([], [new("now", Now, Now.AddDays(3))], Now));
        Assert.Throws<ArgumentException>(() => BannerTime.CheckFollow([], [new("last", null, Now.AddTicks(1))], Now));
    }

    [Fact]
    public async Task AConfigThatTakesBackABannerDoesNotStart()
    {
        var database = await postgres.NewDatabaseAsync();
        var (starts, ends) = (Hours(-20), Hours(200));
        await (await StartsAsync(AsItIs, ends)).DisposeAsync();
        await (await StartsAsync(AsItIs, ends)).DisposeAsync();
        Assert.Equal(1L, await RowsAsync());
        foreach (var broken in new[] { () => StartsAsync(AsItIs, ends.AddHours(-1)), () => StartsAsync(Changed("lim_a", null), ends) })
        {
            var refused = await Assert.ThrowsAnyAsync<Exception>(broken);
            Assert.Contains("takes back what players were promised: banner lim_a", refused.ToString(), StringComparison.Ordinal);
        }
        Assert.Equal(1L, await RowsAsync());
        // A refused one does not become what the next one is compared with, and servers that start together write it once.
        foreach (var server in await Task.WhenAll(StartsAsync(AsItIs, ends.AddHours(1)), StartsAsync(AsItIs, ends.AddHours(1)))) await server.DisposeAsync();
        Assert.Equal(2L, await RowsAsync());
        await Assert.ThrowsAnyAsync<Exception>(() => StartsAsync(AsItIs, ends));
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(database, "DELETE FROM banner_books"));

        Task<TestServer> StartsAsync(ConfigFiles files, DateTimeOffset end) => TestServer.StartAsync(database, Setting(files), SummonKnobs.Start(("lim_a", new(starts, end, null))));
        Task<long> RowsAsync() => ScalarAsync<long>(database, "SELECT count(*) FROM banner_books");
    }

    /// <summary>The players keep the banners they had, and the log says so. The rest of the config is live.</summary>
    [Fact]
    public async Task AConfigThatTakesBackABannerChangesNone()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, Setting(AsItIs));
        OpenAll(server);
        var (_, phone) = await server.PlayerAsync(1_000);
        using var _1 = phone;
        var before = (await phone.PageAsync("lim_a")).Info.Version;

        GoLive(server, Changed("lim_a", null));
        Assert.Equal(before, (await phone.PageAsync("lim_a")).Info.Version);
        await phone.PullAsync("lim_a");
        Assert.Contains(log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("do not go live", StringComparison.Ordinal) && line.Contains("banner lim_a", StringComparison.Ordinal));

        // One that does not fit together closes no banner either. The checks of the config refuse all that we know of, so this one is broken behind them.
        server.Knobs().IsBroken = banner => banner.CrystalsSingle == 14;
        GoLive(server, Changed("lim_a", banner => banner["crystalsSingle"] = 14));
        await phone.PullAsync("lim_a");
        Assert.Contains(log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("do not go live", StringComparison.Ordinal) && line.Contains("lim_a: ends before it starts", StringComparison.Ordinal));

        // The next good one is live again.
        GoLive(server, Changed("lim_a", banner => banner["crystalsSingle"] = 13));
        Assert.NotEqual(before, (await phone.PageAsync("lim_a")).Info.Version);
    }

    /// <summary>Whoever uploads a config calls this, or a restart would only know what the server started with.</summary>
    [Fact]
    public async Task APromiseOfAConfigThatWentLiveIsKept()
    {
        var database = await postgres.NewDatabaseAsync();
        var (starts, ends) = (Hours(-20), Hours(200));
        await using (var first = await StartsAsync(ends))
        {
            first.Knobs().Terms["lim_a"] = new(starts, ends.AddHours(48), null);
            GoLive(first, Changed("lim_a", banner => banner["crystalsSingle"] = 13));
            await first.Services.GetServices<IHostedService>().OfType<BannerPromises>().Single().KeepAsync(default);
        }
        await Assert.ThrowsAnyAsync<Exception>(() => StartsAsync(ends.AddHours(1)));
        await (await StartsAsync(ends.AddHours(48))).DisposeAsync();

        Task<TestServer> StartsAsync(DateTimeOffset end) => TestServer.StartAsync(database, Setting(AsItIs), SummonKnobs.Start(("lim_a", new(starts, end, null))));
    }

    [Fact]
    public void TheJobRuns() => Assert.Contains(postgres.Server.Services.GetServices<IHostedService>(), service => service is BannerPromises);
}
