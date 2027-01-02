using System.Collections.Concurrent;
using Game.Balance;
using Game.Config;
using Game.Server.Arena;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Daily;
using Game.Server.Drops;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Progress;
using Game.Server.Ranks;
using Game.Server.Rooms;
using Game.Server.Selling;
using Game.Server.Shops;
using Game.Server.Social;
using Game.Server.Summon;
using Game.Server.WeeklyRaid;
using Microsoft.Extensions.Logging.Abstractions;
using HouseTeam = Game.Server.Arena.HouseTeam;

namespace Game.Economy;

/// <summary>Where a stage belongs. The server calls both kinds of bosses a raid, because only a room can begin them.</summary>
public enum PlaceKind { None, Story, Daily, Giant, WeeklyRaid }

/// <summary>What the bot knows about a stage. The rolls are those of the server, the average is only for choosing where to play.</summary>
/// <param name="Seconds">What its level is built for (section 6.10).</param>
/// <param name="Average">Of each thing, what one win gives on average.</param>
public sealed record Place(Stage Stage, PlaceKind Kind, StageDrops<Reward>? Drops, int Seconds, IReadOnlyDictionary<string, double> Average)
{
    public string Id => Stage.Id;

    public int Level => Stage.Level ?? 1;
}

/// <summary>
/// The rule classes of the server, made from one config the way the server makes them at its start. The simulator asks them for everything
/// that the game decides, and has no rule of its own.
/// </summary>
public sealed class Rules
{
    public Rules(ServerConfig server, DateTimeOffset start)
    {
        Config = server.Live;
        DailyRules daily = DailyRules.From(Config);
        Daily = new(daily, Config);
        Calendar = new(daily.DayStartsAtUtcHour, daily.WeekStartsOn);
        Progress = new(Config, ProgressTerms.From(Config));
        Story = Progress.Book ?? throw new InvalidOperationException($"The story is closed: {string.Join(", ", Progress.Missing)}");
        Growth = GrowthBook.Of(Config);
        Workshop = EquipmentBook.Of(Config);
        Growing = GrowthTerms.From(Config).Rules;
        Stones = EquipmentTerms.From(Config).Rules.BreakStones;
        var shops = ShopContent.From(Config);
        Shops = new(shops, Config, start);
        _always = [.. shops.Shops.Where(shop => shops.Events.All(plan => plan.Shop != shop.Id))];
        MostAtOnce = shops.Rules.MostAtOnce;
        Unearnable = Goods.Where(good => good.Unearnable != null).Select(good => good.Id).ToHashSet(StringComparer.Ordinal);
        Ranks = new(Config.Ranks!);
        ArenaTerms = Game.Server.Arena.ArenaTerms.From(Config).Terms ?? throw new InvalidOperationException("The Arena is closed");
        Arena = new(ArenaTerms.Rules);
        House = [.. ArenaTerms.House.Select(team => new HouseTeam(team.Id, ArenaTerms.Power.Of(team.Units)))];
        var raid = RaidTerms.From(Config);
        RaidTerms = raid.Terms ?? throw new InvalidOperationException($"The Weekly Raid is closed: {string.Join(", ", raid.Missing)}");
        Raids = new(raid);
        Guild = GuildTerms.From(Config).Guild;
        Guilds = new(Guild);
        GuildClock = new(daily);
        Met = new(FriendTerms.From(Config).FirstBattle);
        Banners = new(Config, SummonTerms.From(Config), NullLogger<SummonBook>.Instance);
        Box = BoxRules.From(Config);
        Selling = SellingTerms.From(Config);
        Rooms = RoomTerms.From(Config).Rules;
        var drops = new DropBook(new(DropTerms.From), new AlwaysOut(), NullLogger<DropBook>.Instance);
        Luck = LuckRules.From(Config);
        var bench = new Bench(Config, Party.Shipped);
        Places = Config.Tables.StageTable.All.Select(stage => new Place(
            stage, KindOf(stage), drops.RulesOf(Config, stage), stage.Waves.Sum(bench.SecondsOf), AverageOf(stage))).ToDictionary(place => place.Id, StringComparer.Ordinal);
        Giants = [.. Places.Values.Where(place => place.Kind == PlaceKind.Giant)];
    }

    public GameConfig Config { get; }
    public DailyBook Daily { get; }
    public GameCalendar Calendar { get; }
    public ProgressContent Progress { get; }
    public ProgressBook Story { get; }
    public GrowthBook Growth { get; }
    public EquipmentBook Workshop { get; }
    public GrowthRules Growing { get; }
    public IReadOnlyDictionary<EquipType, string> Stones { get; }
    public ShopsOfConfig Shops { get; }
    public int MostAtOnce { get; }
    public IReadOnlySet<string> Unearnable { get; }
    public RankBook Ranks { get; }
    public ArenaTerms ArenaTerms { get; }
    public ArenaBook Arena { get; }
    public IReadOnlyList<HouseTeam> House { get; }
    public RaidTerms RaidTerms { get; }
    public RaidBook Raids { get; }
    public GuildRules Guild { get; }
    public GuildHall Guilds { get; }
    public GuildClock GuildClock { get; }
    public FirstBattles Met { get; }
    public SummonBook Banners { get; }
    public BoxRules Box { get; }
    public SellingTerms Selling { get; }
    public RoomRules Rooms { get; }
    public LuckRules Luck { get; }
    public IReadOnlyDictionary<string, Place> Places { get; }
    public IReadOnlyList<Place> Giants { get; }

    /// <summary>All things that a player has a number of, as the config names them.</summary>
    public IEnumerable<(string Id, string? Unspendable, string? Unearnable)> Goods =>
        [.. Config.Tables.CurrencyTable.All.Select(row => (row.Id, row.Unspendable, row.Unearnable)), .. Config.Tables.MaterialTable.All.Select(row => (row.Id, row.Unspendable, row.Unearnable))];

    /// <summary>Kept for each moment: the visits of all players of a type begin together, and making a banner takes long.</summary>
    public IReadOnlyList<OpenBanner> OpenBanners(DateTimeOffset now) => _open.GetOrAdd(now, Banners.Open);

    private readonly ConcurrentDictionary<DateTimeOffset, IReadOnlyList<OpenBanner>> _open = new();

    /// <summary>Power of these units at this level, without breaks and equipment. Kept, because every player asks it often.</summary>
    public ConcurrentDictionary<(string Units, int Level), long> PowerAtLevel { get; } = new();

    private PlaceKind KindOf(Stage stage) => Progress.UseOf(stage) switch
    {
        StageUse.Story => PlaceKind.Story,
        StageUse.Daily => PlaceKind.Daily,
        StageUse.Raid => RaidTerms.Bosses.Any(boss => boss.Levels.Any(level => Config.Tables.RaidTable.FindById(level.Raid).Stage == stage.Id)) ? PlaceKind.WeeklyRaid : PlaceKind.Giant,
        _ => PlaceKind.None,
    };

    /// <summary>The sources of income in files of their own, see <see cref="IIncome"/>. One object of each for every player.</summary>
    public IReadOnlyList<Func<Rules, IIncome>> Incomes { get; init; } = Economy.Incomes.Found;

    /// <summary>The lines of all shops that are always there and sell this for other materials.</summary>
    public IReadOnlyList<ShopLine> LinesForMaterials(string item) => _forMaterials.GetOrAdd(item, it =>
        [.. _always.SelectMany(shop => shop.Lines).Where(line => line.Gives.Any(gain => gain.Item == it) && line.Price.Any(cost => KindOf(cost.Item) != null))]);

    private readonly ConcurrentDictionary<string, IReadOnlyList<ShopLine>> _forMaterials = new(StringComparer.Ordinal);
    private readonly IReadOnlyList<Shop> _always;

    public MaterialKind? KindOf(string item) => Config.Tables.MaterialTable.TryFindById(item, out var material) ? material.Kind : null;

    /// <summary>What a purse or the box can hold.</summary>
    public bool IsThing(string item) => IsGood(item) || Config.Tables.EquipmentTable.TryFindById(item, out _);

    public bool IsGood(string item) => Config.Tables.CurrencyTable.TryFindById(item, out _) || Config.Tables.MaterialTable.TryFindById(item, out _);

    public string StoneFor(string item) => Stones[Enum.Parse<EquipType>(Config.Tables.EquipmentTable.FindById(item).Type.ToString())];

    /// <summary>The one way in which a unit of a player becomes a unit of a fight.</summary>
    public static Fighters Fighters { get; } = new(new Units(), new Items());

    private sealed class Units : IUnitNumbers
    {
        public (UnitGrowth Rules, OwnedUnit Unit) Of(GameConfig config, BoxUnit unit) => (GrowthBook.Of(config).Rules, GrowthBook.Of(config).Owned(unit));
    }

    private sealed class Items : IItemNumbers
    {
        public ItemWorkshop Of(GameConfig config) => EquipmentBook.Of(config).Rules;
    }

    /// <summary>How much of a thing one win gives. All XP items together are one thing.</summary>
    public double Worth(Place place, string want) => want != Player.Xp ? place.Average.GetValueOrDefault(want)
        : Growing.XpItems.Sum(item => place.Average.GetValueOrDefault(item.Id) * item.Xp) + ((double)(place.Stage.UnitXp ?? 0) * ArenaTerms.Rules.TeamSize);

    private Dictionary<string, double> AverageOf(Stage stage) => stage.Drops.SelectMany(id => Config.Tables.DropTable.FindById(id).Entries)
        .Where(entry => entry.Reward.Id != null).GroupBy(entry => entry.Reward.Id!, StringComparer.Ordinal)
        .ToDictionary(same => same.Key, same => same.Sum(entry => (double)entry.Reward.Count * entry.ChanceBp / DropTable.Whole), StringComparer.Ordinal);

    private sealed class AlwaysOut : IStageRelease
    {
        public DateTimeOffset? OutFrom(GameConfig config, Stage stage) => DateTimeOffset.MinValue;
    }
}
