using Game.Contracts;

namespace Game.Server.Rooms;

public enum RoomPhase { Lobby, Countdown, Starting, Fighting, Results, Closed }

/// <summary>One player in a room. Changed by the room only.</summary>
public sealed class Seat
{
    internal Seat(int number, Guid player, Guid connection) => (Number, Player, Connection) = (number, player, connection);

    /// <summary>From 0. It stays the same as long as the player is in the room, and is the PlayerSlot of the fight.</summary>
    public int Number { get; }

    /// <summary>For the server. Phones know each other by the number of the seat.</summary>
    public Guid Player { get; }

    /// <summary>The newest connection of this player. An older one has no say any more.</summary>
    public Guid Connection { get; internal set; }

    /// <summary>Unit ids in the order of the player's liking. The first ones come along, as many as this player brings.</summary>
    public IReadOnlyList<long> Units { get; internal set; } = [];

    public bool Ready { get; internal set; }

    /// <summary>When the connection was lost. Null: it is there.</summary>
    public long? LostAt { get; internal set; }

    /// <summary>When the app of a lost player was there for the last time, if that was before <see cref="LostAt"/>. Only auto counts from here.</summary>
    internal long? AppLostAt { get; set; }

    /// <summary>It is connected and says nothing, so auto plays in this fight.</summary>
    public bool IsQuiet { get; internal set; }

    /// <summary>Left the fight on purpose. The seat goes when the fight is over.</summary>
    public bool Left { get; internal set; }

    internal long? SpokeAt { get; set; }
}

/// <summary>Who fights whom, fixed when the countdown ends. Whatever happens in the room later does not change it.</summary>
/// <param name="Payer">The host of this moment: pays the energy, and it is this player's Luck that counts most.</param>
public sealed record FightOrder(Guid FightId, string Raid, Guid Payer, IReadOnlyList<Fighter> Fighters)
{
    /// <summary>On seats that nobody has: <see cref="IRoomGroups"/>.</summary>
    public IReadOnlyList<BorrowedFighter> Borrowed { get; init; } = [];
}

/// <param name="Units">Exactly those that come along.</param>
public sealed record Fighter(int Seat, Guid Player, IReadOnlyList<long> Units);

/// <summary>
/// One raid room from its making to its end: who sits where, who is ready, when it starts. Pure rules: it knows no network, no
/// database and no clock, the caller says the time. Not safe for threads: whoever uses it holds its Gate.
/// Every request gives null when it was done, or the code why not. A refused one changes nothing.
/// </summary>
public sealed partial class RaidRoom
{
    private readonly RoomRules _rules;
    private readonly List<Seat> _seats = []; // in the order in which they came
    private readonly HashSet<Guid> _barred = [];
    private readonly Dictionary<Guid, int> _leaves = []; // out of the lobby
    private long _since; // when this phase began
    private long _lastDeed;
    private int _terms; // the Version in which people, host or raid last changed

    public RaidRoom(RoomRules rules, string code, string raid, Guid host, Guid connection, long now)
    {
        (_rules, Code, Raid, Host, _since, _lastDeed) = (rules, code, raid, host, now, now);
        _seats.Add(new Seat(0, host, connection));
    }

    public Lock Gate { get; } = new();

    public string Code { get; }

    public string Raid { get; private set; }

    public RoomPhase Phase { get; private set; }

    /// <summary>In the order in which they came.</summary>
    public IReadOnlyList<Seat> Seats => _seats;

    public Guid Host { get; private set; }

    /// <summary>When the countdown ends. Means something only while it runs.</summary>
    public long StartsAt => _since + _rules.CountdownMs;

    /// <summary>From Starting until the fight is over.</summary>
    public FightOrder? Order { get; private set; }

    /// <summary>
    /// While the phase is Fighting. The caller only plays its ticks: taps, losses, returns and leaving go through the room, so that
    /// the two never disagree about who is there.
    /// </summary>
    public RaidFight? Fight { get; private set; }

    /// <summary>Why the last start did not come about. Null again with the next one.</summary>
    public string? Problem { get; private set; }

    /// <summary>Goes up with every change that the players should see.</summary>
    public int Version { get; private set; }

    public Seat? SeatOf(Guid player) => _seats.Find(seat => seat.Player == player);

    /// <summary>How many units this player brings, as the room is now.</summary>
    public int UnitsOf(Seat seat) => _rules.UnitsOf(_seats.Count, seat.Player == Host);

    /// <summary>
    /// Takes a seat, or comes back to one's own, in every phase. The newest connection counts: the caller closes the one that
    /// was there before.
    /// </summary>
    /// <param name="met">Those of whom the caller knows that this player may meet them. With anybody else in the room the answer is
    /// "try_again", for the caller: ask about that one too. Null: it does not matter.</param>
    public string? Join(Guid player, Guid connection, long now, IReadOnlySet<Guid>? met = null)
    {
        if (Phase == RoomPhase.Closed) return RoomsErrorCodes.NoRoom;
        if (SeatOf(player) is { } own)
        {
            if (own.Left) return RoomsErrorCodes.Left;
            (own.Connection, own.LostAt, own.AppLostAt, own.IsQuiet) = (connection, null, null, false);
            Fight?.Back(own.Number);
            Version++;
            return null;
        }
        if (_barred.Contains(player)) return RoomsErrorCodes.Barred;
        if (IsUnderWay) return RoomsErrorCodes.Started;
        if (_seats.Count == _rules.Units) return RoomsErrorCodes.Full;
        if (met is not null && _seats.Exists(seat => !met.Contains(seat.Player))) return ErrorCodes.TryAgain;
        var number = 0;
        while (_seats.Exists(seat => seat.Number == number)) number++;
        _seats.Add(new Seat(number, player, connection));
        PeopleChanged();
        return Done(now);
    }

    /// <summary>Whether this player could take a new seat now, as far as the room itself knows.</summary>
    public bool HasSeatFor(Guid player) => Phase != RoomPhase.Closed && !IsUnderWay && _seats.Count < _rules.Units && SeatOf(player) is null && !_barred.Contains(player);

    /// <summary>The connection is gone, and nobody knows why. The seat stays for a while, in a fight until its end.</summary>
    /// <param name="at">When it was there for the last time, if that was before now.</param>
    /// <param name="appAt">When its app was, if that was earlier still.</param>
    public void Lost(Guid player, Guid connection, long now, long? at = null, long? appAt = null)
    {
        // An old phone that closes after the new one has come takes nothing away.
        if (SeatOf(player) is not { LostAt: null, Left: false } seat || seat.Connection != connection) return;
        seat.LostAt = Math.Min(now, at ?? now);
        seat.AppLostAt = Math.Min(seat.LostAt.Value, appAt ?? now);
        // The countdown goes on: else pulling the plug would be a way to spoil it.
        if (Phase == RoomPhase.Lobby) seat.Ready = false;
        Fight?.Lost(seat.Number, now - seat.AppLostAt.Value);
        Version++;
    }

    /// <summary>The connection is still there, but nothing comes from it, or something comes again. For the fight that is a loss like any other. The seat stays.</summary>
    /// <param name="silentMs">For how long already. Null: it is heard again.</param>
    public void Hear(Guid player, Guid connection, long? silentMs)
    {
        if (Fight is null || SeatOf(player) is not { LostAt: null, Left: false } seat || seat.Connection != connection) return;
        seat.IsQuiet = silentMs is not null;
        if (silentMs is { } ms) Fight.Lost(seat.Number, ms);
        else Fight.Back(seat.Number);
        Version++;
    }

    /// <summary>
    /// On purpose. During the fight the seat stays as one that has left, so that the units fight on. Whether it costs the reward is
    /// for <see cref="RaidFight.HasLeft"/> to say: after the last tick it does not.
    /// </summary>
    public string? Leave(Guid player, Guid connection, long now)
    {
        if (Refuse(player, connection, out var seat) is { } no) return no;
        if (Order is not null)
        {
            seat.Left = true;
            Fight?.Leave(seat.Number);
            return Done(now);
        }
        if (IsGathering) _gone.Add((player, true));
        // Each coming and going makes everybody look again. So nobody can do it for ever, and in the countdown only once.
        if (Phase == RoomPhase.Lobby) _leaves[player] = _leaves.GetValueOrDefault(player) + 1;
        if (Phase == RoomPhase.Countdown || _leaves.GetValueOrDefault(player) >= _rules.LeavesPerRoom) _barred.Add(player);
        Remove(seat);
        return Done(now);
    }

    /// <summary>A tap for the fight. See <see cref="RaidFight.Offer"/>.</summary>
    public string? Offer(Guid player, Guid connection, in Tap tap) =>
        Refuse(player, connection, out var seat) ?? (Fight is null ? RoomsErrorCodes.NoFight : Fight.Offer(seat.Number, tap));

    /// <summary>The host shows somebody the door, before the fight and never after.</summary>
    public string? Remove(Guid player, Guid connection, int seat, long now)
    {
        if (RefuseGuest(player, connection) is { } no) return no;
        if (Order is not null || IsGathering) return RoomsErrorCodes.Started;
        if (_seats.Find(one => one.Number == seat) is not { } other) return RoomsErrorCodes.NotInRoom;
        if (other.Player == player) return ErrorCodes.BadRequest;
        _barred.Add(other.Player);
        Remove(other);
        return Done(now);
    }

    /// <summary>The server itself shows somebody the door, in the lobby. For the others it looks as if the host had done it.</summary>
    public void PutOut(Guid player, long now)
    {
        if (Phase != RoomPhase.Lobby || SeatOf(player) is not { } seat) return;
        _barred.Add(player);
        Remove(seat);
        Done(now);
    }

    /// <param name="raid">The caller has looked whether there is one, and whether this host may play it.</param>
    public string? ChooseRaid(Guid player, Guid connection, string raid, long now)
    {
        if ((RefuseGuest(player, connection) ?? RefuseOutsideLobby()) is { } no) return no;
        Raid = raid;
        NobodyIsReady();
        return Done(now);
    }

    /// <param name="units">Up to as many as a whole raid has, the most liked first. The caller has looked whether they are this player's.</param>
    public string? ChooseUnits(Guid player, Guid connection, IReadOnlyList<long> units, long now)
    {
        if ((Refuse(player, connection, out var seat) ?? RefuseOutsideLobby()) is { } no) return no;
        if (units.Count == 0 || units.Count > _rules.Units || units.Distinct().Count() != units.Count) return ErrorCodes.BadRequest;
        (seat.Units, seat.Ready) = ([.. units], false);
        return Done(now);
    }

    /// <summary>The countdown begins as soon as everybody is ready. While it runs only the host can stop it.</summary>
    /// <param name="seen">The Version on the player's screen. Whoever said yes to other people, another boss or another host said yes
    /// to something else: a guest who becomes host while the tap is on its way would pay without knowing.</param>
    public string? SetReady(Guid player, Guid connection, bool ready, int seen, long now)
    {
        if (Refuse(player, connection, out var seat) is { } no) return no;
        if (Phase == RoomPhase.Countdown)
        {
            if (ready) return null;
            if (player != Host || IsGathering) return RoomsErrorCodes.Started;
            BackToLobby(now);
            return Done(now);
        }
        if (RefuseOutsideLobby() is { } later) return later;
        if (ready && seen < _terms) return RoomsErrorCodes.Changed;
        if (ready && seat.Units.Count < UnitsOf(seat)) return RoomsErrorCodes.ChooseUnits;
        seat.Ready = ready;
        if (_seats.TrueForAll(one => one.Ready))
        {
            Problem = null;
            Enter(RoomPhase.Countdown, now);
        }
        return Done(now);
    }

    /// <summary>A sticker or a quick phrase. Whether it may be shown to the others; the room keeps none.</summary>
    public string? Say(Guid player, Guid connection, int phrase, long now)
    {
        if (Refuse(player, connection, out var seat) is { } no) return no;
        if (phrase < 0 || phrase >= _rules.Phrases) return ErrorCodes.BadRequest;
        if (seat.SpokeAt is { } last && now - last < _rules.PhraseEveryMs) return ErrorCodes.TooManyRequests;
        seat.SpokeAt = now;
        return null;
    }

    /// <summary>After the results, whoever says it first brings the room back to the lobby. Everybody has to be ready anew.</summary>
    public string? Again(Guid player, Guid connection, long now)
    {
        if (Refuse(player, connection, out _) is { } no) return no;
        if (Phase == RoomPhase.Lobby) return null; // somebody was quicker
        if (Phase != RoomPhase.Results) return RoomsErrorCodes.Started;
        BackToLobby(now);
        return Done(now);
    }

    /// <summary>
    /// What time alone does: the countdown ends, a seat is given up, an empty or forgotten room closes. When the phase becomes
    /// Starting, the caller loads the units, takes the energy and says Began or DidNotBegin.
    /// </summary>
    public void Advance(long now)
    {
        Gather(now);
        if (Phase == RoomPhase.Countdown && now >= StartsAt)
        {
            Order = new FightOrder(Guid.NewGuid(), Raid, Host,
                [.. _seats.OrderBy(seat => seat.Number).Select(seat => new Fighter(seat.Number, seat.Player, [.. seat.Units.Take(UnitsOf(seat))]))]);
            Enter(RoomPhase.Starting, now);
            return;
        }
        if (Phase is not (RoomPhase.Lobby or RoomPhase.Results)) return;
        // Whoever lost the connection in the fight has the whole time from its end on, to see how it went.
        foreach (var seat in _seats.FindAll(seat => seat.LostAt is { } lost && now - Math.Max(lost, _since) >= _rules.HoldSeatMs)) Remove(seat);
        if (Phase != RoomPhase.Closed && now - _lastDeed >= _rules.IdleMs) Close();
    }

    /// <summary>The energy is paid and the fight begins. Whoever went away while it was being made is away in it from its first tick on.</summary>
    /// <param name="fight">New, not one tick played.</param>
    public void Began(Guid fightId, RaidFight fight, long now)
    {
        if (Phase != RoomPhase.Starting || Order!.FightId != fightId) return;
        Fight = fight;
        foreach (var seat in _seats)
        {
            if (seat.Left) fight.Leave(seat.Number);
            else if (seat.LostAt is { } lost) fight.Lost(seat.Number, now - (seat.AppLostAt ?? lost));
        }
        Enter(RoomPhase.Fighting, now);
    }

    /// <summary>No fight came of it, and nobody paid anything.</summary>
    /// <param name="code">For the players, such as too little energy.</param>
    public void DidNotBegin(Guid fightId, string code, long now)
    {
        if (Phase != RoomPhase.Starting || Order!.FightId != fightId) return;
        Problem = code;
        EndOrder();
        if (Phase != RoomPhase.Closed) BackToLobby(now);
        _lastDeed = now;
    }

    public void Ended(Guid fightId, long now)
    {
        if (Phase != RoomPhase.Fighting || Order!.FightId != fightId) return;
        EndOrder();
        if (Phase != RoomPhase.Closed) Enter(RoomPhase.Results, now);
        _lastDeed = now;
    }

    /// <summary>For good, for example because the server stops.</summary>
    public void Close()
    {
        if (Phase == RoomPhase.Closed) return;
        Phase = RoomPhase.Closed;
        Version++;
    }

    private bool IsUnderWay => Phase is RoomPhase.Countdown or RoomPhase.Starting or RoomPhase.Fighting;

    /// <summary>
    /// The one check of who speaks, for every request but Join. Only the connection that has the seat now has a say: not an older
    /// phone of the same player, and not one that is already known to be gone.
    /// </summary>
    private string? Refuse(Guid player, Guid connection, out Seat seat)
    {
        seat = SeatOf(player)!;
        if (seat is null or { Left: true }) return RoomsErrorCodes.NotInRoom;
        if (seat.Connection != connection) return RoomsErrorCodes.OtherPhone;
        return seat.LostAt is null ? null : RoomsErrorCodes.NotInRoom;
    }

    private string? RefuseGuest(Guid player, Guid connection) =>
        Refuse(player, connection, out _) ?? (player != Host ? RoomsErrorCodes.OnlyHost : null);

    private string? RefuseOutsideLobby() => Phase == RoomPhase.Lobby && !IsGathering ? null : RoomsErrorCodes.Started;

    private void EndOrder()
    {
        (Order, Fight) = (null, null);
        foreach (var seat in _seats) seat.IsQuiet = false;
        foreach (var seat in _seats.FindAll(seat => seat.Left)) Remove(seat);
    }

    private void Remove(Seat seat)
    {
        _seats.Remove(seat);
        if (_seats.Count == 0)
        {
            Close();
            return;
        }
        // "Host" only means who chooses and pays next time. The one who has been here longest, if possible one who is there now.
        if (seat.Player == Host) Host = (_seats.Find(one => one is { LostAt: null, Left: false }) ?? _seats[0]).Player;
        PeopleChanged();
    }

    /// <summary>How many units each of them brings is another number now, so everybody looks again.</summary>
    private void PeopleChanged()
    {
        NobodyIsReady();
        if (Phase == RoomPhase.Countdown) Phase = RoomPhase.Lobby;
        Version++;
    }

    /// <summary>Every caller raises the Version after it.</summary>
    private void NobodyIsReady()
    {
        _seats.ForEach(seat => seat.Ready = false);
        _terms = Version + 1;
    }

    private void BackToLobby(long now)
    {
        NobodyIsReady();
        Enter(RoomPhase.Lobby, now);
    }

    private void Enter(RoomPhase phase, long now)
    {
        (Phase, _since) = (phase, now);
        Version++;
    }

    private string? Done(long now)
    {
        _lastDeed = now;
        Version++;
        return null;
    }
}
