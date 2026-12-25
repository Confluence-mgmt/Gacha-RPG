namespace Game.Server.Matching;

/// <summary>Somebody whose unit others may borrow. Stays on the server.</summary>
/// <param name="Age">That of today, not the one from when the unit was saved.</param>
/// <param name="Unit">
/// The unit as it was saved after their last raid, in the form the battle reads. Text, so that no later change of the real unit
/// can reach it. The rules never look inside: whoever saves it leaves out everything that names a person.
/// </param>
/// <param name="Blocked">The players this one has blocked by today, not by the time the unit was saved.</param>
public sealed record RecentPlayer(
    long Player, string ShownName, AgeBand Age, int Power, DateTimeOffset PlayedAt, IReadOnlySet<long> Blocked, string Unit);

/// <summary>Everything others may know of it. The screen says that it is borrowed, and the auto rules play it.</summary>
public sealed record BorrowedUnit(string ShownName, string Unit);

/// <param name="Units">So many units this player brings.</param>
public sealed record CrewPlayer(long Player, bool Host, int Units);

/// <summary>Who brings what: together always as many units as the raid has seats.</summary>
public sealed record Crew(IReadOnlyList<CrewPlayer> Players, IReadOnlyList<BorrowedUnit> Borrowed);

/// <summary>
/// Fills the free seats of a group. Call it when the fight begins, with those who are still there. No clock and no chance of its own.
/// </summary>
public sealed class Borrowing(MatchRules rules)
{
    private readonly MatchRules rules = rules.Checked();

    /// <summary>
    /// Draws among recent players of similar power. Too few of them, as in an empty game at night? Then the players bring the
    /// missing units themselves, as in a room of friends: the host first. So this never fails for lack of people.
    /// </summary>
    /// <param name="recent">When a player is there more than once, only the newest record counts: if that may not be lent, no older one is.</param>
    /// <param name="below">Chance: a number from 0 up to below the limit, each equally likely.</param>
    public Crew Fill(Match match, IEnumerable<RecentPlayer> recent, DateTimeOffset now, Func<int, int> below)
    {
        List<BorrowedUnit> borrowed = [];
        if (match.FreeSeats > 0)
        {
            var usable = recent.GroupBy(one => one.Player).Select(same => same.MaxBy(one => one.PlayedAt)!).Where(one => MayLend(one, match, now)).ToList();
            while (borrowed.Count < match.FreeSeats && usable.Count > 0)
            {
                var one = Match.Draw(usable, below);
                usable.Remove(one);
                borrowed.Add(new(one.ShownName, one.Unit));
            }
        }

        var own = match.Seats - borrowed.Count;
        var players = match.Players.OrderByDescending(one => one.Player == match.Host).ToArray(); // keeps the order of the others
        return new(
            [.. players.Select((one, i) => new CrewPlayer(one.Player, one.Player == match.Host, own / players.Length + (i < own % players.Length ? 1 : 0)))],
            borrowed);
    }

    /// <summary>Right after a clock was put back somebody can have played in the future. That is recent too.</summary>
    private bool MayLend(RecentPlayer one, Match match, DateTimeOffset now) =>
        now - one.PlayedAt <= TimeSpan.FromMilliseconds(rules.RecentMs)
        && Matchmaker.MayMeetStrangers(one.Age)
        && match.Players.All(player =>
            player.Player != one.Player
            && MatchRules.AreNear(player.Power, one.Power, rules.BorrowPowerBp)
            && !player.Blocked.Contains(one.Player)
            && !one.Blocked.Contains(player.Player));
}
