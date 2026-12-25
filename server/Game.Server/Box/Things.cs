using System.Text.Json;
using System.Text.Json.Serialization;
using Game.Config;
using Game.Server.Equipment;
using Game.Server.Wallet;

namespace Game.Server.Box;

public enum GiftKind { Goods, Unit, Item }

/// <summary>Something to give. It says what, never where it ends up: that is for the box to decide.</summary>
public sealed record Gift
{
    [JsonConstructor]
    private Gift(GiftKind kind, string id, long count, int luck, int level, int breaks) =>
        (Kind, Id, Count, Luck, Level, Breaks) = (kind, id, count, luck, level, breaks);

    public GiftKind Kind { get; }

    /// <summary>An id of the config.</summary>
    public string Id { get; }

    public long Count { get; }

    /// <summary>Of a unit.</summary>
    public int Luck { get; }

    /// <summary>Of a piece of equipment, like Breaks. A unit is always new.</summary>
    public int Level { get; }

    public int Breaks { get; }

    /// <summary>Anything that is counted: gold, crystals, a material, a token. Zero gives nothing.</summary>
    public static Gift Goods(string item, long count) => new(GiftKind.Goods, item, count, 0, 0, 0);

    /// <summary>One new unit.</summary>
    /// <param name="luck">What it starts with: LuckRules.Start.</param>
    public static Gift Unit(string unit, int luck) => new(GiftKind.Unit, unit, 1, luck, 0, 0);

    /// <summary>So many new pieces of equipment. Zero gives nothing.</summary>
    /// <param name="state">Null: level 1, no breaks.</param>
    public static Gift Item(string item, int count = 1, ItemState? state = null) =>
        new(GiftKind.Item, item, count, 0, state?.Level ?? 1, state?.Breaks ?? 0);

    /// <summary>Rewards as the config has them, for example those of a won battle. "Nothing" is left out.</summary>
    /// <param name="newLuck">Asked once for each unit.</param>
    public static IReadOnlyList<Gift> Of(IEnumerable<Reward> rewards, Func<int> newLuck) => [.. rewards.SelectMany(reward => reward.Kind switch
    {
        RewardKind.Nothing => [],
        RewardKind.Unit => Enumerable.Range(0, reward.Count).Select(_ => Unit(reward.Id!, newLuck())),
        RewardKind.Equipment => [Item(reward.Id!, reward.Count)],
        RewardKind.Material or RewardKind.Currency => (IEnumerable<Gift>)[Goods(reward.Id!, reward.Count)],
        _ => throw new ArgumentOutOfRangeException(nameof(rewards), reward.Kind, "a new kind of reward"),
    })];

    /// <summary>Null when it can be given.</summary>
    internal string? Problem(GameConfig config) => Kind switch
    {
        _ when string.IsNullOrEmpty(Id) => "has no id",
        _ when Count is < 0 or > int.MaxValue => $"{WalletItems.ForText(Id)}: a count of {Count}", // so that no sum of a list can overflow
        _ when Luck < 0 || Breaks < 0 => $"{WalletItems.ForText(Id)}: a number below zero",
        GiftKind.Goods => WalletItems.IsKnown(config, Id) ? null : $"no currency or material \"{WalletItems.ForText(Id)}\"",
        GiftKind.Unit when Count > 1 => $"{WalletItems.ForText(Id)}: each unit has a line of its own",
        GiftKind.Unit => config.Tables.UnitTable.TryFindById(Id, out _) ? null : $"no unit \"{WalletItems.ForText(Id)}\"",
        GiftKind.Item when Level < 1 => $"{WalletItems.ForText(Id)}: level {Level}",
        GiftKind.Item => config.Tables.EquipmentTable.TryFindById(Id, out _) ? null : $"no equipment \"{WalletItems.ForText(Id)}\"",
        _ => $"no kind {Kind}",
    };

    /// <summary>Places that this needs in one of the boxes, if no unit becomes tokens.</summary>
    internal long Things => Kind == GiftKind.Goods ? 0 : Count;
}

/// <summary>A unit or a piece of equipment that the player has. Two kinds of ids, so say which one it is.</summary>
public readonly record struct Thing
{
    private Thing(bool isUnit, long id) => (IsUnit, Id) = (isUnit, id);

    public bool IsUnit { get; }

    public long Id { get; }

    public static Thing Unit(long id) => new(true, id);

    public static Thing Item(long id) => new(false, id);
}

public sealed record Boosts(int Hp, int Atk, int Def);

/// <summary>How far one unit has grown.</summary>
/// <param name="Xp">Since the last level.</param>
public sealed record UnitState(Tier Tier, int Level, int Xp, int Breaks, int Luck, Boosts Boosts);

/// <param name="Unit">The id in the config.</param>
public sealed record OwnedUnit(long Id, string Unit, UnitState State, bool Locked, bool Equipped, bool InTeam);

internal static class MailContents
{
    /// <summary>The text, or null when somebody made it so long that reading it would hurt. What we send ourselves is far shorter.</summary>
    public const string Column = "CASE WHEN octet_length(contents::text) <= 65536 THEN contents::text END";

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static string Write(IEnumerable<Gift> gifts) => JsonSerializer.Serialize(gifts, Options);

    /// <summary>Null when it says nothing that can be given now. Somebody may have written it by hand, or an id left the config.</summary>
    public static Gift[]? Read(string? contents, GameConfig config)
    {
        if (contents is null) return null;
        try
        {
            Gift[] gifts = [.. (JsonSerializer.Deserialize<Gift?[]>(contents, Options) ?? []).Select(gift => gift ?? throw new JsonException("null"))];
            return gifts.Length > 0 && Array.TrueForAll(gifts, gift => gift.Problem(config) is null) && gifts.Sum(gift => gift.Things) <= PlayerBox.MostThings ? gifts : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
