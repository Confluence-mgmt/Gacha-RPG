using System.Diagnostics;
using Npgsql;

namespace Game.RoomBots;

/// <summary>A Postgres 16 of our own, with the script of the server's tests: on a socket in its own folder, on no port. It is gone when this ends, also when this is killed.</summary>
public sealed class Postgres : IAsyncDisposable
{
    private readonly Process _script;
    private readonly string _home;

    private Postgres(Process script, string home) => (_script, _home) = (script, home);

    public string Database => $"Host={_home};Username=game;Database=postgres;Maximum Pool Size=60";

    /// <summary>The first process. All that have ended count for it.</summary>
    public int Pid => int.Parse(File.ReadLines(Path.Combine(_home, "data", "postmaster.pid")).First());

    public static async Task<Postgres> StartAsync()
    {
        // setsid: a Ctrl-C must not end the script before it has cleaned up.
        var start = new ProcessStartInfo("setsid", ["bash", Path.Combine(AppContext.BaseDirectory, "temp-postgres.sh")]) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        var script = Process.Start(start)!;
        var errors = script.StandardError.ReadToEndAsync();
        var line = await script.StandardOutput.ReadLineAsync();
        if (line is null || !line.StartsWith("READY ", StringComparison.Ordinal)) throw new InvalidOperationException("Postgres did not start: " + await errors);
        return new(script, line["READY ".Length..]);
    }

    public async ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        _script.StandardInput.Close();
        await _script.WaitForExitAsync();
        _script.Dispose();
        if (Directory.Exists(_home)) throw new InvalidOperationException($"{_home} was not removed");
    }
}
