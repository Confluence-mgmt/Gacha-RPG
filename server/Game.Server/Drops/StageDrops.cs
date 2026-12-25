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

/// <summary>The public page of a stage.</summary>
/// <param name="MainAfterClears">After so many clears without the main item, the next one gives it. Null: the stage has no main item.</param>
public sealed record ShownStage<T>(IReadOnlyList<ShownTable<T>> Tables, ShownTable<T> Luck, int? MainAfterClears);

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

    public RoomDrops<T> Roll(Func<int, int> below, Seat host, IReadOnlyList<Seat> guests)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(guests.Count, luck.MostGuests, nameof(guests));
        Seat[] seats = [host, .. guests];
        var normal = Array.ConvertAll(seats, seat => RollNormal(seat, below));
        var slots = luck.RoomTotal(Highest(host), guests.Select(Highest), below);
        var shared = new DropLine<T>[slots];
        for (var i = 0; i < slots; i++) shared[i] = luckTable.Roll(below);
        var sharedMain = Array.Exists(shared, line => line.Main);
        return new(
            [.. shared.Select(line => line.Reward)],
            [.. normal.Select(lines => new PlayerDrops<T>([.. lines.Select(line => line.Reward)], sharedMain || Array.Exists(lines, line => line.Main)))]);
    }

    public ShownStage<T> Show() => new([.. tables.Select(table => table.Show())], luckTable.Show(), mainTable < 0 ? null : mainAfterClears);

    private DropLine<T>[] RollNormal(Seat seat, Func<int, int> below)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seat.ClearsWithoutMain);
        var sure = seat.ClearsWithoutMain >= mainAfterClears ? mainTable : -1;
        var lines = new DropLine<T>[tables.Length];
        for (var i = 0; i < lines.Length; i++) lines[i] = i == sure ? tables[i].RollMain(below) : tables[i].Roll(below);
        return lines;
    }

    private static int Highest(Seat seat)
    {
        if (seat.PartyLuck.Count == 0) throw new ArgumentException("a party without units", nameof(seat));
        ArgumentOutOfRangeException.ThrowIfNegative(seat.PartyLuck.Min());
        return seat.PartyLuck.Max();
    }
}
