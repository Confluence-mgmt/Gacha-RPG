using Game.Server.Matching;

namespace Game.Server.Tests.Matching;

/// <summary>
/// The rules once more, slow and plain: it writes down every possible group and takes the first good one. It shares no code
/// with the real search.
/// </summary>
internal static class PlainModel
{
    public static string[] Round(MatchRules rules, MatchQueue queue, string[] regions)
    {
        List<(long Number, string Text)> found = [];
        var left = queue.Waiting.Values.OrderBy(one => one.Number).ToList();
        foreach (var fill in new[] { false, true })
        {
            foreach (var first in left.ToArray())
            {
                if (!left.Contains(first)) continue;
                var best = fill
                    ? Enumerable.Range(1, rules.Seats - 1).Reverse().Select(size => Best(first, size, true)).FirstOrDefault(group => group != null)
                    : Best(first, rules.Seats, false);
                if (best is not { } good) continue;
                left.RemoveAll(good.Players.Contains);
                found.Add((first.Number, $"{good.Region}:{string.Join(',', good.Players.Select(one => one.Who.Player))}"));
            }
        }
        return [.. found.OrderBy(group => group.Number).Select(group => group.Text)];

        (string Region, Waiting[] Players)? Best(Waiting first, int size, bool fill)
        {
            foreach (var region in regions.Where(first.Who.Delays.ContainsKey).OrderBy(region => first.Who.Delays[region]).ThenBy(region => region, StringComparer.Ordinal))
            {
                foreach (var others in Choose([.. left.Where(one => one.Number > first.Number)], size - 1))
                {
                    Waiting[] all = [first, .. others];
                    if (Good(rules, queue.Clock, region, all) && (!fill || MayFill(all))) return (region, all);
                }
            }
            return null;
        }
    }

    public static bool MayFill(Waiting[] all) =>
        all.Any(one => one.Answer == FillAnswer.Fill) && all.All(one => one.Answer != FillAnswer.KeepWaiting);

    public static bool Good(MatchRules rules, TimeSpan clock, string region, Waiting[] all)
    {
        var longest = all.Max(one => (clock - one.Since).TotalMilliseconds);
        var step = rules.Steps.Where(step => step.AfterMs <= longest).MaxBy(step => step.AfterMs)!;
        return all.Select(one => one.Who.Raid).Distinct().Count() == 1
            && all.Select(one => one.Who.Version).Distinct().Count() == 1
            && all.All(one => one.Who.Delays.TryGetValue(region, out var delay) && (delay <= step.DelayMs || delay == one.Who.Delays.Values.Min()))
            && all.All(one => all.All(other => Math.Abs(one.Who.Power - other.Who.Power) <= one.Who.Power * (decimal)step.PowerBp / 10_000))
            && all.All(one => all.All(other => one == other || !one.Who.Blocked.Contains(other.Who.Player)));
    }

    /// <summary>Every choice of so many, those from the front of the list first.</summary>
    public static IEnumerable<Waiting[]> Choose(Waiting[] from, int count) =>
        count == 0 ? [[]] : from.SelectMany((one, i) => Choose(from[(i + 1)..], count - 1).Select(rest => (Waiting[])[one, .. rest]));
}
