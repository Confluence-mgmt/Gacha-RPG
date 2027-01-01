using System.Net;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Social;
using Game.Server.Tests.AccountChoice;
using Game.Server.Tests.Admin;
using Game.Server.Tests.Arena;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Linking;
using Game.Server.Tests.Matching;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Rooms;
using Game.Server.Tests.WeeklyRaid;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PlayerNames.NameSteps;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Privacy.PrivacyPlayer;

namespace Game.Server.Tests.PlayerNames;

/// <summary>Ticket T-164: a player has a name.</summary>
[Collection(ServerTests.Name)]
public sealed class PlayerNameTests(PrivacyServer privacy, PostgresFixture postgres) : IClassFixture<PrivacyServer>
{
    private string Database => privacy.Server.Database;

    [Fact]
    public async Task OnlyRealNames()
    {
        privacy.Reset();
        foreach (var (sent, code) in new[]
        {
            ("", PlayerNamesErrorCodes.TooShort), ("   ", PlayerNamesErrorCodes.TooShort), ("\u3000\u00A0", PlayerNamesErrorCodes.TooShort), ("W", PlayerNamesErrorCodes.TooShort), ("...", PlayerNamesErrorCodes.TooShort),
            ("Wolfgang the 3", PlayerNamesErrorCodes.TooLong), (new string('w', 13), PlayerNamesErrorCodes.TooLong), (new string('w', 5_000), PlayerNamesErrorCodes.TooLong),
            ("Wo\u200Blf", PlayerNamesErrorCodes.BadSign), ("Wolf\u202Eflow", PlayerNamesErrorCodes.BadSign), ("Wo\u2066lf", PlayerNamesErrorCodes.BadSign), ("Wo\nlf", PlayerNamesErrorCodes.BadSign), ("Wolf\0", PlayerNamesErrorCodes.BadSign),
            ("<b>Wolf</b>", PlayerNamesErrorCodes.BadSign), ("W\u043Elf", PlayerNamesErrorCodes.BadSign), ("Wolf\uD83D\uDC3A", PlayerNamesErrorCodes.BadSign), ("Wolf\uD83D", PlayerNamesErrorCodes.BadSign),
        })
        {
            using var player = await privacy.PlayerAsync(AgeBand.Adult);
            await RefusedAsync(code, () => player.Phone.NameAsync(sent));
            Assert.Equal((NameBook.None, ""), ((await player.Phone.MyNameAsync()).Name, await player.RowAsync("player_names")));
        }

        // A telephone number is no name, also with a letter or a space in it or in wide digits.
        foreach (var number in new[] { "017112345678", "0171 2345678", "x01712345678", "12345", "Wolf123456", "\uFF11\uFF12\uFF13\uFF14\uFF15" })
        {
            using var player = await privacy.PlayerAsync(AgeBand.Adult);
            await RefusedAsync(PlayerNamesErrorCodes.TooManyDigits, () => player.Phone.NameAsync(number));
        }

        // As it is shown: wide letters are plain ones, and between two words is one space. Two letters are enough, and twelve fit.
        foreach (var (sent, name) in new[] { ("Bo", "Bo"), ("  Wolf   7 ", "Wolf 7"), ("Wolfgang the", "Wolfgang the"), ("\uFF37olf", "Wolf"), ("J\u00F6rg", "J\u00F6rg"), ("O\u2019Neil", "O'Neil") })
        {
            using var player = await privacy.PlayerAsync(AgeBand.Adult);
            var reply = await player.Phone.NameAsync(sent);
            Assert.Equal((name, FriendReplies.Tag(player.Id)), (reply.Name, reply.Tag));
            Assert.Equal(name, (await player.Phone.MyNameAsync()).Name);
        }
    }

    /// <summary>A name that is refused is stored nowhere, and neither the answer nor a log says which word it was, or has the name in it.</summary>
    [Fact]
    public async Task TheFilterDecides()
    {
        var (database, log) = (await postgres.NewDatabaseAsync(), new LogCatcher());
        await using var server = await StartAsync(database, log, Content());
        // One of the real list, whatever stands in it. Not written down here.
        var real = WordList.Shipped.ByStart.Values.SelectMany(words => words).First(word => word is { WholeOnly: false, NamesOnly: false } && word.Letters.Length is >= 4 and <= 9 && word.Letters.All(char.IsAsciiLetterLower)).Letters;
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.AnswerAsync(PrivacyServer.YearOf(AgeBand.Adult), 6);
        await player.Phone.NameAsync("Wolf");
        foreach (var bad in new[] { Bad, "z1bbel", "Big Zibbel", "Z.i.b.b.e.l", real, real.ToUpperInvariant() })
        {
            var refusal = await Assert.ThrowsAsync<RpcException>(() => player.Phone.NameAsync(bad));
            Assert.Equal((StatusCode.FailedPrecondition, PlayerNamesErrorCodes.NotPossible), (refusal.StatusCode, refusal.Status.Detail));
            Assert.DoesNotContain(refusal.Trailers, entry => !entry.IsBinary && (entry.Value.Contains("zib", StringComparison.OrdinalIgnoreCase) || entry.Value.Contains(real, StringComparison.OrdinalIgnoreCase)));
            Assert.Empty(await PlacesOfAsync(database, bad));
            Assert.DoesNotContain(log.Lines, line => line.Contains(bad, StringComparison.OrdinalIgnoreCase));
        }
        // Whoever has no name is "Player" and a number, so nobody can look like that, or like us. The answer is the same as for a word.
        foreach (var ours in new[] { "Player", "player 123", "P1ayer 10020", "PLAYER.7", "Admin", "Adm\u00EEn 01", "Support", "System 2", "5upport", "Sy5tem", "4dmin", "Pl4yer 1234", "Syst3m", "Support Team", "The Admin", "Admin Bob", "GM", "GM Bob", "Mod", "M0d 7", "Moderator", "Staff",
            "Playerl23456", "Playerlll", "Playero", "Piayer 1234", "Adminl", "Supportl", "Moderatorl", "supportteam", "gameadmin", "theadmin", "sysadmin", "Moderators", "SUPPORTTEAM", "The Piayer", "Pl4yerlll", "Playerl2E4S", "GameAdmin" }) await RefusedAsync(PlayerNamesErrorCodes.NotPossible, () => player.Phone.NameAsync(ours));
        Assert.Equal("Wolf", (await player.Phone.MyNameAsync()).Name);
        Assert.DoesNotContain(log.Lines, line => line.Contains("Wolf", StringComparison.Ordinal)); // not a good one either
        foreach (var fine in new[] { "Players", "Observer", "Ecosystem", "Bob", "Modest", "Modi", "MadMind", "Supporter", "Badminton", "Systematic", "Kai2015", "Wolf12345" })
        {
            using var other = new PrivacyPlayer(server, await server.NewPlayerAsync());
            await other.AnswerAsync(PrivacyServer.YearOf(AgeBand.Adult), 6);
            Assert.Equal(fine, (await other.Phone.NameAsync(fine)).Name);
        }
    }

    /// <summary>The validator has the plain form of a word on its own. For every letter that could be Latin it is that of the filter.</summary>
    [Fact]
    public void TheValidatorComparesAsTheFilterDoes()
    {
        for (var sign = 'A'; sign <= '\u1EFF'; sign++)
            if (char.IsLetter(sign)) Assert.Equal((sign, NameFilter.Plain(sign.ToString())), (sign, Game.Config.Validator.PlainForm.Of(sign.ToString())));
        Assert.Equal("admin", Game.Config.Validator.PlainForm.Of("\u00C4dmin"));
    }

    /// <summary>The first name costs nothing. A change can be made at once, and the next one after the days of the config.</summary>
    [Theory]
    [InlineData(30)]
    [InlineData(4)]
    public async Task OneChangeInThirtyDays(int days)
    {
        await using var server = await StartAsync(await postgres.NewDatabaseAsync(), null, Content(days));
        var clock = server.Services.GetRequiredService<DailyKnobs>();
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.AnswerAsync(PrivacyServer.YearOf(AgeBand.Adult), 6);
        Assert.Equal((NameBook.None, null, 0L), Of(await player.Phone.MyNameAsync()));

        clock.Now = PrivacySamples.Now.AddDays(1);
        Assert.Equal(("Wolf", null, 0L), Of(await player.Phone.NameAsync("Wolf")));
        var changed = clock.Now.Value.AddDays(100);
        clock.Now = changed;
        var until = changed.AddDays(days);
        Assert.Equal(("Bear", PlayerNamesErrorCodes.TooSoon, until.ToUnixTimeMilliseconds()), Of(await player.Phone.NameAsync("Bear")));
        await RefusedAsync(PlayerNamesErrorCodes.TooSoon, () => player.Phone.NameAsync("Fox"));
        // The name that is there already costs nothing, and moves nothing.
        clock.Now = until.AddMilliseconds(-1);
        Assert.Equal(("Bear", PlayerNamesErrorCodes.TooSoon, until.ToUnixTimeMilliseconds()), Of(await player.Phone.NameAsync(" Bear ")));
        await RefusedAsync(PlayerNamesErrorCodes.TooSoon, () => player.Phone.NameAsync("Fox"));
        clock.Now = until;
        Assert.Equal(("Bear", null, 0L), Of(await player.Phone.MyNameAsync()));
        Assert.Equal(("Fox", PlayerNamesErrorCodes.TooSoon, until.AddDays(days).ToUnixTimeMilliseconds()), Of(await player.Phone.NameAsync("Fox")));

        static (string, string?, long) Of(MyNameReply reply) => (reply.Name, reply.Refused, reply.NextChangeAtMs);
    }

    [Fact]
    public async Task TwiceIsOnce()
    {
        privacy.Reset();
        using var player = await privacy.PlayerAsync(AgeBand.Adult);
        await player.Phone.NameAsync("Wolf");
        var request = new ChooseNameRequest { RequestId = Guid.NewGuid(), Name = "Bear" };
        var names = player.Phone.Service<IPlayerNameService>();
        var first = await names.ChooseName(request);
        var row = await player.RowAsync("player_names");
        privacy.Now = privacy.Now.AddDays(3);
        // As it is now, so with the time of now. All else is the same.
        Assert.Equivalent(new MyNameReply { Name = "Bear", Tag = first.Tag, Refused = PlayerNamesErrorCodes.TooSoon, NextChangeAtMs = first.NextChangeAtMs, NowMs = first.NowMs + (3 * 86_400_000L) }, await names.ChooseName(request), strict: true);
        Assert.Equal(row, await player.RowAsync("player_names"));
        // Also when both come at one moment: the app asks again while the first one is still under way.
        using var other = await privacy.PlayerAsync(AgeBand.Adult);
        await other.Phone.NameAsync("Wolf");
        var same = new ChooseNameRequest { RequestId = Guid.NewGuid(), Name = "Bear" };
        var replies = await Task.WhenAll(Enumerable.Range(0, 6).Select(async _ =>
        {
            using var phone = privacy.Server.Connect(other.Account.Token);
            return await phone.Service<IPlayerNameService>().ChooseName(same);
        }));
        Assert.All(replies, reply => Assert.Equal(("Bear", replies[0].NextChangeAtMs), (reply.Name, reply.NextChangeAtMs)));
        Assert.Equal("Bear", (await other.Phone.MyNameAsync()).Name);
        // Many at one moment, each of its own: one is the change, and the others find that it was made.
        privacy.Now = privacy.Now.AddDays(30);
        var all = await Task.WhenAll(new[] { "Fox", "Owl", "Elk", "Hare" }.Select(async name =>
        {
            using var phone = privacy.Server.Connect(player.Account.Token);
            try { return (await phone.NameAsync(name)).Name; }
            catch (RpcException e) { return e.Status.Detail; }
        }));
        var won = Assert.Single(all, name => name != PlayerNamesErrorCodes.TooSoon);
        Assert.Equal(won, (await player.Phone.MyNameAsync()).Name);
    }

    /// <summary>Friends, guild and rooms. The answer to a change has the name too, and what is stored of it has none.</summary>
    [Fact]
    public async Task EverywhereTheSame()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await server.Server.NameAsync(ann.Account, "Annabell");
        await server.Server.NameAsync(bob.Account, "Bobinson");

        // In a room, from the first moment on, also of somebody who comes later. Cid has none.
        await ann.DoAsync(hub => hub.Create(ann.NewRoom("r_rats")));
        Assert.Equal(("Annabell", ann.Tag), ann.Room!.Seats.Select(seat => (seat.Name, seat.Tag)).Single()); // the host alone, with the first thing that the phone hears
        await ann.DoAsync(hub => hub.Leave(new() { RequestId = Guid.NewGuid() }));
        await server.RoomAsync("r_rats", ann, bob, cid);
        await server.UntilAsync(() => new[] { ann, bob, cid }.All(player => player.Room!.Seats.Length == 3), what: "all in the room");
        foreach (var player in new[] { ann, bob, cid })
            Assert.Equal([("Annabell", ann.Tag), ("Bobinson", bob.Tag), ("", cid.Tag)], player.Room!.Seats.Select(seat => (seat.Name, seat.Tag)));
        // Chosen while they sit there: a round of the job later everybody sees it.
        await server.Server.NameAsync(cid.Account, "Cidonia");
        await server.RunJobAsync();
        await server.UntilAsync(() => ann.Room!.Seats[2].Name == "Cidonia", what: "the new name");
        Assert.Null(ann.Wrong);

        // On the results screen, and when a phone that was away asks for it.
        await server.FightAsync(ann, bob, cid);
        await server.ToTheEndAsync(ann, bob, cid);
        var met = ann.Reward!.First.People;
        Assert.Equal([("Bobinson", bob.Tag), ("Cidonia", cid.Tag)], met.Select(one => (one.Name, one.Tag)).Order());
        Assert.Equal(["Bobinson", "Cidonia"], (await ann.LastAsync())!.Reward!.First.People.Select(one => one.Name).Order());

        using var annPhone = server.Server.Connect(ann.Account.Token);
        using var bobPhone = server.Server.Connect(bob.Account.Token);
        var (annas, bobs) = (annPhone.Service<IFriendService>(), bobPhone.Service<IFriendService>());
        var sent = (await annas.AskFriend(new() { RequestId = Guid.NewGuid(), MetId = met.Single(one => one.Tag == bob.Tag).Id })).Sent!;
        Assert.Equal(("Bobinson", bob.Tag), (sent.Name, sent.Tag));
        Assert.Equal("Bobinson", (await annas.GetFriends()).Sent.Single().Name);
        var waiting = (await bobs.GetFriends()).Waiting.Single();
        Assert.Equal(("Annabell", ann.Tag), (waiting.Name, waiting.Tag));
        Assert.Equal("Annabell", (await bobs.GetFriends()).Met.Single(one => one.Tag == ann.Tag).Name);
        var accept = new FriendEntryRequest { RequestId = Guid.NewGuid(), EntryId = waiting.Id };
        for (var i = 0; i < 2; i++) Assert.Equal("Annabell", (await bobs.AcceptFriend(accept)).Name); // the repeat too
        Assert.Equal(("Annabell", "Bobinson"), ((await bobs.GetFriends()).Friends.Single().Name, (await annas.GetFriends()).Friends.Single().Name));

        // By code nobody learns whose it is, so there is neither a number nor a name.
        using var cidPhone = server.Server.Connect(cid.Account.Token);
        var cids = await cidPhone.Service<IFriendService>().SayHere(new() { RequestId = Guid.NewGuid() });
        var byCode = (await annas.AskFriend(new() { RequestId = Guid.NewGuid(), Code = cids.Code })).Sent!;
        Assert.Equal((0, ""), (byCode.Tag, byCode.Name));
        Assert.Equal((0, ""), (await annas.GetFriends()).Sent.Select(one => (one.Tag, one.Name)).Single());
        // Asked from the other side: friends at once.
        var both = (await cidPhone.Service<IFriendService>().AskFriend(new() { RequestId = Guid.NewGuid(), Code = (await annas.SayHere(new() { RequestId = Guid.NewGuid() })).Code })).Friend!;
        Assert.Equal("Annabell", both.Name);

        await server.GuildAsync(ann, bob);
        Assert.Equal(["Annabell", "Bobinson"], (await bobPhone.Service<IGuildService>().GetGuild()).Guild!.Members.Select(member => member.Name));
        await ExecuteAsync(server.Server.Database, "UPDATE players SET rank = 19 WHERE id = @me; UPDATE guilds SET open = false", ("me", cid.Id));
        var guild = (await annPhone.Service<IGuildService>().GetGuild()).Guild!.Info;
        var friendOfAnn = (await annas.GetFriends()).Friends.Single(one => one.Tag == cid.Tag);
        var invited = (await annPhone.Service<IGuildService>().InviteToGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, PersonId = friendOfAnn.Id })).Invited!;
        Assert.Equal(("Cidonia", cid.Tag), (invited.Name, invited.Tag));
        Assert.Equal("Cidonia", (await annPhone.Service<IGuildService>().GetGuild()).Guild!.Invited.Single().Name);
        await ExecuteAsync(server.Server.Database, "DELETE FROM guild_invites");
        // By code it stays a code, in the answer and in the list.
        var invitedByCode = (await annPhone.Service<IGuildService>().InviteToGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, Code = cids.Code })).Invited!;
        var listed = (await annPhone.Service<IGuildService>().GetGuild()).Guild!.Invited.Single();
        foreach (var one in new[] { invitedByCode, listed }) Assert.Equal((cids.Code, 0, ""), (one.Code, one.Tag, one.Name));
        await ExecuteAsync(server.Server.Database, "DELETE FROM guild_invites");
        await cidPhone.Service<IGuildService>().JoinGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, Mark = guild.Mark });
        Assert.Equal("Cidonia", (await annPhone.Service<IGuildService>().GetGuild()).Guild!.Asking.Single().Name);

        // Whoever was blocked keeps the name in that list, so that it can be taken back.
        var blocked = await bobs.Block(new() { RequestId = Guid.NewGuid(), EntryId = (await bobs.GetFriends()).Friends.Single().Id });
        Assert.Equal(("Annabell", "Annabell"), (blocked.Name, (await bobs.GetFriends()).Blocked.Single().Name));

        // The answers to all these changes are kept for days. None of them has a name, or a deletion would leave it there.
        Assert.Equal(["player_names.name"], await PlacesOfAsync(server.Server.Database, "Annabell"));
    }

    /// <summary>The names cannot be read while a fight ends. Its reward is saved by then, so it comes without them, and the job goes on.</summary>
    [Fact]
    public async Task ARewardComesWithoutNames()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log);
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await server.Server.NameAsync(bob.Account, "Bobinson");
        await server.RoomAsync("r_rats", ann, bob);
        await server.FightAsync(ann, bob);
        await ExecuteAsync(server.Server.Database, "ALTER TABLE player_names RENAME TO elsewhere");
        await server.ToTheEndAsync(ann, bob);
        Assert.Equal((bob.Tag, NameBook.None), ann.Reward!.First.People.Select(one => (one.Tag, one.Name)).Single());
        Assert.Contains(log.Lines, line => line.Contains("is paid and sent without the names", StringComparison.Ordinal));
        await server.RunJobAsync();
        Assert.Contains(log.Lines, line => line.Contains("The names in the rooms could not be read", StringComparison.Ordinal));

        await ExecuteAsync(server.Server.Database, "ALTER TABLE elsewhere RENAME TO player_names");
        Assert.Equal("Bobinson", (await ann.LastAsync())!.Reward!.First.People.Single().Name);
    }

    /// <summary>A borrowed unit says whose it is, a raid with strangers has the names of those who came, and the owner who has none is a number.</summary>
    [Fact]
    public async Task EverywhereTheSameWithStrangers()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(2);
        await LiveMatchTests.LendAsync(server, all[0]);
        foreach (var name in new[] { "", "Wolf 7" })
        {
            if (name != "") await server.Server.NameAsync(all[0].Player.Account, name);
            await using var scope = server.Server.Services.CreateAsyncScope();
            var filled = await scope.ServiceProvider.GetRequiredService<IRoomGroups>().FillAsync(new(Guid.NewGuid(), "r_tough", all[1].Id, [new(0, all[1].Id, all[1].Player.Units)]), default);
            Assert.Equal((all[0].Player.Tag, name), filled.Borrowed.Select(one => (one.Tag, one.Name)).Single());
        }
        await server.AloneAsync(all[1]);
        Assert.Equal((all[0].Player.Tag, "Wolf 7"), all[1].Player.Fight!.Borrowed.Select(one => (one.Tag, one.Name)).Single());
    }

    /// <summary>The ranking of the raid: a name only where there is a number.</summary>
    [Fact]
    public async Task EverywhereTheSameInTheRanking()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (me, other, child, blocked) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        foreach (var (player, name, damage) in new[] { (me, "Myself", 100L), (other, "Other", 400L), (child, "Child", 300L), (blocked, "Blocked", 200L) })
        {
            await server.Rooms.Server.NameAsync(player.Account, name);
            await RaidRankingTests.WeekAsync(server, player, damage, 1);
        }
        await ExecuteAsync(server.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", blocked.Id), ("whom", me.Id));
        await server.Rooms.AgeAsync(child.Id, AgeBand.Child);
        var page = await server.RankingAsync(me);
        Assert.Equal([(other.Tag, "Other"), (0, ""), (0, ""), (me.Tag, "Myself")], page.Top.Select(row => (row.Tag, row.Name)));
        Assert.Equal("Myself", page.Me!.Name);
    }

    /// <summary>
    /// The Arena: in the list, at the start, for a phone that comes back and with a refusal. A child in the list has neither name nor number, and
    /// a child who looks sees none, as in the ranking.
    /// </summary>
    [Fact]
    public async Task EverywhereTheSameInTheArena()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        arena.Server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        using var me = await arena.NewAsync();
        using var rival = await arena.NewAsync();
        await BandAsync(me, AgeBand.Adult);
        await BandAsync(rival, AgeBand.Adult);
        var line = await me.OfferAsync(rival);
        Assert.Equal((TagOf(rival.Id), "", null), Of((await me.OpenAsync()).Now));
        await rival.Client.NameAsync("Rivalina");
        Assert.Equal((TagOf(rival.Id), "Rivalina", null), Of((await me.OpenAsync()).Now));
        Assert.Equal((TagOf(rival.Id), "Rivalina", null), Of((await me.DefendAsync("u_ace")).Now));
        Assert.Equal((TagOf(rival.Id), "Rivalina", null), Of(await ArenaPlay.RefusedAsync(ArenaErrorCodes.NotOffered, () => me.StartAsync(Guid.NewGuid()))));

        // Neither side may be a child, and the answer does not say which it is.
        foreach (var one in new[] { me, rival })
        {
            await BandAsync(one, AgeBand.Child);
            Assert.Equal((0, "", null), Of((await me.OpenAsync()).Now));
            await BandAsync(one, AgeBand.Adult);
        }

        // Nor of somebody who was blocked after the list was drawn, whoever did it.
        foreach (var (who, whom) in new[] { (me, rival), (rival, me) })
        {
            await ExecuteAsync(arena.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", who.Id), ("whom", whom.Id));
            Assert.Equal((0, "", null), Of((await me.OpenAsync()).Now));
            await ExecuteAsync(arena.Database, "DELETE FROM friend_blocks");
        }

        var request = me.Start(line);
        for (var i = 0; i < 2; i++) // the repeat is the stored answer
        {
            var fight = await me.Calls.StartArena(request);
            Assert.Equal((TagOf(rival.Id), "Rivalina"), (fight.Against.Tag, fight.Against.Name));
        }
        var open = (await me.Calls.GetArenaFight()).Fight!.Against;
        Assert.Equal((TagOf(rival.Id), "Rivalina"), (open.Tag, open.Name));
        // Every answer with the list in it has the names: a new list, a fight that ended, and one that was given up.
        await me.OfferAsync(rival);
        var end = ArenaPlay.ToTheEnd((await me.Calls.GetArenaFight()).Fight!);
        Assert.Equal((TagOf(rival.Id), "Rivalina", null), Of((await me.FinishAsync(end)).Now));
        var next = await me.StartAsync(await me.OfferAsync(rival));
        await me.OfferAsync(rival);
        Assert.Equal((TagOf(rival.Id), "Rivalina", null), Of((await me.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = next.Token })).Now));
        await ExecuteAsync(arena.Database, "DELETE FROM arena_offers; UPDATE arena_players SET met = '[]'");
        var drawn = (await me.FindAsync()).Now.Opponents.Single(one => one.House is null);
        Assert.Equal((TagOf(rival.Id), "Rivalina"), (drawn.Tag, drawn.Name));

        await me.OfferHouseAsync("soft");
        Assert.Equal((0, "", "soft"), Of((await me.OpenAsync()).Now));
        Assert.Equal(["player_names.name"], await PlacesOfAsync(arena.Database, "Rivalina"));

        static (int, string, string?) Of(ArenaInfo now) => now.Opponents.Select(one => (one.Tag, one.Name, one.House)).Single();
        Task BandAsync(ArenaPhone phone, AgeBand band) => ExecuteAsync(arena.Database,
            "INSERT INTO privacy_players (player_id, band) VALUES (@me, @band) ON CONFLICT (player_id) DO UPDATE SET band = excluded.band", ("me", phone.Id), ("band", (short)band));
    }

    /// <summary>The export has it, and after the deletion it is nowhere: not in a table, not in a stored answer of somebody else, not in the ranking, not in an open room.</summary>
    [Fact]
    public async Task ExportAndDeletion()
    {
        const string Name = "Vanishing";
        var log = new LogCatcher();
        await using var server = await RaidServer.StartAsync(postgres, log);
        var (goes, stays) = (await server.PlayerAsync(), await server.PlayerAsync());
        await server.Rooms.Server.NameAsync(goes.Account, Name);
        using var phone = new PrivacyPlayer(server.Rooms.Server, goes.Account);
        using var other = server.Rooms.Server.Connect(stays.Account.Token);
        await RaidRankingTests.WeekAsync(server, goes, 700, 1);
        var friends = other.Service<IFriendService>();
        var code = (await phone.Phone.Service<IFriendService>().SayHere(new() { RequestId = Guid.NewGuid() })).Code;
        await friends.AskFriend(new() { RequestId = Guid.NewGuid(), Code = code });
        var made = await phone.Phone.Service<IFriendService>().AskFriend(new() { RequestId = Guid.NewGuid(), Code = (await friends.SayHere(new() { RequestId = Guid.NewGuid() })).Code });
        Assert.NotNull(made.Friend);
        var block = new FriendEntryRequest { RequestId = Guid.NewGuid(), EntryId = (await friends.GetFriends()).Friends.Single().Id };
        await server.Rooms.RoomAsync("r_rats", stays, goes);
        await server.Rooms.UntilAsync(() => stays.Room!.Seats.Any(seat => seat.Name == Name), what: "the name in the room");
        Assert.Equal(Name, (await friends.Block(block)).Name); // a stored answer about this player
        Assert.Equal((0, ""), (await server.RankingAsync(stays)).Top.Select(row => (row.Tag, row.Name)).Single()); // blocked
        await ExecuteAsync(server.Database, "DELETE FROM friend_blocks");
        Assert.Equal(Name, (await server.RankingAsync(stays)).Top.Single().Name);

        var entry = JObject.Parse(await phone.ExportAsync())["parts"]!.Single(part => (string)part["name"]! == "player_names")["entries"]!.Single();
        Assert.Equal(Name, (string)entry["name"]!);
        Assert.Null(entry["key"]);

        // From the moment on in which the account leaves, nobody else sees it. The player still does.
        await phone.DeleteAsync(DeletionChoice.AfterWait);
        Assert.Equal((0, ""), (await server.RankingAsync(stays)).Top.Select(row => (row.Tag, row.Name)).Single());
        var mine = await phone.Phone.MyNameAsync();
        Assert.Equal((Name, PrivacyErrorCodes.AccountLeaves), (mine.Name, mine.Refused));
        await server.Rooms.RunJobAsync();
        await server.Rooms.UntilAsync(() => stays.Room!.Seats.All(seat => seat.Name != Name), what: "the room without the name");

        server.Clock.Now = server.Clock.Now!.Value.AddDays(40);
        Assert.Equal(1, await PrivacyServer.JobOf(server.Rooms.Server).RunOnceAsync(default));
        Assert.Empty(await PlacesOfAsync(server.Database, Name));
        Assert.Equal(0L, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM player_names WHERE player_id = @me", ("me", goes.Id)));
        Assert.Equal("", (await friends.Block(block)).Name); // the same request once more, from the stored answer
        Assert.DoesNotContain(log.Lines, line => line.Contains(Name, StringComparison.Ordinal));
    }

    /// <summary>By age, and whoever has not said it counts as a child. A name from before goes from every screen when somebody becomes one.</summary>
    [Fact]
    public async Task ChildrenTypeNothing()
    {
        privacy.Reset();
        foreach (var band in new AgeBand?[] { null, AgeBand.Child })
        {
            using var child = await privacy.PlayerAsync(band);
            await RefusedAsync(PrivacyErrorCodes.NotForThisAccount, () => child.Phone.NameAsync("Wolf"));
            var reply = await child.Phone.MyNameAsync();
            Assert.Equal((NameBook.None, FriendReplies.Tag(child.Id), PrivacyErrorCodes.NotForThisAccount), (reply.Name, reply.Tag, reply.Refused));
            Assert.Equal("", await child.RowAsync("player_names"));
        }

        using var player = await privacy.PlayerAsync(AgeBand.YoungTeen);
        var request = new ChooseNameRequest { RequestId = Guid.NewGuid(), Name = "Wolf" };
        Assert.Equal("Wolf", (await player.Phone.Service<IPlayerNameService>().ChooseName(request)).Name);
        await using var scope = privacy.Server.Services.CreateAsyncScope();
        var book = scope.ServiceProvider.GetRequiredService<NameBook>();
        await using var source = Npgsql.NpgsqlDataSource.Create(Database);
        Assert.Equal([player.Id], (await book.ReadAsync(source.CreateCommand, [player.Id, Guid.NewGuid()], default)).Keys);
        await ExecuteAsync(Database, "UPDATE privacy_players SET band = 0 WHERE player_id = @me", ("me", player.Id));
        Assert.Empty(await book.ReadAsync(source.CreateCommand, [player.Id], default));
        Assert.Equal(NameBook.None, (await player.Phone.MyNameAsync()).Name);
        await RefusedAsync(PrivacyErrorCodes.NotForThisAccount, () => player.Phone.NameAsync("Bear"));
        // Nor does the request from before bring it back.
        var repeat = await player.Phone.Service<IPlayerNameService>().ChooseName(request);
        Assert.Equal((NameBook.None, PrivacyErrorCodes.NotForThisAccount), (repeat.Name, repeat.Refused));
    }

    /// <summary>Found by the name, taken away with the button, told by mail. The next name is free and possible at once, and buys no second change.</summary>
    [Fact]
    public async Task SupportTakesItAway()
    {
        const string Hateful = "Nastybert";
        var (database, log) = (await postgres.NewDatabaseAsync(), new LogCatcher());
        await using var server = await AdminServer.StartAsync(database, log, DailyServer.AnyTime);
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        server.Services.GetRequiredService<DailyKnobs>().Now = PrivacySamples.Now;
        using var browser = await server.LoggedInAsync();
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        using var twin = new PrivacyPlayer(server, await server.NewPlayerAsync());
        foreach (var one in new[] { player, twin }) await one.AnswerAsync(PrivacyServer.YearOf(AgeBand.Adult), 6);
        await player.Phone.NameAsync("Bert");
        var typed = new ChooseNameRequest { RequestId = Guid.NewGuid(), Name = Hateful };
        await player.Phone.Service<IPlayerNameService>().ChooseName(typed);
        var until = (await player.Phone.MyNameAsync()).NextChangeAtMs;

        var page = (await browser.FindAsync(Hateful.ToUpperInvariant())).Text;
        Assert.Contains(player.Id.ToString(), page);
        Assert.Contains($"<td>{Hateful}</td>", page);
        var mark = await MarkAsync();
        Assert.Contains($"name=\"about\" value=\"{player.Id}\"><input type=\"hidden\" name=\"mark\" value=\"{mark}\"", page);
        // Two of one name are told apart by the number behind it, as on the phone.
        await twin.Phone.NameAsync(Hateful);
        Assert.Contains("No player has this id or code", (await browser.FindAsync(Hateful)).Text);
        Assert.Contains(twin.Id.ToString(), (await browser.FindAsync($"{Hateful} {FriendReplies.Tag(twin.Id)}")).Text);

        // What the page did not show is not taken away, and nothing is told to somebody of whom nothing was taken.
        Assert.Equal(HttpStatusCode.Conflict, (await TakeAsync(Guid.NewGuid())).Status);
        Assert.Equal(Hateful, (await player.Phone.MyNameAsync()).Name);
        Assert.Equal(HttpStatusCode.Redirect, (await TakeAsync(mark)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await TakeAsync(mark)).Status);
        var now = await player.Phone.MyNameAsync();
        Assert.Equal((NameBook.None, null, Hateful), (now.Name, now.Refused, (await twin.Phone.MyNameAsync()).Name));
        Assert.DoesNotContain("Take the name away", (await browser.FindAsync(player.Id.ToString())).Text);
        var clock = server.Services.GetRequiredService<DailyKnobs>();
        clock.Now = null; // a notice has the time of the database, and the job goes by days
        await server.Job().TellAsync(default);
        clock.Now = PrivacySamples.Now;
        Assert.Equal(player.Id, await ScalarAsync<Guid>(database, "SELECT string_agg(player_id::text, ',')::uuid FROM mail WHERE reason = 'Admin.NameReset'"));
        // Gone from the table, from the log of the page, and from the stored answer to the own request.
        await twin.Phone.NameAsync("Bertram");
        Assert.Empty(await PlacesOfAsync(database, Hateful));
        Assert.DoesNotContain(log.Lines, line => line.Contains(Hateful, StringComparison.OrdinalIgnoreCase));

        // The same request once more says how it is now, and brings nothing back.
        var again = await player.Phone.Service<IPlayerNameService>().ChooseName(typed);
        Assert.Equal((NameBook.None, null), (again.Name, again.Refused));

        // Not the same one again, nor one that looks like it. Somebody else may have it.
        foreach (var same in new[] { Hateful, "NASTYBERT", "Nasty Bert", "N\u00E4stybert" }) await RefusedAsync(PlayerNamesErrorCodes.NotPossible, () => player.Phone.NameAsync(same));

        // At once, although the last change was a moment ago. After that it goes on as before.
        var next = await player.Phone.NameAsync("Kindbert");
        Assert.Equal(("Kindbert", PlayerNamesErrorCodes.TooSoon, until), (next.Name, next.Refused, next.NextChangeAtMs));

        // The second one that is taken away does not make the first one possible again.
        Assert.Equal(HttpStatusCode.Redirect, (await TakeAsync(await MarkAsync())).Status);
        foreach (var taken in new[] { Hateful, "Kindbert" }) await RefusedAsync(PlayerNamesErrorCodes.NotPossible, () => player.Phone.NameAsync(taken));
        var file = await player.ExportAsync();
        foreach (var form in new[] { "nastybert", "klndbert" }) Assert.Contains(form, file, StringComparison.Ordinal); // an i is an l in there

        Task<Guid> MarkAsync() => ScalarAsync<Guid>(database, "SELECT mark FROM player_names WHERE player_id = @me", ("me", player.Id));
        Task<AdminAnswer> TakeAsync(Guid seen) => browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Players"), ("about", player.Id.ToString()), ("mark", seen.ToString()));
    }

    /// <summary>
    /// An app from before names reads the new answers, because the name is a new key at the end. An answer that was stored before it, and comes
    /// again now, has an empty name and not null.
    /// </summary>
    [Fact]
    public void AnOldAppAndAnOldAnswer()
    {
        foreach (var (type, key) in new[]
        {
            (typeof(FriendInfo), 5), (typeof(WaitingInfo), 3), (typeof(SentInfo), 5), (typeof(BlockedInfo), 3), (typeof(MetInfo), 4), (typeof(GuildMemberInfo), 6), (typeof(GuildAskingInfo), 3),
            (typeof(GuildInvitedInfo), 4), (typeof(RoomSeat), 6), (typeof(RoomBorrowed), 2), (typeof(WeeklyRaidPlace), 5), (typeof(ArenaOpponent), 7), (typeof(AccountCard), 12),
        })
        {
            var name = type.GetProperty("Name")!;
            Assert.Equal((type, key), (type, name.GetCustomAttribute<KeyAttribute>()!.IntKey));
            var last = type == typeof(AccountCard) ? 13 : type == typeof(WeeklyRaidPlace) ? 6 : key; // the ticket of T-183 and the leading hero of T-220 came after the name
            Assert.Equal(last, type.GetProperties().Select(one => one.GetCustomAttribute<KeyAttribute>()?.IntKey).Max());
            var all = MessagePackSerializer.Deserialize<object?[]>(MessagePackSerializer.Serialize(type, Activator.CreateInstance(type), Wire.Options));
            Assert.Equal((last + 1, ""), (all!.Length, all[key]));
            var before = MessagePackSerializer.Deserialize(type, MessagePackSerializer.Serialize(all[..key]), Wire.Options);
            Assert.Equal("", name.GetValue(before));
        }
    }

    /// <summary>The page was open while the player chose another name, which nobody has looked at. The button says so and takes nothing.</summary>
    [Fact]
    public async Task SupportTakesOnlyWhatWasOnThePage()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database, null, DailyServer.AnyTime);
        using var browser = await server.LoggedInAsync();
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.AnswerAsync(PrivacyServer.YearOf(AgeBand.Adult), 6);
        await player.Phone.NameAsync("Nastybert");
        var page = (await browser.FindAsync("Nastybert")).Text;
        var mark = page.Split("name=\"mark\" value=\"")[1][..36];
        await player.Phone.NameAsync("Kindbert");
        Assert.Equal(HttpStatusCode.Conflict, (await browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Players"), ("about", player.Id.ToString()), ("mark", mark))).Status);
        Assert.Equal("Kindbert", (await player.Phone.MyNameAsync()).Name);

        // The button of the page as it is now, with everything that the page put into its form and nothing else.
        page = (await browser.FindAsync("Kindbert")).Text;
        var form = Assert.Single(page.Split("<form").Skip(1), one => one.Contains("Take the name away", StringComparison.Ordinal)).Split("</form>")[0];
        var fields = Regex.Matches(form, "name=\"(\\w+)\" (?:type=\"hidden\" )?value=\"([^\"]*)\"").Select(field => (field.Groups[1].Value, (string?)field.Groups[2].Value)).Where(field => field.Item1 != "__RequestVerificationToken").ToArray();
        Assert.Equal(HttpStatusCode.Redirect, (await browser.SubmitAsync(Regex.Match(form, "action=\"([^\"]*)\"").Groups[1].Value, AdminBrowser.Token(page), fields)).Status);
        Assert.Equal(NameBook.None, (await player.Phone.MyNameAsync()).Name);
    }

    /// <summary>The account is deleted at the moment in which the name is taken away: support waits for it, and nobody is left to be told.</summary>
    [Fact]
    public async Task SupportAndADeletionAtOneMoment()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database, null, DailyServer.AnyTime);
        using var browser = await server.LoggedInAsync();
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.AnswerAsync(PrivacyServer.YearOf(AgeBand.Adult), 6);
        await player.Phone.NameAsync("Nastybert");
        var mark = await ScalarAsync<Guid>(database, "SELECT mark FROM player_names WHERE player_id = @me", ("me", player.Id));
        Task<AdminAnswer> reset;
        await using (var connection = new Npgsql.NpgsqlConnection(database))
        {
            await connection.OpenAsync();
            await using var deletion = await connection.BeginTransactionAsync();
            // As AccountEraser does it: under the player's lock, the notices before the logins.
            foreach (var sql in new[] { "SELECT FROM players WHERE id = @me FOR NO KEY UPDATE", "DELETE FROM name_notices WHERE player_id = @me", "DELETE FROM logins WHERE player_id = @me" })
            {
                await using var run = new Npgsql.NpgsqlCommand(sql, connection, deletion);
                run.Parameters.AddWithValue("me", player.Id);
                await run.ExecuteNonQueryAsync();
            }
            reset = browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Players"), ("about", player.Id.ToString()), ("mark", mark.ToString()));
            await AdminSteps.UntilAsync("the reset waits", async () => reset.IsCompleted || await ScalarAsync<bool>(database,
                "SELECT EXISTS (SELECT FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE 'SELECT FROM players%')"));
            Assert.False(reset.IsCompleted, "the reset did not wait for the deletion");
            await deletion.CommitAsync();
        }
        Assert.Equal(HttpStatusCode.Redirect, (await reset).Status);
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM name_notices"));
    }

    /// <summary>A name that very many have. With the number the right one is found, whoever had the name before.</summary>
    [Fact]
    public async Task SupportFindsOneOfVeryMany()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database, null, DailyServer.AnyTime);
        using var browser = await server.LoggedInAsync();
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.AnswerAsync(PrivacyServer.YearOf(AgeBand.Adult), 6);
        await player.Phone.NameAsync("Wolf");
        await ExecuteAsync(database,
            """
            WITH made AS (INSERT INTO players (id) SELECT gen_random_uuid() FROM generate_series(1, 1500) RETURNING id)
            INSERT INTO player_names (player_id, name, key, tag, chosen_at) SELECT id, 'Wolf', 'wolf', 123456, now() - interval '1 year' FROM made
            """);
        Assert.Contains(player.Id.ToString(), (await browser.FindAsync($"Wolf {FriendReplies.Tag(player.Id)}")).Text);
        Assert.Contains("No player has this id or code", (await browser.FindAsync("Wolf")).Text);
    }

    /// <summary>The app greys the button out, and does not offer what the next tap would refuse: switched off, or with a config from before the names.</summary>
    [Fact]
    public async Task WhatWouldRefuseItIsSaidBefore()
    {
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), null, DailyServer.AnyTime);
        using var browser = await server.LoggedInAsync();
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.AnswerAsync(PrivacyServer.YearOf(AgeBand.Adult), 6);
        await player.Phone.NameAsync("Wolf");
        Assert.Null((await player.Phone.MyNameAsync()).Refused);
        await browser.SwitchOffAsync("feature:PlayerNames", "No names today");
        await RefusedAsync(SwitchesErrorCodes.Off, () => player.Phone.NameAsync("Bear"));
        var mine = await player.Phone.MyNameAsync();
        Assert.Equal(("Wolf", SwitchesErrorCodes.Off), (mine.Name, mine.Refused));

        await using var before = await StartAsync(await postgres.NewDatabaseAsync(), null, NoNamesFeature.Closed);
        using var other = new PrivacyPlayer(before, await before.NewPlayerAsync());
        await other.AnswerAsync(PrivacyServer.YearOf(AgeBand.Adult), 6);
        await RefusedAsync(PrivacyErrorCodes.Closed, () => other.Phone.NameAsync("Wolf"));
        mine = await other.Phone.MyNameAsync();
        Assert.Equal((NameBook.None, PrivacyErrorCodes.Closed), (mine.Name, mine.Refused));
    }

    /// <summary>While names are switched off or everything is closed, a child hears that it may have none: so the app shows neither the button nor the rule.</summary>
    [Fact]
    public async Task TheAgeComesFirst()
    {
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), null, DailyServer.AnyTime);
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        using var browser = await server.LoggedInAsync();
        using var child = new PrivacyPlayer(server, await server.NewPlayerAsync());
        using var adult = new PrivacyPlayer(server, await server.NewPlayerAsync());
        foreach (var (player, band) in new[] { (child, AgeBand.Child), (adult, AgeBand.Adult) })
            await ExecuteAsync(server.Database, "INSERT INTO privacy_players (player_id, band) VALUES (@me, @band)", ("me", player.Id), ("band", (short)band));
        foreach (var (what, code) in new[] { ("feature:PlayerNames", SwitchesErrorCodes.Off), ("all:", SwitchesErrorCodes.Maintenance) })
        {
            Assert.Equal(System.Net.HttpStatusCode.Redirect, (await browser.SwitchOffAsync(what, "No names today")).Status);
            Assert.Equal(PrivacyErrorCodes.NotForThisAccount, (await child.Phone.MyNameAsync()).Refused);
            Assert.Equal(code, (await adult.Phone.MyNameAsync()).Refused);
        }
    }

    /// <summary>Put together by the server: nobody opened or joined the room, and each sees who the others are before any round of the job.</summary>
    [Fact]
    public async Task EverywhereTheSameInARoomOfStrangers()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(4);
        foreach (var (one, name) in all.Zip(["Annabell", "Bobinson", "Cidonia"])) await server.Server.NameAsync(one.Player.Account, name);
        await MatchServer.JoinAsync(all);
        await server.LookAsync();
        await server.FightAsync(all);
        await server.UntilAsync(() => all.All(one => one.Player.Room!.Seats.Count(seat => seat.Name != "") == 3), what: "the names");
        foreach (var one in all)
            Assert.Equal(new[] { ("Annabell", all[0].Player.Tag), ("Bobinson", all[1].Player.Tag), ("Cidonia", all[2].Player.Tag), ("", all[3].Player.Tag) }.Order(), one.Player.Room!.Seats.Select(seat => (seat.Name, seat.Tag)).Order());
    }

    /// <summary>The card of an account, for the player who has two.</summary>
    [Fact]
    public async Task OnTheCardOfAnAccount()
    {
        var world = new LinkServer(postgres);
        await world.InitializeAsync();
        try
        {
            var (theirs, subject) = await world.LinkedAsync();
            using var other = theirs;
            using var mine = await world.PlayerAsync();
            await other.Client.NameAsync("Oldname");
            var both = await mine.LookAtBothAsync(subject);
            Assert.Equal(("", "Oldname"), (both.Mine!.Name, both.Other!.Name));
            Assert.Equal(["player_names.name"], await PlacesOfAsync(world.Server.Database, "Oldname"));
        }
        finally
        {
            await world.DisposeAsync();
        }
    }
}
