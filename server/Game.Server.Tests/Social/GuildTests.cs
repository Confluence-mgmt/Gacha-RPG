using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Social;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Social.FriendPlayer;

namespace Game.Server.Tests.Social;

/// <summary>Guilds through the calls of a phone, on two servers with one database.</summary>
[Collection(ServerTests.Name)]
public sealed class GuildTests(FriendServer server) : IClassFixture<FriendServer>
{
    /// <summary>Every field, worked out by hand.</summary>
    [Fact]
    public async Task EveryFieldOfThePage()
    {
        var before = await server.NowAsync();
        var all = await server.GuestsAsync(6);
        var (ann, bob, cid, dan, eve, fay) = (all[0], all[1], all[2], all[3], all[4], all[5]);
        await ExecuteAsync(server.Database, "UPDATE players SET rank = 27 WHERE id = @bob; UPDATE players SET rank = 33 WHERE id = @dan", ("bob", bob.Id), ("dan", dan.Id));
        var name = GuildSamples.NewName();
        Assert.Null((await ann.GuildPageAsync()).Guild);
        var made = await ann.Guilds.FoundGuild(new() { RequestId = Guid.NewGuid(), Name = $"  {name} ", About = "We raid at 8!", Open = true });
        var info = (await ann.HomeAsync()).Info;
        Assert.Equivalent(new GuildInfo { Id = made.GuildId, Mark = info.Mark, Name = name, About = "We raid at 8!", Open = true, Members = 1, MostMembers = 6 }, info, strict: true);
        Assert.NotEqual(Guid.Empty, info.Mark);
        Assert.Equivalent(new JoinGuildReply { Joined = true }, await cid.JoinAsync(info), strict: true);
        Assert.Equivalent(new JoinGuildReply { Joined = true }, await bob.JoinAsync(info), strict: true);
        await ann.MakeOfficerAsync(bob);
        await ann.EditAsync(open: false);
        var closed = (await ann.HomeAsync()).Info;
        Assert.NotEqual(info.Mark, closed.Mark);
        var asked = await dan.JoinAsync(closed);
        Assert.False(asked.Joined);
        AssertInDays(5, asked.EndsAtMs);
        var invited = (await bob.InviteAsync(eve.Code)).Invited!;
        Assert.Equivalent(new GuildInvitedInfo { Id = invited.Id, Code = eve.Code, Tag = 0, EndsAtMs = invited.EndsAtMs }, invited, strict: true);
        AssertInDays(5, invited.EndsAtMs);
        var fromList = (await bob.InvitePersonAsync(await bob.MetAsync(fay))).Invited!;
        Assert.Equivalent(new GuildInvitedInfo { Id = fromList.Id, Code = "", Tag = fay.Tag, EndsAtMs = fromList.EndsAtMs }, fromList, strict: true);

        // Three wins: Bob has two of them, so he took part, and gets both steps. Cid has one and gets nothing.
        await bob.WinAsync(2);
        await cid.WinAsync();
        foreach (var knobs in new[] { server.Server, server.Second }.Select(one => one.Services.GetRequiredService<FriendKnobs>())) knobs.Rooms = new OneRoom(made.GuildId);
        var pages = new List<GetGuildReply>();
        foreach (var player in new[] { ann, bob, cid }) pages.Add(await player.GuildPageAsync());
        foreach (var knobs in new[] { server.Server, server.Second }.Select(one => one.Services.GetRequiredService<FriendKnobs>())) knobs.Rooms = null;

        for (var i = 0; i < 3; i++)
        {
            var page = pages[i];
            Assert.Empty(page.Invites);
            Assert.Empty(page.Asked);
            Assert.Equal(0, page.WaitUntilMs);
            Assert.InRange(page.NowMs, before.Now.ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            var home = page.Guild!;
            Assert.Equivalent(new GuildInfo { Id = made.GuildId, Mark = closed.Mark, Name = name, About = "We raid at 8!", Open = false, Members = 3, MostMembers = 6 }, home.Info, strict: true);
            Assert.Equal([(ann.Tag, 19, GuildPlace.Leader, 0L, i == 0), (bob.Tag, 27, GuildPlace.Officer, 2L, i == 1), (cid.Tag, 19, GuildPlace.Member, 1L, i == 2)],
                home.Members.Select(member => (member.Tag, member.Rank, member.Role, member.Wins, member.IsMe)));
            Assert.Equal(3, home.Members.Select(member => member.Id).Distinct().Count());
            Assert.Equal((GuildPlace)(2 - i), home.MyRole);
            Assert.Equal((3L, 2, 4, 0L), (home.Goal.Wins, home.Goal.OwnWinsNeeded, home.Goal.Steps.Length, home.EditFromMs));
            Assert.Equal([(1L, true, i == 1), (3L, true, i == 1), (4L, false, false), (7L, false, false)], home.Goal.Steps.Select(step => (step.Wins, step.Reached, step.Mine)));
            Assert.Equal(["guild_mark 9", "guild_mark 11", "ma_1 2", "guild_mark 1, crystals 8"], home.Goal.Steps.Select(step => string.Join(", ", step.Gives.Select(gives => $"{gives.Item} {gives.Count}"))));
            // The Monday after today, at the hour of the missions.
            Assert.Equal(before.Week.AddDays(7), DateOnly.FromDateTime(DateTimeOffset.FromUnixTimeMilliseconds(home.Goal.EndsAtMs).UtcDateTime));
            Assert.Equal((DayOfWeek.Monday, 4, 0), (DateTimeOffset.FromUnixTimeMilliseconds(home.Goal.EndsAtMs).UtcDateTime.DayOfWeek, DateTimeOffset.FromUnixTimeMilliseconds(home.Goal.EndsAtMs).Hour, DateTimeOffset.FromUnixTimeMilliseconds(home.Goal.EndsAtMs).Minute));
            Assert.Equivalent(new[] { new GuildRoomInfo { Code = "R7", Stage = "9-9", Players = 2, MostPlayers = 5 } }, home.Rooms, strict: true);
            // Only for those who may answer.
            Assert.Equal(i < 2 ? [(dan.Tag, 33)] : Array.Empty<(int, int)>(), home.Asking.Select(asking => (asking.Tag, asking.Rank)));
            Assert.Equivalent(i < 2 ? new[] { invited, fromList } : [], home.Invited, strict: true);
        }

        var letter = await eve.GuildPageAsync();
        Assert.Null(letter.Guild);
        Assert.Equivalent(new[] { new GuildInviteInfo { Id = invited.Id, Guild = pages[0].Guild!.Info, EndsAtMs = invited.EndsAtMs } }, letter.Invites, strict: true);
        var waiting = await dan.GuildPageAsync();
        Assert.Equivalent(new[] { new GuildAskInfo { Id = pages[0].Guild!.Asking[0].Id, Guild = pages[0].Guild!.Info, EndsAtMs = asked.EndsAtMs } }, waiting.Asked, strict: true);

        Assert.Equal(made.GuildId, (await ann.AcceptMemberAsync(pages[0].Guild!.Asking[0].Id)).GuildId);
        Assert.True((await eve.JoinAsync(letter.Invites[0].Guild)).Joined);
        Assert.Equal([ann.Tag, bob.Tag, cid.Tag, dan.Tag, eve.Tag], (await eve.HomeAsync()).Members.Select(member => member.Tag));
        Assert.Empty((await dan.GuildPageAsync()).Asked);
        Assert.Equal([fay.Tag], (await ann.HomeAsync()).Invited.Select(one => one.Tag));
        await dan.LeaveGuildAsync();
        var gone = await dan.GuildPageAsync();
        Assert.Null(gone.Guild);
        Assert.InRange(gone.WaitUntilMs, DateTimeOffset.UtcNow.AddHours(9).AddMinutes(-2).ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.AddHours(9).ToUnixTimeMilliseconds());
        Assert.Equal(0, await server.WrongGuildsAsync());

        static void AssertInDays(int days, long at) => Assert.InRange(at, DateTimeOffset.UtcNow.AddDays(days).AddMinutes(-2).ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.AddDays(days).AddMinutes(1).ToUnixTimeMilliseconds());
    }

    /// <summary>The last place of a guild, wanted by eight at once on two servers: open, invited and accepted.</summary>
    [Fact]
    public async Task LastPlace()
    {
        for (var round = 0; round < 6; round++)
        {
            var members = await server.GuildAsync(5, officers: 1);
            var many = await server.GuestsAsync(8);
            for (var i = 0; i < 4; i++) await members[0].InviteAsync(many[i].Code);
            for (var i = 4; i < 6; i++) await many[i].JoinAsync((await members[0].HomeAsync()).Info);
            var page = await members[0].HomeAsync();
            var calls = new List<Task>();
            for (var i = 0; i < 4; i++) calls.Add((i % 2 == 0 ? many[i].Guilds : many[i].GuildsOnSecondPhone).JoinGuild(Join(page.Info)).ResponseAsync);
            calls.Add(members[0].Guilds.AcceptMember(Of(page.Asking[0].Id)).ResponseAsync);
            calls.Add(members[1].GuildsOnSecondPhone.AcceptMember(Of(page.Asking[1].Id)).ResponseAsync);
            foreach (var call in calls)
            {
                var error = await Record.ExceptionAsync(() => call);
                if (error != null) Assert.Contains(((Grpc.Core.RpcException)error).Status.Detail, new[] { SocialErrorCodes.GuildFull, ErrorCodes.TryAgain });
            }
            Assert.Equal(1, calls.Count(call => call.IsCompletedSuccessfully));
            Assert.Equal(6, (await members[0].HomeAsync()).Members.Length);
            await RefusedAsync(SocialErrorCodes.GuildFull, async () => await many[7].JoinAsync((await members[0].HomeAsync()).Info));
            await RefusedAsync(SocialErrorCodes.GuildFull, async () => await members[0].InviteAsync(many[7].Code));
        }
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>One player goes into two guilds at once, from two phones: open, invited, accepted, and with an own one.</summary>
    [Fact]
    public async Task NobodyIsInTwoGuilds()
    {
        for (var round = 0; round < 8; round++)
        {
            var (ann, bob, cid) = (await server.GuestAsync(), await server.GuestAsync(), await server.GuestAsync());
            var (first, second) = (await ann.FoundAsync(open: true), await bob.FoundAsync());
            await cid.JoinAsync(second);
            var asking = (await bob.HomeAsync()).Asking.Single().Id;
            var calls = new Task[]
            {
                cid.Guilds.JoinGuild(Join(first)).ResponseAsync, bob.GuildsOnSecondPhone.AcceptMember(Of(asking)).ResponseAsync,
                cid.GuildsOnSecondPhone.FoundGuild(new() { RequestId = Guid.NewGuid(), Name = GuildSamples.NewName() }).ResponseAsync,
            };
            foreach (var call in calls)
            {
                var error = await Record.ExceptionAsync(() => call);
                if (error != null) Assert.Contains(((Grpc.Core.RpcException)error).Status.Detail, new[] { SocialErrorCodes.InGuild, ErrorCodes.NotFound });
            }
            Assert.Equal(1, calls.Count(call => call.IsCompletedSuccessfully));
            Assert.NotNull((await cid.GuildPageAsync()).Guild);
        }
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>A name is there once, also when two want it at one moment, and when it only looks the same.</summary>
    [Fact]
    public async Task ANameIsThereOnce()
    {
        for (var round = 0; round < 5; round++)
        {
            var players = await server.GuestsAsync(4);
            var name = GuildSamples.NewName();
            await players[3].FoundAsync();
            var info = (await players[3].HomeAsync()).Info;
            var calls = new Task[]
            {
                players[0].Guilds.FoundGuild(new() { RequestId = Guid.NewGuid(), Name = name }).ResponseAsync,
                players[1].GuildsOnSecondPhone.FoundGuild(new() { RequestId = Guid.NewGuid(), Name = name.ToUpperInvariant() }).ResponseAsync,
                players[2].Guilds.FoundGuild(new() { RequestId = Guid.NewGuid(), Name = name.Replace("a", "-a", StringComparison.Ordinal) }).ResponseAsync,
                players[3].GuildsOnSecondPhone.EditGuild(new() { RequestId = Guid.NewGuid(), GuildId = info.Id, Mark = info.Mark, Name = name }).ResponseAsync,
            };
            foreach (var call in calls)
                if (await Record.ExceptionAsync(() => call) is { } error) Assert.Equal(SocialErrorCodes.NameTaken, ((Grpc.Core.RpcException)error).Status.Detail);
            Assert.Equal(1, calls.Count(call => call.IsCompletedSuccessfully));
            Assert.Single(await FindAsync(players[0], name));
        }
        // Free again after another name, and after the end.
        var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
        var (old, next) = (GuildSamples.NewName(), GuildSamples.NewName());
        await ann.FoundAsync(old);
        await ann.EditAsync(name: next);
        await bob.FoundAsync(old);
        await ann.LeaveGuildAsync();
        await bob.EditAsync(name: next);
        Assert.Equal(next, (await bob.HomeAsync()).Info.Name);
        Assert.Empty(await FindAsync(ann, old));
        Assert.Equal(0, await server.WrongGuildsAsync());

        static Task<GuildInfo[]> FindAsync(FriendPlayer player, string name) => player.SearchAsync(name);
    }

    [Fact]
    public async Task ASearchShowsAFewAndNothingClosed()
    {
        var players = await server.GuestsAsync(7);
        var start = "Q" + GuildSamples.NewName()[2..10];
        var made = new List<GuildInfo>();
        for (var i = 0; i < 5; i++) made.Add(await players[i].FoundAsync($"{start} {(char)('E' - i)}", open: i != 1));
        var seeker = players[6];
        // By name, and never more than three.
        Assert.Equal([made[4].Id, made[3].Id, made[2].Id], (await seeker.SearchAsync(start.ToLowerInvariant())).Select(guild => guild.Id));
        Assert.Equivalent(new[] { made[0] }, await seeker.SearchAsync($"{start}e"), strict: true);
        // One that asks first is found too.
        Assert.Equal([made[1].Id], (await seeker.SearchAsync($"{start} D")).Select(guild => guild.Id));
        foreach (var nothing in new[] { "zzzzzz", "%", "_", "\u4e00", start + "x", new string((char)97, 500) }) Assert.Empty(await seeker.SearchAsync(nothing));
        // Whose only member is closed is not there, and comes back with them.
        players[0].Is(AgeBand.Child);
        Assert.Empty(await seeker.SearchAsync($"{start}e"));
        await RefusedAsync(ErrorCodes.NotFound, () => seeker.JoinAsync(made[0]));
        players[0].Is(AgeBand.Adult);
        Assert.Single(await seeker.SearchAsync($"{start}e"));
        // Without a name: open ones with places.
        for (var i = 0; i < 6; i++)
        {
            var any = await seeker.SearchAsync(" ");
            Assert.Equal(3, any.Length);
            Assert.All(any, guild => Assert.True(guild.Open && guild.Members < 6));
            Assert.Equal(3, any.Select(guild => guild.Id).Distinct().Count());
        }
    }

    /// <summary>After a leader the officer leads, then who is there longest. The last one closes the guild.</summary>
    [Fact]
    public async Task WhoLeadsNext()
    {
        var all = await server.GuildAsync(4, officers: 0);
        var (ann, bob, cid, dan) = (all[0], all[1], all[2], all[3]);
        await server.LongAgoAsync(TimeSpan.FromDays(2.5), all);
        await ann.MakeOfficerAsync(cid);
        var guild = (await ann.HomeAsync()).Info;
        await ann.LeaveGuildAsync();
        Assert.Equal([(cid.Tag, GuildPlace.Leader), (bob.Tag, GuildPlace.Member), (dan.Tag, GuildPlace.Member)], await RolesAsync(bob));
        await cid.HandOverAsync(dan);
        Assert.Equal([(dan.Tag, GuildPlace.Leader), (cid.Tag, GuildPlace.Officer), (bob.Tag, GuildPlace.Member)], await RolesAsync(bob));
        await dan.RemoveAsync(cid);
        await dan.LeaveGuildAsync();
        Assert.Equal([(bob.Tag, GuildPlace.Leader)], await RolesAsync(bob));
        // The guild has to say so before the last one goes, and the role as well.
        foreach (var (role, closes) in new[] { (GuildPlace.Leader, false), (GuildPlace.Member, true) })
            await RefusedAsync(SocialErrorCodes.GuildChanged, async () => await bob.Guilds.LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = guild.Id, SeenRole = role, Closes = closes }));
        await bob.LeaveGuildAsync();
        Assert.Null((await bob.GuildPageAsync()).Guild);
        Assert.Empty(await dan.SearchAsync(guild.Name));
        await RefusedAsync(ErrorCodes.NotFound, () => dan.JoinAsync(guild));
        await RefusedAsync(ErrorCodes.NotFound, () => dan.ReportAsync(guild));
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>Everybody leaves at once: always one leader, and the end when nobody is left. And one who comes in at that moment.</summary>
    [Fact]
    public async Task EverybodyLeavesAtOnce()
    {
        for (var round = 0; round < 6; round++)
        {
            var all = await server.GuildAsync(5, officers: 1, open: true);
            var late = await server.GuestAsync();
            var guild = (await all[0].HomeAsync()).Info;
            var leaving = all.Select((player, i) => LeaveAsync(i % 2 == 0 ? player.Guilds : player.GuildsOnSecondPhone, player)).ToArray();
            var joined = await Record.ExceptionAsync(async () => await late.JoinAsync(guild));
            await Task.WhenAll(leaving);
            foreach (var player in all) Assert.Null((await player.GuildPageAsync()).Guild);
            if (joined == null) Assert.Equal((GuildPlace.Leader, 1), ((await late.HomeAsync()).MyRole, (await late.HomeAsync()).Members.Length));
            else Assert.Empty(await late.SearchAsync(guild.Name));
        }
        Assert.Equal(0, await server.WrongGuildsAsync());

        // Until the page and the call fit together.
        static async Task LeaveAsync(IGuildService guilds, FriendPlayer player)
        {
            for (var tries = 0; tries < 60; tries++)
            {
                var page = (await guilds.GetGuild()).Guild!;
                try
                {
                    await guilds.LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = page.Info.Id, SeenRole = page.MyRole, Closes = page.Members.Length == 1 });
                    return;
                }
                catch (Grpc.Core.RpcException e) when (e.Status.Detail is SocialErrorCodes.GuildChanged or ErrorCodes.TryAgain)
                {
                }
            }
            Assert.Fail($"{player.Id} does not get out");
        }
    }

    /// <summary>The nightly look: only a leader who is gone long enough, and only for somebody who is here and not new.</summary>
    [Fact]
    public async Task ALeaderWhoIsGoneIsReplaced()
    {
        var all = await server.GuildAsync(4, officers: 1);
        var (ann, bob, cid, dan) = (all[0], all[1], all[2], all[3]);
        await server.LongAgoAsync(TimeSpan.FromDays(9), all);
        // Bob is the officer, but gone. Dan is here for longer than Cid, who is new. Ann logged in for the last time two days ago.
        await server.LastLoginAsync(bob, TimeSpan.FromDays(4));
        await server.LastLoginAsync(ann, TimeSpan.FromDays(2));
        await ExecuteAsync(server.Database, "UPDATE guild_members SET joined_at = now() - interval '1 day' WHERE player_id = @cid", ("cid", cid.Id));
        await KeepAsync();
        Assert.Equal((ann.Tag, GuildPlace.Leader), (await RolesAsync(dan))[0]);
        // Three days and nothing on any phone.
        await server.LastLoginAsync(ann, TimeSpan.FromDays(3));
        await KeepAsync();
        Assert.Equal([(dan.Tag, GuildPlace.Leader), (bob.Tag, GuildPlace.Officer), (ann.Tag, GuildPlace.Member), (cid.Tag, GuildPlace.Member)], await RolesAsync(dan));
        await KeepAsync();
        Assert.Equal((dan.Tag, GuildPlace.Leader), (await RolesAsync(dan))[0]);

        Task KeepAsync() => Task.WhenAll(server.Server.Keeper().RunOnceAsync(true, default), server.Second.Keeper().RunOnceAsync(true, default));
    }

    /// <summary>Of two officers the most active one leads, not the one who is here longer (spec 23).</summary>
    [Fact]
    public async Task TheMostActiveOfficerLeads()
    {
        var all = await server.GuildAsync(4, officers: 1);
        await server.LongAgoAsync(TimeSpan.FromDays(9), all);
        // The rules of these tests know one officer. The rows can have two.
        await ExecuteAsync(server.Database, "UPDATE guild_members SET role = 1 WHERE player_id = @me", ("me", all[2].Id));
        foreach (var (player, days) in new[] { (all[0], 5.0), (all[1], 1.5), (all[2], 1.0), (all[3], 0.0) }) await server.LastLoginAsync(player, TimeSpan.FromDays(days));
        await server.Second.Keeper().RunOnceAsync(true, default);
        Assert.Equal([2, 1, 0, 0], await ScalarAsync<int[]>(server.Database, "SELECT array_agg(role::int ORDER BY array_position(@all, player_id)) FROM guild_members WHERE player_id = ANY(@all)",
            ("all", new[] { all[2].Id, all[1].Id, all[0].Id, all[3].Id })));
        await ExecuteAsync(server.Database, "UPDATE guild_members SET role = 0 WHERE player_id = @me", ("me", all[1].Id));
    }

    /// <summary>What a page shows as gone is gone for every call, at once and also when no job has run.</summary>
    [Theory]
    [InlineData("child")]
    [InlineData("young")]
    [InlineData("leaves")]
    public async Task WhoeverIsClosedIsOutAtOnce(string how)
    {
        var all = await server.GuildAsync(5, officers: 1);
        var (ann, bob, cid) = (all[0], all[1], all[2]);
        var (other, sixth) = (await server.GuestAsync(), await server.GuestAsync());
        var guild = (await bob.HomeAsync()).Info;
        await other.JoinAsync(guild);
        await bob.InviteAsync(sixth.Code);
        await sixth.JoinAsync(guild);
        var entry = await bob.MemberAsync(ann);
        var asking = (await bob.HomeAsync()).Asking.Single().Id;
        await RefusedAsync(SocialErrorCodes.GuildFull, () => bob.AcceptMemberAsync(asking));
        Close(ann, how);
        // Bob leads, and there is a place, before anything was saved.
        var rows = await server.GuildRowsAsync(all);
        var page = await bob.HomeAsync();
        Assert.Equal((GuildPlace.Leader, 5, 5), (page.MyRole, page.Members.Length, page.Info.Members));
        Assert.DoesNotContain(ann.Tag, page.Members.Select(member => member.Tag));
        Assert.Equal(5, (await other.SearchAsync(guild.Name)).Single().Members);
        Assert.Equal(rows, await server.GuildRowsAsync(all));
        await RefusedAsync(ErrorCodes.NotFound, async () => await bob.Guilds.SetOfficer(new() { RequestId = Guid.NewGuid(), EntryId = entry, Officer = true }));
        await bob.AcceptMemberAsync(asking);
        await bob.EditAsync(about: "new");
        ann.Is(AgeBand.Adult);
        // Nobody chose to go, so there is no wait.
        var alone = await ann.GuildPageAsync();
        Assert.Null(alone.Guild);
        Assert.Equal(0, alone.WaitUntilMs);
        Assert.Equal([bob.Tag, cid.Tag], (await other.HomeAsync()).Members.Take(2).Select(member => member.Tag));
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>The rank is a gate for coming in. When the config raises it, everybody who is in a guild stays and may do everything there.</summary>
    [Fact]
    public async Task AHigherRankThrowsNobodyOut()
    {
        var all = await server.GuildAsync(3, officers: 1);
        var (ann, bob, cid) = (all[0], all[1], all[2]);
        var (dan, eve) = (await server.GuestAsync(), await server.GuestAsync());
        var guild = (await ann.HomeAsync()).Info;
        await dan.JoinAsync(guild);
        await ann.WinAsync(2);
        var knobs = new[] { server.Server, server.Second }.Select(one => one.Services.GetRequiredService<FriendKnobs>()).ToArray();
        try
        {
            foreach (var one in knobs) one.Terms = FriendServer.Odd with { Gates = FriendServer.Odd.Gates with { GuildRank = 50 } };
            await server.Server.Keeper().RunOnceAsync(true, default);
            await server.Second.Keeper().RunOnceAsync(false, default);
            Assert.Equal([(ann.Tag, 2L), (bob.Tag, 0L), (cid.Tag, 0L)], (await cid.HomeAsync()).Members.Select(member => (member.Tag, member.Wins)));
            Assert.Equal([0, 1], await ScalarAsync<int[]>(server.Database, "SELECT array_agg(step ORDER BY step) FROM guild_pays WHERE player_id = @me", ("me", ann.Id)) is var steps ? steps.Take(2) : []);
            await using (var scope = server.Second.Services.CreateAsyncScope())
            await using (var connection = new NpgsqlConnection(server.Database))
            {
                await connection.OpenAsync();
                Assert.Equal(guild.Id, await scope.ServiceProvider.GetRequiredService<PlayerGuild>().GuildOfAsync(sql => new(sql, connection), cid.Id, default));
            }
            // Everything a guild does with its members.
            Assert.Single(await bob.SearchAsync(guild.Name));
            await ann.EditAsync(about: "new");
            await ann.MakeOfficerAsync(bob, false);
            await ann.HandOverAsync(cid);
            await cid.ReportAsync((await cid.HomeAsync()).Info);
            // Nobody below it comes in: not who asked, not who is invited, not who has just left.
            Assert.Empty((await cid.HomeAsync()).Asking);
            Assert.NotNull((await cid.InviteAsync(eve.Code)).Invited);
            await bob.LeaveGuildAsync();
            foreach (var player in new[] { bob, dan, eve })
            {
                await RefusedAsync(SocialErrorCodes.RankTooLow, () => player.GuildPageAsync());
                await RefusedAsync(SocialErrorCodes.RankTooLow, () => player.JoinAsync(guild));
                await RefusedAsync(SocialErrorCodes.RankTooLow, () => player.FoundAsync());
            }
        }
        finally
        {
            foreach (var one in knobs) one.Terms = FriendServer.Odd;
        }
        Assert.Empty((await eve.GuildPageAsync()).Invites);
        Assert.Equal([cid.Tag, ann.Tag], (await ann.HomeAsync()).Members.Select(member => member.Tag));
    }

    /// <summary>The night takes them out also when nobody of the guild calls. The last one closes it.</summary>
    [Fact]
    public async Task TheNightTakesOutWhoeverIsClosed()
    {
        var all = await server.GuildAsync(3);
        var alone = (await server.GuildAsync(1))[0];
        var guild = (await alone.HomeAsync()).Info;
        all[1].Is(AgeBand.Child);
        alone.Is(null);
        await server.Second.Keeper().RunOnceAsync(true, default);
        foreach (var player in new[] { all[1], alone })
        {
            player.Is(AgeBand.Adult);
            Assert.Null((await player.GuildPageAsync()).Guild);
        }
        Assert.Equal([all[0].Tag, all[2].Tag], (await all[2].HomeAsync()).Members.Select(member => member.Tag));
        await RefusedAsync(ErrorCodes.NotFound, () => alone.JoinAsync(guild));
        await all[1].FoundAsync(guild.Name);
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>Something of ours is missing or switched off: then no guild may lose its members.</summary>
    [Fact]
    public async Task ASwitchThatIsOffTakesNobodyOut()
    {
        var all = await server.GuildAsync(3, officers: 1);
        var rows = await server.GuildRowsAsync(all);
        var knobs = server.Server.Services.GetRequiredService<FriendKnobs>();
        try
        {
            knobs.Terms = FriendServer.Odd with { Access = new([new(Feature.Friends, AgeBand.YoungTeen)], new RegionBook([], TimeSpan.FromDays(6))) };
            foreach (var player in all) await RefusedAsync(SocialErrorCodes.GuildsClosed, () => player.GuildPageAsync());
            await server.Server.Keeper().RunOnceAsync(true, default);
            await RefusedAsync(SocialErrorCodes.GuildsClosed, async () => await all[0].SearchAsync("%"));
            knobs.Terms = FriendServer.Odd;
            knobs.Guilds = GuildSamples.Odd with { Guild = GuildSamples.Odd.Guild with { GoalSteps = [new(1, [new("no_such_item", 1)])] } };
            await RefusedAsync(SocialErrorCodes.GuildsClosed, () => all[0].GuildPageAsync());
            await RefusedAsync(SocialErrorCodes.GuildsClosed, () => all[1].FoundAsync());
        }
        finally
        {
            (knobs.Terms, knobs.Guilds) = (FriendServer.Odd, GuildSamples.Odd);
        }
        Assert.Equal(rows, await server.GuildRowsAsync(all));
        Assert.Equal(3, (await all[2].HomeAsync()).Members.Length);
    }

    /// <summary>The deletion begins: out of the guild, which has a leader at once, and no letter is left. A change of mind brings nothing back.</summary>
    [Fact]
    public async Task ADeletionEndsTheGuildToo()
    {
        var all = await server.GuildAsync(3, officers: 1);
        var (ann, bob) = (all[0], all[1]);
        var (cid, dan, eve) = (await server.GuestAsync(), await server.GuestAsync(), await server.GuestAsync());
        await using (var scope = server.Server.Services.CreateAsyncScope())
        {
            var seam = scope.ServiceProvider.GetRequiredService<PlayerGuild>();
            await using var connection = new NpgsqlConnection(server.Database);
            await connection.OpenAsync();
            NpgsqlCommand Command(string sql) => new(sql, connection);
            Assert.True(await seam.LeadsAsync(Command, ann.Id, default));
            foreach (var player in new[] { bob, cid }) Assert.False(await seam.LeadsAsync(Command, player.Id, default));
        }
        await ann.LeaveAccountAsync();
        ann.Is(AgeBand.Adult);
        Assert.Null((await ann.GuildPageAsync()).Guild);
        Assert.Equal([bob.Tag, all[2].Tag], (await bob.HomeAsync()).Members.Select(member => member.Tag));

        var alone = await cid.FoundAsync();
        await dan.JoinAsync((await bob.HomeAsync()).Info);
        var sent = (await cid.InviteAsync(dan.Code)).Invited!;
        await dan.LeaveAccountAsync();
        dan.Is(AgeBand.Adult);
        var page = await dan.GuildPageAsync();
        Assert.Empty(page.Invites);
        Assert.Empty(page.Asked);
        Assert.Empty((await bob.HomeAsync()).Asking);
        // For the guild nothing has changed.
        Assert.Equivalent(new[] { sent }, (await cid.HomeAsync()).Invited, strict: true);
        await RefusedAsync(SocialErrorCodes.AlreadyInvited, () => cid.InviteAsync(dan.Code));
        // The new code is one that the guild has never seen, so nothing says that it is the same player.
        Assert.NotNull((await cid.InviteAsync((await dan.LookAsync()).Code)).Invited);
        Assert.Empty((await dan.GuildPageAsync()).Invites);
        Assert.False((await dan.JoinAsync(alone)).Joined);
        // The last one goes, and the guild with them.
        await cid.LeaveAccountAsync();
        Assert.Empty(await eve.SearchAsync(alone.Name));
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>Both sides of a race between a guild and a deletion, on two servers, without a deadlock.</summary>
    [Fact]
    public async Task DeletionsInTheMiddleOfEverything()
    {
        for (var round = 0; round < 8; round++)
        {
            var (one, two) = (await server.GuildAsync(3, officers: 1), await server.GuildAsync(2));
            var guest = await server.GuestAsync();
            var infos = new[] { (await one[0].HomeAsync()).Info, (await two[0].HomeAsync()).Info };
            foreach (var info in infos) await guest.JoinAsync(info);
            var asking = (await one[0].HomeAsync()).Asking.Single().Id;
            var second = (await two[0].HomeAsync()).Asking.Single().Id;
            await Task.WhenAll(
                Quiet(() => guest.LeaveAccountAsync()), Quiet(() => one[0].LeaveAccountAsync()), Quiet(() => one[1].AcceptMemberAsync(asking)), Quiet(() => two[0].DeclineMemberAsync(second)),
                Quiet(() => two[0].InviteAsync(guest.Code)), Quiet(() => one[2].LeaveGuildAsync()));
            Assert.Equal([one[1].Tag], (await one[1].HomeAsync()).Members.Select(member => member.Tag).Except([one[2].Tag]));
            Assert.Empty((await two[0].HomeAsync()).Asking);
        }
        await server.Server.Keeper().RunOnceAsync(true, default);
        Assert.Equal(0, await server.WrongGuildsAsync());

        static async Task Quiet(Func<Task> call)
        {
            if (await Record.ExceptionAsync(call) is { } error) Assert.NotEqual(Grpc.Core.StatusCode.Internal, Assert.IsType<Grpc.Core.RpcException>(error).StatusCode);
        }
    }

    /// <summary>Must-hold: the same request twice does the thing once, also from two phones at one moment. Another content is refused.</summary>
    [Fact]
    public async Task ARepeatGetsTheFirstAnswer()
    {
        var (ann, bob, cid) = (await server.GuestAsync(), await server.GuestAsync(), await server.GuestAsync());
        await TwiceAsync(new FoundGuildRequest { RequestId = Guid.NewGuid(), Name = GuildSamples.NewName(), Open = true }, (guilds, request) => guilds.FoundGuild(request), ann, request => request.About = "x");
        var info = (await ann.HomeAsync()).Info;
        await TwiceAsync(Join(info), (guilds, request) => guilds.JoinGuild(request), bob, request => request.GuildId = Guid.NewGuid());
        var closed = await (await server.GuestAsync()).FoundAsync();
        await cid.JoinAsync(closed);
        await TwiceAsync(Of((await cid.GuildPageAsync()).Asked.Single().Id), (guilds, request) => guilds.TakeBackGuildRequest(request), cid, request => request.EntryId = Guid.NewGuid());
        await TwiceAsync(new InviteToGuildRequest { RequestId = Guid.NewGuid(), Code = cid.Code, GuildId = info.Id }, (guilds, request) => guilds.InviteToGuild(request), ann, request => request.Code = bob.Code);
        await TwiceAsync(new SetOfficerRequest { RequestId = Guid.NewGuid(), EntryId = await ann.MemberAsync(bob), Officer = true }, (guilds, request) => guilds.SetOfficer(request), ann, request => request.Officer = false);
        await TwiceAsync(new EditGuildRequest { RequestId = Guid.NewGuid(), GuildId = info.Id, Mark = info.Mark, Name = GuildSamples.NewName() }, (guilds, request) => guilds.EditGuild(request), ann, request => request.Open = true);
        await TwiceAsync(new ReportGuildRequest { RequestId = Guid.NewGuid(), GuildId = info.Id, Mark = (await ann.HomeAsync()).Info.Mark, Reason = GuildReportReason.Name }, (guilds, request) => guilds.ReportGuild(request), cid, request => request.Reason = GuildReportReason.About);
        await TwiceAsync(new LeaveGuildRequest { RequestId = Guid.NewGuid(), GuildId = info.Id, SeenRole = GuildPlace.Officer }, (guilds, request) => guilds.LeaveGuild(request), bob, request => request.Closes = true);
        Assert.Equal([ann.Tag], (await ann.HomeAsync()).Members.Select(member => member.Tag));

        static async Task TwiceAsync<TRequest, TReply>(TRequest request, Func<IGuildService, TRequest, MagicOnion.UnaryResult<TReply>> call, FriendPlayer player, Action<TRequest> other)
        {
            var answers = await Task.WhenAll(call(player.Guilds, request).ResponseAsync, call(player.GuildsOnSecondPhone, request).ResponseAsync);
            Assert.Equivalent(answers[0], answers[1], strict: true);
            Assert.Equivalent(answers[0], await call(player.Guilds, request), strict: true);
            other(request);
            Assert.NotNull(await Record.ExceptionAsync(async () => await call(player.Guilds, request)));
        }
    }

    /// <summary>Everybody does anything for a while. Whatever comes out, no guild is a wrong one, and no answer is an error of ours.</summary>
    [Fact]
    public async Task AStormOfCalls()
    {
        var players = await server.GuestsAsync(14);
        var started = await Task.WhenAll(players.Take(3).Select(player => player.FoundAsync(open: true)));
        var errors = new System.Collections.Concurrent.ConcurrentBag<string>();
        await Task.WhenAll(players.Select((player, number) => Task.Run(async () =>
        {
            var dice = new Random(number * 7 + 5);
            for (var i = 0; i < 40; i++)
            {
                try
                {
                    var page = await player.GuildPageAsync();
                    if (page.Guild is not { } home)
                    {
                        await server.LongAgoAsync(TimeSpan.FromHours(10), player);
                        if (page.Asked.Length > 0 && dice.Next(3) == 0) await player.TakeBackRequestAsync(page.Asked[0].Id);
                        var found = await player.SearchAsync(dice.Next(2) == 0 ? "" : started[dice.Next(3)].Name);
                        if (found.Length > 0) await player.JoinAsync(found[dice.Next(found.Length)]);
                        else if (dice.Next(3) == 0) await player.FoundAsync(open: dice.Next(2) == 0);
                        continue;
                    }
                    var other = home.Members[dice.Next(home.Members.Length)].Id;
                    await (dice.Next(9) switch
                    {
                        0 => player.Guilds.LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Info.Id, SeenRole = home.MyRole, Closes = home.Members.Length == 1 }).ResponseAsync,
                        1 => player.Guilds.RemoveMember(Of(other)).ResponseAsync,
                        2 => player.Guilds.HandOverGuild(Of(other)).ResponseAsync,
                        3 => player.Guilds.SetOfficer(new() { RequestId = Guid.NewGuid(), EntryId = other, Officer = dice.Next(2) == 0 }).ResponseAsync,
                        4 => player.Guilds.InviteToGuild(new() { RequestId = Guid.NewGuid(), Code = players[dice.Next(players.Length)].Code, GuildId = home.Info.Id }).ResponseAsync,
                        5 when home.Asking.Length > 0 => player.AcceptMemberAsync(home.Asking[0].Id),
                        5 => player.Guilds.EditGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Info.Id, Mark = home.Info.Mark, Name = home.Info.Name, Open = dice.Next(3) > 0 }).ResponseAsync,
                        6 => player.RaidAsync(), // also by somebody who was thrown out since the page
                        7 => server.Second.Keeper().RunOnceAsync(dice.Next(2) == 0, default),
                        _ => server.Server.Mail().RunOnceAsync(default),
                    });
                }
                catch (Grpc.Core.RpcException e) when (e.StatusCode is Grpc.Core.StatusCode.FailedPrecondition or Grpc.Core.StatusCode.NotFound or Grpc.Core.StatusCode.Unavailable)
                {
                }
                catch (Exception e)
                {
                    errors.Add(e.ToString());
                }
            }
        })));
        Assert.Empty(errors);
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    [Fact]
    public void OnlyTheStoreWritesTheTables()
    {
        var writes = new System.Text.RegularExpressions.Regex(@"(INSERT\s+INTO|UPDATE|DELETE\s+FROM|TRUNCATE|MERGE\s+INTO|COPY)\s+guild\w+", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        Assert.Equal(["GuildStore.cs"], Directory.EnumerateFiles(FeatureTests.ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && writes.IsMatch(File.ReadAllText(file))).Select(Path.GetFileName));
    }

    private static async Task<(int, GuildPlace)[]> RolesAsync(FriendPlayer player) => [.. (await player.HomeAsync()).Members.Select(member => (member.Tag, member.Role))];

    private static void Close(FriendPlayer player, string how) =>
        player.Is(how switch { "child" => AgeBand.Child, "young" => AgeBand.YoungTeen, _ => AgeBand.Adult }, deletion: how == "leaves" ? new(DateTimeOffset.UtcNow.AddDays(9), DateTimeOffset.UtcNow.AddDays(10), false, false) : null);

    private sealed class OneRoom(Guid guild) : IGuildRooms
    {
        public Task<IReadOnlyList<GuildRoomInfo>> OpenAsync(Guid asked, CancellationToken cancel) =>
            Task.FromResult<IReadOnlyList<GuildRoomInfo>>(asked == guild ? [new() { Code = "R7", Stage = "9-9", Players = 2, MostPlayers = 5 }] : []);
    }
}
