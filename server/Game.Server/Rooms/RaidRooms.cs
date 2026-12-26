using Game.Contracts;

namespace Game.Server.Rooms;

/// <summary>
/// The one place that knows all rooms of this server. It holds the rule that a player is in one room at most, as host or as
/// guest (ruling R47): energy given back may go above the cap, so many open rooms would be a store of energy.
/// Safe for threads. Whoever uses a room holds its <see cref="RaidRoom.Gate"/>, and never calls this class while holding it. This
/// class never waits for the gate of a room while it holds its own: a room that hangs would stop all others.
/// </summary>
/// <param name="most">Open rooms at once. It protects those who are playing: past it nobody can open another.</param>
/// <param name="random">RandomNumberGenerator.GetInt32.</param>
public sealed partial class RaidRooms(RoomRules rules, int most, Func<int, int> random)
{
    private readonly Lock _gate = new(); // never held together with the gate of a room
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

    /// <summary>The room with this code, only to look at. Null also for the code of a room that closed a moment ago.</summary>
    /// <param name="code">As the player typed it.</param>
    public RaidRoom? Find(string? code)
    {
        if (RoomCode.Read(code) is not { } good) return null;
        lock (_gate) return _byCode.GetValueOrDefault(good)?.Room;
    }

    /// <summary>Takes a seat, or comes back to one's own. See <see cref="RaidRoom.Join"/>.</summary>
    /// <param name="code">As the player typed it.</param>
    public (RaidRoom? Room, string? Refused) Join(Guid player, string? code, Guid connection, long now) =>
        Join(player, code, room => room.Join(player, connection, now));

    /// <param name="join">Runs with the gate of the room held. Says why not, or null.</param>
    public (RaidRoom? Room, string? Refused) Join(Guid player, string? code, Func<RaidRoom, string?> join)
    {
        Entry entry;
        bool isNew;
        lock (_gate)
        {
            var found = RoomCode.Read(code) is { } good ? _byCode.GetValueOrDefault(good) : null;
            var own = _byPlayer.GetValueOrDefault(player);
            if (own is not null && own != found) return (null, RoomsErrorCodes.InAnotherRoom);
            if (found is null) return (null, RoomsErrorCodes.NoRoom);
            // Two phones at one moment. Which of the two is the newer one is for the caller, and both may ask again.
            if (found.Joining.Contains(player)) return (null, ErrorCodes.TryAgain);
            (entry, isNew) = (found, own is null);
            // From here on the player counts as being in this room, so that no other one takes them meanwhile.
            entry.Joining.Add(player);
            _byPlayer[player] = entry;
        }

        string? refused = RoomsErrorCodes.Broken;
        try
        {
            lock (entry.Room.Gate) refused = join(entry.Room);
        }
        finally
        {
            lock (_gate)
            {
                entry.Joining.Remove(player);
                entry.Joins++;
                // Tidied away while we sat down: then nobody else forgets this player for us.
                var isGone = _byCode.GetValueOrDefault(entry.Room.Code) != entry;
                if (isGone || (refused is not null && isNew)) _byPlayer.Remove(player);
                else if (isNew) entry.Players.Add(player);
            }
        }
        return refused is null ? (entry.Room, null) : (null, refused);
    }

    /// <summary>
    /// After everything that may have ended a seat or the room. Until then its players count as being in it, which is the safe side.
    /// </summary>
    public void Tidy(RaidRoom room)
    {
        while (true)
        {
            Entry? entry;
            int joins;
            lock (_gate)
            {
                if (!_byCode.TryGetValue(room.Code, out entry) || entry.Room != room) return;
                joins = entry.Joins;
            }
            bool closed;
            HashSet<Guid> seated;
            lock (room.Gate) (closed, seated) = (room.Phase == RoomPhase.Closed, [.. room.Seats.Select(seat => seat.Player)]);
            lock (_gate)
            {
                if (entry.Joins != joins) continue; // somebody sat down since we looked
                entry.Players.RemoveAll(player => !entry.Joining.Contains(player) && (closed || !seated.Contains(player)) && _byPlayer.Remove(player));
                if (closed && _byCode.GetValueOrDefault(room.Code) == entry) _byCode.Remove(room.Code);
                return;
            }
        }
    }

    private sealed class Entry(RaidRoom room, List<Guid> players)
    {
        public RaidRoom Room { get; } = room;

        public List<Guid> Players { get; } = players;

        /// <summary>Those who are sitting down right now.</summary>
        public HashSet<Guid> Joining { get; } = [];

        public int Joins { get; set; }
    }
}
