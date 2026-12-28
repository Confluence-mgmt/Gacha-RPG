using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Rooms;
using Game.Server.Summon;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Rooms;
using Game.Server.WeeklyRaid;
using Game.Sim.FromConfig;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Game.Server.Tests.PostgresFixture;
using Feature = Game.Server.Progress.Feature;

namespace Game.Server.Tests.WeeklyRaid;

/// <summary>What the config will say about the raid, for the server of a test.</summary>
internal sealed class RaidKnobs
{
    /// <summary>Null: what the server really does.</summary>
    public Func<GameConfig, RaidPlan>? Plan { get; set; }
}

/// <summary>Comes after the doubles of Progress/, so its unlocks win where a test wants them.</summary>
internal sealed class RaidKnobsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(s => new RaidKnobs { Plan = Is(s) ? _ => RaidServer.PlanAt(DateTimeOffset.UtcNow) : null });
        services.AddSingleton(s => new RaidTermsOf(config => (s.GetRequiredService<RaidKnobs>().Plan ?? RaidTerms.From)(config)));
        var others = services.Last(one => one.ServiceType == typeof(ProgressTermsOf)).ImplementationFactory!;
        services.AddSingleton(s => Is(s) ? new ProgressTermsOf(_ => RaidServer.Story) : (ProgressTermsOf)others(s));
        var open = services.Last(one => one.ServiceType == typeof(IPlayerUnlocks)).ImplementationFactory!; // for tests without a story
        services.AddScoped(s => Is(s) ? s.GetRequiredService<PlayerProgress>() : (IPlayerUnlocks)open(s));
    }

    private static bool Is(IServiceProvider services) => services.GetRequiredService<IConfiguration>()[RaidServer.Setting] is not null;
}

/// <summary>A server with rooms, the unlocks of the spec, and the raid of RaidSamples.Spec whose first week is this one.</summary>
internal sealed class RaidServer(RoomServer rooms) : IAsyncDisposable
{
    public const string Setting = "RaidTest:Terms";

    private const string Levels = "1, 2, 3, 4, 5";

    public static ProgressTerms Story { get; } = ProgressServer.Odd with
    {
        Story = [new("st_story", 1, null, [], []), new("st_later", 1, null, ["st_story"], [])],
        Unlocks =
        [
            .. ProgressServer.Odd.Unlocks!.Where(row => row.Feature != Feature.WeeklyRaid).Select(row => new UnlockRow(row.Feature, Rank: 2)),
            RaidSamples.Spec.Gate,
        ],
        Starters = ["u_ace", "u_mate"],
        FirstStages = ["st_story"],
        LaterStages = ["st_later"],
        FreeBanner = ProgressServer.Banner with { Tiers = [new(PullTier.Star5, 10_000, ["u_three", "u_four"])], MultiFloor = PullTier.Star5 },
        Daily = [new("st_day", null)],
        Week = Enum.GetValues<DayOfWeek>().ToDictionary(day => day, _ => (IReadOnlyList<string>)[]),
    };

    /// <summary>A wyrm that is beaten in seconds, also with the rules of the week.</summary>
    public static (string File, string Text)[] Files { get; } =
    [
        .. RoomServer.Files.Where(file => file.File is not ("stages" or "enemies" or "raids")),
        ("enemies", """
            { "enemies": [
              { "id": "e_rat", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 60000, "atk": 90, "def": 100 }, "skills": ["k_bite"] },
              { "id": "e_wyrm", "kind": "weekly_raid", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 90000, "atk": 90, "def": 100 }, "skills": ["k_bite"] }] }
            """),
        ("bosses", """
            { "rules": { "brokenMs": 10000, "orbsToCast": 5, "orbMs": 5000, "bigAttackWarningMs": 2000, "castCancelledBy": ["broken"] },
              "bosses": [{ "id": "b_wyrm", "enemy": "e_wyrm", "breakBar": 32000, "orbMs": 29000, "bigAttack": "k_bite" }] }
            """),
        ("stages", $$"""
            { "stages": [
              {{string.Join(", ", new[] { "st_rats", "st_story", "st_later", "st_day" }.Select(id => $$"""{ "id": "{{id}}", "energy": 3, {{(id == "st_rats" ? "\"drops\": [\"d_raid\"], \"luckTable\": \"d_luck\"," : "")}} "waves": [{ "enemies": [{ "enemy": "e_rat", "xMilli": 9000, "depthMilli": 2000 }] }] }"""))}},
              {{string.Join(", ", Raids().Select(id => $$"""{ "id": "st_{{id}}", "energy": {{RoomServer.Energy}}, "waves": [{ "enemies": [{ "boss": "b_wyrm", "xMilli": 9000, "depthMilli": 2000 }] }] }"""))}}] }
            """),
        ("raids", $$"""{ "raids": [{ "id": "r_rats", "stage": "st_rats" }, {{string.Join(", ", Raids().Select(id => $$"""{ "id": "{{id}}", "stage": "st_{{id}}" }"""))}}] }"""),
        ("growth", """{ "materials": [{ "id": "ma_tooth", "unearnable": "test" }, { "id": "dust", "unearnable": "test" }], "steps": [] }"""),
    ];

    public static (string Name, string Value) Content { get; } = TestConfig.With(Files);

    /// <summary>The same without this level in raids.json, as a server of before it was there.</summary>
    public static (string Name, string Value) Without(string raid) =>
        TestConfig.With([.. Files.Select(file => file.File != "raids" ? file : (file.File, file.Text.Replace($$""", { "id": "{{raid}}", "stage": "st_{{raid}}" }""", "", StringComparison.Ordinal)))]);

    public RoomServer Rooms => rooms;

    public string Database => rooms.Server.Database;

    public DailyKnobs Clock => rooms.Server.Services.GetRequiredService<DailyKnobs>();

    public RaidKnobs Knobs => rooms.Server.Services.GetRequiredService<RaidKnobs>();

    /// <summary>The week of the wyrm. The next one has the kraken, and then the wyrm comes again.</summary>
    public DateOnly Week { get; private set; }

    public DateTimeOffset NextWeek => RaidSamples.Spec.Calendar.StartOf(Week.AddDays(7));

    /// <summary>What it says about idle players must not matter: the room has halved the drops by its own rules, and the raid follows it.</summary>
    public static RaidPlan PlanAt(DateTimeOffset now) => new(RaidSamples.Spec with { Rooms = RaidSamples.Spec.Rooms with { IdleWinsInFull = 0, IdleShareBp = 1 }, Weeks = [new(RaidSamples.Spec.Calendar.WeekOf(now), [new("wyrm"), new("kraken")])] }, []);

    public static async Task<RaidServer> StartAsync(PostgresFixture postgres, ILoggerProvider? log = null) => await OnAsync(await postgres.NewDatabaseAsync(), log);

    /// <param name="like">Another server on the same database, with the same time. Null: the first one.</param>
    public static async Task<RaidServer> OnAsync(string database, ILoggerProvider? log = null, RaidServer? like = null, params (string Name, string Value)[] more)
    {
        var server = new RaidServer(await RoomServer.OnAsync(database, log, [Content, (Setting, "spec"), .. more]));
        if (like is not null) server.Clock.Now = like.Clock.Now;
        var now = server.Clock.Now!.Value;
        server.Knobs.Plan = _ => PlanAt(now); // from now on time goes on only when a test says so
        server.Week = RaidSamples.Spec.Calendar.WeekOf(now);
        return server;
    }

    /// <summary>With the rank and the unit that the raid wants, and a phone in the rooms.</summary>
    /// <param name="awakened">Whether one of the units is.</param>
    public async Task<RoomPlayer> PlayerAsync(int rank = 20, bool awakened = true, bool connected = true)
    {
        var player = await rooms.PlayerAsync(connected);
        await RankAsync(player.Id, rank);
        await ExecuteAsync(Database, "UPDATE units SET tier = @tier WHERE player_id = @me", ("me", player.Id), ("tier", (short)(awakened ? Tier.Awakened : Tier.Star5)));
        foreach (var rule in RaidSamples.Spec.Rules) player.RaidRules[rule.Id] = setup => RaidSetup.With(setup, [rule]);
        return player;
    }

    public Task RankAsync(Guid player, int rank) => ExecuteAsync(Database, "UPDATE players SET rank = @rank WHERE id = @me", ("me", player), ("rank", rank));

    public async Task<WeeklyRaidInfo> LookAsync(RoomPlayer player)
    {
        using var phone = rooms.Server.Connect(player.Account.Token);
        return await phone.Service<IWeeklyRaidService>().GetWeeklyRaid();
    }

    public async Task<WeeklyRaidRanking> RankingAsync(RoomPlayer player, WeeklyRaidRankingBy by = WeeklyRaidRankingBy.Damage, bool lastWeek = false)
    {
        using var phone = rooms.Server.Connect(player.Account.Token);
        return await phone.Service<IWeeklyRaidService>().GetWeeklyRaidRanking(new() { By = by, LastWeek = lastWeek });
    }

    /// <summary>What a room asks before anybody pays.</summary>
    public async Task<(FightOrder Order, RoomRaidRules Rules)> AskAsync(string raid, params Guid[] players)
    {
        FightOrder order = new(Guid.NewGuid(), raid, players[0], [.. players.Select((player, seat) => new Game.Server.Rooms.Fighter(seat, player, [1]))]);
        await using var scope = rooms.Server.Services.CreateAsyncScope();
        return (order, await RaidsOf(scope, raid).RulesAsync(order, default));
    }

    /// <summary>The part of this feature in the change of the host, without a room around it.</summary>
    public async Task BeginAsync((FightOrder Order, RoomRaidRules Rules) asked)
    {
        await using var scope = rooms.Server.Services.CreateAsyncScope();
        await Changes(scope).RunForJobAsync($"Test.Begin.{asked.Order.FightId}", Today, asked.Order.Payer, async (change, _) =>
        {
            await RaidsOf(scope, asked.Order.Raid).BeginAsync(change, asked.Order, asked.Rules);
            return true;
        }, default);
    }

    public async Task<Guid> BeginAsync(string raid, params Guid[] players)
    {
        var asked = await AskAsync(raid, players);
        await BeginAsync(asked);
        return asked.Order.FightId;
    }

    /// <summary>The part of this feature in the change of a winner, with a name that is never the same: only its own tables can stop a second time.</summary>
    public async Task<RoomRaidReward?> WonAsync(Guid fight, string raid, Guid player, bool acted = true, int idle = 0, DateTimeOffset? at = null, Task? before = null, GameConfig? config = null)
    {
        await using var scope = rooms.Server.Services.CreateAsyncScope();
        await (before ?? Task.CompletedTask);
        return await Changes(scope).RunForJobAsync($"Test.Won.{Guid.NewGuid()}", Today, player, (change, request) => RaidsOf(scope, raid).WonAsync(change, request,
            new(fight, raid, config ?? scope.ServiceProvider.GetRequiredService<GameConfig>(), at ?? Clock.GetUtcNow(), acted, idle, Halved: !acted && idle >= RaidSamples.Spec.Rooms.IdleWinsInFull)), default);
    }

    /// <summary>One line for each week, fight or frame of this player.</summary>
    public Task<string> WeeksAsync(Guid player) => ListAsync("concat_ws(' ', week - @first, wins, crystals)", "weekly_raid_weeks", "week", player);

    public Task<string> FramesAsync(Guid player) => ListAsync("frame", "weekly_raid_frames", "frame", player);

    public Task<string> FightsAsync(Guid player) => ListAsync("concat_ws(' ', week - @first, raid, CASE WHEN paid_at IS NULL THEN 'open' ELSE 'paid' END)", "weekly_raid_fights", "begun_at", player);

    public ValueTask DisposeAsync() => rooms.DisposeAsync();

    private static IRoomRaids RaidsOf(AsyncServiceScope scope, string raid) => scope.ServiceProvider.GetServices<IRoomRaids>().Single(one => one.Has(raid));

    private static ChangeHandler Changes(AsyncServiceScope scope) => scope.ServiceProvider.GetRequiredService<ChangeHandler>();

    private DateOnly Today => DateOnly.FromDateTime(Clock.GetUtcNow().UtcDateTime);

    private static IEnumerable<string> Raids() => new[] { "wyrm", "kraken" }.SelectMany(boss => Levels.Split(", ").Select(level => $"{boss}_{level}"));

    private Task<string> ListAsync(string what, string table, string by, Guid player) => ScalarAsync<string>(Database,
        $"SELECT coalesce(string_agg({what}, ', ' ORDER BY {by}), '') FROM {table}, (SELECT @first::date AS first) AS of WHERE player_id = @me",
        ("me", player), ("first", Week));
}
