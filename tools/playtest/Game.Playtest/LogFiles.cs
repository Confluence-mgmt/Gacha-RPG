using System.Globalization;
using Microsoft.Extensions.Logging;

namespace Game.Playtest;

/// <summary>What the server says goes into a file. The window stays for the person.</summary>
internal sealed class LogFiles : ILoggerProvider
{
    private const long MostBytes = 5_000_000;

    private readonly Lock _gate = new();
    private readonly StreamWriter _file;

    public LogFiles(string file)
    {
        KeepSmall(file);
        _file = new(new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
    }

    /// <summary>One more line, also while the server still has the file open.</summary>
    public static void Note(string file, string text)
    {
        using var end = new StreamWriter(new FileStream(file, FileMode.Append, FileAccess.Write, FileShare.ReadWrite));
        end.WriteLine(text);
    }

    /// <summary>One old file is kept, so the two never grow over all.</summary>
    public static void KeepSmall(string file)
    {
        if (new FileInfo(file) is { Exists: true, Length: > MostBytes }) File.Move(file, file + ".old", overwrite: true);
    }

    public ILogger CreateLogger(string categoryName) => new One(this, categoryName);

    public void Dispose()
    {
        lock (_gate) _file.Dispose();
    }

    private sealed class One(LogFiles all, string category) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel != LogLevel.None;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            var line = $"{DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)} {logLevel} {category}: {formatter(state, exception)}{(exception == null ? "" : "\n" + exception)}";
            lock (all._gate)
            {
                try { all._file.WriteLine(line); }
                catch (Exception e) when (e is IOException or ObjectDisposedException) { } // a full disk, or the end: the game goes on
            }
        }
    }
}
