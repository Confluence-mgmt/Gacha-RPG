using Grpc.Core;
using Grpc.Core.Interceptors;
using MagicOnion.Server;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace Game.Server.Rooms;

/// <summary>
/// What the server hears of one connection. MagicOnion takes only the answer to its newest question as a sign of life, so a line that is slower than the time between
/// two of them is dead for it, however steady it is. Here everything that comes from the phone counts, and each read has a time limit of its own.
/// </summary>
public sealed class PhoneLine(TimeSpan limit, TimeProvider time) : IDisposable
{
    private readonly CancellationTokenSource _silence = new(Timeout.InfiniteTimeSpan, time);
    private readonly TimeSpan _limit = limit;
    private Action? _heard;

    /// <summary>It did not hang up. Nothing came from it for so long that we have ended it.</summary>
    public bool FellSilent => _silence.IsCancellationRequested;

    /// <summary>That of the call which this hub answers.</summary>
    public static PhoneLine Of(HttpContext http) => http.Features.GetRequiredFeature<PhoneLine>();

    /// <summary>For a hub, in OnConnected: from now on its phone may not be silent for longer than the limit. A hub that does not ask is left alone.</summary>
    /// <param name="heard">Called for each message, before anybody looks into it.</param>
    public void Watch(Action heard) => _heard = heard;

    public void Dispose() => _silence.Dispose();

    /// <summary>The messages of the phone, for MagicOnion. One reader, one read at a time.</summary>
    internal sealed class Reader<T>(PhoneLine line, IAsyncStreamReader<T> messages) : IAsyncStreamReader<T>, IDisposable
    {
        private CancellationToken _asked;
        private CancellationTokenSource? _either;

        public T Current => messages.Current;

        /// <summary>
        /// The time runs only while we listen: when the server itself is slow with what has come already, that is no silence of the phone. When it is over this throws like a
        /// call that was cancelled, which MagicOnion takes as the end of the connection.
        /// </summary>
        public async Task<bool> MoveNext(CancellationToken cancel)
        {
            if (line._heard is not { } heard) return await messages.MoveNext(cancel);
            if (_either is null || _asked != cancel) // MagicOnion asks with the same one each time
            {
                _either?.Dispose();
                (_asked, _either) = (cancel, CancellationTokenSource.CreateLinkedTokenSource(cancel, line._silence.Token));
            }
            line._silence.CancelAfter(line._limit);
            var isThere = await messages.MoveNext(_either.Token);
            line._silence.CancelAfter(Timeout.InfiniteTimeSpan);
            if (isThere) heard();
            return isThere;
        }

        public void Dispose() => _either?.Dispose();
    }
}

/// <summary>Gives each live connection its <see cref="PhoneLine"/>. An interceptor sees the messages before MagicOnion does: learn.microsoft.com/aspnet/core/grpc/interceptors.</summary>
public sealed class PhoneLines(IOptions<RoomSettings> settings, IOptions<MagicOnionOptions> options) : Interceptor
{
    public override async Task DuplexStreamingServerHandler<TRequest, TResponse>(
        IAsyncStreamReader<TRequest> requestStream, IServerStreamWriter<TResponse> responseStream, ServerCallContext context, DuplexStreamingServerMethod<TRequest, TResponse> continuation)
    {
        // The clock of the questions.
        using var line = new PhoneLine(TimeSpan.FromMilliseconds(settings.Value.PhoneSilentMs), options.Value.TimeProvider ?? TimeProvider.System);
        using var messages = new PhoneLine.Reader<TRequest>(line, requestStream);
        context.GetHttpContext().Features.Set(line);
        await continuation(messages, responseStream, context);
    }
}
