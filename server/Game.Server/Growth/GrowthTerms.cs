using Game.Config;
using Game.Server.Box;
using Game.Server.Drops;

namespace Game.Server.Growth;

/// <summary>What /config does not say yet about growing.</summary>
public sealed record GrowthTerms
{
    public required GrowthRules Rules { get; init; }

    public required LuckRules Luck { get; init; }

    /// <summary>What the Giant Boss assigned to the unit drops.</summary>
    public required Func<Unit, string?> Fragment { get; init; }

    /// <summary>Not from a banner. It has another Luck cap.</summary>
    public required Func<Unit, bool> Farmed { get; init; }

    /// <summary>
    /// The one place to change when the config has these (T-055). Levels, prices, boosts and tokens: spec 7.2 to 7.5. Luck: spec 10.
    /// Ours, because the spec has none: the ids of the items, how much XP an item gives, and one fragment for each element until
    /// each unit names its boss.
    /// </summary>
    /// <exception cref="InvalidOperationException">The config has steps of growth, which nobody reads yet.</exception>
    public static GrowthTerms From(GameConfig config)
    {
        // Else the server would run with the prices below while everybody believes in those of the config.
        if (config.Tables.GrowthStepTable.Count > 0)
            throw new InvalidOperationException("growth.json has \"steps\", but the server does not read them yet: GrowthTerms.From has its own prices. Teach it to read them, or leave \"steps\" empty");
        var box = BoxRules.From(config);
        return new()
        {
            Rules = new()
            {
                XpFactor = 40,
                XpPowerTenths = 16,
                XpItems = [new("xp_small", 100, null), new("xp_big", 1_000, null), .. Enum.GetValues<UnitElement>().Select(element => new XpItem("xp" + Name(element), 1_000, element))],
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
                // A unit of 4 stars can evolve once more (7.2). For the others the type is the last tier.
                Types = [.. box.Duplicates.Select(line => new TypeLine(TierOf(line.Type), line.Type == Tier.Star4 ? UnitTier.Star5 : TierOf(line.Type), line.Tokens))],
                StatLevel = 90,
                StatStartBp = 1_500,
                StatPerBreakBp = 400,
                BoostItems =
                [
                    new("boost_hp", new(7, 0, 0)), new("boost_atk", new(0, 3, 0)), new("boost_def", new(0, 0, 3)),
                    new("boost_hp_king", new(22, 0, 0)), new("boost_atk_king", new(0, 9, 0)), new("boost_def_king", new(0, 0, 9)),
                ],
                BoostRoom = new(1_000, 375, 375),
                BoostStartBp = 4_000,
                BoostPerBreakBp = 1_200,
                BreakStone = "break_stone",
                DupeToken = box.DupeToken,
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
            Fragment = unit => $"giant{Name(ElementOf(unit.Element))}_fragment",
            // The validator wants a way to get every unit. If it is none of these, it is a reward.
            Farmed = unit => !unit.Starter && unit.Unearnable is null && !config.Tables.BannerTable.All.Any(banner => banner.Featured == unit.Id || banner.Pool.Contains(unit.Id)),
        };
    }

    // By name: the numbers of the two lists differ, and the config knows "neutral", which no unit is.
    internal static UnitTier TierOf(Tier tier) => Enum.Parse<UnitTier>(tier.ToString());

    internal static UnitElement ElementOf(Element element) => Enum.Parse<UnitElement>(element.ToString());

    private static string Name(UnitElement element) => "_" + element.ToString().ToLowerInvariant();

    private static Dictionary<UnitElement, string> Each(string size) => Enum.GetValues<UnitElement>().ToDictionary(element => element, element => size + Name(element));
}
