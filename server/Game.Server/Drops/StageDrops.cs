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
/// <param name="MainAfterClears">After so many clears without the main item, the next one gives it.</param>
public sealed record ShownStage<T>(IReadOnlyList<ShownTable<T>> Tables, ShownTable<T> Luck, int MainAfterClears);

/// <summary>What a won battle gives. No database in here.</summary>
public sealed class StageDrops<T>
{
    private readonly DropTable<T>[] tables;
    private readonly DropTable<T> luckTable;
    private readonly LuckRules luck;
    private readonly int mainAfterClears;

    /// <param name="tables">Each player gets one roll of each.</param>
    /// <param name="luckTable">Each Luck slot is one roll of this.</param>
    public StageDrops(IEnumerable<DropTable<T>> tables, DropTable<T> luckTable, LuckRules luck, int mainAfterClears)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(mainAfterClears);
        this.tables = [.. tables];
        this.luckTable = luckTable;
        this.luck = luck;
        this.mainAfterClears = mainAfterClears;
        if (luckTable.HasMain && !Array.Exists(this.tables, table => table.HasMain))
            throw new ArgumentException($"{luckTable.Id} has a main item that no normal table has, so it could never be given for sure", nameof(luckTable));
    }

    public RoomDrops<T> Roll(Func<int, int> below, Seat host, IReadOnlyList<Seat> guests)
    {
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

    public ShownStage<T> Show() => new([.. tables.Select(table => table.Show())], luckTable.Show(), mainAfterClears);

    private DropLine<T>[] RollNormal(Seat seat, Func<int, int> below)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(seat.ClearsWithoutMain);
        // Only the first table with a main item is made to give it, the others stay rolls.
        var sure = seat.ClearsWithoutMain >= mainAfterClears ? Array.FindIndex(tables, table => table.HasMain) : -1;
        var lines = new DropLine<T>[tables.Length];
        for (var i = 0; i < lines.Length; i++) lines[i] = i == sure ? tables[i].RollMain(below) : tables[i].Roll(below);
        return lines;
    }

    private static int Highest(Seat seat) =>
        seat.PartyLuck.Count > 0 ? seat.PartyLuck.Max() : throw new ArgumentException("a party without units", nameof(seat));
}
