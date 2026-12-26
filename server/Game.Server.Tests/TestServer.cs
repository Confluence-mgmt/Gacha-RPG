using System.Security.Cryptography;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Tests.Data;
using Grpc.Core;
using Grpc.Net.Client;
using MagicOnion;
using MagicOnion.Client;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Game.Server.Tests;

/// <summary>The real server on a free port, with the calls of TestService added.</summary>
public sealed class TestServer : IAsyncDisposable
{
    private static readonly object Written = new();

    private readonly WebApplication _app;
    private readonly string _address;
    private readonly OneConnection _watch;

    private TestServer(WebApplication app, string database)
    {
        _app = app;
        Database = database;
        _watch = app.Services.GetRequiredService<OneConnection>();
        _address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    }

    public string Database { get; }

    /// <summary>What a test does with it is one piece of work: see <see cref="OneConnection"/>.</summary>
    public IServiceProvider Services
    {
        get
        {
            OneConnection.BeginWork();
            return _app.Services;
        }
    }

    public static Task<TestServer> StartAsync(string database, params (string Name, string Value)[] settings) =>
        StartAsync(database, null, settings);

    public static async Task<TestServer> StartAsync(
        string database, ILoggerProvider? log, params (string Name, string Value)[] settings)
    {
        var values = new Dictionary<string, string?>
        {
            [ServerApp.DatabaseVariable] = database,
            ["Game:ConfigFolder"] = TestConfig.QuietFolder,
            ["Game:LoginsPerMinutePerAddress"] = "100000",
            ["Game:CallsPerSecondPerPlayer"] = "100000",
        };
        foreach (var (name, value) in settings) values[name] = value;
        var app = ServerApp.Build([], builder =>
        {
            builder.Configuration.AddInMemoryCollection(values);
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            if (log is not null) builder.Logging.AddProvider(log);
        }, typeof(TestService).Assembly);
        try
        {
            ServerApp.Migrate(app);
            var jobs = app.Services.GetRequiredService<JobsAreWork>();
            jobs.Starting = true;
            await app.StartAsync();
            jobs.Starting = false;
            return new TestServer(app, database);
        }
        catch
        {
            await app.DisposeAsync(); // or its connections stay for minutes, and the many tests of a start that fails use up those of Postgres
            throw;
        }
    }

    /// <summary>A connection of its own, like one phone.</summary>
    public TestClient Connect(string? token = null) => new(_address, token);

    public RawCall Raw() => new(_address);

    public async Task<TestPlayer> NewPlayerAsync()
    {
        using var client = Connect();
        var secret = NewSecret();
        var reply = await client.Account.Login(new LoginRequest { RequestId = Guid.NewGuid(), DeviceSecret = secret });
        return new TestPlayer(reply.PlayerId, secret, reply.SessionToken);
    }

    public static byte[] NewSecret() => RandomNumberGenerator.GetBytes(32);

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
        var found = _watch.TakeFound();
        // When a fixture ends its server, xunit tells only the kind of the error. scripts/check.d/40-server.sh shows this file.
        if (found.Length > 0)
            lock (Written) File.AppendAllLines(Path.Combine(AppContext.BaseDirectory, "one-connection.txt"), found.Select(one => $"one connection: {one}"));
        Assert.Empty(found); // also what a job wrote into its log and forgot
    }
}

public sealed record TestPlayer(Guid Id, byte[] Secret, string Token);

public sealed class TestClient : IDisposable
{
    private readonly GrpcChannel _channel;
    private readonly CallOptions _options;

    public TestClient(string address, string? token)
    {
        _channel = GrpcChannel.ForAddress(address, new GrpcChannelOptions
        {
            HttpHandler = new SocketsHttpHandler { UseProxy = false },
            DisposeHttpClient = true,
        });
        _options = new CallOptions(token is null ? [] : new Metadata { { "authorization", "Bearer " + token } });
    }

    public IAccountService Account => Service<IAccountService>();
    public IPlayerService Player => Service<IPlayerService>();
    public ITestService Test => Service<ITestService>();

    public Task<ITestHub> HubAsync() =>
        StreamingHubClient.ConnectAsync<ITestHub, ITestHubReceiver>(_channel, new TestHubReceiver(), option: _options);

    public void Dispose() => _channel.Dispose();

    /// <summary>For the calls of a feature: phone.Service&lt;IWalletService&gt;().</summary>
    public T Service<T>() where T : IService<T> => MagicOnionClient.Create<T>(_channel).WithOptions(_options);
}

public static class Refusal
{
    public static async Task IsAsync(StatusCode status, string code, Func<Task> call)
    {
        var refusal = await Assert.ThrowsAsync<RpcException>(call);
        Assert.Equal((status, code), (refusal.StatusCode, refusal.Status.Detail));
    }
}
