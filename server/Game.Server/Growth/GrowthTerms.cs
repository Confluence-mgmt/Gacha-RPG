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

    /// <summary>Levels, prices, boosts and tokens stand in growth.json, the fragment at each unit. Luck (spec 10) is not in the config yet.</summary>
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
                BreakStone = rules.BreakStone,
                DupeToken = rules.DupeToken,
            },
            Luck = new()
            {
                ChancePerLuckBp = 100,
                SureFrom = null,
                Steps = [new(100, 2), new(120, 3), new(140, 4), new(160, 5), new(180, 6), new(200, 7), new(250, 8), new(300, 9)],
                HostCounts = 300,
                GuestCounts = 100,
                MostGuests = 3,
                RoomSlots = 15,
                Caps = [new(Stars: 3, Summoned: 60, Farmed: 60), new(4, 80, 80), new(5, 300, 120)],
                StartLowest = 1,
                StartHighest = 5,
                PerGem = 1,
            },
            Fragment = unit => unit.Fragment,
            // The validator wants a way to get every unit. If it is none of these, it is a reward.
            Farmed = unit => !unit.Starter && unit.Unearnable is null && !config.Tables.BannerTable.All.Any(banner => banner.Featured == unit.Id || banner.Pool.Contains(unit.Id)),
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
