using System.Collections.Frozen;

namespace Game.Server.Equipment;

/// <summary>
/// Works out wearing, enhancing, limit breaking and crafting. No database in here, and nothing is changed: the same call is
/// the preview and the change. What a player can ask wrongly is refused with a reason. An exception means broken content or a
/// broken caller. "held" says how many of a material the player has.
/// </summary>
public sealed class ItemWorkshop
{
    private const int Whole = 10_000;

    private static readonly EquipType[] Types = Enum.GetValues<EquipType>();

    private readonly EquipRules rules;
    private readonly FrozenDictionary<int, LevelLine[]> levels; // by stars, level 1 first
    private readonly FrozenDictionary<EquipType, string> stones;
    private readonly FrozenDictionary<string, Recipe> recipes;
    private readonly FrozenDictionary<string, ItemKind> kinds;

    /// <param name="rules">What /config says about equipment.</param>
    /// <param name="kinds">Every item there is.</param>
    /// <exception cref="ArgumentException">The rules and items do not fit together.</exception>
    public ItemWorkshop(EquipRules rules, IEnumerable<ItemKind> kinds)
    {
        this.rules = rules;
        Need(rules.SlotCount >= 1 && rules.SlotsFullAtBreaks >= 1, "no slots, or they never grow");
        Need(rules.MaxBreaks >= 1 && rules.StonesPerBreak >= 1 && rules.MostCraftedAtOnce >= 1, "a limit or price is below 1");
        Need(rules.CooldownPerBreakBp >= 1 && (long)rules.CooldownPerBreakBp * rules.MaxBreaks < Whole, "breaks do nothing, or leave no cooldown");
        Need(rules.BreakStones.Count == Types.Length && NamesEveryType(rules.BreakStones), "a type has no stone");
        Need(rules.BreakStones.Values.Distinct(StringComparer.Ordinal).Count() == Types.Length, "two types have the same stone");
        stones = rules.BreakStones.ToFrozenDictionary();

        Need(rules.Stars.Count > 0 && rules.Stars.DistinctBy(line => line.Stars).Count() == rules.Stars.Count, "no stars, or a number twice");
        foreach (var (stars, lines) in rules.Stars)
        {
            Need(stars >= 1 && lines.Count > 0, $"{stars} stars: not a number of stars, or no levels");
            for (var i = 0; i < lines.Count; i++)
            {
                var line = lines[i];
                Need(line.Level == i + 1, $"{stars} stars: the levels are not 1, 2, 3 and so on");
                Need(line.StatBp >= 0 && line.StrengthBp >= 1, $"{stars} stars, level {line.Level}: a number is too low");
                Need(i == 0 || (line.StatBp >= lines[i - 1].StatBp && line.StrengthBp >= lines[i - 1].StrengthBp), $"{stars} stars, level {line.Level}: worse than the one before");
                Need(i == 0 ? line.Cost.Count == 0 : GoodPrice(line.Cost), $"{stars} stars, level {line.Level}: no price or a broken one, or level 1 costs something");
            }
        }
        levels = rules.Stars.ToFrozenDictionary(line => line.Stars, line => line.Levels.Select(level => level with { Cost = Copy(level.Cost) }).ToArray());

        ItemKind[] all = [.. kinds];
        Need(all.DistinctBy(kind => kind.Id, StringComparer.Ordinal).Count() == all.Length, "an item is there twice");
        foreach (var kind in all)
        {
            Need(!string.IsNullOrWhiteSpace(kind.Id) && levels.ContainsKey(kind.Stars) && Enum.IsDefined(kind.Type), $"{kind.Id}: its id, stars or type do not fit");
            Need(kind.Stats is { Hp: >= 0, Atk: >= 0, Def: >= 0 } && kind.CooldownMs >= 1 && kind.PowerBp >= 0, $"{kind.Id}: a number is too low");
            var most = levels[kind.Stars][^1];
            var highest = Math.Max(Math.Max(kind.Stats.Hp, kind.Stats.Atk), kind.Stats.Def);
            Need(Fits(highest, most.StatBp) && Fits(kind.PowerBp, most.StrengthBp), $"{kind.Id}: too much to count at its last level");
        }
        this.kinds = all.ToFrozenDictionary(kind => kind.Id, StringComparer.Ordinal);

        Need(rules.Recipes.DistinctBy(recipe => recipe.Id, StringComparer.Ordinal).Count() == rules.Recipes.Count, "a recipe is there twice");
        Need(rules.Recipes.All(recipe => !string.IsNullOrWhiteSpace(recipe.Id) && recipe.AfterChapter >= 0), "a recipe has no id or a chapter below 0");
        Need(rules.Recipes.All(recipe => recipe.Makes != null && this.kinds.ContainsKey(recipe.Makes)), "a recipe makes an item that is not there");
        Need(rules.Recipes.All(recipe => GoodPrice(recipe.Cost)), "a recipe has no price or a broken one");
        recipes = rules.Recipes.ToFrozenDictionary(recipe => recipe.Id, recipe => recipe with { Cost = Copy(recipe.Cost) }, StringComparer.Ordinal);

        static void Need(bool good, string problem)
        {
            if (!good) throw new ArgumentException(problem, nameof(rules));
        }

        static bool Fits(int written, int bp) => (long)written * bp / Whole <= int.MaxValue;

        static CostLine[] Copy(IReadOnlyList<CostLine> price) => [.. price.Select(line => line with { ByType = line.ByType?.ToFrozenDictionary() })];

        // With a sum that fits an int, no number of levels or crafted items below can overflow a long.
        static bool GoodPrice(IReadOnlyList<CostLine> price) =>
            price.Count > 0 && price.All(GoodLine) && price.Sum(line => (long)line.Count) <= int.MaxValue;

        static bool GoodLine(CostLine line) => line.Count >= 1 && (line.Item, line.ByType) switch
        {
            ({ } item, null) => !string.IsNullOrWhiteSpace(item),
            (null, { } items) => NamesEveryType(items),
            _ => false,
        };

        static bool NamesEveryType(IReadOnlyDictionary<EquipType, string> items) =>
            Array.TrueForAll(Types, type => !string.IsNullOrWhiteSpace(items.GetValueOrDefault(type)));
    }

    public int MaxLevelOf(string kind) => LevelsOf(kind).Length;

    /// <summary>The most stars an item in this slot can have now.</summary>
    public int StarsOf(UnitSlot slot, int unitBreaks)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(unitBreaks);
        var steps = Math.Min(unitBreaks, rules.SlotsFullAtBreaks);
        return slot.Start + (int)((long)(slot.Max - slot.Start) * steps / rules.SlotsFullAtBreaks);
    }

    /// <summary>
    /// Exactly what goes into a battle. Stats and power are rounded down, the cooldown up, so it is never shorter than promised.
    /// An item above a limit, because that was lowered later, counts as at the limit.
    /// </summary>
    public ItemNumbers NumbersOf(string kind, ItemState state)
    {
        if (!kinds.TryGetValue(kind, out var item)) throw new ArgumentException($"{kind}: there is no such item", nameof(kind));
        if (state.Level < 1 || state.Breaks < 0) throw new ArgumentException($"{state} cannot be", nameof(state));
        var lines = levels[item.Stars];
        var line = lines[Math.Min(state.Level, lines.Length) - 1];
        var left = Whole - ((long)Math.Min(state.Breaks, rules.MaxBreaks) * rules.CooldownPerBreakBp);
        var cooldown = ((item.CooldownMs * left) + Whole - 1) / Whole;
        return new(new(Part(item.Stats.Hp, line.StatBp), Part(item.Stats.Atk, line.StatBp), Part(item.Stats.Def, line.StatBp)), line.StrengthBp, Part(item.PowerBp, line.StrengthBp), (int)cooldown);

        static int Part(int written, int bp) => (int)((long)written * bp / Whole);
    }

    /// <summary>Call it for the slots of every unit when the content is loaded.</summary>
    /// <exception cref="ArgumentException">The slots do not fit the rules.</exception>
    public void Check(IReadOnlyList<UnitSlot> slots)
    {
        var most = levels.Keys.Max();
        if (slots.Count != rules.SlotCount || !slots.All(slot => Enum.IsDefined(slot.Type) && slot.Start >= 1 && slot.Start <= slot.Max && slot.Max <= most))
            throw new ArgumentException("the number of slots, a type or the stars do not fit", nameof(slots));
    }

    /// <summary>Puts an item into a slot. What was in there is taken off.</summary>
    /// <param name="owned">At least all that this unit wears. More does no harm.</param>
    /// <param name="takeFromOther">The player agreed to take it from the unit that wears it.</param>
    public EquipAnswer<WearChange> Equip(EquipUnit unit, int slot, OwnedItem item, IEnumerable<OwnedItem> owned, bool takeFromOther = false)
    {
        Check(item);
        OwnedItem[] all = [.. owned];
        var worn = WornBy(unit, all);
        if (Array.Exists(all, other => other.Id == item.Id && other.Worn != item.Worn)) throw new ArgumentException($"item {item.Id} is in two places", nameof(owned));
        if (slot < 0 || slot >= unit.Slots.Count) return Refuse<WearChange>(EquipRefusal.UnknownSlot);
        var to = new WornAt(unit.Id, slot);
        if (item.Worn == to) return Refuse<WearChange>(EquipRefusal.AlreadyThere);
        var kind = kinds[item.Kind];
        if (kind.Type != unit.Slots[slot].Type) return Refuse<WearChange>(EquipRefusal.WrongType);
        if (kind.Stars > StarsOf(unit.Slots[slot], unit.Breaks)) return Refuse<WearChange>(EquipRefusal.TooManyStars);
        if (!rules.SameKindTwice && worn.Any(other => other.Id != item.Id && other.Worn != to && other.Kind == item.Kind))
            return Refuse<WearChange>(EquipRefusal.SameKindTwice);
        if (item.Worn is { } from && from.Unit != unit.Id && !takeFromOther) return Refuse<WearChange>(EquipRefusal.WornByOther);
        return new(null, new([.. worn.Where(other => other.Worn == to).Select(other => new ItemMove(other.Id, to, null)), new(item.Id, item.Worn, to)]), []);
    }

    /// <param name="owned">At least all that this unit wears. More does no harm.</param>
    public EquipAnswer<WearChange> TakeOff(EquipUnit unit, int slot, IEnumerable<OwnedItem> owned)
    {
        var worn = WornBy(unit, owned);
        if (slot < 0 || slot >= unit.Slots.Count) return Refuse<WearChange>(EquipRefusal.UnknownSlot);
        var item = Array.Find(worn, other => other.Worn!.Slot == slot);
        return item == null ? Refuse<WearChange>(EquipRefusal.SlotEmpty) : new(null, new([new(item.Id, item.Worn, null)]), []);
    }

    /// <summary>Raises an item to this level and pays every level on the way.</summary>
    public EquipAnswer<ItemChange> Enhance(OwnedItem item, int toLevel, Func<string, long> held)
    {
        Check(item);
        var lines = LevelsOf(item.Kind);
        if (item.State.Level >= lines.Length || toLevel > lines.Length) return Refuse<ItemChange>(EquipRefusal.MaxLevel);
        if (toLevel <= item.State.Level) return Refuse<ItemChange>(EquipRefusal.LevelReached);
        var costs = Sum(lines[item.State.Level..toLevel].SelectMany(line => line.Cost), kinds[item.Kind].Type);
        return Changed(item, item.State with { Level = toLevel }, costs, [], held);
    }

    /// <summary>Uses up copies, which can have any level. Refused as a whole when one of them may not be used or would be for nothing.</summary>
    public EquipAnswer<ItemChange> LimitBreak(OwnedItem item, IReadOnlyList<OwnedItem> copies)
    {
        Check(item);
        foreach (var copy in copies) Check(copy);
        if (copies.Count == 0) return Refuse<ItemChange>(EquipRefusal.BadCount);
        if (copies.Any(copy => copy.Id == item.Id) || copies.DistinctBy(copy => copy.Id).Count() != copies.Count) return Refuse<ItemChange>(EquipRefusal.SameItem);
        if (copies.Any(copy => copy.Kind != item.Kind)) return Refuse<ItemChange>(EquipRefusal.OtherKind);
        if (copies.Any(copy => copy.Locked)) return Refuse<ItemChange>(EquipRefusal.Locked);
        if (copies.Any(copy => copy.Worn != null)) return Refuse<ItemChange>(EquipRefusal.Worn);
        // Looked at together, so their order makes no difference: none is used that the others make needless.
        var room = (long)rules.MaxBreaks - item.State.Breaks;
        var gives = copies.Sum(Gives);
        if (gives - copies.Min(Gives) >= room) return Refuse<ItemChange>(EquipRefusal.MaxBreaks);
        // What is over the limit is less than any one copy gives, so the first can name all of it.
        var over = Math.Max(0, gives - room);
        UsedItem[] used = [.. copies.OrderBy(copy => copy.Id).Select((copy, i) => new UsedItem(copy.Id, (int)(1L + copy.State.Breaks - Gives(copy) + (i == 0 ? over : 0))))];
        return Changed(item, item.State with { Breaks = (int)(item.State.Breaks + gives - over) }, [], used, _ => 0);

        long Gives(OwnedItem copy) => 1L + (rules.CopyBreaksCount ? copy.State.Breaks : 0);
    }

    /// <param name="breaks">How many, not how many stones.</param>
    public EquipAnswer<ItemChange> LimitBreakWithStones(OwnedItem item, int breaks, Func<string, long> held)
    {
        Check(item);
        if (breaks < 1) return Refuse<ItemChange>(EquipRefusal.BadCount);
        if (breaks > (long)rules.MaxBreaks - item.State.Breaks) return Refuse<ItemChange>(EquipRefusal.MaxBreaks);
        ItemAmount cost = new(stones[kinds[item.Kind].Type], (long)breaks * rules.StonesPerBreak);
        return Changed(item, item.State with { Breaks = item.State.Breaks + breaks }, [cost], [], held);
    }

    /// <param name="chaptersWon">The last chapter of the story that the player has won. 0: none.</param>
    public EquipAnswer<CraftChange> Craft(string? recipe, int count, int chaptersWon, Func<string, long> held)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(chaptersWon);
        if (recipe == null || !recipes.TryGetValue(recipe, out var found)) return Refuse<CraftChange>(EquipRefusal.UnknownRecipe);
        if (count < 1 || count > rules.MostCraftedAtOnce) return Refuse<CraftChange>(EquipRefusal.BadCount);
        if (chaptersWon < found.AfterChapter) return Refuse<CraftChange>(EquipRefusal.ChapterNotWon);
        ItemAmount[] costs = [.. Sum(found.Cost, kinds[found.Makes].Type).Select(cost => cost with { Count = cost.Count * count })];
        return Priced(new CraftChange(found.Makes, count, new(1, 0), costs), costs, held);
    }

    private static EquipAnswer<T> Refuse<T>(EquipRefusal reason)
        where T : class => new(reason, null, []);

    private static ItemAmount[] Sum(IEnumerable<CostLine> price, EquipType type) =>
    [
        .. price.GroupBy(line => line.Item ?? line.ByType![type], StringComparer.Ordinal)
            .Select(same => new ItemAmount(same.Key, same.Sum(line => (long)line.Count))),
    ];

    /// <summary>The only place that decides whether a price can be paid.</summary>
    private static EquipAnswer<T> Priced<T>(T change, ItemAmount[] costs, Func<string, long> held)
        where T : class
    {
        ItemAmount[] missing = [.. costs.Select(cost => cost with { Count = cost.Count - Math.Max(0, held(cost.Item)) }).Where(cost => cost.Count > 0)];
        return new(missing.Length > 0 ? EquipRefusal.NotEnough : null, change, missing);
    }

    private EquipAnswer<ItemChange> Changed(OwnedItem item, ItemState after, ItemAmount[] costs, UsedItem[] used, Func<string, long> held) =>
        Priced(new ItemChange(after, NumbersOf(item.Kind, item.State), NumbersOf(item.Kind, after), costs, used), costs, held);

    private LevelLine[] LevelsOf(string kind) => levels[kinds[kind].Stars];

    private OwnedItem[] WornBy(EquipUnit unit, IEnumerable<OwnedItem> owned)
    {
        Check(unit.Slots);
        ArgumentOutOfRangeException.ThrowIfNegative(unit.Breaks);
        OwnedItem[] worn = [.. owned.Where(item => item.Worn?.Unit == unit.Id)];
        if (worn.DistinctBy(item => item.Worn!.Slot).Count() != worn.Length) throw new ArgumentException($"unit {unit.Id} has two items in one slot", nameof(owned));
        return worn;
    }

    private void Check(OwnedItem item)
    {
        if (!kinds.ContainsKey(item.Kind)) throw new ArgumentException($"item {item.Id} is of a kind that is not there", nameof(item));
        if (item.State.Level < 1 || item.State.Breaks < 0) throw new ArgumentException($"item {item.Id} has a number that cannot be", nameof(item));
    }
}
