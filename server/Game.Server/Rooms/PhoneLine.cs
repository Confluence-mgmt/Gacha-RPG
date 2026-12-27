using Grpc.Core;
using Grpc.Core.Interceptors;
using MagicOnion.Server;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;

namespace Game.Server.Rooms;

/// <summary>
/// What the server hears of one connection. MagicOnion takes only the answer to its newest question as a sign of life, so a line that is slower than the time between
/// two of them is dead for it, however steady it is. Here everything that comes from the phone keeps the connection, and each read has a time limit of its own. Whether the
/// app itself still runs is another question: <see cref="Reader{T}.IsOwnBeat"/>.
/// </summary>
public sealed class PhoneLine(TimeSpan limit, TimeProvider time) : IDisposable
{
    private readonly CancellationTokenSource _silence = new(Timeout.InfiniteTimeSpan, time);
    private readonly TimeSpan _limit = limit;
    private Action<bool>? _heard;

    /// <summary>It did not hang up. Nothing came from it for so long that we have ended it.</summary>
    public bool FellSilent => _silence.IsCancellationRequested;

    /// <summary>That of the call which this hub answers.</summary>
    public static PhoneLine Of(HttpContext http) => http.Features.GetRequiredFeature<PhoneLine>();

    /// <summary>For a hub, in OnConnected: from now on its phone may not be silent for longer than the limit. A hub that does not ask is left alone.</summary>
    /// <param name="heard">Called for each message, before anybody looks into it. True: the app itself has said it.</param>
    public void Watch(Action<bool> heard) => _heard = heard;

    public void Dispose() => _silence.Dispose();

    /// <summary>The messages of the phone, for MagicOnion. One reader, one read at a time.</summary>
    internal sealed class Reader<T>(PhoneLine line, IAsyncStreamReader<T> messages) : IAsyncStreamReader<T>, IDisposable
    {
        /// <summary>
        /// MagicOnion reads its own type, StreamingHubPayload, which it keeps to itself, so its "Memory" is found by name. When a new version calls it something else, every message counts as the app's
        /// again, and AnAppThatStandsStillIsNotThereAlthoughItsLineIs is red.
        /// </summary>
        private static readonly Func<T, ReadOnlyMemory<byte>>? BytesOf =
            typeof(T).GetProperty("Memory", typeof(ReadOnlyMemory<byte>))?.GetMethod is { } get && !typeof(T).IsValueType ? get.CreateDelegate<Func<T, ReadOnlyMemory<byte>>>() : null;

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
            if (isThere) heard(!IsOwnBeat(Current));
            return isThere;
        }

        /// <summary>
        /// The beat that MagicOnion's client sends by itself, from a thread of its own: it goes on when the app stands still in the background (StreamingHubClientHeartbeatManager.cs, 7.12.0, "RunClientHeartbeatLoopAsync").
        /// Its answer to our question is not that: it waits for the thread on which the app has connected.
        /// </summary>
        /// <remarks>An array of 4 that begins with 0x7e. The answer begins with 0x7f: StreamingHubMessageWriter.cs, "WriteClientHeartbeatMessage" and "WriteServerHeartbeatMessageResponse".</remarks>
        private static bool IsOwnBeat(T message) => BytesOf is not null && BytesOf(message).Span is [0x94, 0x7e, ..];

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
