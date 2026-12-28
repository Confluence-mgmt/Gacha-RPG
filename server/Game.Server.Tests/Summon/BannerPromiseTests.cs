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

    /// <summary>
    /// T-184: the day on which its hero comes to the standard banner was told too, and it is after the end. So the row stays as it is for ever.
    /// The banner before was open from Now - 5 to Now + 9, its hero h joins on Now + 100. Each of these is asked while it is open, right at its
    /// end, before that day and long after it.
    /// </summary>
    [Theory]
    [InlineData("b", -5, "h", 100, "")]
    [InlineData("b", -5, "h", 99, "")]
    [InlineData("b", -5, "h", 101, "may only move earlier")]
    [InlineData("b", -5, "h", null, "may only move earlier")]
    [InlineData("b", -5, "other", 100, "it promised h")]
    [InlineData("b", -5, null, null, "may only move earlier")]
    [InlineData("b", 999, "h", 100, "until a later start")]
    [InlineData("other", -5, "h", 100, "it is gone")]
    public void TheDayOfItsHeroIsKeptForEver(string id, int starts, string? hero, int? joins, string problem)
    {
        BannerTime[] before = [new("b", Now.AddDays(-5), Now.AddDays(9), Now.AddDays(100), "h")];
        BannerTime[] after = [new(id, Now.AddDays(starts), Now.AddDays(9), joins is { } days ? Now.AddDays(days) : null, hero)];
        foreach (var now in new[] { Now, Now.AddDays(9), Now.AddDays(50), Now.AddDays(100), Now.AddDays(500) })
            if (problem.Length == 0) BannerTime.CheckFollow(after, before, now);
            else Assert.Contains(problem, Assert.Throws<ArgumentException>(() => BannerTime.CheckFollow(after, before, now)).Message);
        // Before its first moment nobody has seen anything.
        BannerTime.CheckFollow(after, before, Now.AddDays(-5).AddTicks(-1));
        // Its end is behind everybody, and may be written as it was.
        BannerTime.CheckFollow([before[0] with { Ends = Now.AddDays(8) }], before, Now.AddDays(9));
        // A row that was kept before heroes had names in it holds the day alone.
        if (hero == "other") BannerTime.CheckFollow(after, [before[0] with { Hero = null }], Now);
    }

    /// <summary>T-184: the same on a real server, after the end: at its start, and when a config goes live.</summary>
    [Fact]
    public async Task ADayThatWasToldIsKeptAfterTheEnd()
    {
        const string Day = "2999-09-13T04:00:00Z", Later = "2999-09-13T04:00:01Z";
        var database = await postgres.NewDatabaseAsync();
        var over = SummonKnobs.Start((HeroSamples.Id, new(Hours(-50), Hours(-1), null)));
        var log = new LogCatcher();
        await using (var server = await TestServer.StartAsync(database, log, Setting(HeroSamples.Files(Day)), over))
        {
            GoLive(server, HeroSamples.Files(Later));
            var (_, phone) = await server.PlayerAsync(1);
            using var _1 = phone;
            await phone.PageAsync("std_a");
            Assert.Contains(log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal) && line.Contains("do not go live", StringComparison.Ordinal) && line.Contains("may only move earlier", StringComparison.Ordinal));
        }
        foreach (var broken in new[] { HeroSamples.Files(Later), AsItIs })
        {
            var refused = await Assert.ThrowsAnyAsync<Exception>(() => TestServer.StartAsync(database, Setting(broken), over));
            Assert.Contains($"takes back what players were promised: banner {HeroSamples.Id}", refused.ToString(), StringComparison.Ordinal);
        }
        await (await TestServer.StartAsync(database, Setting(HeroSamples.Files("2999-09-12T04:00:00Z")), over)).DisposeAsync();
        await Assert.ThrowsAnyAsync<Exception>(() => TestServer.StartAsync(database, Setting(HeroSamples.Files(Day)), over)); // the earlier day is the promise now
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
