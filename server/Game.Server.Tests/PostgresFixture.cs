using System.Diagnostics;
using Npgsql;

namespace Game.Server.Tests;

/// <summary>One real Postgres 16 for the whole test run. See temp-postgres.sh.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private Process? _postgres;
    private string _home = "";
    private TestServer? _server;
    private StuckWatch? _stuck;
    private StoodWatch? _stood;

    /// <summary>The database most tests share. They do not disturb each other: every test makes its own players.</summary>
    public string Shared { get; private set; } = "";

    /// <summary>A server on the shared database.</summary>
    public TestServer Server => _server!;

    public async Task InitializeAsync()
    {
        _stood = new StoodWatch();
        // setsid: a Ctrl-C or a time limit that ends the tests must not end the script before it has cleaned up.
        var start = new ProcessStartInfo("bash")
        {
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        start.ArgumentList.Add(Path.Combine(AppContext.BaseDirectory, "temp-postgres.sh"));
        if (OperatingSystem.IsLinux())
        {
            start.FileName = "setsid";
            start.ArgumentList.Insert(0, "bash");
        }
        _postgres = Process.Start(start)!;
        var errors = _postgres.StandardError.ReadToEndAsync();
        var line = await _postgres.StandardOutput.ReadLineAsync();
        if (line is null || !line.StartsWith("READY ", StringComparison.Ordinal))
            throw new InvalidOperationException("Postgres did not start: " + await errors);
        _home = line["READY ".Length..];
        _stuck = new StuckWatch(ConnectionString("postgres"));
        Shared = await NewDatabaseAsync();
        _server = await TestServer.StartAsync(Shared);
    }

    public async Task<string> NewDatabaseAsync()
    {
        var name = "test_" + Guid.NewGuid().ToString("N");
        await ExecuteAsync(ConnectionString("postgres"), $"CREATE DATABASE {name}");
        return ConnectionString(name);
    }

    public async Task DisposeAsync()
    {
        if (_server is not null) await _server.DisposeAsync();
        if (_stuck is not null) await _stuck.DisposeAsync();
        NpgsqlConnection.ClearAllPools();
        _stood?.Dispose();
        if (_postgres is null) return;
        _postgres.StandardInput.Close();
        await _postgres.WaitForExitAsync();
        _postgres.Dispose();
        if (Directory.Exists(_home)) throw new InvalidOperationException($"{_home} was not removed");
    }

    public static async Task<int> ExecuteAsync(string database, string sql, params (string Name, object Value)[] values)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var command = source.CreateCommand(sql);
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        return await command.ExecuteNonQueryAsync();
    }

    public static async Task<T> ScalarAsync<T>(string database, string sql, params (string Name, object Value)[] values)
    {
        await using var source = NpgsqlDataSource.Create(database);
        await using var command = source.CreateCommand(sql);
        foreach (var (name, value) in values) command.Parameters.AddWithValue(name, value);
        return (T)(await command.ExecuteScalarAsync())!;
    }

    private string ConnectionString(string name) => $"Host={_home};Username=game;Database={name}";
}

[CollectionDefinition(Name)]
public sealed class ServerTests : ICollectionFixture<PostgresFixture>
{
    public const string Name = "server";
}
