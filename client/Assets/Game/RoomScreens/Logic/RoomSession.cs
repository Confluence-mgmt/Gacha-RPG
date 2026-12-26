using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;
using Grpc.Core;
using RoomHubOf = System.Func<Game.Net.GameConnection, Game.Contracts.IRoomHubReceiver, System.Threading.Tasks.Task<Game.Contracts.IRoomHub>>;

namespace Game.RoomScreens
{
    /// <summary>How the live connection stands.</summary>
    public enum RoomLine
    {
        /// <summary>None yet.</summary>
        None,
        Open,

        /// <summary>It broke, and the phone tries by itself to get back to its seat.</summary>
        Lost,

        /// <summary>The player is in no room any more: RoomSession.Closed says why.</summary>
        Closed,
    }

    /// <summary>
    /// The player in a room, as long as he is in it: the live connection, all that the server has said about the room, and the way
    /// back after the line broke. It decides nothing. What the server says comes in on any thread and counts from the next Tick on.
    /// No screen in it: the view of the fight can go on with the same one.
    /// </summary>
    public sealed class RoomSession
    {
        /// <summary>The first is right after the line broke, and the last one again and again.</summary>
        public static readonly float[] Pauses = { 300, 1000, 2000, 4000, 8000 };

        private const int KeepsPhrases = 60;

        private readonly GameConnection _server;
        private readonly object _gate = new object();
        private readonly List<Action> _heard = new List<Action>();
        private readonly List<Said> _said = new List<Said>();
        private Ear? _ear;
        private IRoomHub? _hub;
        private string _config = "";
        private bool _tries, _ended;
        private int _tried;
        private float _wait;

        public RoomSession(GameConnection server) => _server = server;

        /// <summary>The way to the server. A test puts its own room here.</summary>
        public static RoomHubOf Connect { get; set; } = (server, receiver) => server.ConnectAsync<IRoomHub, IRoomHubReceiver>(receiver);

        public RoomLine Line { get; private set; }

        /// <summary>Null: in none, or it has not said yet how it is.</summary>
        public RoomInfo? Room { get; private set; }

        /// <summary>While the countdown runs.</summary>
        public float StartsInMs { get; private set; }

        /// <summary>While Line is Closed: a code of RoomsErrorCodes, or not_logged_in.</summary>
        public string? Closed { get; private set; }

        /// <summary>All of the running fight that the server has told, for whoever shows it. Null: none since the lobby.</summary>
        public RoomFight? Fight { get; private set; }

        public RoomResult? Result { get; private set; }

        /// <summary>It comes after Result.</summary>
        public RoomReward? Reward { get; private set; }

        /// <summary>The newest last.</summary>
        public IReadOnlyList<Said> Phrases => _said;

        public RoomSeat? You => Room?.Seats.FirstOrDefault(s => s.Number == Room.You);
        public bool IsHost => Room != null && Room.Host == Room.You;

        /// <summary>
        /// Connects, and asks whether the player still sits in a room: then he is back in it. False: he is in none, and can open or
        /// join one. No answer at all comes out as RpcException.
        /// </summary>
        public async Task<bool> OpenAsync()
        {
            var version = await _server.Service<IPlayerService>().GetConfigVersion();
            _config = version.ContentHash;
            var answer = await EnterAsync();
            if (_ended) return false;
            if (answer.Refused == null) return true;
            if (answer.Refused != RoomsErrorCodes.NoRoom && answer.Refused != RoomsErrorCodes.Left) throw new RpcException(new Status(StatusCode.FailedPrecondition, answer.Refused));
            return false;
        }

        public Task<RoomAnswer?> CreateAsync(string raid, RoomKind kind) =>
            AskAsync(hub => hub.Create(new CreateRoomRequest { RequestId = Guid.NewGuid(), Version = RoomsVersion.Current, ConfigHash = _config, Raid = raid, Kind = kind }));

        public Task<RoomAnswer?> JoinAsync(string code) => AskAsync(hub => hub.Join(Way(code, null)));
        public Task<RoomAnswer?> JoinAsync(Guid friend) => AskAsync(hub => hub.Join(Way("", friend)));
        public Task<RoomAnswer?> ReadyAsync(bool ready) => AskAsync(hub => hub.SetReady(new SetReadyRequest { RequestId = Guid.NewGuid(), Ready = ready, Seen = Room?.Version ?? 0 }));
        public Task<RoomAnswer?> ChooseAsync(long[] units) => AskAsync(hub => hub.ChooseUnits(new ChooseRoomUnitsRequest { RequestId = Guid.NewGuid(), Units = units }));
        public Task<RoomAnswer?> RemoveAsync(int seat) => AskAsync(hub => hub.Remove(new RemoveFromRoomRequest { RequestId = Guid.NewGuid(), Seat = seat }));
        public Task<RoomAnswer?> SayAsync(int phrase) => AskAsync(hub => hub.Say(new SayInRoomRequest { RequestId = Guid.NewGuid(), Phrase = phrase }));
        public Task<RoomAnswer?> AgainAsync() => AskAsync(hub => hub.PlayAgain(new RoomRequest { RequestId = Guid.NewGuid() }));

        /// <summary>For good, on purpose. Without a line the server gives the seat away by itself after a minute.</summary>
        /// <param name="gives">False: only the line ends. The seat is held for a while.</param>
        public async Task LeaveAsync(bool gives = true)
        {
            var hub = _hub;
            if (_ended) return;
            _ended = true; // what the server still says is not for this room any more
            if (hub == null) return;
            try
            {
                if (gives && Line == RoomLine.Open && Room != null) await hub.Leave(new RoomRequest { RequestId = Guid.NewGuid() });
            }
            catch (Exception e) when (IsLine(e)) { }
            await EndAsync(hub);
        }

        /// <summary>The app shows something else for a while. The seat is held, and the next Tick goes back to it.</summary>
        public void HangUp()
        {
            if (_ended || Line != RoomLine.Open) return;
            if (Room != null) Broke();
            else
            {
                Drop();
                Line = RoomLine.None;
            }
        }

        /// <summary>"Try now", and after another phone took the seat, "Go on here".</summary>
        public void TryNow()
        {
            if (_ended || Line == RoomLine.Open) return;
            (Line, Closed, _wait, _tried) = (RoomLine.Lost, null, 0, 0);
        }

        /// <summary>With every picture. True: something is new.</summary>
        public bool Tick(float milliseconds)
        {
            if (_ended) return false;
            Action[] heard;
            lock (_gate)
            {
                heard = _heard.ToArray();
                _heard.Clear();
            }
            foreach (var one in heard) one();
            if (StartsInMs > 0) StartsInMs = Math.Max(0, StartsInMs - milliseconds);
            var fresh = heard.Length > 0;
            foreach (var said in _said)
            {
                fresh |= said.Age < Said.ShownMs && said.Age + milliseconds >= Said.ShownMs;
                said.Age += milliseconds;
            }
            if (Line != RoomLine.Lost || _tries) return fresh;
            _wait -= milliseconds;
            if (_wait > 0) return fresh;
            _ = BackAsync();
            return true;
        }

        /// <summary>One answer of the server, or null: the line broke, and nobody knows. What the room says after the way back shows it.</summary>
        private async Task<RoomAnswer?> AskAsync(Func<IRoomHub, Task<RoomAnswer>> ask)
        {
            if (!(_hub is { } hub) || Line != RoomLine.Open) return null;
            try { return await ask(hub); }
            catch (RpcException e) when (ServerFaults.CodeOf(e) is { } code)
            {
                return new RoomAnswer { Refused = code }; // the line is well, only this one did not work
            }
            catch (Exception e) when (IsLine(e))
            {
                if (hub == _hub && !_ended) Broke();
                return null;
            }
        }

        private async Task BackAsync()
        {
            _tries = true;
            try
            {
                var answer = await EnterAsync();
                if (_ended || answer.Refused == null) return;
                if (answer.Refused == RoomsErrorCodes.NoRoom && Room == null) return; // he was in none yet, only connected
                if (answer.Refused == ErrorCodes.TryAgain || answer.Refused == ErrorCodes.TooManyRequests) Broke();
                else Close(answer.Refused);
            }
            catch (RpcException e)
            {
                if (_ended) return;
                if (ServerFaults.Of(e) == ServerFault.UpdateNeeded) Close(RoomsErrorCodes.WrongVersion);
                else Broke();
            }
            catch (Exception e) when (IsLine(e)) { Broke(); }
            finally { _tries = false; }
        }

        /// <summary>A new connection, and with it to the seat that the player has, if he has one.</summary>
        private async Task<RoomAnswer> EnterAsync()
        {
            Drop();
            var ear = new Ear(this);
            _ear = ear;
            var hub = await Connect(_server, ear);
            if (_ended || ear != _ear)
            {
                await EndAsync(hub);
                return new RoomAnswer();
            }
            _hub = hub;
            Watch(hub, ear);
            var answer = await hub.Join(Way("", null));
            if (_ended || ear != _ear) return answer;
            if (answer.Refused == null || Room == null) (Line, _tried) = (RoomLine.Open, 0);
            return answer;
        }

        private JoinRoomRequest Way(string code, Guid? friend) =>
            new JoinRoomRequest { RequestId = Guid.NewGuid(), Version = RoomsVersion.Current, ConfigHash = _config, Code = code, Friend = friend };

        private async void Watch(IRoomHub hub, Ear ear)
        {
            try { await hub.WaitForDisconnect(); }
            catch (Exception) { } // it says in many ways that the line is gone
            Hear(ear, () =>
            {
                if (Line == RoomLine.Open) Broke();
            });
        }

        private void Broke()
        {
            Drop();
            _wait = Pauses[Math.Min(_tried++, Pauses.Length - 1)];
            Line = RoomLine.Lost;
        }

        private void Close(string code)
        {
            Drop();
            (Line, Closed) = (RoomLine.Closed, code);
        }

        private void Drop()
        {
            var hub = _hub;
            (_hub, _ear) = (null, null);
            if (hub != null) _ = EndAsync(hub);
        }

        private static async Task EndAsync(IRoomHub hub)
        {
            try { await hub.DisposeAsync(); }
            catch (Exception e) when (IsLine(e)) { }
        }

        /// <summary>All that a broken or ended connection throws, whichever half of it finds out first.</summary>
        private static bool IsLine(Exception e) => e is RpcException || e is OperationCanceledException || e is ObjectDisposedException || e is InvalidOperationException || e is System.IO.IOException;

        private void Hear(Ear from, Action what)
        {
            lock (_gate)
                _heard.Add(() =>
                {
                    if (from == _ear && !_ended) what();
                });
        }

        private void Take(RoomInfo room)
        {
            var before = Room;
            if (before != null && before.Code == room.Code && room.Version < before.Version) return;
            Room = room;
            StartsInMs = room.Stage == RoomStage.Countdown ? room.StartsInMs : 0;
            if (room.Stage != RoomStage.Fighting && room.Stage != RoomStage.Results) Fight = null;
            if (room.Stage == RoomStage.Starting) (Result, Reward) = (null, null); // whoever was slow still sees how the last one ended
        }

        /// <summary>What one connection hears. A late word of an old one is not for this room any more.</summary>
        private sealed class Ear : IRoomHubReceiver
        {
            private readonly RoomSession _of;

            public Ear(RoomSession of) => _of = of;

            public void OnRoom(RoomInfo room) => _of.Hear(this, () => _of.Take(room));

            public void OnFight(RoomFightInfo fight) => _of.Hear(this, () =>
            {
                _of.Fight = new RoomFight(fight);
                if (_of.Result?.Fight != fight.Fight) (_of.Result, _of.Reward) = (null, null);
            });

            public void OnSteps(RoomSteps steps) => _of.Hear(this, () => _of.Fight?.Go(steps));
            public void OnResult(RoomResult result) => _of.Hear(this, () => _of.Result = result);
            public void OnReward(RoomReward reward) => _of.Hear(this, () => _of.Reward = reward);

            public void OnPhrase(RoomPhrase phrase) => _of.Hear(this, () =>
            {
                _of._said.Add(new Said(phrase.Seat, phrase.Phrase));
                if (_of._said.Count > KeepsPhrases) _of._said.RemoveAt(0);
            });

            public void OnClosed(RoomClosed closed) => _of.Hear(this, () => _of.Close(closed.Code));
        }
    }

    /// <summary>A sticker or a quick word of somebody in the room.</summary>
    public sealed class Said
    {
        /// <summary>So long it stands at its player (docs/DESIGN_ADDON.md 6.6). Then only the log has it.</summary>
        public const float ShownMs = 2000;

        public Said(int seat, int phrase) => (Seat, Phrase) = (seat, phrase);

        public int Seat { get; }
        public int Phrase { get; }
        public float Age { get; internal set; }
    }

    /// <summary>
    /// The fight as the server plays it. Whoever shows it makes the battle from Info, plays Inputs in their ticks and never goes
    /// beyond Tick. It is all here from the beginning, also after the line broke.
    /// </summary>
    public sealed class RoomFight
    {
        private readonly List<RoomInput> _inputs;

        public RoomFight(RoomFightInfo info)
        {
            Info = info;
            Tick = info.Tick;
            _inputs = info.Inputs.ToList();
        }

        public RoomFightInfo Info { get; }
        public int Tick { get; private set; }
        public IReadOnlyList<RoomInput> Inputs => _inputs;

        /// <summary>The newest one that came: StateHash after that tick.</summary>
        public (int Tick, ulong Hash)? Hash { get; private set; }

        internal void Go(RoomSteps steps)
        {
            Tick = steps.Tick;
            _inputs.AddRange(steps.Inputs);
            if (steps.Hash is { } hash) Hash = (steps.Tick, hash);
        }
    }
}
