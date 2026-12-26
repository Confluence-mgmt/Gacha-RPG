using Game.Config;

namespace Game.Server.Drops;

/// <summary>From this much Luck on, so many extra slots.</summary>
public sealed record LuckStep(int Luck, int Slots);

/// <summary>The most Luck a unit can have. Farmed units may have another cap than summoned ones.</summary>
public sealed record LuckCap(int Stars, int Summoned, int Farmed);

/// <summary>Spec section 10. Every number comes from "rules" in drops.json, none has a default here.</summary>
public sealed record LuckRules
{
    /// <exception cref="InvalidOperationException">The config is from before drops.json had rules.</exception>
    public static LuckRules From(GameConfig config)
    {
        var luck = RulesOf(config).Luck;
        return new()
        {
            ChancePerLuckBp = luck.ChancePerLuckBp,
            SureFrom = luck.SureFrom,
            Steps = [.. luck.Steps.Select(step => new LuckStep(step.Luck, step.Slots))],
            HostCounts = luck.HostCounts,
            GuestCounts = luck.GuestCounts,
            MostGuests = luck.MostGuests,
            RoomSlots = luck.RoomSlots,
            Caps = [.. luck.Caps.Select(cap => new LuckCap(cap.Stars, cap.Summoned, cap.Farmed))],
            StartLowest = luck.StartLowest,
            StartHighest = luck.StartHighest,
            PerGem = luck.PerGem,
        };
    }

    internal static DropRules RulesOf(GameConfig config) => config.Drops
        ?? throw new InvalidOperationException("drops.json has no \"rules\": this version is from before them, and nobody could say what Luck does in it");

    /// <summary>Below the first step: this chance of one slot for each point of Luck. 100 is 1%.</summary>
    public required int ChancePerLuckBp { get; init; }

    /// <summary>From here to the first step one slot is certain. Null: it stays a chance. Sources disagree about 80 to 99.</summary>
    public required int? SureFrom { get; init; }

    public required IReadOnlyList<LuckStep> Steps
    {
        get;
        init => field = value.Count == 0 ? throw new ArgumentException("no Luck steps", nameof(Steps))
            : value.DistinctBy(step => step.Luck).Count() != value.Count ? throw new ArgumentException("a Luck step is there twice", nameof(Steps))
            : value;
    }

    /// <summary>How much of the host's Luck counts at most.</summary>
    public required int HostCounts { get; init; }

    public required int GuestCounts { get; init; }

    /// <summary>The most guests a room can have besides the host.</summary>
    public required int MostGuests { get; init; }

    /// <summary>The most slots of a whole room.</summary>
    public required int RoomSlots
    {
        get;
        init => field = value >= 0 ? value : throw new ArgumentOutOfRangeException(nameof(RoomSlots), value, "below zero");
    }

    public required IReadOnlyList<LuckCap> Caps { get; init; }

    public required int StartLowest { get; init; }

    public required int StartHighest { get; init; }

    public required int PerGem { get; init; }

    /// <summary>The Luck that counts for a party.</summary>
    public static int Highest(IReadOnlyList<int> party)
    {
        if (party.Count == 0) throw new ArgumentException("a party without units", nameof(party));
        ArgumentOutOfRangeException.ThrowIfNegative(party.Min());
        return party.Max();
    }

    /// <summary>Extra slots for the highest Luck of a party.</summary>
    public int Slots(int luck, Func<int, int> below)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(luck);
        var reached = Steps.Where(step => step.Luck <= luck).MaxBy(step => step.Luck);
        if (reached != null) return reached.Slots;
        if (luck >= SureFrom) return 1;
        return below(DropTable.Whole) < (long)luck * ChancePerLuckBp ? 1 : 0;
    }

    /// <summary>The slots of everybody together. A player alone is a host without guests.</summary>
    public int RoomTotal(int hostLuck, IEnumerable<int> guestLuck, Func<int, int> below)
    {
        var slots = Slots(Math.Min(hostLuck, HostCounts), below);
        foreach (var luck in guestLuck) slots += Slots(Math.Min(luck, GuestCounts), below);
        return Math.Min(slots, RoomSlots);
    }

    /// <summary>The Luck of a unit after a duplicate went into it.</summary>
    public int Fuse(int luck, int duplicate, int stars, bool farmed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(duplicate);
        return Add(luck, duplicate, stars, farmed);
    }

    public int UseGems(int luck, int gems, int stars, bool farmed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(gems);
        return Add(luck, (long)gems * PerGem, stars, farmed);
    }

    /// <summary>The Luck of a freshly summoned unit.</summary>
    public int Start(Func<int, int> below) => StartLowest + below(StartHighest - StartLowest + 1);

    public int CapOf(int stars, bool farmed)
    {
        var cap = Caps.FirstOrDefault(c => c.Stars == stars) ?? throw new ArgumentException($"no Luck cap for {stars} stars", nameof(stars));
        return farmed ? cap.Farmed : cap.Summoned;
    }

    /// <summary>A unit above its cap, because the cap was lowered later, keeps what it has.</summary>
    private int Add(int luck, long more, int stars, bool farmed)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(luck);
        return (int)Math.Max(luck, Math.Min(luck + more, CapOf(stars, farmed)));
    }
}
