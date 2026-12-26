using System.Diagnostics;
using System.Text.Json;

namespace Game.RoomBots;

/// <summary>This program once more, in another part: <see cref="Host"/> or <see cref="Witness"/>. One word in, one line of JSON out. It ends when its input ends, so also when this one is killed.</summary>
public sealed class Child<T> : IAsyncDisposable
{
    /// <summary>For one answer, and for the end. Collecting a full memory on a busy machine takes seconds, not minutes.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromMinutes(2);

    private readonly Process _process;
    private readonly SemaphoreSlim _turn = new(1);
    private bool _isOver;

    /// <param name="cores">How many it may use. Null: all. The runtime then sees no more than these, as in a small container.</param>
    public Child(string[] arguments, int? cores, IEnumerable<(string Name, string Value)> settings)
    {
        string[] self = ["dotnet", Path.Combine(AppContext.BaseDirectory, "Game.RoomBots.dll"), .. arguments];
        string[] line = cores is { } few ? ["taskset", "-c", $"0-{few - 1}", .. self] : self;
        var start = new ProcessStartInfo(line[0], line[1..]) { RedirectStandardInput = true, RedirectStandardOutput = true };
        foreach (var (name, value) in settings) start.Environment[name] = value;
        _process = Process.Start(start)!;
    }

    public int Pid => _process.Id;

    public async Task<T> AskAsync(string word)
    {
        await _turn.WaitAsync();
        try
        {
            await _process.StandardInput.WriteLineAsync(word);
            return JsonSerializer.Deserialize<T>(await _process.StandardOutput.ReadLineAsync().WaitAsync(Patience) ?? throw new InvalidOperationException("The other process has ended. The log of the server says why"))!;
        }
        finally
        {
            _turn.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_isOver) return;
        _isOver = true;
        _process.StandardInput.Close();
        try
        {
            await _process.WaitForExitAsync().WaitAsync(Patience);
        }
        catch (TimeoutException)
        {
            _process.Kill(entireProcessTree: true); // it hangs, and nobody else would ever end it
        }
        _process.Dispose();
        _turn.Dispose();
    }
}
