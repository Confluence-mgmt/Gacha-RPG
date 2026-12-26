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
    /// the generated clients and the real messages. It remembers request ids as the real server does.
    /// </summary>
    public sealed class FakeServer : CallInvoker
    {
        private readonly Dictionary<Guid, byte[]> _answers = new Dictionary<Guid, byte[]>();
        private readonly Dictionary<string, Guid> _players = new Dictionary<string, Guid>();

        /// <summary>Every call that arrived, also those whose answer was lost.</summary>
        public List<(string Call, byte[] Bytes, string? Token)> Arrived { get; } = new List<(string, byte[], string?)>();

        /// <summary>What goes wrong with the next calls, one each. After them all is well.</summary>
        public Queue<Accident> Accidents { get; } = new Queue<Accident>();

        /// <summary>No network at all, until it is false again.</summary>
        public bool Offline { get; set; }

        /// <summary>For each call, how long the app was ready to wait for this one try.</summary>
        public List<TimeSpan> Limits { get; } = new List<TimeSpan>();

        /// <summary>Where a test moves its clock on, by the time that the silence took.</summary>
        public Action<TimeSpan>? Silent { get; set; }

        public string Session { get; private set; } = "";

        public int Rank { get; set; } = 7;

        public long TimeMs { get; set; } = 1_798_210_983_000; // 2026-12-25 15:03:03 UTC

        /// <summary>How often a change really happened.</summary>
        public int Changes { get; private set; }

        public int Players => _players.Count;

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

        public string[] Calls => Arrived.Select(a => a.Call.Split('/')[2]).ToArray();

        public GameConnection Connect(WaitingRequests waiting, Func<long>? nowMs = null, Func<TimeSpan>? clock = null) =>
            new GameConnection(this, waiting, nowMs ?? (() => TimeMs), (_, stop) => stop.IsCancellationRequested ? Task.FromCanceled(stop) : Task.CompletedTask, clock);

        public void EndSession() => Session = "";

        public override AsyncUnaryCall<TResponse> AsyncUnaryCall<TRequest, TResponse>(
            Method<TRequest, TResponse> method, string? host, CallOptions options, TRequest request)
        {
            var answer = AnswerAsync(method.FullName, (byte[])(object)request, options);
            return new AsyncUnaryCall<TResponse>((Task<TResponse>)(object)answer, Task.FromResult(new Metadata()), () => Status.DefaultSuccess, () => new Metadata(), () => { });
        }

        private async Task<byte[]> AnswerAsync(string call, byte[] bytes, CallOptions options)
        {
            await Task.Yield();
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
            if (call != GameConnection.LoginCall && (Session == "" || token != "Bearer " + Session)) throw No(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn);
            var answer = Answer(call, bytes);
            if (accident == Accident.LostAnswer) throw No(StatusCode.Unavailable, "The HTTP/2 server closed the connection.");
            return answer;
        }

        private byte[] Answer(string call, byte[] bytes)
        {
            switch (call)
            {
                case GameConnection.LoginCall:
                    var login = MessagePackSerializer.Deserialize<LoginRequest>(bytes);
                    var secret = Convert.ToBase64String(login.DeviceSecret);
                    if (!_players.TryGetValue(secret, out var player)) _players.Add(secret, player = Guid.NewGuid());
                    Session = "token-" + login.RequestId;
                    return Once(login.RequestId, () => new LoginReply { PlayerId = player, SessionToken = Session, SessionExpiresAtMs = TimeMs + 86_400_000 });
                case "/IPlayerService/GetState":
                    return MessagePackSerializer.Serialize(new GetStateReply { PlayerId = _players.Values.Last(), PlayerRank = Rank, ServerTimeMs = TimeMs });
                case "/IDailyService/Open":
                    return Once(MessagePackSerializer.Deserialize<OpenDailyRequest>(bytes).RequestId, () => new DailyReply { Daily = new DailyInfo { ServerTimeMs = TimeMs } });
                default: throw No(StatusCode.Unimplemented, "Method is unimplemented.");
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

        public SecretRead Read() =>
            Trouble != null ? new SecretRead(Trouble.Value, null, "test")
            : Secret != null ? SecretRead.Found(Secret)
            : new SecretRead(SecretState.None);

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
