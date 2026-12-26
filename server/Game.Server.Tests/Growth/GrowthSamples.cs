using Game.Server.Growth;

namespace Game.Server.Tests.Growth;

/// <summary>The numbers of the spec, until they are in /config, and a second set in which every number is another one.</summary>
internal static class GrowthSamples
{
    public static GrowthRules Rules { get; } = new()
    {
        XpFactor = 40,
        XpPowerTenths = 16,
        XpItems = [new("xp_small", 100, null), new("xp_big", 1_000, null), new("xp_fire", 1_000, UnitElement.Fire)],
        SameElementBp = 15_000,
        ItemLevelCap = 90,
        Tiers =
        [
            new(UnitTier.Star3, 40, 5, 0, [[new(10, ByElement: Each("small")), new(5, ByElement: Each("medium")), new(20_000, "gold")]]),
            new(UnitTier.Star4, 60, 5, 0, [[new(15, ByElement: Each("medium")), new(5, ByElement: Each("large")), new(60_000, "gold")]]),
            new(UnitTier.Star5, 70, 5, 0,
            [
                [new(30, "soul"), new(5, OfUnit: true), new(200_000, "gold")],
                [new(30, "soul"), new(150, "soul"), new(200_000, "gold")],
            ]),
            new(UnitTier.Awakened, 90, 5, 0, [[new(60, "soul"), new(10, "raid_core"), new(500_000, "gold")]]),
            new(UnitTier.Ascended, 120, 7, 1_000, []),
        ],
        Types =
        [
            new(UnitTier.Star4, UnitTier.Star5, 1), new(UnitTier.Star5, UnitTier.Star5, 10),
            new(UnitTier.Awakened, UnitTier.Awakened, 10), new(UnitTier.Ascended, UnitTier.Ascended, 50),
        ],
        StatLevel = 90,
        StatStartBp = 1_500,
        StatPerBreakBp = 400,
        BoostItems = [new("boost_hp", new(7, 0, 0)), new("boost_atk", new(0, 3, 0)), new("boost_atk_king", new(0, 9, 0)), new("boost_def", new(0, 0, 3))],
        BoostRoom = new(1_000, 375, 375),
        BoostStartBp = 4_000,
        BoostPerBreakBp = 1_200,
        MostBreaksAtOnce = 5,
        BreakStone = "break_stone",
        DupeToken = "dupe_token",
    };

    /// <summary>Three tiers only. Curve: 7 x L^0.5, so 7, 9, 12, 14, 15, 17, 18, 19, 21, 22, 23.</summary>
    public static GrowthRules OddRules { get; } = new()
    {
        XpFactor = 7,
        XpPowerTenths = 5,
        XpItems = [new("crumb", 5, null), new("loaf", 10, null), new("wet_loaf", 10, UnitElement.Water)],
        SameElementBp = 27_000,
        ItemLevelCap = 9,
        Tiers =
        [
            new(UnitTier.Ascended, 12, 4, 700, []),
            new(UnitTier.Star5, 5, 1, 100, [[new(2, "leaf")], [new(3, OfUnit: true), new(4, ByElement: Each("odd"))]]),
            new(UnitTier.Awakened, 8, 2, 300, [[new(9, "root")]]),
        ],
        Types = [new(UnitTier.Star4, UnitTier.Awakened, 6), new(UnitTier.Ascended, UnitTier.Ascended, 13)],
        StatLevel = 11,
        StatStartBp = 3_000,
        StatPerBreakBp = 250,
        BoostItems = [new("mixed", new(11, 2, 0))],
        BoostRoom = new(200, 40, 60),
        BoostStartBp = 5_000,
        BoostPerBreakBp = 1_000,
        MostBreaksAtOnce = 2,
        BreakStone = "odd_stone",
        DupeToken = "odd_token",
    };

    public static UnitGrowth Spec { get; } = Of(Rules);

    public static UnitGrowth Odd { get; } = Of(OddRules);

    /// <summary>The attacker of 7.4.</summary>
    public static GrowthUnit Kaeda { get; } = new("u01", UnitTier.Ascended, UnitElement.Fire, new(6_000, 3_100, 2_200), "giant_fire_fragment", Farmed: false);

    public static GrowthUnit OddUnit { get; } = new("odd_unit", UnitTier.Ascended, UnitElement.Water, new(1_000, 500, 90), "scale", Farmed: true);

    public static UnitStats NoBoosts { get; } = new(0, 0, 0);

    public static UnitGrowth Of(GrowthRules rules) => new(rules, (luck, duplicate, _, _) => luck + duplicate);

    public static OwnedUnit Unit(UnitTier tier, int level, int xp = 0, int breaks = 0, int luck = 0, UnitStats? boosts = null, GrowthUnit? kind = null, long id = 1) =>
        new(id, kind ?? Kaeda, new(tier, level, xp, breaks, luck, boosts ?? NoBoosts));

    public static long Rich(string item) => long.MaxValue;

    /// <summary>These and nothing else.</summary>
    public static Func<string, long> Has(params (string Item, long Count)[] items) =>
        item => items.Where(have => have.Item == item).Sum(have => have.Count);

    public static Dictionary<UnitElement, string> Each(string size) => Enum.GetValues<UnitElement>().ToDictionary(element => element, element => $"{size}_{element}".ToLowerInvariant());
}
