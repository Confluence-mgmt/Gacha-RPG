using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using Game.Config;
using Game.Server.Box;
using Game.Server.Wallet;

namespace Game.Server.Admin;

/// <summary>So many of one thing, for each player who gets the gift.</summary>
/// <param name="Id">An id of the config.</param>
internal sealed record GiftLine(GiftKind Kind, string Id, long Count)
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase, allowIntegerValues: false) },
    };

    public static string Write(IEnumerable<GiftLine> lines) => JsonSerializer.Serialize(lines, Options);

    public static GiftLine[] Read(string text) => JsonSerializer.Deserialize<GiftLine[]>(text, Options) ?? [];
}

/// <summary>What the form says. No database in here.</summary>
/// <param name="Id">Made with the form. A form that is sent twice has the same one.</param>
/// <param name="Player">Null: everybody.</param>
/// <param name="Note">Why, for the founder. The game never shows it, only the export of the player whom the gift is for.</param>
internal sealed record GiftOrder(Guid Id, Guid? Player, IReadOnlyList<GiftLine> Lines, string Note)
{
    public const int MostNote = 200;
    public const int MostThings = 100;

    /// <summary>Why it cannot be sent, as a word for the log and for AdminWords. Null: it can.</summary>
    public string? Problem(GameConfig config)
    {
        if (Id == Guid.Empty || Player == Guid.Empty) return "no_player";
        if (Note.Length > MostNote || Note.Any(char.IsControl)) return "bad_note";
        if (Lines.Count == 0) return "empty";
        if (Lines.Any(line => line.Count < 1)) return "bad_count";
        if (Lines.Sum(line => line.Kind == GiftKind.Goods ? 0m : line.Count) > MostThings) return "too_many";
        return ProblemOfLines(Lines, config);
    }

    /// <summary>Also asked when it is given: another config may be live by then.</summary>
    public static string? ProblemOfLines(IEnumerable<GiftLine> lines, GameConfig config) =>
        Gifts(lines, () => 0).Any(gift => gift.Problem(config) != null) ? "unknown_thing" : null;

    /// <summary>Whether a slip would hurt, or many small ones. In numbers without a limit, so that nothing huge can look small.</summary>
    /// <param name="recent">What was given in the last 24 hours.</param>
    /// <param name="times">How many times the limit it may come to.</param>
    public static bool IsLarge(IEnumerable<GiftLine> lines, long players, IReadOnlyDictionary<GiftSort, BigInteger> recent, AdminSettings settings, int times = 1)
    {
        var sums = new Dictionary<GiftSort, BigInteger>();
        Add(sums, lines, players);
        return sums.Any(sum => sum.Value + recent.GetValueOrDefault(sum.Key) > (BigInteger)LimitOf(sum.Key, settings) * times);
    }

    public static void Add(Dictionary<GiftSort, BigInteger> sums, IEnumerable<GiftLine> lines, long players)
    {
        foreach (var line in lines) sums[SortOf(line)] = sums.GetValueOrDefault(SortOf(line)) + ((BigInteger)line.Count * players);
    }

    public static long LimitOf(GiftSort sort, AdminSettings settings) => sort switch
    {
        GiftSort.Crystals => settings.GiftLimitCrystals,
        GiftSort.Gold => settings.GiftLimitGold,
        GiftSort.Units => settings.GiftLimitUnits,
        GiftSort.Equipment => settings.GiftLimitEquipment,
        _ => settings.GiftLimitMaterials,
    };

    private static GiftSort SortOf(GiftLine line) => line switch
    {
        { Kind: GiftKind.Unit } => GiftSort.Units,
        { Kind: GiftKind.Item } => GiftSort.Equipment,
        { Id: WalletItems.Crystals } => GiftSort.Crystals,
        { Id: WalletItems.Gold } => GiftSort.Gold,
        _ => GiftSort.Materials,
    };

    /// <param name="newLuck">Asked once for each unit.</param>
    public static IReadOnlyList<Gift> Gifts(IEnumerable<GiftLine> lines, Func<int> newLuck) => [.. lines.SelectMany(line => line.Kind switch
    {
        GiftKind.Goods => [Gift.Goods(line.Id, line.Count)],
        // One too many is enough to be refused, and no list of two billion is made for it.
        GiftKind.Unit => Enumerable.Range(0, (int)Math.Min(line.Count, MostThings + 1)).Select(_ => Gift.Unit(line.Id, newLuck())),
        GiftKind.Item => (IEnumerable<Gift>)[Gift.Item(line.Id, (int)Math.Min(line.Count, MostThings + 1))],
        _ => throw new ArgumentOutOfRangeException(nameof(lines), line.Kind, "a new kind of gift"),
    })];
}

/// <summary>What has a limit of its own.</summary>
internal enum GiftSort { Crystals, Gold, Materials, Units, Equipment }

internal enum GiftState { Waiting, Running, Ended }

/// <summary>A gift as it is in the database.</summary>
/// <param name="Until">Accounts made later do not get it.</param>
/// <param name="Players">How many it is for.</param>
/// <param name="Given">How many have it.</param>
internal sealed record SavedGift(
    Guid Id, Guid? Player, DateTime Until, long Players, IReadOnlyList<GiftLine> Lines, string Note, DateTime MadeAt, DateTime? OrderedAt, DateTime? EndedAt, bool Stopped, long Given)
{
    public GiftState State => EndedAt != null ? GiftState.Ended : OrderedAt != null ? GiftState.Running : GiftState.Waiting;

    /// <summary>The same form with the same words, sent once more.</summary>
    public bool IsSame(GiftOrder order) => Id == order.Id && Player == order.Player && Note == order.Note && Lines.SequenceEqual(order.Lines);
}
