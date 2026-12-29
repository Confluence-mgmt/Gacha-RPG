using System.Collections.Concurrent;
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
using Robot;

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

    /// <summary>When a world begins, whatever day it really is: banners, news and events come by the calendar.</summary>
    public static readonly DateTimeOffset FirstMorning = new(2026, 12, 29, 8, 0, 0, TimeSpan.Zero);

    /// <param name="from">As that one stood when it ended.</param>
    public static async Task<World> StartAsync(PostgresFixture postgres, World? from = null)
    {
        if (from != null) return await StartAsync(await CopyAsync(from.Database), from._time.Off);
        var database = await postgres.NewDatabaseAsync();
        // A name that stands before those of Postgres in the search path is the one that every now() of our tables and questions means.
        await PostgresFixture.ExecuteAsync(database,
            $"""
            CREATE SCHEMA robot; -- the server counts the tables in "public"
            CREATE SEQUENCE robot.clock MINVALUE -9000000000000000; -- milliseconds ahead. A sequence, because the server asks of each table what becomes of it
            CREATE FUNCTION public.now() RETURNS timestamptz LANGUAGE sql STABLE AS 'SELECT pg_catalog.now() + (SELECT last_value FROM robot.clock) * interval ''1 millisecond''';
            CREATE FUNCTION public.clock_timestamp() RETURNS timestamptz LANGUAGE sql VOLATILE AS 'SELECT pg_catalog.clock_timestamp() + (SELECT last_value FROM robot.clock) * interval ''1 millisecond''';
            ALTER DATABASE {new NpgsqlConnectionStringBuilder(database).Database} SET search_path = public, pg_catalog;
            """);
        return await StartAsync(database, FirstMorning - DateTimeOffset.UtcNow);
    }

    private static async Task<string> CopyAsync(string from)
    {
        NpgsqlConnection.ClearAllPools(); // nobody may be in it
        var (old, copy) = (new NpgsqlConnectionStringBuilder(from), new NpgsqlConnectionStringBuilder(from) { Database = "copy_" + Guid.NewGuid().ToString("N") });
        await PostgresFixture.ExecuteAsync(new NpgsqlConnectionStringBuilder(from) { Database = "postgres" }.ToString(), $"CREATE DATABASE {copy.Database} TEMPLATE {old.Database}");
        await PostgresFixture.ExecuteAsync(copy.ToString(), $"ALTER DATABASE {copy.Database} SET search_path = public, pg_catalog"); // this does not come along
        return copy.ToString();
    }

    private static async Task<World> StartAsync(string database, TimeSpan off)
    {
        NpgsqlConnection.ClearAllPools(); // who is connected already would keep the old path
        var clock = new NpgsqlConnection(database + ";Pooling=false");
        await clock.OpenAsync();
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
                ["Rooms:HeartbeatMs"] = "100", // real ones, while the clock of the rooms runs so many times as fast
                ["Rooms:PhoneSilentMs"] = "600000",
            });
            builder.Services.AddSingleton(new WorldClock { Off = off });
            builder.Services.AddSingleton(Gifts); // as the server for the person's computer has it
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

    /// <summary>The double click on "Gifts" in the folder of the server for the person's computer: crystals, gold, energy, materials and all heroes for the newest player.</summary>
    public async Task GiveGiftsAsync()
    {
        var given = (Task<(bool Ok, string Words)>)Gifts.GetMethod("GiveAsync")!.Invoke(_app.Services.GetRequiredService(Gifts), [CancellationToken.None])!;
        var (ok, words) = await given;
        Assert.True(ok, words);
    }

    /// <summary>
    /// As if the free summon had brought nobody who heals or protects, which happens to about one player in ten: the team is Pell, Garrick, Halden and Sable, the weakest that a first draw can give, and
    /// whoever is Oriel or Dorrin beside them becomes Rusk. Only who they are is written, not a level nor an item.
    /// </summary>
    public async Task TakeTheHealersAsync(Guid player, long[] team)
    {
        await PostgresFixture.ExecuteAsync(Database, "UPDATE units SET unit = 'u04' WHERE player_id = @me AND unit IN ('u05', 'u07')", ("me", player));
        await PostgresFixture.ExecuteAsync(Database, "UPDATE units SET unit = one.hero FROM unnest(@team, @heroes) AS one(id, hero) WHERE units.player_id = @me AND units.id = one.id",
            ("me", player), ("team", team), ("heroes", new[] { "u08", "u10", "u14", "u15" }));
    }

    /// <summary>As if this player had won the whole story. TheWholeStory really plays it.</summary>
    public async Task WinTheStoryAsync(Guid player)
    {
        var stages = Config.ConfigLoader.Load(Config.ConfigFiles.FromFolder(Path.Combine(Repo, "config"))).Tables.StageTable.All.Where(stage => stage.Story != null).Select(stage => stage.Id).ToArray();
        await PostgresFixture.ExecuteAsync(Database, "INSERT INTO progress_stages (player_id, stage, won_at) SELECT @me, unnest(@stages), now() ON CONFLICT (player_id, stage) DO UPDATE SET won_at = now() WHERE progress_stages.won_at IS NULL", ("me", player), ("stages", stages));
    }

    /// <summary>So much of a currency that takes days to earn, written down as the server itself does it: the balance is always the sum of its ledger.</summary>
    public Task GiveAsync(Guid player, string item, long count) => PostgresFixture.ExecuteAsync(Database,
        """
        WITH now_there AS (INSERT INTO wallet (player_id, item, amount) VALUES (@me, @item, @count) ON CONFLICT (player_id, item) DO UPDATE SET amount = wallet.amount + @count RETURNING amount)
        INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id) SELECT @me, @item, @count, amount, 'robot', gen_random_uuid() FROM now_there
        """, ("me", player), ("item", item), ("count", count));

    private static readonly Type Gifts = typeof(Playtest.PlaytestServer).Assembly.GetType("Game.Playtest.Gifts", true)!;

    private static async Task SetAsync(NpgsqlConnection clock, TimeSpan off)
    {
        await using var set = new NpgsqlCommand("SELECT setval('robot.clock', @off)", clock);
        set.Parameters.AddWithValue("off", (long)off.TotalMilliseconds);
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
