using System.Diagnostics;
using Game.Config;
using Game.Playtest.Robot;

namespace Game.Playtest.Tests;

/// <summary>A computer with the files of the zip, in a folder with a space and other letters. Each click is a process of its own, as in the real thing. The real zip is tried on Windows: playtest.yml.</summary>
public sealed class Computer : IDisposable
{
    private static readonly string Program = Path.Combine(AppContext.BaseDirectory, "Game.Playtest");
    private readonly string _root = Directory.CreateTempSubdirectory("playtest-").FullName;
    private readonly string _programs;
    private readonly List<Process> _started = [];

    public Computer()
    {
        // The postgres of a machine that is root needs a way in.
        if (IsRoot && !OperatingSystem.IsWindows()) File.SetUnixFileMode(_root, (UnixFileMode)0b111_101_101);
        Home = Game.Playtest.Home.At(Path.Combine(_root, "Ein Spiel für Жанна"));
        _programs = Programs();
    }

    public Home Home { get; }

    public static GameConfig Config { get; } = ConfigLoader.Load(ConfigFiles.FromFolder(Path.Combine(AppContext.BaseDirectory, "config")));

    private static bool IsRoot => Environment.UserName == "root";

    public Click Do(string word, string? typed = null, params (string Name, string Value)[] settings)
    {
        var start = new ProcessStartInfo(Program, word) { RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true };
        (start.Environment[Game.Playtest.Home.Variable], start.Environment["PG_BIN"]) = (Home.Folder, _programs);
        foreach (var (name, value) in settings) start.Environment[name] = value;
        var process = Process.Start(start)!;
        _started.Add(process);
        if (typed != null) process.StandardInput.WriteLine(typed);
        process.StandardInput.Close();
        return new(process);
    }

    /// <summary>Until READY.</summary>
    public async Task<Click> StartAsync(params (string Name, string Value)[] settings)
    {
        var click = Do("start", null, settings);
        await click.SaysAsync("Version ");
        Assert.Contains("READY", click.Text, StringComparison.Ordinal);
        return click;
    }

    /// <summary>What the database says, through a door of its own beside the server.</summary>
    public async Task<object?> ScalarAsync(string sql)
    {
        var port = int.Parse(File.ReadAllLines(Path.Combine(Home.World, "postmaster.pid"))[3]);
        await using var source = Npgsql.NpgsqlDataSource.Create($"Host=127.0.0.1;Port={port};Username=game;Password={File.ReadAllText(Home.KeyFile)};Database=game;Pooling=false");
        await using var ask = source.CreateCommand(sql);
        return await ask.ExecuteScalarAsync();
    }

    /// <summary>Only the database runs, without our program.</summary>
    public async Task<T> WithDatabaseAsync<T>(Func<Task<T>> work)
    {
        Control("start", "-w", "-l", Home.DatabaseLog, "-o", $"-c listen_addresses=127.0.0.1 -c port={FreePort()} -c unix_socket_directories=");
        try { return await work(); }
        finally
        {
            if (File.Exists(Path.Combine(Home.World, "postmaster.pid"))) Control("stop", "-m", "fast");
        }
    }

    /// <summary>Somebody ends it in the Task Manager.</summary>
    public void KillDatabase()
    {
        using var database = Process.GetProcessById(int.Parse(File.ReadLines(Path.Combine(Home.World, "postmaster.pid")).First()));
        database.Kill();
    }

    public static void AsAnotherUser(string program, params string[] arguments)
    {
        string[] before = IsRoot ? ["runuser", "-u", "nobody", "--"] : ["sudo", "-n", "-u", "nobody"];
        using var process = Process.Start(new ProcessStartInfo(before[0], [.. before[1..], program, .. arguments]) { RedirectStandardError = true, RedirectStandardOutput = true })!;
        var (said, fault) = (process.StandardOutput.ReadToEnd(), process.StandardError.ReadToEnd());
        process.WaitForExit();
        // It has to have come to the door: a sudo that asks for a password proves nothing.
        Assert.True(said.Trim() == "b''" || fault.Contains("PermissionError", StringComparison.Ordinal) || fault.Contains("ConnectionResetError", StringComparison.Ordinal) || fault.Contains("BrokenPipeError", StringComparison.Ordinal), said + fault);
    }

    private void Control(string word, params string[] more)
    {
        var run = new ProcessStartInfo(Path.Combine(_programs, "pg_ctl"), [word, "-s", "-D", Home.World, .. more]);
        run.Environment[Game.Playtest.Home.Variable] = Home.Folder;
        using var process = Process.Start(run)!;
        process.WaitForExit();
        Assert.Equal(0, process.ExitCode);
    }

    private static int FreePort()
    {
        using var look = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
        look.Start();
        return ((System.Net.IPEndPoint)look.LocalEndpoint).Port;
    }

    public void Dispose()
    {
        foreach (var process in _started)
        {
            if (!process.HasExited) process.Kill();
            process.Dispose();
        }
        // The database is no child of it: when the test ended the program by force, it still runs.
        if (File.Exists(Path.Combine(Home.World, "postmaster.pid")))
        {
            Control("stop", "-m", "immediate");
        }
        Directory.Delete(_root, recursive: true);
    }

    /// <summary>Postgres does not run as root. In a cloud session everything is root, so there its programs are called as "postgres", as server/Game.Server.Tests/temp-postgres.sh does it.</summary>
    private string Programs()
    {
        var real = Environment.GetEnvironmentVariable("PG_BIN") is { Length: > 0 } given ? given : "/usr/lib/postgresql/16/bin";
        if (!IsRoot || OperatingSystem.IsWindows()) return real;
        var folder = Path.Combine(_root, "programs");
        Directory.CreateDirectory(folder);
        foreach (var name in new[] { "initdb", "pg_ctl" })
        {
            var file = Path.Combine(folder, name);
            File.WriteAllText(file, $"#!/bin/sh\nchown -R postgres \"${Game.Playtest.Home.Variable}\"\nexec runuser -u postgres -- {real}/{name} \"$@\"\n");
            File.SetUnixFileMode(file, (UnixFileMode)0b111_101_101);
        }
        return folder;
    }
}

/// <summary>One double click, and what its window says.</summary>
public sealed class Click
{
    private readonly Process _process;
    private readonly System.Text.StringBuilder _said = new();

    public Click(Process process)
    {
        _process = process;
        process.OutputDataReceived += Hear;
        process.ErrorDataReceived += Hear;
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
    }

    public int Id => _process.Id;

    public string Text
    {
        get { lock (_said) return _said.ToString(); }
    }

    public async Task SaysAsync(string words)
    {
        for (var end = DateTime.UtcNow.AddSeconds(90); !Text.Contains(words, StringComparison.Ordinal); await Task.Delay(50))
            if (_process.HasExited || DateTime.UtcNow > end) Assert.Fail($"never said \"{words}\", but:\n{Text}");
    }

    public async Task EndsWithAsync(int code)
    {
        await _process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(90));
        Assert.True(code == _process.ExitCode, $"ended with {_process.ExitCode} and not {code}:\n{Text}");
    }

    /// <summary>The computer is switched off.</summary>
    public void Kill() => _process.Kill();

    public void CloseWindow() => Process.Start("kill", ["-HUP", $"{Id}"]).WaitForExit();

    private void Hear(object sender, DataReceivedEventArgs line)
    {
        if (line.Data == null) return;
        lock (_said) _said.AppendLine(line.Data);
    }
}
