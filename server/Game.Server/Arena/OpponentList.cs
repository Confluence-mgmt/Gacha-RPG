namespace Game.Server.Arena;

/// <summary>Who is offered. The player cannot name anybody, so a friend comes up by luck only.</summary>
internal static class OpponentList
{
    public static IReadOnlyList<Offer> Make(
        ArenaRules rules, ArenaState me, long power, IEnumerable<Candidate> players, IEnumerable<HouseTeam> house, DateTimeOffset now, Func<int, int> below)
    {
        var met = me.Met.Where(one => IsRecent(rules, one, now)).GroupBy(one => one.With).ToDictionary(same => same.Key, same => same.Max(one => one.At));
        // Sorted, so that the order of the database changes nothing.
        List<Candidate> fair = [.. players.Where(one => IsFair(rules, me, power, one, now) && !met.ContainsKey(Rival.OfPlayer(one.Player))).DistinctBy(one => one.Player).OrderBy(one => one.Player)];
        var offers = new List<Offer>();
        while (offers.Count < rules.ListSize && fair.Count > 0)
        {
            var at = below(fair.Count);
            offers.Add(new(Rival.OfPlayer(fair[at].Player), fair[at].Power, me.Class == ArenaClass.Master ? fair[at].Rating : null, fair[at].Copy));
            fair.RemoveAt(at);
        }
        offers.AddRange(house.DistinctBy(team => team.Id, StringComparer.Ordinal)
            .Select(team => new Offer(Rival.OfHouse(team.Id), team.Power > 0 ? team.Power : throw new ArgumentException($"{team} has no power", nameof(house)), null, null, IsBelow(rules, team.Power, power)))
            // Somebody has to stand there, so a fair team that was met comes later instead of never, and an unfair one last of all.
            .OrderBy(offer => offer.TooWeak || IsAbove(rules, offer.Power, power))
            .ThenBy(offer => offer.TooWeak || IsAbove(rules, offer.Power, power) ? DateTimeOffset.MinValue : met.GetValueOrDefault(offer.Against))
            .ThenBy(offer => Math.Abs(offer.Power - power))
            .ThenBy(offer => offer.Against.House, StringComparer.Ordinal)
            .Take(rules.ListSize - offers.Count));
        return offers;
    }

    /// <summary>Offered to nobody for now, after too many lost defenses.</summary>
    public static bool IsResting(ArenaRules rules, LostDefenses? lost, DateTimeOffset now) =>
        lost != null && lost.Count >= rules.MostLostDefenses && !IsForgotten(rules, lost, now);

    public static bool IsForgotten(ArenaRules rules, LostDefenses lost, DateTimeOffset now) => now - lost.LastAt >= TimeSpan.FromMilliseconds(rules.LostDefenseRestMs);

    public static bool IsRecent(ArenaRules rules, Meeting one, DateTimeOffset now) => now - one.At < TimeSpan.FromMilliseconds(rules.SameOpponentRestMs);

    private static bool IsFair(ArenaRules rules, ArenaState me, long power, Candidate one, DateTimeOffset now)
    {
        if (one.Player == me.Player || one.Power <= 0 || one.Season != me.Season || now - one.LastSeen > TimeSpan.FromDays(rules.MostIdleDays) || IsResting(rules, one.Lost, now)) return false;
        if (me.Class == ArenaClass.Master) return one.Class == ArenaClass.Master && Math.Abs((long)one.Rating!.Value - me.Rating!.Value) <= rules.RatingRange;
        return !IsBelow(rules, one.Power, power) && !IsAbove(rules, one.Power, power);
    }

    private static bool IsBelow(ArenaRules rules, long theirs, long mine) => (Int128)theirs * ArenaRules.Whole < (Int128)mine * rules.LowestPowerBp;

    private static bool IsAbove(ArenaRules rules, long theirs, long mine) => (Int128)theirs * ArenaRules.Whole > (Int128)mine * rules.HighestPowerBp;
}
