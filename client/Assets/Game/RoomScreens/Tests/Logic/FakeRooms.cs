using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.Net.Tests;
using Grpc.Core;
using MessagePack;
using GameConfig = Game.Config.GameConfig;

namespace Game.RoomScreens.Tests
{
    /// <summary>
    /// The rooms of the server, as far as screens see them: the rules of server/Game.Server/Rooms/README.md, one phone that is real and
    /// others that a test moves. That the real server says the same is held in client/Dotnet/ServerTests/RealRoomTests.cs.
    /// </summary>
    public sealed class FakeRooms : IDisposable
    {
        private readonly Func<GameConnection, IRoomHubReceiver, Task<Live<IRoomHub>>> _before = RoomSession.Connect;
        private readonly Action<string> _copy = RoomPlaces.Copy;
        private readonly Func<string> _paste = RoomPlaces.Paste;
        private readonly Action<Exception> _report = RoomPlaces.Report;
        private readonly Func<MenuDesk, RoomSession, bool>? _show = RoomPlaces.ShowFight;
        private readonly Func<float, Task> _pause = Goodbye.Pause;
        private readonly Func<TimeSpan, Task> _limit = Hubs.Pause;
        private Line? _line;

        public FakeRooms(FakePlayer player, GameConfig config)
        {
            (Player, Config) = (player, config);
            RoomSession.Connect = (_, receiver) =>
            {
                Connects++;
                if (HoldConnects)
                {
                    var held = new TaskCompletionSource<bool>();
                    _held.Enqueue(held);
                    return LaterAsync(held.Task, receiver);
                }
                return Task.FromResult(Live.Over<IRoomHub, IRoomHubReceiver>(NewLine(receiver)));
            };
            Goodbye.Pause = milliseconds =>
            {
                var pause = new TaskCompletionSource<bool>();
                _pauses.Add((_time + milliseconds, pause));
                return pause.Task;
            };
            Hubs.Pause = time => Goodbye.Pause((float)time.TotalMilliseconds);
            Strangers = new FakeStrangers(this);
            RoomPlaces.ShowFight = null; // the room itself says how the fight goes, until a test shows it
            RoomPlaces.Copy = text => Clipboard = text;
            RoomPlaces.Paste = () => Clipboard;
            player.Server
                .Read("IFriendService/GetFriends", () => Friends)
                .Read("IGuildService/GetGuild", () => new GetGuildReply { Guild = InGuild ? new GuildPage { Rooms = Rooms.Where(r => r.Kind == RoomKind.Guild && r != Mine).Select(r => new GuildRoomInfo { Code = r.Code, Stage = StageOf(r.Raid), Players = r.Seats.Count, MostPlayers = 4 }).ToArray() } : null })
                .Read("IRoomService/GetLastRoomFight", () => new GetLastRoomFightReply { Last = Last })
                .Change<AskFriendRequest, AskFriendReply>("IFriendService/AskFriend", r =>
                {
                    AskedFriends.Add(r.MetId);
                    return new AskFriendReply { Sent = new SentInfo { Id = Guid.NewGuid() } };
                });
        }

        public FakePlayer Player { get; }
        public GameConfig Config { get; }
        public List<FakeRoom> Rooms { get; } = new List<FakeRoom>();

        /// <summary>The one that the player sits in, or is held for him.</summary>
        public FakeRoom? Mine => Rooms.FirstOrDefault(r => r.Seats.Any(s => s.IsPlayer));

        /// <summary>The line for whoever looks for anyone.</summary>
        public FakeStrangers Strangers { get; }

        public string Clipboard { get; set; } = "";

        /// <summary>As in QuestCalls.</summary>
        public int SimVersion { get; set; } = Sim.SimInfo.Version;

        public bool Offline { get; set; }
        public int Connects { get; private set; }
        public bool InGuild { get; set; }
        public GetFriendsReply Friends { get; } = new GetFriendsReply();
        public LastRoomFight? Last { get; set; }
        public List<Guid> AskedFriends { get; } = new List<Guid>();

        /// <summary>Every request that came, by its name.</summary>
        public List<string> Calls { get; } = new List<string>();

        /// <summary>The next request gets this for an answer and does nothing.</summary>
        public RoomAnswer? No { get; set; }

        /// <summary>The next request is done, and then the line breaks before its answer.</summary>
        public bool LoseAnswer { get; set; }

        public bool IsConnected => _line != null;

        public string StageOf(string raid) => Config.Tables.RaidTable.FindById(raid).Stage;

        /// <summary>A line needs until LetConnect.</summary>
        public bool HoldConnects { get; set; }

        /// <summary>Requests are done, and their answers need until LetCome. When the line breaks before, they never come.</summary>
        public bool HoldAnswers { get; set; }

        /// <summary>Requests, except coming back, are on their way until LetArrive. Nothing of them is done before.</summary>
        public bool HoldRequests { get; set; }

        private readonly List<Action> _under = new List<Action>();

        public void LetArrive()
        {
            HoldRequests = false;
            var all = _under.ToArray();
            _under.Clear();
            foreach (var one in all) one();
        }

        /// <summary>This happens instead of a line.</summary>
        public Exception? Fault { get; set; }

        /// <summary>What the way back gets for an answer, every time.</summary>
        public string? BackSays { get; set; }

        /// <summary>What the next "Leave" gets for an answer. It does nothing.</summary>
        public string? LeaveSays { get; set; }

        /// <summary>The next line: the server says this and hangs up at once.</summary>
        public string? HangsUpWith { get; set; }

        /// <summary>The next team does not arrive: the line breaks before.</summary>
        public bool LosesTeam { get; set; }

        /// <summary>The next request, except coming back, ends like this and does nothing. The line itself does not break.</summary>
        public Exception? Throws { get; set; }

        /// <summary>The line is dead, and nobody knows it: what goes over it arrives nowhere and has no answer. A new one works.</summary>
        public void Freeze() => _line!.IsDead = true;

        /// <summary>Every line is alive, and a new one too, but the server answers nothing and says nothing: a part of it stands still.</summary>
        public bool IsMute { get; set; }

        /// <summary>What the player had seen, with his last "ready".</summary>
        public int Seen { get; private set; }

        /// <summary>The phone, as its newest connection hears it.</summary>
        public IRoomHubReceiver Phone => _line!.Phone;

        private readonly Queue<TaskCompletionSource<bool>> _held = new Queue<TaskCompletionSource<bool>>();
        private readonly List<(Action Come, Action Break)> _answers = new List<(Action, Action)>();
        private readonly List<(float At, TaskCompletionSource<bool> Pause)> _pauses = new List<(float, TaskCompletionSource<bool>)>();
        private float _time;

        public void LetConnect()
        {
            while (_held.Count > 0) _held.Dequeue().SetResult(true);
        }

        public void LetCome()
        {
            HoldAnswers = false;
            var all = _answers.ToArray();
            _answers.Clear();
            foreach (var (come, _) in all) come();
        }

        private async Task<Live<IRoomHub>> LaterAsync(Task held, IRoomHubReceiver receiver)
        {
            await held;
            return Live.Over<IRoomHub, IRoomHubReceiver>(NewLine(receiver));
        }

        private IRoomHub NewLine(IRoomHubReceiver receiver)
        {
            if (Fault != null) throw Fault;
            if (Offline) throw new RpcException(new Status(StatusCode.Unavailable, "Error connecting to subchannel."));
            var line = new Line(this, receiver);
            if (HangsUpWith is { } code)
            {
                HangsUpWith = null;
                line.Say(r => r.OnClosed(new RoomClosed { Code = code, Ends = true }));
                line.End();
                return line;
            }
            // There is only one for each player.
            var before = _line;
            _line = line;
            before?.Say(r => r.OnClosed(new RoomClosed { Code = RoomsErrorCodes.OtherPhone, Ends = true }));
            before?.End();
            return line;
        }

        /// <summary>The room of a group that the search has found: he has a seat in it, and has to come.</summary>
        public FakeRoom OpenGroup(string raid, long[] units, params int[] tags)
        {
            var room = new FakeRoom(this, raid, RoomKind.Public) { Gathers = true };
            foreach (var tag in tags) room.Sit(tag);
            Rooms.Add(room);
            room.SeatPlayer(units);
            return room;
        }

        /// <summary>A room of other people. The first one is the host.</summary>
        public FakeRoom Open(string raid, RoomKind kind, params int[] tags)
        {
            var room = new FakeRoom(this, raid, kind);
            foreach (var tag in tags) room.Sit(tag);
            Rooms.Add(room);
            return room;
        }

        public FriendInfo Friend(int tag, bool online = true, FakeRoom? hosts = null)
        {
            var friend = new FriendInfo { Id = Guid.NewGuid(), Tag = tag, Rank = 30, Online = online };
            Friends.Friends = Friends.Friends.Append(friend).ToArray();
            if (hosts == null) return friend;
            _hosts[friend.Id] = hosts;
            Friends.Rooms = Friends.Rooms.Append(new FriendRoomInfo { Friend = friend.Id, Stage = StageOf(hosts.Raid), Players = hosts.Seats.Count, MostPlayers = 4 }).ToArray();
            return friend;
        }

        private readonly Dictionary<Guid, FakeRoom> _hosts = new Dictionary<Guid, FakeRoom>();

        /// <summary>The line breaks without a word, as in a tunnel. The seat is held.</summary>
        public void Cut()
        {
            var line = _line;
            _line = null;
            if (Mine is { } room) room.Lost();
            line?.End();
            var all = _answers.ToArray();
            _answers.Clear();
            foreach (var (_, breaks) in all) breaks();
        }

        /// <summary>The server ends it for this player and says why.</summary>
        public void Close(string code, bool ends = false, bool takesSeat = true)
        {
            var line = _line;
            if (takesSeat && Mine is { } room) room.Forget();
            line?.Say(r => r.OnClosed(new RoomClosed { Code = code, Ends = ends }));
            if (!ends) return;
            _line = null;
            line?.End();
        }

        public void Pass(float milliseconds)
        {
            _time += milliseconds;
            foreach (var pause in _pauses.Where(p => p.At <= _time).ToArray())
            {
                _pauses.Remove(pause);
                pause.Pause.SetResult(true);
            }
            foreach (var room in Rooms.ToArray()) room.Pass(milliseconds);
            Strangers.Pass(milliseconds);
        }

        internal void Tell(Action<IRoomHubReceiver> what)
        {
            if (!IsMute) _line?.Say(what);
        }

        private RoomAnswer Do(Line line, string name, Func<string?> deed)
        {
            Calls.Add(name);
            if (line != _line) throw new RpcException(new Status(StatusCode.Unavailable, "The line is gone."));
            if (name == "Back" && BackSays != null) return new RoomAnswer { Refused = BackSays };
            if (name != "Back" && Throws is { } fault)
            {
                Throws = null;
                throw fault;
            }
            if (name == "Leave" && LeaveSays is { } later)
            {
                LeaveSays = null;
                return new RoomAnswer { Refused = later };
            }
            if (name == "ChooseUnits" && LosesTeam)
            {
                LosesTeam = false;
                Cut();
                throw new RpcException(new Status(StatusCode.Unavailable, "It did not arrive."));
            }
            if (No is { } no)
            {
                No = null;
                return no;
            }
            var refused = deed();
            if (!LoseAnswer) return new RoomAnswer { Refused = refused };
            LoseAnswer = false;
            Cut();
            throw new RpcException(new Status(StatusCode.Unavailable, "The answer got lost on the way."));
        }

        private string? Create(CreateRoomRequest request)
        {
            if (request.Version != RoomsVersion.Current) return RoomsErrorCodes.WrongVersion;
            if (request.SimVersion != SimVersion) return ErrorCodes.UpdateNeeded;
            if (request.ConfigHash != new string('a', 64)) return RoomsErrorCodes.WrongConfig;
            if (Mine != null) return RoomsErrorCodes.InAnotherRoom;
            if (request.Kind == RoomKind.Public || request.Kind == RoomKind.Guild && !InGuild) return RoomsErrorCodes.KindClosed;
            if (!Config.Tables.RaidTable.TryFindById(request.Raid, out _)) return RoomsErrorCodes.RaidClosed;
            var room = new FakeRoom(this, request.Raid, request.Kind);
            Rooms.Add(room);
            room.SitPlayer();
            return null;
        }

        private string? Join(JoinRoomRequest request)
        {
            if (request.SimVersion != SimVersion) return ErrorCodes.UpdateNeeded;
            var empty = request.Code == "" && request.Friend == null;
            if (Mine is { } mine) return empty || mine.Code == request.Code ? mine.ComeBack() : RoomsErrorCodes.InAnotherRoom;
            if (empty) return RoomsErrorCodes.NoRoom;
            var room = request.Friend is { } friend ? _hosts.TryGetValue(friend, out var his) && Rooms.Contains(his) ? his : null : Rooms.FirstOrDefault(r => r.Code == request.Code.Trim().ToUpperInvariant());
            if (room == null) return RoomsErrorCodes.NoRoom;
            if (room.IsBarred) return RoomsErrorCodes.Barred;
            if (room.Stage != RoomStage.Lobby) return RoomsErrorCodes.Started;
            if (room.Seats.Count == 4) return RoomsErrorCodes.Full;
            room.SitPlayer();
            return null;
        }

        private string? In(Func<FakeRoom, string?> deed) => Mine is { } room ? deed(room) : RoomsErrorCodes.NotInRoom;

        public void Dispose()
        {
            RoomSession.Connect = _before;
            (Goodbye.Pause, Hubs.Pause) = (_pause, _limit);
            Goodbye.Forget();
            RoomFights.Forget();
            (RoomPlaces.Copy, RoomPlaces.Paste, RoomPlaces.ShowFight) = (_copy, _paste, _show);
            RoomPlaces.Report = _report;
            Strangers.Dispose();
        }

        /// <summary>One connection of the phone.</summary>
        private sealed class Line : IRoomHub
        {
            private readonly FakeRooms _all;
            private readonly IRoomHubReceiver _phone;
            private readonly TaskCompletionSource<bool> _gone = new TaskCompletionSource<bool>();

            public Line(FakeRooms all, IRoomHubReceiver phone) => (_all, _phone) = (all, phone);

            public IRoomHubReceiver Phone => _phone;
            public bool IsDead { get; set; }

            public void Say(Action<IRoomHubReceiver> what) => what(_phone);
            public void End() => _gone.TrySetResult(true);

            public Task<RoomAnswer> Create(CreateRoomRequest r) => Do("Create", r, x => _all.Create(x));
            public Task<RoomAnswer> Join(JoinRoomRequest r) => Do(r.Code == "" && r.Friend == null ? "Back" : "Join", r, x => _all.Join(x));
            public Task<RoomAnswer> Leave(RoomRequest r) => Do("Leave", r, _ => _all.In(room => room.Leave()));
            public Task<RoomAnswer> ChooseRaid(ChooseRaidRequest r) => throw new NotSupportedException();
            public Task<RoomAnswer> ChooseUnits(ChooseRoomUnitsRequest r) => Do("ChooseUnits", r, x => _all.In(room => room.Choose(x.Units)));
            public Task<RoomAnswer> SetReady(SetReadyRequest r) => Do("SetReady", r, x =>
            {
                _all.Seen = x.Seen;
                return _all.In(room => room.Ready(x.Ready, x.Seen));
            });
            public Task<RoomAnswer> Remove(RemoveFromRoomRequest r) => Do("Remove", r, x => _all.In(room => room.Remove(x.Seat)));
            public Task<RoomAnswer> Tap(RoomTapRequest r) => Do("Tap", r, x => _all.In(room => room.Running is { } fight ? fight.Tap(x, room.You!.Number) : RoomsErrorCodes.NoFight));
            public Task<RoomAnswer> Say(SayInRoomRequest r) => Do("Say", r, x => _all.In(room => room.SayMine(x.Phrase)));
            public Task<RoomAnswer> PlayAgain(RoomRequest r) => Do("PlayAgain", r, _ => _all.In(room => room.Again()));

            public IRoomHub FireAndForget() => throw new NotSupportedException();

            public Task DisposeAsync()
            {
                if (_all._line == this)
                {
                    _all._line = null;
                    _all.Mine?.Lost();
                }
                End();
                return Task.CompletedTask;
            }

            public Task WaitForDisconnect() => _gone.Task;

            /// <summary>What goes over the wire is what the messages carry, and no more.</summary>
            private Task<RoomAnswer> Do<T>(string name, T request, Func<T, string?> deed) where T : IChangeRequest
            {
                if (request.RequestId == Guid.Empty) throw new InvalidOperationException("a request without an id");
                if (IsDead || _all.IsMute) return new TaskCompletionSource<RoomAnswer>().Task;
                if (!_all.HoldRequests || name == "Back") return Now(name, request, deed);
                var later = new TaskCompletionSource<RoomAnswer>();
                _all._under.Add(async () =>
                {
                    try { later.SetResult(await Now(name, request, deed)); }
                    catch (Exception e) { later.SetException(e); }
                });
                return later.Task;
            }

            private Task<RoomAnswer> Now<T>(string name, T request, Func<T, string?> deed) where T : IChangeRequest
            {
                try
                {
                    var answer = _all.Do(this, name, () => deed(MessagePackSerializer.Deserialize<T>(MessagePackSerializer.Serialize(request))));
                    if (!_all.HoldAnswers) return Task.FromResult(answer);
                    var held = new TaskCompletionSource<RoomAnswer>();
                    _all._answers.Add((() => held.SetResult(answer), () => held.SetException(new RpcException(new Status(StatusCode.Unavailable, "The line is gone.")))));
                    return held.Task;
                }
                catch (RpcException e) { return Task.FromException<RoomAnswer>(e); }
            }
        }
    }

    public sealed class FakeSeat
    {
        public int Number, Tag;
        public string Name = "";
        public bool IsPlayer, Here = true, Ready;
        public long LostMs;
        public RoomUnit[] Units = Array.Empty<RoomUnit>();
    }

    public sealed class FakeRoom
    {
        public const int CountdownMs = 3000, HoldMs = 60_000;

        private readonly FakeRooms _all;
        private int _version, _terms;
        private float _left;

        public FakeRoom(FakeRooms all, string raid, RoomKind kind)
        {
            (_all, Raid, Kind) = (all, raid, kind);
            Code = "ABCD" + (22 + all.Rooms.Count);
        }

        public int Version => _version;
        public string Code { get; }
        public string Raid { get; }
        public RoomKind Kind { get; }
        public RoomStage Stage { get; private set; }
        public int Host { get; private set; }
        public bool IsBarred { get; private set; }
        public string? Problem { get; set; }

        /// <summary>It starts by itself as soon as all are there, or without those who do not come.</summary>
        public bool Gathers { get; set; }

        /// <summary>Of players who are not there, for the fight.</summary>
        public RoomBorrowed[] Borrowed { get; set; } = Array.Empty<RoomBorrowed>();
        public SwitchedOff? Off { get; set; }
        public Guid Fight { get; private set; }
        public List<FakeSeat> Seats { get; } = new List<FakeSeat>();
        public FakeSeat? You => Seats.FirstOrDefault(s => s.IsPlayer);
        public int Cost => _all.Config.Tables.StageTable.FindById(_all.StageOf(Raid)).Energy;

        /// <summary>The box ids that the player sent last.</summary>
        public long[] Brought { get; private set; } = Array.Empty<long>();

        // ---- The others

        public FakeSeat Sit(int tag, bool ready = false)
        {
            var seat = Take(tag);
            seat.Units = new[] { "u08", "u05", "u04", "u02" }.Select((u, i) => new RoomUnit { Unit = u, Tier = 4, Level = 80 - i }).ToArray();
            Changed(true);
            if (ready) Ready(seat, true);
            return seat;
        }

        public void Ready(FakeSeat seat, bool ready)
        {
            seat.Ready = ready;
            if (Seats.All(s => s.Ready)) (Stage, _left, Problem) = (RoomStage.Countdown, CountdownMs, null);
            Changed(false);
        }

        /// <summary>He chooses and pays the next fight.</summary>
        public void MakeHost(FakeSeat seat) => Host = seat.Number;

        public void Go(FakeSeat seat)
        {
            Seats.Remove(seat);
            if (Seats.Count == 0)
            {
                _all.Rooms.Remove(this);
                return;
            }
            if (Host == seat.Number) Host = Seats[0].Number;
            if (Stage == RoomStage.Countdown) Stage = RoomStage.Lobby;
            Changed(true);
        }

        public void Say(FakeSeat seat, int phrase) => _all.Tell(r => r.OnPhrase(new RoomPhrase { Seat = seat.Number, Phrase = phrase }));

        /// <summary>Something small is new, and all hear how the room is.</summary>
        public void Moved() => Changed(false);

        // ---- The fight

        public void Steps(int tick, params RoomInput[] inputs)
        {
            _told = tick;
            _all.Tell(r => r.OnSteps(new RoomSteps { Tick = tick, Inputs = inputs }));
        }

        public void End(RoomOutcome outcome, RoomReward? reward = null)
        {
            Stage = RoomStage.Results;
            foreach (var seat in Seats) seat.Ready = false;
            Changed(false);
            _all.Tell(r => r.OnResult(new RoomResult { Fight = Fight, Outcome = outcome }));
            if (reward != null) Reward(reward);
        }

        public void Reward(RoomReward reward)
        {
            reward.Fight = Fight;
            _all.Tell(r => r.OnReward(reward));
        }

        // ---- The real phone

        public void SitPlayer()
        {
            Take(100_001).IsPlayer = true;
            if (Seats.Count == 1) Host = You!.Number;
            Changed(true);
        }

        internal void SeatPlayer(long[] units)
        {
            var seat = Take(100_001);
            (seat.IsPlayer, seat.Here) = (true, false);
            seat.Units = units.Select(id => _all.Player.Units.Single(u => u.Id == id)).Select(u => new RoomUnit { Unit = u.Unit, Tier = u.Tier, Level = u.Level }).ToArray();
            if (Seats.Count == 1) Host = seat.Number;
            Brought = units;
        }

        public string? ComeBack()
        {
            (You!.Here, You.LostMs) = (true, 0);
            if (Gathers && Stage == RoomStage.Lobby && Seats.All(s => s.Here)) (Stage, _left) = (RoomStage.Countdown, CountdownMs);
            Changed(false);
            if (Stage == RoomStage.Fighting) TellFight();
            return null;
        }

        public void Lost()
        {
            You!.Here = false;
            if (Stage == RoomStage.Lobby) You.Ready = false;
            _version++;
        }

        public void Forget()
        {
            if (You is { } seat) Go(seat);
        }

        public string? Leave()
        {
            if (Stage == RoomStage.Countdown) IsBarred = true;
            Go(You!);
            return null;
        }

        public string? Choose(long[] units)
        {
            if (Stage != RoomStage.Lobby || Gathers) return RoomsErrorCodes.Started;
            if (units.Length == 0 || units.Length > 4) return ErrorCodes.BadRequest;
            var mine = units.Select(id => _all.Player.Units.SingleOrDefault(u => u.Id == id)).ToArray();
            if (mine.Any(u => u == null)) return RoomsErrorCodes.NotYourUnit;
            if (mine.Select(u => u!.Unit).Distinct().Count() < mine.Length) return BoxErrorCodes.TeamSameUnit;
            Brought = units;
            (You!.Units, You.Ready) = (mine.Select(u => new RoomUnit { Unit = u!.Unit, Tier = u.Tier, Level = u.Level }).ToArray(), false);
            Changed(false);
            return null;
        }

        public string? Ready(bool ready, int seen)
        {
            if (Gathers) return RoomsErrorCodes.Started;
            if (Stage == RoomStage.Countdown)
            {
                if (ready) return null;
                if (You!.Number != Host) return RoomsErrorCodes.Started;
                Stage = RoomStage.Lobby;
                foreach (var seat in Seats) seat.Ready = false;
                Changed(true);
                return null;
            }
            if (Stage != RoomStage.Lobby) return RoomsErrorCodes.Started;
            if (ready && seen < _terms) return RoomsErrorCodes.Changed;
            if (ready && You!.Units.Length < Brings(You)) return RoomsErrorCodes.ChooseUnits;
            Ready(You!, ready);
            return null;
        }

        public string? Remove(int number)
        {
            if (You!.Number != Host) return RoomsErrorCodes.OnlyHost;
            if (!(Seats.FirstOrDefault(s => s.Number == number) is { } seat)) return RoomsErrorCodes.NotInRoom;
            Go(seat);
            return null;
        }

        public string? SayMine(int phrase)
        {
            if (phrase < 0 || phrase >= 18) return ErrorCodes.BadRequest;
            Say(You!, phrase);
            return null;
        }

        public string? Again()
        {
            if (Stage == RoomStage.Lobby) return null;
            if (Stage != RoomStage.Results) return RoomsErrorCodes.Started;
            Stage = RoomStage.Lobby;
            Changed(true);
            return null;
        }

        /// <summary>The fight takes its time to begin: the room stays in that moment.</summary>
        public bool IsSlow { get; set; }

        private float _spoke;
        private int _told;

        public void Pass(float milliseconds)
        {
            // While a fight runs the server speaks all the time. Of one that is only a name it says that nothing new happened.
            if (Stage == RoomStage.Fighting && Running == null && (_spoke += milliseconds) >= 1000)
            {
                _spoke = 0;
                Steps(_told);
            }
            if (You is { Here: false } you && (you.LostMs += (long)milliseconds) >= (Gathers ? FakeStrangers.GatherMs : HoldMs) && Stage == RoomStage.Lobby) Go(you);
            if (Stage != RoomStage.Countdown || (_left -= milliseconds) > 0) return;
            Stage = RoomStage.Starting;
            Changed(false);
            if (IsSlow) return;
            if (Problem == null && You?.Number == Host)
            {
                if (_all.Player.Energy.Points < Cost) Problem = DailyErrorCodes.NotEnoughEnergy;
                else _all.Player.Energy.Points -= Cost;
            }
            if (Problem != null)
            {
                Stage = RoomStage.Lobby;
                foreach (var seat in Seats) seat.Ready = false;
                Changed(true);
                return;
            }
            (Stage, Fight, Gathers, _told) = (RoomStage.Fighting, Guid.NewGuid(), false, 0);
            Running = Runs?.Invoke(Fight);
            Changed(false);
            TellFight();
        }

        /// <summary>When a fight begins, a real one runs: the units by their seats, the player's too. Null: only its name, as most tests need.</summary>
        public Func<Guid, FakeFight>? Runs { get; set; }
        public FakeFight? Running { get; private set; }

        /// <summary>The fight goes on for so many ticks, and all hear it.</summary>
        public void Play(int ticks)
        {
            for (var i = 0; i < ticks && Running is { IsOver: false } fight; i++)
                if (fight.Step() is { } steps) _all.Tell(r => r.OnSteps(steps));
        }

        private void TellFight() => _all.Tell(r => r.OnFight(Running?.Info() ?? new RoomFightInfo { Fight = Fight, Stage = _all.StageOf(Raid), Seed = 7, ConfigHash = new string('a', 64), Borrowed = Borrowed, Units = Borrowed.Select((b, i) => new BattleUnit { Unit = new[] { "u05", "u04", "u02" }[i], PlayerSlot = b.Seat }).ToArray() }));

        private FakeSeat Take(int tag)
        {
            var number = Enumerable.Range(0, 4).First(n => Seats.All(s => s.Number != n));
            var seat = new FakeSeat { Number = number, Tag = tag };
            Seats.Add(seat);
            return seat;
        }

        /// <summary>4 in all: 4 bring 1 each, of 3 the host brings 2, 2 bring 2 each, alone 4.</summary>
        private int Brings(FakeSeat seat) => Seats.Count switch { 1 => 4, 2 => 2, 3 => seat.Number == Host ? 2 : 1, _ => 1 };

        private void Changed(bool terms)
        {
            _version++;
            if (terms)
            {
                _terms = _version;
                if (Stage == RoomStage.Lobby)
                    foreach (var seat in Seats) seat.Ready = false;
            }
            if (!(You is { Here: true } you)) return;
            var info = new RoomInfo
            {
                Version = _version,
                Code = Code,
                Kind = Kind,
                Stage = Stage,
                Raid = Raid,
                Host = Host,
                You = you.Number,
                StartsInMs = Stage == RoomStage.Countdown ? (int)_left : 0,
                Problem = Problem,
                Off = Off,
                Gathers = Gathers,
                Borrowed = Stage == RoomStage.Fighting || Stage == RoomStage.Results ? Borrowed : Array.Empty<RoomBorrowed>(),
                Seats = Seats.Select(s => new RoomSeat { Number = s.Number, Tag = s.Tag, Name = s.Name, Here = s.Here, Ready = s.Ready, Brings = Brings(s), Units = s.Units }).ToArray(),
            };
            _all.Tell(r => r.OnRoom(MessagePackSerializer.Deserialize<RoomInfo>(MessagePackSerializer.Serialize(info))));
        }
    }
}
