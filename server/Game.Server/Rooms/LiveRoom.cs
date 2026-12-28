using System.Diagnostics;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Game.Server.Social;
using Game.Sim;

namespace Game.Server.Rooms;

/// <summary>
/// A room with the phones in it: it plays the ticks and tells everybody what happens. The rules are those of <see cref="RaidRoom"/>.
/// Everything in here holds the gate of its own room and no other lock, waits for nothing and knows no database.
/// </summary>
/// <param name="guild">Of a room for a guild: that of the host when it was opened.</param>
public sealed partial class LiveRoom(RaidRoom room, RoomKind kind, double mostTickMs, Func<long> stamp, ILogger log, Guid? guild = null)
{
    /// <summary>The phones hear of the ticks ten times a second, and at once of every input.</summary>
    private const int TicksInOneMessage = 3;

    private const int TicksBetweenHashes = SimInfo.TicksPerSecond;

    /// <summary>After a pause of the server the fight does not race to catch up: nobody could tap in that. It goes on where it was.</summary>
    private const int MostTicksBehind = SimInfo.TicksPerSecond;

    private const int MostTicksAtOnce = 5;

    /// <summary>A round that comes so much later than the one before: the server stood still, and heard nobody.</summary>
    private const long PauseMs = MostTicksBehind * 1_000L / SimInfo.TicksPerSecond;

    private readonly Dictionary<Guid, RoomPhone> _phones = [];
    private readonly Dictionary<Guid, RoomChoice> _choices = [];
    private readonly Dictionary<Guid, string> _names = []; // only of those who have one
    private BorrowedFighter[] _borrowed = []; // of the fight that runs or was the last, with the names as they are now
    private int _shown = -1; // the Version that the phones have
    private int _tidied = -1;
    private Guid _asked; // the fight whose start is under way
    private Playing? _playing;
    private bool _isBroken;
    private long? _roundAt;
    private (long From, long To) _pause;
    private SwitchedOff? _off; // belongs to the Problem of the room

    public RaidRoom Room { get; } = room;

    /// <summary>A phone of which nothing was heard for so long is not there for the fight, although its connection still is.</summary>
    public long QuietAfterMs { get; init; } = long.MaxValue;

    public RoomKind Kind { get; } = kind;

    public Guid? Guild { get; } = guild;

    /// <summary>One round of the loop.</summary>
    /// <returns>What there is to do now, outside.</returns>
    public RoomWork? Frame(long now)
    {
        lock (Room.Gate)
        {
            if (_isBroken) return BreakUp();
            if (_roundAt is { } before && now - before > PauseMs) _pause = (before, now);
            _roundAt = now;
            RoomWork? work = null;
            try
            {
                Room.Advance(now);
                foreach (var phone in _phones.Values) Listen(phone, now);
                work = Room.Phase == RoomPhase.Starting && _asked != Room.Order!.FightId ? AskForStart(Room.Order) : Play(now);
                Show(now);
                return work;
            }
            catch (Exception e)
            {
                log.LogError(e, "A raid room broke in phase {Phase}. Its fight is cancelled, the other rooms go on", Room.Phase);
                _isBroken = true;
                return work ?? BreakUp(); // what the room has asked for it will not ask for again
            }
        }
    }

    /// <summary>One deed of a phone that is in this room.</summary>
    public string? Do(RoomPhone phone, long now, Func<RaidRoom, string?> deed)
    {
        lock (Room.Gate)
        {
            if (phone.ClosedFor is { } why) return why;
            Listen(phone, now); // it speaks, so its tap must not find auto at its place
            var refused = deed(Room);
            Show(now);
            return refused;
        }
    }

    /// <summary>
    /// How these players are called now. Whoever is not among them keeps the name: they sat down after somebody looked. The room keeps no name
    /// longer than until the next look (RoomKeeper.NamesAsync): support can take one away, and an account can go.
    /// </summary>
    /// <param name="names">Only of those who have one.</param>
    public void Call(IReadOnlyCollection<Guid> players, IReadOnlyDictionary<Guid, string> names, long now)
    {
        lock (Room.Gate)
        {
            var changed = false;
            foreach (var player in players)
            {
                var name = names.GetValueOrDefault(player, NameBook.None);
                if (Room.SeatOf(player) is null || name == _names.GetValueOrDefault(player, NameBook.None)) continue;
                changed = true;
                Name(player, name);
            }
            for (var i = 0; i < _borrowed.Length; i++)
            {
                if (!players.Contains(_borrowed[i].Owner)) continue;
                var name = names.GetValueOrDefault(_borrowed[i].Owner, NameBook.None);
                changed |= name != _borrowed[i].Name;
                _borrowed[i] = _borrowed[i] with { Name = name };
            }
            foreach (var player in _names.Keys.Where(player => Room.SeatOf(player) is null).ToArray()) _names.Remove(player);
            // Without a phone in it there is nobody to tell. The first one gets the room when it comes in, and not only if the Version is a new one.
            if (!changed || _isBroken || _phones.Count == 0) return;
            _shown = -1; // the same Version once more
            Show(now);
        }
    }

    /// <summary>Everybody who sits here, and the owners of the borrowed units, of whom only the number and the name are known.</summary>
    public (IReadOnlyList<Guid> Seats, IReadOnlyList<(int Tag, string Name)> Owners) People()
    {
        lock (Room.Gate) return ([.. Room.Seats.Select(seat => seat.Player)], [.. _borrowed.Select(one => (one.Tag, one.Name))]);
    }

    /// <summary>Whose names stand on the screens of this room: everybody who sits here, and the owners of the borrowed units.</summary>
    public IReadOnlyCollection<Guid> Named()
    {
        lock (Room.Gate) return [.. Room.Seats.Select(seat => seat.Player), .. _borrowed.Select(one => one.Owner)];
    }

    /// <summary>For RaidRooms.Join, which holds the gate already: takes the seat, and tells this phone all there is.</summary>
    /// <param name="isNewest">Whether the player has no newer connection. Asked with the gate held, so that an older phone can never
    /// take the seat back from a newer one.</param>
    /// <param name="name">Of this player. It comes in together with the seat, so nobody who comes at the same moment can lose it. Null: nobody looked, and the one that is here stays.</param>
    public string? Enter(RoomPhone phone, long now, IReadOnlySet<Guid>? met, Func<bool> isNewest, string? name = null)
    {
        if (!isNewest()) return RoomsErrorCodes.OtherPhone;
        if (Room.Join(phone.Player, phone.Id, now, met) is { } no) return no;
        if (name is not null) Name(phone.Player, name);
        Attach(phone, now);
        return null;
    }

    /// <summary>The host, who has the seat already.</summary>
    public void EnterFirst(RoomPhone phone, long now)
    {
        lock (Room.Gate) Attach(phone, now);
    }

    /// <summary>The connection is gone. The three seconds of 13.4 count from the last sign of it.</summary>
    public void Lost(RoomPhone phone, long now)
    {
        lock (Room.Gate)
        {
            Room.Lost(phone.Player, phone.Id, now, phone.GoneAt, phone.AppGoneAt);
            if (_phones.GetValueOrDefault(phone.Player) == phone) _phones.Remove(phone.Player);
            Show(now);
        }
    }

    /// <summary>On purpose: the answer says it, and nothing more comes to this phone.</summary>
    public string? Leave(RoomPhone phone, long now) => Do(phone, now, room =>
    {
        if (room.Leave(phone.Player, phone.Id, now) is { } no) return no;
        _phones.Remove(phone.Player);
        phone.Room = null;
        return null;
    });

    public string? ChooseUnits(RoomPhone phone, IReadOnlyList<long> units, RoomChoice choice, long now) => Do(phone, now, room =>
    {
        if (room.ChooseUnits(phone.Player, phone.Id, units, now) is { } no) return no;
        _choices[phone.Player] = choice;
        return null;
    });

    /// <param name="hear">Who may see it. Somebody who sat down since then does not.</param>
    public string? Say(RoomPhone phone, int phrase, IReadOnlySet<Guid> hear, long now) => Do(phone, now, room =>
    {
        if (room.Say(phone.Player, phone.Id, phrase, now) is { } no) return no;
        var said = new RoomPhrase { Seat = room.SeatOf(phone.Player)!.Number, Phrase = phrase };
        foreach (var other in _phones.Values.Where(other => hear.Contains(other.Player))) other.Show(screen => screen.OnPhrase(said));
        return null;
    });

    /// <summary>The fight is paid.</summary>
    /// <returns>False: the room has gone on without it. Whoever took the energy gives it back.</returns>
    public bool Begin(PaidFight paid, long now)
    {
        lock (Room.Gate)
        {
            Room.Began(paid.Order.FightId, paid.Fight, now);
            if (Room.Fight != paid.Fight) return false;
            (_playing, _borrowed) = (new(paid, now), [.. paid.Order.Borrowed]);
            Show(now); // before the fight, so that a phone knows the seats
            foreach (var phone in _phones.Values) TellFight(phone, paid);
            return true;
        }
    }

    /// <param name="putOut">Somebody who may not be together with the others.</param>
    /// <param name="off">With the text for the players, when it was switched off.</param>
    public void DidNotBegin(FightOrder order, string why, Guid? putOut, long now, SwitchedOff? off = null)
    {
        lock (Room.Gate)
        {
            _off = off;
            Room.DidNotBegin(order.FightId, why, now);
            if (putOut is { } player) Room.PutOut(player, now);
            Show(now);
        }
    }

    /// <summary>The end is saved.</summary>
    public void Settled(Guid fight, RoomOutcome outcome, long now)
    {
        lock (Room.Gate)
        {
            if (_playing?.Paid.Order.FightId != fight) return;
            _playing = null;
            var result = new RoomResult { Fight = fight, Outcome = outcome };
            ToAll(screen => screen.OnResult(result));
            Room.Ended(fight, now);
            Show(now);
        }
    }

    /// <summary>The server stops, or the room is broken.</summary>
    /// <returns>The fight that has to be cancelled for it, if there is one.</returns>
    public RoomWork.End? Close(string code)
    {
        lock (Room.Gate)
        {
            var end = _playing is { IsOver: false } ? Cancel() : null;
            CloseFor(code);
            return end;
        }
    }

    /// <summary>Whether RaidRooms.Tidy has something to do since the last time that this was asked.</summary>
    public bool NeedsTidying(out bool isClosed)
    {
        lock (Room.Gate)
        {
            isClosed = Room.Phase == RoomPhase.Closed;
            var needs = _tidied != Room.Version;
            _tidied = Room.Version;
            return needs;
        }
    }

    private void Name(Guid player, string name)
    {
        if (name == NameBook.None) _names.Remove(player);
        else _names[player] = name;
    }

    private void Attach(RoomPhone phone, long now)
    {
        if (_phones.GetValueOrDefault(phone.Player) is { } older && older != phone) older.Room = null;
        _phones[phone.Player] = phone;
        phone.Room = this;
        if (phone.IsGone) Room.Lost(phone.Player, phone.Id, now, phone.GoneAt, phone.AppGoneAt); // it hung up on the way in, and found no room to say so
        Show(now);
        // Up to this tick. The next steps have no input from before it: an input is told in the same round in which it is played.
        if (_playing is { } playing) TellFight(phone, playing.Paid);
    }

    private void TellFight(RoomPhone phone, PaidFight paid)
    {
        var info = paid.ToInfo(Room.SeatOf(phone.Player)!.Number);
        info.Borrowed = Borrowed();
        phone.Show(screen => screen.OnFight(info));
    }

    private RoomBorrowed[] Borrowed() => [.. _borrowed.Select(one => new RoomBorrowed { Seat = one.Seat, Tag = one.Tag, Name = one.Name })];

    /// <summary>13.4 counts from the last sign of life. When the next one comes over the same connection, the player has the units back. A pause of the server is no silence of a phone.</summary>
    private void Listen(RoomPhone phone, long now)
    {
        if (_playing is not { IsOver: false } playing) return;
        var fight = playing.Paid.Order.FightId;
        var heardAt = phone.HeardAt;
        var silentMs = now - heardAt - Math.Max(0, _pause.To - Math.Max(heardAt, _pause.From));
        var isQuiet = silentMs >= QuietAfterMs;
        if (isQuiet == (phone.QuietIn == fight)) return;
        phone.QuietIn = isQuiet ? fight : null;
        Room.Hear(phone.Player, phone.Id, isQuiet ? silentMs : null);
    }

    private RoomWork.Start AskForStart(FightOrder order)
    {
        _asked = order.FightId;
        return new(order, order.Fighters.SelectMany(fighter => (_choices.GetValueOrDefault(fighter.Player) ?? RoomChoice.None).Auto
            .Where(unit => fighter.Units.Contains(unit.Key))).ToDictionary());
    }

    private RoomWork.End? Play(long now)
    {
        if (_playing is not { IsOver: false } playing) return null;
        var fight = playing.Paid.Fight;
        var due = ((now - playing.Since) * SimInfo.TicksPerSecond / 1000) - fight.Tick;
        if (due > MostTicksBehind)
        {
            playing.Since += (due - 1) * 1000 / SimInfo.TicksPerSecond;
            due = 1;
        }
        for (var i = 0; i < Math.Min(due, MostTicksAtOnce) && !fight.IsOver; i++)
        {
            var began = stamp();
            fight.Step();
            playing.Took(Math.Min(Stopwatch.GetElapsedTime(began, stamp()).TotalMilliseconds, 3 * mostTickMs)); // one pause of the machine ends no fight
            if (fight.Log.Count > playing.ToldInputs || fight.Tick - playing.ToldTick >= TicksInOneMessage) TellSteps();
        }
        if (fight.IsOver) return Over(playing);
        if (playing.TickMs <= mostTickMs) return null;
        log.LogError("Fight {Fight} of raid {Raid} needs {Ms:F1} ms for a tick, at tick {Tick}. It is cancelled, before the other rooms wait for it",
            playing.Paid.Order.FightId, Room.Raid, playing.TickMs, fight.Tick);
        return Cancel();
    }

    private void TellSteps()
    {
        if (_playing is not { IsOver: false } playing || playing.Paid.Fight.Tick == playing.ToldTick) return;
        var fight = playing.Paid.Fight;
        var steps = new RoomSteps
        {
            Tick = fight.Tick,
            Inputs = playing.Paid.Inputs(playing.ToldInputs),
            Hash = fight.IsOver || fight.Tick / TicksBetweenHashes > playing.ToldTick / TicksBetweenHashes ? fight.Hash : null,
        };
        (playing.ToldTick, playing.ToldInputs) = (fight.Tick, fight.Log.Count);
        ToAll(screen => screen.OnSteps(steps));
    }

    private RoomWork.End Over(Playing playing)
    {
        TellSteps();
        playing.IsOver = true;
        var (order, fight) = (playing.Paid.Order, playing.Paid.Fight);
        var praise = fight.PraiseOf(order.Fighters.Select(one => one.Seat));
        return new(new(order.FightId, fight.IsWon ? RoomEnds.Won : RoomEnds.Lost, fight.Tick, fight.Hash,
            [.. order.Fighters.Select(one => new FighterReport(one.Player, fight.HasLeft(one.Seat), fight.Acted(one.Seat), fight.DamageOf(one.Seat), praise.TryGetValue(one.Seat, out var best) ? best : null))]));
    }

    private RoomWork.End Cancel()
    {
        _playing!.IsOver = true;
        return new(FightReport.Cancelled(_playing.Paid.Order.FightId));
    }

    /// <summary>After an error nobody knows what is still right in here. First its fight is cancelled, then the room closes.</summary>
    private RoomWork.End? BreakUp()
    {
        if (_playing is { IsOver: false }) return Cancel();
        if (_playing is null && Room.Phase != RoomPhase.Starting) CloseFor(RoomsErrorCodes.Broken); // else its answer is on the way
        return null;
    }

    private void CloseFor(string code)
    {
        Room.Close();
        foreach (var phone in _phones.Values.ToArray()) Forget(phone, code);
    }

    /// <summary>After everything that may have changed the room.</summary>
    private void Show(long now)
    {
        if (_shown == Room.Version) return;
        _shown = Room.Version;
        foreach (var phone in _phones.Values.ToArray())
        {
            if (Room.Phase == RoomPhase.Closed) Forget(phone, RoomsErrorCodes.NoRoom);
            else if (Room.SeatOf(phone.Player) is null) Forget(phone, RoomsErrorCodes.Barred);
        }
        foreach (var player in _choices.Keys.Where(player => Room.SeatOf(player) is null).ToArray()) _choices.Remove(player);
        if (Room.Phase == RoomPhase.Closed) return;
        if (Room.Phase == RoomPhase.Lobby) _borrowed = [];

        var seats = Room.Seats.Select(seat => new RoomSeat
        {
            Number = seat.Number,
            Tag = FriendReplies.Tag(seat.Player),
            Name = _names.GetValueOrDefault(seat.Player, NameBook.None),
            Here = seat is { LostAt: null, Left: false, IsQuiet: false },
            Ready = seat.Ready,
            Brings = Room.UnitsOf(seat),
            Units = [.. (_choices.GetValueOrDefault(seat.Player) ?? RoomChoice.None).Shown],
        }).ToArray();
        foreach (var phone in _phones.Values)
        {
            var info = new RoomInfo
            {
                Version = Room.Version,
                Code = Room.Code,
                Kind = Kind,
                Stage = Room.Phase switch
                {
                    RoomPhase.Lobby => RoomStage.Lobby,
                    RoomPhase.Countdown => RoomStage.Countdown,
                    RoomPhase.Starting => RoomStage.Starting,
                    RoomPhase.Fighting => RoomStage.Fighting,
                    _ => RoomStage.Results,
                },
                Raid = Room.Raid,
                Host = Room.SeatOf(Room.Host)!.Number,
                You = Room.SeatOf(phone.Player)!.Number,
                Seats = seats,
                StartsInMs = Room.Phase == RoomPhase.Countdown ? (int)Math.Max(0, Room.StartsAt - now) : 0,
                Problem = Room.Problem,
                Off = Room.Problem == null ? null : _off,
                Gathers = Room.StartsByItself,
                Borrowed = Borrowed(),
            };
            phone.Show(screen => screen.OnRoom(info));
        }
    }

    private void Forget(RoomPhone phone, string code)
    {
        _phones.Remove(phone.Player);
        phone.Room = null;
        phone.Show(screen => screen.OnClosed(new() { Code = code }));
    }

    private void ToAll(Action<IRoomHubReceiver> what)
    {
        foreach (var phone in _phones.Values) phone.Show(what);
    }

    private sealed class Playing(PaidFight paid, long now)
    {
        private const double Newest = 1.0 / SimInfo.TicksPerSecond;

        public PaidFight Paid { get; } = paid;

        /// <summary>When tick 0 was. It moves on when the server stood still.</summary>
        public long Since { get; set; } = now;

        public int ToldTick { get; set; }

        public int ToldInputs { get; set; }

        /// <summary>Not played any more, but not saved yet either.</summary>
        public bool IsOver { get; set; }

        /// <summary>The average of about the last second.</summary>
        public double TickMs { get; private set; }

        public void Took(double ms) => TickMs += (ms - TickMs) * Newest;
    }
}
