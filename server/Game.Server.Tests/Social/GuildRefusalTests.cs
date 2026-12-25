using System.Collections.Concurrent;
using System.Diagnostics;
using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Social;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Social.FriendPlayer;

namespace Game.Server.Tests.Social;

/// <summary>What guilds refuse, and what they must not tell about a player.</summary>
[Collection(ServerTests.Name)]
public sealed class GuildRefusalTests(FriendServer server) : IClassFixture<FriendServer>
{
    private static readonly DeletionState Leaving = new(DateTimeOffset.UtcNow.AddDays(9), DateTimeOffset.UtcNow.AddDays(10), false, false);

    /// <summary>Must-hold: closed for children under 13 and everybody else who may not, in every call, and nothing changes.</summary>
    [Fact]
    public async Task EveryCallAsksTheGate()
    {
        var all = await server.GuildAsync(3, officers: 1);
        var (ann, bob, cid) = (all[0], await server.GuestAsync(), await server.GuestAsync());
        var home = (await ann.HomeAsync()).Info;
        await bob.JoinAsync(home);
        await cid.FoundAsync();
        await cid.InviteAsync(ann.Code);
        var (letter, asking, member) = ((await ann.GuildPageAsync()).Invites.Single().Id, (await ann.HomeAsync()).Asking.Single().Id, await ann.MemberAsync(all[1]));
        // The same calls for Ann, who leads, and for one who is in no guild.
        Func<Task>[] CallsOf(FriendPlayer ann) =>
        [
            () => ann.GuildPageAsync(), () => ann.SearchAsync(""), () => ann.SearchAsync(home.Name), () => ann.SearchAsync("%"),
            () => ann.FoundAsync(), () => ann.JoinAsync(home), () => ann.DeclineInviteAsync(letter), () => ann.TakeBackRequestAsync(letter),
            async () => await ann.Guilds.InviteToGuild(new() { RequestId = Guid.NewGuid(), Code = bob.Code, GuildId = home.Id }),
            () => ann.AcceptMemberAsync(asking), () => ann.DeclineMemberAsync(asking), async () => await ann.Guilds.RemoveMember(Of(member)),
            async () => await ann.Guilds.SetOfficer(new() { RequestId = Guid.NewGuid(), EntryId = member }), async () => await ann.Guilds.HandOverGuild(Of(member)),
            async () => await ann.Guilds.EditGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Id, Mark = home.Mark, Name = home.Name, Open = true }),
            async () => await ann.Guilds.LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Id, SeenRole = GuildPlace.Leader }), () => ann.ReportAsync(home),
        ];
        var calls = CallsOf(ann);
        var rows = await server.GuildRowsAsync([.. all, bob, cid]);
        foreach (var (code, rank, close) in new (string, int, Action)[]
        {
            (SocialErrorCodes.TooYoung, 19, () => ann.Is(AgeBand.Child)), (SocialErrorCodes.TooYoung, 19, () => ann.Is(AgeBand.YoungTeen)), (SocialErrorCodes.TooYoung, 19, () => ann.Is(null)),
            (SocialErrorCodes.AccountLeaves, 19, () => ann.Is(AgeBand.Adult, deletion: Leaving)),
        })
        {
            close();
            await RankAsync(ann, rank);
            foreach (var call in calls) await RefusedAsync(code, call);
        }
        // The rank is only for whoever wants to come into one.
        await RankAsync(bob, 18);
        foreach (var call in CallsOf(bob)) await RefusedAsync(SocialErrorCodes.RankTooLow, call);
        Assert.Equal(rows, await server.GuildRowsAsync([.. all, bob, cid]));
        // Two calls of the list above are the same one with another text.
        Assert.Equal(calls.Length - 2, typeof(IGuildService).GetMethods().Length);
        // Old enough, and the stage of the friends is not asked here.
        ann.Is(AgeBand.OldTeen, won: "");
        Assert.Equal(3, (await ann.HomeAsync()).Members.Length);
    }

    /// <summary>Who may do what, each with its own answer, and nothing changes.</summary>
    [Fact]
    public async Task EachRefusalHasItsCodeAndChangesNothing()
    {
        var all = await server.GuildAsync(5, officers: 1);
        var (ann, bob, cid, dan, eve) = (all[0], all[1], all[2], all[3], all[4]);
        var others = await server.GuestsAsync(7);
        var (alone, other) = (others[0], others[1]);
        var home = (await ann.HomeAsync()).Info;
        var theirs = await other.FoundAsync();
        await others[2].JoinAsync(home);
        await others[3].JoinAsync(home);
        var asking = (await ann.HomeAsync()).Asking.Select(one => one.Id).ToArray();
        var member = (await ann.HomeAsync()).Members.ToDictionary(one => one.Tag, one => one.Id);
        var everybody = all.Concat(others).ToArray();
        var rows = await server.GuildRowsAsync(everybody);
        var nobody = Guid.NewGuid();
        var met = await ann.MetAsync(eve);

        foreach (var (code, call) in new (string, Func<Task>)[]
        {
            // Without a guild, and in one already.
            (SocialErrorCodes.NotInGuild, async () => await alone.Guilds.InviteToGuild(new() { RequestId = Guid.NewGuid(), Code = ann.Code, GuildId = home.Id })),
            (SocialErrorCodes.NotInGuild, () => alone.AcceptMemberAsync(asking[0])), (SocialErrorCodes.NotInGuild, () => alone.DeclineMemberAsync(asking[0])),
            (SocialErrorCodes.NotInGuild, async () => await alone.Guilds.RemoveMember(Of(member[bob.Tag]))), (SocialErrorCodes.NotInGuild, async () => await alone.Guilds.HandOverGuild(Of(member[bob.Tag]))),
            (SocialErrorCodes.NotInGuild, () => SetOfficerAsync(alone, member[bob.Tag], true)),
            (SocialErrorCodes.NotInGuild, async () => await other.Guilds.EditGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Id, Mark = home.Mark, Name = home.Name })),
            (SocialErrorCodes.NotInGuild, async () => await other.Guilds.LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Id, SeenRole = GuildPlace.Leader, Closes = true })),
            (SocialErrorCodes.NotInGuild, async () => await other.Guilds.InviteToGuild(new() { RequestId = Guid.NewGuid(), Code = alone.Code, GuildId = home.Id })),
            (SocialErrorCodes.InGuild, () => other.JoinAsync(home)), (SocialErrorCodes.InGuild, () => ann.JoinAsync(home)), (SocialErrorCodes.InGuild, () => ann.FoundAsync()),
            (SocialErrorCodes.InGuild, () => ann.InvitePersonAsync(met)),
            // The roles.
            (SocialErrorCodes.NoRight, () => cid.InviteAsync(alone.Code)), (SocialErrorCodes.NoRight, () => cid.InviteAsync(FriendCode.New())), (SocialErrorCodes.NoRight, () => cid.InviteAsync(eve.Code)),
            (SocialErrorCodes.NoRight, () => cid.AcceptMemberAsync(asking[0])), (SocialErrorCodes.NoRight, () => cid.AcceptMemberAsync(nobody)), (SocialErrorCodes.NoRight, () => cid.DeclineMemberAsync(asking[0])),
            (SocialErrorCodes.NoRight, () => cid.RemoveAsync(dan)), (SocialErrorCodes.NoRight, () => bob.RemoveAsync(ann)), (SocialErrorCodes.NoRight, () => cid.HandOverAsync(dan)), (SocialErrorCodes.NoRight, () => bob.HandOverAsync(dan)),
            (SocialErrorCodes.NoRight, () => bob.MakeOfficerAsync(dan)), (SocialErrorCodes.NoRight, () => bob.EditAsync(about: "x")), (SocialErrorCodes.NoRight, () => cid.EditAsync(open: true)),
            (SocialErrorCodes.Self, () => bob.RemoveAsync(bob)), (SocialErrorCodes.Self, () => ann.HandOverAsync(ann)), (SocialErrorCodes.Self, () => ann.InviteAsync(ann.Code)), (SocialErrorCodes.Self, () => ann.MakeOfficerAsync(ann)),
            (SocialErrorCodes.AlreadyThatRole, () => ann.MakeOfficerAsync(bob)), (SocialErrorCodes.AlreadyThatRole, () => ann.MakeOfficerAsync(dan, false)), (SocialErrorCodes.OfficersFull, () => ann.MakeOfficerAsync(dan)),
            // Entries that are not there, or belong to others.
            (ErrorCodes.NotFound, () => ann.AcceptMemberAsync(nobody)), (ErrorCodes.NotFound, () => ann.DeclineMemberAsync(nobody)), (ErrorCodes.NotFound, () => other.AcceptMemberAsync(asking[0])), (ErrorCodes.NotFound, () => other.DeclineMemberAsync(asking[0])),
            (ErrorCodes.NotFound, async () => await ann.Guilds.RemoveMember(Of(nobody))), (ErrorCodes.NotFound, async () => await other.Guilds.RemoveMember(Of(member[bob.Tag]))), (ErrorCodes.NotFound, async () => await ann.Guilds.HandOverGuild(Of(dan.Id))),
            (ErrorCodes.NotFound, () => alone.DeclineInviteAsync(nobody)), (ErrorCodes.NotFound, () => alone.TakeBackRequestAsync(nobody)), (ErrorCodes.NotFound, () => others[3].TakeBackRequestAsync(asking[0])), (ErrorCodes.NotFound, () => ann.InvitePersonAsync(nobody)),
            (ErrorCodes.NotFound, async () => await alone.Guilds.JoinGuild(new() { RequestId = Guid.NewGuid(), GuildId = nobody, Mark = home.Mark })), (ErrorCodes.NotFound, async () => await alone.Guilds.ReportGuild(new() { RequestId = Guid.NewGuid(), GuildId = nobody, Mark = home.Mark, Reason = GuildReportReason.Name })),
            // What was asked already, and a guild with as many questions as it can have.
            (SocialErrorCodes.AlreadyAsked, () => others[2].JoinAsync(home)), (SocialErrorCodes.GuildBusy, () => alone.JoinAsync(home)), (SocialErrorCodes.CodeWrong, () => ann.InviteAsync("22222")),
            // Not what the player saw.
            (SocialErrorCodes.GuildChanged, async () => await alone.Guilds.JoinGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Id, Mark = theirs.Mark })),
            (SocialErrorCodes.GuildChanged, async () => await ann.Guilds.EditGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Id, Mark = theirs.Mark, Name = home.Name })),
            (SocialErrorCodes.GuildChanged, async () => await alone.Guilds.ReportGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Id, Mark = theirs.Mark, Reason = GuildReportReason.Name })),
            (SocialErrorCodes.GuildChanged, async () => await ann.Guilds.LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Id, SeenRole = GuildPlace.Leader, Closes = true })),
            (SocialErrorCodes.GuildChanged, async () => await bob.Guilds.LeaveGuild(new() { RequestId = Guid.NewGuid(), GuildId = home.Id, SeenRole = GuildPlace.Member })),
            // Words.
            (SocialErrorCodes.NameTooShort, () => alone.FoundAsync("abc")), (SocialErrorCodes.NameTooLong, () => alone.FoundAsync("abcdefghijklmno")), (SocialErrorCodes.NameSign, () => alone.FoundAsync("ab<c>")),
            (SocialErrorCodes.NameBadWord, () => alone.FoundAsync("xBl0rpx")), (SocialErrorCodes.NameTaken, () => alone.FoundAsync(home.Name.ToUpperInvariant())), (SocialErrorCodes.NameTaken, () => ann.EditAsync(name: theirs.Name)),
            (SocialErrorCodes.TextTooLong, () => alone.FoundAsync(about: new string('a', 32))), (SocialErrorCodes.TextSign, () => alone.FoundAsync(about: "see #1")), (SocialErrorCodes.TextBadWord, () => ann.EditAsync(about: "you wozz")),
            (SocialErrorCodes.NameBadWord, () => ann.EditAsync(name: "blorp")),
        }) await RefusedAsync(code, call);

        foreach (var (code, person) in new[] { (alone.Code, nobody), ("", Guid.Empty) })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await ann.Guilds.InviteToGuild(new() { RequestId = Guid.NewGuid(), Code = code, PersonId = person, GuildId = home.Id }));
        foreach (var reason in new[] { GuildReportReason.None, (GuildReportReason)3 }) await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => alone.ReportAsync(home, reason));
        Assert.Equal(rows, await server.GuildRowsAsync(everybody));
    }

    /// <summary>The limits for each day and each player, and what is over after a while.</summary>
    [Fact]
    public async Task LimitsAndWhatRunsOut()
    {
        var all = await server.GuildAsync(5, officers: 1);
        var (ann, bob, cid, dan, eve) = (all[0], all[1], all[2], all[3], all[4]);
        var home = (await ann.HomeAsync()).Info;
        // Two a day, whoever removes. They may go elsewhere at once, but come back only by a yes.
        await bob.RemoveAsync(cid);
        await ann.RemoveAsync(dan);
        await RefusedAsync(SocialErrorCodes.TooManyRemoved, () => ann.RemoveAsync(eve));
        await ann.EditAsync(open: true);
        home = (await ann.HomeAsync()).Info;
        Assert.False((await cid.JoinAsync(home)).Joined);
        await server.LongAgoAsync(TimeSpan.FromDays(1), all);
        await ann.RemoveAsync(eve);
        await server.LongAgoAsync(TimeSpan.FromDays(4), all);
        Assert.True((await dan.JoinAsync(home)).Joined);
        // The request has run out after five days, and is not there any more.
        Assert.Empty((await cid.GuildPageAsync()).Asked);
        Assert.Empty((await ann.HomeAsync()).Asking);
        // Asking again makes a new one, with the time of now.
        await ann.EditAsync(open: false);
        Assert.False((await cid.JoinAsync((await ann.HomeAsync()).Info)).Joined);
        var again = (await cid.GuildPageAsync()).Asked.Single();
        Assert.InRange(again.EndsAtMs, DateTimeOffset.UtcNow.AddDays(5).AddMinutes(-2).ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.AddDays(5).AddMinutes(1).ToUnixTimeMilliseconds());
        await ann.DeclineMemberAsync(again.Id);
        await ann.EditAsync(open: true);
        home = (await ann.HomeAsync()).Info;

        // Leaving costs nine hours.
        await dan.LeaveGuildAsync();
        await RefusedAsync(SocialErrorCodes.GuildWait, () => dan.JoinAsync(home));
        await RefusedAsync(SocialErrorCodes.GuildWait, () => dan.FoundAsync());
        await server.LongAgoAsync(TimeSpan.FromHours(8.9), dan);
        await RefusedAsync(SocialErrorCodes.GuildWait, () => dan.JoinAsync(home));
        await server.LongAgoAsync(TimeSpan.FromHours(0.2), dan);
        Assert.Equal(0, (await dan.GuildPageAsync()).WaitUntilMs);
        Assert.True((await dan.JoinAsync(home)).Joined);

        // Four invitations. They stay until they run out, also when declined, and a declined one still opens the door.
        await ann.EditAsync(open: false);
        home = (await ann.HomeAsync()).Info;
        var guests = await server.GuestsAsync(5);
        foreach (var guest in guests.Take(4)) await ann.InviteAsync(guest.Code);
        await guests[0].DeclineInviteAsync((await guests[0].GuildPageAsync()).Invites.Single().Id);
        Assert.Empty((await guests[0].GuildPageAsync()).Invites);
        Assert.Equal(4, (await ann.HomeAsync()).Invited.Length);
        await RefusedAsync(SocialErrorCodes.TooManyInvites, () => bob.InviteAsync(guests[4].Code));
        await RefusedAsync(SocialErrorCodes.TooManyInvites, () => bob.InviteAsync(FriendCode.New()));
        await RefusedAsync(SocialErrorCodes.AlreadyInvited, () => bob.InviteAsync(guests[0].Code));
        Assert.True((await guests[0].JoinAsync(home)).Joined);
        await server.LongAgoAsync(TimeSpan.FromDays(5), ann, guests[1]);
        Assert.Empty((await guests[1].GuildPageAsync()).Invites);
        Assert.Empty((await ann.HomeAsync()).Invited);
        Assert.NotNull((await ann.InviteAsync(guests[1].Code)).Invited);

        // Seven questions of one player.
        for (var i = 0; i < 7; i++) await guests[4].JoinAsync(await (await server.GuestAsync()).FoundAsync());
        await RefusedAsync(SocialErrorCodes.TooManySent, () => guests[4].JoinAsync(home));
        Assert.Equal(7, (await guests[4].GuildPageAsync()).Asked.Length);
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>Asking and inviting is a yes of both, in either order. A no is not told to anybody.</summary>
    [Fact]
    public async Task BothSidesAndANo()
    {
        var ann = await server.GuestAsync();
        var home = await ann.FoundAsync();
        var (bob, cid) = (await server.GuestAsync(), await server.GuestAsync());
        await bob.JoinAsync(home);
        Assert.Equivalent(new InviteToGuildReply { Joined = true }, await ann.InviteAsync(bob.Code), strict: true);
        Assert.Equal(2, (await bob.HomeAsync()).Members.Length);
        await cid.JoinAsync(home);
        var before = await cid.TimelessPageAsync();
        await bob.LeaveGuildAsync();
        var entry = (await ann.HomeAsync()).Asking.Single().Id;
        await ann.DeclineMemberAsync(entry);
        Assert.Empty((await ann.HomeAsync()).Asking);
        before.Asked[0].Guild.Members = 1;
        Assert.Equivalent(before, await cid.TimelessPageAsync(), strict: true);
        await RefusedAsync(SocialErrorCodes.AlreadyAsked, () => cid.JoinAsync(home));
        await RefusedAsync(ErrorCodes.NotFound, () => ann.AcceptMemberAsync(entry));
        // Both changed their mind.
        Assert.True((await ann.InviteAsync(cid.Code)).Joined);
    }

    /// <summary>Whoever is in a guild has asked for no other one: an old question must not bring anybody there later.</summary>
    [Fact]
    public async Task ComingInEndsAllQuestions()
    {
        var (ann, open, closed) = (await server.GuestAsync(), await server.GuestAsync(), await server.GuestAsync());
        var (asked, opened, shut) = (await ann.FoundAsync(), await open.FoundAsync(open: true), await closed.FoundAsync());
        foreach (var comeIn in new Func<FriendPlayer, Task>[]
        {
            bob => bob.JoinAsync(opened), bob => bob.FoundAsync(),
            async bob => { await bob.JoinAsync(shut); await closed.AcceptMemberAsync((await closed.HomeAsync()).Asking.Single().Id); },
            async bob => { await bob.JoinAsync(shut); Assert.True((await closed.InviteAsync(bob.Code)).Joined); },
        })
        {
            var bob = await server.GuestAsync();
            await bob.JoinAsync(asked);
            await comeIn(bob);
            Assert.Empty((await bob.GuildPageAsync()).Asked);
            await bob.LeaveGuildAsync();
            await server.LongAgoAsync(TimeSpan.FromHours(10), bob);
            Assert.Empty((await ann.HomeAsync()).Asking);
            var invited = await ann.InviteAsync(bob.Code);
            Assert.Equal((false, true), (invited.Joined, invited.Invited != null));
            Assert.Null((await bob.GuildPageAsync()).Guild);
        }
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>The guild forgets it, the player can ask again, and nothing tells whether the guild had said no.</summary>
    [Fact]
    public async Task ARequestCanBeTakenBack()
    {
        foreach (var declined in new[] { false, true })
        {
            var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
            var guild = await ann.FoundAsync();
            await bob.JoinAsync(guild);
            var entry = (await bob.GuildPageAsync()).Asked.Single().Id;
            if (declined) await ann.DeclineMemberAsync(entry);
            Assert.Equal(guild.Id, (await bob.TakeBackRequestAsync(entry)).GuildId);
            Assert.Empty((await bob.GuildPageAsync()).Asked);
            Assert.Empty((await ann.HomeAsync()).Asking);
            await RefusedAsync(ErrorCodes.NotFound, () => bob.TakeBackRequestAsync(entry));
            await RefusedAsync(ErrorCodes.NotFound, () => ann.AcceptMemberAsync(entry));
            // It does not count among those that a player can have. Seven others can be asked.
            for (var i = 0; i < 6; i++) await bob.JoinAsync(await (await server.GuestAsync()).FoundAsync());
            Assert.False((await bob.JoinAsync(guild)).Joined);
            var again = (await bob.GuildPageAsync()).Asked.Single(one => one.Guild.Id == guild.Id);
            Assert.NotEqual(entry, again.Id);
            await RefusedAsync(SocialErrorCodes.AlreadyAsked, () => bob.JoinAsync(guild));
            Assert.Equal(declined ? [] : [again.Id], (await ann.HomeAsync()).Asking.Select(one => one.Id));
            // Taken back once more, an invitation is only an invitation.
            await bob.TakeBackRequestAsync(again.Id);
            Assert.NotNull((await ann.InviteAsync(bob.Code)).Invited);
            Assert.Single((await bob.GuildPageAsync()).Invites);
            Assert.True((await bob.JoinAsync(guild)).Joined);
        }
        var late = await server.GuestAsync();
        await late.JoinAsync(await (await server.GuestAsync()).FoundAsync());
        var old = (await late.GuildPageAsync()).Asked.Single().Id;
        await server.LongAgoAsync(TimeSpan.FromDays(5), late);
        await RefusedAsync(ErrorCodes.NotFound, () => late.TakeBackRequestAsync(old));
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>Whose code it is: not when it is that of a member, of somebody invited from a list, or a new one of somebody invited before.</summary>
    [Fact]
    public async Task ACodeNeverTellsWhoseItIs()
    {
        var all = await server.GuildAsync(2);
        var ann = all[0];
        var (cid, dan) = (await server.GuestAsync(), await server.GuestAsync());
        var fromList = (await ann.InvitePersonAsync(await ann.MetAsync(cid))).Invited!;
        Assert.Equal(cid.Tag, fromList.Tag);
        foreach (var code in new[] { all[1].Code, cid.Code, FriendCode.New() })
        {
            var one = (await ann.InviteAsync(code)).Invited!;
            Assert.Equal((code, 0), (one.Code, one.Tag));
            Assert.Contains((await ann.HomeAsync()).Invited, shown => (shown.Id, shown.Code, shown.Tag, shown.EndsAtMs) == (one.Id, code, 0, one.EndsAtMs));
            await RefusedAsync(SocialErrorCodes.AlreadyInvited, () => ann.InviteAsync(code));
        }
        Assert.Single((await cid.GuildPageAsync()).Invites);
        await RefusedAsync(SocialErrorCodes.AlreadyInvited, async () => await ann.InvitePersonAsync(await ann.MetAsync(cid)));

        var eve = await server.GuestAsync();
        await eve.FoundAsync();
        await eve.InviteAsync(dan.Code);
        var next = FriendCode.New();
        await ExecuteAsync(server.Database, "UPDATE friend_books SET code = @code WHERE player_id = @me", ("me", dan.Id), ("code", next));
        Assert.Equal(next, (await eve.InviteAsync(next)).Invited!.Code);
        Assert.Single((await dan.GuildPageAsync()).Invites);

        // Fay asked, could not be in a guild when she was invited, and her question has run out since.
        var fay = await server.GuestAsync();
        await fay.JoinAsync((await eve.HomeAsync()).Info);
        fay.Is(AgeBand.Child);
        await eve.InviteAsync(fay.Code);
        fay.Is(AgeBand.Adult);
        await ExecuteAsync(server.Database, "UPDATE guild_requests SET asked_at = asked_at - interval '5 days' WHERE player_id = @me", ("me", fay.Id));
        next = FriendCode.New();
        await ExecuteAsync(server.Database, "UPDATE friend_books SET code = @code WHERE player_id = @me", ("me", fay.Id), ("code", next));
        Assert.Equal(next, (await eve.InviteAsync(next)).Invited!.Code);
    }

    /// <summary>A dead invitation is not in the way of somebody who asks.</summary>
    [Fact]
    public async Task WhoeverAskedComesInAlsoWithADeadInvitation()
    {
        var all = await server.GuildAsync(2, officers: 1);
        var guest = await server.GuestAsync();
        await all[1].InviteAsync(guest.Code);
        await all[0].MakeOfficerAsync(all[1], false);
        Assert.False((await guest.JoinAsync((await all[0].HomeAsync()).Info)).Joined);
        Assert.True((await all[0].InviteAsync(guest.Code)).Joined);
    }

    /// <summary>While a call waits for its locks, what it had found becomes another thing. It must look again.</summary>
    [Fact]
    public async Task EverythingIsReadAgainUnderTheLock()
    {
        // The invitation that Bob declines is gone, and the same guild has invited him again.
        var (ann, bob, cid) = (await server.GuestAsync(), await server.GuestAsync(), await server.GuestAsync());
        await ann.FoundAsync();
        await ann.InviteAsync(bob.Code);
        var letter = (await bob.GuildPageAsync()).Invites.Single().Id;
        await RefusedAsync(ErrorCodes.NotFound, () => MeanwhileAsync(bob, () => bob.DeclineInviteAsync(letter), "UPDATE guild_invites SET id = gen_random_uuid() WHERE player_id = @me"));
        Assert.Single((await bob.GuildPageAsync()).Invites);
        // Cid gets another code while Ann invites with the old one: that is one that nobody has now.
        var old = cid.Code;
        InviteToGuildReply? answer = null;
        await MeanwhileAsync(cid, async () => answer = await ann.InviteAsync(old), $"UPDATE friend_books SET code = '{FriendCode.New()}' WHERE player_id = @me");
        Assert.Equal((old, 0), (answer!.Invited!.Code, answer.Invited.Tag));
        Assert.Empty((await cid.GuildPageAsync()).Invites);

        // Has the lock of the player, waits until the call waits for it, and then changes something.
        async Task MeanwhileAsync(FriendPlayer player, Func<Task> call, string sql)
        {
            await using var other = new NpgsqlConnection(server.Database + ";Pooling=false");
            await other.OpenAsync();
            await RunAsync("BEGIN");
            await RunAsync("SELECT FROM friend_books WHERE player_id = @me FOR UPDATE");
            var calling = call();
            while (!calling.IsCompleted && await ScalarAsync<long>(server.Database, "SELECT count(*) FROM pg_locks l JOIN pg_stat_activity a USING (pid) WHERE NOT granted AND a.datname = current_database()") == 0) await Task.Delay(20);
            await RunAsync(sql);
            await RunAsync("COMMIT");
            await calling;

            async Task RunAsync(string text)
            {
                await using var run = new NpgsqlCommand(text, other);
                if (text.Contains("@me", StringComparison.Ordinal)) run.Parameters.AddWithValue("me", player.Id);
                await run.ExecuteNonQueryAsync();
            }
        }
    }

    /// <summary>Somebody who may not invite any more has invited nobody, but the guild does not get the places back.</summary>
    [Fact]
    public async Task TheInvitationsOfAnOfficerEndWithTheRole()
    {
        var all = await server.GuildAsync(3, officers: 1);
        var (ann, bob) = (all[0], all[1]);
        var guest = await server.GuestAsync();
        await bob.InviteAsync(guest.Code);
        var invitation = (await guest.GuildPageAsync()).Invites.Single();
        await ann.MakeOfficerAsync(bob, false);
        Assert.Empty((await guest.GuildPageAsync()).Invites);
        await RefusedAsync(ErrorCodes.NotFound, () => guest.DeclineInviteAsync(invitation.Id));
        Assert.False((await guest.JoinAsync(invitation.Guild)).Joined);
    }

    /// <summary>
    /// Whoever cannot or does not want to be invited: the officer gets the answer, the page and the next answers that somebody
    /// gives who only does not come. Also for a code that nobody has.
    /// </summary>
    [Fact]
    public async Task NobodyLearnsWhyAnInvitedOneDoesNotCome()
    {
        var closes = new (string Name, Func<FriendPlayer, FriendPlayer, Task> Close)[]
        {
            ("nothing", (_, _) => Task.CompletedTask), ("child", (bob, _) => Is(bob, AgeBand.Child)), ("young", (bob, _) => Is(bob, AgeBand.YoungTeen)), ("unknown", (bob, _) => Is(bob, null)),
            ("rank", (bob, _) => RankAsync(bob, 18)), ("leaves", (bob, _) => bob.LeaveAccountAsync()), ("deletion", (bob, _) => Is(bob, AgeBand.Adult, Leaving)),
            ("blocks", async (bob, ann) => await bob.BlockAsync(await bob.MetAsync(ann))), ("in a guild", (bob, _) => bob.FoundAsync()),
            ("waits", async (bob, _) => { await bob.FoundAsync(); await bob.LeaveGuildAsync(); }),
            ("too many", async (bob, _) => { for (var i = 0; i < 3; i++) { var one = await server.GuestAsync(); await one.FoundAsync(); await one.InviteAsync(bob.Code); } }),
        };
        foreach (var (name, close) in closes)
        {
            var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
            await ann.FoundAsync();
            await close(bob, ann);
            var code = bob.Code;
            var one = (await ann.InviteAsync(code)).Invited;
            Assert.True(one != null, name);
            Assert.Equal((code, 0), (one.Code, one.Tag));
            var nobody = (await ann.InviteAsync(FriendCode.New())).Invited!;
            Assert.InRange(nobody.EndsAtMs - one.EndsAtMs, 0, 60_000);
            Assert.Equivalent(new[] { one, nobody }, (await ann.HomeAsync()).Invited, strict: true);
            foreach (var again in new[] { code, nobody.Code }) await RefusedAsync(SocialErrorCodes.AlreadyInvited, () => ann.InviteAsync(again));
            // The one it is about sees it only when it is of use, or later when that changes.
            bob.Is(AgeBand.Adult);
            await RankAsync(bob, 19);
            var letters = (await bob.GuildPageAsync()).Invites;
            Assert.Equal((name, name switch { "nothing" or "in a guild" or "waits" => 1, "too many" => 3, _ => 0 }), (name, letters.Length));
            var home = (await ann.HomeAsync()).Info.Id;
            Assert.Equal(name is "nothing" or "in a guild" or "waits", letters.Any(letter => letter.Guild.Id == home));
        }

        static Task Is(FriendPlayer player, AgeBand? band, DeletionState? deletion = null)
        {
            player.Is(band, deletion: deletion);
            return Task.CompletedTask;
        }
    }

    /// <summary>One that was made during a block stays hidden after it, as a friend request does. Else it would come out of nowhere.</summary>
    [Fact]
    public async Task AnInvitationFromDuringABlockNeverShows()
    {
        var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
        await ann.FoundAsync();
        var block = await bob.BlockAsync(await bob.MetAsync(ann));
        await ann.InviteAsync(bob.Code);
        await bob.UnblockAsync(block.Id);
        Assert.Empty((await bob.GuildPageAsync()).Invites);
    }

    /// <summary>Asking again as the first call after the old request ran out, before anybody took it away.</summary>
    [Fact]
    public async Task AskingAgainIsANewRequest()
    {
        var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
        var guild = await ann.FoundAsync();
        await bob.JoinAsync(guild);
        var old = (await bob.GuildPageAsync()).Asked.Single().Id;
        await server.LongAgoAsync(TimeSpan.FromDays(5), bob);
        var again = await bob.JoinAsync(guild);
        var asked = (await bob.GuildPageAsync()).Asked.Single();
        Assert.NotEqual(old, asked.Id);
        Assert.InRange(asked.EndsAtMs - again.EndsAtMs, -1_000, 1_000);
        await ann.AcceptMemberAsync(asked.Id);
    }

    /// <summary>A block after the invitation hides it, and taking it back shows it again. Membership stays as it is, and nobody is told.</summary>
    [Fact]
    public async Task ABlockAndAGuild()
    {
        var ann = await server.GuestAsync();
        var bob = await server.GuestAsync();
        var home = await ann.FoundAsync();
        await ann.InviteAsync(bob.Code);
        var before = await ann.TimelessPageAsync();
        var letter = (await bob.GuildPageAsync()).Invites.Single().Id;
        var block = await bob.BlockAsync(await bob.MetAsync(ann));
        Assert.Empty((await bob.GuildPageAsync()).Invites);
        await RefusedAsync(ErrorCodes.NotFound, () => bob.DeclineInviteAsync(letter));
        Assert.Equivalent(before, await ann.TimelessPageAsync(), strict: true);
        await bob.UnblockAsync(block.Id);
        Assert.Equal(letter, (await bob.GuildPageAsync()).Invites.Single().Id);
        Assert.True((await bob.JoinAsync(home)).Joined);
        var together = await ann.TimelessPageAsync();
        await bob.BlockAsync(await bob.MetAsync(ann));
        Assert.Equivalent(together, await ann.TimelessPageAsync(), strict: true);
        Assert.Equal(2, (await bob.HomeAsync()).Members.Length);
    }

    /// <summary>Whoever asked and cannot come any more is not in the list, and gives the answer of an entry that never was.</summary>
    [Fact]
    public async Task WhoeverCannotComeIsNotAsking()
    {
        foreach (var close in new Func<FriendPlayer, Task>[]
        {
            bob => { bob.Is(AgeBand.Child); return Task.CompletedTask; }, bob => RankAsync(bob, 18), bob => bob.FoundAsync(),
            async bob => { await bob.FoundAsync(); await bob.LeaveGuildAsync(); },
        })
        {
            var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
            await bob.JoinAsync(await ann.FoundAsync());
            var entry = (await ann.HomeAsync()).Asking.Single().Id;
            await close(bob);
            Assert.Empty((await ann.HomeAsync()).Asking);
            await RefusedAsync(ErrorCodes.NotFound, () => ann.AcceptMemberAsync(entry));
            await RefusedAsync(ErrorCodes.NotFound, () => ann.DeclineMemberAsync(entry));
        }
    }

    /// <summary>An old entry of a friend who is closed by now must not be worth more than one that never was.</summary>
    [Fact]
    public async Task AFriendWhoIsClosedCannotBeInvitedFromTheList()
    {
        var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
        await ann.FoundAsync();
        await ann.BefriendAsync(bob);
        var entry = (await ann.LookAsync()).Friends.Single().Id;
        bob.Is(AgeBand.Child);
        await RefusedAsync(ErrorCodes.NotFound, () => ann.InvitePersonAsync(entry));
        bob.Is(AgeBand.Adult);
        Assert.Equal(bob.Tag, (await ann.InvitePersonAsync(entry)).Invited!.Tag);
        Assert.Single((await bob.GuildPageAsync()).Invites);
    }

    /// <summary>The database gets the same questions, whoever has the code and whatever is wrong with them.</summary>
    [Fact]
    public async Task TheSameStatementsForEverybodyWhoDoesNotCome()
    {
        var asked = new ConcurrentQueue<string>();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == "Npgsql",
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if ((activity.GetTagItem("db.query.text") ?? activity.GetTagItem("db.statement")) is string sql) asked.Enqueue(sql);
            },
        };
        ActivitySource.AddActivityListener(listener);
        var all = new List<string[]>();
        foreach (var close in new Func<FriendPlayer, FriendPlayer, Task>[]
        {
            (_, _) => Task.CompletedTask, (bob, _) => { bob.Is(AgeBand.Child); return Task.CompletedTask; }, (bob, _) => RankAsync(bob, 2),
            async (bob, ann) => await bob.BlockAsync(await bob.MetAsync(ann)), (bob, _) => bob.FoundAsync(),
            async (bob, ann) => await ann.InvitePersonAsync(await ann.MetAsync(bob)),
            async (bob, ann) => { await ann.InvitePersonAsync(await ann.MetAsync(bob)); await bob.JoinAsync((await ann.HomeAsync()).Info); },
        })
        {
            var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
            var guild = (await ann.FoundAsync()).Id;
            await close(bob, ann);
            foreach (var code in new[] { bob.Code, FriendCode.New() })
            {
                asked.Clear();
                Assert.NotNull((await ann.Guilds.InviteToGuild(new() { RequestId = Guid.NewGuid(), Code = code, GuildId = guild })).Invited);
                all.Add([.. asked]);
            }
        }
        Assert.True(all[0].Length > 20, $"only {all[0].Length}");
        Assert.All(all, one => Assert.Equal(all[0], one));
    }

    /// <summary>No id of a player in anything that a phone gets.</summary>
    [Fact]
    public async Task NoIdOfAnotherPlayerGoesOut()
    {
        var all = await server.GuildAsync(3, officers: 1);
        var guest = await server.GuestAsync();
        var second = await server.GuestAsync();
        await guest.JoinAsync((await all[0].HomeAsync()).Info);
        var invited = await all[0].InvitePersonAsync(await all[0].MetAsync(second));
        var options = MessagePack.MessagePackSerializerOptions.Standard;
        foreach (var bytes in new[]
        {
            MessagePack.MessagePackSerializer.Serialize(await all[1].GuildPageAsync(), options), MessagePack.MessagePackSerializer.Serialize(invited, options),
            MessagePack.MessagePackSerializer.Serialize(await second.GuildPageAsync(), options), MessagePack.MessagePackSerializer.Serialize(await guest.SearchAsync(""), options),
        })
        {
            var text = MessagePack.MessagePackSerializer.ConvertToJson(bytes, options);
            foreach (var player in all.Append(guest).Append(second)) Assert.DoesNotContain(player.Id.ToString(), text, StringComparison.OrdinalIgnoreCase);
        }
    }

    /// <summary>Somebody who left and came back is another entry: an old page cannot throw them out.</summary>
    [Fact]
    public async Task AnOldEntryIsWorthNothing()
    {
        var all = await server.GuildAsync(2, open: true);
        var old = await all[0].MemberAsync(all[1]);
        await all[1].LeaveGuildAsync();
        await server.LongAgoAsync(TimeSpan.FromHours(10), all[1]);
        await all[1].JoinAsync((await all[0].HomeAsync()).Info);
        await RefusedAsync(ErrorCodes.NotFound, async () => await all[0].Guilds.RemoveMember(Of(old)));
        // And one that is new, not something about the player.
        Assert.DoesNotContain(await all[0].MemberAsync(all[1]), new[] { old, all[1].Id });
    }

    /// <summary>Many want into one guild for which enough are waiting. The test holds the places, so no speed counts.</summary>
    [Fact]
    public async Task OnlyAFewWaitForOneGuild()
    {
        var guild = await (await server.GuestAsync()).FoundAsync(open: true);
        var many = await server.GuestsAsync(5);
        var requests = many.Select(_ => Join(guild)).ToArray();
        var places = server.Server.Services.GetRequiredService<FriendPlaces>();
        var held = Enumerable.Range(0, FriendPlaces.ForEachPlayer).Select(_ => places.Take(guild.Id)).ToArray();
        for (var i = 0; i < many.Length; i++) await BusyAsync(async () => await many[i].Guilds.JoinGuild(requests[i]));
        foreach (var place in held) place.Dispose();
        for (var i = 0; i < many.Length; i++) Assert.True((await many[i].Guilds.JoinGuild(requests[i])).Joined);
    }

    /// <summary>How busy a code is must not tell the officer whether somebody has it.</summary>
    [Fact]
    public async Task ACodeThatNobodyHasIsAsBusy()
    {
        var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
        await ann.FoundAsync();
        var places = server.Server.Services.GetRequiredService<FriendPlaces>();
        foreach (var code in new[] { bob.Code, FriendCode.New() })
        {
            var held = Enumerable.Range(0, FriendPlaces.ForEachPlayer).Select(_ => places.TakeForCode(code)).ToArray();
            await BusyAsync(() => ann.InviteAsync(code));
            foreach (var place in held) place.Dispose();
            var others = Enumerable.Range(0, FriendPlaces.ForEachPlayer).Select(_ => places.Take(bob.Id)).ToArray();
            Assert.NotNull((await ann.InviteAsync(code)).Invited);
            foreach (var place in others) place.Dispose();
        }
    }

    /// <summary>The page is one moment, whatever happens while it is read.</summary>
    [Fact]
    public async Task OneMomentForTheWholeLook()
    {
        var all = await server.GuildAsync(2);
        var guest = await server.GuestAsync();
        await guest.JoinAsync((await all[0].HomeAsync()).Info);
        var asking = (await all[0].HomeAsync()).Asking.Single();
        var knobs = server.Server.Services.GetRequiredService<FriendKnobs>();
        // Between the guild and what the one who asks has to do with guilds.
        knobs.Meanwhile = async () => await all[0].GuildsOnSecondPhone.AcceptMember(Of(asking.Id));
        var page = await all[0].HomeAsync();
        Assert.Null(knobs.Meanwhile);
        Assert.Equal((2, 1), (page.Members.Length, page.Asking.Length));
        page = await all[0].HomeAsync();
        Assert.Equal((3, 0), (page.Members.Length, page.Asking.Length));
    }

    private static Task BusyAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, call);

    /// <summary>Two reports a day, one for the same words. An admin sees the words as they were, and takes the name away.</summary>
    [Fact]
    public async Task ReportsAndAReset()
    {
        var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
        var guild = await ann.FoundAsync(about: "bad words");
        Assert.Equal(guild.Id, (await bob.ReportAsync(guild)).GuildId);
        await bob.ReportAsync(guild, GuildReportReason.About); // the same words again: one report
        await ann.EditAsync(about: "worse words");
        var worse = (await ann.HomeAsync()).Info;
        await bob.ReportAsync(worse, GuildReportReason.About);
        var third = await (await server.GuestAsync()).FoundAsync();
        await RefusedAsync(SocialErrorCodes.TooManyReports, () => bob.ReportAsync(third));
        await ExecuteAsync(server.Database, "UPDATE guild_reports SET day = day - 1 WHERE by_id = @me", ("me", bob.Id));
        await bob.ReportAsync(third);

        await using var connection = new NpgsqlConnection(server.Database);
        await connection.OpenAsync();
        NpgsqlCommand Command(string sql) => new(sql, connection);
        await using var scope = server.Server.Services.CreateAsyncScope();
        var names = scope.ServiceProvider.GetRequiredService<GuildNames>();
        var open = await names.OpenReportsAsync(Command, 50, default);
        Assert.Equal([(guild.Id, 1, guild.Name, "bad words"), (guild.Id, 2, guild.Name, "worse words"), (third.Id, 1, third.Name, "")], open.Select(one => (one.Guild, one.Reason, one.Name, one.About)));
        Assert.Equal([open[0].Id], (await names.OpenReportsAsync(Command, 1, default)).Select(one => one.Id));
        Assert.True(await GuildNames.CloseReportAsync(Command, open[2].Id, default));
        Assert.False(await GuildNames.CloseReportAsync(Command, open[2].Id, default));

        Assert.False(await ResetAsync(guild.Id, guild.Mark)); // other words than those that were seen
        Assert.False(await ResetAsync(Guid.NewGuid(), guild.Mark));
        Assert.True(await ResetAsync(guild.Id, worse.Mark));
        Assert.Empty(await names.OpenReportsAsync(Command, 50, default));
        var page = await ann.HomeAsync();
        Assert.Matches("^Guild [0-9]{6}$", page.Info.Name);
        Assert.Equal("", page.Info.About);
        Assert.NotEqual(worse.Mark, page.Info.Mark);
        Assert.InRange(page.EditFromMs, DateTimeOffset.UtcNow.AddDays(6).AddMinutes(-2).ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.AddDays(6).AddMinutes(1).ToUnixTimeMilliseconds());
        Assert.Equal((guild.Name, "worse words", "admin 7"), (await ScalarAsync<string>(server.Database, "SELECT name FROM guild_resets WHERE guild_id = @g", ("g", guild.Id)),
            await ScalarAsync<string>(server.Database, "SELECT about FROM guild_resets WHERE guild_id = @g", ("g", guild.Id)), await ScalarAsync<string>(server.Database, "SELECT by_admin FROM guild_resets WHERE guild_id = @g", ("g", guild.Id))));
        // The leader can still open the guild, but not write. The old name is free, so it cannot be blocked by a reset.
        await ann.EditAsync(open: true);
        foreach (var edit in new Func<Task>[] { () => ann.EditAsync(name: guild.Name), () => ann.EditAsync(about: "x") }) await RefusedAsync(SocialErrorCodes.EditWait, edit);
        Assert.Equal(guild.Id, (await bob.SearchAsync(page.Info.Name)).Single().Id);
        await server.LongAgoAsync(TimeSpan.FromDays(6), ann);
        await ann.EditAsync(name: GuildSamples.NewName());
        Assert.Equal(0, (await ann.HomeAsync()).EditFromMs);

        async Task<bool> ResetAsync(Guid id, Guid seen)
        {
            await using var transaction = await connection.BeginTransactionAsync();
            var done = await names.ResetAsync(sql => new(sql, connection, transaction), id, seen, "admin 7", default);
            await transaction.CommitAsync();
            return done;
        }
    }

    private static async Task SetOfficerAsync(FriendPlayer player, Guid entry, bool officer) => await player.Guilds.SetOfficer(new() { RequestId = Guid.NewGuid(), EntryId = entry, Officer = officer });

    private Task RankAsync(FriendPlayer player, int rank) => ExecuteAsync(server.Database, "UPDATE players SET rank = @rank WHERE id = @me", ("me", player.Id), ("rank", rank));
}
