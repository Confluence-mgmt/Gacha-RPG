using Game.Contracts;

namespace Game.Server.Rooms;

/// <summary>
/// The one place that knows all rooms of this server. It holds the rule that a player is in one room at most, as host or as
/// guest (ruling R47): energy given back may go above the cap, so many open rooms would be a store of energy.
/// Safe for threads. Whoever uses a room holds its <see cref="RaidRoom.Gate"/>, and never calls this class while holding it.
/// </summary>
/// <param name="most">Open rooms at once. It protects those who are playing: past it nobody can open another.</param>
/// <param name="random">RandomNumberGenerator.GetInt32.</param>
public sealed class RaidRooms(RoomRules rules, int most, Func<int, int> random)
{
    private readonly Lock _gate = new(); // always before the gate of a room
    private readonly Dictionary<string, Entry> _byCode = [];
    private readonly Dictionary<Guid, Entry> _byPlayer = [];

    public int Count
    {
        get { lock (_gate) return _byCode.Count; }
    }

    /// <summary>The room this player is in, for whoever comes back. A player who left a fight is in it until it is over.</summary>
    public RaidRoom? Of(Guid player)
    {
        lock (_gate) return _byPlayer.GetValueOrDefault(player)?.Room;
    }

    /// <returns>The room, or the code why not.</returns>
    public (RaidRoom? Room, string? Refused) Create(Guid player, string raid, Guid connection, long now)
    {
        lock (_gate)
        {
            if (_byPlayer.ContainsKey(player)) return (null, RoomsErrorCodes.InAnotherRoom);
            if (_byCode.Count >= most) return (null, RoomsErrorCodes.ServerFull);
            string code;
            do code = RoomCode.New(random);
            while (_byCode.ContainsKey(code));
            var entry = new Entry(new RaidRoom(rules, code, raid, player, connection, now), [player]);
            _byCode.Add(code, entry);
            _byPlayer.Add(player, entry);
            return (entry.Room, null);
        }
    }

    /// <summary>Takes a seat, or comes back to one's own. See <see cref="RaidRoom.Join"/>.</summary>
    /// <param name="code">As the player typed it.</param>
    public (RaidRoom? Room, string? Refused) Join(Guid player, string? code, Guid connection, long now)
    {
        lock (_gate)
        {
            var entry = RoomCode.Read(code) is { } good ? _byCode.GetValueOrDefault(good) : null;
            var own = _byPlayer.GetValueOrDefault(player);
            if (own is not null && own != entry) return (null, RoomsErrorCodes.InAnotherRoom);
            if (entry is null) return (null, RoomsErrorCodes.NoRoom);
            lock (entry.Room.Gate)
                if (entry.Room.Join(player, connection, now) is { } no) return (null, no);
            if (own is null)
            {
                _byPlayer.Add(player, entry);
                entry.Players.Add(player);
            }
            return (entry.Room, null);
        }
    }

    /// <summary>
    /// After everything that may have ended a seat or the room. Until then its players count as being in it, which is the safe side.
    /// </summary>
    public void Tidy(RaidRoom room)
    {
        lock (_gate)
        {
            if (!_byCode.TryGetValue(room.Code, out var entry) || entry.Room != room) return;
            lock (room.Gate)
            {
                var closed = room.Phase == RoomPhase.Closed;
                entry.Players.RemoveAll(player => (closed || room.SeatOf(player) is null) && _byPlayer.Remove(player));
                if (closed) _byCode.Remove(room.Code);
            }
        }
    }

    private sealed record Entry(RaidRoom Room, List<Guid> Players);
}
