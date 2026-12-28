using System.Text.Json;
using System.Text.Json.Serialization;
using Game.Config;
using Game.Contracts;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Wallet;
using Npgsql;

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

/// <summary>A unit of a player. Not Growth.OwnedUnit: that one also knows what the content says about it.</summary>
/// <param name="Unit">The id in the config.</param>
public sealed record BoxUnit(long Id, string Unit, GrowthState State, bool Locked = false, bool Equipped = false, bool InTeam = false)
{
    /// <summary>For the reply.</summary>
    public UnitInfo ToInfo() => new()
    {
        Id = Id,
        Unit = Unit,
        Tier = (int)State.Tier,
        Level = State.Level,
        Xp = State.Xp,
        Breaks = State.Breaks,
        Luck = State.Luck,
        BoostHp = State.Boosts.Hp,
        BoostAtk = State.Boosts.Atk,
        BoostDef = State.Boosts.Def,
        Locked = Locked,
    };
}

public static class ItemInfos
{
    /// <summary>For the reply.</summary>
    public static ItemInfo ToInfo(this OwnedItem item) => new()
    {
        Id = item.Id,
        Item = item.Kind,
        Level = item.State.Level,
        Breaks = item.State.Breaks,
        Locked = item.Locked,
        WornBy = item.Worn?.Unit ?? 0,
        Slot = item.Worn?.Slot ?? 0,
    };
}

/// <summary>How a row of the database becomes a unit or an item, for everybody who reads one.</summary>
internal static class Rows
{
    public const string Units =
        """
        SELECT id, unit, tier, level, xp, breaks, luck, boost_hp, boost_atk, boost_def, locked,
            EXISTS (SELECT FROM equipment e WHERE e.player_id = @me AND e.worn_by = u.id),
            EXISTS (SELECT FROM teams t WHERE t.player_id = @me AND t.unit_id = u.id)
        FROM units u WHERE player_id = @me
        """;

    public const string Items = "SELECT id, item, level, breaks, locked, worn_by, worn_slot FROM equipment WHERE player_id = @me";

    public static BoxUnit Unit(NpgsqlDataReader row) => new(
        row.GetInt64(0), row.GetString(1),
        new((UnitTier)row.GetInt16(2), row.GetInt32(3), row.GetInt32(4), row.GetInt32(5), row.GetInt32(6), new(row.GetInt32(7), row.GetInt32(8), row.GetInt32(9))),
        row.GetBoolean(10), row.GetBoolean(11), row.GetBoolean(12));

    public static OwnedItem Item(NpgsqlDataReader row) => new(
        row.GetInt64(0), row.GetString(1), new(row.GetInt32(2), row.GetInt32(3)), row.GetBoolean(4), row.IsDBNull(5) ? null : new(row.GetInt64(5), row.GetInt16(6)));
}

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

    public static string WriteFacts(IEnumerable<MailFact> facts) => JsonSerializer.Serialize(facts.Select(fact => new Fact(fact.Name, fact.Count)), Options);

    /// <summary>None when somebody wrote something else there: then the app shows the text without them.</summary>
    public static MailFact[] ReadFacts(string? facts)
    {
        try
        {
            return facts is null ? [] : [.. JsonSerializer.Deserialize<Fact[]>(facts, Options)!.Select(fact => new MailFact { Name = fact.Name, Count = fact.Count })];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private sealed record Fact(string Name, long Count);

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
