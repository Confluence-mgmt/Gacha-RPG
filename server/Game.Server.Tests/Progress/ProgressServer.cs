using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Drops;
using Game.Server.Hosting;
using Game.Server.Progress;
using Game.Server.Summon;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using KnobRelease = Game.Server.Tests.Drops.KnobRelease;
using Game.Server.Tests.Summon;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using ServerFeature = Game.Server.Progress.Feature;

namespace Game.Server.Tests.Progress;

/// <summary>What a test can turn on its own server: the values that /config does not have yet.</summary>
public sealed class ProgressKnobs
{
    /// <summary>Null: the real ones, and the doubles of the battle tests at the door. Asked once for each config that goes live.</summary>
    public Func<GameConfig, ProgressTerms>? Terms { get; set; }

    /// <summary>Null: as Privacy/ has saved it.</summary>
    public bool? AgeIsGiven { get; set; } = true;

    /// <summary>On a server without a story, where nothing is locked but this. UnlockTests has all of it for real.</summary>
    public ConcurrentDictionary<(Guid Player, ServerFeature Feature), byte> Locked { get; } = [];
}

/// <summary>Comes after the doubles of Battles/, so it wins.</summary>
internal sealed class ProgressKnobsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddSingleton(s => new ProgressKnobs { Terms = s.GetRequiredService<IConfiguration>()[ProgressServer.Setting] is { } name ? ProgressServer.Terms[name] : null });
        services.AddSingleton(s => new ProgressTermsOf(config => (s.GetRequiredService<ProgressKnobs>().Terms ?? ProgressTerms.From)(config)));
        var real = services.Last(one => one.ServiceType == typeof(IAgeAnswer)).ImplementationFactory!; // what the server itself has
        services.AddScoped(s => s.GetRequiredService<ProgressKnobs>() is { AgeIsGiven: not null } knobs ? new TestAge(knobs) : (IAgeAnswer)real(s));
        services.AddScoped<IStageGate>(s => IsReal(s) ? s.GetRequiredService<StageEntry>() : ActivatorUtilities.CreateInstance<TestGate>(s));
        services.AddScoped<IPlayerUnlocks>(s => IsReal(s) ? s.GetRequiredService<PlayerProgress>() : new TestUnlocks(s.GetRequiredService<ProgressKnobs>(), s.GetRequiredService<PlayerProgress>()));
        services.AddSingleton<IStageRelease>(s => IsReal(s) ? s.GetRequiredService<EventRelease>() : ActivatorUtilities.CreateInstance<KnobRelease>(s));
        services.AddScoped<IStageCost>(s => IsReal(s) ? new StandIns() : ActivatorUtilities.CreateInstance<GoldCost>(s));
    }

    private static bool IsReal(IServiceProvider services) => services.GetRequiredService<ProgressKnobs>().Terms is not null;
}

internal sealed class TestUnlocks(ProgressKnobs knobs, PlayerProgress real) : IPlayerUnlocks
{
    public Task NeedAsync(Change change, ServerFeature feature) =>
        knobs.Locked.ContainsKey((change.PlayerId, feature)) ? throw PlayerProgress.Refused(ProgressErrorCodes.FeatureLocked) : Task.CompletedTask;

    public Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, ServerFeature feature, CancellationToken cancel)
    {
        using var ask = command("SELECT 1");
        return Task.FromResult(knobs.Locked.ContainsKey(((Guid)ask.Parameters["me"].Value!, feature)) ? ProgressErrorCodes.FeatureLocked : null);
    }

    public Task SettleAsync(Change change) => real.SettleAsync(change);
}

internal sealed class TestAge(ProgressKnobs knobs) : IAgeAnswer
{
    public async Task<bool> IsGivenAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var ask = command("SELECT count(*) FROM players WHERE id = @me"); // it is asked inside the change
        return knobs.AgeIsGiven == true && await ask.ExecuteScalarAsync(cancel) is 1L;
    }
}

/// <summary>Another feature that is locked for a while, the way README.md of Progress/ says.</summary>
public interface ITestLockedService : IService<ITestLockedService>
{
    UnaryResult<string> Use(LockedRequest request);

    /// <summary>"" when it is open.</summary>
    UnaryResult<string> GetWhyClosed(ServerFeature feature);
}

[MessagePackObject]
public sealed class LockedRequest : IChangeRequest
{
    [Key(0)] public Guid RequestId { get; set; } = Guid.NewGuid();
    [Key(1)] public ServerFeature Feature { get; set; }
    /// <summary>Only that something has changed, such as the rank.</summary>
    [Key(2)] public bool Settle { get; set; }
    [Key(3)] public bool Catch { get; set; }
}

public sealed class TestLockedService(ChangeHandler changes, NpgsqlDataSource database, IPlayerUnlocks unlocks) : PlayerServiceBase<ITestLockedService>(changes), ITestLockedService
{
    public async UnaryResult<string> Use(LockedRequest request) => await ChangeAsync("Test.Locked", request, async change =>
    {
        try
        {
            await (request.Settle ? unlocks.SettleAsync(change) : unlocks.NeedAsync(change, request.Feature));
        }
        catch (RefusedException) when (request.Catch)
        {
            // "Then for free."
        }
        return "used";
    });

    public async UnaryResult<string> GetWhyClosed(ServerFeature feature)
    {
        var me = PlayerId;
        await using var connection = await database.OpenConnectionAsync(Cancel);
        return await unlocks.WhyClosedAsync(sql =>
        {
            var command = new NpgsqlCommand(sql, connection);
            command.Parameters.AddWithValue("me", me);
            return command;
        }, feature, Cancel) ?? "";
    }
}

/// <summary>
/// A server with a small story in which no number is one of the spec: chapters 4 and 7, a draw of three, two redraws, a day
/// that begins at 17:00.
/// </summary>
public sealed class ProgressServer(PostgresFixture postgres) : IAsyncLifetime
{
    public const string Setting = "ProgressTest:Terms";

    /// <summary>A Thursday, 13:00: the day began on Wednesday at 17:00, so it is the one of the sun. Four hours later is that of the moon.</summary>
    public static readonly DateTimeOffset Now = ProgressSamples.T("2026-03-05 13:00");

    public static readonly DateTimeOffset MoonDay = ProgressSamples.T("2026-03-05 17:00");

    public static SummonRules Banner { get; } = new()
    {
        Id = "free_odd",
        Tiers = [new(PullTier.Ascended, 2_500, ["w_king"]), new(PullTier.Star4, 7_500, ["w_twig", "w_leaf"])],
        Featured = null,
        FeaturedShareBp = 0,
        SoftFrom = 0,
        SoftStepBp = 0,
        HardAt = null,
        MultiCount = 3,
        MultiFloor = PullTier.Ascended,
        ChoiceAfter = null,
    };

    /// <summary>With one unit for the second line.</summary>
    private static SummonRules BannerOf(string unit) => Banner with { Tiers = [Banner.Tiers[0], new(PullTier.Star4, 7_500, [unit])] };

    internal static ProgressTerms Odd { get; } = new()
    {
        Story =
        [
            new("t_a", 4, null, [], [new("standing", [new("gold", 70), new("ma_tooth", 2)], new(GoalCount.Falls, 0)), new("alone", [new("gold", 13)], new(GoalCount.Units, 1)), new("blink", [new("gold", 900)], new(GoalCount.Time, 33))]),
            new("t_b", 4, null, ["t_a"], [new("standing", [new("ma_tooth", 9)], new(GoalCount.Falls, 0))]),
            new("t_c", 4, null, ["t_b"], []),
            new("t_a_hard", 4, "t_a", ["t_b", "t_a"], []),
            new("t_d", 7, null, ["t_c"], []),
        ],
        Unlocks =
        [
            new(ServerFeature.Shop, Stage: "t_b"), new(ServerFeature.DailyMissions, Stage: "t_a", Rank: 3), new(ServerFeature.GiantBosses, Stage: "t_c"), new(ServerFeature.Awakening, Chapter: 4),
            new(ServerFeature.EquipmentUpgrade, Rank: 4), new(ServerFeature.Friends, Rank: 5), new(ServerFeature.Coop, Rank: 6), new(ServerFeature.Arena, Rank: 7), new(ServerFeature.Guilds, Rank: 8),
            new(ServerFeature.WeeklyRaid, Rank: 2, Unit: UnitNeed.AwakenedUnit), new(ServerFeature.Ascension, Unit: UnitNeed.AscendedUnitAtCap),
        ],
        Starters = ["w_sun", "w_moon"],
        FirstStages = ["t_a"],
        LaterStages = ["t_b"],
        FreeBanner = Banner,
        Redraws = 2,
        Daily = [new("n_moon", "moon"), new("n_sun", "sun")],
        Week = Enum.GetValues<DayOfWeek>().ToDictionary(day => day, day => (IReadOnlyList<string>)(day == DayOfWeek.Thursday ? ["moon"] : ["sun"])),
        Calendar = new(17, DayOfWeek.Thursday),
    };

    private static ProgressTerms Shorter => Odd with
    {
        Story = [.. Odd.Story!.Where(stage => stage.Id is not ("t_a" or "t_a_hard")).Select(stage => stage.Id is "t_b" or "t_d" ? stage with { After = [] } : stage)],
        Unlocks = [.. Odd.Unlocks!.Select(row => row.Stage == "t_a" ? row with { Stage = "t_b" } : row)],
        FirstStages = ["t_b"],
        LaterStages = ["t_c"],
    };

    public static Dictionary<string, Func<GameConfig, ProgressTerms>> Terms { get; } = new()
    {
        ["odd"] = _ => Odd,
        ["odd_without_unlocks"] = _ => Odd with { Unlocks = null, Redraws = null },
        ["shorter"] = config => config.Tables.StageTable.TryFindById("t_a", out var _) ? Odd : Shorter,
        ["closed_later"] = config => config.Tables.StageTable.TryFindById("nobody", out var _) ? Odd : Odd with { Story = null },
        ["only_twig"] = _ => Odd with { FreeBanner = BannerOf("w_twig") },
        ["only_leaf"] = _ => Odd with { FreeBanner = BannerOf("w_leaf") },
        ["new_stage"] = _ => Odd with { Story = [.. Odd.Story!, new("t_x", 4, null, ["t_c"], [])] },
        ["moved_stage"] = _ => Odd with { Story = [.. Odd.Story!.Select(stage => stage.Id == "t_d" ? stage with { Chapter = 4 } : stage), new("t_x", 7, null, ["t_d"], [])] },
        ["chapter_between"] = _ => Odd with { Story = [.. Odd.Story!, new("t_x", 5, null, ["t_c"], [])] },
        ["shorter_chapter"] = _ => Odd with
        {
            Story = [.. Odd.Story!.Select(stage => stage.Id == "t_c" ? stage with { Chapter = 7 } : stage)],
            Unlocks = [.. Odd.Unlocks!.Select(row => row.Chapter is null ? row : new(row.Feature, Rank: 90))],
        },
        ["starter"] = _ => Odd with { Starters = ["w_sun", "w_ghost"] },
        ["pool"] = _ => Odd with { FreeBanner = Banner with { Tiers = [new(PullTier.Ascended, 2_500, ["w_king"]), new(PullTier.Star4, 7_500, ["w_leaf", "u_ace"])] } },
        ["pool_ghost"] = _ => Odd with { FreeBanner = Banner with { Tiers = [new(PullTier.Ascended, 2_500, ["w_king"]), new(PullTier.Star4, 7_500, ["w_ghost"])] } },
        ["stage"] = _ => Odd with { Story = [.. Odd.Story!, new("t_ghost", 7, null, ["t_d"], [])] },
        ["daily"] = _ => Odd with { Daily = [.. Odd.Daily!, new("n_ghost", null)] },
        ["event"] = _ => Odd with { Story = [.. Odd.Story!, new("v_fair", 7, null, ["t_d"], [])] },
        ["raid"] = _ => Odd with { Daily = [.. Odd.Daily!, new("r_king", null)] },
        ["reward"] = _ => Odd with { Story = [.. Odd.Story!, new("t_x", 7, null, ["t_d"], [new("one", [new("ghost", 1)], new(GoalCount.Falls, 0))])] },
        ["first"] = _ => Odd with { Story = [.. Odd.Story!, new("t_x", 7, null, ["t_d"], [], [new("ghost", 1)])] },
        ["need"] = _ => Odd with { Story = [.. Odd.Story!, new("t_x", 7, null, ["t_d"], [new("one", [new("gold", 1)])])] },
        ["order"] = _ => Odd with { Story = [.. Odd.Story!.Reverse()] },
        ["broken_and_missing"] = _ => Odd with { Starters = ["w_sun", "w_ghost"], Week = null },
    };

    private static readonly string[] Rats = ["t_a", "t_b", "t_c", "t_a_hard", "t_d", "t_x", "n_moon", "n_sun", "v_fair", "nobody"];

    /// <summary>With the units and stages of the battle tests, so that their team can win.</summary>
    public static (string File, string Text)[] Files { get; } = FilesWithout();

    public static (string Name, string Value) Content { get; } = TestConfig.With(Files);

    public TestServer Server { get; private set; } = null!;

    /// <summary>The same database behind another server, as during a deploy.</summary>
    public TestServer Twin { get; private set; } = null!;

    public ProgressKnobs Knobs => Server.Services.GetRequiredService<ProgressKnobs>();

    public DailyKnobs Clock => Server.Services.GetRequiredService<DailyKnobs>();

    /// <summary>Each roll gives the highest number: the worst tier, and the first unit of it. The last of a multi has only the Ascended one.</summary>
    public static int High(int limit) => limit - 1;

    public Task<string> NewDatabaseAsync() => postgres.NewDatabaseAsync();

    public async Task InitializeAsync()
    {
        var database = await postgres.NewDatabaseAsync();
        Server = await StartAsync(database);
        Twin = await StartAsync(database);
    }

    public static async Task<TestServer> StartAsync(string database, string terms = "odd", (string File, string Text)[]? files = null, params (string Name, string Value)[] more)
    {
        var server = await TestServer.StartAsync(database, [TestConfig.With(files ?? Files), DailyServer.AnyTime, (Setting, terms), .. more]);
        server.Services.GetRequiredService<DailyKnobs>().Now = Now;
        return server;
    }

    public async Task DisposeAsync()
    {
        await Server.DisposeAsync();
        await Twin.DisposeAsync();
    }

    /// <summary>Everything as it was at the start of the test class.</summary>
    public void Reset()
    {
        foreach (var server in new[] { Server, Twin })
        {
            SummonContent.Knobs(server).Dice = High;
            server.Services.GetRequiredService<DailyKnobs>().Now = Now;
            var knobs = server.Services.GetRequiredService<ProgressKnobs>();
            (knobs.Terms, knobs.AgeIsGiven) = (Terms["odd"], true);
        }
    }

    public async Task<Walker> PlayerAsync(TestServer? server = null)
    {
        server ??= Server;
        var player = await server.NewPlayerAsync();
        await ExecuteAsync(server.Database, "UPDATE players SET created_at = @at WHERE id = @me", ("me", player.Id), ("at", Now.AddDays(-40)));
        Battles.Knobs.Of(player.Id).Drops = [];
        return new(server, player);
    }

    /// <summary>Another config under players who are in the middle of something.</summary>
    /// <param name="energy">Another one each time, or the config is the same as before and nothing is asked anew.</param>
    internal static void GoLive(TestServer server, ProgressTerms terms, (string File, string Text)[]? files = null, int energy = 6)
    {
        server.Services.GetRequiredService<ProgressKnobs>().Terms = _ => terms;
        var all = ConfigFiles.FromFolder(TestConfig.With(files ?? Files).Value);
        SummonContent.GoLive(server, all.With("stages", all.Text("stages")!.Replace("\"energy\": 6", $"\"energy\": {energy}", StringComparison.Ordinal)));
    }

    /// <summary>The config without these units and stages.</summary>
    public static (string File, string Text)[] FilesWithout(params string[] gone) =>
    [
        .. BattleSamples.Files.Where(file => file.File is not ("growth" or "units" or "stages" or "enemies" or "shop")),
        ("shop", """{ "currencies": [{ "id": "crystals" }, { "id": "dupe_token" }, { "id": "fair_coin" }, { "id": "again_coin" }], "shops": [] }"""),
        ("enemies", """
            { "enemies": [{ "id": "e_rat", "element": "neutral", "race": "beast", "movement": "melee", "halfWidthMilli": 500, "stats": { "hp": 400000, "atk": 90, "def": 100 }, "skills": ["k_bite"] }] }
            """),
        ("units", $$"""{ "units": [{{string.Join(", ", new[]
        {
            Unit("u_ace", 5, "awakened"), Unit("u_mate", 5, "awakened"), Unit("u_three", 5, "awakened"), Unit("u_four", 5, "awakened"), Unit("u_five", 5, "awakened"),
            Unit("w_sun", 4, "star4"), Unit("w_moon", 4, "star4"), Unit("w_leaf", 4, "star4"), Unit("w_twig", 4, "star4"), Unit("w_king", 5, "ascended"),
        }.Where(unit => !gone.Any(id => unit.Contains($"\"{id}\"", StringComparison.Ordinal))))}}] }"""),
        ("stages", $$"""
            { "stages": [
              {{string.Join(", ", Rats.Except(gone).Select(id => $$"""{ "id": "{{id}}", "energy": 6, "waves": [{ "enemies": [{ "enemy": "e_rat", "xMilli": 9000, "depthMilli": 2000 }] }] }"""))}},
              { "id": "x_giant", "energy": 11, "waves": [{ "enemies": [{ "boss": "b_rat", "xMilli": 9000, "depthMilli": 2000 }] }] },
              { "id": "r_king", "energy": 11, "waves": [{ "enemies": [{ "boss": "b_rat", "xMilli": 9000, "depthMilli": 2000 }] }] }] }
            """),
        ("bosses", """
            { "rules": { "brokenMs": 10000, "orbsToCast": 5, "orbMs": 5000, "bigAttackWarningMs": 2000, "castCancelledBy": ["broken"] },
              "bosses": [{ "id": "b_rat", "enemy": "e_rat", "breakBar": 32000, "orbMs": 29000, "bigAttack": "k_bite" }] }
            """),
        ("growth", """{ "materials": [{ "id": "ma_tooth", "unearnable": "test" }, { "id": "xp_big", "unearnable": "test" }], "steps": [] }"""),
        ("events", """{ "events": [{ "id": "fair", "closed": "a test", "stages": [{ "stage": "v_fair" }] }] }"""),
        ("raids", $$"""{ "raids": [{ "id": "king", "stage": "r_king" }{{(gone.Contains("nobody") ? "" : """, { "id": "empty", "stage": "nobody" }""")}}] }"""),
    ];

    private static string Unit(string id, int stars, string tier) => $$"""
        { "id": "{{id}}", "stars": {{stars}}, "tier": "{{tier}}", "element": "fire", "race": "human", "damageType": "physical", "role": "attacker", "movement": "melee",
          "stats90": { "hp": 1, "atk": 1, "def": 1 }, "basic": "k_basic", "skill": "k_skill", "arts": "k_arts", {{(tier == "star4" ? "" : "\"trueArts\": \"k_true\",")}} {{(tier is "awakened" or "ascended" ? "\"superArts\": \"k_super\"," : "")}} "passives": [], "unearnable": "test",
          "slots": [{ "type": "physical", "start": 5, "max": 5 }, { "type": "heal", "start": 3, "max": 5 }, { "type": "support", "start": 2, "max": 4 }] }
        """;
}

/// <summary>One player on the way through the first session, with a phone that always shows the newest screen.</summary>
public sealed class Walker(TestServer server, TestPlayer player) : IDisposable
{
    private readonly TestClient phone = server.Connect(player.Token);

    public TestServer Server => server;

    public Guid Id => player.Id;

    public TestClient Phone => phone;

    public IProgressService Progress => phone.Service<IProgressService>();

    /// <summary>The same player with another phone, on another server.</summary>
    public Walker On(TestServer other) => new(other, player);

    public async Task<ProgressInfo> LookAsync() => await Progress.GetProgress();

    public async Task<FirstSessionInfo> SessionAsync() => (await LookAsync()).Session;

    public async Task<ProgressReply> OpenAsync() => await Progress.Open(new() { RequestId = Guid.NewGuid() });

    public async Task<ProgressReply> PassAsync(SessionStep step, string? seen = null) =>
        await Progress.PassStep(new() { RequestId = Guid.NewGuid(), Seen = seen ?? (await SessionAsync()).Seen, Step = step });

    public async Task<ProgressReply> ChooseAsync(string unit, string? seen = null) =>
        await Progress.ChooseStarter(new() { RequestId = Guid.NewGuid(), Seen = seen ?? (await SessionAsync()).Seen, Unit = unit });

    public async Task<ProgressReply> DrawAsync(string? seen = null) => await Progress.DrawFree(new() { RequestId = Guid.NewGuid(), Seen = seen ?? (await SessionAsync()).Seen });

    public async Task<ProgressReply> KeepAsync(string? seen = null) => await Progress.KeepFree(new() { RequestId = Guid.NewGuid(), Seen = seen ?? (await SessionAsync()).Seen });

    /// <summary>Does what each step wants, up to this one.</summary>
    public async Task<ProgressInfo> ToAsync(SessionStep step)
    {
        for (var now = await LookAsync(); ; now = await LookAsync())
        {
            if (now.Session.Step == step) return now;
            await DoAsync(now.Session.Step);
        }
    }

    public Task DoAsync(SessionStep step) => step switch
    {
        SessionStep.Starter => ChooseAsync("w_moon"),
        SessionStep.FreeSummon => DrawAndKeepAsync(),
        SessionStep.FirstStages => WinAsync("t_a"),
        SessionStep.Grow => GrowAsync(),
        SessionStep.LaterStages => WinAsync("t_b"),
        _ => PassAsync(step),
    };

    public async Task DrawAndKeepAsync()
    {
        if ((await SessionAsync()).Free!.Draws == 0) await DrawAsync();
        await KeepAsync();
    }

    public async Task GrowAsync()
    {
        await LevelUpAsync();
        await WearAsync();
    }

    /// <summary>What Growth/ writes down for a level up, and with another reason what others write.</summary>
    public async Task LevelUpAsync(string reason = Game.Server.Growth.GrowthService.LevelUpCall)
    {
        await using var scope = server.Services.CreateAsyncScope();
        var today = DateOnly.FromDateTime(server.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
        await scope.ServiceProvider.GetRequiredService<ChangeHandler>().RunForJobAsync($"Test.{Guid.NewGuid()}", today, Id, async (change, request) =>
        {
            var box = scope.ServiceProvider.GetRequiredService<PlayerBox>();
            await using var read = change.Command("SELECT min(id) FROM units WHERE player_id = @me");
            var unit = (await box.UnitsAsync(change, [(long)(await read.ExecuteScalarAsync(change.Cancel))!]))[0];
            await box.SaveAsync(change, request, reason, unit.Id, unit.State with { Level = unit.State.Level + 1 });
            return 0;
        }, default);
    }

    public async Task WearAsync()
    {
        await phone.GiveAsync(Gift.Item("eq_sword"));
        await ExecuteAsync(server.Database, "UPDATE equipment SET worn_by = (SELECT min(id) FROM units WHERE player_id = @me), worn_slot = 0 WHERE player_id = @me", ("me", Id));
    }

    /// <summary>The team of the battle tests, made on first use.</summary>
    internal async Task<Fighter> FighterAsync()
    {
        const string ids = "SELECT count(*) FROM units WHERE player_id = @me AND unit IN ('u_ace', 'u_mate')";
        if (await ScalarAsync<long>(server.Database, ids, ("me", Id)) == 0) await phone.GiveAsync(Gift.Unit("u_ace", 4), Gift.Unit("u_mate", 6));
        var units = await BattleSamples.IdsAsync(server, Id, "(SELECT player_id, unit, max(id) AS id FROM units GROUP BY player_id, unit) AS u", "unit");
        return new(server, player, units["u_ace"], units["u_mate"], []);
    }

    /// <summary>A real battle, from the door to the reward.</summary>
    public async Task<FinishBattleReply> WinAsync(string stage)
    {
        using var fighter = await FighterAsync();
        var info = await fighter.StartAsync(stage);
        var played = info.Play(ProgressServer.Content);
        Assert.True(played.Won, $"{stage} was not won");
        return await fighter.FinishAsync(played);
    }

    public Task RankAsync(int rank) => ExecuteAsync(server.Database, "UPDATE players SET rank = @rank WHERE id = @me", ("me", Id), ("rank", rank));

    public Task<long> CountAsync(string table) => ScalarAsync<long>(server.Database, $"SELECT count(*) FROM {table} WHERE player_id = @me", ("me", Id));

    /// <summary>Everything that this feature has written down for the player.</summary>
    public Task<string> RowsAsync() => ScalarAsync<string>(server.Database,
        """
        SELECT concat_ws(' / ', (SELECT p::text FROM progress p WHERE player_id = @me),
            (SELECT string_agg(s::text, ' ' ORDER BY stage) FROM progress_stages s WHERE player_id = @me), (SELECT string_agg(g::text, ' ' ORDER BY stage, goal) FROM progress_goals g WHERE player_id = @me),
            (SELECT string_agg(feature, ' ' ORDER BY feature) FROM progress_features WHERE player_id = @me),
            (SELECT string_agg(c::text, ' ' ORDER BY chapter) FROM progress_chapters c WHERE player_id = @me))
        """, ("me", Id));

    public Task<string> UnitsAsync() => ScalarAsync<string>(server.Database, "SELECT coalesce(string_agg(unit, ' ' ORDER BY id), '') FROM units WHERE player_id = @me", ("me", Id));

    public Task<long> HeldAsync(string item) =>
        ScalarAsync<long>(server.Database, "SELECT coalesce((SELECT amount FROM wallet WHERE player_id = @me AND item = @item), 0)", ("me", Id), ("item", item));

    /// <summary>Refused with this code, with the screen as it is now, and nothing is written.</summary>
    public async Task RefusedAsync(string code, Func<Task> call)
    {
        var before = (await RowsAsync(), await UnitsAsync());
        var refusal = await Assert.ThrowsAsync<RpcException>(call);
        Assert.Equal((StatusCode.FailedPrecondition, code), (refusal.StatusCode, refusal.Status.Detail));
        Assert.Equal((await SessionAsync()).Seen, ProgressRefused.Of(refusal)?.Now.Seen);
        Assert.Equal(before, (await RowsAsync(), await UnitsAsync()));
    }

    /// <summary>Waits for all: the answers, and the codes of those that were refused.</summary>
    public static async Task<(ProgressReply[] Won, string[] Refused)> TogetherAsync(params Task<ProgressReply>[] calls)
    {
        var (won, refused) = (new List<ProgressReply>(), new List<string>());
        foreach (var call in calls)
        {
            try
            {
                won.Add(await call);
            }
            catch (RpcException e)
            {
                refused.Add(e.Status.Detail);
            }
        }
        return ([.. won], [.. refused]);
    }

    public void Dispose() => phone.Dispose();
}
