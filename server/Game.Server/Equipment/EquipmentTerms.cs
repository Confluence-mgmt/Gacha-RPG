using Game.Config;

namespace Game.Server.Equipment;

/// <summary>What /config does not say yet about equipment.</summary>
public sealed record EquipmentTerms
{
    public required EquipRules Rules { get; init; }

    /// <summary>Recipes that nobody may hear of before this moment. Those that are not in here are there from the start.</summary>
    public required IReadOnlyDictionary<string, DateTimeOffset> RecipeStarts { get; init; }

    /// <summary>
    /// The one place to change when the config has these (T-055). Slots, breaks and the 3%: spec 8. The two choices about
    /// copies: ruling R42. The names of the stones are ours. The spec has no numbers for levels and recipes, and none are made up
    /// here: with only level 1 and no recipe, enhancing and crafting are closed.
    /// </summary>
    /// <exception cref="InvalidOperationException">The config has prices that nobody reads yet.</exception>
    public static EquipmentTerms From(GameConfig config) => config.Tables.GrowthStepTable.Count == 0 ? Until : throw new InvalidOperationException(
        $"growth.json has steps, such as {config.Tables.GrowthStepTable.All[0].Id}, but equipment does not read them yet: read them in EquipmentTerms.From first");

    private static EquipmentTerms Until { get; } = new()
    {
        Rules = new()
        {
            SlotCount = 3,
            SlotsFullAtBreaks = 5,
            SameKindTwice = false,
            Stars = [.. new[] { 3, 4, 5 }.Select(stars => new StarLine(stars, [new(1, 10_000, 10_000, [])]))],
            MaxBreaks = 10,
            CooldownPerBreakBp = 300,
            BreakStones = Enum.GetValues<EquipType>().ToDictionary(type => type, type => $"stone_{type}".ToLowerInvariant()),
            StonesPerBreak = 1,
            CopyBreaksCount = false,
            Recipes = [],
            MostCraftedAtOnce = 1,
        },
        RecipeStarts = new Dictionary<string, DateTimeOffset>(),
    };
}
