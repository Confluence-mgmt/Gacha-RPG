using Cysharp.Threading;
using Game.Contracts;

namespace Game.Server.Rooms;

/// <summary>Whom the matchmaking has brought together. They get a public room in which they only have to appear.</summary>
/// <param name="Host">Pays the first fight. If it is not there in time, it is whoever has waited longest.</param>
/// <param name="Members">Whoever waited longest comes first.</param>
/// <param name="GatherMs">Whoever is not there after so long loses the seat, and the others begin.</param>
public sealed record RoomGroup(string Raid, Guid Host, IReadOnlyList<GroupMember> Members, long GatherMs);

/// <param name="Units">As many as a whole raid has, the most liked first.</param>
public sealed record GroupMember(Guid Player, IReadOnlyList<long> Units, RoomChoice Choice);

/// <summary>A copy of the unit of somebody who is not there.</summary>
/// <param name="Tag">Of the owner, for the label.</param>
/// <param name="Name">Of the owner too, as it was at the start. Empty: none.</param>
/// <param name="Unit">With this seat as its PlayerSlot. Without its id and its Luck.</param>
/// <param name="Owner">For the server alone: the name can change or go while they fight.</param>
public sealed record BorrowedFighter(int Seat, int Tag, BattleUnit Unit, string Name = "", Guid Owner = default);

/// <summary>What the rooms ask of Matching/. Registered with AddScoped.</summary>
public interface IRoomGroups
{
    /// <summary>For a public room, before anybody pays: borrowed units on the free seats, and then the players bring fewer of their own.</summary>
    Task<FightOrder> FillAsync(FightOrder order, CancellationToken cancel);

    /// <summary>A fight has begun, in a room of any kind. Saves what others may borrow. The fight runs already: read nothing that changes in it.</summary>
    Task LendAsync(PaidFight fight, CancellationToken cancel);
}

public sealed partial class RaidRoom
{
    private readonly List<(Guid Player, bool OnPurpose)> _gone = [];
    private long? _gatherMs; // null: no group, or it has begun

    /// <summary>A room for a group. Nobody is there yet.</summary>
    internal RaidRoom(RoomRules rules, string code, RoomGroup group, Guid host, IReadOnlyList<GroupMember> members, long now) : this(rules, code, group.Raid, host, Guid.Empty, now)
    {
        _gatherMs = group.GatherMs;
        foreach (var member in members)
        {
            if (member.Player != host) _seats.Add(new Seat(_seats.Count, member.Player, Guid.Empty));
            var seat = SeatOf(member.Player)!;
            (seat.Units, seat.LostAt) = ([.. member.Units], now);
        }
    }

    /// <summary>
    /// Until the first fight of a group begins. It starts by itself then, with whoever is there, and nobody can choose or remove
    /// anybody: all of them said yes to this raid and to whoever comes.
    /// </summary>
    public bool IsGathering => _gatherMs is not null && Phase != RoomPhase.Closed;

    /// <summary>What the phones hear of it. False at once when the start fails for a reason that the players have to look at, or the fight is there: not only with the next <see cref="Advance"/>.</summary>
    public bool StartsByItself => IsGathering && Phase is RoomPhase.Lobby or RoomPhase.Countdown or RoomPhase.Starting && Problem is null or RoomsErrorCodes.Changed;

    /// <summary>For the matchmaking, which counts them. Call it without the gate.</summary>
    /// <returns>Whoever went before the first fight, and whether more can come.</returns>
    internal (IReadOnlyList<(Guid Player, bool OnPurpose)> Gone, bool IsOver) GroupNews()
    {
        lock (Gate) return ([.. _gone], !IsGathering);
    }

    private void Gather(long now)
    {
        if (_gatherMs is not { } most || Phase is RoomPhase.Countdown or RoomPhase.Starting) return;
        // Somebody had to go: then the others go on. Any other problem is for them to look at, in a lobby like any other.
        if (Phase != RoomPhase.Lobby || Problem is not (null or RoomsErrorCodes.Changed))
        {
            _gatherMs = null;
            return;
        }
        // From the start for all of them: whoever comes and goes again and again could make the others wait for ever.
        if (now - _since >= most) foreach (var seat in _seats.FindAll(seat => seat.LostAt is not null))
        {
            _gone.Add((seat.Player, false));
            Remove(seat);
        }
        if (Phase != RoomPhase.Lobby || _seats.Exists(seat => seat.LostAt is not null)) return;
        _seats.ForEach(seat => seat.Ready = true);
        Problem = null;
        Enter(RoomPhase.Countdown, now);
        _lastDeed = now;
    }
}

public sealed partial class RaidRooms
{
    /// <summary>A room for a group. Whoever is in a room already gets no seat here.</summary>
    /// <returns>The room, or the code why not.</returns>
    public (RaidRoom? Room, string? Refused) Create(RoomGroup group, long now)
    {
        lock (_gate)
        {
            var free = group.Members.Where(member => !_byPlayer.ContainsKey(member.Player)).ToArray();
            if (free.Length == 0) return (null, RoomsErrorCodes.InAnotherRoom);
            if (_byCode.Count >= most) return (null, RoomsErrorCodes.ServerFull);
            string code;
            do code = RoomCode.New(random);
            while (_byCode.ContainsKey(code));
            var host = Array.Exists(free, member => member.Player == group.Host) ? group.Host : free[random(free.Length)].Player;
            var entry = new Entry(new RaidRoom(rules, code, group, host, free, now), [.. free.Select(member => member.Player)]);
            _byCode.Add(code, entry);
            foreach (var member in free) _byPlayer.Add(member.Player, entry);
            return (entry.Room, null);
        }
    }

    /// <summary>Whether there is a place for one more room.</summary>
    public bool HasPlace => Count < most;
}

public sealed partial class LiveRoom
{
    /// <summary>Before the loop has it.</summary>
    internal void Expect(IEnumerable<GroupMember> members)
    {
        lock (Room.Gate)
            foreach (var member in members.Where(member => Room.SeatOf(member.Player) is not null)) _choices[member.Player] = member.Choice;
    }

    /// <summary>The host had the energy in the line and has it no longer. Then somebody else is the host, and nobody waits for that one.</summary>
    internal bool GoesOnWithoutThePayer(string why)
    {
        lock (Room.Gate) return why == DailyErrorCodes.NotEnoughEnergy && Room.IsGathering && Room.Seats.Count > 1;
    }
}

public sealed partial class RoomKeeper
{
    /// <summary>Whether a group could get a room now.</summary>
    public bool TakesGroups => !_stops && !IsBusy && rooms.HasPlace;

    /// <summary>A public room for a group. Its players come into it like anybody who comes back: Join with an empty code.</summary>
    /// <returns>The room, or the code why not.</returns>
    public (RaidRoom? Room, string? Refused) Open(RoomGroup group)
    {
        if (_stops) return (null, RoomsErrorCodes.ServerStops);
        var (room, refused) = rooms.Create(group, clock.Now());
        if (room is null) return (null, refused);
        var live = NewLive(room, RoomKind.Public);
        live.Expect(group.Members);
        _live[room] = live;
        Work(() => NamesAsync(live)); // nobody has come yet, and whoever is faster than this gets the names a moment later
        _ = loops.RegisterActionAsync((in LogicLooperActionContext _) => Frame(live));
        if (_stops) CloseForStop(live); // as in CreateAsync
        return (room, null);
    }

    private async Task NamesAsync(LiveRoom live)
    {
        await using var scope = scopes.CreateAsyncScope();
        var people = PeopleIn(live.Room).People;
        live.Call(people, await scope.ServiceProvider.GetRequiredService<RoomDoor>().NamesAsync(people, _stopping.Token), clock.Now());
    }

    private async Task LendAsync(PaidFight paid)
    {
        await using var scope = scopes.CreateAsyncScope();
        await scope.ServiceProvider.GetRequiredService<IRoomGroups>().LendAsync(paid, _stopping.Token);
    }
}
