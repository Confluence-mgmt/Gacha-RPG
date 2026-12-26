using Game.Config;
using Game.Server.Drops;

namespace Game.Server.Growth;

/// <summary>How units grow, as the config has it.</summary>
public sealed record GrowthTerms
{
    public required GrowthRules Rules { get; init; }

    public required LuckRules Luck { get; init; }

    /// <summary>What the Giant Boss assigned to the unit drops.</summary>
    public required Func<Unit, string?> Fragment { get; init; }

    /// <summary>Not from a banner. It has another Luck cap.</summary>
    public required Func<Unit, bool> Farmed { get; init; }

    /// <summary>Levels, prices, boosts and tokens stand in growth.json, the fragment at each unit, Luck in drops.json.</summary>
    /// <exception cref="InvalidOperationException">The config is from before its growth had rules, or has no step or two from a tier.</exception>
    public static GrowthTerms From(GameConfig config)
    {
        var rules = config.Growth ?? throw new InvalidOperationException("growth.json has no \"rules\": this version is from before them, and nobody can grow with it");
        return new()
        {
            Rules = new()
            {
                XpFactor = rules.Xp.Factor,
                XpPowerTenths = rules.Xp.PowerTenths,
                XpItems = [.. rules.Xp.Items.Select(item => new XpItem(item.Id, item.Xp, item.Element is { } element ? ElementOf(element) : null))],
                SameElementBp = rules.Xp.SameElementBp,
                ItemLevelCap = rules.Xp.ItemLevelCap,
                Tiers = [.. rules.Tiers.Select(line => new TierLine(TierOf(line.Tier), line.LevelCap, line.MaxBreaks, line.StatBonusBp, WaysFrom(config, line.Tier)))],
                Types = [.. rules.Types.Select(line => new TypeLine(TierOf(line.Type), TierOf(line.Last), line.DupeTokens))],
                StatLevel = rules.Stats.Level,
                StatStartBp = rules.Stats.StartBp,
                StatPerBreakBp = rules.Stats.PerBreakBp,
                BoostItems = [.. rules.Boosts.Items.Select(item => new BoostItem(item.Id, StatsOf(item.Adds)))],
                BoostRoom = StatsOf(rules.Boosts.Room),
                BoostStartBp = rules.Boosts.StartBp,
                BoostPerBreakBp = rules.Boosts.PerBreakBp,
                // The screen has five places. growth.json has no number for that yet ("mostBreaksAtOnce"), so it is what a unit can have in any tier.
                MostBreaksAtOnce = Math.Max(1, rules.Tiers.Select(line => line.MaxBreaks).DefaultIfEmpty().Min()),
                BreakStone = rules.BreakStone,
                DupeToken = rules.DupeToken,
            },
            Luck = LuckRules.From(config),
            Fragment = unit => unit.Fragment,
            Farmed = unit => unit.Farmed,
        };
    }

    // By name: the numbers of the two lists differ, and the config knows "neutral", which no unit is.
    internal static UnitTier TierOf(Tier tier) => Enum.Parse<UnitTier>(tier.ToString());

    internal static UnitElement ElementOf(Element element) => Enum.Parse<UnitElement>(element.ToString());

    private static UnitStats StatsOf(Stats stats) => new(stats.Hp, stats.Atk, stats.Def);

    private static IReadOnlyList<IReadOnlyList<CostLine>> WaysFrom(GameConfig config, Tier tier)
    {
        GrowthStep[] steps = [.. config.Tables.GrowthStepTable.All.Where(step => step.From == tier)];
        if (steps.Length > 1) throw new InvalidOperationException($"growth.json has {steps.Length} steps from {tier} on, such as {steps[1].Id}, and only one could count");
        return steps is [var step] ? [Line(step.Costs), .. step.OrCosts.Select(Line)] : [];
    }

    private static CostLine[] Line(IReadOnlyList<Cost> costs) =>
        [.. costs.Select(cost => new CostLine(cost.Count, cost.Id.Length > 0 ? cost.Id : null, cost.ByElement?.All().ToDictionary(pair => ElementOf(pair.Key), pair => pair.Value), cost.OfUnit))];
}
