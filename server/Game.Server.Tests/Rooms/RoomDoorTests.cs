using System.Text.Json;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Npgsql;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Rooms;

/// <summary>Who gets into which room, and what a player learns about the others.</summary>
[Collection(ServerTests.Name)]
public sealed class RoomDoorTests(PostgresFixture postgres)
{
    /// <summary>In both directions, and also with somebody who is only a guest there. The answer is that of a code that nobody has.</summary>
    [Fact]
    public async Task ABlockLooksLikeAWrongCode()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(5);
        var (ann, bob, eve, joe, sue) = (players[0], players[1], players[2], players[3], players[4]);
        await BlockAsync(server, bob, eve); // the guest blocks
        await BlockAsync(server, joe, ann); // and this one has blocked the host himself
        var code = await server.RoomAsync("r_rats", ann, bob);
        var version = server.Room(ann)!.Version;
        Assert.Equal((RoomsErrorCodes.NoRoom, RoomsErrorCodes.NoRoom), (await eve.AskAsync(hub => hub.Join(eve.Code(code))), await joe.AskAsync(hub => hub.Join(joe.Code(code)))));
        Assert.Equal(RoomsErrorCodes.NoRoom, await eve.AskAsync(hub => hub.Join(eve.Code("ZZZZZZ"))));
        Assert.Equal((version, null, null), (server.Room(ann)!.Version, eve.Room, eve.Closed));
        // Neither is in any room now, and nobody else is kept out.
        await eve.DoAsync(hub => hub.Create(eve.NewRoom("r_rats")));
        await sue.DoAsync(hub => hub.Join(sue.Code(code)));
    }

    /// <summary>They sat down together before the block. They do not fight together, and it looks as if the host had shown him the door.</summary>
    [Fact]
    public async Task ABlockInTheLobbyKeepsThemApart()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        var (ann, bob, cid) = (players[0], players[1], players[2]);
        await server.RoomAsync("r_rats", players);
        await BlockAsync(server, bob, cid);
        await server.ReadyAsync(players);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => cid.Closed is not null && ann.Room!.Seats.Length == 2);
        Assert.Equal((RoomsErrorCodes.Barred, false, RoomsErrorCodes.Changed, RoomServer.FullEnergy), (cid.Closed!.Code, cid.Closed.Ends, ann.Room!.Problem, await ann.EnergyAsync()));
        await server.FightAsync(ann, bob);
    }

    /// <summary>Two sit down at the same moment who must not meet. Whoever looked at the empty seat looks again.</summary>
    [Fact]
    public async Task NobodySlipsInBesideSomebodyTheyBlocked()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        var (ann, bob, eve) = (players[0], players[1], players[2]);
        await BlockAsync(server, bob, eve);
        for (var i = 0; i < 10; i++)
        {
            var code = await server.RoomAsync("r_rats", ann);
            var answers = await Task.WhenAll(new[] { bob, eve }.Select(player => player.AskAsync(hub => hub.Join(player.Code(code)))));
            Assert.Equal([null, RoomsErrorCodes.NoRoom], answers.Order());
            foreach (var player in players) await player.AskAsync(hub => hub.Leave(RoomPlayer.Plain));
            server.Knobs.Move(60_000);
        }
    }

    [Fact]
    public async Task OnlyFriendsOfTheHostGetIntoARoomForFriends()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        var (ann, bob, eve) = (players[0], players[1], players[2]);
        await ExecuteAsync(server.Server.Database, "INSERT INTO friendships (low, high, since) VALUES (least(@a, @b), greatest(@a, @b), now())", ("a", ann.Id), ("b", bob.Id));
        var entry = await EntryAsync(bob);
        Assert.Equal(RoomsErrorCodes.NoRoom, await ByEntryAsync(bob, entry)); // she is in no room
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats")));
        Assert.Equal(RoomsErrorCodes.NoRoom, await ByEntryAsync(bob, entry)); // that is no business of her friends
        await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats", RoomKind.Friends)));
        await server.UntilAsync(() => ann.Room!.Kind == RoomKind.Friends);

        Assert.Equal(RoomsErrorCodes.NoRoom, await ByEntryAsync(eve, entry)); // an entry of somebody else's list
        Assert.Equal(RoomsErrorCodes.NoRoom, await ByEntryAsync(eve, ann.Id)); // or a player id, from wherever
        Assert.Equal(RoomsErrorCodes.NoRoom, await eve.AskAsync(hub => hub.Join(eve.Code(ann.Room!.Code)))); // the code alone is not enough
        Assert.Null(await ByEntryAsync(bob, entry));
        await server.UntilAsync(() => bob.Room is { Kind: RoomKind.Friends, Seats.Length: 2 });

        Task<string?> ByEntryAsync(RoomPlayer player, Guid friend)
        {
            var request = player.Code("");
            request.Friend = friend;
            return player.AskAsync(hub => hub.Join(request));
        }

        async Task<Guid> EntryAsync(RoomPlayer player)
        {
            using var phone = server.Server.Connect(player.Account.Token);
            return (await phone.Service<IFriendService>().GetFriends()).Friends.Single().Id;
        }
    }

    /// <summary>18.4: with strangers only from a certain age on. The own reason is told, the one of somebody else looks like a wrong code.</summary>
    [Fact]
    public async Task WhoeverMayNotPlayWithStrangersPlaysAlone()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        var (ann, kid, bob) = (players[0], players[1], players[2]);
        await server.AgeAsync(kid.Id, AgeBand.Child);
        var code = await server.RoomAsync("r_rats", ann);
        // The same answer for a room and for none, so it is no way to try codes.
        foreach (var one in new[] { code, "ZZZZZZ" }) Assert.Equal(PrivacyErrorCodes.NotForThisAccount, await kid.AskAsync(hub => hub.Join(kid.Code(one))));
        await server.AgeAsync(kid.Id, null);
        Assert.Equal(PrivacyErrorCodes.NotForThisAccount, await kid.AskAsync(hub => hub.Join(kid.Code(code)))); // no answer counts as a child

        // Alone it is open to everybody, and nobody gets in to them.
        await server.RoomAsync("r_rats", kid);
        Assert.Equal(RoomsErrorCodes.NoRoom, await bob.AskAsync(hub => hub.Join(bob.Code(kid.Room!.Code))));
        await server.FightAsync(kid);
        await server.ToTheEndAsync(kid);

        // Support has corrected an age while they sat together.
        await bob.DoAsync(hub => hub.Join(bob.Code(code)));
        await bob.ChooseAsync();
        await server.AgeAsync(bob.Id, AgeBand.Child);
        await server.ReadyAsync(ann, bob);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => bob.Closed is not null && ann.Room!.Seats.Length == 1);
        Assert.Equal((RoomsErrorCodes.Barred, RoomServer.FullEnergy), (bob.Closed!.Code, await ann.EnergyAsync()));
    }

    /// <summary>Stickers have an age of their own (18.4), and nobody is told who does not see them.</summary>
    [Fact]
    public async Task APhraseReachesOnlyThoseWhoMaySeeIt()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(4);
        var (ann, bob, teen, cid) = (players[0], players[1], players[2], players[3]);
        await server.AgeAsync(teen.Id, AgeBand.YoungTeen); // may play along
        await server.RoomAsync("r_rats", players);
        await BlockAsync(server, cid, ann);
        await SayAsync(ann, 3);
        await server.UntilAsync(() => bob.Phrases.Count == 1 && ann.Phrases.Count == 1);
        Assert.Equal(PrivacyErrorCodes.NotForThisAccount, await teen.AskAsync(hub => hub.Say(new() { RequestId = Guid.NewGuid(), Phrase = 3 })));
        await SayAsync(bob, 4);
        await server.UntilAsync(() => cid.Phrases.Count == 1);
        await teen.DoAsync(hub => hub.SetReady(new() { RequestId = Guid.NewGuid() })); // the answer comes after everything that was said before
        Assert.Equal((4, 0), (cid.Phrases.Single().Phrase, teen.Phrases.Count));

        Task SayAsync(RoomPlayer player, int phrase) => player.DoAsync(hub => hub.Say(new() { RequestId = Guid.NewGuid(), Phrase = phrase }));
    }

    [Fact]
    public async Task ClosedIsClosed()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync();
        foreach (var kind in new[] { RoomKind.Guild, RoomKind.Public, (RoomKind)77, (RoomKind)(-1) })
            Assert.Equal(RoomsErrorCodes.KindClosed, await ann.AskAsync(hub => hub.Create(ann.NewRoom("r_rats", kind))));
        foreach (var raid in new[] { "r_none", "", null, "st_rats" })
            Assert.Equal(RoomsErrorCodes.RaidClosed, await ann.AskAsync(hub => hub.Create(ann.NewRoom(raid!))));
        server.Knobs.Move(5_000);
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats")));
        Assert.Equal(RoomsErrorCodes.RaidClosed, await ann.AskAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "r_none" })));
        await ann.DoAsync(hub => hub.ChooseRaid(new() { RequestId = Guid.NewGuid(), Raid = "r_giant" }));
        await server.UntilAsync(() => ann.Room!.Raid == "r_giant");
        server.Knobs.Move(5_000);
        Assert.Equal(RoomsErrorCodes.InAnotherRoom, await ann.AskAsync(hub => hub.Create(ann.NewRoom("r_rats"))));
    }

    /// <summary>With the shipped config there is no raid yet. That is said once at the start, and nothing breaks.</summary>
    [Fact]
    public async Task WithoutRaidsTheRoomsAreClosed()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log, TestConfig.With([.. RoomServer.Files.Where(file => file.File != "raids")]));
        var ann = await server.PlayerAsync();
        Assert.Equal(RoomsErrorCodes.RaidClosed, await ann.AskAsync(hub => hub.Create(ann.NewRoom("r_rats"))));
        Assert.Contains(log.Lines, line => line.StartsWith("Error Raid rooms are closed for everybody", StringComparison.Ordinal));
        Assert.Null(await ann.LastAsync());
    }

    [Fact]
    public async Task TryingCodesEndsSoon()
    {
        await using var server = await RoomServer.StartAsync(postgres, ("Rooms:WrongCodes", "4"));
        var players = await server.PlayersAsync(3);
        var (ann, eve, bob) = (players[0], players[1], players[2]);
        var code = await server.RoomAsync("r_rats", ann);
        for (var i = 0; i < 4; i++)
        {
            Assert.Equal(RoomsErrorCodes.NoRoom, await eve.AskAsync(hub => hub.Join(eve.Code("ZZZZZ" + "23456"[i]))));
            server.Knobs.Move(5_000);
        }
        // Not even with a real one now, or she could go on and see which one works. Everybody else can.
        Assert.Equal(ErrorCodes.TooManyRequests, await eve.AskAsync(hub => hub.Join(eve.Code(code))));
        await eve.HangUpAsync();
        await eve.ConnectAsync();
        Assert.Equal(ErrorCodes.TooManyRequests, await eve.AskAsync(hub => hub.Join(eve.Code(code))));
        await bob.DoAsync(hub => hub.Join(bob.Code(" " + code.ToLowerInvariant())));
    }

    /// <summary>Many at once, before the first of them has its answer: no more answers than one after the other.</summary>
    [Fact]
    public async Task TryingManyCodesAtOnceGivesNoMoreAnswers()
    {
        await using var server = await RoomServer.StartAsync(postgres, ("Rooms:WrongCodes", "4"), ("Rooms:MessagesPerSecond", "1000"));
        var eve = await server.PlayerAsync();
        var phone = server.Keeper.Phones.Single();
        var answers = (await Task.WhenAll(Enumerable.Range(0, 30).Select(_ => Task.Run(() => server.Keeper.JoinAsync(phone, eve.Code("ZZZZZ2"), default))))).ToList();
        for (var i = 0; i < 5; i++) answers.Add(await server.Keeper.JoinAsync(phone, eve.Code("ZZZZZ2"), default));
        Assert.Equal((4, 31), (answers.Count(answer => answer == RoomsErrorCodes.NoRoom), answers.Count(answer => answer == ErrorCodes.TooManyRequests)));
    }

    [Fact]
    public async Task NobodyBringsUnitsOfOthers()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_rats", ann, bob);
        await RefusedAsync(RoomsErrorCodes.ChooseUnits, [ann.Units[0], bob.Units[1]]);
        await RefusedAsync(BoxErrorCodes.TeamSameUnit, [bob.Units[0], bob.Units[0]]);
        await RefusedAsync(RoomsErrorCodes.ChooseUnits, [long.MaxValue]);
        await RefusedAsync(ErrorCodes.BadRequest, []);
        await RefusedAsync(ErrorCodes.BadRequest, null);
        await RefusedAsync(ErrorCodes.BadRequest, [.. bob.Units, 5]);
        await RefusedAsync(BattleErrorCodes.BadAuto, bob.Units[..1], new BattleAuto { Modes = [99] });
        Assert.Equal(bob.Units, server.Room(ann)!.SeatOf(bob.Id)!.Units);

        // One is gone when it matters: nobody pays, and he hears that he has to choose again.
        await server.ReadyAsync(ann, bob);
        await ExecuteAsync(server.Server.Database, "ALTER TABLE units DISABLE TRIGGER ALL; UPDATE units SET player_id = @ann WHERE id = @unit; ALTER TABLE units ENABLE TRIGGER ALL",
            ("ann", ann.Id), ("unit", bob.Units[1]));
        await server.PassAsync(3_100);
        await server.UntilAsync(() => ann.Room!.Problem is not null);
        Assert.Equal((RoomsErrorCodes.ChooseUnits, RoomServer.FullEnergy), (ann.Room!.Problem, await ann.EnergyAsync()));

        async Task RefusedAsync(string code, long[]? units, params BattleAuto?[] auto)
        {
            server.Knobs.Move(5_000);
            Assert.Equal(code, await bob.AskAsync(hub => hub.ChooseUnits(new() { RequestId = Guid.NewGuid(), Units = units!, Auto = auto })));
        }
    }

    /// <summary>Everything that a phone was ever told, searched for what it must not know.</summary>
    [Fact]
    public async Task NoPhoneLearnsWhoTheOthersAre()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        await server.RoomAsync("r_rats", players);
        await players[0].DoAsync(hub => hub.Say(new() { RequestId = Guid.NewGuid(), Phrase = 3 }));
        await server.FightAsync(players);
        var told = players.Select(player => Json(player.Room) + Json(player.Fight)).ToArray();
        await server.ToTheEndAsync(players);
        await server.UntilAsync(() => players.All(player => player.Room!.Stage == RoomStage.Results));
        for (var i = 0; i < 3; i++)
        {
            told[i] += Json(players[i].Room) + Json(players[i].Result) + Json(players[i].Reward) + Json(players[i].Phrases) + Json(await players[i].LastAsync());
            foreach (var player in players) Assert.DoesNotContain(player.Id.ToString(), told[i], StringComparison.OrdinalIgnoreCase);
            foreach (var unit in players.Where(player => player != players[i]).SelectMany(player => player.Units)) Assert.DoesNotContain($"\"Id\":{unit},", told[i], StringComparison.Ordinal);
            Assert.Contains($"\"Id\":{players[i].Units[0]},", told[i], StringComparison.Ordinal);
        }
        Assert.All(players, player => Assert.Equal((0, 3), (player.Phrases.Single().Seat, player.Phrases.Single().Phrase)));

        static string Json(object? told) => JsonSerializer.Serialize(told);
    }

    private static Task BlockAsync(RoomServer server, RoomPlayer who, RoomPlayer whom) =>
        ExecuteAsync(server.Server.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", who.Id), ("whom", whom.Id));
}
