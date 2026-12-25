namespace Game.Server.Daily;

/// <param name="Count">Always 1 or more.</param>
public sealed record ItemAmount(string Item, long Count);

public enum DailyRefusal
{
    NotEnoughEnergy,
    /// <summary>All refills of this day are used.</summary>
    RefillLimit,
    /// <summary>The player cannot pay. What is missing is in the answer.</summary>
    NotEnough,
    /// <summary>More than can be counted.</summary>
    TooMuch,
    AlreadyClaimed, UnknownMission, NotFinished, NothingToClaim,
    /// <summary>This event was counted before.</summary>
    AlreadyCounted,
    /// <summary>The event is from a day and week that are closed.</summary>
    TooOld,
}

/// <summary>Both the preview and the change itself: there is only this one way to work it out.</summary>
/// <param name="Refused">Null: it can be done.</param>
/// <param name="Shown">For the screen. Also there when only items are missing, else null when refused.</param>
/// <param name="Missing">How many more are needed.</param>
public sealed record DailyAnswer<T>(DailyRefusal? Refused, T? Shown, IReadOnlyList<ItemAmount> Missing)
    where T : class
{
    /// <summary>What to save, to charge and to give. Null when refused: then nothing.</summary>
    public T? Change => Refused == null ? Shown : null;

    internal static DailyAnswer<T> Yes(T change) => new(null, change, []);

    internal static DailyAnswer<T> No(DailyRefusal reason) => new(reason, null, []);
}

/// <summary>Lists of items out of the config, and how they add up.</summary>
internal static class Amounts
{
    /// <summary>With a sum that fits an int, no number of lists added up later can overflow a long.</summary>
    public static bool Good(IReadOnlyList<ItemAmount>? list) =>
        list is { Count: > 0 }
        && list.All(line => line != null && !string.IsNullOrWhiteSpace(line.Item) && line.Count is >= 1 and <= int.MaxValue)
        && list.Sum(line => line.Count) <= int.MaxValue;

    /// <summary>Each item once, in the order they came.</summary>
    public static ItemAmount[] Merge(IEnumerable<ItemAmount> lists) =>
        [.. lists.GroupBy(line => line.Item, StringComparer.Ordinal).Select(same => new ItemAmount(same.Key, same.Sum(line => line.Count)))];
}
