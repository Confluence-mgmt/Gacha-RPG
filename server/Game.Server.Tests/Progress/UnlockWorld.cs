using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Growth;
using Game.Server.Privacy;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Drops;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Rooms;
using Game.Server.Tests.Social;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;
using Feature = Game.Server.Progress.Feature;
using Mission = Game.Server.Daily.MissionKinds;

namespace Game.Server.Tests.Progress;

/// <summary>A server with /config and nothing in it that is a double, for all tests of a class. Its rooms move when a test says so.</summary>
public sealed class UnlockWorld(PostgresFixture postgres) : IAsyncLifetime
{
    private const string Unit = "u01", Item = "eq_clapper_spear", Giant = "fire_giant_advanced"; // in a room, as raids.json has it

    /// <summary>
    /// For each feature every call that begins something with it. A feature without a line here is in <see cref="Forgotten"/>, and then
    /// UnlockTests is red: write the line in the folder of the feature first (README.md in Progress/).
    /// </summary>
    internal static Dictionary<Feature, UnlockCase> Cases { get; } = new()
    {
        [Feature.DailyMissions] = new(async player =>
        {
            using var phone = player.Connect();
            await phone.Service<Daily.ITestFightService>().Run(new() { Report = Mission.StageWon, Count = 50 });
            return
            [
                new(() => player.Daily.ClaimMission(new() { RequestId = Guid.NewGuid(), Mission = "first_stages" }).ResponseAsync),
                new(() => player.Daily.ClaimAllMissions(new() { RequestId = Guid.NewGuid() }).ResponseAsync),
            ];
        }),
        [Feature.Shop] = new(async player =>
        {
            await player.GiveAsync(Gift.Goods("dupe_token", 5_000));
            return [new(async () => await player.Shops.Buy(new() { RequestId = Guid.NewGuid(), Shop = "sh_tokens", Line = "tokens_break_stone", Count = 1, Seen = (await LineAsync()).Seen }), async () => (await LineAsync()).Refused)];

            async Task<ShopLineInfo> LineAsync() => (await player.Shops.GetShop(new() { Shop = "sh_tokens" })).Lines.Single(line => line.Id == "tokens_break_stone");
        }),
        [Feature.EquipmentUpgrade] = new(async player =>
        {
            var item = (await player.GiveAsync([Gift.Item(Item), .. Price(["enhance_small", "enhance_large", "gold", "stone_physical"])])).Lines.Single(line => line.Item != null).Item!.Id;
            EnhanceRequest Level() => new() { RequestId = Guid.NewGuid(), ItemId = item, ToLevel = 2 };
            LimitBreakItemRequest Break() => new() { RequestId = Guid.NewGuid(), ItemId = item, Breaks = 1 };
            return
            [
                new(async () =>
                {
                    var step = Level();
                    step.Seen = (await player.Equipment.GetEnhancePreview(step)).Seen;
                    await player.Equipment.Enhance(step);
                }, async () => (await player.Equipment.GetEnhancePreview(Level())).Refused),
                new(async () =>
                {
                    var step = Break();
                    step.Seen = (await player.Equipment.GetLimitBreakItemPreview(step)).Seen;
                    await player.Equipment.LimitBreakItem(step);
                }, async () => (await player.Equipment.GetLimitBreakItemPreview(Break())).Refused),
            ];
        }),
        [Feature.Friends] = new(player => Task.FromResult<UnlockCall[]>(
        [
            new(() => player.Friends.SayHere(new() { RequestId = Guid.NewGuid() }).ResponseAsync),
            new(() => player.Friends.GetFriends().ResponseAsync),
        ]), SocialErrorCodes.StageNotWon),
        [Feature.Guilds] = new(player => Task.FromResult<UnlockCall[]>(
        [
            new(() => player.Guilds.ListGuilds(new()).ResponseAsync),
            new(() => player.Guilds.FoundGuild(new() { RequestId = Guid.NewGuid(), Name = GuildSamples.NewName(), About = "", Open = true }).ResponseAsync),
        ]), SocialErrorCodes.RankTooLow),
        [Feature.Coop] = new(async player => [await player.RoomCallAsync(), await player.RoomCallAsync(Giant)]),
        [Feature.WeeklyRaid] = new(async player => [await player.RoomCallAsync()]),
        [Feature.GiantBosses] = new(async player =>
        {
            var unit = await player.UnitAsync(UnitTier.Awakened, 90);
            return
            [
                await player.RoomCallAsync(Giant),
                new(() => player.Phone.Service<IBattleService>().StartBattle(new() { RequestId = Guid.NewGuid(), Stage = Giant, Units = [unit], ConfigHash = player.World.Hash, SimVersion = Sim.SimInfo.Version }).ResponseAsync),
            ];
        }),
        [Feature.Arena] = new(player => Task.FromResult<UnlockCall[]>([new(() => player.Arena.OpenArena(new() { RequestId = Guid.NewGuid() }).ResponseAsync)])),
        [Feature.Awakening] = new(async player =>
        {
            var unit = await player.UnitAsync(UnitTier.Star5, 70);
            await player.PayForNextTierAsync(unit);
            AwakenRequest Step() => new() { RequestId = Guid.NewGuid(), UnitId = unit };
            return [new(async () =>
            {
                var step = Step();
                step.Seen = (await player.Growth.GetAwakenPreview(step)).Seen;
                await player.Growth.Awaken(step);
            }, async () => (await player.Growth.GetAwakenPreview(Step())).Refused)];
        }),
        [Feature.Ascension] = new(async player =>
        {
            // One level below: at its cap the unit is what opens the feature.
            var unit = await player.UnitAsync(UnitTier.Awakened, 74);
            await player.PayForNextTierAsync(unit);
            AscendRequest Step() => new() { RequestId = Guid.NewGuid(), UnitId = unit };
            return [new(async () =>
            {
                var step = Step();
                step.Seen = (await player.Growth.GetAscendPreview(step)).Seen;
                await player.Growth.Ascend(step);
            }, async () => (await player.Growth.GetAscendPreview(Step())).Refused)];
        }, Open: player => ExecuteAsync(player.World.Server.Database, "UPDATE units SET level = 75 WHERE player_id = @me", ("me", player.Id))),
    };

    /// <summary>Which of these nobody asks for.</summary>
    internal static Feature[] Forgotten(IEnumerable<Feature> all) => [.. all.Where(feature => !Cases.ContainsKey(feature))];

    internal RoomServer Rooms { get; private set; } = null!;

    /// <summary>The same with the last tier open, which it is not at the launch.</summary>
    internal RoomServer Later { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        Rooms = await StartAsync(TestConfig.Quiet);
        Later = await StartAsync(TestConfig.WithAscension(TestConfig.Quiet));
    }

    private Task<RoomServer> StartAsync(ConfigFiles files) => StartAsync(postgres, files);

    internal static async Task<RoomServer> StartAsync(PostgresFixture postgres, ConfigFiles files, string? database = null)
    {
        var rooms = await RoomServer.OnAsync(database ?? await postgres.NewDatabaseAsync(), null, ("Game:ConfigFolder", TestConfig.Write(files)), Wiring.RealSeamsFeature.Setting, (DropContent.Test, null!));
        // What the tests of the rooms turn: here all of it is as players have it.
        var social = rooms.Server.Services.GetRequiredService<FriendKnobs>();
        (social.Terms, social.Guilds) = (null, null);
        rooms.Server.Services.GetRequiredService<DropKnobs>().Terms = null;
        rooms.Server.Services.GetRequiredService<PrivacyKnobs>().Terms = null;
        var daily = rooms.Server.Services.GetRequiredService<DailyKnobs>();
        (daily.Now, daily.Rules) = (null, null);
        return rooms;
    }

    public async Task DisposeAsync()
    {
        await Rooms.DisposeAsync();
        await Later.DisposeAsync();
    }

    internal static Gift[] Price(IEnumerable<string> goods) => [.. goods.Select(good => Gift.Goods(good, 500_000))];

    /// <summary>An adult at rank 1 whose first session is over, who has won nothing, and for whom these are written down as open.</summary>
    internal static async Task<UnlockPlayer> PlayerAsync(RoomServer rooms, params Feature[] open)
    {
        var player = new UnlockPlayer(rooms, await rooms.Server.NewPlayerAsync());
        await player.Privacy.AnswerAge(PrivacyPlayer.Answer(1990, 6));
        await ExecuteAsync(rooms.Server.Database,
            """
            INSERT INTO progress (player_id, step, starter, draws, rolls, drawn, drawn_with, kept, leveled_up, equipped)
            VALUES (@me, 'Finished', 'u01', 1, 1, '[{ "Id": "u01", "Tier": "Star5" }]', 0, true, true, true)
            """, ("me", player.Id));
        await player.OpenAsync(open);
        return player;
    }

    internal static Feature[] AllBut(params Feature[] these) => [.. Enum.GetValues<Feature>().Except(these)];

    internal sealed class Kinds
    {
        public const string Hero = Unit;
    }
}

/// <param name="Do">Every time a new request, with what the screen shows at that moment.</param>
/// <param name="Preview">What the screen says that Do will be refused with. Null: this call has none.</param>
internal sealed record UnlockCall(Func<Task> Do, Func<Task<string?>>? Preview = null)
{
    /// <returns>The code of the refusal. Null: it worked.</returns>
    public async Task<string?> CodeAsync()
    {
        try
        {
            await Do();
            return null;
        }
        catch (RpcException e) when (e.StatusCode == StatusCode.FailedPrecondition)
        {
            return e.Status.Detail;
        }
    }
}

/// <param name="Ready">Gives the player all that the calls need, but not the feature.</param>
/// <param name="Code">Friends and guilds have their own, which their pages know.</param>
/// <param name="Open">What opens it. Null: it is written down.</param>
internal sealed record UnlockCase(Func<UnlockPlayer, Task<UnlockCall[]>> Ready, string Code = ProgressErrorCodes.FeatureLocked, Func<UnlockPlayer, Task>? Open = null);

internal sealed class UnlockPlayer(RoomServer world, TestPlayer account) : IDisposable
{
    private readonly TestClient phone = world.Server.Connect(account.Token);
    private RoomPlayer? rooms;

    public RoomServer World => world;

    public Guid Id => account.Id;

    /// <summary>With it the net code of the app signs in.</summary>
    public byte[] Secret => account.Secret;

    public TestClient Phone => phone;

    public IDailyService Daily => phone.Service<IDailyService>();

    public IShopsService Shops => phone.Service<IShopsService>();

    public IEquipmentService Equipment => phone.Service<IEquipmentService>();

    public IFriendService Friends => phone.Service<IFriendService>();

    public IGuildService Guilds => phone.Service<IGuildService>();

    public IArenaService Arena => phone.Service<IArenaService>();

    public IGrowthService Growth => phone.Service<IGrowthService>();

    public IPrivacyService Privacy => phone.Service<IPrivacyService>();

    public IProgressService Progress => phone.Service<IProgressService>();

    public TestClient Connect() => world.Server.Connect(account.Token);

    public Task<Received> GiveAsync(params Gift[] gifts) => phone.GiveAsync(gifts);

    public Task OpenAsync(params Feature[] features) => ExecuteAsync(world.Server.Database,
        "INSERT INTO progress_features (player_id, feature) SELECT @me, unnest(@features) ON CONFLICT DO NOTHING", ("me", Id), ("features", features.Select(feature => feature.ToString()).ToArray()));

    /// <summary>As if none had ever been open: the player had something before there was a lock.</summary>
    public Task LockAsync() => ExecuteAsync(world.Server.Database, "DELETE FROM progress_features WHERE player_id = @me", ("me", Id));

    public Task<string> OpenedAsync() => ScalarAsync<string>(world.Server.Database, "SELECT coalesce(string_agg(feature, ' ' ORDER BY feature), '') FROM progress_features WHERE player_id = @me", ("me", Id));

    public Task RankAsync(int rank) => ExecuteAsync(world.Server.Database, "UPDATE players SET rank = @rank WHERE id = @me", ("me", Id), ("rank", rank));

    public async Task<long> UnitAsync(UnitTier tier, int level, string kind = UnlockWorld.Kinds.Hero, int breaks = 0)
    {
        var unit = (await GiveAsync(Gift.Unit(kind, 1))).Lines[0].Unit!.Id;
        await BoxSamples.ChangeAsync(world.Server, Id, (box, change, request) => box.SaveAsync(change, request, "Test", unit, new GrowthState(tier, level, 0, breaks, 1, new(0, 0, 0))));
        return unit;
    }

    public async Task PayForNextTierAsync(long unit) =>
        await GiveAsync(UnlockWorld.Price((await Growth.GetGrowth(new() { UnitId = unit })).NextTier!.Ways.SelectMany(way => way.Needs).Select(need => need.Item).Where(item => item != "crystals").Distinct()));

    /// <summary>With a phone that is connected to the rooms.</summary>
    public Task<RoomPlayer> InRoomsAsync(params long[] units) => new RoomPlayer(world, account, units).ConnectAsync();

    /// <summary>Makes a room and leaves it.</summary>
    /// <param name="raid">Null: the first level of the raid of this week.</param>
    public async Task<UnlockCall> RoomCallAsync(string? raid = null)
    {
        raid ??= (await phone.Service<IWeeklyRaidService>().GetWeeklyRaid()).Levels[0].Raid;
        var connected = rooms ??= await InRoomsAsync();
        return new(async () =>
        {
            if (await connected.AskAsync(hub => hub.Create(connected.NewRoom(raid))) is { } refused) throw new RpcException(new(StatusCode.FailedPrecondition, refused));
            await connected.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        });
    }

    /// <summary>Every row of every table that is about this player, but the logins and the answers that are kept for a repeat.</summary>
    public async Task<string> EverythingAsync()
    {
        var tables = await ScalarAsync<string[]>(world.Server.Database,
            "SELECT array_agg(table_name::text ORDER BY table_name) FROM information_schema.columns WHERE table_schema = 'public' AND column_name = 'player_id' AND table_name NOT IN ('logins', 'sessions')");
        var parts = tables.Select(table => $"(SELECT '{table}: ' || string_agg(t::text, ' ' ORDER BY t::text) FROM {table} t WHERE player_id = @me)");
        // Not concat_ws: Postgres takes 100 arguments and no more, and each new table is one. Both leave out a null, a table without a row of his, and keep an empty text.
        return await ScalarAsync<string>(world.Server.Database, $"SELECT array_to_string(ARRAY[(SELECT p::text FROM players p WHERE id = @me), {string.Join(", ", parts)}], E'\\n')", ("me", Id));
    }

    public void Dispose() => phone.Dispose();
}
