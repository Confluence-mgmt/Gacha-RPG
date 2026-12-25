namespace Game.Server.Drops;

/// <summary>One player who won.</summary>
/// <param name="PartyLuck">The Luck of each unit in the party. The highest counts.</param>
/// <param name="ClearsWithoutMain">Clears of this boss since its main item last dropped for this player, without the one now.</param>
public sealed record Seat(IReadOnlyList<int> PartyLuck, int ClearsWithoutMain);

/// <param name="Normal">One reward for each table of the stage. A line for nothing is in here too, the caller skips it.</param>
/// <param name="GotMain">True, also when it came as a Luck drop: count the clears from 0 again. Otherwise add one.</param>
public sealed record PlayerDrops<T>(IReadOnlyList<T> Normal, bool GotMain);

/// <param name="Luck">Everybody in the room gets all of these.</param>
/// <param name="Players">The host, then the guests in the order they were given.</param>
public sealed record RoomDrops<T>(IReadOnlyList<T> Luck, IReadOnlyList<PlayerDrops<T>> Players);

/// <summary>The Luck drops of a room.</summary>
/// <param name="Rewards">One for each slot. A line for nothing is in here too.</param>
public sealed record SharedDrops<T>(IReadOnlyList<T> Rewards, bool GotMain);

/// <summary>The public page of a stage.</summary>
/// <param name="Slots">The rules that work out how many Luck slots there are, the very object.</param>
/// <param name="MainAfterClears">After so many clears without the main item, the next one gives it. Null: the stage has no main item.</param>
public sealed record ShownStage<T>(IReadOnlyList<ShownTable<T>> Tables, ShownTable<T> Luck, LuckRules Slots, int? MainAfterClears);

/// <summary>What a won battle gives. No database in here.</summary>
public sealed class StageDrops<T>
{
    private readonly DropTable<T>[] tables;
    private readonly DropTable<T> luckTable;
    private readonly LuckRules luck;
    private readonly int mainAfterClears;
    private readonly int mainTable;

    /// <param name="tables">Each player gets one roll of each. At most one of them has a main item.</param>
    /// <param name="luckTable">Each Luck slot is one roll of this.</param>
    public StageDrops(IEnumerable<DropTable<T>> tables, DropTable<T> luckTable, LuckRules luck, int mainAfterClears)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(mainAfterClears);
        this.tables = [.. tables];
        this.luckTable = luckTable;
        this.luck = luck;
        this.mainAfterClears = mainAfterClears;
        mainTable = Array.FindIndex(this.tables, table => table.HasMain);
        if (mainTable != Array.FindLastIndex(this.tables, table => table.HasMain))
            throw new ArgumentException("more than one normal table has a main item", nameof(tables));
        if (luckTable.HasMain && mainTable < 0)
            throw new ArgumentException($"{luckTable.Id} has a main item that no normal table has, so it could never be given for sure", nameof(luckTable));
    }

    public bool HasMain => mainTable >= 0;

    /// <summary>Whether it is the main item, as a normal drop or as a Luck drop.</summary>
    public bool IsMain(T reward) => tables.Append(luckTable).Any(table => table.IsMain(reward));

    /// <summary>The clear after so many gives the main item for sure.</summary>
    public bool IsSure(int clearsWithoutMain) => HasMain && clearsWithoutMain >= mainAfterClears;

    /// <summary>Everything for a whole room at once.</summary>
    public RoomDrops<T> Roll(Func<int, int> below, Seat host, IReadOnlyList<Seat> guests)
    {
        Seat[] seats = [host, .. guests];
        var own = Array.ConvertAll(seats, seat => RollOwn(below, seat.ClearsWithoutMain));
        var shared = RollLuck(below, Highest(host), [.. guests.Select(Highest)]);
        return new(shared.Rewards, [.. own.Select(one => one with { GotMain = one.GotMain || shared.GotMain })]);
    }

    /// <summary>What one player gets alone. GotMain does not know of the Luck drops.</summary>
    public PlayerDrops<T> RollOwn(Func<int, int> below, int clearsWithoutMain)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(clearsWithoutMain);
        var sure = IsSure(clearsWithoutMain) ? mainTable : -1;
        var lines = new DropLine<T>[tables.Length];
        for (var i = 0; i < lines.Length; i++) lines[i] = i == sure ? tables[i].RollMain(below) : tables[i].Roll(below);
        return new([.. lines.Select(line => line.Reward)], Array.Exists(lines, line => line.Main));
    }

    /// <summary>What everybody in the room gets.</summary>
    /// <param name="hostLuck">The highest Luck of the host's party. So for each guest.</param>
    public SharedDrops<T> RollLuck(Func<int, int> below, int hostLuck, IReadOnlyCollection<int> guestLuck)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(guestLuck.Count, luck.MostGuests, nameof(guestLuck));
        var lines = new DropLine<T>[luck.RoomTotal(hostLuck, guestLuck, below)];
        for (var i = 0; i < lines.Length; i++) lines[i] = luckTable.Roll(below);
        return new([.. lines.Select(line => line.Reward)], Array.Exists(lines, line => line.Main));
    }

    public ShownStage<T> Show() => new([.. tables.Select(table => table.Show())], luckTable.Show(), luck, HasMain ? mainAfterClears : null);

    private static int Highest(Seat seat) => LuckRules.Highest(seat.PartyLuck);
}
