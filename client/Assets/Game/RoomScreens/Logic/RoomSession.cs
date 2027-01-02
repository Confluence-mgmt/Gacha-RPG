using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Net;
using Game.Sim;
using Grpc.Core;
using RoomHubOf = System.Func<Game.Net.GameConnection, Game.Contracts.IRoomHubReceiver, System.Threading.Tasks.Task<Game.Net.Live<Game.Contracts.IRoomHub>>>;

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

        /// <summary>
        /// While a fight runs the server speaks several times a second. Silent for so long, it stands still, whatever the line says. In a lobby silence says nothing.
        /// </summary>
        public static readonly float SilentMs = (float)NetTimes.OneTry.TotalMilliseconds;

        /// <summary>One picture counts for no more: while a scene loads nobody looks what has come.</summary>
        private const float MostOfOnePicture = 500;

        private const int KeepsPhrases = 60;

        private readonly GameConnection _server;
        private readonly object _gate = new object();
        private readonly List<Action> _heard = new List<Action>();
        private readonly List<Said> _said = new List<Said>();
        private Ear? _ear;
        private Live<IRoomHub>? _hub;
        private string _config = "";
        private Guid _player;
        private Task<RoomAnswer?>? _sit;
        private bool _tries, _ended, _faultTold;
        private Exception? _fault;
        private int _tried;
        private float _wait, _silent;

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

        /// <summary>In which tick the fight of Result ended: the server tells all of it first. 0: this phone did not hear it. It stays when the room goes on and forgets the fight.</summary>
        public int EndTick { get; private set; }

        /// <summary>It comes after Result.</summary>
        public RoomReward? Reward { get; private set; }

        /// <summary>The newest last.</summary>
        public IReadOnlyList<Said> Phrases => _said;

        /// <summary>The server has let him in, or found him sitting there. What the room looks like may still be on its way.</summary>
        public bool Sits { get; private set; }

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
            _player = (await _server.Service<IPlayerService>().GetState()).PlayerId;
            await Goodbye.BeforeAsync(_server); // else he would be led back into the room that he wanted to leave
            if (_ended) return false; // it would take the line from whoever came after this one
            try
            {
                var answer = await EnterAsync();
                if (answer == null) return false;
                if (answer.Refused == null) return true;
                if (answer.Refused == RoomsErrorCodes.NoRoom || answer.Refused == RoomsErrorCodes.Left) return false;
                throw new RpcException(new Status(StatusCode.FailedPrecondition, answer.Refused));
            }
            catch (Exception)
            {
                Hear(); // it may have said why, and then hung up
                var why = Closed;
                Drop();
                if (why != null) throw new RpcException(new Status(StatusCode.FailedPrecondition, why));
                throw;
            }
        }

        public Task<RoomAnswer?> CreateAsync(string raid, RoomKind kind) =>
            SitAsync(hub => hub.Create(new CreateRoomRequest { RequestId = Guid.NewGuid(), Version = RoomsVersion.Current, ConfigHash = _config, SimVersion = SimInfo.Version, Raid = raid, Kind = kind }));

        public Task<RoomAnswer?> JoinAsync(string code) => SitAsync(hub => hub.Join(Way(code, null)));
        public Task<RoomAnswer?> JoinAsync(Guid friend) => SitAsync(hub => hub.Join(Way("", friend)));
        public Task<RoomAnswer?> ReadyAsync(bool ready) => AskAsync(hub => hub.SetReady(new SetReadyRequest { RequestId = Guid.NewGuid(), Ready = ready, Seen = Room?.Version ?? 0 }));
        public Task<RoomAnswer?> ChooseAsync(long[] units) => AskAsync(hub => hub.ChooseUnits(new ChooseRoomUnitsRequest { RequestId = Guid.NewGuid(), Units = units }));
        public Task<RoomAnswer?> RemoveAsync(int seat) => AskAsync(hub => hub.Remove(new RemoveFromRoomRequest { RequestId = Guid.NewGuid(), Seat = seat }));
        public Task<RoomAnswer?> SayAsync(int phrase) => AskAsync(hub => hub.Say(new SayInRoomRequest { RequestId = Guid.NewGuid(), Phrase = phrase }));
        public Task<RoomAnswer?> AgainAsync() => AskAsync(hub => hub.PlayAgain(new RoomRequest { RequestId = Guid.NewGuid() }));

        /// <summary>One tap in the fight, with the tick that is on the screen. The same id when it is sent again: it counts once. Null: the line broke, and nobody knows.</summary>
        public Task<RoomAnswer?> TapAsync(Guid id, BattleInput tap, int seen)
        {
            var unit = Array.FindIndex(Fight?.Info.Units ?? Array.Empty<BattleUnit>(), u => u.PlayerSlot == tap.PlayerSlot && u.UnitSlot == tap.UnitSlot);
            if (unit < 0) throw new ArgumentException("nobody of this fight", nameof(tap));
            return AskAsync(hub => hub.Tap(new RoomTapRequest { RequestId = id, SeenTick = seen, Unit = unit, Action = (int)tap.Action, Target = tap.TargetSlot }));
        }

        private Task<RoomAnswer?> SitAsync(Func<IRoomHub, Task<RoomAnswer>> ask)
        {
            var sit = SitDownAsync(ask);
            if (!sit.IsCompleted || !sit.IsCompletedSuccessfully || sit.Result == null) _sit = sit; // not answered: perhaps he sits there all the same
            return sit;
        }

        private async Task<RoomAnswer?> SitDownAsync(Func<IRoomHub, Task<RoomAnswer>> ask)
        {
            var hub = _hub;
            var answer = await AskAsync(ask);
            if (answer != null && hub == _hub && !_ended) (Sits, _sit) = (answer.Refused == null, null);
            return answer;
        }

        /// <summary>
        /// For good, on purpose. A line can be dead long before the phone knows it, so there is a Goodbye from the beginning: it says it
        /// anew when this line does not answer. Also when a way into a room is not answered yet: perhaps he sits there already.
        /// </summary>
        /// <param name="gives">False: only the line ends. The seat is held for a while.</param>
        public async Task LeaveAsync(bool gives = true)
        {
            var hub = _hub;
            if (_ended) return;
            _ended = true; // what the server still says is not for this room any more
            if (gives && Line != RoomLine.Closed && (Sits || _sit != null)) await Goodbye.Say(_server, _player, _config, Room?.Code, SayAsync(hub));
            else if (hub != null) await EndAsync(hub);
        }

        /// <summary>That he leaves, on the line that he has. False: nobody knows whether it arrived.</summary>
        private async Task<bool> SayAsync(Live<IRoomHub>? hub)
        {
            try
            {
                if (!Sits && _sit is { } sit)
                {
                    if (!(await sit is { } answer)) return false;
                    if (answer.Refused != null) return true;
                }
                if (hub == null || Line != RoomLine.Open) return false;
                return !NotNow(await hub.AskAsync(room => room.Leave(new RoomRequest { RequestId = Guid.NewGuid() })));
            }
            catch (Exception e) when (IsLine(e)) { return false; }
            finally
            {
                if (hub != null) await EndAsync(hub);
            }
        }

        /// <summary>The server is in trouble, and did not even look at it.</summary>
        internal static bool NotNow(RoomAnswer answer) => answer.Refused == ErrorCodes.TryAgain || answer.Refused == ErrorCodes.TooManyRequests;

        /// <summary>The app shows something else for a while. The seat is held, and the next Tick goes back to it.</summary>
        public void HangUp()
        {
            if (_ended || Line == RoomLine.Closed || Line == RoomLine.None) return;
            Drop(); // also a way back that is under way: what comes of it is not heard any more
            if (Room == null && !Sits) Line = RoomLine.None;
            else (Line, _wait, _tried) = (RoomLine.Lost, Pauses[0], 0);
        }

        /// <summary>A fault of our own on the way back, once: it has to be reported, and nobody waits for that work.</summary>
        public Exception? TakeFault()
        {
            var fault = _fault;
            _fault = null;
            return fault;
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
            var fresh = Hear();
            if (StartsInMs > 0) StartsInMs = Math.Max(0, StartsInMs - milliseconds);
            foreach (var said in _said)
            {
                fresh |= said.Age < Said.ShownMs && said.Age + milliseconds >= Said.ShownMs;
                said.Age += milliseconds;
            }
            _silent = fresh || Line != RoomLine.Open || Room?.Stage != RoomStage.Fighting || Result is { } over && over.Fight == Fight?.Info.Fight ? 0 : _silent + Math.Min(milliseconds, MostOfOnePicture);
            if (_silent >= SilentMs)
            {
                _silent = 0;
                Broke();
                return true;
            }
            if (Line != RoomLine.Lost || _tries) return fresh;
            _wait -= milliseconds;
            if (_wait > 0) return fresh;
            _ = BackAsync();
            return true;
        }

        /// <summary>What came in since the last time counts now. True: something did.</summary>
        private bool Hear()
        {
            Action[] heard;
            lock (_gate)
            {
                heard = _heard.ToArray();
                _heard.Clear();
            }
            foreach (var one in heard) one();
            return heard.Length > 0;
        }

        /// <summary>One answer of the server, or null: the line broke, and nobody knows. What the room says after the way back shows it.</summary>
        private async Task<RoomAnswer?> AskAsync(Func<IRoomHub, Task<RoomAnswer>> ask)
        {
            if (!(_hub is { } hub) || Line != RoomLine.Open) return null;
            try { return await hub.AskAsync(ask); }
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
                if (answer == null || _ended || answer.Refused == null) return;
                if (Room == null && Line == RoomLine.Open) return; // he was in none yet, only connected
                if (NotNow(answer)) Broke();
                else Close(answer.Refused);
            }
            catch (RpcException e)
            {
                if (_ended) return;
                if (ServerFaults.Of(e) == ServerFault.UpdateNeeded) Close(RoomsErrorCodes.WrongVersion);
                else Broke();
            }
            catch (Exception e)
            {
                if (_ended) return;
                if (!IsLine(e) && !_faultTold) (_fault, _faultTold) = (e, true);
                Broke(); // also after a fault of ours: without a pause it would try with every picture
            }
            finally { _tries = false; }
        }

        /// <summary>A new connection, and with it to the seat that the player has, if he has one. Null: it was given up meanwhile.</summary>
        private async Task<RoomAnswer?> EnterAsync()
        {
            Drop();
            var ear = new Ear(this);
            _ear = ear;
            Live<IRoomHub> hub;
            try { hub = await Connect(_server, ear); }
            catch (Exception) when (_ended || ear != _ear) { return null; }
            if (_ended || ear != _ear)
            {
                await EndAsync(hub);
                return null;
            }
            _hub = hub;
            Watch(hub, ear);
            RoomAnswer answer;
            try { answer = await hub.AskAsync(room => room.Join(Way("", null))); }
            catch (Exception) when (_ended || ear != _ear) { return null; }
            if (_ended || ear != _ear) return null;
            (Sits, _sit) = (answer.Refused == null, null);
            if (Sits || Room == null && answer.Refused == RoomsErrorCodes.NoRoom || Room == null && answer.Refused == RoomsErrorCodes.Left) (Line, _tried) = (RoomLine.Open, 0);
            return answer;
        }

        private JoinRoomRequest Way(string code, Guid? friend) =>
            Way(_config, code, friend);

        internal static JoinRoomRequest Way(string config, string code, Guid? friend) =>
            new JoinRoomRequest { RequestId = Guid.NewGuid(), Version = RoomsVersion.Current, ConfigHash = config, SimVersion = SimInfo.Version, Code = code, Friend = friend };

        private async void Watch(Live<IRoomHub> hub, Ear ear)
        {
            try { await hub.GoneAsync(); }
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
            (Line, Closed, Sits) = (RoomLine.Closed, code, false);
        }

        private void Drop()
        {
            var hub = _hub;
            (_hub, _ear) = (null, null);
            if (hub != null) _ = EndAsync(hub);
        }

        internal static async Task EndAsync(Live<IRoomHub> hub)
        {
            try { await hub.EndAsync(); }
            catch (Exception e) when (IsLine(e)) { }
        }

        /// <summary>All that a broken or ended connection throws, whichever half of it finds out first.</summary>
        internal static bool IsLine(Exception e) => e is RpcException || e is OperationCanceledException || e is ObjectDisposedException || e is InvalidOperationException || e is System.IO.IOException;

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
            Sits = true;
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
            public void OnResult(RoomResult result) => _of.Hear(this, () => (_of.Result, _of.EndTick) = (result, _of.Fight is { } fight && fight.Info.Fight == result.Fight ? fight.Tick : 0));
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
        private readonly object _gate = new object();
        private readonly List<RoomInput> _inputs;

        public RoomFight(RoomFightInfo info)
        {
            Info = info;
            Tick = info.Tick;
            _inputs = info.Inputs.ToList();
        }

        public RoomFightInfo Info { get; }
        public int Tick { get; private set; }

        /// <summary>All so far, by their ticks. For the thread that calls RoomSession.Tick.</summary>
        public IReadOnlyList<RoomInput> Inputs => _inputs;

        /// <summary>The newest tick with its hash, if that is known, and each input from the given place on. From any thread: a tick never comes without its inputs.</summary>
        public (int Tick, (int Tick, ulong Hash)? Hash) Read(int from, Action<RoomInput> each)
        {
            lock (_gate)
            {
                for (var i = from; i < _inputs.Count; i++) each(_inputs[i]);
                return (Tick, Hash);
            }
        }

        /// <summary>The newest one that came: StateHash after that tick.</summary>
        public (int Tick, ulong Hash)? Hash { get; private set; }

        internal void Go(RoomSteps steps)
        {
            lock (_gate)
            {
                Tick = steps.Tick;
                _inputs.AddRange(steps.Inputs);
                if (steps.Hash is { } hash) Hash = (steps.Tick, hash);
            }
        }
    }
}
