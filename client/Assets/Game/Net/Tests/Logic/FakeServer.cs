using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Game.Contracts;
using Grpc.Core;
using MessagePack;

namespace Game.Net.Tests
{
    /// <summary>
    /// Stands where the network stands in the app: behind gRPC's own CallInvoker. So a test with it runs all of our net code,
    /// the generated clients and the real messages. It remembers request ids as the real server does. It knows the calls of the start.
    /// A feature adds its own from its own tests, with Read and Change; FakePlayer adds those of the menu frame.
    /// </summary>
    public sealed class FakeServer : CallInvoker
    {
        private readonly object _one = new object();
        private readonly Dictionary<Guid, byte[]> _answers = new Dictionary<Guid, byte[]>();
        private readonly Dictionary<string, Func<byte[], byte[]>> _more = new Dictionary<string, Func<byte[], byte[]>>();
        private readonly Dictionary<string, Guid> _players = new Dictionary<string, Guid>();

        /// <summary>Every call that arrived, also those whose answer was lost.</summary>
        public List<(string Call, byte[] Bytes, string? Token)> Arrived { get; } = new List<(string, byte[], string?)>();

        /// <summary>
        /// Every question that no stand-in of this run knew. The real server knows them all, so each is a hole in a test, also where the app stays quiet
        /// about it. The check without Unity makes such a test red (AsInTheEditor).
        /// </summary>
        public static List<string> Unanswered { get; } = new List<string>();

        /// <summary>What goes wrong with the next calls, one each. After them all is well.</summary>
        public Queue<Accident> Accidents { get; } = new Queue<Accident>();

        /// <summary>No network at all, until it is false again.</summary>
        public bool Offline { get; set; }

        /// <summary>For each call, how long the app was ready to wait for this one try.</summary>
        public List<TimeSpan> Limits { get; } = new List<TimeSpan>();

        /// <summary>Where a test moves its clock on, by the time that the silence took.</summary>
        public Action<TimeSpan>? Silent { get; set; }

        /// <summary>What an answer waits for on its way back. Null: it comes a moment later on another thread, as from a network.</summary>
        public Func<Task>? Slow { get; set; }

        public string Session { get; private set; } = "";

        public int Rank { get; set; } = 7;

        public long TimeMs { get; set; } = 1_798_210_983_000; // 2026-12-25 15:03:03 UTC

        /// <summary>What Open answers.</summary>
        public Func<DailyInfo> Daily { get; set; }

        public FakeServer() => Daily = () => new DailyInfo { ServerTimeMs = TimeMs };

        /// <summary>How often a change really happened.</summary>
        public int Changes { get; private set; }

        public int Players => _players.Count;

        /// <summary>Whose session it is now.</summary>
        public Guid Playing { get; private set; }

        /// <summary>This key opens that player from now on, as after a sign-in on a new phone.</summary>
        public void LetIn(byte[] secret, Guid player) => _players[Convert.ToBase64String(secret)] = player;

        /// <summary>Whom this key opens. Null: a login with it would make a new guest.</summary>
        public Guid? Opens(byte[] secret) => _players.TryGetValue(Convert.ToBase64String(secret), out var player) ? player : (Guid?)null;

        /// <summary>Another phone signed this key out: the next login with it makes a new guest.</summary>
        public void SignOut(byte[] secret) => _players.Remove(Convert.ToBase64String(secret));

        public enum Accident
        {
            None,
            /// <summary>The question never arrives.</summary>
            LostOnTheWay,
            /// <summary>The server does it, and the answer never arrives.</summary>
            LostAnswer,
            TryAgain,
            SessionOver,
            BadRequest,
            UpdateNeeded,
            UnknownCall,
            Fault,
            /// <summary>The line is dead and nobody says so. It ends only when the app itself stops waiting.</summary>
            Silence,
        }

        public string[] Calls
        {
            get { lock (_one) return Arrived.Select(a => a.Call.Split('/')[2]).ToArray(); }
        }

        public GameConnection Connect(WaitingRequests waiting, Func<long>? nowMs = null, Func<TimeSpan>? clock = null) =>
            new GameConnection(this, waiting, nowMs ?? (() => TimeMs), (_, stop) => stop.IsCancellationRequested ? Task.FromCanceled(stop) : Task.CompletedTask, clock);

        public void EndSession() => Session = "";

        /// <summary>The account is deleted: no session any more, and the next login with the same secret makes a new player.</summary>
        public void Erase()
        {
            Session = "";
            _players.Clear();
        }

        /// <summary>A call that only asks, by its name in Game.Contracts: Read("IWalletService/GetWallet", () => ...). A call is added once.</summary>
        public FakeServer Read<TReply>(string call, Func<TReply> answer) =>
            Add(call, null, typeof(TReply), _ => MessagePackSerializer.Serialize(answer()));

        public FakeServer Read<TRequest, TReply>(string call, Func<TRequest, TReply> answer) =>
            Add(call, typeof(TRequest), typeof(TReply), bytes => MessagePackSerializer.Serialize(answer(MessagePackSerializer.Deserialize<TRequest>(bytes))));

        /// <summary>A call that changes something. The same request id gets the same answer again, and answer is not asked a second time.</summary>
        public FakeServer Change<TRequest, TReply>(string call, Func<TRequest, TReply> answer) where TRequest : IChangeRequest =>
            Add(call, typeof(TRequest), typeof(TReply), bytes =>
            {
                var request = MessagePackSerializer.Deserialize<TRequest>(bytes);
                return Once(request.RequestId, () => answer(request));
            });

        /// <summary>Throw it from an answer: the server says no. code is one of the codes in Game.Contracts, detail what comes along with it.</summary>
        public static RpcException Refused(string code, string? trailer = null, object? detail = null) => trailer == null
            ? No(StatusCode.FailedPrecondition, code)
            : new RpcException(new Status(StatusCode.FailedPrecondition, code), new Metadata { { trailer, MessagePackSerializer.Serialize(detail!.GetType(), detail) } });

        /// <summary>A stand-in that the real server does not have would make a test green for nothing.</summary>
        private FakeServer Add(string call, Type? request, Type reply, Func<byte[], byte[]> answer)
        {
            var name = call.Split('/');
            var method = typeof(ErrorCodes).Assembly.GetType("Game.Contracts." + name[0])?.GetMethod(name[^1]) ?? throw new ArgumentException("Game.Contracts has no call " + call);
            if (method.GetParameters().Select(p => p.ParameterType).SingleOrDefault() != request) throw new ArgumentException(call + " takes something else than " + (request?.Name ?? "nothing"));
            if (method.ReturnType.GetGenericArguments().Single() != reply) throw new ArgumentException(call + " answers something else than " + reply.Name);
            if (!_more.TryAdd("/" + call, answer)) throw new ArgumentException(call + " is there already");
            return this;
        }

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
        {
            var answer = AnswerAsync(method.FullName, (byte[])(object)request, options);
            return new AsyncUnaryCall<TResponse>((Task<TResponse>)(object)answer, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => new Metadata(), () => { });
        }

        private async Task<byte[]> AnswerAsync(string call, byte[] bytes, CallOptions options)
        {
            if (Slow == null) await Task.Yield();
            byte[]? answer = null;
            Exception? no = null;
            // One after the other: the app may ask twice at the same moment, from two threads.
            try { lock (_one) answer = AnswerNow(call, bytes, options); }
            catch (Exception e) when (Slow != null) { no = e; }
            if (Slow != null) await Slow();
            return no == null ? answer! : throw no;
        }

        private byte[] AnswerNow(string call, byte[] bytes, CallOptions options)
        {
            options.CancellationToken.ThrowIfCancellationRequested();
            var limit = options.Deadline is { } end ? end - DateTime.UtcNow : TimeSpan.MaxValue;
            Limits.Add(limit);
            var accident = Offline ? Accident.LostOnTheWay : Accidents.Count > 0 ? Accidents.Dequeue() : Accident.None;
            if (accident == Accident.Silence)
            {
                Silent?.Invoke(limit);
                throw No(StatusCode.DeadlineExceeded, "");
            }
            if (accident == Accident.LostOnTheWay) throw No(StatusCode.Unavailable, "Error connecting to subchannel.");
            var token = options.Headers?.FirstOrDefault(h => h.Key == "authorization")?.Value;
            Arrived.Add((call, bytes, token));
            if (accident == Accident.SessionOver) EndSession();
            switch (accident)
            {
                case Accident.TryAgain: throw No(StatusCode.Unavailable, ErrorCodes.TryAgain);
                case Accident.BadRequest: throw No(StatusCode.InvalidArgument, ErrorCodes.BadRequest);
                case Accident.UpdateNeeded: throw No(StatusCode.FailedPrecondition, ServerFaults.UpdateNeededCode);
                case Accident.UnknownCall: throw No(StatusCode.Unimplemented, "Service is unimplemented.");
                case Accident.Fault: throw No(StatusCode.Internal, ErrorCodes.Internal);
            }
            if (call != GameConnection.LoginCall && !call.StartsWith("/ISignInService/", StringComparison.Ordinal) && (Session == "" || token != "Bearer " + Session)) throw No(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn);
            var answer = Answer(call, bytes);
            if (accident == Accident.LostAnswer) throw No(StatusCode.Unavailable, "The HTTP/2 server closed the connection.");
            return answer;
        }

        private byte[] Answer(string call, byte[] bytes)
        {
            if (_more.TryGetValue(call, out var more)) return more(bytes);
            switch (call)
            {
                case GameConnection.LoginCall:
                    var login = MessagePackSerializer.Deserialize<LoginRequest>(bytes);
                    var secret = Convert.ToBase64String(login.DeviceSecret);
                    if (!_players.TryGetValue(secret, out var player)) _players.Add(secret, player = Guid.NewGuid());
                    (Session, Playing) = ("token-" + login.RequestId, player);
                    return Once(login.RequestId, () => new LoginReply { PlayerId = player, SessionToken = Session, SessionExpiresAtMs = TimeMs + 86_400_000 });
                case "/IPlayerService/GetState":
                    return MessagePackSerializer.Serialize(new GetStateReply { PlayerId = Playing, PlayerRank = Rank, ServerTimeMs = TimeMs });
                case "/IDailyService/Open":
                    return Once(MessagePackSerializer.Deserialize<OpenDailyRequest>(bytes).RequestId, () => new DailyReply { Daily = Daily() });
                case "/IPrivacyService/GetPrivacy": // somebody who has answered long ago. A test with Read brings another
                    return MessagePackSerializer.Serialize(new PrivacyInfo { NowMs = TimeMs, AgeAnswered = true, Band = PlayerAgeBand.Adult });
                case "/IAutoSettingsService/GetAutoSettings": // somebody who saved nothing: every page with Battle asks. FakeAutos brings one who did
                    return MessagePackSerializer.Serialize(new GetAutoSettingsReply { Units = MessagePackSerializer.Deserialize<GetAutoSettingsRequest>(bytes).UnitIds.Select(id => new UnitAutoSettings { UnitId = id, Seen = "none" }).ToArray() });
                default:
                    lock (Unanswered) Unanswered.Add(call);
                    throw No(StatusCode.Unimplemented, "Method is unimplemented.");
            }
        }

        private byte[] Once<T>(Guid id, Func<T> change)
        {
            if (_answers.TryGetValue(id, out var first)) return first;
            Changes++;
            return _answers[id] = MessagePackSerializer.Serialize(change());
        }

        private static RpcException No(StatusCode status, string detail) => new RpcException(new Status(status, detail));

        public override TResponse BlockingUnaryCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();

        public override AsyncServerStreamingCall<TResponse> AsyncServerStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request) => throw new NotSupportedException();

        public override AsyncClientStreamingCall<TRequest, TResponse> AsyncClientStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();

        public override AsyncDuplexStreamingCall<TRequest, TResponse> AsyncDuplexStreamingCall<TRequest, TResponse>(Method<TRequest, TResponse> method, string? host, CallOptions options) => throw new NotSupportedException();
    }

    /// <summary>A phone's secure storage in memory. Say what it answers, and see what was asked of it.</summary>
    public sealed class FakeSecretStore : ISecretStore
    {
        public byte[]? Secret { get; set; }

        /// <summary>Instead of the secret, for example while the phone is locked.</summary>
        public SecretState? Trouble { get; set; }

        public string? SaveProblem { get; set; }

        /// <summary>It says that it saved, and did not.</summary>
        public bool Forgets { get; set; }

        public List<bool> Saves { get; } = new List<bool>();

        /// <summary>After each answer: what the phone says next can be something else.</summary>
        public Action? WasRead { get; set; }

        /// <summary>What could not be read and was kept under a name of its own. Null in it: nothing was there.</summary>
        public List<byte[]?> Unreadable { get; } = new List<byte[]?>();

        public string? SetAsideProblem { get; set; }

        public string? SetAsideUnreadable()
        {
            if (SetAsideProblem != null) return SetAsideProblem;
            Unreadable.Add(Secret);
            (Secret, Trouble) = (null, null);
            return null;
        }

        public SecretRead Read()
        {
            var said = Trouble != null ? new SecretRead(Trouble.Value, null, "test")
                : Secret != null ? SecretRead.Found(Secret)
                : new SecretRead(SecretState.None);
            WasRead?.Invoke();
            return said;
        }

        public string? Save(byte[] secret, bool replace)
        {
            Saves.Add(replace);
            if (SaveProblem != null) return SaveProblem;
            if (Secret != null && !replace) return "there is one already";
            if (Forgets) return null;
            Secret = secret;
            Trouble = null;
            return null;
        }
    }
}
