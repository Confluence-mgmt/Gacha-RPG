using System.Collections.Concurrent;
using System.Diagnostics;
using Game.Server.Hosting;
using Game.Server.Tests;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Game.Client.RealServer;

/// <summary>
/// The real server with /config as it is and a real database, on 127.0.0.1. One clock for all three: the server, its database and the phone. Whoever
/// plays a fight of a minute in a second says so with <see cref="PassAsync"/>, and then a minute is gone everywhere, as at a player's.
/// </summary>
public sealed class World : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly NpgsqlConnection _clock;
    private readonly WorldClock _time;

    private World(WebApplication app, NpgsqlConnection clock, string database, Faults faults)
    {
        (_app, _clock, Database, Wrong) = (app, clock, database, faults);
        _time = app.Services.GetRequiredService<WorldClock>();
        Address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
    }

    public static string Repo { get; } = FindRepo();

    public string Address { get; }
    public string Database { get; }

    /// <summary>What the server wrote down as an error.</summary>
    public Faults Wrong { get; }

    public DateTimeOffset Now => _time.GetUtcNow();

    /// <param name="begins">When this world begins. Null: now.</param>
    public static async Task<World> StartAsync(PostgresFixture postgres, DateTimeOffset? begins = null)
    {
        var database = await postgres.NewDatabaseAsync();
        // A name that stands before those of Postgres in the search path is the one that every now() of our tables and questions means.
        await PostgresFixture.ExecuteAsync(database,
            $"""
            CREATE TABLE public.robot_clock (off interval NOT NULL);
            INSERT INTO public.robot_clock VALUES ('0');
            CREATE FUNCTION public.now() RETURNS timestamptz LANGUAGE sql STABLE AS 'SELECT pg_catalog.now() + (SELECT off FROM public.robot_clock)';
            CREATE FUNCTION public.clock_timestamp() RETURNS timestamptz LANGUAGE sql VOLATILE AS 'SELECT pg_catalog.clock_timestamp() + (SELECT off FROM public.robot_clock)';
            ALTER DATABASE {new NpgsqlConnectionStringBuilder(database).Database} SET search_path = public, pg_catalog;
            """);
        NpgsqlConnection.ClearAllPools(); // who is connected already would keep the old path
        var clock = new NpgsqlConnection(database + ";Pooling=false");
        await clock.OpenAsync();
        var off = begins - DateTimeOffset.UtcNow ?? TimeSpan.Zero;
        await SetAsync(clock, off);
        var faults = new Faults();
        var app = ServerApp.Build([], builder =>
        {
            builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
            {
                [ServerApp.DatabaseVariable] = database,
                ["Game:ConfigFolder"] = Path.Combine(Repo, "config"),
                ["Game:CallsPerSecondPerPlayer"] = "100000", // minutes pass here in seconds
                ["Game:LoginsPerMinutePerAddress"] = "100000",
            });
            builder.Services.AddSingleton(new WorldClock { Off = off });
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Logging.AddProvider(faults);
        }, typeof(World).Assembly);
        ServerApp.Migrate(app);
        await app.StartAsync();
        return new(app, clock, database, faults);
    }

    public async Task PassAsync(TimeSpan time)
    {
        _time.Off += time;
        await SetAsync(_clock, _time.Off);
    }

    private static async Task SetAsync(NpgsqlConnection clock, TimeSpan off)
    {
        await using var set = new NpgsqlCommand("UPDATE public.robot_clock SET off = @off", clock);
        set.Parameters.AddWithValue("off", off);
        await set.ExecuteNonQueryAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
        await _clock.DisposeAsync();
    }

    private static string FindRepo()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
            if (File.Exists(Path.Combine(d.FullName, "strings/text.en.json"))) return d.FullName;
        throw new InvalidOperationException("no repo");
    }

    public sealed class Faults : ILoggerProvider, ILogger
    {
        private readonly ConcurrentQueue<string> _said = [];

        /// <summary>Without what a server without stores and without an address of its own says at each start.</summary>
        public string[] Said => [.. _said.Where(said => !said.Contains("The config does not have") && !said.Contains("CountryHeader"))];

        public ILogger CreateLogger(string categoryName) => this;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (IsEnabled(logLevel)) _said.Enqueue(formatter(state, exception) + " " + exception);
        }

        public void Dispose() { }
    }
}

/// <summary>What time it is. How long something takes stays real.</summary>
internal sealed class WorldClock : TimeProvider
{
    private long _off;

    public TimeSpan Off
    {
        get => TimeSpan.FromTicks(Interlocked.Read(ref _off));
        set => Interlocked.Exchange(ref _off, value.Ticks);
    }

    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + Off;
}

internal sealed class WorldClockFeature : IFeature
{
    public void AddServices(IServiceCollection services) => services.AddSingleton<TimeProvider>(s => s.GetRequiredService<WorldClock>());
}
