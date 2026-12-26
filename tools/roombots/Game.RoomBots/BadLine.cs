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
/// Nothing from this phone reached the server for so long that auto may take over, and packets were really lost in that time. What the line itself saw, not what its plan makes likely.
/// </summary>
/// <param name="From">The tick on the screen when the last bytes reached the server. -1: before the fight.</param>
/// <param name="To">When the next ones did. Null: the player hung up, fell silent or was through before that.</param>
public sealed record Hole(int From, int? To, int Ms);

/// <summary>
/// A TCP connection as a phone on the way has it: everything comes late, in order, and what was lost comes much later. What is
/// behind it waits too, because this is TCP. It can also fall silent: nobody hears anything, and nobody is told.
/// </summary>
public sealed class BadLine : Stream
{
    /// <summary>
    /// The 3 seconds of 13.4, less one: this line sees bytes, and only a message is a sign of life for the server. What HTTP/2 says by itself can be the last that came through, and the last answer of the phone, which is
    /// asked every second, is up to a second older.
    /// </summary>
    private const int LeastHoleMs = 2_000;

    /// <summary>
    /// A loss that explains 3 seconds without an answer. The server asks every second, so an answer comes at the most a second after the one before it, and what is more is held up on the way there or back: 2 seconds
    /// for both, so in one of them a second, without what jitter and timers take. One loss alone never costs so much, it takes two in a row at least.
    /// </summary>
    private const int LeastHeldMs = 800;

    private readonly Socket _socket;
    private readonly Func<int> _screen;
    private readonly Action<Hole> _found;
    private readonly Lock _holes = new();
    private readonly List<(long Sent, long Due)> _held = [];
    private (long Ms, int Tick) _reached;
    private bool _isTold;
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
        (_socket, _plan, _screen, _found) = (socket, plan, screen ?? (() => -1), found ?? (_ => { }));
        _reached = (0, _screen());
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

    /// <summary>From now on nothing goes through, and the connection is still there.</summary>
    public void FallSilent()
    {
        LookForHole(isOver: false);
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
            LookForHole(isOver: false);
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
        if (delay - _plan.DelayMs - _plan.JitterMs >= LeastHeldMs)
            lock (_holes) _held.Add((now, now + delay));
        return last = Math.Max(last, now + delay);
    }

    /// <summary>Before something reaches the server, or when nothing will any more.</summary>
    private void LookForHole(bool isOver)
    {
        lock (_holes)
        {
            if (_isSilent || _isTold) return; // from here on it is the plan, which says so itself
            var (from, now) = (_reached, (Ms: Now, Tick: _screen()));
            if (now.Ms - from.Ms >= LeastHoleMs && _held.Exists(loss => loss.Due > from.Ms && loss.Sent < now.Ms)) _found(new(from.Tick, isOver ? now.Tick : null, (int)(now.Ms - from.Ms)));
            _held.RemoveAll(loss => loss.Due <= now.Ms);
            (_reached, _isTold) = (now, !isOver);
        }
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
                LookForHole(isOver: true);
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
