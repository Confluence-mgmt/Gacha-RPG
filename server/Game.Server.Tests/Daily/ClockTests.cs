using System.Collections.Concurrent;
using Game.Contracts;
using Game.Server.Daily;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Game.Server.Tests.Daily.ServerSamples;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Daily;

/// <summary>Two servers on one database, one of them with a wrong clock and the settings that everybody gets.</summary>
[Collection(ServerTests.Name)]
public sealed class ClockTests(PostgresFixture postgres)
{
    [Fact]
    public async Task AWrongClockSavesNothing()
    {
        var database = await postgres.NewDatabaseAsync();
        using var log = new Lines();
        await using var right = await TestServer.StartAsync(database, Box.BoxSamples.Content);
        await using var wrong = await TestServer.StartAsync(database, log, Box.BoxSamples.Content);
        var clock = wrong.Services.GetRequiredService<DailyKnobs>();
        foreach (var server in new[] { right, wrong }) server.Services.GetRequiredService<DailyKnobs>().Rules = Odd with { Energy = Odd.Energy with { RegenMs = 100_000_000 } };
        var account = await right.NewPlayerAsync();
        using var here = new DailyPlayer(right, account);
        using var there = new DailyPlayer(wrong, account);
        var room = Guid.NewGuid();
        await RichAsync(here, 100, 100);
        await here.RunAsync(new() { Pay = room, Cost = 3 });
        await here.ReportAsync(MissionKinds.StageWon, 4);
        var before = await RowsAsync();

        foreach (var off in new[] { TimeSpan.FromSeconds(75), TimeSpan.FromHours(3), TimeSpan.FromDays(1), TimeSpan.FromSeconds(-75), TimeSpan.FromHours(-3), TimeSpan.FromDays(-1) })
        {
            clock.Off = off;
            Func<Task>[] calls =
            [
                there.OpenAsync, there.LoginAsync, there.ClaimAllAsync, () => there.ClaimAsync("today"), there.BuyAsync, () => there.ReportAsync(MissionKinds.StageWon),
                () => there.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 1 }), () => there.RunAsync(new() { GiveBack = room }), () => there.RunAsync(new() { Rank = 2 }),
            ];
            foreach (var call in calls) await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, call);
            // At once, and then not for each call: Data/ClockTests.OneLineAMinute.
            Assert.InRange(log.Said.Count(line => line.StartsWith("Critical: The clock of this server", StringComparison.Ordinal)), 1, calls.Length - 1);
            Assert.Equal(before, await RowsAsync());
        }

        // Clocks always differ a little.
        foreach (var off in new[] { 45, -45 })
        {
            clock.Off = TimeSpan.FromSeconds(off);
            Assert.Equal(1, (await there.RunAsync(new() { Pay = Guid.NewGuid(), Cost = 1 })).Moved);
        }
        Assert.Equal(18, await here.PointsAsync());

        Task<string> RowsAsync() => ScalarAsync<string>(database,
            """
            SELECT concat_ws(' / ', (SELECT e::text FROM energy e), (SELECT l::text FROM login_rewards l), (SELECT string_agg(m::text, ' ' ORDER BY m::text) FROM missions m),
                (SELECT string_agg(p::text, ' ') FROM energy_payments p), (SELECT string_agg(w::text, ' ' ORDER BY id) FROM wallet_ledger w), (SELECT rank FROM players))
            """);
    }

    /// <summary>The check runs when a real server starts, not only when a test calls it.</summary>
    [Fact]
    public async Task NoStartWithARewardThatNobodyKnows()
    {
        var database = await postgres.NewDatabaseAsync();
        var e = await Assert.ThrowsAsync<InvalidOperationException>(() => TestServer.StartAsync(database, Box.BoxSamples.Content, ("DailyTest:Reward", "golb")));
        Assert.Contains("golb", e.Message);
        using var log = new Lines();
        await using var good = await TestServer.StartAsync(database, log, Box.BoxSamples.Content, ("DailyTest:Reward", "gold"));
        // The speed of energy is not in the config. That is said, until the config has it.
        Assert.Single(log.Said, line => line.StartsWith("Warning: energy.json has no regenMs", StringComparison.Ordinal));
        using var quiet = new Lines();
        await using var set = await TestServer.StartAsync(database, quiet, TestConfig.With(("energy", """{ "rules": { "regenMs": 70000 } }""")));
        Assert.DoesNotContain(quiet.Said, line => line.Contains("regenMs", StringComparison.Ordinal));
    }

    private sealed class Lines : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Said { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) Said.Enqueue($"{logLevel}: {formatter(state, exception)}");
        }

        public void Dispose()
        {
        }
    }
}
