using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Growth;
using Game.Server.Progress;
using Game.Server.Tests.Box;
using Game.Server.Social;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Rooms;
using Game.Server.Tests.Summon;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Progress.ProgressSamples;
using Feature = Game.Server.Progress.Feature;
using Unlock = Game.Contracts.Unlock;

namespace Game.Server.Tests.Progress;

/// <summary>
/// Nothing works before its time (T-069): every feature asks whether the player has it, a preview says the same, nobody loses what they
/// have, and no feature can be forgotten. All of it with /config and without any double. What opens a row: UnlockServiceTests.
/// </summary>
[Collection(ServerTests.Name)]
public sealed class UnlockTests(PostgresFixture postgres, UnlockWorld world) : IClassFixture<UnlockWorld>
{
    private const string Locked = ProgressErrorCodes.FeatureLocked;

    /// <summary>All there are, also those that somebody adds tomorrow.</summary>
    public static TheoryData<Feature> All => [.. Enum.GetValues<Feature>()];

    /// <summary>Done when 1. Everything else is open, so the call asks for this one and no other.</summary>
    [Theory]
    [MemberData(nameof(All))]
    public async Task EveryFeature(Feature feature)
    {
        Assert.True(UnlockWorld.Cases.TryGetValue(feature, out var its), $"nobody asks for {feature}");
        using var player = await PlayerAsync(feature);
        var calls = await its.Ready(player);
        var before = await player.EverythingAsync();
        foreach (var call in calls) Assert.Equal(its.Code, await call.CodeAsync());
        Assert.Equal(before, await player.EverythingAsync());

        await OpenAsync(its, player, feature);
        foreach (var call in calls) Assert.Null(await call.CodeAsync());
    }

    /// <summary>Done when 2, before and after it opens. The app also has the list of all features.</summary>
    [Theory]
    [MemberData(nameof(All))]
    public async Task PreviewsSayTheSame(Feature feature)
    {
        var its = UnlockWorld.Cases[feature];
        using var player = await PlayerAsync(feature);
        var calls = await its.Ready(player);
        Assert.False(await IsShownOpenAsync());
        foreach (var call in calls.Where(call => call.Preview != null)) Assert.Equal((its.Code, its.Code), (await call.Preview!(), await call.CodeAsync()));
        await OpenAsync(its, player, feature);
        Assert.True(await IsShownOpenAsync());
        foreach (var call in calls.Where(call => call.Preview != null)) Assert.Equal((null, null), (await call.Preview!(), await call.CodeAsync()));

        async Task<bool> IsShownOpenAsync() => (await player.Progress.GetProgress()).Unlocks.Single(row => $"{row.What}" == $"{feature}").Open;
    }

    [Fact]
    public async Task TheRaidPageSaysWhatTheRoomSays()
    {
        using var player = await PlayerAsync(Feature.WeeklyRaid);
        var page = player.Phone.Service<IWeeklyRaidService>();
        Assert.Equal(Locked, (await page.GetWeeklyRaid()).Refused);
        await player.OpenAsync(Feature.WeeklyRaid);
        Assert.Null((await page.GetWeeklyRaid()).Refused);
    }

    /// <summary>A refused step brings the screen, as every other refusal of growth and equipment does (ruling R51).</summary>
    [Fact]
    public async Task ARefusedStepBringsTheScreen()
    {
        using var player = await PlayerAsync(Feature.Awakening);
        var unit = await player.UnitAsync(UnitTier.Star5, 70);
        var step = new AwakenRequest { RequestId = Guid.NewGuid(), UnitId = unit, Seen = (await player.Growth.GetGrowth(new() { UnitId = unit })).Seen };
        var refusal = await Assert.ThrowsAsync<RpcException>(() => player.Growth.Awaken(step).ResponseAsync);
        Assert.Equal((Locked, unit, 0), (refusal.Status.Detail, GrowthRefused.Of(refusal)!.Now.Unit.Id, GrowthRefused.Of(refusal)!.Missing.Length));
        var look = await player.Growth.GetAwakenPreview(step);
        Assert.Equal((Locked, 0), (look.Refused, look.Missing.Length));
        Assert.Null(look.After);
    }

    /// <summary>Done when 6: a new value of Feature is red here, by its name, and in EveryFeature.</summary>
    [Fact]
    public void NobodyForgotten()
    {
        Assert.Empty(UnlockWorld.Forgotten(Enum.GetValues<Feature>()));
        const Feature tomorrow = (Feature)99;
        Assert.Equal([tomorrow], UnlockWorld.Forgotten([.. Enum.GetValues<Feature>(), tomorrow]));
    }

    /// <summary>Done when 3: what is in the mailbox, a unit that is awakened, an item that is upgraded, missions that are done, the place in the Arena.</summary>
    [Fact]
    public async Task NothingIsTakenAway()
    {
        using var player = await UnlockWorld.PlayerAsync(world.Rooms, UnlockWorld.AllBut());
        var hero = await player.UnitAsync(UnitTier.Awakened, 80, breaks: 2);
        var item = (await player.GiveAsync(Gift.Item("eq_clapper_spear"), Gift.Goods("break_stone", 5))).Lines.Single(line => line.Item != null).Item!.Id;
        await BoxSamples.ChangeAsync(world.Rooms.Server, player.Id, async (box, change, request) =>
        {
            await box.SaveAsync(change, request, "Test", item, new Game.Server.Equipment.ItemState(3, 1));
            await box.MailAsync(change, request, "Test", [Gift.Goods("arena_medal", 7), Gift.Item("eq_clapper_spear")]);
        });
        using (var phone = player.Connect()) await phone.Service<ITestFightService>().Run(new() { Report = Game.Server.Daily.MissionKinds.StageWon, Count = 3 });
        await player.Arena.OpenArena(new() { RequestId = Guid.NewGuid() });
        await player.Arena.SetDefense(new() { RequestId = Guid.NewGuid(), Units = [hero] });
        await player.LockAsync();

        // The mailbox asks for nothing.
        var mail = (await player.Phone.MailAsync()).Single();
        Assert.Equal(2, (await player.Phone.ClaimAsync(mail.Id)).Received.Lines.Length);
        // The unit keeps its tier, and everything but the next one goes on.
        var now = await player.Growth.GetGrowth(new() { UnitId = hero });
        Assert.Equal((3, 80, 2), (now.Unit.Tier, now.Unit.Level, now.Unit.Breaks));
        Assert.Equal(3, (await player.Growth.LimitBreak(new() { RequestId = Guid.NewGuid(), UnitId = hero, Seen = now.Seen, With = BreakWith.Stone, Stones = 1 })).Now.Unit.Breaks);
        // The item keeps its level and is worn.
        var wear = new EquipRequest { RequestId = Guid.NewGuid(), UnitId = hero, Slot = 0, ItemId = item };
        wear.Seen = (await player.Equipment.GetEquipPreview(wear)).Seen;
        await player.Equipment.Equip(wear);
        Assert.Equal((3, 1), ((await player.Phone.BoxAsync()).Items.Single(one => one.Id == item).Level, (await player.Phone.BoxAsync()).Items.Single(one => one.Id == item).Breaks));
        // Whoever is in the Arena stays in it.
        Assert.Equal([hero], (await player.Arena.OpenArena(new() { RequestId = Guid.NewGuid() })).Now.Defense);
        await player.Arena.FindOpponents(new() { RequestId = Guid.NewGuid() });
        // What was done for a mission waits until it opens.
        await player.OpenAsync(Feature.DailyMissions);
        Assert.Equal(500, (await player.Daily.ClaimMission(new() { RequestId = Guid.NewGuid(), Mission = "first_stages" })).Received.Lines.Single(line => line.Id == "gold").Count);
    }

    /// <summary>Friends and guilds, and a higher bar in a later config: what was open once stays open, on both sides.</summary>
    [Fact]
    public async Task FriendsAndGuildsStay()
    {
        using var ann = await UnlockWorld.PlayerAsync(world.Rooms, Feature.Friends, Feature.Guilds);
        using var bob = await UnlockWorld.PlayerAsync(world.Rooms, Feature.Friends, Feature.Guilds);
        // Nobody has won the stage or has the rank of the config. That it was open is enough.
        var (code, other) = ((await ann.Friends.SayHere(new() { RequestId = Guid.NewGuid() })).Code, (await bob.Friends.SayHere(new() { RequestId = Guid.NewGuid() })).Code);
        await ann.Friends.AskFriend(new() { RequestId = Guid.NewGuid(), Code = other });
        Assert.NotNull((await bob.Friends.AskFriend(new() { RequestId = Guid.NewGuid(), Code = code })).Friend);
        await ann.Guilds.FoundGuild(new() { RequestId = Guid.NewGuid(), Name = Game.Server.Tests.Social.GuildSamples.NewName(), About = "", Open = true });
        var guild = (await ann.Guilds.GetGuild()).Guild!.Info;
        Assert.True((await bob.Guilds.JoinGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, Mark = guild.Mark })).Joined);
        Assert.Single((await ann.Friends.GetFriends()).Friends);

        // Bob was in all of it before there was a lock. The guild keeps him, and he can go. The friendship waits.
        await bob.LockAsync();
        Assert.Equal(2, (await bob.Guilds.GetGuild()).Guild!.Members.Length);
        Assert.Equal(2, (await ann.Guilds.GetGuild()).Guild!.Members.Length);
        await BoxSamples.RefusedAsync(SocialErrorCodes.StageNotWon, () => bob.Friends.GetFriends().ResponseAsync);
        await bob.OpenAsync(Feature.Friends);
        Assert.Single((await bob.Friends.GetFriends()).Friends);
        await bob.Guilds.LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, SeenRole = GuildPlace.Member });
        await BoxSamples.RefusedAsync(SocialErrorCodes.RankTooLow, () => bob.Guilds.GetGuild().ResponseAsync);
    }

    /// <summary>Somebody in a room is not stuck in it: a lost phone comes back, no new fight begins, nobody pays, and the way out is open.</summary>
    [Fact]
    public async Task ARoomLetsEverybodyGo()
    {
        var server = world.Rooms;
        using var ann = await UnlockWorld.PlayerAsync(server, UnlockWorld.AllBut());
        using var bob = await UnlockWorld.PlayerAsync(server, UnlockWorld.AllBut());
        var host = await ann.InRoomsAsync(await TeamAsync(ann));
        var guest = await bob.InRoomsAsync(await TeamAsync(bob));
        var raid = (await ann.Phone.Service<IWeeklyRaidService>().GetWeeklyRaid()).Levels[0].Raid;
        await server.RoomAsync(raid, host, guest);
        await bob.LockAsync();
        await guest.HangUpAsync();
        await guest.ComeBackAsync();
        await server.UntilAsync(() => host.Room!.Seats.All(seat => seat.Here));
        await server.ReadyAsync(host, guest);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => host.Room!.Problem == RoomsErrorCodes.SomebodyLocked, what: "the host hears that somebody has not unlocked it");
        Assert.Equal(0, await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM energy_payments WHERE player_id = @me", ("me", ann.Id)));
        await guest.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.UntilAsync(() => host.Room!.Seats.Length == 1);
        await host.DoAsync(hub => hub.Leave(RoomPlayer.Plain));

        static async Task<long[]> TeamAsync(UnlockPlayer player)
        {
            var units = new List<long>();
            foreach (var kind in new[] { "u01", "u02", "u04", "u05" }) units.Add(await player.UnitAsync(UnitTier.Star5, 1, kind));
            return [.. units];
        }
    }

    /// <summary>The fight that runs goes on to its reward.</summary>
    [Fact]
    public async Task ARunningRaidIsPaid()
    {
        await using var server = await RoomServer.StartAsync(postgres, ProgressServer.Content, (ProgressServer.Setting, "odd"));
        server.Server.Knobs().Dice = ProgressServer.High;
        var ann = await server.PlayerAsync(bare: true);
        using var walker = new Walker(server.Server, ann.Account);
        await walker.ToAsync(SessionStep.Finished);
        await ExecuteAsync(server.Server.Database, "INSERT INTO progress_features (player_id, feature) VALUES (@me, 'Coop'), (@me, 'GiantBosses')", ("me", ann.Id));
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("king")));
        await server.UntilAsync(() => ann.Room is not null);
        await ann.ChooseAsync();
        await server.FightAsync(ann);
        await ExecuteAsync(server.Server.Database, "DELETE FROM progress_features WHERE player_id = @me", ("me", ann.Id));
        await server.ToTheEndAsync(ann);
        Assert.Equal((RoomOutcome.Won, "won paid"), (ann.Reward!.Outcome, (await server.FightRowAsync(ann.Id))[..8]));
    }

    /// <summary>Done when 4: friends open with the stage of the table, and a config in which Social/ would read something else does not start.</summary>
    [Fact]
    public void OneTable()
    {
        var shipped = ConfigLoader.Load(TestConfig.Shipped);
        var terms = FriendTerms.From(shipped);
        terms.Check(shipped);
        Assert.Equal(ProgressTerms.From(shipped).Unlocks!.Single(row => row.Feature == Feature.Friends).Stage, terms.Gates.FriendsStage);
        Assert.Equal(ProgressTerms.From(shipped).Unlocks!.Single(row => row.Feature == Feature.Guilds).Rank, terms.Gates.GuildRank);
        Bad(shipped, terms with { Gates = terms.Gates with { FriendsStage = "s1_9" } });
        Bad(shipped, terms with { Gates = terms.Gates with { GuildRank = 14 } });

        Changed("friends", row => row["rank"] = 3);
        Changed("friends", row => row["chapter"] = 1);
        Changed("friends", row => (row["stage"], row["rank"]) = (null, 3));
        Changed("guilds", row => row["stage"] = "s1_10");
        Changed("guilds", row => (row["rank"], row["chapter"]) = (null, 1));

        static void Changed(string feature, Action<JObject> change)
        {
            var root = JObject.Parse(TestConfig.Shipped.Text("stages")!);
            var row = (JObject)root["rules"]!["unlocks"]!.Single(one => (string?)one["feature"] == feature);
            change(row);
            foreach (var gone in row.Properties().Where(line => line.Value.Type == JTokenType.Null).ToArray()) gone.Remove();
            var config = ConfigLoader.Load(TestConfig.Shipped.With("stages", root.ToString()));
            Bad(config, FriendTerms.From(config));
        }

        static void Bad(GameConfig config, FriendTerms wrong) => Assert.Contains("unlocks", Assert.Throws<ArgumentException>(() => wrong.Check(config)).Message, StringComparison.Ordinal);
    }

    /// <summary>The same check stands before every config that is uploaded later.</summary>
    [Theory]
    [InlineData("friends", "\"rank\": 3")]
    [InlineData("guilds", "\"stage\": \"s1_10\"")]
    public async Task AServerWithTwoTablesDoesNotStart(string feature, string more)
    {
        var files = TestConfig.Quiet.With("stages", TestConfig.Quiet.Text("stages")!.Replace($"\"feature\": \"{feature}\",", $"\"feature\": \"{feature}\", {more},", StringComparison.Ordinal));
        var database = await postgres.NewDatabaseAsync();
        var refused = await Assert.ThrowsAsync<InvalidOperationException>(() => TestServer.StartAsync(database, ("Game:ConfigFolder", TestConfig.Write(files))));
        Assert.Contains(feature, refused.Message, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Done when 5. Each time with nothing after it: no battle and no Open.</summary>
    [Fact]
    public async Task Settled()
    {
        // An awakening, at a rank at which only the awakened unit is missing.
        using var ann = await UnlockWorld.PlayerAsync(world.Rooms, Feature.Awakening);
        await ann.RankAsync(20);
        var awaken = await UnlockWorld.Cases[Feature.Awakening].Ready(ann);
        Assert.DoesNotContain("WeeklyRaid", await ann.OpenedAsync(), StringComparison.Ordinal);
        await awaken.Single().Do();
        Assert.Contains("WeeklyRaid", await ann.OpenedAsync(), StringComparison.Ordinal);

        // A rank up.
        using var bob = await UnlockWorld.PlayerAsync(world.Rooms);
        await using (var scope = world.Rooms.Server.Services.CreateAsyncScope())
            await scope.ServiceProvider.GetRequiredService<Game.Server.Data.ChangeHandler>().RunForJobAsync($"Test.{Guid.NewGuid()}", DateOnly.FromDateTime(DateTime.UtcNow), bob.Id,
                async (change, _) => (await scope.ServiceProvider.GetRequiredService<Game.Server.Ranks.IPlayerRanks>().EarnAsync(change, 100_000)).After.Rank, default);
        Assert.Contains("Guilds", await bob.OpenedAsync(), StringComparison.Ordinal);

        // Used the first time, when only the stage was won: from then on it is open whatever the config asks for later.
        using var dan = await UnlockWorld.PlayerAsync(world.Rooms);
        await ExecuteAsync(world.Rooms.Server.Database, "INSERT INTO progress_stages (player_id, stage, won_at) VALUES (@me, 's1_5', now())", ("me", dan.Id));
        await (await UnlockWorld.Cases[Feature.EquipmentUpgrade].Ready(dan))[0].Do();
        Assert.Contains("EquipmentUpgrade", await dan.OpenedAsync(), StringComparison.Ordinal);

        // A level that a battle gave, and then the unit is used up for another one: what it has opened is written down before it is gone.
        using var cid = await UnlockWorld.PlayerAsync(world.Later);
        var (hero, food) = (await cid.UnitAsync(UnitTier.Awakened, 1), await cid.UnitAsync(UnitTier.Awakened, 90));
        Assert.Equal("", await cid.OpenedAsync());
        var step = new LimitBreakRequest { RequestId = Guid.NewGuid(), UnitId = hero, With = BreakWith.Duplicate, Duplicates = [food] };
        step.Seen = (await cid.Growth.GetLimitBreakPreview(step)).Seen;
        await cid.Growth.LimitBreak(step);
        Assert.Contains("Ascension", await cid.OpenedAsync(), StringComparison.Ordinal);
    }

    /// <summary>From T-058: a draw that a newer server has saved, with a tier that this one does not know. The app tries again until the deploy is over.</summary>
    [Fact]
    public async Task AnUnknownTierInASavedDrawIsTriedAgain()
    {
        using var player = await UnlockWorld.PlayerAsync(world.Rooms, UnlockWorld.AllBut());
        await ExecuteAsync(world.Rooms.Server.Database,
            """
            ALTER TABLE progress DISABLE TRIGGER guard_progress;
            UPDATE progress SET drawn = '[{ "Id": "u01", "Tier": "Star9" }]' WHERE player_id = @me;
            ALTER TABLE progress ENABLE ALWAYS TRIGGER guard_progress;
            """, ("me", player.Id));
        await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => player.Progress.GetProgress().ResponseAsync);
        await Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, () => player.Arena.OpenArena(new() { RequestId = Guid.NewGuid() }).ResponseAsync);
    }

    /// <summary>Everything is open but this one. Only on the later server the last tier can open.</summary>
    private Task<UnlockPlayer> PlayerAsync(Feature feature) => UnlockWorld.PlayerAsync(feature == Feature.Ascension ? world.Later : world.Rooms, UnlockWorld.AllBut(feature));

    private static Task OpenAsync(UnlockCase its, UnlockPlayer player, Feature feature) => its.Open?.Invoke(player) ?? player.OpenAsync(feature);

    /// <summary>T-143, done when 4, with the config of the launch: the row says why, the server refuses the step with a code, and the app never hears of it.</summary>
    [Fact]
    public async Task AscensionIsClosed()
    {
        var row = ConfigLoader.Load(TestConfig.Shipped).Story!.Unlocks.Single(one => one.Feature == UnlockFeature.Ascension);
        Assert.False(string.IsNullOrWhiteSpace(row.Closed));

        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), DailyServer.AnyTime, Wiring.RealSeamsFeature.Setting);
        using var walker = new Walker(server, await server.NewPlayerAsync());
        // All that the step needs, and even more than its row asks for.
        var unit = (await walker.Phone.GiveAsync(Gift.Unit("u01", 1), Gift.Goods("raid_core", 1_000), Gift.Goods("gold", 10_000_000))).Lines[0].Unit!.Id;
        await BoxSamples.ChangeAsync(server, walker.Id, (box, change, request) => box.SaveAsync(change, request, "Test", unit, new GrowthState(UnitTier.Awakened, 90, 0, 5, 1, new(0, 0, 0))));
        await ExecuteAsync(server.Database, "INSERT INTO progress_features (player_id, feature) VALUES (@me, 'Ascension')", ("me", walker.Id));
        var growth = walker.Phone.Service<IGrowthService>();
        var now = await growth.GetGrowth(new() { UnitId = unit });
        Assert.Null(now.NextTier);
        var look = await growth.GetAscendPreview(new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = now.Seen });
        // The common answer of a locked feature (T-069).
        Assert.Equal(Locked, look.Refused);
        await Refusal.IsAsync(StatusCode.FailedPrecondition, Locked, () => growth.Ascend(new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = now.Seen }).ResponseAsync);
        Assert.Equal((short)3, await ScalarAsync<short>(server.Database, "SELECT tier FROM units WHERE id = @id", ("id", unit)));

        var opened = await walker.OpenAsync();
        Assert.DoesNotContain(Unlock.Ascension, opened.Opened);
        var shown = (await walker.LookAsync()).Unlocks;
        Assert.Equal(Enum.GetValues<Unlock>().Where(what => what != Unlock.Ascension).Order(), shown.Select(one => one.What).Order());
    }

    /// <summary>No facts and nothing that was written down opens a closed row. Without the reason it is the row that it was.</summary>
    [Theory]
    [InlineData(Feature.Ascension)]
    [InlineData(Feature.Shop)]
    public void ClosedBeatsEverything(Feature feature)
    {
        var facts = new PlayerFacts(99, true, true);
        var stages = new StageBook(SpecStages);
        UnlockRow[] rows = [.. SpecUnlocks.Select(row => row.Feature == feature ? row with { Closed = "not at the launch" } : row)];
        var state = ProgressState.New with { Story = StoryState.New with { Won = [.. Enumerable.Range(0, 30).Select(Normal)] } };
        Assert.Null(new UnlockBook(SpecUnlocks, stages).Check(state, facts, feature));
        Assert.Equal(ProgressRefusal.FeatureLocked, new UnlockBook(rows, stages).Check(state, facts, feature));
        var saved = state with { Features = [feature] };
        Assert.Equal(ProgressRefusal.FeatureLocked, new UnlockBook(rows, stages).Check(saved, facts, feature));
        var settled = Book(unlocks: rows).Settle(state, facts);
        Assert.Equal(Enum.GetValues<Feature>().Where(one => one != feature), settled.Opened.Order());
        // What was open is not forgotten: the day the reason goes, it is open without a new message.
        Assert.Contains(feature, Book(unlocks: rows).Settle(saved, facts).After.Features);
        Assert.Null(new UnlockBook(SpecUnlocks, stages).Check(saved, new(1), feature));
    }
}
