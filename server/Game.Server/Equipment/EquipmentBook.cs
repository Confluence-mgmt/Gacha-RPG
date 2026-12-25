using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Wallet;

namespace Game.Server.Equipment;

/// <summary>The rules of equipment with the items and units of one config, and what a screen shows of them. Adds no rule: it only asks ItemWorkshop.</summary>
public sealed class EquipmentBook
{
    private static readonly ConditionalWeakTable<GameConfig, EquipmentBook> Books = [];

    private readonly EquipmentTerms terms;
    private readonly Dictionary<string, (ItemKind Kind, byte[] Text)> kinds;
    private readonly Dictionary<string, UnitSlot[]> slots;
    private readonly string[] unknownStones;
    private readonly byte[] rulesText;

    /// <exception cref="ArgumentException">The rules, an item, a unit or a price are broken.</exception>
    public EquipmentBook(EquipmentTerms terms, GameConfig config)
    {
        this.terms = terms;
        var tables = config.Tables;
        kinds = tables.EquipmentTable.All.ToDictionary(item => item.Id, item =>
        {
            var skill = tables.SkillTable.FindById(item.Skill);
            var effects = skill.Effects.Select(applied => tables.EffectTable.FindById(applied.Effect));
            return (new ItemKind(item.Id, item.Stars, TypeOf(item.Type), new(item.Stats.Hp, item.Stats.Atk, item.Stats.Def), skill.CooldownMs, skill.PowerBp ?? 0),
                JsonSerializer.SerializeToUtf8Bytes(new { item, skill, effects }));
        }, StringComparer.Ordinal);
        Rules = new(terms.Rules, kinds.Values.Select(kind => kind.Kind));
        slots = tables.UnitTable.All.ToDictionary(unit => unit.Id, unit => unit.Slots.Select(slot => new UnitSlot(TypeOf(slot.Type), slot.Start, slot.Max)).ToArray(), StringComparer.Ordinal);
        foreach (var unit in slots.Values) Rules.Check(unit);

        var prices = terms.Rules.Stars.SelectMany(line => line.Levels).SelectMany(level => level.Cost).Concat(terms.Rules.Recipes.SelectMany(recipe => recipe.Cost));
        string[] unknown = [.. Unknown(prices.SelectMany(line => line.ByType?.Values ?? [line.Item!]))];
        if (unknown.Length > 0) throw new ArgumentException($"Prices of equipment name what the config does not have: {string.Join(", ", unknown)}", nameof(terms));
        if (terms.Rules.MostCraftedAtOnce > PlayerBox.MostThings) throw new ArgumentException($"The box takes {PlayerBox.MostThings} things at once, not {terms.Rules.MostCraftedAtOnce}", nameof(terms));
        if (terms.RecipeStarts.Keys.FirstOrDefault(id => terms.Rules.Recipes.All(recipe => recipe.Id != id)) is { } nothing)
            throw new ArgumentException($"There is a start for {nothing}, which is no recipe", nameof(terms));
        unknownStones = [.. Unknown(terms.Rules.BreakStones.Values)];
        rulesText = JsonSerializer.SerializeToUtf8Bytes(terms.Rules);

        IEnumerable<string> Unknown(IEnumerable<string> items) => items.Distinct(StringComparer.Ordinal).Where(item => !WalletItems.IsKnown(config, item));
    }

    public ItemWorkshop Rules { get; }

    /// <summary>No level but the first has a price.</summary>
    public bool EnhancingClosed => terms.Rules.Stars.All(line => line.Levels.Count == 1);

    /// <summary>A stone that is no material: nobody can have it, and its price must not be shown.</summary>
    public bool StonesClosed => unknownStones.Length > 0;

    /// <summary>One for each config.</summary>
    public static EquipmentBook Of(GameConfig config) => Books.GetValue(config, c => new(EquipmentTerms.From(c), c));

    /// <summary>For the log: what players cannot do because something is missing.</summary>
    public IEnumerable<string> Closed(bool noChapters)
    {
        if (EnhancingClosed) yield return "enhancing is closed, the config has no levels with prices";
        if (StonesClosed) yield return $"limit breaks with stones are closed, the config has no material {string.Join(", ", unknownStones)}";
        if (terms.Rules.Recipes.Count == 0) yield return "crafting is closed, the config has no recipes";
        else if (noChapters && terms.Rules.Recipes.Any(recipe => recipe.AfterChapter > 0)) yield return "recipes that wait for a chapter are closed, nothing saves which chapters are won";
    }

    public EquipUnit Unit(BoxUnit unit) => new(
        unit.Id, slots.GetValueOrDefault(unit.Unit) ?? throw new InvalidOperationException($"A player has the unit \"{unit.Unit}\", which is not in the config"), unit.State.Breaks);

    /// <summary>
    /// Stands for what the player saw: the rules with all prices, the content of the item, how far it has grown and who wears it.
    /// The way of ETag and If-Match (RFC 9110, 13.1.1). It protects no secret, a wrong one is only refused.
    /// </summary>
    public string Mark(OwnedItem item) => Mark(KindOf(item.Kind).Text, new { item.Id, item.State, item.Worn });

    /// <summary>The same for the slots of a unit and the items in them.</summary>
    /// <param name="items">At least all that it wears.</param>
    public string Mark(EquipUnit unit, IEnumerable<OwnedItem> items) => Mark([], new { unit, Worn = InSlots(unit, items).Select(item => item is null ? "" : Mark(item)) });

    /// <summary>The same for a recipe.</summary>
    /// <param name="times">How often this player used it. Without that a second tap would look like the first.</param>
    public string Mark(Recipe recipe, long times) => Mark(KindOf(recipe.Makes).Text, new { recipe.Id, times });

    public ItemLook Look(OwnedItem item)
    {
        var kind = KindOf(item.Kind).Kind;
        return new() { Item = item.ToInfo(), Seen = Mark(item), Type = TypeOf(kind.Type), Stars = kind.Stars, Numbers = Show(Rules.NumbersOf(item.Kind, item.State)) };
    }

    /// <param name="items">At least all that it wears.</param>
    public UnitSlotsLook Look(EquipUnit unit, IReadOnlyList<OwnedItem> items) => new()
    {
        UnitId = unit.Id,
        Seen = Mark(unit, items),
        Slots = [.. unit.Slots.Zip(InSlots(unit, items), (slot, item) => new SlotLook
        {
            Type = TypeOf(slot.Type),
            Stars = Rules.StarsOf(slot, unit.Breaks),
            StarsAtMost = slot.Max,
            Item = item is null ? null : Look(item),
        })],
    };

    /// <param name="items">All that the player has.</param>
    public WearChoice[] Choices(EquipUnit unit, IReadOnlyList<OwnedItem> items)
    {
        // The rules look at what the unit wears, for every item and slot. So not at the whole box each time.
        OwnedItem[] worn = [.. items.Where(item => item.Worn?.Unit == unit.Id)];
        return
        [
            .. items.Where(item => unit.Slots.Any(slot => slot.Type == KindOf(item.Kind).Kind.Type)).Select(item => new WearChoice
            {
                Item = Look(item),
                Slots = [.. unit.Slots.Select((_, slot) => Rules.Equip(unit, slot, item, worn).Refused is { } reason ? CodeOf(reason) : "")],
            }),
        ];
    }

    /// <param name="items">All that the player has.</param>
    public ItemScreen Screen(OwnedItem item, IReadOnlyList<OwnedItem> items, Func<string, long> held)
    {
        var maxLevel = Rules.MaxLevelOf(item.Kind);
        var maxBreaks = terms.Rules.MaxBreaks;
        var copies = items.Where(copy => copy.Kind == item.Kind && copy.Id != item.Id).Select(copy => (Copy: copy, Answer: Rules.LimitBreak(item, [copy])))
            .OrderBy(line => line.Answer.Refused is not null).ThenBy(line => line.Copy.State.Breaks).ThenBy(line => line.Copy.State.Level).ThenBy(line => line.Copy.Id).ToArray();
        return new()
        {
            Item = Look(item),
            MaxLevel = maxLevel,
            Levels = [.. Above(item.State.Level, maxLevel).Select(level => (level, Rules.Enhance(item, level, held)))
                .Select(step => new ItemLevelStep { Level = step.level, Needs = Needs(step.Item2.Shown!.Costs, held), After = Show(step.Item2.Shown.NumbersAfter) })],
            MaxBreaks = maxBreaks,
            Breaks = [.. Above(item.State.Breaks, maxBreaks).Select(breaks => (breaks, Rules.LimitBreakWithStones(item, breaks - item.State.Breaks, held).Shown!))
                .Select(step => new ItemBreakStep { Breaks = step.breaks, Stones = StonesClosed ? [] : Needs(step.Item2.Costs, held), After = Show(step.Item2.NumbersAfter) })],
            Copies = [.. copies.Take(ItemScreen.MostCopies).Select(line => new ItemCopy
            {
                Item = Look(line.Copy),
                Why = line.Answer.Refused is { } reason ? CodeOf(reason) : "",
                Gives = line.Answer.Change is { } gives ? gives.After.Breaks - item.State.Breaks : 0,
                LostBreaks = line.Answer.Change?.Used[0].LostBreaks ?? 0,
            })],
            MoreCopies = copies.Length > ItemScreen.MostCopies,
        };

        static IEnumerable<int> Above(int now, int most) => Enumerable.Range(now + 1, Math.Max(0, most - now));
    }

    /// <summary>Null: there is none, or it is still to come. Nobody may learn which of the two.</summary>
    public Recipe? Recipe(string? id, DateTimeOffset now) => Recipes(now).FirstOrDefault(recipe => recipe.Id == id);

    public IEnumerable<Recipe> Recipes(DateTimeOffset now) => terms.Rules.Recipes.Where(recipe => !terms.RecipeStarts.TryGetValue(recipe.Id, out var start) || start <= now);

    public RecipeLook Look(Recipe recipe, long times, int chaptersWon, Func<string, long> held)
    {
        var kind = KindOf(recipe.Makes).Kind;
        // Asked as if the chapter were won, because the price is shown before that too.
        var one = Rules.Craft(recipe.Id, 1, Math.Max(chaptersWon, recipe.AfterChapter), held).Shown!;
        var open = chaptersWon >= recipe.AfterChapter;
        return new()
        {
            Recipe = recipe.Id,
            Seen = Mark(recipe, times),
            Makes = recipe.Makes,
            Type = TypeOf(kind.Type),
            Stars = kind.Stars,
            Numbers = Show(Rules.NumbersOf(one.Kind, one.State)),
            AfterChapter = recipe.AfterChapter,
            Open = open,
            Needs = Needs(one.Costs, held),
            Most = open ? (int)Math.Min(terms.Rules.MostCraftedAtOnce, one.Costs.Min(cost => held(cost.Item) / cost.Count)) : 0,
        };
    }

    public static ItemNumbersInfo Show(ItemNumbers numbers) => new()
    {
        Hp = numbers.Stats.Hp,
        Atk = numbers.Stats.Atk,
        Def = numbers.Stats.Def,
        StrengthBp = numbers.StrengthBp,
        PowerBp = numbers.PowerBp,
        CooldownMs = numbers.CooldownMs,
    };

    public static string CodeOf(EquipRefusal reason) => reason switch
    {
        EquipRefusal.UnknownSlot => EquipmentErrorCodes.UnknownSlot,
        EquipRefusal.WrongType => EquipmentErrorCodes.WrongType,
        EquipRefusal.TooManyStars => EquipmentErrorCodes.TooManyStars,
        EquipRefusal.WornByOther => EquipmentErrorCodes.WornByOther,
        EquipRefusal.AlreadyThere => EquipmentErrorCodes.AlreadyThere,
        EquipRefusal.SameKindTwice => EquipmentErrorCodes.SameKindTwice,
        EquipRefusal.SlotEmpty => EquipmentErrorCodes.SlotEmpty,
        EquipRefusal.LevelReached => EquipmentErrorCodes.LevelReached,
        EquipRefusal.MaxLevel => EquipmentErrorCodes.MaxLevel,
        EquipRefusal.MaxBreaks => EquipmentErrorCodes.MaxBreaks,
        EquipRefusal.BadCount => EquipmentErrorCodes.BadCount,
        EquipRefusal.SameItem => EquipmentErrorCodes.SameItem,
        EquipRefusal.OtherKind => EquipmentErrorCodes.OtherKind,
        EquipRefusal.Locked => BoxErrorCodes.ItemLocked,
        EquipRefusal.Worn => BoxErrorCodes.ItemWorn,
        EquipRefusal.UnknownRecipe => EquipmentErrorCodes.UnknownRecipe,
        EquipRefusal.ChapterNotWon => EquipmentErrorCodes.ChapterNotWon,
        EquipRefusal.NotEnough => WalletErrorCodes.NotEnough,
        _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "a new reason"),
    };

    // By name, so that the numbers of the lists may differ.
    private static EquipType TypeOf(SlotType type) => Enum.Parse<EquipType>(type.ToString());

    private static ItemType TypeOf(EquipType type) => Enum.Parse<ItemType>(type.ToString());

    private static ItemNeed[] Needs(IEnumerable<ItemAmount> costs, Func<string, long> held) =>
    [
        .. costs.Select(cost => new ItemNeed { Item = cost.Item, Count = cost.Count, Have = held(cost.Item), Missing = Math.Max(0, cost.Count - held(cost.Item)) }),
    ];

    private static OwnedItem?[] InSlots(EquipUnit unit, IEnumerable<OwnedItem> items)
    {
        var worn = items.Where(item => item.Worn?.Unit == unit.Id).ToDictionary(item => item.Worn!.Slot);
        return [.. unit.Slots.Select((_, slot) => worn.GetValueOrDefault(slot))];
    }

    private (ItemKind Kind, byte[] Text) KindOf(string kind) =>
        kinds.TryGetValue(kind, out var found) ? found : throw new InvalidOperationException($"A player has the item \"{kind}\", which is not in the config");

    private string Mark<T>(byte[] content, T seen)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(rulesText);
        hash.AppendData(content);
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(seen));
        return Convert.ToHexStringLower(hash.GetHashAndReset().AsSpan(0, 8));
    }
}
