using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using Game.Contracts;
using Grpc.Core;
using MagicOnion;
using MagicOnion.Client;
using MagicOnion.Serialization;
using MessagePack;

namespace Game.Net
{
    /// <summary>
    /// The one way to the server. A feature writes <c>await server.Service&lt;IDailyService&gt;().Open(request)</c> and this does the
    /// rest for every call: the session, a new login when it is over, a repeat with the same bytes when no answer came, and
    /// keeping a request that changes something until its answer is there. What comes out as RpcException: ServerFaults.
    /// Use it from one thread only, in Unity the main thread.
    /// </summary>
    public sealed class GameConnection : CallInvoker
    {
        public const string LoginCall = "/IAccountService/Login";

        /// <summary>Between the tries, growing. After the last one the player decides.</summary>
        private static readonly TimeSpan[] Pauses = { TimeSpan.FromSeconds(0.5), TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2) };

        private readonly CallInvoker _wire;
        private readonly WaitingRequests _waiting;
        private readonly Func<long> _nowMs;
        private readonly Func<TimeSpan, CancellationToken, Task> _pause;
        private readonly Func<TimeSpan> _clock;
        private readonly SemaphoreSlim _oneLogin = new SemaphoreSlim(1);
        private byte[]? _secret;
        private WaitingRequest? _login;
        private string? _token;
        private Guid _player;

        /// <param name="wire">The real one is a GrpcChannel's. Tests put a stand-in here, and everything above stays the real code.</param>
        /// <param name="pause">Task.Delay, or in a test something quicker.</param>
        /// <param name="clock">How long the app runs. Not the phone's time of day: that one can jump.</param>
        public GameConnection(CallInvoker wire, WaitingRequests waiting, Func<long> nowMs, Func<TimeSpan, CancellationToken, Task>? pause = null, Func<TimeSpan>? clock = null)
        {
            _wire = wire;
            _waiting = waiting;
            _nowMs = nowMs;
            _pause = pause ?? Task.Delay;
            var running = Stopwatch.StartNew();
            _clock = clock ?? (() => running.Elapsed);
        }

        /// <summary>After a login that the connection made by itself, in the middle of the game. StartFlow answers it with Open.</summary>
        public event Action? Renewed;

        /// <summary>The calls of one service. To give up waiting: WithCancellationToken. Other options are not used.</summary>
        public T Service<T>() where T : IService<T> =>
            MagicOnionClient.Create<T>(this, MagicOnionSerializerProvider.Default, Array.Empty<IClientFilter>(), MagicOnionClients.ClientFactoryProvider);

        /// <summary>
        /// Signs in, and makes a guest the first time. No answer: call it again with the same secret, and the same bytes go out.
        /// They wait in memory only, never in a file, because the secret is in them.
        /// </summary>
        public async Task<LoginReply> LoginAsync(byte[] secret, CancellationToken stop = default)
        {
            await _oneLogin.WaitAsync(stop);
            try { return await LoginInTurnAsync(secret, stop); }
            finally { _oneLogin.Release(); }
        }

        /// <summary>
        /// Sends again what had no answer when the app last ran, or before the last Retry. Whoever calls this asks for the whole
        /// state afterwards, so the answers themselves are not needed. A refusal is an answer too.
        /// </summary>
        public async Task ResendWaitingAsync(CancellationToken stop = default)
        {
            foreach (var request in _waiting.For(_player))
            {
                try { await SendAsync(request.Call, request.Bytes, request, stop); }
                catch (RpcException e) when (!stop.IsCancellationRequested && ServerFaults.Of(e) == ServerFault.Refused) { }
            }
        }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
        {
            if (request is LoginRequest) throw new InvalidOperationException("Use LoginAsync: it keeps the secret out of the files.");
            var bytes = MessageBytes.Write(method.RequestMarshaller, request);
            WaitingRequest? kept = null;
            if (request is IChangeRequest change)
            {
                if (_token == null) throw new InvalidOperationException("Log in first.");
                kept = _waiting.Keep(change.RequestId, _player, method.FullName, bytes);
            }
            var answer = ReadAsync(SendAsync(method.FullName, kept?.Bytes ?? bytes, kept, options.CancellationToken), method.ResponseMarshaller);
            return new AsyncUnaryCall<TResponse>(answer, Task.FromResult(new Metadata()), () => StatusOf(answer), () => new Metadata(), () => { });
        }

        // The rooms (T-050) speak both ways at once. They get the session, nothing is repeated.
        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method, string? host, CallOptions options) => _wire.AsyncDuplexStreamingCall(method, host, WithSession(options));

        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method, string? host, CallOptions options) => _wire.AsyncClientStreamingCall(method, host, WithSession(options));

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) =>
            _wire.AsyncServerStreamingCall(method, host, WithSession(options), request);

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) =>
            throw new NotSupportedException("It would stop the picture.");

        private async Task<LoginReply> LoginInTurnAsync(byte[] secret, CancellationToken stop)
        {
            if (_login == null || _secret == null || !_secret.AsSpan().SequenceEqual(secret) || WaitingRequests.IsTooOld(_login.FirstSentMs, _nowMs()))
            {
                var request = new LoginRequest { RequestId = Guid.NewGuid(), DeviceSecret = secret };
                _login = new WaitingRequest(request.RequestId, Guid.Empty, LoginCall, MessagePackSerializer.Serialize(request), _nowMs());
            }
            _secret = secret;
            byte[] answer;
            try { answer = await SendAsync(LoginCall, _login.Bytes, null, stop); }
            catch (RpcException e) when (!stop.IsCancellationRequested && ServerFaults.Of(e) != ServerFault.NoAnswer)
            {
                _login = null;
                throw;
            }
            _login = null;
            var reply = MessagePackSerializer.Deserialize<LoginReply>(answer);
            _token = reply.SessionToken;
            _player = reply.PlayerId;
            return reply;
        }

        /// <summary>One login for all calls that find out at the same moment that the session is over.</summary>
        private async Task RenewSessionAsync(string? oldToken, CancellationToken stop)
        {
            await _oneLogin.WaitAsync(stop);
            try
            {
                if (_token != oldToken || _secret == null) return;
                await LoginInTurnAsync(_secret, stop);
            }
            finally { _oneLogin.Release(); }
            Renewed?.Invoke();
        }

        /// <summary>Until there is an answer, or the patience is over. Then a kept request goes on waiting.</summary>
        private async Task<byte[]> SendAsync(string call, byte[] bytes, WaitingRequest? kept, CancellationToken stop)
        {
            var since = _clock();
            var renewed = false;
            for (var tries = 0; ;)
            {
                var token = _token;
                try
                {
                    var answer = await TryAsync(call, bytes, call == LoginCall ? null : token, stop);
                    if (kept != null) _waiting.Done(kept);
                    return answer;
                }
                catch (RpcException e) when (!stop.IsCancellationRequested)
                {
                    var fault = ServerFaults.Of(e);
                    if (fault == ServerFault.NotLoggedIn && !renewed && call != LoginCall)
                    {
                        renewed = true;
                        await RenewSessionAsync(token, stop);
                        continue;
                    }
                    if (fault != ServerFault.NoAnswer)
                    {
                        // Still not logged in is no answer to the request: an earlier try may have happened.
                        if (kept != null && fault != ServerFault.NotLoggedIn) _waiting.Done(kept);
                        throw;
                    }
                    if (tries >= Pauses.Length || _clock() - since > NetTimes.Patience) throw;
                }
                await _pause(Pauses[tries++], stop);
            }
        }

        private async Task<byte[]> TryAsync(string call, byte[] bytes, string? token, CancellationToken stop)
        {
            var names = call.Split('/'); // "", service, method
            var method = new Method<byte[], byte[]>(MethodType.Unary, names[1], names[2], MessageBytes.AsTheyAre, MessageBytes.AsTheyAre);
            var options = new CallOptions(token == null ? new Metadata() : Session(token), DateTime.UtcNow + NetTimes.OneTry, stop);
            using var running = _wire.AsyncUnaryCall(method, null, options, bytes);
            return await running.ResponseAsync;
        }

        private static async Task<TResponse> ReadAsync<TResponse>(Task<byte[]> answer, Marshaller<TResponse> marshaller) =>
            MessageBytes.Read(marshaller, await answer);

        private static Status StatusOf(Task answer) =>
            answer.Status == TaskStatus.RanToCompletion ? Status.DefaultSuccess
            : answer.Exception?.InnerException is RpcException e ? e.Status
            : throw new InvalidOperationException("There is no answer yet.");

        private static Metadata Session(string token) => new Metadata { { "authorization", "Bearer " + token } };

        private CallOptions WithSession(CallOptions options)
        {
            var headers = Session(_token ?? throw new InvalidOperationException("Log in first."));
            foreach (var header in options.Headers ?? new Metadata()) headers.Add(header);
            return options.WithHeaders(headers);
        }
    }
}
