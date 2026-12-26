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
            return default;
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
