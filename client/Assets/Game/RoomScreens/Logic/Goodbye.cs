using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;
using Grpc.Core;

namespace Game.RoomScreens
{
    /// <summary>
    /// The player left a room while there was no line, so the server does not know it: his seat waits for him, and the next door would
    /// lead him back into it. This says it as soon as the line is back, and only for that room. It is in memory alone: after a new start
    /// of the app the door does lead him back, and he can leave again.
    /// </summary>
    public sealed class Goodbye : IRoomHubReceiver
    {
        /// <summary>With the last pause again and again: longer than any fight, and then the seat is gone by itself.</summary>
        public const int Most = 90;

        private const float AnswersWithinMs = 5000;

        private static Goodbye? _open;

        private readonly GameConnection _server;
        private readonly string _config, _code;
        private TaskCompletionSource<RoomInfo> _room = new TaskCompletionSource<RoomInfo>();
        private Task? _now;

        private Goodbye(GameConnection server, string config, string code) => (_server, _config, _code) = (server, config, code);

        /// <summary>Time passes. A test has its own.</summary>
        public static Func<float, Task> Pause { get; set; } = milliseconds => Task.Delay((int)milliseconds);

        public static bool IsOpen => _open != null;

        internal static void Say(GameConnection server, string config, string code)
        {
            _open = new Goodbye(server, config, code);
            _ = _open.RunAsync();
        }

        /// <summary>Before a new line: there is only one for each player, so these two would take it from each other. No answer comes out as RpcException.</summary>
        internal static async Task BeforeAsync(GameConnection server)
        {
            if (!(_open is { } open)) return;
            if (open._server == server) await open.OnceAsync();
            if (_open == open) _open = null;
        }

        /// <summary>For tests: a new app.</summary>
        public static void Forget() => _open = null;

        private async Task RunAsync()
        {
            for (var tries = 0; tries < Most; tries++)
            {
                await Pause(RoomSession.Pauses[Math.Min(tries, RoomSession.Pauses.Length - 1)]);
                if (_open != this) return;
                if (_server.IsSignedOut) break;
                try
                {
                    await OnceAsync();
                    break;
                }
                catch (Exception e) when (RoomSession.IsLine(e)) { }
            }
            if (_open == this) _open = null;
        }

        /// <summary>One try at a time, whoever asks.</summary>
        private async Task OnceAsync()
        {
            var mine = _now ??= SayAsync();
            try { await mine; }
            finally { if (_now == mine) _now = null; }
        }

        private async Task SayAsync()
        {
            _room = new TaskCompletionSource<RoomInfo>();
            var hub = await RoomSession.Connect(_server, this);
            try
            {
                var answer = await hub.Join(RoomSession.Way(_config, "", null));
                if (answer.Refused == ErrorCodes.TryAgain || answer.Refused == ErrorCodes.TooManyRequests) throw NoAnswer();
                if (answer.Refused != null) return; // the seat is gone already
                if (await Task.WhenAny(_room.Task, Pause(AnswersWithinMs)) != _room.Task) throw NoAnswer();
                if ((await _room.Task).Code == _code) await hub.Leave(new RoomRequest { RequestId = Guid.NewGuid() });
            }
            finally { await RoomSession.EndAsync(hub); }
        }

        private static RpcException NoAnswer() => new RpcException(new Status(StatusCode.Unavailable, "No answer from the room."));

        public void OnRoom(RoomInfo room) => _room.TrySetResult(room);
        public void OnFight(RoomFightInfo fight) { }
        public void OnSteps(RoomSteps steps) { }
        public void OnResult(RoomResult result) { }
        public void OnReward(RoomReward reward) { }
        public void OnPhrase(RoomPhrase phrase) { }
        public void OnClosed(RoomClosed closed) { }
    }
}
