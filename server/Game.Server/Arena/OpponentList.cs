namespace Game.Server.Arena;

/// <summary>Who is offered. The player cannot name anybody, so a friend comes up by luck only.</summary>
internal static class OpponentList
{
    public static IReadOnlyList<Offer> Make(
        ArenaRules rules, ArenaState me, long power, IEnumerable<Candidate> players, IEnumerable<HouseTeam> house, DateTimeOffset now, Func<int, int> below)
    {
        var met = me.Met.Where(one => IsRecent(rules, one, now)).Select(one => one.With).ToHashSet();
        // Sorted, so that the order of the database changes nothing.
        List<Candidate> fair = [.. players.Where(one => IsFair(rules, me, power, one, now) && !met.Contains(Rival.OfPlayer(one.Player))).DistinctBy(one => one.Player).OrderBy(one => one.Player)];
        var offers = new List<Offer>();
        while (offers.Count < rules.ListSize && fair.Count > 0)
        {
            var at = below(fair.Count);
            offers.Add(new(Rival.OfPlayer(fair[at].Player), fair[at].Power, me.Class == ArenaClass.Master ? fair[at].Rating : null));
            fair.RemoveAt(at);
        }
        offers.AddRange(house.DistinctBy(team => team.Id, StringComparer.Ordinal)
            .Select(team => new Offer(Rival.OfHouse(team.Id), team.Power > 0 ? team.Power : throw new ArgumentException($"{team} has no power", nameof(house)), null))
            // Somebody has to stand there, so a house team that was met already comes last instead of never.
            .OrderBy(offer => met.Contains(offer.Against))
            .ThenBy(offer => Math.Abs(offer.Power - power))
            .ThenBy(offer => offer.Against.House, StringComparer.Ordinal)
            .Take(rules.ListSize - offers.Count));
        return offers;
    }

    public static bool IsRecent(ArenaRules rules, Meeting one, DateTimeOffset now) => now - one.At < TimeSpan.FromMilliseconds(rules.SameOpponentRestMs);

    private static bool IsFair(ArenaRules rules, ArenaState me, long power, Candidate one, DateTimeOffset now)
    {
        if (one.Player == me.Player || one.Power <= 0 || one.Season != me.Season || now - one.LastSeen > TimeSpan.FromDays(rules.MostIdleDays)) return false;
        if (me.Class == ArenaClass.Master) return one.Class == ArenaClass.Master && Math.Abs((long)one.Rating!.Value - me.Rating!.Value) <= rules.RatingRange;
        var share = (Int128)one.Power * ArenaRules.Whole;
        return share >= (Int128)power * rules.LowestPowerBp && share <= (Int128)power * rules.HighestPowerBp;
    }
}
