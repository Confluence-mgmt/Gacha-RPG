using System.Globalization;
using Game.Config;

namespace Game.Server.Equipment;

/// <summary>How equipment works, as the config has it.</summary>
public sealed record EquipmentTerms
{
    public required EquipRules Rules { get; init; }

    /// <summary>Recipes that nobody may hear of before this moment. Those that are not in here are there from the start.</summary>
    public required IReadOnlyDictionary<string, DateTimeOffset> RecipeStarts { get; init; }

    /// <summary>All of it stands in equipment.json.</summary>
    /// <exception cref="InvalidOperationException">The config is from before its equipment had rules.</exception>
    public static EquipmentTerms From(GameConfig config)
    {
        var rules = config.Equipment ?? throw new InvalidOperationException("equipment.json has no \"rules\": this version is from before them, and nobody can use equipment with it");
        var recipes = config.Tables.CraftRecipeTable.All;
        return new()
        {
            Rules = new()
            {
                SlotCount = rules.Slots,
                SlotsFullAtBreaks = rules.SlotsFullAtBreaks,
                SameKindTwice = rules.SameKindTwice,
                Stars = [.. rules.Stars.Select(line => new StarLine(line.Stars, [.. line.Levels.Select((level, i) => new LevelLine(i + 1, level.StatBp, level.StrengthBp, Line(level.Costs)))]))],
                MaxBreaks = rules.MaxBreaks,
                CooldownPerBreakBp = rules.CooldownPerBreakBp,
                BreakStones = ByType(rules.BreakStones),
                StonesPerBreak = rules.StonesPerBreak,
                CopyBreaksCount = rules.CopyBreaksCount,
                Recipes = [.. recipes.Select(recipe => new Recipe(recipe.Id, recipe.Makes, recipe.AfterChapter, Line(recipe.Costs)))],
                MostCraftedAtOnce = rules.MostCraftedAtOnce,
            },
            RecipeStarts = recipes.Where(recipe => recipe.StartsAt is not null).ToDictionary(recipe => recipe.Id, recipe => DateTimeOffset.Parse(recipe.StartsAt!, CultureInfo.InvariantCulture)),
        };
    }

    // By name, so that the numbers of the lists may differ.
    internal static EquipType TypeOf(SlotType type) => Enum.Parse<EquipType>(type.ToString());

    private static Dictionary<EquipType, string> ByType(IdOfSlot ids) => ids.All().ToDictionary(pair => TypeOf(pair.Key), pair => pair.Value);

    private static CostLine[] Line(IReadOnlyList<Cost> costs) => [.. costs.Select(cost => new CostLine(cost.Count, cost.Id.Length > 0 ? cost.Id : null, cost.ByType is { } ids ? ByType(ids) : null))];
}
