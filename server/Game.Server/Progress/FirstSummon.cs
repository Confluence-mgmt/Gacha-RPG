using Game.Server.Summon;

namespace Game.Server.Progress;

/// <param name="Banner">The free 10+1. It has no featured one, no rise, no guarantee by count and no choice: nothing is counted here.</param>
/// <param name="Redraws">So often the player can draw again after the first draw: 10 redraws are 11 draws.</param>
public sealed record FirstSummonRules(SummonRules Banner, int Redraws);

public sealed record DrawnUnit(string Id, PullTier Tier);

/// <summary>What is saved, before the answer goes to the phone. A phone that comes back shows exactly this.</summary>
/// <param name="Number">So many draws are used, from 1. 0: nothing is drawn yet. One that replaces a lost draw uses none.</param>
/// <param name="Drawn">All units of the last draw, in their order. Earlier draws are gone.</param>
/// <param name="Kept">The last draw is in the box. For ever.</param>
/// <param name="Roll">So often it was rolled, with those that replaced a lost draw. Another one with every draw.</param>
/// <param name="Config">The number of the config that the last draw was made with. They are ordered: ServerConfig.Publish. It never goes down.</param>
public sealed record FirstSummonState(int Number, IReadOnlyList<DrawnUnit> Drawn, bool Kept, int Roll, int Config)
{
    public static FirstSummonState New { get; } = new(0, [], false, 0, 0);

    /// <summary>
    /// Whether the last draw can never be given again: a newer config has not all of its units. An older one that does not have
    /// them does not have them yet, or two servers in a deploy would each call the draw of the other one lost, without end.
    /// </summary>
    /// <param name="config">The number of the one that is asked.</param>
    /// <param name="known">It has all units of the draw.</param>
    public bool IsLost(int config, bool known) => !Kept && !known && config > Config;
}

/// <param name="Units">For the box. Empty for a draw: it only shows.</param>
public sealed record FirstSummonChange(FirstSummonState After, IReadOnlyList<string> Units);

/// <summary>
/// The free 10+1 of the first session. It rolls with <see cref="SummonBanner"/>, always from new counters that nobody saves,
/// so no counter of another banner moves. Each request names the draw that the phone shows, as If-Match does in HTTP
/// (RFC 9110, 13.1.1): so two phones never keep or throw away a draw that one of them has not seen.
/// </summary>
public sealed class FirstSummon
{
    private readonly SummonBanner banner;
    private readonly int count;
    private readonly int redraws;

    /// <exception cref="ArgumentException">The rules make no sense.</exception>
    public FirstSummon(FirstSummonRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        banner = new(rules.Banner);
        Need(rules.Banner.MultiFloor >= PullTier.Star5, "does not promise a 5-star or better");
        Need(rules.Banner is { Featured: null, SoftStepBp: 0, HardAt: null, ChoiceAfter: null }, "has a promise over many pulls, but nothing is counted here");
        Need(rules.Redraws >= 0, "less than no redraws");
        count = rules.Banner.MultiCount;
        redraws = rules.Redraws;

        void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException($"{rules.Banner.Id}: {problem}", nameof(rules));
        }
    }

    /// <summary>The page with the odds, made by the banner that rolls. They are the same for every draw.</summary>
    public ShownBanner Show() => banner.Show();

    public int RedrawsLeft(FirstSummonState state) => state.Kept ? 0 : Math.Max(0, state.Number == 0 ? redraws : redraws - (state.Number - 1));

    /// <summary>The first draw, or another one instead of the last. Nothing of the next draw exists before this.</summary>
    /// <param name="seen">The number of the draw on the phone, 0 before the first.</param>
    /// <param name="config">See <see cref="FirstSummonState.IsLost"/>. A draw that is lost costs no redraw. One of a newer config is not replaced.</param>
    /// <param name="known">The same.</param>
    public ProgressAnswer<FirstSummonChange> Draw(FirstSummonState state, int seen, Func<int, int> below, int config = 0, bool known = true)
    {
        Check(state);
        if (state.Kept) return ProgressAnswer<FirstSummonChange>.No(ProgressRefusal.AlreadyKept);
        var lost = state.IsLost(config, known);
        if (seen != state.Number || config < state.Config || (!known && !lost)) return ProgressAnswer<FirstSummonChange>.No(ProgressRefusal.OldDraw);
        if (state.Number > 0 && !lost && RedrawsLeft(state) == 0) return ProgressAnswer<FirstSummonChange>.No(ProgressRefusal.NoRedrawLeft);
        var rolled = banner.Pull(SummonCounters.New, count, below).Results;
        return ProgressAnswer<FirstSummonChange>.Yes(new(new(lost ? state.Number : state.Number + 1, [.. rolled.Select(unit => new DrawnUnit(unit.Id, unit.Tier))], false, state.Roll + 1, config), []));
    }

    /// <summary>Gives the last draw as it was saved, whatever the config says now.</summary>
    /// <param name="seen">The number of the draw on the phone.</param>
    /// <param name="config">See <see cref="FirstSummonState.IsLost"/>: then draw again. An older one gives what it knows.</param>
    /// <param name="known">The same.</param>
    public ProgressAnswer<FirstSummonChange> Keep(FirstSummonState state, int seen, int config = 0, bool known = true)
    {
        Check(state);
        if (state.Kept) return ProgressAnswer<FirstSummonChange>.No(ProgressRefusal.AlreadyKept);
        if (state.Number == 0) return ProgressAnswer<FirstSummonChange>.No(ProgressRefusal.NothingDrawn);
        if (seen != state.Number) return ProgressAnswer<FirstSummonChange>.No(ProgressRefusal.OldDraw);
        if (!known) return ProgressAnswer<FirstSummonChange>.No(state.IsLost(config, known) ? ProgressRefusal.DrawLost : ProgressRefusal.OldDraw);
        return ProgressAnswer<FirstSummonChange>.Yes(new(state with { Kept = true }, [.. state.Drawn.Select(unit => unit.Id)]));
    }

    private static void Check(FirstSummonState state)
    {
        if (state.Number < 0 || state.Number == 0 != (state.Drawn.Count == 0) || (state.Kept && state.Number == 0)
            || state.Roll < state.Number || state.Number == 0 != (state.Roll == 0) || state.Config < 0)
            throw new ArgumentException($"draw {state.Number} of {state.Roll} with {state.Drawn.Count} units, kept: {state.Kept}, cannot be", nameof(state));
    }
}
