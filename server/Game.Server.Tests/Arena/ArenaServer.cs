using System.Collections.Concurrent;
using Game.Config;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Social;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Daily;
using Game.Sim;
using Grpc.Core;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>The terms of a server, until /config has them. A setting names them, so they are there before the server starts.</summary>
internal sealed class ArenaPlans : IFeature
{
    public const string Setting = "Test:ArenaPlan";

    private static readonly ConcurrentDictionary<string, ArenaPlan> All = [];

    public static (string Name, string Value) Use(ArenaTerms terms)
    {
        var name = Guid.NewGuid().ToString();
        All[name] = new(terms, []);
        return (Setting, name);
    }

    /// <summary>For the same servers, from now on: a new config.</summary>
    public static void Change((string Name, string Value) used, ArenaTerms terms) => All[used.Value] = new(terms, []);

    /// <summary>With it the lists ask the real age and deletion of players, and not what a test says of them.</summary>
    public static readonly (string Name, string Value) RealPeople = ("Test:ArenaRealPeople", "yes");

    public void AddServices(IServiceCollection services)
    {
        services.AddScoped(s => s.GetRequiredService<IConfiguration>()[Setting] is { } name ? All[name] : ArenaTerms.From(s.GetRequiredService<GameConfig>()));
        services.AddScoped(s => new ArenaRivals(
            s.GetRequiredService<IConfiguration>()[RealPeople.Name] is null ? s.GetRequiredService<IPlayersWho>() : s.GetRequiredService<PlayersWho>(), s.GetRequiredService<PlayerFriends>()));
    }
}

/// <summary>Two servers on one database, with a time that stands still until a test moves it.</summary>
public sealed class ArenaServer : IAsyncDisposable
{
    /// <summary>No number is one of the spec, and no two that could be mixed up are the same.</summary>
    internal static ArenaRules Rules { get; } = new()
    {
        UnlockRank = 3,
        TeamSize = 3,
        StoredTries = 4,
        TryRegenMs = 700_000,
        FightMs = 810_000,
        BeginnerWins = 2,
        Ranks = [new("low", 2, [new("gold", 11)], [new("gold", 13)]), new("mid", 1, [new("gold", 17)], [new("gold", 19)]), new("top", 3, [new("gold", 23)], [new("gold", 29)])],
        StartRating = 1_300,
        LowestRating = 900,
        RatingStep = 40,
        Expected = [new(0, 5_000), new(50, 6_000), new(150, 7_500)],
        ListSize = 3,
        ListRestMs = 60_000,
        SameOpponentRestMs = 5_000_000,
        MostIdleDays = 40,
        MostLostDefenses = 2,
        LostDefenseRestMs = 3_000_000,
        LowestPowerBp = 5_000,
        HighestPowerBp = 30_000,
        RatingRange = 170,
        BeginnerWinReward = [new("ma_tooth", 1)],
        FighterWinReward = [new("ma_tooth", 2)],
        MasterWinReward = [new("ma_tooth", 5)],
        HouseWinReward = [new("ma_tooth", 3)],
        WeakWinReward = [],
        FirstMasterReward = [new("crystals", 7)],
        SeasonMinWins = 1,
        BeginnerSeasonReward = [new("gold", 31)],
        Places = [new(1, 1_000, [new("crystals", 37), new("eq_sword", 1)]), new(2, 950, [new("crystals", 41)]), new(int.MaxValue, 0, [new("crystals", 43)])],
        RanksLostPerSeason = 1,
        RatingKeptBp = 3_000,
        DayStartsAtUtcHour = 21,
        WeekStartsOn = DayOfWeek.Wednesday,
    };

    /// <summary>"soft" and "hard" are about as strong on paper as u_ace with u_mate, but the first falls at once and the second never.</summary>
    internal static ArenaTerms Terms { get; } = new()
    {
        Rules = Rules,
        Power = new(1_000, 20_000, 5_000),
        House = [new("soft", [Unit("u_three", 900_000, 1, 1, 0)]), new("hard", [Unit("u_three", 200_000_000, 300_000, 9_000, 0), Unit("u_four", 100_000, 100, 50, 1)]), new("prey", [Unit("u_five", 100, 1, 1, 0)])],
        DamageBp = 6_100,
        HealingBp = 8_300,
    };

    private readonly TestServer?[] servers = new TestServer?[2];

    public TestServer Server => servers[0]!;

    public TestServer Second => servers[1]!;

    public string Database => Server.Database;

    public LogCatcher Log { get; } = new();

    public DateTimeOffset Now
    {
        get => Server.Services.GetRequiredService<DailyKnobs>().Now!.Value;
        set
        {
            foreach (var server in servers) server!.Services.GetRequiredService<DailyKnobs>().Now = value;
        }
    }

    internal static async Task<ArenaServer> StartAsync(PostgresFixture postgres, ArenaTerms? terms = null, params (string Name, string Value)[] settings)
    {
        var both = new ArenaServer();
        var database = settings.FirstOrDefault(setting => setting.Name == ServerApp.DatabaseVariable).Value ?? await postgres.NewDatabaseAsync();
        (string, string)[] all = [BattleSamples.Content, DailyServer.AnyTime, ArenaPlans.Use(terms ?? Terms), .. settings];
        for (var i = 0; i < both.servers.Length; i++) both.servers[i] = await TestServer.StartAsync(database, both.Log, all);
        both.Now = ArenaSamples.Noon;
        return both;
    }

    /// <summary>With u_ace and u_mate, who always win against "soft", "prey" and u_three, but only one fight in seven against their equals, and u_three, who only wins against "prey" and another u_three.</summary>
    internal async Task<ArenaPhone> NewAsync(bool open = true, bool defense = true, string[]? defends = null)
    {
        var player = await Server.NewPlayerAsync();
        await ChangeAsync(player.Id, (box, change, request) => box.GiveAsync(change, request, "Test.New",
            [Gift.Unit("u_ace", 4), Gift.Unit("u_mate", 6), Gift.Unit("u_three", 2), Gift.Item("eq_shield"), Gift.Item("eq_sword")]));
        await ExecuteAsync(Database, "UPDATE players SET rank = 3 WHERE id = @me", ("me", player.Id));
        var units = await BattleSamples.IdsAsync(Server, player.Id, "units", "unit");
        await BattleSamples.WearAsync(Server, (await BattleSamples.IdsAsync(Server, player.Id, "equipment", "item"))["eq_shield"], units["u_ace"], 1);
        var phone = new ArenaPhone(this, Server, player, units);
        if (open) await phone.OpenAsync();
        if (open && defense) await phone.DefendAsync(defends ?? ["u_ace", "u_mate"]);
        return phone;
    }

    /// <summary>Work on the box of this player, on the day of the test.</summary>
    internal async Task ChangeAsync(Guid player, Func<PlayerBox, Change, IChangeRequest, Task> work)
    {
        await using var scope = Server.Services.CreateAsyncScope();
        var box = scope.ServiceProvider.GetRequiredService<PlayerBox>();
        await scope.ServiceProvider.GetRequiredService<ChangeHandler>().RunForJobAsync($"Test.{Guid.NewGuid()}", DateOnly.FromDateTime(Now.UtcDateTime), player, async (change, request) =>
        {
            await work(box, change, request);
            return 0;
        }, default);
    }

    internal async Task<ArenaPhone> NewMasterAsync(int rating, string[]? defends = null)
    {
        var phone = await NewAsync(defends: defends);
        await phone.SetAsync("class = 2, rating = @rating, season_fights = 1, season_wins = 1, ranks_paid = 3", ("rating", rating));
        return phone;
    }

    internal ArenaSeasonJob Job(TestServer? server = null) => (server ?? Server).Services.GetRequiredService<ArenaSeasonJob>();

    /// <summary>What a test must not find in the log: a fault of the server.</summary>
    internal string[] Faults => [.. Log.Lines.Where(line => (line.StartsWith("Error", StringComparison.Ordinal) || line.StartsWith("Critical", StringComparison.Ordinal)) && line.Contains("rena", StringComparison.Ordinal))];

    public async ValueTask DisposeAsync()
    {
        foreach (var server in servers.OfType<TestServer>()) await server.DisposeAsync();
    }

    internal static BattleUnit Unit(string id, long health, long attack, long defense, int slot) => new()
    {
        Unit = id,
        Tier = 3,
        MaxHealth = health,
        Attack = attack,
        Defense = defense,
        UnitSlot = slot,
        Items = new string?[3],
        Worn = new BattleItem?[3],
    };
}

/// <summary>One phone of a player in the Arena.</summary>
internal sealed class ArenaPhone(ArenaServer arena, TestServer server, TestPlayer player, Dictionary<string, long> units) : IDisposable
{
    private readonly TestClient _client = server.Connect(player.Token);

    public Guid Id => player.Id;

    public string Token => player.Token;

    public IArenaService Calls => _client.Service<IArenaService>();

    public TestClient Client => _client;

    public long this[string unit] => units[unit];

    public long[] Ids(params string[] kinds) => [.. kinds.Select(kind => units[kind])];

    public ArenaPhone On(TestServer other) => new(arena, other, player, units);

    public async Task<ArenaReply> OpenAsync() => await Calls.OpenArena(new() { RequestId = Guid.NewGuid() });

    public async Task<ArenaReply> DefendAsync(params string[] kinds) => await Calls.SetDefense(new() { RequestId = Guid.NewGuid(), Units = Ids(kinds) });

    public async Task<ArenaReply> FindAsync() => await Calls.FindOpponents(new() { RequestId = Guid.NewGuid() });

    /// <summary>Everything Off, because ArenaPlay plays by hand: else no tap would change anything.</summary>
    public StartArenaRequest Start(Guid opponent, params string[] kinds)
    {
        var units = Ids(kinds is { Length: > 0 } ? kinds : ["u_ace", "u_mate"]);
        const int Off = (int)AutoMode.Off;
        return new()
        {
            RequestId = Guid.NewGuid(),
            OpponentId = opponent,
            Units = units,
            Auto = [.. units.Select(_ => new BattleAuto { Modes = [Off, Off, Off, Off, Off] })],
            ConfigHash = ConfigHash,
            SimVersion = Sim.SimInfo.Version,
        };
    }

    public string ConfigHash => server.Services.GetRequiredService<Game.Server.Configs.ServerConfig>().LiveHash.ToString();

    public async Task<ArenaFightInfo> StartAsync(Guid opponent, params string[] kinds) => await Calls.StartArena(Start(opponent, kinds));

    public async Task<ArenaFightReply> FinishAsync(FinishArenaRequest request) => await Calls.FinishArena(request);

    private static int _places;

    /// <summary>The insert below still meets the rows that its own statement deletes, so never a place that is taken: the server's are 0, 1 and 2.</summary>
    private static short NewPlace() => (short)(100 + Interlocked.Increment(ref _places) % 30000);

    /// <summary>As if the list had brought this player, who is taken as saved now.</summary>
    public Task<Guid> OfferAsync(ArenaPhone rival) => ScalarAsync<Guid>(arena.Database,
        """
        WITH gone AS (DELETE FROM arena_offers WHERE player_id = @me)
        INSERT INTO arena_offers (player_id, place, rival_id, copy, power, rating, too_weak, units)
        SELECT @me, @place, player_id, defense_copy, power, rating, false, ARRAY['u_x'] FROM arena_players WHERE player_id = @rival RETURNING id
        """, ("me", Id), ("place", NewPlace()), ("rival", rival.Id));

    public Task<Guid> OfferHouseAsync(string house, bool weak = false) => ScalarAsync<Guid>(arena.Database,
        """
        WITH gone AS (DELETE FROM arena_offers WHERE player_id = @me)
        INSERT INTO arena_offers (player_id, place, house, power, too_weak, units) VALUES (@me, @place, @house, 5, @weak, ARRAY['u_x']) RETURNING id
        """, ("me", Id), ("place", NewPlace()), ("house", house), ("weak", weak));

    /// <summary>A whole fight, played honestly.</summary>
    public async Task<ArenaFightReply> FightAsync(Guid opponent, params string[] kinds) => await FinishAsync(ArenaPlay.ToTheEnd(await StartAsync(opponent, kinds)));

    public Task SetAsync(string what, params (string Name, object Value)[] values) =>
        ExecuteAsync(arena.Database, $"UPDATE arena_players SET {what} WHERE player_id = @me", [("me", Id), .. values]);

    public Task<T> GetAsync<T>(string what) => ScalarAsync<T>(arena.Database, $"SELECT {what} FROM arena_players WHERE player_id = @me", ("me", Id));

    public Task<string> EndOfAsync(Guid token) => ScalarAsync<string>(arena.Database, "SELECT coalesce(result, 'open') FROM arena_fights WHERE id = @id", ("id", token));

    public Task<long> HeldAsync(string item) => ScalarAsync<long>(arena.Database, "SELECT coalesce((SELECT amount FROM wallet WHERE player_id = @me AND item = @item), 0)", ("me", Id), ("item", item));

    /// <summary>For example "gold 13". Each mail that the end of a season sent.</summary>
    public Task<string> MailAsync() => ScalarAsync<string>(arena.Database, "SELECT coalesce(string_agg(reason || ' ' || contents::text, ' | ' ORDER BY id), '') FROM mail WHERE player_id = @me", ("me", Id));

    public void Dispose() => _client.Dispose();
}

/// <summary>What a phone does with a fight: from the answer and its own config alone.</summary>
internal static class ArenaPlay
{
    public static Server.Battles.Beginning Begin(ArenaFightInfo fight, (string Name, string Value)? content = null) =>
        ArenaFight.Begin(BattleSamples.Load(content ?? BattleSamples.Content), fight.Mine, fight.Theirs, fight.DamageBp, fight.HealingBp, fight.Seed);

    /// <summary>Uses skills and Arts as soon as it can.</summary>
    public static FinishArenaRequest ToTheEnd(ArenaFightInfo fight, (string Name, string Value)? content = null)
    {
        var begin = Begin(fight, content);
        Assert.Equal(fight.StartHash, begin.Fingerprint);
        var battle = begin.Create();
        var taps = new List<BattleTap>();
        while (battle.State.Outcome == BattleOutcome.Running)
        {
            var tick = battle.State.Tick + 1;
            var now = new List<BattleTap>();
            for (var unit = 0; unit < fight.Mine.Length; unit++)
            {
                if (tick % 40 == 5 + unit) now.Add(new() { Tick = tick, UnitSlot = unit, Action = (int)InputAction.Skill, Target = BattleInput.AnyTarget });
                if (tick % 90 == 15 + unit) now.Add(new() { Tick = tick, UnitSlot = unit, Action = (int)InputAction.Arts, Target = BattleInput.AnyTarget });
            }
            battle.Step([.. now.Select(tap => new BattleInput(tap.Tick, 0, tap.UnitSlot, (InputAction)tap.Action, tap.Target))]);
            taps.AddRange(now);
        }
        return new()
        {
            RequestId = Guid.NewGuid(),
            Token = fight.Token,
            Taps = [.. taps],
            Won = battle.State.Outcome == BattleOutcome.Victory,
            Ticks = battle.State.Tick,
            EndHash = battle.StateHash(),
            AppVersion = "1.2.3-test",
        };
    }

    public static FinishArenaRequest Again(this FinishArenaRequest sent, Action<FinishArenaRequest>? change = null)
    {
        FinishArenaRequest again = new() { RequestId = Guid.NewGuid(), Token = sent.Token, Taps = sent.Taps, Won = sent.Won, Ticks = sent.Ticks, EndHash = sent.EndHash, AppVersion = sent.AppVersion };
        change?.Invoke(again);
        return again;
    }

    /// <summary>The code of a refusal, and that it brought the screen.</summary>
    public static async Task<ArenaInfo> RefusedAsync(string code, Func<Task> call)
    {
        var refusal = await Assert.ThrowsAsync<RpcException>(call);
        Assert.Equal(code, refusal.Status.Detail);
        return Assert.IsType<ArenaRefused>(ArenaRefused.Of(refusal)).Now;
    }
}
