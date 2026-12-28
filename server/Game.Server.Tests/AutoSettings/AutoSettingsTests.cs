using Game.Contracts;
using Game.Server.AutoSettings;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Tests.Arena;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Sim;
using Game.Sim.FromConfig;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.AutoSettings;

/// <summary>What Auto does with each unit: kept for the player, and only what a fight would take.</summary>
[Collection(ServerTests.Name)]
public sealed class AutoSettingsTests(PostgresFixture postgres) : IAsyncLifetime
{
    private const int On = (int)AutoMode.On, BossOnly = (int)AutoMode.BossOnly, Off = (int)AutoMode.Off;

    private string _database = "";
    private TestServer _server = null!;

    public async Task InitializeAsync()
    {
        _database = await postgres.NewDatabaseAsync();
        _server = await TestServer.StartAsync(_database, BattleSamples.Content);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    /// <summary>
    /// T-192, done when 1. Everything around each border is sent, and the server says to each what the sim says to it. What was refused changes nothing.
    /// </summary>
    [Fact]
    public async Task OnlyWhatTheSimKnows()
    {
        using var phone = await PhoneAsync();
        var limits = RulesFromConfig.Make(BattleSamples.Load(BattleSamples.Content)).Auto;
        Assert.Equal(5, limits.MaxRulesPerUnit);
        var full = Full();
        await phone.SaveAsync(full);

        var tries = new List<BattleAuto>();
        foreach (var mode in new[] { int.MinValue, -1, 0, 1, 2, 3, 65_537, int.MaxValue }) tries.Add(new() { Modes = [On, On, On, On, mode] });
        for (var count = 0; count < 7; count++) tries.Add(new() { Modes = [.. Enumerable.Repeat(Off, count)] });
        foreach (var arts in new int?[] { null, int.MinValue, -1, 0, 1, 2, 3, 65_536 }) tries.Add(new() { Modes = full.Modes, Arts = arts });
        for (var count = 0; count < 8; count++) tries.Add(new() { Modes = full.Modes, Rules = [.. Enumerable.Repeat(Rule(AutoCondition.WaveIs, 2, ActionSlot.Skill), count)] });
        foreach (var condition in Enumerable.Range(-1, Enum.GetValues<AutoCondition>().Length + 2))
            foreach (var value in new[] { long.MinValue, -1, 0, 1, 2, 99, 100, 101, 902, 999, 1_000, 10_000, 10_001, long.MaxValue })
                tries.Add(new() { Modes = full.Modes, Rules = [Rule((AutoCondition)condition, value, ActionSlot.Arts)] });
        for (var action = -1; action < 13; action++) tries.Add(new() { Modes = full.Modes, Rules = [Rule(AutoCondition.EnemyBroken, 0, (ActionSlot)action)] });
        tries.Add(new() { Modes = null! });
        tries.Add(new() { Rules = null! });
        tries.Add(new() { Rules = [null!] });

        var (yes, no) = (0, 0);
        foreach (var sent in tries)
        {
            var what = Text(sent);
            if (AutoCheck.Find(limits, ToSim(sent)) == AutoProblem.None)
            {
                yes++;
                Assert.Equal(what, Text((await phone.SaveAsync(sent)).Auto));
                Assert.Equal(what, Text(await phone.AutoAsync()));
                await phone.SaveAsync(full);
            }
            else
            {
                no++;
                var refusal = await Assert.ThrowsAsync<RpcException>(() => phone.SaveAsync(sent));
                Assert.True((StatusCode.FailedPrecondition, BattleErrorCodes.BadAuto) == (refusal.StatusCode, refusal.Status.Detail), $"{what}: {refusal.Status}");
                Assert.Equal(Text(full), Text(await phone.AutoAsync()));
            }
        }
        Assert.True(yes > 50 && no > 50, $"{yes} and {no}: one side was hardly asked");
    }

    /// <summary>A condition that the config does not offer to players. The sim would take it, a start would not.</summary>
    [Fact]
    public async Task OnlyWhatTheConfigOffers()
    {
        using var phone = await PhoneAsync();
        var auto = new BattleAuto { Modes = [On], Rules = [Rule(AutoCondition.WaveIs, 2, ActionSlot.Skill)] };
        await phone.SaveAsync(auto);
        var combat = System.Text.Json.Nodes.JsonNode.Parse(BattleSamples.Combat)!;
        combat["rules"]!["auto"]!["conditions"] = new System.Text.Json.Nodes.JsonArray("enemy_broken");
        await using var newer = await TestServer.StartAsync(_database, TestConfig.With([.. BattleSamples.Files.Where(file => file.File != "combat"), ("combat", combat.ToJsonString())]));

        using var there = phone.On(newer);
        await BoxSamples.RefusedAsync(BattleErrorCodes.BadAuto, () => there.SaveAsync(auto));
        // What was saved before stops no start and no page: it is as with a new unit.
        Assert.Null(await there.AutoAsync());
        Assert.Empty((await there.Calls.GetAutoSettings(new())).Units);
        Assert.Null((await OfAsync(newer, phone.Player.Id, phone.Unit)).Single());
        Assert.NotNull(await phone.AutoAsync());
    }

    /// <summary>
    /// T-192, done when 4. Another phone of the player, at another server, has the same. Each unit has its own, and nobody else sees or changes them.
    /// </summary>
    [Fact]
    public async Task OnBothPhones()
    {
        await using var twin = await TestServer.StartAsync(_database, BattleSamples.Content);
        using var phone = await PhoneAsync();
        using var other = phone.On(twin);
        Assert.Null(await other.AutoAsync());

        var auto = Full();
        var saved = await phone.SaveAsync(auto);
        Assert.Equal((phone.Unit, Text(auto)), (saved.UnitId, Text(saved.Auto)));
        Assert.Equal(Text(auto), Text(await other.AutoAsync()));
        // The whole team at once, in the order asked for, each with its own.
        var team = await other.Calls.GetAutoSettings(new() { UnitIds = [phone.Mate, phone.Unit] });
        Assert.Equal([(phone.Mate, "null"), (phone.Unit, Text(auto))], team.Units.Select(one => (one.UnitId, Text(one.Auto))));

        // Without a name: all that have something, for a page on which the team can still change.
        Assert.Equal([(phone.Unit, Text(auto))], (await other.Calls.GetAutoSettings(new())).Units.Select(one => (one.UnitId, Text(one.Auto))));

        // Changed there, and the first one has it. Null takes everything back.
        await other.SaveAsync(new() { Modes = [Off] });
        Assert.Equal(Text(new BattleAuto { Modes = [Off] }), Text(await phone.AutoAsync()));
        Assert.Null((await phone.SaveAsync(null)).Auto);
        Assert.Null(await other.AutoAsync());
        Assert.Equal(0, await ScalarAsync<long>(_database, "SELECT count(*) FROM auto_settings"));

        // Taking back one hero leaves the others as they are.
        await phone.SaveAsync(auto);
        await phone.SaveAsync(auto, phone.Mate);
        await other.SaveAsync(null);
        Assert.Equal([(phone.Mate, Text(auto))], (await phone.Calls.GetAutoSettings(new())).Units.Select(one => (one.UnitId, Text(one.Auto))));
        await phone.SaveAsync(null, phone.Mate);

        // A repeat is the first answer and changes nothing any more.
        var once = new SaveAutoSettingsRequest { RequestId = Guid.NewGuid(), UnitId = phone.Unit, Auto = auto, Seen = await phone.SeenAsync(phone.Unit) };
        var first = Text((await phone.Calls.SaveAutoSettings(once)).Auto);
        await other.SaveAsync(null);
        Assert.Equal(first, Text((await other.Calls.SaveAutoSettings(once)).Auto));
        Assert.Null(await phone.AutoAsync());

        // Somebody else's unit is as if it were not there.
        await phone.SaveAsync(auto);
        using var stranger = await PhoneAsync();
        foreach (var id in new[] { phone.Unit, 0, long.MaxValue })
        {
            foreach (var wanted in new[] { auto, null })
                await NotFoundAsync(async () => await stranger.Calls.SaveAutoSettings(new() { RequestId = Guid.NewGuid(), UnitId = id, Auto = wanted }));
            await NotFoundAsync(async () => await stranger.Calls.GetAutoSettings(new() { UnitIds = [stranger.Unit, id] }));
        }
        Assert.Null((await OfAsync(_server, stranger.Player.Id, phone.Unit)).Single());
        Assert.Equal(Text(auto), Text(await phone.AutoAsync()));
        Assert.Empty((await stranger.Calls.GetAutoSettings(new())).Units);
        foreach (var wrong in new long[][] { null!, [phone.Unit, phone.Unit], [.. Enumerable.Range(1, 41).Select(id => (long)id)] })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await phone.Calls.GetAutoSettings(new() { UnitIds = wrong }));
    }

    /// <summary>
    /// A phone that looked before another one changed something sends all that it saw. It is refused, whether it looked at settings or at none, and so are all
    /// but one of many at the same moment. The answer to a change is as good as a new look.
    /// </summary>
    [Fact]
    public async Task AnOldLookUndoesNothing()
    {
        await using var twin = await TestServer.StartAsync(_database, BattleSamples.Content);
        using var phone = await PhoneAsync();
        using var other = phone.On(twin);
        Task<UnitAutoSettings> SendAsync(Phone from, BattleAuto? auto, string seen) =>
            from.Calls.SaveAutoSettings(new() { RequestId = Guid.NewGuid(), UnitId = phone.Unit, Auto = auto, Seen = seen }).ResponseAsync;
        var (one, two) = (new BattleAuto { Modes = [Off] }, new BattleAuto { Modes = [Off, Off] });

        var nothing = await phone.SeenAsync(phone.Unit);
        var first = await SendAsync(other, one, nothing);
        foreach (var old in new[] { nothing, "", null!, first.Seen + "x" })
            foreach (var auto in new[] { two, null }) await BoxSamples.RefusedAsync(AutoSettingsErrorCodes.Changed, () => SendAsync(phone, auto, old));
        Assert.Equal(Text(one), Text(await phone.AutoAsync()));
        var second = await SendAsync(phone, two, first.Seen);
        Assert.Equal(second.Seen, await other.SeenAsync(phone.Unit));
        await BoxSamples.RefusedAsync(AutoSettingsErrorCodes.Changed, () => SendAsync(other, null, first.Seen));

        // The order of the rules and what a rule says are part of the look.
        var full = Full();
        var looks = new HashSet<string> { nothing, first.Seen, second.Seen };
        foreach (var rules in new BattleAutoRule[][] { full.Rules, [.. full.Rules.Reverse()], full.Rules[..4], [] })
            Assert.True(looks.Add((await phone.SaveAsync(new() { Modes = full.Modes, Arts = full.Arts, Rules = rules })).Seen));

        var seen = await phone.SeenAsync(phone.Unit);
        var many = await Task.WhenAll(Enumerable.Range(0, 12).Select(async i =>
        {
            try
            {
                await SendAsync(i % 2 == 0 ? phone : other, new() { Modes = [Off, Off, Off], Rules = [Rule(AutoCondition.WaveIs, i + 1, ActionSlot.Skill)] }, seen);
                return "";
            }
            catch (RpcException refusal)
            {
                return refusal.Status.Detail;
            }
        }));
        Assert.Equal(["", .. Enumerable.Repeat(AutoSettingsErrorCodes.Changed, 11)], many.Order(StringComparer.Ordinal));
    }

    /// <summary>The Arena, for the attack and for the defense that is kept, and a raid room: a team that comes without settings has those that its player saved.</summary>
    [Fact]
    public async Task WhereThePhoneSendsNone()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var mine = await arena.NewAsync();
        using var theirs = await arena.NewAsync();
        foreach (var (who, arts) in new[] { (mine, 0), (theirs, 1) })
        {
            var calls = who.Client.Service<IAutoSettingsService>();
            var seen = (await calls.GetAutoSettings(new() { UnitIds = who.Ids("u_mate") })).Units.Single().Seen;
            await calls.SaveAutoSettings(new() { RequestId = Guid.NewGuid(), UnitId = who.Ids("u_mate")[0], Auto = new() { Modes = [On, On, Off, Off, On], Arts = arts }, Seen = seen });
            await who.OpenAsync();
            await who.DefendAsync("u_ace", "u_mate");
        }
        var defense = await ScalarAsync<string>(arena.Database, "SELECT team::text FROM arena_defenses WHERE player_id = @me ORDER BY copy DESC LIMIT 1", ("me", theirs.Id));
        Assert.Contains("[1, 1, 2, 2, 1]", defense, StringComparison.Ordinal);

        var start = mine.Start((await mine.FindAsync()).Now.Opponents[0].Id);
        start.Auto = [];
        var attack = await mine.Calls.StartArena(start);
        Assert.Equal(["null", Text(new() { Modes = [On, On, Off, Off, On], Arts = 0 })], attack.Mine.Select(unit => Text(unit.Auto)));

        await using var scope = arena.Server.Services.CreateAsyncScope();
        var starter = scope.ServiceProvider.GetRequiredService<Game.Server.Rooms.RoomStarter>();
        var units = mine.Ids("u_mate", "u_ace");
        Assert.Equal((int)AutoArts.Arts, (await starter.LookAsync(mine.Id, units, [], default)).Auto[units[0]]!.Arts);
        Assert.Null((await starter.LookAsync(mine.Id, units, [null, null], default)).Auto[units[0]]);
    }

    /// <summary>The settings go with their unit, and never keep one from being used up.</summary>
    [Fact]
    public async Task AUnitThatIsUsedUp()
    {
        using var phone = await PhoneAsync();
        await phone.SaveAsync(Full(), phone.Mate);
        await phone.SaveAsync(Full());
        await BoxSamples.ChangeAsync(_server, phone.Player.Id, (box, change, request) => box.UseUpAsync(change, request, "Test", [Thing.Unit(phone.Mate)]));
        Assert.Equal(phone.Unit, await ScalarAsync<long>(_database, "SELECT string_agg(unit_id::text, ',')::bigint FROM auto_settings"));
        await NotFoundAsync(async () => await phone.Calls.GetAutoSettings(new() { UnitIds = [phone.Mate] }));
        Assert.Equal([null, Text(Full())], (await OfAsync(_server, phone.Player.Id, phone.Mate, phone.Unit)).Select(auto => auto is null ? null : Text(auto)));
    }

    /// <summary>
    /// T-192, done when 5. What the app asks for goes into a start as it is, and the fight has it. What the defense of the Arena needs comes from
    /// IUnitAuto, in the change that saves the team, and is the same.
    /// </summary>
    [Fact]
    public async Task ForAStart()
    {
        using var fighter = await _server.NewFighterAsync();
        using var client = _server.Connect(fighter.Player.Token);
        var calls = client.Service<IAutoSettingsService>();
        await calls.SaveAutoSettings(new() { RequestId = Guid.NewGuid(), UnitId = fighter.Mate, Auto = Full(), Seen = (await calls.GetAutoSettings(new() { UnitIds = [fighter.Mate] })).Units.Single().Seen });

        var request = fighter.Start();
        var kept = await calls.GetAutoSettings(new() { UnitIds = request.Units });
        request.Auto = [.. kept.Units.Select(one => one.Auto)];
        var info = await client.Service<IBattleService>().StartBattle(request);
        Assert.Equal([(fighter.Ace, "null"), (fighter.Mate, Text(Full()))], info.Units.Select(unit => (unit.Id, Text(unit.Auto))));

        // Each kind of thing in it reaches the sim.
        var unit = BattleSamples.Create(BattleSamples.Content, info).State.Units.Single(one => one.Setup.UnitSlot == 1 && one.Side == Side.Players);
        Assert.Equal([AutoMode.On, AutoMode.BossOnly, AutoMode.Off, AutoMode.On, AutoMode.BossOnly], Enum.GetValues<AutoSlot>().Select(slot => unit.Auto[slot]));
        Assert.Equal((AutoArts.SuperArts, 5), (unit.Auto.Arts, unit.Setup.Auto.Rules.Length));

        // The same for whoever stands on the server and has no phone to ask.
        var others = await OfAsync(_server, fighter.Player.Id, [.. request.Units.Reverse(), -1]);
        Assert.Equal([Text(Full()), "null", "null"], others.Select(auto => Text(auto)));
        Assert.All(others, auto => Assert.True(Game.Server.Battles.Fighters.Allows(BattleSamples.Load(BattleSamples.Content), auto)));
    }

    // ---- What the tests use

    /// <summary>Something of everything, five rules in an order that no sorting gives, and a value larger than an int.</summary>
    private static BattleAuto Full() => new()
    {
        Modes = [On, BossOnly, Off, On, BossOnly],
        Arts = (int)AutoArts.SuperArts,
        Rules =
        [
            Rule(AutoCondition.OwnHealthUnder, 3_000, ActionSlot.Equip2), Rule(AutoCondition.EnemyBroken, 0, ActionSlot.SuperArts), Rule(AutoCondition.EnemyHasStatus, AutoRule.StatusValue(StatusKind.Bleed, 2), ActionSlot.Skill),
            Rule(AutoCondition.OwnGaugeAtLeast, 5_000_000_000, ActionSlot.Arts), Rule(AutoCondition.BossOrbsAtLeast, 3, ActionSlot.TrueArts),
        ],
    };

    private static BattleAutoRule Rule(AutoCondition condition, long value, ActionSlot action) => new() { Condition = (int)condition, Value = value, Action = (int)action };

    private static string Text(BattleAuto? auto) => System.Text.Json.JsonSerializer.Serialize(auto);

    private static AutoSetup ToSim(BattleAuto auto) => new()
    {
        Modes = auto.Modes?.Select(mode => (AutoMode)mode).ToArray()!,
        Arts = (AutoArts?)auto.Arts,
        Rules = auto.Rules?.Select(rule => rule is null ? null! : new AutoRule { Condition = (AutoCondition)rule.Condition, Value = rule.Value, Action = (ActionSlot)rule.Action }).ToArray()!,
    };

    private static Task NotFoundAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, call);

    /// <summary>As the Arena would ask, in a change of its own.</summary>
    private static async Task<BattleAuto?[]> OfAsync(TestServer server, Guid player, params long[] units)
    {
        BattleAuto?[] found = [];
        await using var scope = server.Services.CreateAsyncScope();
        var autos = scope.ServiceProvider.GetRequiredService<IUnitAuto>();
        await BoxSamples.ChangeAsync(server, player, async (_, change, _) => found = await autos.OfAsync(change, units));
        return found;
    }

    private async Task<Phone> PhoneAsync()
    {
        using var fighter = await _server.NewFighterAsync();
        return new(_server.Connect(fighter.Player.Token), fighter.Player, fighter.Ace, fighter.Mate);
    }

    private sealed record Phone(TestClient Client, TestPlayer Player, long Unit, long Mate) : IDisposable
    {
        public IAutoSettingsService Calls => Client.Service<IAutoSettingsService>();

        public Phone On(TestServer server) => this with { Client = server.Connect(Player.Token) };

        public async Task<UnitAutoSettings> SaveAsync(BattleAuto? auto, long? unit = null) =>
            await Calls.SaveAutoSettings(new() { RequestId = Guid.NewGuid(), UnitId = unit ?? Unit, Auto = auto, Seen = await SeenAsync(unit ?? Unit) });

        public async Task<string> SeenAsync(long unit) => (await Calls.GetAutoSettings(new() { UnitIds = [unit] })).Units.Single().Seen;

        public async Task<BattleAuto?> AutoAsync() => (await Calls.GetAutoSettings(new() { UnitIds = [Unit] })).Units.Single().Auto;

        public void Dispose() => Client.Dispose();
    }
}
