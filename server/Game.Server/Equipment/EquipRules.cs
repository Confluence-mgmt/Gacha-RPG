namespace Game.Server.Equipment;

// Spec section 8 as /config has it. Every number comes from there, none has a default here.

/// <summary>What an item is for, and what a slot takes. In the order of SlotType in the config.</summary>
public enum EquipType { Physical, Magic, Defense, Heal, Support }

public sealed record ItemStats(int Hp, int Atk, int Def);

/// <summary>A price line names either one material for every item, or one for each type.</summary>
public sealed record CostLine(int Count, string? Item = null, IReadOnlyDictionary<EquipType, string>? ByType = null);

/// <param name="StatBp">What an item has of its written stats at this level. 10,000 is all of them.</param>
/// <param name="StrengthBp">The same for the power and the effects of its ability.</param>
/// <param name="Cost">To get here from the level below. Empty for level 1, and only there.</param>
public sealed record LevelLine(int Level, int StatBp, int StrengthBp, IReadOnlyList<CostLine> Cost);

/// <summary>How items of this rarity are enhanced.</summary>
public sealed record StarLine(int Stars, IReadOnlyList<LevelLine> Levels);

/// <param name="Makes">The id of the item that comes out.</param>
/// <param name="AfterChapter">This chapter of the story must be won. 0: from the start.</param>
/// <param name="Cost">For one item. The type in it is that of the item that comes out.</param>
public sealed record Recipe(string Id, string Makes, int AfterChapter, IReadOnlyList<CostLine> Cost);

public sealed record EquipRules
{
    public required int SlotCount { get; init; }

    /// <summary>With so many Limit Breaks of the unit its slots have all their stars. On the way they rise in even steps, rounded down.</summary>
    public required int SlotsFullAtBreaks { get; init; }

    /// <summary>Whether a unit may wear two items of the same kind. The spec does not say.</summary>
    public required bool SameKindTwice { get; init; }

    public required IReadOnlyList<StarLine> Stars { get; init; }

    public required int MaxBreaks { get; init; }

    /// <summary>Taken off the written cooldown for each break. 300 is 3%.</summary>
    public required int CooldownPerBreakBp { get; init; }

    /// <summary>One stone for each type.</summary>
    public required IReadOnlyDictionary<EquipType, string> BreakStones { get; init; }

    public required int StonesPerBreak { get; init; }

    /// <summary>Whether the breaks of a copy that is used up are added too. If not, a copy is one break whatever it had. The spec does not say.</summary>
    public required bool CopyBreaksCount { get; init; }

    public required IReadOnlyList<Recipe> Recipes { get; init; }

    public required int MostCraftedAtOnce { get; init; }
}

/// <summary>An item as the content has it, the same for every player.</summary>
/// <param name="CooldownMs">Of its ability, without breaks.</param>
/// <param name="PowerBp">Of its ability. 0: it does no damage.</param>
public sealed record ItemKind(string Id, int Stars, EquipType Type, ItemStats Stats, int CooldownMs, int PowerBp);

/// <param name="Start">The most stars without breaks.</param>
/// <param name="Max">The most stars with all of them.</param>
public sealed record UnitSlot(EquipType Type, int Start, int Max);

/// <param name="Slots">Those of its tier now, if awakening gives better ones.</param>
/// <param name="Breaks">The Limit Breaks of the unit.</param>
public sealed record EquipUnit(long Id, IReadOnlyList<UnitSlot> Slots, int Breaks);

/// <param name="Slot">From 0.</param>
public sealed record WornAt(long Unit, int Slot);

public sealed record ItemState(int Level, int Breaks);

/// <summary>One item of a player. It says itself where it is worn, so it cannot be in two places.</summary>
public sealed record OwnedItem(long Id, string Kind, ItemState State, bool Locked = false, WornAt? Worn = null);

public sealed record ItemAmount(string Item, long Count);

public enum EquipRefusal
{
    UnknownSlot, WrongType, TooManyStars,
    /// <summary>Another unit wears it. Ask the player, then call again with takeFromOther.</summary>
    WornByOther,
    AlreadyThere, SameKindTwice, SlotEmpty,
    /// <summary>The item has this level already, or more.</summary>
    LevelReached,
    MaxLevel, MaxBreaks, BadCount,
    SameItem, OtherKind, Locked, Worn,
    UnknownRecipe, ChapterNotWon, NotEnough,
}

/// <param name="From">Null: it was not worn.</param>
/// <param name="To">Null: it is not worn any more.</param>
public sealed record ItemMove(long Item, WornAt? From, WornAt? To);

/// <param name="Moves">Each item once. Save them in this order: what is taken off comes first, so no slot ever holds two.</param>
public sealed record WearChange(IReadOnlyList<ItemMove> Moves);

/// <summary>What an item is worth in a battle.</summary>
/// <param name="StrengthBp">For the effects of the ability. It is in <paramref name="PowerBp"/> already.</param>
public sealed record ItemNumbers(ItemStats Stats, int StrengthBp, int PowerBp, int CooldownMs);

/// <param name="LostBreaks">Those of its own breaks that did not go into the other item.</param>
public sealed record UsedItem(long Id, int LostBreaks);

/// <param name="Costs">Each material once.</param>
/// <param name="Used">These copies are gone afterwards. In the order of their ids.</param>
public sealed record ItemChange(ItemState After, ItemNumbers NumbersBefore, ItemNumbers NumbersAfter, IReadOnlyList<ItemAmount> Costs, IReadOnlyList<UsedItem> Used);

/// <summary>So many new items of this kind, each with this state.</summary>
/// <param name="Costs">For all of them together, each material once.</param>
public sealed record CraftChange(string Kind, int Count, ItemState State, IReadOnlyList<ItemAmount> Costs);

/// <summary>Both the preview and the change itself: there is only this one way to work it out.</summary>
/// <param name="Refused">Null: it can be done.</param>
/// <param name="Shown">For the screen. Also there when only materials are missing, else null when refused.</param>
/// <param name="Missing">How many more are needed.</param>
public sealed record EquipAnswer<T>(EquipRefusal? Refused, T? Shown, IReadOnlyList<ItemAmount> Missing)
    where T : class
{
    /// <summary>What to save and to charge. Null when refused: then nothing.</summary>
    public T? Change => Refused == null ? Shown : null;
}
