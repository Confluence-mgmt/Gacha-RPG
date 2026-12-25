using Game.Server.Summon;

namespace Game.Server.Tests.Summon;

/// <summary>The banners of the spec, sections 9.1 to 9.3, until they are in /config, and numbers that a test can foresee.</summary>
internal static class SummonSamples
{
    public const string Star = "u_featured";
    public const int Multi = 11;

    public static SummonRules LimitedRules { get; } = new()
    {
        Id = "limited_test",
        Tiers =
        [
            new(PullTier.Ascended, 160, ["u_asc_1", "u_asc_2", "u_asc_3"]),
            new(PullTier.Star5, 540, ["u_five_1", "u_five_2", "u_five_3", "u_five_4", "u_five_5", "u_five_6", "u_five_7"]),
            new(PullTier.Star4, 9_300, ["u_four_1", "u_four_2"]),
        ],
        Featured = Star,
        FeaturedShareBp = 5_000,
        SoftFrom = 60,
        SoftStepBp = 600,
        HardAt = 70,
        MultiCount = Multi,
        MultiFloor = PullTier.Star5,
        ChoiceAfter = null,
    };

    public static SummonRules StandardRules { get; } = LimitedRules with
    {
        Id = "standard_test",
        Tiers = [new(PullTier.Star4, 9_300, ["u_four_1", "u_four_2"]), new(PullTier.Star5, 700, ["u_five_1", "u_five_2"])],
        Featured = null,
        FeaturedShareBp = 0,
        SoftFrom = 0,
        SoftStepBp = 0,
        HardAt = null,
        ChoiceAfter = 60,
    };

    public static SummonRules EquipmentRules { get; } = LimitedRules with
    {
        Id = "equipment_test",
        Tiers = [new(PullTier.Star5, 300, ["e_five"]), new(PullTier.Star4, 2_000, ["e_four"]), new(PullTier.Star3, 7_700, ["e_three_1", "e_three_2"])],
        Featured = "e_featured",
        SoftFrom = 33,
        SoftStepBp = 800,
        HardAt = 40,
        MultiFloor = PullTier.Star3,
    };

    public static SummonBanner Limited { get; } = new(LimitedRules);

    public static SummonBanner Standard { get; } = new(StandardRules);

    public static SummonBanner Equipment { get; } = new(EquipmentRules);

    public static TheoryData<string> All => [Limited.Id, Standard.Id, Equipment.Id];

    public static SummonBanner Named(string id) => new[] { Limited, Standard, Equipment }.Single(banner => banner.Id == id);

    public static SummonCounters Since(int pulls, bool featuredSure = false) => SummonCounters.New with { SinceBest = pulls, FeaturedSure = featuredSure };

    /// <summary>The unluckiest number there is, every time.</summary>
    public static int Unlucky(int limit) => limit - 1;

    /// <summary>The luckiest number there is, every time.</summary>
    public static int Lucky(int limit) => 0;

    /// <summary>These numbers, one after the other. Asking for more than there are fails.</summary>
    public static Func<int, int> InTurn(params int[] numbers)
    {
        var next = 0;
        return limit =>
        {
            var number = numbers[next++];
            Assert.InRange(number, 0, limit - 1);
            return number;
        };
    }
}
