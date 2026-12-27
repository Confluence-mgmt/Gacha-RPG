using System.Diagnostics;
using System.Net.Sockets;
using System.Threading.Channels;

namespace Game.RoomBots;

/// <param name="DelayMs">One way.</param>
/// <param name="LossBp">Of 10,000 moments of <see cref="SlotMs"/>.</param>
public sealed record LinePlan(int DelayMs, int JitterMs, int LossBp, ulong Seed)
{
    /// <summary>What is sent within so many ms is lost together or not at all, as what is in one packet.</summary>
    public const int SlotMs = 20;

    /// <summary>The shortest time after which Linux sends a packet again. RFC 6298 says one second, and that shorter is allowed.</summary>
    private const int LeastRetryMs = 200;

    private const int MostRetries = 5;

    /// <summary>How long something waits that is sent in this moment of the connection. Only the plan and the moment decide.</summary>
    public int DelayAt(long slot, bool up)
    {
        var dice = new Dice(Seed ^ (up ? 0x5555_5555_5555_5555UL : 0), (ulong)slot);
        dice.Long(); // neighbouring streams begin alike
        var delay = DelayMs + dice.Between(0, JitterMs);
        var wait = LeastRetryMs + (2 * DelayMs);
        for (var i = 0; i < MostRetries && dice.Below(10_000) < LossBp; i++, wait *= 2) delay += wait;
        return delay;
    }
}

/// <summary>
/// A TCP connection as a phone on the way has it: everything comes late, in order, and what was lost comes much later. What is
/// behind it waits too, because this is TCP. It can also fall silent: nobody hears anything, and nobody is told.
/// </summary>
public sealed class BadLine : Stream
{
    private readonly Socket _socket;
    private readonly Func<int> _screen;
    private readonly LifeSigns _signs;
    private readonly Frames _frames = new();
    private readonly NetworkStream _inner;
    private readonly LinePlan _plan;
    private readonly long _began = Stopwatch.GetTimestamp();
    private readonly CancellationTokenSource _closed = new();
    private readonly Channel<Piece> _up = Channel.CreateUnbounded<Piece>(new() { SingleReader = true });
    private readonly Channel<Piece> _down = Channel.CreateUnbounded<Piece>(new() { SingleReader = true, SingleWriter = true });
    private volatile bool _isSilent;
    private long _lastUp, _lastDown;
    private Piece _open; // what was not read to its end
    private int _isDisposed;

    /// <param name="screen">The tick on the screen of this phone.</param>
    /// <param name="found">Hears of each <see cref="Hole"/> when it is over.</param>
    public BadLine(Socket socket, LinePlan plan, Func<int>? screen = null, Action<Hole>? found = null)
    {
        (_socket, _plan, _screen) = (socket, plan, screen ?? (() => -1));
        _signs = new(found ?? (_ => { }), _screen());
        socket.NoDelay = true;
        _inner = new(socket, ownsSocket: true);
        _ = SendAsync();
        _ = ReceiveAsync();
    }

    public override bool CanRead => true;

    public override bool CanWrite => true;

    public override bool CanSeek => false;

    public override long Length => throw new NotSupportedException();

    public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

    /// <summary>The tick on the screen when the last message of this phone reached the server.</summary>
    public int HeardAt => _signs.LastTick;

    /// <summary>From now on nothing goes through, and the connection is still there.</summary>
    public void FallSilent()
    {
        _signs.End(Now);
        _isSilent = true;
    }

    public void HangUp() => Dispose();

    public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (_closed.IsCancellationRequested) throw new IOException("The line is closed.");
        lock (_up) _up.Writer.TryWrite(new(buffer.ToArray(), Due(up: true, ref _lastUp)));
        return default;
    }

    public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
    {
        if (buffer.IsEmpty) return 0;
        while (_open.Bytes.IsEmpty)
        {
            if (!await _down.Reader.WaitToReadAsync(cancellationToken)) return 0;
            if (!_down.Reader.TryRead(out _open)) continue;
            await WaitAsync(_open.Due, cancellationToken);
        }
        var count = Math.Min(buffer.Length, _open.Bytes.Length);
        _open.Bytes[..count].CopyTo(buffer);
        _open = _open with { Bytes = _open.Bytes[count..] };
        return count;
    }

    public override Task WriteAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => WriteAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken) => ReadAsync(buffer.AsMemory(offset, count), cancellationToken).AsTask();

    public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public override void Flush() { }

    public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    public override void SetLength(long value) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing && Interlocked.Exchange(ref _isDisposed, 1) == 0)
        {
            _signs.End(Now);
            _closed.Cancel();
            _up.Writer.TryComplete();
            _inner.Dispose();
        }
        base.Dispose(disposing);
    }

    private long Now => (long)Stopwatch.GetElapsedTime(_began).TotalMilliseconds;

    /// <summary>Never before what was sent earlier: TCP keeps the order.</summary>
    private long Due(bool up, ref long last)
    {
        var now = Now;
        var delay = _plan.DelayAt(now / LinePlan.SlotMs, up);
        if (delay - _plan.DelayMs - _plan.JitterMs >= LifeSigns.LeastHeldMs) _signs.Held(now, now + delay);
        return last = Math.Max(last, now + delay);
    }

    private async ValueTask WaitAsync(long due, CancellationToken cancel)
    {
        if (due - Now is > 0 and var ms) await Task.Delay((int)ms, cancel);
    }

    private async Task SendAsync()
    {
        try
        {
            await foreach (var piece in _up.Reader.ReadAllAsync(_closed.Token))
            {
                await WaitAsync(piece.Due, _closed.Token);
                if (_isSilent) continue;
                if (_frames.Read(piece.Bytes.Span)) _signs.Heard(Now, _screen());
                await _inner.WriteAsync(piece.Bytes, _closed.Token);
            }
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // The other side has gone. Reading says so.
        }
    }

    private async Task ReceiveAsync()
    {
        var buffer = new byte[16 * 1024];
        Exception? why = null;
        try
        {
            for (int count; (count = await _inner.ReadAsync(buffer, _closed.Token)) > 0;)
                if (!_isSilent) _down.Writer.TryWrite(new(buffer.AsSpan(0, count).ToArray(), Due(up: false, ref _lastDown)));
        }
        catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException)
        {
            why = e;
        }
        _down.Writer.TryComplete(why is IOException ? why : null);
    }

    private readonly record struct Piece(ReadOnlyMemory<byte> Bytes, long Due);
}
