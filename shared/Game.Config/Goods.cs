using System;
using System.Collections.Generic;
using System.Globalization;
using MasterMemory;
using MessagePack;

// Luck, shops and events: "rules" in drops.json, shop.json and events.json. No default value may stand here either, see Economy.cs.
namespace Game.Config
{
    /// <summary>"rules" in drops.json, one row. Section 10 and ruling R50.</summary>
    [MemoryTable("drop_rules"), MessagePackObject(true)]
    public sealed record DropRules
    {
        public const string OnlyId = "drops";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        public LuckNumbers Luck { get; init; } = new LuckNumbers();
        /// <summary>After so many clears without it the next one gives the main item.</summary>
        public int MainAfterClears { get; init; }
        /// <summary>For a player whose reward is halved: the chance of each drop to stay.</summary>
        public int HalvedKeepsBp { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record LuckNumbers
    {
        /// <summary>Below the first step: this chance of one slot for each point of Luck.</summary>
        public int ChancePerLuckBp { get; init; }
        /// <summary>From here to the first step one slot is certain. Null: it stays a chance.</summary>
        public int? SureFrom { get; init; }
        public IReadOnlyList<SlotsFromLuck> Steps { get; init; } = new SlotsFromLuck[0];
        /// <summary>How much of the Luck of the host and of a guest counts at most.</summary>
        public int HostCounts { get; init; }
        public int GuestCounts { get; init; }
        public int MostGuests { get; init; }
        /// <summary>The most slots of a whole room.</summary>
        public int RoomSlots { get; init; }
        public IReadOnlyList<LuckLimit> Caps { get; init; } = new LuckLimit[0];
        /// <summary>A freshly summoned unit has something between the two.</summary>
        public int StartLowest { get; init; }
        public int StartHighest { get; init; }
        public int PerGem { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record SlotsFromLuck
    {
        public int Luck { get; init; }
        public int Slots { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record LuckLimit
    {
        public int Stars { get; init; }
        public int Summoned { get; init; }
        /// <summary>For units with "farmed" in units.json.</summary>
        public int Farmed { get; init; }
    }

    /// <summary>"rules" in shop.json, one row.</summary>
    [MemoryTable("shop_numbers"), MessagePackObject(true)]
    public sealed record ShopNumbers
    {
        public const string OnlyId = "shop";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>The most pieces in one purchase.</summary>
        public int MostAtOnce { get; init; }
        /// <summary>With this Luck a unit from a shop begins.</summary>
        public int UnitLuck { get; init; }
        /// <summary>The most places in the box that a player can buy, on top of those in growth.json.</summary>
        public int MostUnitPlaces { get; init; }
        public int MostItemPlaces { get; init; }
    }

    [MemoryTable("shop_row"), MessagePackObject(true)]
    public sealed record ShopRow
    {
        [PrimaryKey] public string Id { get; init; } = "";
        /// <summary>UTC. Null: always was open, or the event says it.</summary>
        public string? OpensAt { get; init; }
        /// <summary>UTC. Null: no end, or the event says it.</summary>
        public string? ClosesAt { get; init; }
        /// <summary>In the order of the screen.</summary>
        public IReadOnlyList<ShopRowLine> Lines { get; init; } = new ShopRowLine[0];
    }

    /// <summary>Its id is kept with what a player bought, so it is never used again for something else.</summary>
    [MessagePackObject(true)]
    public sealed record ShopRowLine
    {
        public string Id { get; init; } = "";
        public IReadOnlyList<Reward> Gives { get; init; } = new Reward[0];
        public IReadOnlyList<Cost> Price { get; init; } = new Cost[0];
        /// <summary>Null: without end.</summary>
        public ShopLineStock? Stock { get; init; }
    }

    [MessagePackObject(true)]
    public sealed record ShopLineStock
    {
        public int Count { get; init; }
        public StockPeriod Per { get; init; }
    }

    /// <summary>"rules" in events.json, one row. Sections 11.1 and 12.2.</summary>
    [MemoryTable("event_numbers"), MessagePackObject(true)]
    public sealed record EventNumbers
    {
        public const string OnlyId = "events";
        [PrimaryKey] public string Id { get; init; } = OnlyId;
        /// <summary>So long the shop stays open after the event.</summary>
        public int ShopDays { get; init; }
        public int UnitLevels { get; init; }
        public int UnitBosses { get; init; }
        /// <summary>The shop of a unit event has at least so many copies of its unit.</summary>
        public int UnitCopies { get; init; }
        /// <summary>For a point of energy the currency of an event may be worth so much gold at most. Not more than a stage of the story gives.</summary>
        public int GoldWorthPerEnergy { get; init; }
    }

    /// <summary>All but Id, Stages and Closed are null only at an event that is closed.</summary>
    [MemoryTable("game_event"), MessagePackObject(true)]
    public sealed record GameEvent
    {
        [PrimaryKey] public string Id { get; init; } = "";
        public EventForm? Template { get; init; }
        /// <summary>UTC. The first moment, and the first moment after it.</summary>
        public string? StartsAt { get; init; }
        public string? EndsAt { get; init; }
        /// <summary>One of shop.json that belongs to this event alone, and a currency of the kind "event".</summary>
        public string? Shop { get; init; }
        public string? Currency { get; init; }
        /// <summary>What one of it that is left over becomes when the shop closes.</summary>
        public int? LeftoverGold { get; init; }
        /// <summary>Collection events only: in every stage of the game.</summary>
        public int? CurrencyPerEnergy { get; init; }
        /// <summary>Unit events only.</summary>
        public string? Unit { get; init; }
        /// <summary>Those that are open only while it runs.</summary>
        public IReadOnlyList<StageOfEvent> Stages { get; init; } = new StageOfEvent[0];
        /// <summary>Why nobody can play it now. Its stages are closed too.</summary>
        public string? Closed { get; init; }

        public bool Has(string stage)
        {
            foreach (var own in Stages)
                if (own.Stage == stage) return true;
            return false;
        }
    }

    [MessagePackObject(true)]
    public sealed record StageOfEvent
    {
        public string Stage { get; init; } = "";
        /// <summary>What one win gives. Null only at an event that is closed.</summary>
        public int? Currency { get; init; }
        public bool CoopBoss { get; init; }
    }

    /// <summary>The one way to read a moment of the config, such as "2027-03-01T04:00:00Z".</summary>
    public static class Moment
    {
        /// <exception cref="FormatException">It is no moment.</exception>
        public static DateTimeOffset Read(string text) => TryRead(text, out var moment) ? moment : throw new FormatException("\"" + text + "\" is no moment like 2027-03-01T04:00:00Z");

        public static bool TryRead(string text, out DateTimeOffset moment) =>
            DateTimeOffset.TryParseExact(text, "yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out moment);
    }
}
