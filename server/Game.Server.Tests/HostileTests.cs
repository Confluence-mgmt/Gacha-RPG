using System.Collections.Concurrent;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using MessagePack;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Game.Server.Tests;

/// <summary>What a hostile program sends that the app never would.</summary>
[Collection(ServerTests.Name)]
public sealed class HostileTests(PostgresFixture postgres)
{
    private readonly TestServer _server = postgres.Server;

    [Fact]
    public async Task StalledCallsBlockNobody()
    {
        var player = await _server.NewPlayerAsync();
        using var stop = new CancellationTokenSource();
        using var hostile = _server.Raw();
        // More of both than there are places.
        var stalled = Enumerable.Range(0, 40).Select(_ => hostile.StallAsync(RawCall.Login, null, stop.Token))
            .Concat(Enumerable.Range(0, 40).Select(_ => hostile.StallAsync(RawCall.AddRank, player.Token, stop.Token))).ToArray();
        await Task.Delay(500);

        using var phone = _server.Connect(player.Token);
        await phone.Account.WithDeadline(DateTime.UtcNow.AddSeconds(3))
            .Login(new LoginRequest { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret() });
        await phone.Player.WithDeadline(DateTime.UtcNow.AddSeconds(3)).GetState();
        await phone.Test.WithDeadline(DateTime.UtcNow.AddSeconds(3)).AddRank(new AddRankRequest { RequestId = Guid.NewGuid(), Amount = 1 });

        Assert.All(stalled, call => Assert.False(call.IsCompleted)); // they were still there
        stop.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Task.WhenAll(stalled));
    }

    /// <summary>Takes some seconds: the five that a slow sender is given cannot be shortened from outside.</summary>
    [Fact]
    public async Task StalledCallIsCutOffButAQuietLiveConnectionIsNot()
    {
        await using var server = await TestServer.StartAsync(_server.Database);
        var player = await server.NewPlayerAsync();
        using var phone = server.Connect(player.Token);
        var hub = await phone.HubAsync();
        Assert.Equal(1, await hub.Echo(1));

        using var hostile = server.Raw();
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => hostile.StallAsync(RawCall.Login).WaitAsync(TimeSpan.FromSeconds(30)));
        Assert.Equal(2, await hub.Echo(2));
        await hub.DisposeAsync();
    }

    [Fact]
    public async Task UnreadableMessagesAreRefusedQuietly()
    {
        var log = new LogCatcher();
        await using var server = await TestServer.StartAsync(_server.Database, log);
        var player = await server.NewPlayerAsync();
        using var hostile = server.Raw();
        byte[] nil = [0xc0], empty = [], garbage = [1, 2, 3], map = [0x81, 0xa1, 0x61, 1], hugeArray = [0xdd, 0x7f, 255, 255, 255];
        byte[] hugeBytes = [0x92, 0xd9, 0x24, .. new byte[36], 0xc6, 0x7f, 255, 255, 255];
        byte[] deep = [.. Enumerable.Repeat((byte)0x91, 200), 0xc0], deepUnknown = [0x9f, .. Enumerable.Repeat((byte)0x91, 200)];

        log.Lines.Clear();
        foreach (var message in new[] { nil, empty, garbage, map, hugeArray, hugeBytes, deep, deepUnknown })
        {
            Assert.Equal("3 bad_request", await hostile.SendAsync(RawCall.Login, message));
            Assert.Equal("3 bad_request", await hostile.SendAsync(RawCall.AddRank, message, player.Token));
        }
        Assert.Equal("3 bad_request", await hostile.SendAsync(RawCall.GetState, garbage, player.Token));
        Assert.StartsWith("8 ", await hostile.SendAsync(RawCall.AddRank, new byte[100_000], player.Token));
        Assert.Empty(log.Lines);
    }

    [Fact]
    public async Task BigMessagesAreRefused()
    {
        var player = await _server.NewPlayerAsync();
        using var hostile = _server.Raw();
        // Right in every way, but with one more field that we do not know. Those are allowed, for newer apps.
        byte[] Login(int extra) =>
            [0x93, .. MessagePackSerializer.Serialize(new LoginRequest { RequestId = Guid.NewGuid(), DeviceSecret = TestServer.NewSecret() })[1..],
                .. MessagePackSerializer.Serialize(new byte[extra])];
        byte[] AddRank(int extra) =>
            [0x94, .. MessagePackSerializer.Serialize(new AddRankRequest { RequestId = Guid.NewGuid() })[1..], .. MessagePackSerializer.Serialize(new byte[extra])];

        Assert.Equal("0", await hostile.SendAsync(RawCall.Login, Login(100)));
        // Too big is refused by gRPC, in its own words.
        Assert.StartsWith("8 ", await hostile.SendAsync(RawCall.Login, Login(1000)));
        Assert.Equal("0", await hostile.SendAsync(RawCall.AddRank, AddRank(60_000), player.Token));
        Assert.StartsWith("8 ", await hostile.SendAsync(RawCall.AddRank, AddRank(70_000), player.Token));
        // Small on the way, big when unpacked.
        Assert.StartsWith("12 ", await hostile.SendAsync(RawCall.AddRank, RawCall.Gzip(AddRank(50_000_000)), player.Token, gzip: true));
        Assert.StartsWith("12 ", await hostile.SendAsync(RawCall.Login, RawCall.Gzip(new byte[200]), gzip: true));
    }

    [Fact]
    public void MessagesAreNotTrusted() => Assert.True(Wire.Options.Security.HashCollisionResistant);

    [Fact]
    public async Task RowValuesStayOutOfErrors()
    {
        var player = await _server.NewPlayerAsync();
        await using var source = Database.OpenForMigrations(postgres.Shared + ";Include Error Detail=true"); // not even when asked
        await using var twice = source.CreateCommand("INSERT INTO players (id) VALUES (@id)");
        twice.Parameters.AddWithValue("id", player.Id);
        var e = await Assert.ThrowsAsync<PostgresException>(() => twice.ExecuteNonQueryAsync());
        Assert.DoesNotContain(player.Id.ToString(), e.ToString());
    }
}

/// <summary>Collects what the server would write with the levels of its own settings file.</summary>
public sealed class LogCatcher : ILoggerProvider, ILogger
{
    public ConcurrentQueue<string> Lines { get; } = new();

    public ILogger CreateLogger(string categoryName) => this;

    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

    public bool IsEnabled(LogLevel level) => true;

    public void Log<TState>(LogLevel level, EventId id, TState state, Exception? e, Func<TState, Exception?, string> text) =>
        Lines.Enqueue($"{level} {text(state, e)} {e}");

    public void Dispose() { }
}
