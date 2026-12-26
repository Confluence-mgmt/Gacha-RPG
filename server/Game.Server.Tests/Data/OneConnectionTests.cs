using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Tests.Configs;
using MagicOnion;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;

namespace Game.Server.Tests.Data;

/// <summary>That <see cref="OneConnection"/> finds what it is for. It is on in every other test with a server too: server/README.md, "One connection at a time".</summary>
[Collection(ServerTests.Name)]
public sealed class OneConnectionTests(PostgresFixture postgres)
{
    /// <summary>Whether it is taken by hand or by a command of the pool, and before or after something was waited for.</summary>
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task WhoHoldsOneMayNotOpenAnother(bool readerFirst, bool commandNext)
    {
        await using var here = new Watched(postgres.Shared);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => Somebody.HolderAsync(here.Database, readerFirst, commandNext));
        Assert.Contains("Somebody.HolderAsync holds a connection while Somebody.AskAsync opens another one", error.Message, StringComparison.Ordinal);
        Assert.Single(here.Watch.TakeFound());

        // What was held came back, so the same work goes on.
        await Somebody.AskAsync(here.Database, commandNext);
        Assert.Empty(here.Watch.TakeFound());
    }

    [Fact]
    public async Task OneAfterTheOtherIsFineAndSoAreTwoAtWork()
    {
        await using var here = new Watched(postgres.Shared);
        for (var i = 0; i < 3; i++) await Somebody.AskAsync(here.Database, i == 1);
        await using var mine = await Somebody.OpenAsync(here.Database);
        await OtherWorkAsync(); // somebody else's, begun by us
        Assert.Empty(here.Watch.TakeFound());

        Task OtherWorkAsync()
        {
            OneConnection.BeginWork();
            return Somebody.AskAsync(here.Database, false);
        }
    }

    /// <summary>With these a test plays the others who use the pool.</summary>
    [Fact]
    public async Task WhatTheTestItselfTakesDoesNotCount()
    {
        await using var here = new Watched(postgres.Shared);
        await using var one = await here.Database.OpenConnectionAsync();
        await using var other = await here.Database.OpenConnectionAsync();
        await Somebody.AskAsync(here.Database, true);
        Assert.Empty(here.Watch.TakeFound());
    }

    /// <summary>What the whole holds counts for its parts. What one part holds does not count for another that runs beside it.</summary>
    [Fact]
    public async Task PartsSideBySide()
    {
        await using var here = new Watched(postgres.Shared);
        var (first, second) = (new TaskCompletionSource(), new TaskCompletionSource());
        var one = PartAsync(first, second.Task);
        await first.Task;
        await PartAsync(second, Task.CompletedTask);
        await one;
        Assert.Empty(here.Watch.TakeFound());

        await using var whole = await Somebody.OpenAsync(here.Database);
        await Assert.ThrowsAsync<InvalidOperationException>(() => PartAsync(new(), Task.CompletedTask));
        Assert.Single(here.Watch.TakeFound());

        async Task PartAsync(TaskCompletionSource holds, Task until)
        {
            OneConnection.BeginPart();
            await using var connection = await Somebody.OpenAsync(here.Database);
            holds.SetResult();
            await until;
        }
    }

    /// <summary>A connection that the database has ended comes back too, or whoever goes on after an error would be accused.</summary>
    [Fact]
    public async Task ABrokenOneIsNotHeld()
    {
        await using var here = new Watched(postgres.Shared);
        await using (var broken = await Somebody.OpenAsync(here.Database))
        {
            await using var end = new NpgsqlCommand("SELECT pg_terminate_backend(pg_backend_pid())", broken);
            await Assert.ThrowsAnyAsync<NpgsqlException>(() => end.ExecuteNonQueryAsync());
        }
        await Somebody.AskAsync(here.Database, false);
        Assert.Empty(here.Watch.TakeFound());
    }

    /// <summary>In a call, in a job that the host starts and in what a test calls itself, the real server is watched.</summary>
    [Fact]
    public async Task ItIsOnInTheRealServer()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), (GreedyJob.Setting, "yes"));
        var watch = server.Services.GetRequiredService<OneConnection>();
        await Waits.UntilAsync(() => Task.FromResult(server.Services.GetServices<IHostedService>().OfType<GreedyJob>().Single().Tried), "the job of the host");
        Assert.Equal(["GreedyJob.ExecuteAsync holds a connection while Greed.AskAsync opens another one"], watch.TakeFound());

        var player = await server.NewPlayerAsync();
        using var phone = server.Connect(player.Token);
        await Assert.ThrowsAnyAsync<Grpc.Core.RpcException>(async () => await phone.Service<IGreedyService>().InAChange(new() { RequestId = Guid.NewGuid() }));
        Assert.Equal(["ChangeHandler.RunInTimeAsync holds a connection while Greed.AskAsync opens another one"], watch.TakeFound());

        var (changes, database) = (server.Services.GetRequiredService<ChangeHandler>(), server.Services.GetRequiredService<NpgsqlDataSource>());
        await Assert.ThrowsAsync<InvalidOperationException>(() => changes.RunForJobAsync("Test.Greedy", DateOnly.FromDateTime(DateTime.UtcNow), player.Id, (_, _) => Greed.AskAsync(database), default));
        Assert.Single(watch.TakeFound());
    }

    /// <summary>The job wrote the error into its log and went on. The test that made the server fails all the same.</summary>
    [Fact]
    public async Task WhatSomebodyCaughtIsToldAtTheEnd()
    {
        var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), (GreedyJob.Setting, "yes"));
        var job = server.Services.GetServices<IHostedService>().OfType<GreedyJob>().Single();
        await Waits.UntilAsync(() => Task.FromResult(job.Tried), "the job of the host");
        var error = await Assert.ThrowsAnyAsync<Xunit.Sdk.XunitException>(async () => await server.DisposeAsync());
        Assert.Contains("GreedyJob", error.Message, StringComparison.Ordinal);
    }

    /// <summary>The watched pool is made from the string of the server's own. Whatever that one had beyond it, no test would have.</summary>
    [Fact]
    public void ThePoolIsMadeFromItsStringAlone() =>
        Assert.Contains("return new NpgsqlDataSourceBuilder(settings.ConnectionString).Build();", File.ReadAllText(Path.Combine(FeatureTests.ServerSource(), "Data", "Database.cs")), StringComparison.Ordinal);

    private sealed class Watched : IAsyncDisposable
    {
        public Watched(string database)
        {
            OneConnection.BeginWork();
            Database = new NpgsqlDataSourceBuilder(database).UseLoggerFactory(Watch).Build();
        }

        public OneConnection Watch { get; } = new();

        public NpgsqlDataSource Database { get; }

        public ValueTask DisposeAsync() => Database.DisposeAsync();
    }
}

/// <summary>Not in the class of the tests: what a test takes itself does not count.</summary>
internal static class Somebody
{
    public static async Task HolderAsync(NpgsqlDataSource database, bool readerFirst, bool commandNext)
    {
        await using var command = readerFirst ? database.CreateCommand("SELECT 1") : null;
        await using var connection = readerFirst ? null : await database.OpenConnectionAsync();
        await using var row = command is null ? null : await command.ExecuteReaderAsync();
        await Task.Yield();
        await AskAsync(database, commandNext);
    }

    public static async Task AskAsync(NpgsqlDataSource database, bool command)
    {
        await Task.Yield();
        if (command)
        {
            await using var ask = database.CreateCommand("SELECT 1");
            Assert.Equal(1, await ask.ExecuteScalarAsync());
        }
        else
        {
            await using var connection = await database.OpenConnectionAsync();
        }
    }

    public static async Task<NpgsqlConnection> OpenAsync(NpgsqlDataSource database) => await database.OpenConnectionAsync();
}

internal static class Greed
{
    public static async Task<bool> AskAsync(NpgsqlDataSource database)
    {
        await using var ask = database.CreateCommand("SELECT true");
        return (bool)(await ask.ExecuteScalarAsync())!;
    }
}

/// <summary>What nobody may do, in a job.</summary>
internal sealed class GreedyJob(NpgsqlDataSource database, IConfiguration config) : BackgroundService
{
    public const string Setting = "Test:GreedyJob";

    public bool Tried { get; private set; }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (config[Setting] is null) return;
        await using var connection = await database.OpenConnectionAsync(stoppingToken);
        try
        {
            await Greed.AskAsync(database);
        }
        catch (InvalidOperationException)
        {
            Tried = true; // as a job does that goes on after an error
        }
    }
}

internal sealed class AGreedyFeature : IFeature
{
    public void AddServices(IServiceCollection services) => services.AddHostedService<GreedyJob>();
}

/// <summary>What nobody may do, in a call.</summary>
public interface IGreedyService : IService<IGreedyService>
{
    UnaryResult<bool> InAChange(AddRankRequest request);
}

public sealed class GreedyService(ChangeHandler changes, NpgsqlDataSource database) : PlayerServiceBase<IGreedyService>(changes), IGreedyService
{
    public async UnaryResult<bool> InAChange(AddRankRequest request) => await ChangeAsync("Test.Greedy", request, _ => Greed.AskAsync(database));
}
