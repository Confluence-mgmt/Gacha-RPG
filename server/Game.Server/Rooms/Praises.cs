using Game.Contracts;

namespace Game.Server.Rooms;

/// <param name="Amount">In the unit of that kind: <see cref="RoomPraiseKind"/>.</param>
public readonly record struct Praise(RoomPraiseKind Kind, long Amount);

/// <summary>
/// One thing for each player (spec 13.2). Damage and healing cannot be compared by their size, so what counts is the part that somebody has in
/// all that the team did of that kind, the borrowed units included. Nobody is praised for the same as somebody who did it better, as long as there is something
/// else to say about them, or three good fighters would all read the same line. Pure rules, and no number to tune.
/// </summary>
public static class Praises
{
    private const long Whole = 1_000_000;

    public static readonly int Kinds = Enum.GetValues<RoomPraiseKind>().Length;

    /// <param name="did">Of each seat in the fight: how much of each kind, by the number of the kind.</param>
    /// <param name="seats">Whoever is praised. The others only count for the whole.</param>
    public static IReadOnlyDictionary<int, Praise> Of(IReadOnlyDictionary<int, long[]> did, IReadOnlyCollection<int> seats)
    {
        var whole = new Int128[Kinds];
        foreach (var one in did.Values)
            for (var kind = 0; kind < Kinds; kind++) whole[kind] += one[kind];

        // The clearest one first. Of two that are as clear: the kind that stands first, then the seat, so it is the same on every server.
        var best = (from seat in seats
                    from kind in Enumerable.Range(1, Kinds - 1)
                    where did[seat][kind] > 0
                    orderby (Int128)did[seat][kind] * Whole / whole[kind] descending, kind, seat
                    select (Seat: seat, Kind: (RoomPraiseKind)kind)).ToArray();
        var given = new Dictionary<int, Praise>();
        var used = new HashSet<RoomPraiseKind>();
        foreach (var (seat, kind) in best)
            if (!given.ContainsKey(seat) && used.Add(kind)) given.Add(seat, new(kind, did[seat][(int)kind]));
        // Everything that they did is said about somebody else already. Then it is said twice.
        foreach (var (seat, kind) in best) given.TryAdd(seat, new(kind, did[seat][(int)kind]));
        foreach (var seat in seats) given.TryAdd(seat, new(RoomPraiseKind.Company, 0));
        return given;
    }
}
