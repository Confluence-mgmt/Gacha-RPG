using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Text.Json;
using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Wallet;

namespace Game.Server.Equipment;

/// <summary>A step worked out but not done: the preview shows it, the step does it. There is only this one way for both.</summary>
/// <param name="Seen">The mark of all that it touches.</param>
/// <param name="Refused">The code. Null: it can be done.</param>
/// <param name="Step">For the player. Also there when only goods are missing.</param>
/// <param name="Change">What to save and to charge. Null when it cannot be done.</param>
public sealed record Plan<TStep, TChange>(string Seen, string? Refused, TStep? Step, TChange? Change)
    where TStep : class
    where TChange : class
{
    /// <summary>How many more are needed.</summary>
    public ItemCount[] Missing { get; init; } = [];
}

/// <summary>The rules of equipment with the items and units of one config, and what a screen shows of them. Adds no rule: it only asks ItemWorkshop.</summary>
public sealed class EquipmentBook
{
    private static readonly ConditionalWeakTable<GameConfig, EquipmentBook> Books = [];

    private readonly EquipmentTerms terms;
    private readonly Dictionary<string, (ItemKind Kind, string Content)> kinds;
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
                JsonSerializer.Serialize(new { item, skill, effects }));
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
        else
            foreach (var line in terms.Rules.Stars.Where(line => line.Levels.Count == 1)) yield return $"items with {line.Stars} stars cannot be enhanced, the config has only level 1 for them";
        if (StonesClosed) yield return $"limit breaks with stones are closed, the config has no material {string.Join(", ", unknownStones)}";
        if (terms.Rules.Recipes.Count == 0) yield return "crafting is closed, the config has no recipes";
        else if (noChapters && terms.Rules.Recipes.Any(recipe => recipe.AfterChapter > 0)) yield return "recipes that wait for a chapter are closed, nothing saves which chapters are won";
    }

    public EquipUnit Unit(BoxUnit unit) => new(
        unit.Id, slots.GetValueOrDefault(unit.Unit) ?? throw new InvalidOperationException($"A player has the unit \"{unit.Unit}\", which is not in the config"), unit.State.Breaks);

    /// <summary>What Equip does or shows, worked out from what there is.</summary>
    /// <param name="itemId">0: the slot is emptied.</param>
    /// <param name="item">Null: it is not there, or not of this player.</param>
    /// <param name="wearer">The unit that wears the item now. Null: none.</param>
    /// <param name="items">At least all that the two units wear.</param>
    public Plan<EquipStep, WearChange> Wear(EquipUnit unit, int slot, long itemId, OwnedItem? item, EquipUnit? wearer, IReadOnlyList<OwnedItem> items, bool takeFromOther)
    {
        var other = wearer?.Id == unit.Id ? null : wearer;
        var seen = Mark("Equip", new { slot, itemId, takeFromOther, unit, wears = Content(InSlots(unit, items)), item = Content([item]), other, otherWears = other is null ? null : Content(InSlots(other, items)) });
        if (itemId != 0 && item is null) return new(seen, ErrorCodes.NotFound, null, null);
        var answer = item is null ? Rules.TakeOff(unit, slot, items) : Rules.Equip(unit, slot, item, items, takeFromOther);
        if (answer.Change is not { } change) return new(seen, CodeOf(answer.Refused), null, null);

        var moved = change.Moves.ToDictionary(move => move.Item, move => move.To);
        OwnedItem[] after = [.. items.Select(owned => moved.TryGetValue(owned.Id, out var to) ? owned with { Worn = to } : owned)];
        return new(seen, null, new()
        {
            Unit = Look(unit, after),
            Moved = [.. change.Moves.Select(move => Look(after.First(owned => owned.Id == move.Item)))],
            TakenFrom = other is null ? null : Look(other, after),
        }, change);
    }

    /// <summary>The same for Enhance.</summary>
    public Plan<ItemStep, ItemChange> Enhance(OwnedItem item, int toLevel, Func<string, long> held)
    {
        var seen = Mark("Enhance", new { toLevel, item = Content([item]) });
        return EnhancingClosed ? new(seen, EquipmentErrorCodes.Closed, null, null) : Grow(seen, item, [], Rules.Enhance(item, toLevel, held), held);
    }

    /// <summary>The same for LimitBreakItem with stones.</summary>
    public Plan<ItemStep, ItemChange> LimitBreak(OwnedItem item, int breaks, Func<string, long> held)
    {
        var seen = Mark("Stones", new { breaks, item = Content([item]) });
        return StonesClosed ? new(seen, EquipmentErrorCodes.Closed, null, null) : Grow(seen, item, [], Rules.LimitBreakWithStones(item, breaks, held), held);
    }

    /// <summary>The same for LimitBreakItem with copies.</summary>
    /// <param name="found">In the order of the ids. Null: it is not there, or not of this player.</param>
    public Plan<ItemStep, ItemChange> LimitBreak(OwnedItem item, IReadOnlyList<long> ids, IReadOnlyList<OwnedItem?> found, Func<string, long> held)
    {
        var seen = Mark("Copies", new { ids, item = Content([item]), copies = Content(found) });
        OwnedItem[] copies = [.. found.OfType<OwnedItem>()];
        return copies.Length < ids.Count ? new(seen, ErrorCodes.NotFound, null, null) : Grow(seen, item, copies, Rules.LimitBreak(item, copies), held);
    }

    /// <summary>Why this item cannot be used up for the other one, whatever else is. Null: it can.</summary>
    public string? WhyNot(OwnedItem item, OwnedItem copy) => CodeOf(Rules.LimitBreak(item, [copy]).Refused);

    /// <summary>The same for Craft.</summary>
    /// <param name="times">How often this player used the recipe. Without that a second tap would look like the first.</param>
    /// <param name="places">How many more items the box takes.</param>
    public Plan<CraftStep, CraftChange> Craft(Recipe recipe, int count, long times, int places, int chaptersWon, Func<string, long> held)
    {
        var answer = Rules.Craft(recipe.Id, count, chaptersWon, held);
        var toMail = Math.Max(0, count - (long)Math.Max(0, places));
        var seen = Mark("Craft", new { recipe.Id, count, times, toMail, makes = kinds[recipe.Makes].Content });
        return new(seen, CodeOf(answer.Refused), answer.Shown is not { } shown ? null : new()
        {
            Makes = shown.Kind,
            Count = shown.Count,
            ToMail = (int)toMail,
            Price = Price(shown.Costs, held),
        }, answer.Change)
        { Missing = Counts(answer.Missing) };
    }

    public ItemLook Look(OwnedItem item)
    {
        var kind = KindOf(item.Kind).Kind;
        return new() { Item = item.ToInfo(), Type = TypeOf(kind.Type), Stars = kind.Stars, Numbers = Show(Rules.NumbersOf(item.Kind, item.State)) };
    }

    /// <param name="items">At least all that it wears.</param>
    public UnitSlotsLook Look(EquipUnit unit, IReadOnlyList<OwnedItem> items) => new()
    {
        UnitId = unit.Id,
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
        OwnedItem[] worn = [.. items.Where(item => item.Worn?.Unit == unit.Id)];
        var types = unit.Slots.Select(slot => slot.Type).ToHashSet();
        // The rules are asked once for each kind, free and worn by another unit: there is nothing else about such an item that
        // they look at. In a full box that is a few times and not thousands.
        var others = new Dictionary<(string Kind, bool Worn), string?[]>();
        return
        [
            .. items.Where(item => types.Contains(KindOf(item.Kind).Kind.Type)).Select(item => new WearChoice
            {
                Item = Look(item),
                Slots = item.Worn?.Unit == unit.Id ? Ask(item)
                    : others.TryGetValue((item.Kind, item.Worn is not null), out var known) ? known
                    : others[(item.Kind, item.Worn is not null)] = Ask(item),
            }),
        ];

        string?[] Ask(OwnedItem item) => [.. unit.Slots.Select((_, slot) => CodeOf(Rules.Equip(unit, slot, item, worn).Refused))];
    }

    /// <param name="items">All that the player has.</param>
    public GetItemReply Screen(OwnedItem item, IReadOnlyList<OwnedItem> items)
    {
        var copies = items.Where(copy => copy.Kind == item.Kind && copy.Id != item.Id).Select(copy => (Copy: copy, Refused: WhyNot(item, copy)))
            .OrderBy(line => line.Refused is not null).ThenBy(line => line.Copy.State.Breaks).ThenBy(line => line.Copy.State.Level).ThenBy(line => line.Copy.Id).ToArray();
        return new()
        {
            Item = Look(item),
            MaxLevel = Rules.MaxLevelOf(item.Kind),
            MaxBreaks = terms.Rules.MaxBreaks,
            Copies = [.. copies.Take(GetItemReply.MostCopies).Select(line => new ItemCopy { Item = Look(line.Copy), Refused = line.Refused })],
            MoreCopies = copies.Length > GetItemReply.MostCopies,
        };
    }

    /// <summary>Null: there is none, or it is still to come. Nobody may learn which of the two.</summary>
    public Recipe? Recipe(string? id, DateTimeOffset now) => Recipes(now).FirstOrDefault(recipe => recipe.Id == id);

    public IEnumerable<Recipe> Recipes(DateTimeOffset now) => terms.Rules.Recipes.Where(recipe => !terms.RecipeStarts.TryGetValue(recipe.Id, out var start) || start <= now);

    public RecipeLook Look(Recipe recipe, int chaptersWon, Func<string, long> held)
    {
        var kind = KindOf(recipe.Makes).Kind;
        // Asked as if the chapter were won, because the price is shown before that too.
        var one = Rules.Craft(recipe.Id, 1, Math.Max(chaptersWon, recipe.AfterChapter), held).Shown!;
        var open = chaptersWon >= recipe.AfterChapter;
        return new()
        {
            Recipe = recipe.Id,
            Makes = recipe.Makes,
            Type = TypeOf(kind.Type),
            Stars = kind.Stars,
            Numbers = Show(Rules.NumbersOf(one.Kind, one.State)),
            AfterChapter = recipe.AfterChapter,
            Open = open,
            Price = Price(one.Costs, held),
            Most = open ? (int)Math.Min(terms.Rules.MostCraftedAtOnce, one.Costs.Min(cost => held(cost.Item) / cost.Count)) : 0,
        };
    }

    private static ItemNumbersInfo Show(ItemNumbers numbers) => new()
    {
        Hp = numbers.Stats.Hp,
        Atk = numbers.Stats.Atk,
        Def = numbers.Stats.Def,
        StrengthBp = numbers.StrengthBp,
        PowerBp = numbers.PowerBp,
        CooldownMs = numbers.CooldownMs,
    };

    private static string? CodeOf(EquipRefusal? reason) => reason is { } known ? CodeOf(known) : null;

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

    private static NeedInfo[] Price(IEnumerable<ItemAmount> costs, Func<string, long> held) =>
    [
        .. costs.Select(cost => new NeedInfo { Item = cost.Item, Count = cost.Count, Have = held(cost.Item), Missing = Math.Max(0, cost.Count - held(cost.Item)) }),
    ];

    private static ItemCount[] Counts(IEnumerable<ItemAmount> amounts) => [.. amounts.Select(amount => new ItemCount { Item = amount.Item, Count = amount.Count })];

    private static OwnedItem?[] InSlots(EquipUnit unit, IEnumerable<OwnedItem> items)
    {
        var worn = items.Where(item => item.Worn?.Unit == unit.Id).ToDictionary(item => item.Worn!.Slot);
        return [.. unit.Slots.Select((_, slot) => worn.GetValueOrDefault(slot))];
    }

    private Plan<ItemStep, ItemChange> Grow(string seen, OwnedItem item, OwnedItem[] copies, EquipAnswer<ItemChange> answer, Func<string, long> held) => new(
        seen, CodeOf(answer.Refused), answer.Shown is not { } shown ? null : new()
        {
            Before = Show(shown.NumbersBefore),
            After = Look(item with { State = shown.After }),
            Price = Price(shown.Costs, held),
            Used = [.. shown.Used.Select(used =>
            {
                var copy = copies.First(copy => copy.Id == used.Id);
                return new UsedCopy { Item = copy.ToInfo(), Gives = 1 + copy.State.Breaks - used.LostBreaks, LostBreaks = used.LostBreaks };
            })],
        }, answer.Change)
    {
        Missing = Counts(answer.Missing),
    };

    private (ItemKind Kind, string Content) KindOf(string kind) =>
        kinds.TryGetValue(kind, out var found) ? found : throw new InvalidOperationException($"A player has the item \"{kind}\", which is not in the config");

    /// <summary>All there is to know about these items: of the player, and of the config.</summary>
    private object?[] Content(IEnumerable<OwnedItem?> items) => [.. items.Select(item => item is null ? null : new { item, KindOf(item.Kind).Content })];

    /// <summary>
    /// Stands for a step and all that it touches: what was asked, every unit and item with its content, and the rules with all
    /// prices. The way of ETag and If-Match (RFC 9110, 13.1.1). It protects no secret, a wrong one is only refused. How much the
    /// player has is not in it: the step itself sees to that, and more of it harms nobody.
    /// </summary>
    private string Mark<T>(string step, T touched)
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(rulesText);
        hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(new { step, touched }));
        return Convert.ToHexStringLower(hash.GetHashAndReset().AsSpan(0, 8));
    }
}
