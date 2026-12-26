using System.Collections.Generic;
using MasterMemory;
using MessagePack;

// What players own, how it grows and what that costs. No default value may stand here: a number that is missing in
// /config must fail the schema, not turn into a hidden one.
namespace Game.Config
{
    /// <summary>Kind and Limit are null only in versions from before the keys.</summary>
    [MemoryTable("currency"), MessagePackObject(true)]
    public sealed record Currency
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public CurrencyKind? Kind { get; init; }
        /// <summary>A shop sells nobody more than this. What is won or given back may go above it.</summary>
        public int? Limit { get; init; }
        /// <summary>Why nobody can get it now.</summary>
        public string? Unearnable { get; init; }
        /// <summary>Why nobody can use it now.</summary>
        public string? Unspendable { get; init; }
    }

    /// <summary>As Currency, but it has one use only.</summary>
    [MemoryTable("material"), MessagePackObject(true)]
    public sealed record Material
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public MaterialKind? Kind { get; init; }
        public int? Limit { get; init; }
        public string? Unearnable { get; init; }
        public string? Unspendable { get; init; }
        /// <summary>Of a fragment: the element of the Giant Boss that drops it. Null: it is none, or the version is from before the key.</summary>
        public Element? Boss { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record IdOfElement
    {
        public string Fire { get; init; } = "";
        public string Water { get; init; } = "";
        public string Earth { get; init; } = "";
        public string Light { get; init; } = "";
        public string Dark { get; init; } = "";

        public IReadOnlyDictionary<Element, string> All() => new Dictionary<Element, string>
        {
            [Element.Fire] = Fire,
            [Element.Water] = Water,
            [Element.Earth] = Earth,
            [Element.Light] = Light,
            [Element.Dark] = Dark,
        };
    }

    [MessagePackObject(true)]
    public sealed record IdOfSlot
    {
        public string Physical { get; init; } = "";
        public string Magic { get; init; } = "";
        public string Defense { get; init; } = "";
        public string Heal { get; init; } = "";
        public string Support { get; init; } = "";

        public IReadOnlyDictionary<SlotType, string> All() => new Dictionary<SlotType, string>
        {
            [SlotType.Physical] = Physical,
            [SlotType.Magic] = Magic,
            [SlotType.Defense] = Defense,
            [SlotType.Heal] = Heal,
            [SlotType.Support] = Support,
        };
    }

    /// <summary>One line of a price. It names what it costs in exactly one way.</summary>
    [MessagePackObject(true)]
    public sealed record Cost
    {
        public RewardKind Kind { get; init; }
        /// <summary>The same for everybody. Empty: one of the other three says it.</summary>
        public string Id { get; init; } = "";
        public int Count { get; init; }
        /// <summary>Steps of units only: the one for the element of the unit.</summary>
        public IdOfElement? ByElement { get; init; }
        /// <summary>Steps of units only: Unit.Fragment.</summary>
        public bool OfUnit { get; init; }
        /// <summary>Levels and recipes of equipment only: the one for the type of the item.</summary>
        public IdOfSlot? ByType { get; init; }
    }

    /// <summary>What it costs to get from one tier to the next.</summary>
    [MemoryTable("growth_step"), MessagePackObject(true)]
    public sealed record GrowthStep
    {
        [PrimaryKey] public string Id { get; init; } = "";
        /// <summary>The tier before the step. Null only in versions from before the key.</summary>
        public Tier? From { get; init; }
        public IReadOnlyList<Cost> Costs { get; init; } = new Cost[0];
        /// <summary>Other whole prices for the same step. The player picks one.</summary>
        public IReadOnlyList<IReadOnlyList<Cost>> OrCosts { get; init; } = new IReadOnlyList<Cost>[0];
    }

    /// <summary>growth.json, one row. Sections 7.2 to 7.5.</summary>
    [MemoryTable("unit_growth_rules"), MessagePackObject(true)]
    public sealed record UnitGrowthRules
    {
        public const string OnlyId = "growth";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public GrowthXp Xp { get; init; } = new GrowthXp();
        public IReadOnlyList<GrowthTier> Tiers { get; init; } = new GrowthTier[0];
        public IReadOnlyList<GrowthType> Types { get; init; } = new GrowthType[0];
        public GrowthStats Stats { get; init; } = new GrowthStats();
        public GrowthBoosts Boosts { get; init; } = new GrowthBoosts();
        /// <summary>One of it makes a break without a duplicate.</summary>
        public string BreakStone { get; init; } = "";
        public string DupeToken { get; init; } = "";
    }

    [MessagePackObject(true)]
    public sealed record GrowthXp
    {
        /// <summary>From level L to the next: Factor x L^(PowerTenths / 10), rounded down.</summary>
        public int Factor { get; init; }
        public int PowerTenths { get; init; }
        /// <summary>What an XP item gives a unit of its own element.</summary>
        public int SameElementBp { get; init; }
        /// <summary>From this level on only battles give XP.</summary>
        public int ItemLevelCap { get; init; }
        public IReadOnlyList<XpMaterial> Items { get; init; } = new XpMaterial[0];
    }

    [MessagePackObject(true)]
    public sealed record XpMaterial
    {
        public string Id { get; init; } = "";
        public int Xp { get; init; }
        /// <summary>Null: for everybody the same.</summary>
        public Element? Element { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record GrowthTier
    {
        public Tier Tier { get; init; }
        public int LevelCap { get; init; }
        public int MaxBreaks { get; init; }
        /// <summary>Added to all stats, together with the breaks.</summary>
        public int StatBonusBp { get; init; }
    }

    /// <summary>How far units with this tier in units.json can go.</summary>
    [MessagePackObject(true)]
    public sealed record GrowthType
    {
        public Tier Type { get; init; }
        public Tier Last { get; init; }
        /// <summary>For one more copy when no break is left.</summary>
        public int DupeTokens { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record GrowthStats
    {
        /// <summary>The share of Stats90 at level 1. From there in a straight line, also past level Level.</summary>
        public int StartBp { get; init; }
        public int Level { get; init; }
        public int PerBreakBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record GrowthBoosts
    {
        public IReadOnlyList<BoostMaterial> Items { get; init; } = new BoostMaterial[0];
        /// <summary>What boosts can add when the share is 100%.</summary>
        public Stats Room { get; init; } = new Stats();
        public int StartBp { get; init; }
        public int PerBreakBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record BoostMaterial
    {
        public string Id { get; init; } = "";
        public Stats Adds { get; init; } = new Stats();
    }

    /// <summary>growth.json, one row: how much a player has room for.</summary>
    [MemoryTable("box_limits"), MessagePackObject(true)]
    public sealed record BoxLimits
    {
        public const string OnlyId = "box";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public int UnitPlaces { get; init; }
        public int ItemPlaces { get; init; }
        /// <summary>More than this is sent as more than one mail.</summary>
        public int ThingsInMail { get; init; }
        public int Teams { get; init; }
    }

    /// <summary>equipment.json, one row. Section 8 and ruling R42.</summary>
    [MemoryTable("equipment_rules"), MessagePackObject(true)]
    public sealed record EquipmentRules
    {
        public const string OnlyId = "equipment";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>Of each unit.</summary>
        public int Slots { get; init; }
        /// <summary>With so many breaks of the unit its slots have all their stars.</summary>
        public int SlotsFullAtBreaks { get; init; }
        /// <summary>Whether a unit may wear two of the same kind.</summary>
        public bool SameKindTwice { get; init; }
        public int MaxBreaks { get; init; }
        public int CooldownPerBreakBp { get; init; }
        public IdOfSlot BreakStones { get; init; } = new IdOfSlot();
        public int StonesPerBreak { get; init; }
        /// <summary>Whether the breaks of a used copy are added too.</summary>
        public bool CopyBreaksCount { get; init; }
        public int MostCraftedAtOnce { get; init; }
        public IReadOnlyList<EquipmentStars> Stars { get; init; } = new EquipmentStars[0];
    }

    [MessagePackObject(true)]
    public sealed record EquipmentStars
    {
        public int Stars { get; init; }
        /// <summary>What such an item has of the 5-star one that it is a smaller copy of. Only the validator reads it.</summary>
        public int PowerBp { get; init; }
        /// <summary>What a player gets for such an item, whatever was done to it.</summary>
        public int SellGold { get; init; }
        /// <summary>Level 1 first.</summary>
        public IReadOnlyList<EquipmentLevel> Levels { get; init; } = new EquipmentLevel[0];
    }

    [MessagePackObject(true)]
    public sealed record EquipmentLevel
    {
        /// <summary>What the item has of its written stats.</summary>
        public int StatBp { get; init; }
        /// <summary>The same for the power and the effects of its ability.</summary>
        public int StrengthBp { get; init; }
        /// <summary>From the level below to this one.</summary>
        public IReadOnlyList<Cost> Costs { get; init; } = new Cost[0];
    }

    [MemoryTable("craft_recipe"), MessagePackObject(true)]
    public sealed record CraftRecipe
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public string Makes { get; init; } = "";
        /// <summary>This chapter must be won. 0: from the start.</summary>
        public int AfterChapter { get; init; }
        public IReadOnlyList<Cost> Costs { get; init; } = new Cost[0];
        /// <summary>UTC. Nobody hears of it before. Null: it was always there.</summary>
        public string? StartsAt { get; init; }
    }
}
