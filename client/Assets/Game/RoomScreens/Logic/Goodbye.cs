using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;
using Grpc.Core;

namespace Game.RoomScreens
{
    /// <summary>
    /// The player left a room, and the server has not said that it knows. As long as it does not, his seat waits for him, and the next
    /// door would lead him back into it. This says it as soon as there is a line, and only for this player and that room. It is in
    /// memory alone: after a new start of the app the door does lead him back, and he can leave again.
    /// </summary>
    public sealed class Goodbye : IRoomHubReceiver
    {
        /// <summary>With the last pause again and again: longer than any fight, and then the seat is gone by itself.</summary>
        public const int Most = 90;

        /// <summary>For a room that never said its code: a seat in a lobby is held for about a minute.</summary>
        public const int MostUnknown = 10;

        /// <summary>So long a door waits for an answer on the line that he had. Then it asks on a new one, which is no harm if both arrive.</summary>
        public const float OldLineMs = 1500;

        private const float AnswersWithinMs = 5000;

        private static Goodbye? _open;

        private readonly GameConnection _server;
        private readonly Guid _player;
        private readonly string _config;
        private readonly string? _code;
        private readonly Task<bool> _said;
        private TaskCompletionSource<RoomInfo> _room = new TaskCompletionSource<RoomInfo>();
        private Task? _now;

        private Goodbye(GameConnection server, Guid player, string config, string? code, Task<bool> said) =>
            (_server, _player, _config, _code, _said) = (server, player, config, code, said);

        /// <summary>Time passes. A test has its own.</summary>
        public static Func<float, Task> Pause { get; set; } = milliseconds => Task.Delay((int)milliseconds);

        public static bool IsOpen => _open != null;

        /// <param name="code">Null: he went before the room said it.</param>
        /// <param name="said">Whether the line that he still had brought it there.</param>
        /// <returns>Done with that line, one way or the other.</returns>
        internal static async Task Say(GameConnection server, Guid player, string config, string? code, Task<bool> said)
        {
            var mine = _open = new Goodbye(server, player, config, code, said);
            if (await said) mine.Done();
            else _ = mine.RunAsync();
        }

        /// <summary>Before a new line: there is only one for each player, so these two would take it from each other. No answer comes out as RpcException.</summary>
        internal static async Task BeforeAsync(GameConnection server)
        {
            if (!(_open is { } open)) return;
            try
            {
                if (open._server == server && !(await Task.WhenAny(open._said, Pause(OldLineMs)) == open._said && await open._said)) await open.OnceAsync();
                open.Done();
            }
            catch (Exception e) when (!RoomSession.IsLine(e))
            {
                open.Done(); // a fault of ours is told once, and does not shut the doors for ever
                throw;
            }
        }

        /// <summary>For tests: a new app.</summary>
        public static void Forget() => _open = null;

        private void Done()
        {
            if (_open == this) _open = null;
        }

        private async Task RunAsync()
        {
            for (var tries = 0; tries < (_code == null ? MostUnknown : Most); tries++)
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
            Done();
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
            // Another account on this phone has nothing to do with it.
            if ((await _server.Service<IPlayerService>().GetState()).PlayerId != _player) return;
            _room = new TaskCompletionSource<RoomInfo>();
            var hub = await RoomSession.Connect(_server, this);
            try
            {
                var answer = await hub.AskAsync(line => line.Join(RoomSession.Way(_config, "", null)));
                if (RoomSession.NotNow(answer)) throw NoAnswer();
                if (answer.Refused != null) return; // the seat is gone already
                if (await Task.WhenAny(_room.Task, Pause(AnswersWithinMs)) != _room.Task) throw NoAnswer();
                var room = await _room.Task;
                // Without a code: he had just sat down, so it is still the lobby, or a group of the search that begins as soon as he shows up. A fight is another room, perhaps from another phone.
                if (_code == null ? room.Stage != RoomStage.Lobby && !(room.Stage == RoomStage.Countdown && room.Gathers) : room.Code != _code) return;
                if (RoomSession.NotNow(await hub.AskAsync(line => line.Leave(new RoomRequest { RequestId = Guid.NewGuid() })))) throw NoAnswer();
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
