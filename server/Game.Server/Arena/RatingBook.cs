namespace Game.Server.Arena;

public sealed record TableEntry(Guid Player, int Rating, int SeasonWins);

/// <param name="Place">From 1. Equal ratings share the better place, the next one is left out.</param>
public sealed record TablePlace(Guid Player, int Rating, int Place);

/// <summary>
/// The method of Elo as FIDE uses it (handbook.fide.com/chapter/B022024, 8.1.2 and 8.3): the change is K times result minus
/// expected result, and the expected result comes from a table of whole numbers. Ours differs in three ways. K is one number
/// for everybody and nobody gets what another does not lose, so points are never made by fighting. Every month all ratings
/// go a part of the way back to the start. And ratings further apart than 400 are not counted as 400 (8.3.1), only the end of
/// our table is a limit: else a win over somebody far too weak would always bring something.
/// </summary>
internal static class RatingBook
{
    /// <summary>What the winner gets and the loser gives, as long as the loser has it.</summary>
    public static int Move(ArenaRules rules, int winner, int loser)
    {
        var apart = Math.Abs((long)winner - loser);
        var stronger = rules.Expected.Last(line => line.FromDifference <= apart).StrongerWinsBp;
        var surprise = winner >= loser ? ArenaRules.Whole - stronger : stronger;
        return (int)((((long)rules.RatingStep * surprise) + (ArenaRules.Whole / 2)) / ArenaRules.Whole);
    }

    /// <summary>Never more than the player still has above the lowest rating.</summary>
    public static int CanLose(ArenaRules rules, int rating, int move) => Math.Min(move, Math.Max(0, rating - rules.LowestRating));

    /// <summary>Towards the start, and rounded towards it too.</summary>
    public static int NextSeason(ArenaRules rules, int rating) =>
        Math.Max(rules.LowestRating, rules.StartRating + (int)(((long)rating - rules.StartRating) * rules.RatingKeptBp / ArenaRules.Whole));

    public static IReadOnlyList<TablePlace> Table(ArenaRules rules, IEnumerable<TableEntry> masters)
    {
        TableEntry[] sorted = [.. masters.Where(one => one.SeasonWins >= rules.SeasonMinWins).OrderByDescending(one => one.Rating).ThenBy(one => one.Player)];
        var table = new TablePlace[sorted.Length];
        for (var i = 0; i < sorted.Length; i++)
        {
            var shared = i > 0 && sorted[i].Rating == sorted[i - 1].Rating;
            table[i] = new(sorted[i].Player, sorted[i].Rating, shared ? table[i - 1].Place : i + 1);
        }
        return table;
    }
}
