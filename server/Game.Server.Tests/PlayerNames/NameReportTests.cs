using System.Net;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.PlayerNames;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Tests.Admin;
using Game.Server.Tests.Arena;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Matching;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Rooms;
using Game.Server.Tests.Social;
using Game.Server.Tests.WeeklyRaid;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PlayerNames.NameSteps;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Privacy.PrivacyPlayer;

namespace Game.Server.Tests.PlayerNames;

/// <summary>Ticket T-174: the name of another player can be reported.</summary>
[Collection(ServerTests.Name)]
public sealed class NameReportTests(PostgresFixture postgres)
{
    private const string Rude = "Nastybert";

    // ---- 1. From every place, once

    /// <summary>Friends, guild, room and ranking, each with nothing but what its answer carried. The second one changes nothing.</summary>
    [Fact]
    public async Task OnceEach()
    {
        await using var raid = await RaidServer.StartAsync(postgres);
        var (server, database) = (raid.Rooms, raid.Database);
        var (ann, bob) = (await raid.PlayerAsync(), await raid.PlayerAsync());
        await server.Server.NameAsync(ann.Account, "Annabell");
        await server.Server.NameAsync(bob.Account, "Bobinson");
        using var annPhone = server.Server.Connect(ann.Account.Token);
        using var bobPhone = server.Server.Connect(bob.Account.Token);
        var (annas, bobs) = (annPhone.Service<IFriendService>(), bobPhone.Service<IFriendService>());

        // The room, before anything else leads from one to the other. The own seat is no report.
        await server.RoomAsync("r_rats", ann, bob);
        await server.UntilAsync(() => ann.Room!.Seats.Length == 2 && ann.Room.Seats.All(one => one.Name != ""), what: "both names");
        var seat = ann.Room!.Seats.Single(one => one.Tag == bob.Tag);
        await ItIsReportedAsync(NamePlace.Room, Guid.Empty, seat.Tag, seat.Name);
        await RefusedAsync(NameReportsErrorCodes.Self, () => annPhone.ReportAsync(NamePlace.Room, Guid.Empty, ann.Tag, "Annabell"));

        // The results screen, and then all lists of friends.
        await server.FightAsync(ann, bob);
        await server.ToTheEndAsync(ann, bob);
        var met = ann.Reward!.First.People.Single();
        await ItIsReportedAsync(NamePlace.Friends, met.Id, met.Tag, met.Name);
        var listed = (await annas.GetFriends()).Met.Single();
        await ItIsReportedAsync(NamePlace.Friends, listed.Id, listed.Tag, listed.Name);
        await annas.AskFriend(new() { RequestId = Guid.NewGuid(), MetId = met.Id });
        var sent = (await annas.GetFriends()).Sent.Single();
        await ItIsReportedAsync(NamePlace.Friends, sent.Id, sent.Tag, sent.Name);
        var waiting = (await bobs.GetFriends()).Waiting.Single();
        await bobPhone.ReportAsync(NamePlace.Friends, waiting.Id, waiting.Tag, waiting.Name);
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM name_reports WHERE by_id = @bob AND about_id = @ann", ("bob", bob.Id), ("ann", ann.Id)));
        await bobs.AcceptFriend(new() { RequestId = Guid.NewGuid(), EntryId = waiting.Id });
        var friend = (await annas.GetFriends()).Friends.Single();
        await ItIsReportedAsync(NamePlace.Friends, friend.Id, friend.Tag, friend.Name);

        // The ranking, by a friend and by a stranger. In the next week it is that of the last one.
        await RaidRankingTests.WeekAsync(raid, bob, 700, 1);
        var place = (await raid.RankingAsync(ann)).Top.Single();
        await ItIsReportedAsync(NamePlace.WeeklyRaid, Guid.Empty, place.Tag, place.Name);
        await annas.Unfriend(new() { RequestId = Guid.NewGuid(), EntryId = friend.Id });
        await ItIsReportedAsync(NamePlace.WeeklyRaid, Guid.Empty, place.Tag, place.Name);
        var today = raid.Clock.Now;
        raid.Clock.Now = raid.NextWeek.AddHours(1);
        Assert.Empty((await raid.RankingAsync(ann)).Top);
        var last = (await raid.RankingAsync(ann, lastWeek: true)).Top.Single();
        await ItIsReportedAsync(NamePlace.WeeklyRaid, Guid.Empty, last.Tag, last.Name);
        raid.Clock.Now = today;

        // The guild: who asks, who is invited, who is in it.
        await ExecuteAsync(database, "UPDATE players SET rank = 19 WHERE id = ANY(@both)", ("both", new[] { ann.Id, bob.Id }));
        await server.GuildAsync(ann);
        await ExecuteAsync(database, "UPDATE guilds SET open = false");
        var guilds = annPhone.Service<IGuildService>();
        var guild = (await guilds.GetGuild()).Guild!.Info;
        await bobPhone.Service<IGuildService>().JoinGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, Mark = guild.Mark });
        var asking = (await guilds.GetGuild()).Guild!.Asking.Single();
        await ItIsReportedAsync(NamePlace.Guild, asking.Id, asking.Tag, asking.Name);
        await NotFoundAsync(bobPhone, NamePlace.Guild, asking.Id, ann.Tag, "Annabell");
        await ExecuteAsync(database, "DELETE FROM guild_requests");
        await NotFoundAsync(annPhone, NamePlace.Guild, asking.Id, asking.Tag, asking.Name);
        await ExecuteAsync(database, "INSERT INTO guild_invites (guild_id, to_id, by_id, invited_at, hidden, dead) VALUES (@guild, @to, @by, now(), false, false)", ("guild", guild.Id), ("to", bob.Id), ("by", ann.Id));
        var invited = (await guilds.GetGuild()).Guild!.Invited.Single();
        await ItIsReportedAsync(NamePlace.Guild, invited.Id, invited.Tag, invited.Name);
        await ExecuteAsync(database, "UPDATE guild_invites SET code = 'ABC'"); // by code the page shows nobody
        await NotFoundAsync(annPhone, NamePlace.Guild, invited.Id, invited.Tag, invited.Name);
        await ExecuteAsync(database, "DELETE FROM guild_invites; UPDATE guilds SET open = true");
        guild = (await guilds.GetGuild()).Guild!.Info;
        await bobPhone.Service<IGuildService>().JoinGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, Mark = guild.Mark });
        var member = (await guilds.GetGuild()).Guild!.Members.Single(one => !one.IsMe);
        await ItIsReportedAsync(NamePlace.Guild, member.Id, member.Tag, member.Name);
        var myself = (await guilds.GetGuild()).Guild!.Members.Single(one => one.IsMe);
        await RefusedAsync(NameReportsErrorCodes.Self, () => annPhone.ReportAsync(NamePlace.Guild, myself.Id, myself.Tag, myself.Name));

        // Somebody who was blocked is still in that list, and so can be reported.
        var blocked = await ScalarAsync<Guid>(database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now()) RETURNING id", ("who", ann.Id), ("whom", bob.Id));
        await ItIsReportedAsync(NamePlace.Friends, blocked, bob.Tag, "Bobinson");

        // The guild keeps nobody out who is one of it: not for somebody else, though.
        var cid = await raid.PlayerAsync(connected: false);
        using var cidPhone = server.Server.Connect(cid.Account.Token);
        foreach (var (from, id) in new[] { (NamePlace.Guild, member.Id), (NamePlace.Friends, blocked), (NamePlace.Room, Guid.Empty) }) await NotFoundAsync(cidPhone, from, id, bob.Tag, "Bobinson");
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM name_reports WHERE by_id = @me", ("me", cid.Id)));

        async Task ItIsReportedAsync(NamePlace from, Guid id, int tag, string name)
        {
            Assert.Equal((bob.Tag, "Bobinson"), (tag, name));
            await ExecuteAsync(database, "DELETE FROM name_reports WHERE by_id = @me", ("me", ann.Id));
            for (var i = 0; i < 2; i++) Assert.True((await annPhone.ReportAsync(from, id, tag, name)).Done);
            Assert.Equal($"Bobinson {(int)from} open", await ScalarAsync<string>(database,
                "SELECT string_agg(concat_ws(' ', name, place, coalesce(result, 'open')), ' / ') FROM name_reports WHERE by_id = @me AND about_id = @bob", ("me", ann.Id), ("bob", bob.Id)));
        }
    }

    /// <summary>The opponents in the Arena: the line in the list, and the fight. Whoever is shown there without a name cannot be found by it either.</summary>
    [Fact]
    public async Task OnceEachInTheArena()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        arena.Server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        using var me = await arena.NewAsync();
        using var rival = await arena.NewAsync();
        foreach (var one in new[] { me, rival }) await BandAsync(arena.Database, one.Id, AgeBand.Adult);
        await rival.Client.NameAsync("Rivalina");
        await me.OfferAsync(rival);
        var line = (await me.OpenAsync()).Now.Opponents.Single();
        for (var i = 0; i < 2; i++) Assert.True((await me.Client.ReportAsync(NamePlace.Arena, line.Id, line.Tag, line.Name)).Done);
        Assert.Equal(1L, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM name_reports"));
        await NotFoundAsync(rival.Client, NamePlace.Arena, line.Id, line.Tag, line.Name); // the line of somebody else

        await ExecuteAsync(arena.Database, "DELETE FROM name_reports");
        var fight = await me.StartAsync(line.Id);
        await me.Client.ReportAsync(NamePlace.Arena, fight.Token, fight.Against.Tag, fight.Against.Name);
        Assert.Equal(1L, await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM name_reports"));

        foreach (var child in new[] { me, rival })
        {
            await BandAsync(arena.Database, child.Id, AgeBand.Child);
            await NotFoundAsync(me.Client, NamePlace.Arena, fight.Token, line.Tag, line.Name);
            await BandAsync(arena.Database, child.Id, AgeBand.Adult);
        }
        await ExecuteAsync(arena.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", rival.Id), ("whom", me.Id));
        await NotFoundAsync(me.Client, NamePlace.Arena, fight.Token, line.Tag, line.Name);
    }

    /// <summary>The owner of a borrowed unit, of whom the room knows only the number and the name.</summary>
    [Fact]
    public async Task OnceEachWithABorrowedUnit()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(2);
        var (owner, me) = (all[0].Player, all[1].Player);
        await LiveMatchTests.LendAsync(server, all[0]);
        await server.Server.NameAsync(owner.Account, "Wolf 7");
        using var phone = server.Server.Connect(me.Account.Token);
        await NotFoundAsync(phone, NamePlace.Room, Guid.Empty, owner.Tag, "Wolf 7");
        await server.AloneAsync(all[1]);
        var borrowed = me.Fight!.Borrowed.Single();
        await phone.ReportAsync(NamePlace.Room, Guid.Empty, borrowed.Tag, borrowed.Name);
        Assert.Equal(owner.Id, await ScalarAsync<Guid>(server.Server.Database, "SELECT about_id FROM name_reports"));
    }

    /// <summary>Another name is another report, and the one before keeps the words of then.</summary>
    [Fact]
    public async Task AChangedNameCanBeReportedAnew()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert) = (await world.PlayerAsync(), await world.PlayerAsync(Rude));
        await world.ReportAsync(ann, bert, Rude);
        await bert.Phone.NameAsync("Worsebert");
        await world.ReportAsync(ann, bert, "Worsebert");
        Assert.Equal([Rude, "Worsebert"], await ScalarAsync<string[]>(world.Database, "SELECT array_agg(name ORDER BY number) FROM name_reports"));
    }

    /// <summary>Tapped on two phones, and sent again by a bad network: one row. The repeat of a request is not a second one.</summary>
    [Fact]
    public async Task ManyTapsAtOneMoment()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert) = (await world.PlayerAsync(), await world.PlayerAsync(Rude));
        var met = await world.MeetAsync(ann, bert);
        await Task.WhenAll(Enumerable.Range(0, 8).Select(async _ => await ann.Phone.ReportAsync(NamePlace.Friends, met, TagOf(bert.Id), Rude)));
        var request = Request(NamePlace.Friends, met, TagOf(bert.Id), Rude);
        for (var i = 0; i < 2; i++) await ann.Phone.Service<INameReportService>().ReportName(request);
        Assert.Equal(1L, await world.CountAsync("true"));
    }

    /// <summary>The player takes a harmless name at the very moment in which somebody reports the bad one: nobody is reported for a name that nobody saw.</summary>
    [Fact]
    public async Task ANewNameAtTheSameMoment()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert) = (await world.PlayerAsync(), await world.PlayerAsync(Rude));
        var met = await world.MeetAsync(ann, bert);
        Task report;
        await using (var connection = new Npgsql.NpgsqlConnection(world.Database))
        {
            await connection.OpenAsync();
            await using var change = await connection.BeginTransactionAsync();
            foreach (var sql in new[] { "SELECT FROM players WHERE id = @me FOR NO KEY UPDATE", "UPDATE player_names SET name = 'Kindbert', key = 'klndbert', mark = gen_random_uuid() WHERE player_id = @me" })
            {
                await using var run = new Npgsql.NpgsqlCommand(sql, connection, change);
                run.Parameters.AddWithValue("me", bert.Id);
                await run.ExecuteNonQueryAsync();
            }
            report = ann.Phone.ReportAsync(NamePlace.Friends, met, TagOf(bert.Id), Rude);
            await AdminSteps.UntilAsync("the report waits", async () => report.IsCompleted || await ScalarAsync<bool>(world.Database,
                "SELECT EXISTS (SELECT FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock')"));
            Assert.False(report.IsCompleted, "the report did not wait for the change of the other player");
            await change.CommitAsync();
        }
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => report);
        Assert.Equal(0L, await world.CountAsync("true"));
    }

    // ---- 2. A limit, and silence

    /// <summary>Nothing says who reported: not an answer, not a log, not the file of the one who was reported. The next day there can be more.</summary>
    [Fact]
    public async Task LimitAndSilence()
    {
        await using var world = await World.StartAsync(postgres);
        var ann = await world.PlayerAsync("Annabell");
        var berts = new List<PrivacyPlayer>();
        for (var i = 0; i < 12; i++) berts.Add(await world.PlayerAsync("Bert " + (char)('A' + i)));
        foreach (var (bert, i) in berts.Take(10).Select((bert, i) => (bert, i)))
        {
            await world.ReportAsync(ann, bert, "Bert " + (char)('A' + i));
            await world.ReportAsync(ann, bert, "Bert " + (char)('A' + i)); // costs nothing
        }
        await RefusedAsync(NameReportsErrorCodes.TooMany, () => world.ReportAsync(ann, berts[10], "Bert K"));
        await world.ReportAsync(ann, berts[0], "Bert A"); // the same once more is no new one, also now
        Assert.Equal(10L, await world.CountAsync("true"));
        world.Clock.Now = PrivacySamples.Now.AddDays(1).AddSeconds(-1);
        await RefusedAsync(NameReportsErrorCodes.TooMany, () => world.ReportAsync(ann, berts[10], "Bert K"));
        world.Clock.Now = PrivacySamples.Now.AddDays(1);

        // Two at one moment and place for one: only one of them comes in.
        await ExecuteAsync(world.Database, "UPDATE name_reports SET reported_at = @now WHERE number > 1", ("now", world.Clock.Now.Value));
        var both = await Task.WhenAll(TryAsync(berts[10], "Bert K"), TryAsync(berts[11], "Bert L"));
        Assert.Equal([false, true], both.Order());

        // The stored answer has neither the name nor the player.
        Assert.Equal(["name_reports.name", "player_names.name"], await PlacesOfAsync(world.Database, "Bert A"));

        // Bert A looks everywhere. There is nothing, and support said nothing either.
        var file = await berts[0].ExportAsync();
        foreach (var trace in new[] { ann.Id.ToString(), "Annabell" }) Assert.DoesNotContain(trace, file, StringComparison.OrdinalIgnoreCase);
        Assert.Empty(JObject.Parse(file)["parts"]!.Single(one => (string)one["name"]! == "name_reports")["entries"]!);
        Assert.Equal(0L, await ScalarAsync<long>(world.Database, "SELECT count(*) FROM mail WHERE player_id = @me", ("me", berts[0].Id)));
        Assert.DoesNotContain(world.Log.Lines, line => line.Contains(ann.Id.ToString(), StringComparison.Ordinal) || line.Contains("Bert A", StringComparison.Ordinal));

        async Task<bool> TryAsync(PrivacyPlayer bert, string name)
        {
            try
            {
                await world.ReportAsync(ann, bert, name);
                return true;
            }
            catch (RpcException refused) when (refused.Status.Detail == NameReportsErrorCodes.TooMany)
            {
                return false;
            }
        }
    }

    /// <summary>Whatever the reason is, the answer is one and the same: nobody learns by it who is a child, who goes, who has another name, or who is there at all.</summary>
    [Fact]
    public async Task OneAnswerForEveryReason()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert, other) = (await world.PlayerAsync(), await world.PlayerAsync(Rude), await world.PlayerAsync());
        var (met, tag) = (await world.MeetAsync(ann, bert), TagOf(bert.Id));
        await NotFoundAsync(ann.Phone, NamePlace.Friends, Guid.NewGuid(), tag, Rude);
        await NotFoundAsync(ann.Phone, NamePlace.Friends, met, tag, "Bert");
        await NotFoundAsync(ann.Phone, NamePlace.Friends, met, tag, Rude.ToUpperInvariant());
        await NotFoundAsync(ann.Phone, NamePlace.Friends, met, tag, new string('x', 50_000));
        await NotFoundAsync(ann.Phone, NamePlace.Friends, met, tag ^ 1, Rude);
        await NotFoundAsync(other.Phone, NamePlace.Friends, met, tag, Rude); // the entry of somebody else
        foreach (var from in new[] { NamePlace.Guild, NamePlace.Room, NamePlace.Arena, NamePlace.WeeklyRaid }) await NotFoundAsync(ann.Phone, from, met, tag, Rude);

        await BandAsync(world.Database, bert.Id, AgeBand.Child);
        await NotFoundAsync(ann.Phone, NamePlace.Friends, met, tag, Rude);
        await BandAsync(world.Database, bert.Id, AgeBand.Adult);
        await bert.DeleteAsync(DeletionChoice.AfterWait);
        await NotFoundAsync(ann.Phone, NamePlace.Friends, met, tag, Rude);
        Assert.Equal(0L, await world.CountAsync("true"));

        // What is wrong with the request itself needs no look at anybody. Without a name there is nothing to report.
        await RefusedAsync(NameReportsErrorCodes.NoName, () => ann.Phone.ReportAsync(NamePlace.Friends, met, tag, ""));
        await RefusedAsync(NameReportsErrorCodes.NoName, () => ann.Phone.ReportAsync(NamePlace.Friends, Guid.NewGuid(), 0, null!));
        foreach (var from in new[] { NamePlace.None, (NamePlace)7, (NamePlace)(-1) }) await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => ann.Phone.ReportAsync(from, met, tag, Rude));
    }

    /// <summary>An entry that a list does not show any more, or never showed to this player, leads to nobody, although the row and the name are there.</summary>
    [Fact]
    public async Task OnlyWhatTheListsShow()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var database = server.Server.Database;
        var (ann, bob, cid) = (await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false));
        foreach (var (player, name) in new[] { (ann, "Annabell"), (bob, "Bobinson"), (cid, "Cidonia") }) await server.Server.NameAsync(player.Account, name);
        using var annPhone = server.Server.Connect(ann.Account.Token);
        using var bobPhone = server.Server.Connect(bob.Account.Token);
        using var cidPhone = server.Server.Connect(cid.Account.Token);
        var (annas, bobs) = (annPhone.Service<IFriendService>(), bobPhone.Service<IFriendService>());

        // Asked by code: no name in the list, for it would tell whose the code is.
        var code = (await bobs.SayHere(new() { RequestId = Guid.NewGuid() })).Code;
        var sent = (await annas.AskFriend(new() { RequestId = Guid.NewGuid(), Code = code })).Sent!;
        await NotFoundAsync(annPhone, NamePlace.Friends, sent.Id, bob.Tag, "Bobinson");
        // The other side sees who asks, until that was declined.
        var waiting = (await bobs.GetFriends()).Waiting.Single();
        await bobPhone.ReportAsync(NamePlace.Friends, waiting.Id, waiting.Tag, waiting.Name);
        await bobs.DeclineFriend(new() { RequestId = Guid.NewGuid(), EntryId = waiting.Id });
        await NotFoundAsync(bobPhone, NamePlace.Friends, waiting.Id, waiting.Tag, waiting.Name);

        // A friend for whom friends are closed by now is not in the list, and neither is anybody while they are closed for the player.
        var friend = await ScalarAsync<Guid>(database, "DELETE FROM friend_requests; INSERT INTO friendships (low, high, since) VALUES (least(@one, @two), greatest(@one, @two), now()) RETURNING id", ("one", ann.Id), ("two", bob.Id));
        var blocked = await ScalarAsync<Guid>(database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@one, @two, now()) RETURNING id", ("one", ann.Id), ("two", cid.Id));
        await annPhone.ReportAsync(NamePlace.Friends, friend, bob.Tag, "Bobinson");
        await WhileAsync(bob, async () =>
        {
            Assert.Empty((await annas.GetFriends()).Friends);
            await NotFoundAsync(annPhone, NamePlace.Friends, friend, bob.Tag, "Bobinson");
        });
        await WhileAsync(ann, () => NotFoundAsync(annPhone, NamePlace.Friends, blocked, cid.Tag, "Cidonia"));
        await annPhone.ReportAsync(NamePlace.Friends, blocked, cid.Tag, "Cidonia");

        // Who asks to come into the guild is shown to those who may let them in, and to no plain member.
        await server.GuildAsync(ann, bob);
        await ExecuteAsync(database, "UPDATE players SET rank = 19 WHERE id = @me; UPDATE guilds SET open = false", ("me", cid.Id));
        var guild = (await annPhone.Service<IGuildService>().GetGuild()).Guild!;
        await cidPhone.Service<IGuildService>().JoinGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Info.Id, Mark = guild.Info.Mark });
        var asking = (await annPhone.Service<IGuildService>().GetGuild()).Guild!.Asking.Single();
        Assert.Empty((await bobPhone.Service<IGuildService>().GetGuild()).Guild!.Asking);
        await NotFoundAsync(bobPhone, NamePlace.Guild, asking.Id, asking.Tag, asking.Name);
        await annPhone.ReportAsync(NamePlace.Guild, asking.Id, asking.Tag, asking.Name);
        await WhileAsync(cid, async () =>
        {
            Assert.Empty((await annPhone.Service<IGuildService>().GetGuild()).Guild!.Asking);
            await NotFoundAsync(annPhone, NamePlace.Guild, asking.Id, asking.Tag, asking.Name);
        });
        var other = await server.PlayerAsync(connected: false);
        await server.GuildAsync(other);
        await ExecuteAsync(database, "INSERT INTO guild_members (player_id, guild_id, entry_id, joined_at) SELECT @me, guild_id, gen_random_uuid(), now() FROM guild_members WHERE player_id = @other ON CONFLICT (player_id) DO UPDATE SET guild_id = excluded.guild_id, entry_id = excluded.entry_id, joined_at = excluded.joined_at",
            ("me", cid.Id), ("other", other.Id));
        Assert.Empty((await annPhone.Service<IGuildService>().GetGuild()).Guild!.Asking);
        await NotFoundAsync(annPhone, NamePlace.Guild, asking.Id, asking.Tag, asking.Name);

        // Asked, and was in another guild until a moment ago: the page hides that until the wait is over.
        await ExecuteAsync(database, "DELETE FROM guild_members WHERE player_id = @me; DELETE FROM guild_requests; INSERT INTO guild_requests (id, guild_id, player_id, asked_at, hidden, taken) VALUES (@id, @guild, @me, now(), false, false)",
            ("me", cid.Id), ("id", asking.Id), ("guild", guild.Info.Id));
        await ItIsShownAsync(true, "SELECT 1", asking.Id, page => page.Asking.Select(one => one.Id));
        await ItIsShownAsync(false, "INSERT INTO guild_members (player_id, left_at) VALUES (@cid, now())", asking.Id, page => page.Asking.Select(one => one.Id));
        await ItIsShownAsync(true, "UPDATE guild_members SET left_at = now() - interval '30 days' WHERE player_id = @cid", asking.Id, page => page.Asking.Select(one => one.Id));
        // Declined, or taken back.
        await ItIsShownAsync(false, "UPDATE guild_requests SET hidden = true", asking.Id, page => page.Asking.Select(one => one.Id));
        await ItIsShownAsync(false, "UPDATE guild_requests SET hidden = false, taken = true", asking.Id, page => page.Asking.Select(one => one.Id));

        // Invited: the guild sees it also when the player does not (it must not notice), and no plain member does. Until it runs out.
        var invitation = await ScalarAsync<Guid>(database, "DELETE FROM guild_requests; INSERT INTO guild_invites (guild_id, to_id, by_id, invited_at, hidden, dead) VALUES (@guild, @to, @by, now(), false, false) RETURNING id",
            ("guild", guild.Info.Id), ("to", cid.Id), ("by", ann.Id));
        await ItIsShownAsync(true, "SELECT 1", invitation, page => page.Invited.Select(one => one.Id));
        Assert.Empty((await bobPhone.Service<IGuildService>().GetGuild()).Guild!.Invited);
        await NotFoundAsync(bobPhone, NamePlace.Guild, invitation, cid.Tag, "Cidonia");
        await ItIsShownAsync(true, "UPDATE guild_invites SET hidden = true", invitation, page => page.Invited.Select(one => one.Id));
        await ItIsShownAsync(false, "UPDATE guild_invites SET invited_at = now() - interval '60 days'", invitation, page => page.Invited.Select(one => one.Id));

        // Whatever the page of the leader shows can be reported, and nothing else.
        async Task ItIsShownAsync(bool isShown, string change, Guid entry, Func<GuildPage, IEnumerable<Guid>> list)
        {
            await ExecuteAsync(database, change, ("cid", cid.Id));
            Assert.Equal(isShown, list((await annPhone.Service<IGuildService>().GetGuild()).Guild!).Contains(entry));
            if (isShown) await annPhone.ReportAsync(NamePlace.Guild, entry, cid.Tag, "Cidonia");
            else await NotFoundAsync(annPhone, NamePlace.Guild, entry, cid.Tag, "Cidonia");
        }

        // Somebody who can be in no guild any more is not on the page, and sees none.
        var member = guild.Members.Single(one => !one.IsMe);
        await annPhone.ReportAsync(NamePlace.Guild, member.Id, member.Tag, member.Name);
        foreach (var one in new[] { bob, ann }) await WhileAsync(one, () => NotFoundAsync(annPhone, NamePlace.Guild, member.Id, member.Tag, member.Name));

        // Too young for friends and guilds, but not for a name.
        static async Task WhileAsync(RoomPlayer player, Func<Task> look)
        {
            TestPeople.Set(player.Id, new(new(AgeBand.Child), RegionState.None, DeletionState.None), "2-3");
            await look();
            TestPeople.Set(player.Id, new(new(AgeBand.Adult), RegionState.None, DeletionState.None), "2-3");
        }
    }

    /// <summary>In the ranking somebody can stand without a number. Whoever knows it from elsewhere does not learn by a report who that is.</summary>
    [Fact]
    public async Task WhoIsHiddenInTheRankingStaysHidden()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var (me, child, blocked) = (await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false), await server.PlayerAsync(connected: false));
        foreach (var (player, name) in new[] { (child, "Child"), (blocked, "Blocked") })
        {
            await server.Rooms.Server.NameAsync(player.Account, name);
            await RaidRankingTests.WeekAsync(server, player, 100, 1);
        }
        await ExecuteAsync(server.Database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@who, @whom, now())", ("who", blocked.Id), ("whom", me.Id));
        await server.Rooms.AgeAsync(child.Id, AgeBand.Child);
        using var phone = server.Rooms.Server.Connect(me.Account.Token);
        await NotFoundAsync(phone, NamePlace.WeeklyRaid, Guid.Empty, child.Tag, "Child");
        await NotFoundAsync(phone, NamePlace.WeeklyRaid, Guid.Empty, blocked.Tag, "Blocked");
        await ExecuteAsync(server.Database, "DELETE FROM friend_blocks");
        await phone.ReportAsync(NamePlace.WeeklyRaid, Guid.Empty, blocked.Tag, "Blocked");
    }

    /// <summary>There are two rankings, by wins and by damage. Whoever stands in one of them alone is found too.</summary>
    [Fact]
    public async Task BothRankingsAreSearched()
    {
        await using var server = await RaidServer.StartAsync(postgres);
        var me = await server.PlayerAsync(connected: false);
        using var phone = server.Rooms.Server.Connect(me.Account.Token);
        foreach (var (name, damage, wins, by) in new[] { ("Strongbert", 700L, 0, WeeklyRaidRankingBy.Damage), ("Winbert", 0L, 1, WeeklyRaidRankingBy.Wins) })
        {
            var player = await server.PlayerAsync(connected: false);
            await server.Rooms.Server.NameAsync(player.Account, name);
            await RaidRankingTests.WeekAsync(server, player, damage, wins);
            foreach (var ranking in Enum.GetValues<WeeklyRaidRankingBy>())
                Assert.Equal(ranking == by, (await phone.Service<IWeeklyRaidService>().GetWeeklyRaidRanking(new() { By = ranking })).Top.Any(one => one.Name == name));
            await phone.ReportAsync(NamePlace.WeeklyRaid, Guid.Empty, player.Tag, name);
        }
    }

    /// <summary>A child reports like everybody else, and so does somebody who has not said the age. Also while names are switched off and during maintenance.</summary>
    [Fact]
    public async Task ChildrenMayReportAndNothingClosesIt()
    {
        await using var world = await World.StartAsync(postgres);
        var bert = await world.PlayerAsync(Rude);
        Assert.Equal(HttpStatusCode.Redirect, (await world.Browser.SwitchOffAsync("feature:PlayerNames", "No names today")).Status);
        foreach (var band in new AgeBand?[] { null, AgeBand.Child, AgeBand.YoungTeen }) await world.ReportAsync(await world.PlayerAsync(band: band), bert, Rude);
        Assert.Equal(HttpStatusCode.Redirect, (await world.Browser.SwitchOffAsync("all:", "Closed")).Status);
        await world.ReportAsync(await world.PlayerAsync(), bert, Rude);
        Assert.Equal(4L, await world.CountAsync("done_at IS NULL"));
        Assert.Equal(Rude, (await bert.Phone.MyNameAsync()).Name); // however many: nothing happens by itself
    }

    // ---- 3. The desk

    /// <summary>What the most players reported comes first. Taking it away or leaving it ends all reports about that name, and both stand in the log.</summary>
    [Fact]
    public async Task TheDesk()
    {
        await using var world = await World.StartAsync(postgres);
        var (one, two, three) = (await world.PlayerAsync(), await world.PlayerAsync(), await world.PlayerAsync());
        var (fine, rude, changed) = (await world.PlayerAsync("Finebert"), await world.PlayerAsync(Rude), await world.PlayerAsync("Oldbert"));
        Assert.Contains("No open report", await world.DeskAsync());
        foreach (var by in new[] { one, two }) await world.ReportAsync(by, changed, "Oldbert");
        await world.ReportAsync(one, fine, "Finebert");
        foreach (var by in new[] { one, two, three }) await world.ReportAsync(by, rude, Rude);
        await changed.Phone.NameAsync("Newbert");

        var page = await world.DeskAsync();
        Assert.Equal([Rude, "Oldbert", "Finebert"], new[] { Rude, "Oldbert", "Finebert" }.OrderBy(name => page.IndexOf($"<td>{name}</td>", StringComparison.Ordinal)));
        Assert.Equal([(Rude, "3"), ("Oldbert", "2"), ("Finebert", "1")], Rows(page).Select(row => (row[1], row[4])));
        Assert.Contains("friends", Rows(page)[0][3]);
        foreach (var by in new[] { one, two, three }) Assert.DoesNotContain(by.Id.ToString(), page);

        // Another name by now: that is said, and no button would take the new one away.
        Assert.Contains("another one by now", Form(page, "Oldbert"));
        Assert.DoesNotContain("Take it away", Form(page, "Oldbert"));
        Assert.Equal(HttpStatusCode.Conflict, (await world.TakeAsync(changed, await world.MarkAsync("Oldbert"), await world.FirstAsync("Oldbert"))).Status);
        Assert.Equal("Newbert", (await changed.Phone.MyNameAsync()).Name);

        // The two buttons, with just what the page put into them.
        var line = await world.Server.LogEndAsync();
        Assert.Equal(HttpStatusCode.Redirect, (await world.PressAsync(Rude, "reset")).Status);
        Assert.Equal(HttpStatusCode.Redirect, (await world.PressAsync("Finebert", "close")).Status);
        Assert.Equal(HttpStatusCode.Redirect, (await world.PressAsync("Oldbert", "close")).Status);
        Assert.Equal((NameBook.None, "Finebert", "Newbert"), ((await rude.Phone.MyNameAsync()).Name, (await fine.Phone.MyNameAsync()).Name, (await changed.Phone.MyNameAsync()).Name));
        Assert.Contains("No open report", await world.DeskAsync());
        Assert.Equal("Finebert fine, Nastybert taken, Oldbert changed", await ScalarAsync<string>(world.Database, "SELECT string_agg(DISTINCT name || ' ' || result, ', ' ORDER BY name || ' ' || result) FROM name_reports"));
        Assert.Equal(["name.reset true", "name.close true", "name.close true"], await world.Server.LogAsync(line));

        // Whoever was reported finds nothing of the others in the log either, which is in the file of the player.
        foreach (var by in new[] { one, two, three })
            Assert.Equal(0L, await ScalarAsync<long>(world.Database, "SELECT count(*) FROM admin_log l WHERE strpos(l::text, @id) > 0", ("id", by.Id.ToString())));
        Assert.Equal(0L, await ScalarAsync<long>(world.Database, "SELECT count(*) FROM admin_log l WHERE l::text ~ 'Nasty|Fine|Oldb'"));

        // The page of a player has who it was, and how it ended.
        var about = (await world.Browser.FindAsync(rude.Id.ToString())).Text;
        foreach (var by in new[] { one, two, three }) Assert.Contains(by.Id.ToString(), about);
        Assert.Contains("the name was taken away", about);
        Assert.Contains(fine.Id.ToString(), (await world.Browser.FindAsync(one.Id.ToString())).Text);
    }

    /// <summary>
    /// A crowd reports 101 harmless names, two players each, and one player a bad one. It was reported last, and is still on the page as soon as
    /// it has waited the longest of those that do not fit. The page says how many there are.
    /// </summary>
    [Fact]
    public async Task NothingIsPushedAway()
    {
        await using var world = await World.StartAsync(postgres);
        var (one, two, bert) = (await world.PlayerAsync(), await world.PlayerAsync(), await world.PlayerAsync(Rude));
        // Reported long ago by one, and then come the harmless ones, each of them newer and louder.
        await world.ReportAsync(one, bert, Rude);
        await world.CrowdAsync(101, one, two);
        var page = await world.DeskAsync();
        var rows = Rows(page);
        Assert.Equal(100, rows.Length);
        Assert.Equal((Rude, "1"), (rows[50][1], rows[50][4]));
        Assert.All(rows.Take(50), row => Assert.Equal("2", row[4]));
        Assert.Equal(100, rows.Select(row => row[1]).Distinct().Count());
        Assert.Contains("1 to 100 of 102 names", page);
        // The oldest of the crowd are behind it, in turn, and none stands there twice.
        Assert.Equal(Enumerable.Range(1, 50).Select(i => $"Kind {i}"), rows.Take(50).Select(row => row[1]));
        Assert.Equal(Enumerable.Range(51, 49).Select(i => $"Kind {i}"), rows.Skip(51).Select(row => row[1]));

        // One that is loud stays at the front, however new it is. With room for all the most reported come first again, and nothing is said of others.
        await ExecuteAsync(world.Database, "UPDATE name_reports SET reported_at = now() + interval '1 day' WHERE about_id = @me", ("me", bert.Id));
        foreach (var by in new[] { await world.PlayerAsync(), await world.PlayerAsync() }) await world.ReportAsync(by, bert, Rude);
        Assert.Equal((Rude, "3"), (Rows(await world.DeskAsync())[0][1], Rows(await world.DeskAsync())[0][4]));
        await ExecuteAsync(world.Database, "DELETE FROM name_reports WHERE name IN ('Kind 1', 'Kind 2') OR name = 'Kind 3' AND by_id = @two", ("two", two.Id));
        page = await world.DeskAsync();
        Assert.Equal(100, Rows(page).Length);
        Assert.Equal(("Kind 3", "1"), (Rows(page)[99][1], Rows(page)[99][4])); // the oldest, and reported least
        Assert.DoesNotContain("of 100 names", page);
        Assert.DoesNotContain("There may be more", page);
    }

    /// <summary>
    /// 100 names that two players reported are open, and the bad one came last, from one player: the worst place there is. It is on the next
    /// page, the first one says so, and its button works there. All pages together have each name once.
    /// </summary>
    [Fact]
    public async Task NothingIsPushedOffThePage()
    {
        await using var world = await World.StartAsync(postgres);
        var (one, two, victim, bert) = (await world.PlayerAsync(), await world.PlayerAsync(), await world.PlayerAsync(), await world.PlayerAsync(Rude));
        await world.CrowdAsync(100, one, two);
        world.Clock.Now = PrivacySamples.Now.AddMinutes(101);
        await world.ReportAsync(victim, bert, Rude);
        world.Clock.Now = PrivacySamples.Now; // support is still logged in

        var first = await world.DeskAsync();
        Assert.Equal(100, Rows(first).Length);
        Assert.DoesNotContain(Rude, first);
        Assert.Contains("1 to 100 of 101 names", first);
        Assert.DoesNotContain("Before these", first);
        var next = Links(first).Single();
        var second = await world.DeskAsync(next);
        Assert.Equal((Rude, "1"), (Rows(second).Single()[1], Rows(second).Single()[4]));
        Assert.Contains("101 to 101 of 101 names", second);
        Assert.DoesNotContain("After these", second);
        Assert.Equal(["/Names?kind=Players&from=0"], Links(second));

        // With more pages than two: each name once, and the page of players turns alone.
        await world.CrowdAsync(150, one);
        List<string> seen = [];
        for (var from = 0; from < 251; from += 100) seen.AddRange(Rows(await world.DeskAsync($"/Names?kind=Players&from={from}")).Select(row => row[5]));
        Assert.Equal((251, 251), (seen.Count, seen.Distinct().Count()));
        Assert.Contains("1 to 100 of 251 names", await world.DeskAsync("/Names?kind=Guilds&from=100"));
        // What nobody can have been sent to: the last page there is, or the first.
        Assert.Contains("201 to 251 of 251 names", await world.DeskAsync("/Names?kind=Players&from=2147483600"));
        Assert.Contains("1 to 100 of 251 names", await world.DeskAsync("/Names?kind=Players&from=-100"));
        Assert.Contains("101 to 200 of 251 names", await world.DeskAsync("/Names?kind=Players&from=199"));

        Assert.Equal(["/Names?kind=Players&from=0", "/Names?kind=Players&from=200"], Links(await world.DeskAsync("/Names?kind=Players&from=100")));
        Assert.Equal(["/Names?kind=Players&from=100"], Links(await world.DeskAsync("/Names?kind=Players&from=200")));

        // After a button support is on the same page of the list, also when somebody else was faster.
        var third = await world.DeskAsync("/Names?kind=Players&from=200");
        var closed = await world.PressAsync(Rows(third)[^1][1], "close", "/Names?kind=Players&from=200");
        Assert.Equal((HttpStatusCode.Redirect, "/Names?kind=Players&from=200"), (closed.Status, closed.Location));
        Assert.Contains("201 to 250 of 250 names", await world.DeskAsync(closed.Location!));
        var late = await world.Browser.PostAsync("/Names", "/Names?handler=close&from=200", ("kind", "Players"), ("report", Guid.NewGuid().ToString()));
        Assert.Equal(HttpStatusCode.Conflict, late.Status);
        Assert.Contains("201 to 250 of 250 names", late.Text);

        // The button on a later page does its work. When the page is empty after that, the one before it comes.
        await ExecuteAsync(world.Database, "DELETE FROM name_reports WHERE name LIKE 'Kind %' AND about_id NOT IN (SELECT about_id FROM name_reports WHERE by_id = @two)", ("two", two.Id));
        Assert.Equal(HttpStatusCode.Redirect, (await world.PressAsync(Rude, "reset", next)).Status);
        Assert.Equal(NameBook.None, (await bert.Phone.MyNameAsync()).Name);
        var left = await world.DeskAsync(next);
        Assert.Equal(100, Rows(left).Length);
        Assert.DoesNotContain("These are", left);
        Assert.Empty(Links(left));
        Assert.Equal("/Names", (await world.PressAsync("Kind 1", "close")).Location);

        static string[] Links(string page) => [.. page.Split("<a href=\"").Skip(1).Select(link => link.Split('"')[0].Replace("&amp;", "&", StringComparison.Ordinal))];
    }

    /// <summary>Taken away, found fine, or another name by then. Fine and wrong comes back to the desk with all its reports, and only that.</summary>
    [Fact]
    public async Task ThreeWaysToClose()
    {
        await using var world = await World.StartAsync(postgres);
        var (one, two, three) = (await world.PlayerAsync(), await world.PlayerAsync(), await world.PlayerAsync());
        var (rude, mistake, changed) = (await world.PlayerAsync(Rude), await world.PlayerAsync("Badbert"), await world.PlayerAsync("Oldbert"));
        foreach (var by in new[] { one, two }) await world.ReportAsync(by, mistake, "Badbert");
        await world.ReportAsync(one, rude, Rude);
        await world.ReportAsync(one, changed, "Oldbert");
        await changed.Phone.NameAsync("Newbert");
        await world.ReportAsync(one, changed, "Newbert");
        Assert.DoesNotContain("Found fine", await world.DeskAsync());

        // The one about the old name is closed, and that about the new one waits on: it is another name.
        var line = await world.Server.LogEndAsync();
        await world.PressAsync(Rude, "reset");
        await world.PressAsync("Badbert", "close");
        await world.PressAsync("Oldbert", "close");
        Assert.Equal("Badbert fine, Nastybert taken, Newbert open, Oldbert changed", await ResultsAsync());
        var badbert = await world.FirstAsync("Badbert");
        Assert.Equal([rude.Id, badbert, await world.FirstAsync("Oldbert")], await ScalarAsync<Guid[]>(world.Database, "SELECT array_agg(about ORDER BY id) FROM admin_log WHERE id > @line", ("line", line)));
        Assert.Contains("closed: it was another name by then", (await world.Browser.FindAsync(changed.Id.ToString())).Text);

        // Of those only the one that was found fine can come back. Who reports it meanwhile is counted too.
        await world.ReportAsync(three, mistake, "Badbert");
        var page = await world.DeskAsync();
        var fine = page.Split("<h3>Found fine</h3>")[1];
        Assert.Contains("Badbert", fine);
        foreach (var other in new[] { Rude, "Oldbert", "Newbert" }) Assert.DoesNotContain(other, fine);
        foreach (var other in new[] { await world.FirstAsync(Rude), await world.FirstAsync("Oldbert"), await world.FirstAsync("Newbert"), Guid.NewGuid() })
            Assert.Equal(HttpStatusCode.Conflict, (await world.ReopenAsync(other)).Status);
        line = await world.Server.LogEndAsync();
        Assert.Equal(HttpStatusCode.Redirect, (await world.PressAsync("Badbert", "reopen")).Status);
        Assert.Equal(["name.reopen true"], await world.Server.LogAsync(line));
        Assert.Equal(badbert, await ScalarAsync<Guid>(world.Database, "SELECT about FROM admin_log WHERE id > @line", ("line", line)));
        page = await world.DeskAsync();
        Assert.Equal(("Badbert", "3"), (Rows(page)[0][1], Rows(page)[0][4]));
        Assert.DoesNotContain("Found fine", page);
        Assert.Equal(HttpStatusCode.Conflict, (await world.ReopenAsync(badbert)).Status);
        // One more report is open like the others, and now it can be taken away.
        await world.ReportAsync(await world.PlayerAsync(), mistake, "Badbert");
        Assert.Equal(4L, await world.CountAsync("name = 'Badbert' AND done_at IS NULL"));
        await world.PressAsync("Badbert", "reset");
        Assert.Equal(NameBook.None, (await mistake.Phone.MyNameAsync()).Name);

        // Found fine, and changed after that: nothing to decide any more.
        await world.PressAsync("Newbert", "close");
        Assert.Contains("Newbert", await world.DeskAsync());
        await ExecuteAsync(world.Database, "UPDATE player_names SET name = 'Lastbert', key = 'lastbert', mark = gen_random_uuid() WHERE player_id = @me", ("me", changed.Id));
        Assert.DoesNotContain("Newbert", await world.DeskAsync());
        Assert.Equal(HttpStatusCode.Conflict, (await world.ReopenAsync(await world.FirstAsync("Newbert"))).Status);
        Assert.Equal("Badbert taken, Nastybert taken, Newbert fine, Oldbert changed", await ResultsAsync());

        Task<string> ResultsAsync() => ScalarAsync<string>(world.Database, "SELECT string_agg(DISTINCT name || ' ' || coalesce(result, 'open'), ', ' ORDER BY name || ' ' || coalesce(result, 'open')) FROM name_reports");
    }

    /// <summary>Found fine, and later taken away from the page of the player after all: then nothing says any more that nothing was wrong.</summary>
    [Fact]
    public async Task FineAndThenTakenAway()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert) = (await world.PlayerAsync(), await world.PlayerAsync(Rude));
        await world.ReportAsync(ann, bert, Rude);
        await world.CloseAsync(await world.FirstAsync(Rude));
        Assert.Contains("closed: nothing wrong", (await world.Browser.FindAsync(bert.Id.ToString())).Text);
        await bert.Phone.NameAsync("Kindbert"); // of that one nobody took anything away
        await world.ReportAsync(ann, bert, "Kindbert");
        await world.CloseAsync(await world.FirstAsync("Kindbert"));
        world.Clock.Now = PrivacySamples.Now.AddMinutes(1);
        Assert.Equal(HttpStatusCode.Redirect, (await world.TakeAsync(bert, await world.MarkAsync("Kindbert"), null)).Status);
        Assert.Equal((1L, 1L), (await world.CountAsync("name = 'Kindbert' AND result = 'taken'"), await world.CountAsync($"name = '{Rude}' AND result = 'fine'")));
        Assert.Equal(1L, await world.CountAsync("done_at > reported_at")); // the days until it is deleted count from now
        Assert.Contains("the name was taken away", (await world.Browser.FindAsync(bert.Id.ToString())).Text);
    }

    /// <summary>The last 50 that were found fine, the newest first. A name is text there too, and the log says in words what the button did.</summary>
    [Fact]
    public async Task TheListOfFine()
    {
        await using var world = await World.StartAsync(postgres);
        var one = await world.PlayerAsync();
        await ExecuteAsync(world.Database,
            """
            WITH who AS (SELECT gen_random_uuid() AS id, gen_random_uuid() AS mark, i, 'Kind<b>' || i AS name FROM generate_series(1, 52) AS i),
                made AS (INSERT INTO players (id) SELECT id FROM who RETURNING id),
                named AS (INSERT INTO player_names (player_id, name, key, tag, mark, chosen_at) SELECT id, name, 'kind', 100000 + i, mark, @now FROM who JOIN made USING (id))
            INSERT INTO name_reports (by_id, about_id, mark, name, place, reported_at, done_at, result)
            SELECT @by, id, mark, name, 1, @now - i * interval '1 minute', @now + i * interval '1 minute', 'fine' FROM who JOIN made USING (id)
            """, ("by", one.Id), ("now", PrivacySamples.Now));
        var page = await world.DeskAsync();
        Assert.DoesNotContain("<b>", page);
        var fine = page.Split("<h3>Found fine</h3>")[1];
        Assert.Contains("The last 50,", fine);
        Assert.Equal(Enumerable.Range(3, 50).Reverse().Select(i => $"Kind&lt;b&gt;{i}"), fine.Split("<tr>").Skip(2).Select(row => row.Split("<td>")[2].Split("</td>")[0]));
        Assert.Equal(HttpStatusCode.Redirect, (await world.ReopenAsync(await world.FirstAsync("Kind<b>52"))).Status);
        Assert.Contains("Put a name back on the desk that was found fine", (await world.Browser.GetAsync("/Log")).Text);
    }

    /// <summary>The button says which report it belongs to: only so the server can tell that somebody closed it since the page was opened.</summary>
    [Fact]
    public async Task TheButtonCarriesItsReport()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert) = (await world.PlayerAsync(), await world.PlayerAsync(Rude));
        await world.ReportAsync(ann, bert, Rude);
        var forms = Form(await world.DeskAsync(), Rude).Split("<form").Skip(1).ToArray();
        Assert.Equal(2, forms.Length);
        foreach (var form in forms) Assert.Contains($"name=\"report\" value=\"{await world.FirstAsync(Rude)}\"", form);
    }

    /// <summary>Two at one moment: one does it, the other hears that it is done. A name that was found fine is not taken away from a page that is older than that.</summary>
    [Fact]
    public async Task TwoSupporters()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert, carl) = (await world.PlayerAsync(), await world.PlayerAsync(Rude), await world.PlayerAsync("Carlbert"));
        foreach (var (who, name) in new[] { (bert, Rude), (carl, "Carlbert") }) await world.ReportAsync(ann, who, name);

        var (mark, first) = (await world.MarkAsync(Rude), await world.FirstAsync(Rude));
        var line = await world.Server.LogEndAsync();
        var both = await Task.WhenAll(world.TakeAsync(bert, mark, first), world.TakeAsync(bert, mark, first));
        Assert.Equal([HttpStatusCode.Redirect, HttpStatusCode.Conflict], both.Select(answer => answer.Status).Order());
        Assert.Equal(["name.reset false no_report", "name.reset true"], (await world.Server.LogAsync(line)).Order());
        Assert.Equal(1L, await ScalarAsync<long>(world.Database, "SELECT count(*) FROM name_notices"));
        Assert.Equal(HttpStatusCode.Conflict, (await world.CloseAsync(first)).Status);
        Assert.Equal(0L, await world.CountAsync("result = 'fine'"));

        (mark, first) = (await world.MarkAsync("Carlbert"), await world.FirstAsync("Carlbert"));
        both = await Task.WhenAll(world.CloseAsync(first), world.CloseAsync(first));
        Assert.Equal([HttpStatusCode.Redirect, HttpStatusCode.Conflict], both.Select(answer => answer.Status).Order());
        Assert.Equal(HttpStatusCode.Conflict, (await world.TakeAsync(carl, mark, first)).Status);
        Assert.Equal("Carlbert", (await carl.Phone.MyNameAsync()).Name);
        // From the page of the player support can still do it: that is a new decision.
        Assert.Equal(HttpStatusCode.Redirect, (await world.TakeAsync(carl, mark, null)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await world.TakeAsync(carl, mark, Guid.NewGuid())).Status);
    }

    /// <summary>One takes it away and one closes it (support has one login, so it is one browser), at one moment and many times: never both.</summary>
    [Fact]
    public async Task TakenOrFineButNeverBoth()
    {
        await using var world = await World.StartAsync(postgres);
        var by = await world.PlayerAsync();
        for (var i = 0; i < 6; i++)
        {
            var name = "Bert " + (char)('A' + i);
            var bert = await world.PlayerAsync(name);
            await world.ReportAsync(by, bert, name);
            var (mark, first) = (await world.MarkAsync(name), await world.FirstAsync(name));
            var both = await Task.WhenAll(world.TakeAsync(bert, mark, first), world.CloseAsync(first));
            Assert.Equal([HttpStatusCode.Redirect, HttpStatusCode.Conflict], both.Select(answer => answer.Status).Order());
            var isGone = (await bert.Phone.MyNameAsync()).Name == NameBook.None;
            Assert.Equal((both[0].Status == HttpStatusCode.Redirect, isGone ? "taken" : "fine"), (isGone, await ScalarAsync<string>(world.Database, "SELECT result FROM name_reports WHERE id = @id", ("id", first))));
        }
    }

    /// <summary>Taken away from the page of the player: nothing stays open. And a crowd cannot bring a name that was fine up again and again.</summary>
    [Fact]
    public async Task WhatSupportDecidedHolds()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert, carl) = (await world.PlayerAsync(), await world.PlayerAsync(Rude), await world.PlayerAsync("Carlbert"));
        await world.ReportAsync(ann, bert, Rude);
        await world.TakeAsync(bert, await world.MarkAsync(Rude), null);
        Assert.Equal(0L, await world.CountAsync("done_at IS NULL"));

        await world.ReportAsync(ann, carl, "Carlbert");
        await world.CloseAsync(await world.FirstAsync("Carlbert"));
        for (var i = 0; i < 3; i++) await world.ReportAsync(await world.PlayerAsync(), carl, "Carlbert"); // the answer is the same as ever
        Assert.Equal((0L, 4L), (await world.CountAsync("done_at IS NULL"), await world.CountAsync("name = 'Carlbert' AND result = 'fine'")));
        await carl.Phone.NameAsync("Carlworse");
        await world.ReportAsync(ann, carl, "Carlworse");
        Assert.Equal(1L, await world.CountAsync("done_at IS NULL"));
    }

    // ---- 4. Export, deletion, and the end of old ones

    /// <summary>Each has only the own reports in the file. With either of the two accounts the report goes.</summary>
    [Fact]
    public async Task ExportAndDeletion()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert, carl) = (await world.PlayerAsync("Annabell"), await world.PlayerAsync(Rude), await world.PlayerAsync("Carlbert"));
        await world.ReportAsync(ann, bert, Rude);
        await world.ReportAsync(ann, carl, "Carlbert");
        await world.ReportAsync(carl, bert, Rude);
        await world.ReportAsync(bert, ann, "Annabell");

        var file = await ann.ExportAsync();
        var part = JObject.Parse(file)["parts"]!.Single(one => (string)one["name"]! == "name_reports");
        Assert.Equal(2, part["entries"]!.Count());
        Assert.All(part["entries"]!, entry => Assert.Equal(["place", "reported_at"], ((JObject)entry).Properties().Select(field => field.Name)));
        foreach (var trace in new[] { bert.Id.ToString(), carl.Id.ToString(), Rude, "Carlbert" }) Assert.DoesNotContain(trace, file, StringComparison.OrdinalIgnoreCase);

        // The one who reported goes: only those of that player go. Then the one who was reported.
        await ann.DeleteAsync(DeletionChoice.Now);
        Assert.Equal((1L, carl.Id), (await world.CountAsync("true"), await ScalarAsync<Guid>(world.Database, "SELECT by_id FROM name_reports")));
        await bert.DeleteAsync(DeletionChoice.Now);
        Assert.Equal(0L, await world.CountAsync("true"));
        Assert.Empty(await PlacesOfAsync(world.Database, Rude));
    }

    /// <summary>The account goes while it is reported, or while it reports: the other one waits, and nothing is left behind.</summary>
    [Fact]
    public async Task ADeletionAtTheSameMoment()
    {
        await using var world = await World.StartAsync(postgres);
        for (var i = 0; i < 6; i++)
        {
            var (ann, bert) = (await world.PlayerAsync(), await world.PlayerAsync(Rude));
            var met = await world.MeetAsync(ann, bert);
            var goes = i % 2 == 0 ? bert : ann;
            var deletion = new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = await goes.WarningAsync(DeletionChoice.Now) };
            var report = ReportAsync();
            await goes.Privacy.DeleteAccount(deletion);
            await report;
            Assert.Equal(0L, await world.CountAsync("true"));

            async Task ReportAsync()
            {
                try
                {
                    await ann.Phone.ReportAsync(NamePlace.Friends, met, TagOf(bert.Id), Rude);
                }
                catch (RpcException gone) when (gone.StatusCode is StatusCode.NotFound or StatusCode.Unauthenticated)
                {
                    // The account was faster.
                }
            }
        }
    }

    /// <summary>Closed ones go after so many days as the config says. Open ones wait for somebody, however long.</summary>
    [Fact]
    public async Task ClosedOnesRunOut()
    {
        await using var world = await World.StartAsync(postgres);
        var (ann, bert, carl) = (await world.PlayerAsync(), await world.PlayerAsync(Rude), await world.PlayerAsync("Carlbert"));
        await world.ReportAsync(ann, bert, Rude);
        await world.ReportAsync(ann, carl, "Carlbert");
        await world.CloseAsync(await world.FirstAsync("Carlbert"));
        var job = world.Server.Services.GetRequiredService<NameReportJob>();
        // Reported long before it was closed: the days count from the closing.
        await ExecuteAsync(world.Database, "UPDATE name_reports SET reported_at = reported_at - interval '200 days'");
        world.Clock.Now = PrivacySamples.Now.AddDays(90);
        Assert.Equal(0, await job.RunOnceAsync(default));
        world.Clock.Now = PrivacySamples.Now.AddDays(90).AddSeconds(1);
        Assert.Equal(1, await job.RunOnceAsync(default));
        Assert.Equal(Rude, await ScalarAsync<string>(world.Database, "SELECT string_agg(name, ' ') FROM name_reports"));
    }

    // ---- Steps

    private static ReportNameRequest Request(NamePlace from, Guid entry, int tag, string name) => new() { RequestId = Guid.NewGuid(), From = from, EntryId = entry, Tag = tag, Name = name };

    private static Task NotFoundAsync(TestClient phone, NamePlace from, Guid entry, int tag, string name) =>
        Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => phone.ReportAsync(from, entry, tag, name));

    private static Task BandAsync(string database, Guid player, AgeBand band) => ExecuteAsync(database,
        "INSERT INTO privacy_players (player_id, band) VALUES (@me, @band) ON CONFLICT (player_id) DO UPDATE SET band = excluded.band", ("me", player), ("band", (short)band));

    /// <summary>The cells of each line of the desk of players.</summary>
    private static string[][] Rows(string desk) =>
        [.. desk.Split("<tr>").Skip(2).Select(row => row.Split("<td>").Skip(1).Select(cell => cell.Split("</td>")[0]).ToArray())];

    private static string Form(string desk, string name) => desk.Split("<tr>").Single(row => row.Contains($"<td>{name}</td>", StringComparison.Ordinal));

    /// <summary>A server with the pages of support, whose clock stands still, and players who have met.</summary>
    private sealed class World(TestServer server, AdminBrowser browser, LogCatcher log) : IAsyncDisposable
    {
        private readonly List<PrivacyPlayer> _players = [];

        public TestServer Server => server;

        public string Database => server.Database;

        public AdminBrowser Browser => browser;

        public LogCatcher Log => log;

        public DailyKnobs Clock => server.Services.GetRequiredService<DailyKnobs>();

        public static async Task<World> StartAsync(PostgresFixture postgres)
        {
            var log = new LogCatcher();
            var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), log, DailyServer.AnyTime);
            server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
            server.Services.GetRequiredService<DailyKnobs>().Now = PrivacySamples.Now;
            return new(server, await server.LoggedInAsync(), log);
        }

        public async Task<PrivacyPlayer> PlayerAsync(string? name = null, AgeBand? band = AgeBand.Adult)
        {
            var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
            _players.Add(player);
            if (band is { } said) await BandAsync(Database, player.Id, said);
            if (name != null) await player.Phone.NameAsync(name);
            return player;
        }

        /// <summary>As after a battle. The entry of the other one in the list of the first.</summary>
        public Task<Guid> MeetAsync(PrivacyPlayer me, PrivacyPlayer other) => ScalarAsync<Guid>(Database,
            "INSERT INTO friend_met (player_id, other_id, met_at, paid) VALUES (@me, @other, now(), false) ON CONFLICT (player_id, other_id) DO UPDATE SET met_at = now() RETURNING id", ("me", me.Id), ("other", other.Id));

        public async Task ReportAsync(PrivacyPlayer me, PrivacyPlayer other, string name) =>
            Assert.True((await me.Phone.ReportAsync(NamePlace.Friends, await MeetAsync(me, other), TagOf(other.Id), name)).Done);

        public Task<long> CountAsync(string where) => ScalarAsync<long>(Database, $"SELECT count(*) FROM name_reports WHERE {where}");

        public Task<Guid> MarkAsync(string name) => ScalarAsync<Guid>(Database, "SELECT mark FROM name_reports WHERE name = @name LIMIT 1", ("name", name));

        public Task<Guid> FirstAsync(string name) => ScalarAsync<Guid>(Database, "SELECT id FROM name_reports WHERE name = @name ORDER BY number LIMIT 1", ("name", name));

        /// <summary>The part of the page with the names of players.</summary>
        public async Task<string> DeskAsync(string page = "/Names") => (await browser.GetAsync(page)).Text.Split("<h2>Players</h2>")[1].Split("<h2>")[0];

        /// <summary>So many harmless names, "Kind 1" the oldest, each reported by all of these: players and reports as the calls would leave them.</summary>
        public Task CrowdAsync(int count, params PrivacyPlayer[] by) => ExecuteAsync(Database,
            """
            WITH who AS (SELECT gen_random_uuid() AS id, gen_random_uuid() AS mark, i FROM generate_series(1, @count) AS i),
                made AS (INSERT INTO players (id) SELECT id FROM who RETURNING id)
            INSERT INTO name_reports (by_id, about_id, mark, name, place, reported_at)
            SELECT by, who.id, who.mark, 'Kind ' || who.i, 1, @now + who.i * interval '1 minute' FROM who JOIN made USING (id), unnest(@by) AS by
            """, ("count", count), ("now", PrivacySamples.Now), ("by", by.Select(one => one.Id).ToArray()));

        public Task<AdminAnswer> TakeAsync(PrivacyPlayer who, Guid mark, Guid? report) =>
            browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Players"), ("about", who.Id.ToString()), ("mark", mark.ToString()), ("report", report?.ToString()));

        public Task<AdminAnswer> CloseAsync(Guid report) => browser.PostAsync("/Names", "/Names?handler=close", ("kind", "Players"), ("report", report.ToString()));

        public Task<AdminAnswer> ReopenAsync(Guid report) => browser.PostAsync("/Names", "/Names?handler=reopen", ("kind", "Players"), ("report", report.ToString()));

        /// <summary>The button in the line of this name, with every field that the page put into its form and nothing else.</summary>
        public async Task<AdminAnswer> PressAsync(string name, string handler, string page = "/Names")
        {
            var form = Form(await DeskAsync(page), name).Split("<form").Single(one => one.Contains($"handler={handler}", StringComparison.Ordinal)).Split("</form>")[0];
            var fields = form.Split("<input ").Skip(1).Select(field => (Name: field.Split("name=\"")[1].Split('"')[0], Value: (string?)field.Split("value=\"")[1].Split('"')[0])).ToArray();
            return await browser.SubmitAsync(form.Split("action=\"")[1].Split('"')[0].Replace("&amp;", "&", StringComparison.Ordinal), fields.Single(field => field.Name == "__RequestVerificationToken").Value, [.. fields.Where(field => field.Name != "__RequestVerificationToken")]);
        }

        public async ValueTask DisposeAsync()
        {
            foreach (var player in _players) player.Dispose();
            browser.Dispose();
            await server.DisposeAsync();
        }
    }
}

internal static class NameReportSteps
{
    public static async Task<NameReportedReply> ReportAsync(this TestClient phone, NamePlace from, Guid entry, int tag, string name) =>
        await phone.Service<INameReportService>().ReportName(new() { RequestId = Guid.NewGuid(), From = from, EntryId = entry, Tag = tag, Name = name });
}
