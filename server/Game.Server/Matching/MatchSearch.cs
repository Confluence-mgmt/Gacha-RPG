using System.Runtime.InteropServices;

namespace Game.Server.Matching;

/// <summary>
/// Finds the groups among players who want the same raid with the same version. Used once, for one round.
/// A group fits when all of it can play in one region, everybody is near everybody in power, and nobody has blocked anybody. How
/// far "near" is says the wait of whoever waited longest in it: so a constant stream of new people cannot pass somebody over.
/// </summary>
internal sealed class MatchSearch
{
    /// <summary>
    /// So many pairs are looked at for one player and one kind of group. Only a crowd that has blocked each other in a clever way
    /// gets there. Then as many looks again go to the same people in an order drawn by chance, another one in every round: so
    /// nobody can arrange the line in a way that keeps somebody waiting. After that the server goes on with the next player.
    /// </summary>
    internal const int MostLooks = 10_000;

    /// <summary>So many for everybody together. After that each has only <see cref="FewLooks"/>, which is plenty for all but such a crowd.</summary>
    private const int MostLooksTogether = 1_000_000;

    private const int FewLooks = 200;

    /// <summary>To mark somebody costs far less than to look at a pair.</summary>
    private const int MarksPerLook = 64;

    private readonly MatchRules rules;
    private readonly string[] regions;
    private readonly Waiting[] line;
    private readonly TimeSpan clock;
    private readonly Func<int, int> below;
    private readonly bool[] taken;
    private readonly int[] powers;
    /// <summary>For each region, for each player.</summary>
    private readonly long[][] delays;
    private readonly long[] shortest;
    /// <summary>For each player those who may not be with them, whoever did the blocking.</summary>
    private readonly List<int>?[] apart;

    private readonly int[] group;
    /// <summary>For each seat of the group: who is apart from whoever sits there has the mark of that seat.</summary>
    private readonly int[][] marks;
    private readonly int[] markOfSeat;
    private int lastMark;
    private int looksLeft;

    /// <param name="line">Whoever waited longest comes first.</param>
    /// <param name="below">Chance, only used when the looks run out.</param>
    public MatchSearch(MatchRules rules, string[] regions, Waiting[] line, TimeSpan clock, Func<int, int> below)
    {
        this.rules = rules;
        this.regions = regions;
        this.line = line;
        this.clock = clock;
        this.below = below;
        taken = new bool[line.Length];
        powers = Array.ConvertAll(line, one => one.Who.Power);
        delays = Array.ConvertAll(regions, region =>
            Array.ConvertAll(line, one => one.Who.Delays.TryGetValue(region, out var delay) ? delay : long.MaxValue));
        shortest = Array.ConvertAll(line, one => (long)one.Who.Delays.Values.Min());
        apart = Apart(line);
        group = new int[rules.Seats];
        markOfSeat = new int[rules.Seats];
        marks = Array.ConvertAll(group, _ => new int[line.Length]);
    }

    /// <summary>The work that grows with people who do not fit. A test holds it down, because time depends on the machine.</summary>
    public int LooksTogether { get; private set; }

    public void Run(List<(string Region, Waiting[] Players)> groups)
    {
        for (var first = 0; first < line.Length; first++)
        {
            if (!taken[first]) Take(Full(first), groups);
        }
        int[] yes = [.. Enumerable.Range(0, line.Length).Where(one => !taken[one] && SaidYes(one))];
        if (yes.Length == 0) return;
        for (var first = 0; first < line.Length; first++)
        {
            if (!taken[first] && line[first].Answer != FillAnswer.KeepWaiting) Take(Partial(first, yes), groups);
        }
    }

    private static List<int>?[] Apart(Waiting[] line)
    {
        var places = new Dictionary<long, int>(line.Length);
        for (var one = 0; one < line.Length; one++) places[line[one].Who.Player] = one;
        var apart = new List<int>?[line.Length];
        for (var one = 0; one < line.Length; one++)
        {
            foreach (var player in line[one].Who.Blocked)
            {
                if (!places.TryGetValue(player, out var other) || other == one) continue;
                (apart[one] ??= []).Add(other);
                (apart[other] ??= []).Add(one);
            }
        }
        return apart;
    }

    private void Take((int Region, int[] Players)? found, List<(string Region, Waiting[] Players)> groups)
    {
        if (found is not { } group) return;
        foreach (var one in group.Players) taken[one] = true;
        groups.Add((regions[group.Region], Array.ConvertAll(group.Players, one => line[one])));
    }

    /// <summary>With the closest region that has enough people. Those who came first are taken first.</summary>
    private (int Region, int[] Players)? Full(int first)
    {
        var step = StepOf(first);
        Sit(0, first);
        var others = OthersFor(first, step, fill: false);
        if (others.Count < rules.Seats - 1) return null;
        var places = RegionsOf(first, step);
        if (InThisOrder() is { } found) return found;
        if (looksLeft > 0) return null; // really nobody
        Shuffle(CollectionsMarshal.AsSpan(others));
        Shuffle(places);
        return InThisOrder();

        (int Region, int[] Players)? InThisOrder()
        {
            GiveLooks();
            foreach (var region in places)
            {
                if (Find(others.FindAll(one => Open(one, region, step)), rules.Seats, step.PowerBp, fill: false) is { } players) return (region, players);
            }
            return null;
        }
    }

    /// <summary>The largest group with somebody in it who said yes to borrowed units. Of the same size: that in the closest region.</summary>
    private (int Region, int[] Players)? Partial(int first, int[] yes)
    {
        var step = StepOf(first);
        if (!Array.Exists(yes, one => one >= first && !taken[one] && MatchRules.AreNear(powers[first], powers[one], step.PowerBp))) return null;
        Sit(0, first);
        var near = OthersFor(first, step, fill: true);
        var places = Array.ConvertAll(RegionsOf(first, step), region => (Region: region, Others: near.FindAll(one => Open(one, region, step))));
        if (!SaidYes(first)) places = Array.FindAll(places, place => place.Others.Exists(SaidYes));
        for (var size = rules.Seats - 1; size >= 1; size--)
        {
            GiveLooks();
            foreach (var (region, others) in places)
            {
                if (Find(others, size, step.PowerBp, fill: true) is { } players) return (region, players);
            }
        }
        return null;
    }

    private void Shuffle(Span<int> all)
    {
        for (var i = 0; i < all.Length - 1; i++)
        {
            var other = i + Match.Below(all.Length - i, below);
            (all[i], all[other]) = (all[other], all[i]);
        }
    }

    private void GiveLooks() => looksLeft = LooksTogether < MostLooksTogether ? MostLooks : FewLooks;

    private void Looked(int times)
    {
        looksLeft -= times;
        LooksTogether += times;
    }

    private bool SaidYes(int one) => line[one].Answer == FillAnswer.Fill;

    private MatchStep StepOf(int one) => rules.StepAt(clock - line[one].Since);

    private int[] RegionsOf(int first, MatchStep step) =>
        [.. Enumerable.Range(0, regions.Length).Where(region => Open(first, region, step)).OrderBy(region => delays[region][first])];

    private bool Open(int one, int region, MatchStep step) => delays[region][one] is var delay && (delay == shortest[one] || delay <= step.DelayMs);

    /// <summary>
    /// Everybody after the first who fits with them, wherever they play. Those before have had their turn: were there a group
    /// with them, their wider range would have found it.
    /// </summary>
    private List<int> OthersFor(int first, MatchStep step, bool fill)
    {
        List<int> others = [];
        var (low, high) = MatchRules.Near(powers[first], step.PowerBp);
        // With thousands waiting this loop is most of the work of a round.
        for (var one = first + 1; one < powers.Length; one++)
        {
            if (powers[one] < low || powers[one] > high) continue;
            if (!taken[one] && !IsApart(0, one) && !(fill && line[one].Answer == FillAnswer.KeepWaiting)) others.Add(one);
        }
        return others;
    }

    /// <summary>For whoever sits on seat 0, with these others, who all fit with them.</summary>
    private int[]? Find(List<int> others, int size, int rangeBp, bool fill)
    {
        return Add(1, 0) ? [.. group[..size].Order()] : null;

        // Takes the next one who fits. Does nobody complete the group, then the last one was wrong, and the one after is tried.
        bool Add(int count, int from)
        {
            if (count == size) return !fill || Array.Exists(group[..count], SaidYes);
            for (var i = from; i <= others.Count - (size - count); i++)
            {
                if (looksLeft <= 0) return false;
                if (!FitsAll(others[i], count)) continue;
                Looked(1);
                Sit(count, others[i]);
                if (Add(count + 1, i + 1)) return true;
            }
            return false;
        }

        bool FitsAll(int one, int count)
        {
            for (var seat = 1; seat < count; seat++)
            {
                Looked(1);
                if (IsApart(seat, one) || !MatchRules.AreNear(powers[group[seat]], powers[one], rangeBp)) return false;
            }
            return true;
        }
    }

    private void Sit(int seat, int one)
    {
        group[seat] = one;
        markOfSeat[seat] = ++lastMark;
        if (apart[one] is not { } others) return;
        foreach (var other in others) marks[seat][other] = lastMark;
        Looked(others.Count / MarksPerLook);
    }

    private bool IsApart(int seat, int one) => marks[seat][one] == markOfSeat[seat];
}
