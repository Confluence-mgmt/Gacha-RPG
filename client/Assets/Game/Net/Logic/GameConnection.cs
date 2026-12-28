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

        /// <summary>What every call gets while nobody is signed in any more. It is ours, no server says it. Nobody tells it to the player.</summary>
        public const string SignedOutCode = "signed_out";

        private const string DeleteCall = "/IPrivacyService/DeleteAccount", KeepCall = "/IPrivacyService/KeepAccount";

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

        /// <summary>
        /// Another number after each SignOut, and when a login brought another player: what was under way before it belongs to an account
        /// that is gone. Its answer comes out as SignedOutCode, however good it was.
        /// </summary>
        private int _round;

        /// <summary>
        /// The account was to be deleted at once, and nobody has heard yet whether it was: from before the first try goes out. A
        /// session that is over then is no reason for a new login. 0: no such deletion. Else another number for each try, so that an
        /// answer to a question from before it says nothing about it.
        /// </summary>
        private int _deletionOpen;
        private int _deletionTries;

        /// <summary>It is under way now. Until it is back, no other call can prove that the account is still there.</summary>
        private bool _deletionTravels;
        private TaskCompletionSource<bool>? _deletionBack;

        /// <summary>
        /// So long before the day of a deletion a session that is over is no reason to log in any more: the clock may be a time zone wrong,
        /// and a login too early would make a new account.
        /// </summary>
        public static readonly TimeSpan DeletionSlack = TimeSpan.FromDays(1);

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
            ServerNowMs = nowMs;
        }

        /// <summary>The time of the server, as well as somebody knows it. Until then the clock of the phone.</summary>
        public Func<long> ServerNowMs { get; set; }

        /// <summary>The band that this phone knows from before. It goes along with every answer to the age question.</summary>
        public Func<PlayerAgeBand?>? PhoneBand { get; set; }

        /// <summary>The server gave this band, in the answer to the age question, whoever asked it.</summary>
        public event Action<PlayerAgeBand>? BandHeard;

        /// <summary>
        /// The session was over, and the new login brought another player: the account is gone, and nobody here had asked for that. What
        /// was under way ends with SignedOutCode, and nothing of the old player goes out for the new one.
        /// </summary>
        public event Action? Replaced;

        /// <summary>After a login that the connection made by itself, in the middle of the game. StartFlow answers it with Open.</summary>
        public event Action? Renewed;

        /// <summary>
        /// The account was deleted: nothing is sent and nothing logs in, whoever asks, until SignInAnewAsync. A login makes a new
        /// account on this phone, so only the player begins one. The connection finds it out by itself, from the answer to the
        /// deletion, or when that one never came and the session is gone (IPrivacyService.DeleteAccount).
        /// </summary>
        public bool IsSignedOut { get; private set; }

        /// <summary>
        /// While IsSignedOut: the server said that it is deleted. False: the session was over when that was to be expected, and it can
        /// have ended for another reason. Only the next login shows it: the same player is still there, another one is new.
        /// </summary>
        public bool IsDeletionSure { get; private set; }

        /// <summary>A deletion at once went out, and nobody knows yet whether it happened.</summary>
        public bool IsDeletionOpen => _deletionOpen != 0;

        /// <summary>
        /// The day on which the account is deleted, when that was asked for with a wait. A session that is over from then on is no
        /// reason to log in. The connection reads it in the answers to that question; who knows it from before says it here.
        /// </summary>
        public long? AccountEndsAtMs { get; set; }

        /// <summary>
        /// IsDeletionOpen, IsSignedOut or AccountEndsAtMs is another one now. The first comes before the deletion leaves the phone, so
        /// that whoever writes it down knows it at the next start of the app, whatever happens in between.
        /// </summary>
        public event Action? DeletionMoved;

        /// <summary>Who is signed in. Empty: nobody.</summary>
        public Guid Player => _player;

        /// <summary>While IsSignedOut: whose account it was.</summary>
        public Guid DeletedPlayer { get; private set; }

        /// <summary>
        /// The player goes on with another account of this phone. What is under way for the one of now ends with SignedOutCode, and nothing of it goes out for the
        /// other one. LoginAsync comes next.
        /// </summary>
        /// <returns>False: something still waits on the phone. DropWaiting again before anybody signs in.</returns>
        public bool Leave()
        {
            (_token, _secret, _login, _player, _deletionOpen, AccountEndsAtMs) = (null, null, null, Guid.Empty, 0, null);
            _round++;
            return _waiting.Drop();
        }

        /// <summary>The calls of one service. To give up waiting: WithCancellationToken. Other options are not used.</summary>
        public T Service<T>() where T : IService<T> =>
            MagicOnionClient.Create<T>(this, MagicOnionSerializerProvider.Default, Array.Empty<IClientFilter>(), MagicOnionClients.ClientFactoryProvider);

        /// <summary>
        /// Signs in, and makes a guest the first time. No answer: call it again with the same secret, and the same bytes go out.
        /// They wait in memory only, never in a file, because the secret is in them.
        /// </summary>
        public async Task<LoginReply> LoginAsync(byte[] secret, CancellationToken stop = default)
        {
            // The deletion is on its way, and its own answer says what follows.
            while (_deletionBack is { } back)
            {
                using (stop.Register(() => back.TrySetCanceled())) await back.Task;
            }
            if (IsSignedOut) throw SignedOut();
            // If the account is deleted, the login would make a new one. A question finds that out and makes nothing.
            if (_deletionOpen != 0) await Service<IPlayerService>().WithCancellationToken(stop).GetState();
            await _oneLogin.WaitAsync(stop);
            try
            {
                if (IsSignedOut) throw SignedOut();
                return await LoginInTurnAsync(secret, stop);
            }
            finally { _oneLogin.Release(); }
        }

        /// <summary>The button "new game" after the account was deleted, and nothing else. Without an answer it stays signed out; call it again.</summary>
        public async Task<LoginReply> SignInAnewAsync(byte[] secret, CancellationToken stop = default)
        {
            LoginReply reply;
            await _oneLogin.WaitAsync(stop);
            try
            {
                if (!IsSignedOut) throw new InvalidOperationException("Somebody is signed in.");
                reply = await LoginInTurnAsync(secret, stop);
                IsSignedOut = false;
            }
            finally { _oneLogin.Release(); }
            Renewed?.Invoke();
            return reply;
        }

        /// <summary>
        /// Sends again what had no answer when the app last ran, or before the last Retry. Whoever calls this asks for the whole
        /// state afterwards, so the answers themselves are not needed. A refusal is an answer too.
        /// </summary>
        public async Task ResendWaitingAsync(CancellationToken stop = default)
        {
            var round = _round;
            foreach (var request in _waiting.For(_player))
            {
                try { await SendAsync(request.Call, request.Bytes, request, stop); }
                catch (RpcException e) when (!stop.IsCancellationRequested && ServerFaults.Of(e) == ServerFault.Refused
                    && (IsLastWord(request.Call, e) || ServerFaults.CodeOf(e) == PrivacyErrorCodes.Closed))
                { }
                // Another player is signed in meanwhile, or nobody: the rest is not theirs, and whoever asked has to begin anew.
                if (round != _round) throw SignedOut();
            }
        }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
        {
            if (request is LoginRequest) throw new InvalidOperationException("Use LoginAsync: it keeps the secret out of the files.");
            if (IsSignedOut) throw SignedOut();
            if (request is AnswerAgeRequest age) age.PhoneSays ??= PhoneBand?.Invoke();
            var bytes = MessageBytes.Write(method.RequestMarshaller, request);
            WaitingRequest? kept = null;
            if (request is IChangeRequest change && !IsBeforeALogin(method.FullName))
            {
                if (_token == null) throw new InvalidOperationException("Log in first.");
                // The first answer counts, so no other date goes out while one waits.
                kept = method.FullName == WaitingRequests.AgeCall ? _waiting.Age : null;
                if (IsKept(change)) kept ??= _waiting.Keep(change.RequestId, _player, method.FullName, bytes, MayLieOnThePhone(change));
            }
            var answer = ReadAsync(SendAsync(method.FullName, kept?.Bytes ?? bytes, kept, options.CancellationToken), method.ResponseMarshaller);
            return new AsyncUnaryCall<TResponse>(answer, Task.FromResult(new Metadata()), () => StatusOf(answer), () => new Metadata(), () => { });
        }

        /// <summary>
        /// Not a deletion at once: no later start of the app may send that again by itself (DeletionMoved). Nor the code or the token of a sign-in, nor the
        /// key of a phone: MoveAccountTests.NoSecretLiesInAFile finds whoever forgets one.
        /// </summary>
        private static bool MayLieOnThePhone(IChangeRequest request) => !(request is DeleteAccountRequest { Choice: DeletionChoice.Now } || request is EndLoginRequest
            || request is LinkRequest || request is UnlinkRequest || request is ChoiceLookRequest || request is ChoiceGoOnRequest);

        /// <summary>The sign-in of a new phone. It needs no session, and there is no player yet to whom a waiting request could belong.</summary>
        private static bool IsBeforeALogin(string call) => call.StartsWith("/ISignInService/", StringComparison.Ordinal);

        /// <summary>
        /// Not what Game.Purchases sends. The proof of a purchase and the country of the store account may lie in no file. A start that goes out again later opens no
        /// window, and ends a newer one of the same pack. That feature repeats all of them by itself, and says the waiting from a note of its own.
        /// </summary>
        private static bool IsKept(IChangeRequest request) => !(request is DeliverPurchaseRequest || request is SayCountryRequest || request is StartPurchaseRequest || request is SayPurchaseWaitsRequest);

        /// <summary>An answer to the age question waits. Nobody is asked for another one meanwhile.</summary>
        public bool IsAgeWaiting => _waiting.Age != null;

        /// <summary>The account that this phone had is gone, and with it everything that waits.</summary>
        /// <returns>False: the next start would send some of it. Nobody new may begin before that is over.</returns>
        public bool DropWaiting() => _waiting.Drop();

        /// <summary>Is this the last word on the request? Not for the age question when the server takes no answers now, or has a fault.</summary>
        private static bool IsLastWord(string call, RpcException e) => ServerFaults.Of(e) != ServerFault.NoAnswer && ServerFaults.Of(e) != ServerFault.NotLoggedIn
            && (call != WaitingRequests.AgeCall || ServerFaults.Of(e) == ServerFault.Refused && ServerFaults.CodeOf(e) != PrivacyErrorCodes.Closed && ServerFaults.CodeOf(e) != ErrorCodes.Internal);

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
            var round = _round;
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
            if (round != _round) throw SignedOut();
            _login = null;
            var reply = MessagePackSerializer.Deserialize<LoginReply>(answer);
            if (_player != Guid.Empty && _player != reply.PlayerId) _round++;
            _token = reply.SessionToken;
            _player = reply.PlayerId;
            return reply;
        }

        private void SignOut(bool sure)
        {
            (DeletedPlayer, IsDeletionSure, AccountEndsAtMs) = (_player, sure, null);
            (IsSignedOut, _deletionOpen, _token, _secret, _login, _player) = (true, 0, null, null, null, Guid.Empty);
            _round++;
            // It may still be there, and then the month and year that were typed count. If not, StartFlow drops them after the login.
            _waiting.Drop(butAge: !sure);
            DeletionMoved?.Invoke();
        }

        private void Deletion(int open)
        {
            var moved = (open != 0) != IsDeletionOpen;
            _deletionOpen = open;
            if (moved) DeletionMoved?.Invoke();
        }

        /// <summary>The answer to a deletion, or to taking it back.</summary>
        private void Heard(DeletionInfo now)
        {
            if (now.IsDone)
            {
                SignOut(true);
                return;
            }
            var ends = now.IsRunning && now.EndsAtMs > 0 ? now.EndsAtMs : (long?)null;
            if (ends == AccountEndsAtMs) return;
            AccountEndsAtMs = ends;
            DeletionMoved?.Invoke();
        }

        private static RpcException SignedOut() => new RpcException(new Status(StatusCode.Unauthenticated, SignedOutCode));

        /// <summary>One login for all calls that find out at the same moment that the session is over.</summary>
        private async Task RenewSessionAsync(string? oldToken, CancellationToken stop)
        {
            var round = _round;
            await _oneLogin.WaitAsync(stop);
            try
            {
                if (round != _round) throw SignedOut(); // who changed it has said so already
                if (_token != oldToken || _secret == null) return;
                await LoginInTurnAsync(_secret, stop);
            }
            finally { _oneLogin.Release(); }
            if (round == _round)
            {
                Renewed?.Invoke();
                return;
            }
            AccountEndsAtMs = null;
            Replaced?.Invoke();
        }

        /// <summary>Until there is an answer, or the patience is over. Then a kept request goes on waiting.</summary>
        private async Task<byte[]> SendAsync(string call, byte[] bytes, WaitingRequest? kept, CancellationToken stop)
        {
            if (call != DeleteCall) return await RepeatAsync(call, bytes, kept, false, stop);
            var deletion = MessagePackSerializer.Deserialize<DeleteAccountRequest>(bytes);
            if (deletion.Choice != DeletionChoice.Now) return await SendLaterDeletionAsync(bytes, kept, deletion, stop);
            var back = _deletionBack = new TaskCompletionSource<bool>();
            _deletionTravels = true;
            try { return await RepeatAsync(call, bytes, kept, true, stop); }
            finally
            {
                _deletionTravels = false;
                if (_deletionBack == back) _deletionBack = null;
                back.TrySetResult(true);
            }
        }

        /// <summary>
        /// A deletion with a wait. The day is said before it leaves the phone, as the warning had it: nobody may hear the answer, and the
        /// app may be closed until long after. The answer, and each login, put it right.
        /// </summary>
        private async Task<byte[]> SendLaterDeletionAsync(byte[] bytes, WaitingRequest? kept, DeleteAccountRequest deletion, CancellationToken stop)
        {
            var (first, round) = (AccountEndsAtMs == null, _round);
            if (first)
            {
                AccountEndsAtMs = ServerNowMs() + (deletion.Seen?.WaitMs ?? 0);
                DeletionMoved?.Invoke();
            }
            try { return await RepeatAsync(DeleteCall, bytes, kept, false, stop); }
            catch (RpcException e) when (first && round == _round && ServerFaults.Of(e) == ServerFault.Refused && ServerFaults.CodeOf(e) != ErrorCodes.Internal)
            {
                AccountEndsAtMs = null;
                DeletionMoved?.Invoke();
                throw;
            }
        }

        /// <param name="deletes">It is the deletion of the account, at once.</param>
        private async Task<byte[]> RepeatAsync(string call, byte[] bytes, WaitingRequest? kept, bool deletes, CancellationToken stop)
        {
            var since = _clock();
            var renewed = false;
            var round = _round;
            for (var tries = 0; ;)
            {
                if (round != _round) throw SignedOut();
                var (token, open) = (_token, _deletionOpen);
                if (deletes) Deletion(++_deletionTries);
                try
                {
                    var answer = await TryAsync(call, bytes, call == LoginCall || IsBeforeALogin(call) ? null : token, stop);
                    if (kept != null) _waiting.Done(kept);
                    // Begun under another account: nobody may take it for his own. Only who deleted the account hears that it is done, as long as nobody new is there.
                    if (round != _round) return deletes && IsSignedOut ? answer : throw SignedOut();
                    // An answer to a question that went out after the deletion was given up: the account is still there.
                    if (deletes || call != LoginCall && !_deletionTravels && open == _deletionOpen)
                    {
                        // What is done is said once, and never as "nothing happened" before.
                        var done = deletes && MessagePackSerializer.Deserialize<DeletionInfo>(answer).IsDone;
                        if (!done) Deletion(0);
                    }
                    if (call == WaitingRequests.AgeCall && MessagePackSerializer.Deserialize<PrivacyInfo>(answer).Band is { } band) BandHeard?.Invoke(band);
                    if (call == DeleteCall || call == KeepCall) Heard(MessagePackSerializer.Deserialize<DeletionInfo>(answer));
                    return answer;
                }
                catch (RpcException e) when (!stop.IsCancellationRequested)
                {
                    if (round != _round) throw SignedOut();
                    var fault = ServerFaults.Of(e);
                    if (fault == ServerFault.NotLoggedIn && (deletes && open != 0 || !deletes && _deletionOpen != 0 || ServerNowMs() + (long)DeletionSlack.TotalMilliseconds >= AccountEndsAtMs) && call != LoginCall)
                    {
                        SignOut(false);
                        throw SignedOut();
                    }
                    // A fault of the server, or an update, says nothing about a try before this one.
                    if (deletes && fault != ServerFault.NoAnswer && (open == 0 || fault == ServerFault.Refused && ServerFaults.CodeOf(e) != ErrorCodes.Internal)) Deletion(0);
                    if (fault == ServerFault.NotLoggedIn && !renewed && call != LoginCall)
                    {
                        renewed = true;
                        await RenewSessionAsync(token, stop);
                        continue;
                    }
                    if (fault != ServerFault.NoAnswer)
                    {
                        // Still not logged in is no answer to the request: an earlier try may have happened.
                        if (kept != null && IsLastWord(call, e)) _waiting.Done(kept);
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
            if (IsSignedOut) throw SignedOut();
            var headers = Session(_token ?? throw new InvalidOperationException("Log in first."));
            foreach (var header in options.Headers ?? new Metadata()) headers.Add(header);
            return options.WithHeaders(headers);
        }
    }
}
