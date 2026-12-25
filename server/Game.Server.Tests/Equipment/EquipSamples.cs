using Game.Server.Equipment;

namespace Game.Server.Tests.Equipment;

/// <summary>The numbers of the spec, made-up ones where it has none, and a second set in which every number is another one.</summary>
internal static class EquipSamples
{
    public static EquipRules Rules { get; } = new()
    {
        SlotCount = 3,
        SlotsFullAtBreaks = 5,
        SameKindTwice = false,
        Stars =
        [
            new(3, [.. Enumerable.Range(1, 10).Select(level => Level(level, 1, 100))]),
            new(4, [.. Enumerable.Range(1, 10).Select(level => Level(level, 2, 200))]),
            new(5, [.. Enumerable.Range(1, 10).Select(level => Level(level, 3, 500))]),
        ],
        MaxBreaks = 10,
        CooldownPerBreakBp = 300,
        BreakStones = Each("stone"),
        StonesPerBreak = 1,
        CopyBreaksCount = false,
        Recipes =
        [
            new("craft_sword", "sword", 1, [new(20, ByType: Each("ore")), new(5, "core"), new(3, "core"), new(10_000, "gold")]),
            new("craft_twig", "twig", 0, [new(2, "wood")]),
        ],
        MostCraftedAtOnce = 99,
    };

    /// <summary>In any order where order does not matter.</summary>
    public static EquipRules OddRules { get; } = new()
    {
        SlotCount = 2,
        SlotsFullAtBreaks = 3,
        SameKindTwice = true,
        Stars =
        [
            new(6, [new(1, 7_000, 9_000, []), new(2, 7_000, 9_500, [new(7, "dust")]), new(3, 11_111, 12_345, [new(2, "dust"), new(9, ByType: Each("shard"))])]),
            new(2, [new(1, 10_000, 10_000, [])]),
        ],
        MaxBreaks = 4,
        CooldownPerBreakBp = 1_111,
        BreakStones = Each("odd"),
        StonesPerBreak = 6,
        CopyBreaksCount = true,
        Recipes = [new("odd_recipe", "horn", 7, [new(int.MaxValue, "dust")])],
        MostCraftedAtOnce = int.MaxValue,
    };

    public static ItemKind Sword { get; } = new("sword", 5, EquipType.Physical, new(100, 250, 33), 40_000, 75_000);

    public static ItemKind Horn { get; } = new("horn", 6, EquipType.Support, new(1_000, 7, 0), 1_001, 333);

    public static ItemKind[] Kinds { get; } =
    [
        Sword, new("giant", 5, EquipType.Defense, new(20_000, 0, 0), 30_000, 0), new("axe", 5, EquipType.Physical, new(0, 1, 0), 30_000, 60_000), new("wand", 5, EquipType.Magic, new(0, 1, 0), 30_000, 60_000),
        new("balm3", 3, EquipType.Heal, new(1, 0, 0), 30_000, 0), new("balm4", 4, EquipType.Heal, new(1, 0, 0), 30_000, 0), new("balm5", 5, EquipType.Heal, new(1, 0, 0), 30_000, 0),
        new("twig", 3, EquipType.Physical, new(0, 0, 0), 20_000, 1), new("shield", 4, EquipType.Defense, new(0, 0, 1), 30_000, 0),
        new("flag3", 3, EquipType.Support, new(0, 0, 0), 30_000, 0), new("flag4", 4, EquipType.Support, new(0, 0, 0), 30_000, 0), new("flag5", 5, EquipType.Support, new(0, 0, 0), 30_000, 0),
    ];

    public static ItemWorkshop Spec { get; } = new(Rules, Kinds);

    public static ItemWorkshop Odd { get; } = new(OddRules, [Horn, new("reed", 2, EquipType.Support, new(1, 1, 1), 50, 0)]);

    /// <summary>The example of section 8.</summary>
    public static UnitSlot[] Slots { get; } = [new(EquipType.Magic, 5, 5), new(EquipType.Heal, 3, 5), new(EquipType.Support, 2, 4)];

    public static UnitSlot[] Fighter { get; } = [new(EquipType.Physical, 5, 5), new(EquipType.Physical, 3, 5), new(EquipType.Magic, 5, 5)];

    public static EquipUnit Unit(int breaks = 0, UnitSlot[]? slots = null, long id = 1) => new(id, slots ?? Slots, breaks);

    public static OwnedItem Item(long id, string kind, int level = 1, int breaks = 0, bool locked = false, WornAt? worn = null) =>
        new(id, kind, new(level, breaks), locked, worn);

    public static long Rich(string item) => long.MaxValue;

    /// <summary>These and nothing else.</summary>
    public static Func<string, long> Has(params ItemAmount[] items) => item => items.Where(have => have.Item == item).Sum(have => have.Count);

    public static Dictionary<EquipType, string> Each(string what) => Enum.GetValues<EquipType>().ToDictionary(type => type, type => $"{what}_{type}".ToLowerInvariant());

    /// <summary>Stats from 100% to 190%, strength from 100% to 145%.</summary>
    private static LevelLine Level(int level, int ore, int gold) =>
        new(level, 9_000 + (1_000 * level), 9_500 + (500 * level), level == 1 ? [] : [new(ore * level, ByType: Each("ore")), new(gold, "gold")]);
}
