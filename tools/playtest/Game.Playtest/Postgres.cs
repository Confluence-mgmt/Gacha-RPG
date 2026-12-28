using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using Npgsql;

namespace Game.Playtest;

/// <summary>
/// Our own Postgres 16, only for this game and only for this computer: it listens on 127.0.0.1 and wants a password. pg_ctl and initdb give up the rights of an administrator by themselves
/// before they start the server, which refuses to run with them: https://www.postgresql.org/docs/16/app-pg-ctl.html
/// </summary>
public sealed class Postgres : IAsyncDisposable
{
    private const string User = "game", Name = "game";

    /// <summary>After a hard end of the computer it first puts its files right.</summary>
    private const int MostSecondsToStart = 120;

    /// <summary>Our server opens at most so many. It must stay above LoginsAtOnce and SessionLookupsAtOnce together: server/README.md, "Connections".</summary>
    private const int Pool = 40;

    private readonly string _programs;
    private readonly Home _home;

    private Postgres(string programs, Home home, string connection) => (_programs, _home, Connection) = (programs, home, connection);

    /// <summary>With the password in it: never into a log, never onto the screen.</summary>
    public string Connection { get; }

    public static async Task<Postgres> StartAsync(Home home)
    {
        var programs = Home.ForPostgres(FindPrograms());
        Need(programs);
        var key = home.Key();
        var postgres = new Postgres(programs, home, "");
        if (!Directory.Exists(home.World)) postgres.MakeWorld(key);
        // One is left when our program was ended by force. Its port is not ours, so it ends first.
        postgres.StopIfRunning();

        for (var tries = 1; ; tries++)
        {
            var port = FreePort();
            // Nothing of it goes through a pipe of ours: Postgres would keep the pipe, and we would wait for its end for ever.
            var code = postgres.Run("pg_ctl", MostSecondsToStart + 10, "start", "-s", "-D", Home.ForPostgres(home.World), "-w", "-t", $"{MostSecondsToStart}", "-l", postgres.LogFile(), "-o",
                $"-c listen_addresses=127.0.0.1 -c port={port} -c max_connections={Pool + 20} -c unix_socket_directories=");
            if (code == 0)
            {
                // Windows cannot look whether the caller is still there, and refuses whoever asks for it: Database.LooksForTheCaller.
                var connection = new NpgsqlConnectionStringBuilder { Host = "127.0.0.1", Port = port, Username = User, Password = key, Database = Name, MaxPoolSize = Pool, Options = "-c client_connection_check_interval=0" }.ConnectionString;
                var ready = new Postgres(programs, home, connection);
                try { await ready.MakeDatabaseAsync(); }
                catch (Exception e)
                {
                    await ready.DisposeAsync();
                    if (e is PostgresException { SqlState: PostgresErrorCodes.InvalidPassword })
                        throw new PlainException($"The file {home.KeyFile} was changed, and without the right key the saved game cannot be opened. Nothing was changed in it.\n"
                            + "Put the old file back if you have it, or double click \"Start over\" to begin a new game.", e);
                    throw;
                }
                return ready;
            }
            postgres.StopIfRunning();
            // Somebody took the port in the moment between.
            if (tries == 3) throw new PlainException($"The database did not start. What it said stands in {home.DatabaseLog}");
        }
    }

    /// <summary>The one that a program which was ended by force has left behind.</summary>
    public static void EndLeftOver(Home home)
    {
        if (Directory.Exists(home.World)) new Postgres(Home.ForPostgres(FindPrograms()), home, "").StopIfRunning();
    }

    /// <summary>Ends when the database does, whoever ended it: a virus scanner, a full disk, somebody in the Task Manager. The first line of this file is the number of its process.</summary>
    public async Task EndedAsync(CancellationToken stop)
    {
        try
        {
            using var process = Process.GetProcessById(int.Parse(File.ReadLines(Path.Combine(_home.World, "postmaster.pid")).First(), System.Globalization.CultureInfo.InvariantCulture));
            await process.WaitForExitAsync(stop);
        }
        catch (Exception e) when (e is ArgumentException or IOException) { } // it has ended already
    }

    /// <summary>
    /// A saved game that a newer zip has made has tables that this server does not know. It could go wrong slowly, so nothing of it is touched.
    /// </summary>
    /// <exception cref="PlainException">It is a newer one.</exception>
    public async Task RefuseANewerWorldAsync()
    {
        var ours = typeof(Game.Server.Hosting.ServerApp).Assembly.GetManifestResourceNames().Where(name => name.EndsWith(".sql", StringComparison.Ordinal)).ToArray();
        await using var source = NpgsqlDataSource.Create(new NpgsqlConnectionStringBuilder(Connection) { Pooling = false });
        await using var isThere = source.CreateCommand("SELECT to_regclass('public.schemaversions') IS NOT NULL");
        if (await isThere.ExecuteScalarAsync() is not true) return; // a new world
        await using var look = source.CreateCommand("SELECT EXISTS (SELECT FROM schemaversions WHERE scriptname <> ALL (@ours))");
        look.Parameters.AddWithValue("ours", ours);
        if (await look.ExecuteScalarAsync() is true)
            throw new PlainException("Your saved game is from a newer version than these files. Nothing was changed in it.\nTake the newest game-for-windows and double click Start there. To begin a new game with these files, double click \"Start over\".");
    }

    public ValueTask DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        StopIfRunning();
        return ValueTask.CompletedTask;
    }

    /// <summary>"fast" ends the connections and writes everything down. That takes a moment.</summary>
    private void StopIfRunning()
    {
        if (!File.Exists(Path.Combine(_home.World, "postmaster.pid"))) return;
        Run("pg_ctl", 40, "stop", "-s", "-D", Home.ForPostgres(_home.World), "-m", "fast", "-w", "-t", "30");
    }

    /// <summary>In a folder beside it, which gets its name when it is finished: a computer that is switched off in between leaves no half a world.</summary>
    private void MakeWorld(string key)
    {
        var half = _home.World + ".half";
        if (Directory.Exists(half)) Directory.Delete(half, recursive: true); // ours, and never finished
        Directory.CreateDirectory(half);
        var password = Path.Combine(_home.Folder, "first-key.txt");
        File.WriteAllText(password, key);
        try
        {
            if (Run("initdb", 180, "-D", Home.ForPostgres(half), "-U", User, "--auth=scram-sha-256", $"--pwfile={Home.ForPostgres(password)}", "-E", "UTF8", "--locale=C") != 0)
                throw new PlainException("The database could not be made. Is there enough room on the disk? About 500 MB are needed.");
        }
        finally { File.Delete(password); }
        Directory.Move(half, _home.World);
    }

    private async Task MakeDatabaseAsync()
    {
        var first = new NpgsqlConnectionStringBuilder(Connection) { Database = "postgres", Pooling = false };
        await using var source = NpgsqlDataSource.Create(first.ConnectionString);
        await using var look = source.CreateCommand($"SELECT EXISTS (SELECT FROM pg_database WHERE datname = '{Name}')");
        if (await look.ExecuteScalarAsync() is true) return;
        await using var make = source.CreateCommand($"CREATE DATABASE {Name}");
        await make.ExecuteNonQueryAsync();
    }

    /// <summary>The file has to be there: a folder has a short name for ForPostgres, a file that is not there has none.</summary>
    private string LogFile()
    {
        LogFiles.KeepSmall(_home.DatabaseLog);
        File.AppendAllText(_home.DatabaseLog, "");
        return Home.ForPostgres(_home.DatabaseLog);
    }

    private int Run(string program, int seconds, params string[] arguments)
    {
        var start = new ProcessStartInfo(Path.Combine(_programs, program + (OperatingSystem.IsWindows() ? ".exe" : "")))
        {
            UseShellExecute = false,
            // A window of its own that nobody sees: closing ours does not take Postgres down before our server is done with it.
            CreateNoWindow = true,
            WorkingDirectory = _home.Folder,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        // Of another Postgres on this computer.
        foreach (var name in start.Environment.Keys.Where(name => name.StartsWith("PG", StringComparison.OrdinalIgnoreCase)).ToArray()) start.Environment.Remove(name);
        using var process = Process.Start(start) ?? throw new PlainException($"{program} could not be started.");
        if (process.WaitForExit(TimeSpan.FromSeconds(seconds))) return process.ExitCode;
        process.Kill();
        return -1;
    }

    private static int FreePort()
    {
        using var look = new TcpListener(IPAddress.Loopback, 0);
        look.Start();
        return ((IPEndPoint)look.LocalEndpoint).Port;
    }

    /// <summary>In the zip it lies beside this program. PG_BIN: for tests on another machine.</summary>
    private static string FindPrograms()
    {
        var beside = Path.Combine(AppContext.BaseDirectory, "postgres", "bin");
        return Environment.GetEnvironmentVariable("PG_BIN") is { Length: > 0 } other ? other
            : Directory.Exists(beside) ? beside
            : throw new PlainException("The folder \"postgres\" is missing. Unpack the whole zip first (right click, \"Extract all\"), and double click Start in the new folder.");
    }

    /// <summary>
    /// Two files of Microsoft that nearly every computer with games has, and that Postgres cannot start without. Without them Windows only shows a window with a name in it.
    /// </summary>
    private static void Need(string programs)
    {
        if (!OperatingSystem.IsWindows()) return;
        string[] places = [programs, Environment.SystemDirectory];
        var missing = MissingFiles(name => places.Any(place => File.Exists(Path.Combine(place, name))));
        if (missing.Length > 0)
            throw new PlainException($"This computer lacks a part of Windows that the database needs ({string.Join(", ", missing)}).\n"
                + "Get it from Microsoft: open https://aka.ms/vs/17/release/vc_redist.x64.exe, install it (Windows asks for a yes), and double click Start again.");
    }

    internal static string[] MissingFiles(Func<string, bool> isThere) => [.. new[] { "vcruntime140.dll", "msvcp140.dll" }.Where(name => !isThere(name))];
}
