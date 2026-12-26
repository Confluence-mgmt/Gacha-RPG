namespace Game.Server.Growth;

// Spec sections 7.2 to 7.5 as /config has them. Every number comes from there, none has a default here.

/// <summary>What a unit is now, the best last. It grows one after the other.</summary>
public enum UnitTier { Star3, Star4, Star5, Awakened, Ascended }

public enum UnitElement { Fire, Water, Earth, Light, Dark }

public sealed record UnitStats(int Hp, int Atk, int Def);

/// <summary>A price line names its item in exactly one of three ways.</summary>
/// <param name="Item">The same one for every unit.</param>
/// <param name="ByElement">One for each element: that of the unit counts.</param>
/// <param name="OfUnit">The fragment assigned to the unit, <see cref="GrowthUnit.Fragment"/>.</param>
public sealed record CostLine(int Count, string? Item = null, IReadOnlyDictionary<UnitElement, string>? ByElement = null, bool OfUnit = false);

/// <param name="LevelCap">A unit that is at it can go on to the next tier.</param>
/// <param name="StatBonusBp">Added to all stats, together with the breaks. 1,000 is 10%.</param>
/// <param name="Ways">How to pay for the next tier: the player picks one, each is a whole price. Empty for the last tier.</param>
public sealed record TierLine(UnitTier Tier, int LevelCap, int MaxBreaks, int StatBonusBp, IReadOnlyList<IReadOnlyList<CostLine>> Ways);

/// <summary>How far units of this type can go. The type is the tier in units.json.</summary>
/// <param name="DupeTokens">For a duplicate that cannot be used for a break any more.</param>
public sealed record TypeLine(UnitTier Type, UnitTier Last, int DupeTokens);

/// <param name="Element">A unit of the same one gets more. Null: for everybody the same, and only such items are given back.</param>
public sealed record XpItem(string Id, int Xp, UnitElement? Element);

/// <summary>Raises one stat, or more than one.</summary>
public sealed record BoostItem(string Id, UnitStats Adds);

public sealed record GrowthRules
{
    /// <summary>From level L to the next: XpFactor x L^(XpPowerTenths / 10), rounded down.</summary>
    public required int XpFactor { get; init; }

    public required int XpPowerTenths { get; init; }

    public required IReadOnlyList<XpItem> XpItems { get; init; }

    /// <summary>What an XP item gives a unit of its element. 15,000 is one and a half times.</summary>
    public required int SameElementBp { get; init; }

    /// <summary>From this level on only battles give XP.</summary>
    public required int ItemLevelCap { get; init; }

    /// <summary>In any order. One after the other without a gap.</summary>
    public required IReadOnlyList<TierLine> Tiers { get; init; }

    public required IReadOnlyList<TypeLine> Types { get; init; }

    /// <summary>The stats of a unit are written down for this level.</summary>
    public required int StatLevel { get; init; }

    /// <summary>The share of them at level 1. From there in a straight line, also past that level.</summary>
    public required int StatStartBp { get; init; }

    public required int StatPerBreakBp { get; init; }

    public required IReadOnlyList<BoostItem> BoostItems { get; init; }

    /// <summary>What boosts can add when the share is 100%.</summary>
    public required UnitStats BoostRoom { get; init; }

    public required int BoostStartBp { get; init; }

    public required int BoostPerBreakBp { get; init; }

    /// <summary>So many stones and duplicates together in one call.</summary>
    public required int MostBreaksAtOnce { get; init; }

    /// <summary>One of it makes a break without a duplicate.</summary>
    public required string BreakStone { get; init; }

    public required string DupeToken { get; init; }
}

/// <summary>A unit as the content has it, the same for every player.</summary>
/// <param name="Stats">At <see cref="GrowthRules.StatLevel"/>.</param>
/// <param name="Fragment">What its own Giant Boss drops. Null: no price of this unit asks for it.</param>
public sealed record GrowthUnit(string Id, UnitTier Type, UnitElement Element, UnitStats Stats, string? Fragment, bool Farmed);

/// <summary>How far one unit of a player has grown.</summary>
/// <param name="Xp">Since the last level.</param>
/// <param name="Boosts">What boost items have added so far.</param>
public sealed record GrowthState(UnitTier Tier, int Level, int Xp, int Breaks, int Luck, UnitStats Boosts);

/// <param name="Id">Tells two of the same kind apart.</param>
public sealed record OwnedUnit(long Id, GrowthUnit Kind, GrowthState State, bool Locked = false, bool Equipped = false, bool InTeam = false);

public sealed record ItemAmount(string Item, long Count);

public enum GrowthRefusal
{
    UnknownItem, BadCount, UnknownWay, NotEnough,
    /// <summary>The tier has to be raised first.</summary>
    LevelCap,
    /// <summary>XP items do not help from this level on.</summary>
    OnlyBattles,
    LevelTooLow, WrongTier,
    /// <summary>This unit has no further tier.</summary>
    LastTier,
    MaxBreaks,
    /// <summary>The duplicate is worth more as a break, now or after the next tiers.</summary>
    CanStillBreak,
    SameUnit, OtherKind, Locked, Equipped, InTeam, BoostsFull,
}

/// <param name="Was">All it had grown to. Except for the kept Luck this is lost: it counts as one break, whatever it had.</param>
/// <param name="KeptLuck">How much of its Luck went into the other unit.</param>
public sealed record UsedUnit(long Id, GrowthState Was, int KeptLuck, int LostLuck);

/// <param name="Costs">Each item once.</param>
/// <param name="Gives">What the player gets: XP of used items that did not fit, as items, or tokens.</param>
/// <param name="LostXp">From a battle: all that did not fit. From items: what is too little for the smallest item.</param>
/// <param name="AllUsed">These units are gone afterwards. In the order in which they went in, each with the Luck of its own break.</param>
public sealed record GrowthChange(
    GrowthState After, UnitStats StatsBefore, UnitStats StatsAfter, IReadOnlyList<ItemAmount> Costs, IReadOnlyList<ItemAmount> Gives, int LostXp, IReadOnlyList<UsedUnit> AllUsed)
{
    /// <summary>The first of them. Null: none.</summary>
    public UsedUnit? Used => AllUsed.Count > 0 ? AllUsed[0] : null;

    /// <summary>As a mission counts them: MissionKinds.UnitGrown. A boost costs nothing but its items.</summary>
    public int Steps(GrowthState before) => Math.Max(0, After.Level - before.Level) + Math.Max(0, After.Tier - before.Tier) + Math.Max(0, After.Breaks - before.Breaks)
        + (After.Boosts == before.Boosts ? 0 : (int)Costs.Sum(cost => cost.Count));
}

/// <summary>Both the preview and the change itself: there is only this one way to work it out.</summary>
/// <param name="Refused">Null: it can be done.</param>
/// <param name="Shown">For the screen. Also there when only items are missing, else null when refused.</param>
/// <param name="Missing">How many more are needed.</param>
public sealed record GrowthAnswer(GrowthRefusal? Refused, GrowthChange? Shown, IReadOnlyList<ItemAmount> Missing)
{
    /// <summary>What to save and to charge. Null when refused: then nothing.</summary>
    public GrowthChange? Change => Refused == null ? Shown : null;
}
