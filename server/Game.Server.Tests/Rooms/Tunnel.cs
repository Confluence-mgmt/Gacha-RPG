using System.Buffers.Binary;
using System.Net.Sockets;
using System.Threading.Channels;

namespace Game.Server.Tests.Rooms;

/// <summary>
/// The line of one phone, as TCP has it: while it is dark nothing goes through in either direction and nobody is told, and then everything comes, in order.
/// Or what the phone sends is on its way for a while, by a clock that a test turns.
/// </summary>
internal sealed class Tunnel(Func<long> now, int upMs = 0)
{
    private volatile bool _isDark;
    private int _entered;

    /// <summary>How many messages of the phone have come into it, each with the time at which it did.</summary>
    public int Entered => Volatile.Read(ref _entered);

    public bool IsDark
    {
        get => _isDark;
        set => _isDark = value;
    }

    public async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext to, CancellationToken cancel)
    {
        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(to.DnsEndPoint, cancel);
            return new Way(this, new NetworkStream(socket, ownsSocket: true));
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private long Arrives() => now() + upMs;

    private async ValueTask ThroughAsync(long from, CancellationToken cancel)
    {
        while (_isDark || now() < from) await Task.Delay(1, cancel);
    }

    private sealed class Way : Stream
    {
        private readonly Tunnel _tunnel;
        private readonly Stream _inner;
        private readonly CancellationTokenSource _closed = new();
        private readonly byte[] _head = new byte[9];
        private int _known;
        private int _left = 24; // of the frame. Every client begins with so many bytes: RFC 9113, 3.4
        private bool _isMessage;
        private readonly Channel<(byte[] Bytes, long From)> _up = Channel.CreateUnbounded<(byte[], long)>();

        public Way(Tunnel tunnel, Stream inner)
        {
            (_tunnel, _inner) = (tunnel, inner);
            _ = SendAsync();
        }

        public override bool CanRead => true;

        public override bool CanWrite => true;

        public override bool CanSeek => false;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            _up.Writer.TryWrite((buffer.ToArray(), _tunnel.Arrives()));
            Count(buffer.Span); // only now: a test turns the clock when it sees that
            return default;
        }

        /// <summary>A message is a DATA frame with something in it (RFC 9113, 4.1). The rest is HTTP/2 talking to itself.</summary>
        private void Count(ReadOnlySpan<byte> bytes)
        {
            foreach (var one in bytes)
            {
                if (_left > 0)
                {
                    if (--_left == 0 && _isMessage) Interlocked.Increment(ref _tunnel._entered);
                    continue;
                }
                _head[_known++] = one;
                if (_known < _head.Length) continue;
                (_known, _left) = (0, (int)(BinaryPrimitives.ReadUInt32BigEndian(_head) >> 8));
                _isMessage = _head[3] == 0;
            }
        }

        public override async ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default)
        {
            var count = await _inner.ReadAsync(buffer, cancellationToken);
            await _tunnel.ThroughAsync(0, cancellationToken);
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
            if (disposing)
            {
                _closed.Cancel();
                _inner.Dispose();
            }
            base.Dispose(disposing);
        }

        private async Task SendAsync()
        {
            try
            {
                await foreach (var (bytes, from) in _up.Reader.ReadAllAsync(_closed.Token))
                {
                    await _tunnel.ThroughAsync(from, _closed.Token);
                    await _inner.WriteAsync(bytes, _closed.Token);
                }
            }
            catch (Exception e) when (e is IOException or OperationCanceledException or ObjectDisposedException)
            {
                // Either side has hung up.
            }
        }
    }
}
