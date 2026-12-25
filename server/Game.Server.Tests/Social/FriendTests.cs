using System.Text.Json;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Privacy;
using Game.Server.Social;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Social.FriendPlayer;

namespace Game.Server.Tests.Social;

/// <summary>Friends through the real server, with two servers on one database.</summary>
[Collection(ServerTests.Name)]
public sealed class FriendTests(FriendServer server) : IClassFixture<FriendServer>
{
    private static readonly DeletionState Leaving = new(DateTimeOffset.UtcNow.AddDays(9), DateTimeOffset.UtcNow.AddDays(10), false, false);

    [Fact]
    public async Task EveryFieldOfTheLists()
    {
        var (ann, bob, cid, dan) = (await server.PlayerAsync(23), await server.PlayerAsync(31), await server.PlayerAsync(44), await server.PlayerAsync(52));
        var empty = await ann.LookAsync();
        Assert.Equal((ann.Code, 2, 0, 0, 0, 0, 0), (empty.Code, empty.MostFriends, empty.Friends.Length, empty.Waiting.Length, empty.Sent.Length, empty.Blocked.Length, empty.Met.Length));

        Assert.Equal((0, 4, 0L), (empty.SentCount, empty.MostSent, empty.NextSendMs));

        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var sent = (await ann.AskAsync(bob.Code)).Sent!;
        Assert.Equal((bob.Code, 0, 5 * 86_400_000L), (sent.Code, sent.Tag, sent.EndsAtMs - sent.AtMs));
        AssertNow(sent.AtMs);
        await cid.AskAsync(ann.Code);
        await ann.FightAsync(dan);

        var page = await ann.LookAsync();
        Assert.Equal((sent.Id, bob.Code, 0, sent.AtMs, sent.EndsAtMs), Assert.Single(page.Sent) is var s ? (s.Id, s.Code, s.Tag, s.AtMs, s.EndsAtMs) : default);
        Assert.Equal((cid.Tag, 44), Assert.Single(page.Waiting) is var w ? (w.Tag, w.Rank) : default);
        var met = Assert.Single(page.Met);
        Assert.Equal((dan.Tag, false), (met.Tag, met.IsFriend));
        AssertNow(met.AtMs);
        Assert.Empty(page.Friends);
        AssertNow(page.NowMs);
        Assert.Equal((1, 4, 0L), (page.SentCount, page.MostSent, page.NextSendMs));

        // Bob sees who asks, and never by which code.
        var waiting = Assert.Single((await bob.LookAsync()).Waiting);
        Assert.Equal((ann.Tag, 23), (waiting.Tag, waiting.Rank));
        var friend = await bob.AcceptAsync(waiting.Id);
        Assert.Equal((ann.Tag, 23, true), (friend.Tag, friend.Rank, friend.Online));
        AssertNow(friend.SinceMs);
        var (atBob, atAnn) = (Assert.Single((await bob.LookAsync()).Friends), Assert.Single((await ann.LookAsync()).Friends));
        Assert.Equivalent(friend, atBob, strict: true);
        Assert.Equal((friend.Id, bob.Tag, 31, true, friend.SinceMs), (atAnn.Id, atAnn.Tag, atAnn.Rank, atAnn.Online, atAnn.SinceMs));
        Assert.Empty((await ann.LookAsync()).Sent);
        Assert.Empty((await bob.LookAsync()).Waiting);

        // After a battle the tag was seen already, so it is told, and no code is.
        var asked = (await ann.AskMetAsync(met.Id)).Sent!;
        Assert.Equal(("", dan.Tag, 5 * 86_400_000L), (asked.Code, asked.Tag, asked.EndsAtMs - asked.AtMs));
        Assert.Equivalent(asked, Assert.Single((await ann.LookAsync()).Sent), strict: true);
        await ann.FightAsync(bob);
        Assert.Equal([(bob.Tag, true), (dan.Tag, false)], (await ann.LookAsync()).Met.Select(m => (m.Tag, m.IsFriend)));

        var block = await ann.BlockAsync(Assert.Single((await ann.LookAsync()).Waiting).Id);
        Assert.Equal(cid.Tag, block.Tag);
        AssertNow(block.AtMs);
        Assert.Equivalent(block, Assert.Single((await ann.LookAsync()).Blocked), strict: true);

        void AssertNow(long ms) => Assert.InRange(ms, before, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
    }

    [Fact]
    public async Task OnlineOnlyForFriendsAndOnlyForAWhile()
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await ann.BefriendAsync(bob);
        Assert.True(Assert.Single((await ann.LookAsync()).Friends).Online);
        await server.LaterAsync(TimeSpan.FromMinutes(7.9), bob);
        Assert.True(Assert.Single((await ann.LookAsync()).Friends).Online);
        await server.LaterAsync(TimeSpan.FromMinutes(0.1), bob);
        Assert.False(Assert.Single((await ann.LookAsync()).Friends).Online);
        Assert.True(Assert.Single((await bob.LookAsync()).Friends).Online);
        var here = await bob.Friends.SayHere(new() { RequestId = Guid.NewGuid() });
        Assert.Equal((bob.Code, 4 * 60_000L), (here.Code, here.RepeatAfterMs));
        Assert.True(Assert.Single((await ann.LookAsync()).Friends).Online);
    }

    /// <summary>One of the two servers is days ahead or behind, and nothing ends too early or lives too long.</summary>
    [Fact]
    public async Task TheClockOfAServerDoesNotCount()
    {
        var clock = server.Second.Services.GetRequiredService<Daily.DailyKnobs>();
        try
        {
            foreach (var days in new[] { 40, -40 })
            {
                clock.Off = TimeSpan.FromDays(days);
                var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
                await ann.AskAsync(bob.Code);
                var met = await ann.MetAsync(cid);
                var sent = (await bob.OnSecondPhone.AskFriend(new() { RequestId = Guid.NewGuid(), Code = cid.Code })).Sent!;
                Assert.InRange(sent.AtMs, DateTimeOffset.UtcNow.AddHours(-1).ToUnixTimeMilliseconds(), DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
                Assert.Equal((1, met), ((await bob.OnSecondPhone.GetFriends()).Waiting.Length, (await ann.OnSecondPhone.GetFriends()).Met.Single().Id));
                Assert.True((await bob.OnSecondPhone.AcceptFriend(Entry((await bob.LookAsync()).Waiting.Single().Id))).Online);
                Assert.Equal(met, (await ann.SecondPhone.Service<ITestBattleService>().End(new() { Others = [cid.Id] })).People.Single().Id);
            }
        }
        finally
        {
            clock.Off = TimeSpan.Zero;
        }
    }

    /// <summary>
    /// The same story with everybody who cannot be asked, and with one who only does not answer. Every answer and every page of
    /// the one who asks is the same, and the other one sees something only in the last case.
    /// </summary>
    [Fact]
    public async Task NobodyLearnsWhyThereIsNoAnswer()
    {
        var stories = new Dictionary<string, Func<FriendPlayer, FriendPlayer, Task>>
        {
            ["does not answer"] = (_, _) => Task.CompletedTask,
            ["no such code"] = (_, other) => ChangeCodeAsync(other),
            ["child"] = (_, other) => IsAsync(() => other.Is(AgeBand.Child)),
            ["too young for this server"] = (_, other) => IsAsync(() => other.Is(AgeBand.YoungTeen)),
            ["age unknown"] = (_, other) => IsAsync(() => other.Is(null)),
            ["stage not won"] = (_, other) => IsAsync(() => other.Is(AgeBand.Adult, won: "2-2")),
            ["leaves"] = (_, other) => IsAsync(() => other.Is(AgeBand.Adult, deletion: Leaving)),
            ["is gone"] = (_, other) => IsAsync(() => other.Is(AgeBand.Adult, deletion: Leaving with { IsDone = true })),
            ["blocks"] = async (me, other) => await other.BlockAsync(await other.MetAsync(me)),
            ["child that blocks"] = async (me, other) =>
            {
                await other.BlockAsync(await other.MetAsync(me));
                other.Is(AgeBand.Child);
            },
            ["full"] = async (_, other) =>
            {
                foreach (var friend in await server.PlayersAsync(2)) await friend.BefriendAsync(other);
            },
            ["has too many requests"] = async (_, other) =>
            {
                foreach (var asks in await server.PlayersAsync(3)) await asks.AskAsync(other.Code);
            },
            ["had declined"] = async (me, other) =>
            {
                await me.AskAsync(other.Code);
                await other.DeclineAsync((await other.LookAsync()).Waiting.Single().Id);
                await server.LaterAsync(TimeSpan.FromDays(5), me);
            },
        };
        string? first = null;
        foreach (var (name, prepare) in stories)
        {
            var (me, other, third) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
            await prepare(me, other);
            var seen = name is "child" or "too young for this server" or "age unknown" or "stage not won" or "leaves" or "is gone" or "child that blocks" ? null : await other.LookAsync();
            var told = new List<string>();
            await TellAsync(() => me.AskAsync(other.Code));
            await TellAsync(() => me.AskAsync(other.Code.ToLowerInvariant()));
            await TellAsync(() => me.AskAsync(third.Code));
            await server.LaterAsync(TimeSpan.FromDays(4.9), me);
            await TellAsync(() => me.AskAsync(other.Code));
            await server.LaterAsync(TimeSpan.FromDays(0.1), me);
            await TellAsync(() => me.AskAsync(other.Code));
            for (var i = 0; i < 4; i++) await TellAsync(() => me.AskAsync(FriendCode.New()));

            var all = string.Join("\n", told);
            first ??= all;
            Assert.True(first == all, $"{name}\n{all}\nbut\n{first}");
            if (seen != null) Assert.Equal(name == "does not answer" || name == "had declined" ? 1 : 0, (await other.LookAsync()).Waiting.Length - seen.Waiting.Length);
            Assert.True(all.Contains(SocialErrorCodes.TooManySent, StringComparison.Ordinal), all);
            Assert.Contains(SocialErrorCodes.AlreadyAsked, all);

            async Task TellAsync(Func<Task<AskFriendReply>> ask)
            {
                try
                {
                    told.Add(Plain(await ask()));
                }
                catch (RpcException e)
                {
                    told.Add($"{e.StatusCode} {e.Status.Detail}");
                }
                told.Add(Plain(await me.LookAsync()));
            }

            // Without what is random or a time, but with whether it is there.
            string Plain(object reply) => System.Text.RegularExpressions.Regex.Replace(
                JsonSerializer.Serialize(reply).Replace(other.Code, "THEIRS").Replace(third.Code, "THIRD").Replace(me.Code, "MINE").Replace($"\"Tag\":{third.Tag}", "\"Tag\":3"),
                "\"[0-9A-Z]{9}\"|[0-9a-f-]{36}|[0-9]{13}", "?");
        }

        static async Task ChangeCodeAsync(FriendPlayer player) =>
            await player.Friends.ChangeFriendCode(new() { RequestId = Guid.NewGuid(), SeenCode = player.Code });

        static Task IsAsync(Action change)
        {
            change();
            return Task.CompletedTask;
        }
    }

    /// <summary>The same from the results screen, where everybody who fought is listed.</summary>
    [Fact]
    public async Task NobodyLearnsItAfterABattleEither()
    {
        foreach (var how in new Action<FriendPlayer>[] { p => p.Is(AgeBand.Adult), p => p.Is(AgeBand.Child), p => p.Is(null), p => p.Is(AgeBand.Adult, "no"), p => p.Is(AgeBand.Adult, deletion: Leaving) })
        {
            var (me, other) = (await server.PlayerAsync(), await server.PlayerAsync());
            how(other);
            var info = await me.FightAsync(other);
            Assert.Equal(("ma_1", 30L), (info.Gives.Single().Item, info.Gives.Single().Count));
            var met = info.People.Single();
            Assert.Equal((other.Tag, false), (met.Tag, met.IsFriend));
            Assert.Equal(other.Tag, (await me.AskMetAsync(met.Id)).Sent!.Tag);
            await RefusedAsync(SocialErrorCodes.AlreadyAsked, () => me.AskMetAsync(met.Id));
            await RefusedAsync(SocialErrorCodes.AlreadyAsked, () => me.AskAsync(other.Code));
            Assert.Equal((other.Tag, 1, 1), ((await me.LookAsync()).Met.Single().Tag, (await me.LookAsync()).Met.Length, (await me.LookAsync()).Sent.Length));
        }
    }

    /// <summary>Under an age at which friends are allowed everything is closed, at once, from both sides, and nothing tells.</summary>
    [Fact]
    public async Task AnAgeThatChangesCountsAtOnce()
    {
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await ann.BefriendAsync(bob);
        await bob.AskAsync(cid.Code);
        await ann.FightAsync(bob);
        var friendship = (await ann.LookAsync()).Friends.Single().Id;
        var waiting = (await cid.LookAsync()).Waiting.Single().Id;
        var rows = await server.RowsAsync(ann, bob, cid);
        foreach (var closed in new Action[] { () => bob.Is(AgeBand.Child), () => bob.Is(null), () => bob.Is(AgeBand.Adult, deletion: Leaving), () => bob.Is(AgeBand.YoungTeen) })
        {
            closed();
            Assert.Empty((await ann.LookAsync()).Friends);
            Assert.False((await ann.LookAsync()).Met.Single().IsFriend);
            Assert.Empty((await cid.LookAsync()).Waiting);
            // An entry that an old page still shows is as gone as after the end of any friendship.
            foreach (var call in new Func<Guid, Task>[] { ann.UnfriendAsync, ann.BlockAsync }) await RefusedAsync(ErrorCodes.NotFound, () => call(friendship));
            foreach (var call in new Func<Guid, Task>[] { cid.AcceptAsync, cid.DeclineAsync, cid.BlockAsync }) await RefusedAsync(ErrorCodes.NotFound, () => call(waiting));
            Assert.Equal(rows, await server.RowsAsync(ann, bob, cid));
        }
        // Support has put the age right: everything is there again.
        bob.Is(AgeBand.OldTeen);
        Assert.Equal(friendship, (await ann.LookAsync()).Friends.Single().Id);
        Assert.Equal(waiting, (await cid.LookAsync()).Waiting.Single().Id);

        // Two who asked each other before one became younger: asking gives no friend.
        bob.Is(AgeBand.Child);
        Assert.NotNull((await cid.AskAsync(bob.Code)).Sent);
        Assert.Empty((await cid.LookAsync()).Friends);
        // And whoever looked for a friend anew sees that request, not "already friends".
        Assert.NotNull((await ann.AskAsync(bob.Code)).Sent);
        bob.Is(AgeBand.Adult);
        Assert.Empty((await ann.LookAsync()).Friends);
        Assert.NotNull((await cid.AcceptAsync(waiting)));
        Assert.Empty((await cid.LookAsync()).Sent);
        Assert.Equal(0, await server.WrongAsync());
    }

    /// <summary>Must-hold: whoever is closed gets no list and no call, and each reason has its own answer.</summary>
    [Fact]
    public async Task EveryCallAsksTheGate()
    {
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await ann.BefriendAsync(bob);
        await cid.AskAsync(ann.Code);
        var page = await ann.LookAsync();
        var met = await ann.MetAsync(bob);
        var calls = new Func<Task>[]
        {
            () => ann.LookAsync(), async () => await ann.Friends.SayHere(new() { RequestId = Guid.NewGuid() }),
            async () => await ann.Friends.ChangeFriendCode(new() { RequestId = Guid.NewGuid(), SeenCode = ann.Code }),
            () => ann.AskAsync(cid.Code), () => ann.AskMetAsync(met), () => ann.AcceptAsync(page.Waiting[0].Id), () => ann.DeclineAsync(page.Waiting[0].Id),
            () => ann.UnfriendAsync(page.Friends[0].Id), () => ann.BlockAsync(page.Friends[0].Id), () => ann.UnblockAsync(met), () => ann.TakeBackAsync(met),
        };
        var rows = await server.RowsAsync(ann, bob, cid);
        foreach (var (code, close) in new (string, Action)[]
        {
            (SocialErrorCodes.TooYoung, () => ann.Is(AgeBand.Child)), (SocialErrorCodes.TooYoung, () => ann.Is(AgeBand.YoungTeen)), (SocialErrorCodes.TooYoung, () => ann.Is(null)),
            (SocialErrorCodes.StageNotWon, () => ann.Is(AgeBand.Adult, "2-4")), (SocialErrorCodes.AccountLeaves, () => ann.Is(AgeBand.Adult, deletion: Leaving)),
        })
        {
            close();
            foreach (var call in calls) await RefusedAsync(code, call);
            Assert.Empty((await ann.FightAsync(cid)).People);
        }
        Assert.Equal(rows, await server.RowsAsync(ann, bob, cid));
        // The list of the calls above is all there is.
        Assert.Equal(calls.Length - 1, typeof(IFriendService).GetMethods().Length);
    }

    [Fact]
    public async Task EachRefusalHasItsCodeAndChangesNothing()
    {
        var players = await server.PlayersAsync(9);
        var (ann, bob, cid, dan) = (players[0], players[1], players[2], players[3]);
        await RefusedAsync(SocialErrorCodes.Self, () => ann.AskAsync(ann.Code));
        await RefusedAsync(SocialErrorCodes.CodeWrong, () => ann.AskAsync("100000009"));
        foreach (var (code, met) in new[] { ("", Guid.Empty), (null, Guid.Empty), (bob.Code, Guid.NewGuid()) })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () => await ann.Friends.AskFriend(new() { RequestId = Guid.NewGuid(), Code = code!, MetId = met }));

        await ann.BefriendAsync(bob);
        await RefusedAsync(SocialErrorCodes.AlreadyFriends, () => ann.AskAsync(bob.Code));
        await cid.AskAsync(ann.Code);
        await dan.AskAsync(ann.Code);
        await ann.AcceptAsync((await ann.LookAsync()).Waiting[0].Id);
        var (late, metOfAnn) = ((await ann.LookAsync()).Waiting.Single().Id, await ann.MetAsync(bob));
        var rows = await server.RowsAsync(players);
        await RefusedAsync(SocialErrorCodes.FriendsFull, () => ann.AcceptAsync(late));
        await RefusedAsync(SocialErrorCodes.FriendsFull, () => ann.AskAsync(dan.Code));
        await RefusedAsync(SocialErrorCodes.FriendsFull, () => ann.AskAsync(players[4].Code));

        // The entry of somebody else is no entry, and neither is one of another list.
        var friendship = (await ann.LookAsync()).Friends[0].Id;
        foreach (var id in new[] { Guid.Empty, Guid.NewGuid(), friendship, late, metOfAnn, ann.Id })
        {
            foreach (var call in new Func<Guid, Task>[] { dan.AcceptAsync, dan.DeclineAsync, dan.UnfriendAsync, dan.BlockAsync, dan.UnblockAsync })
                await RefusedAsync(ErrorCodes.NotFound, () => call(id));
            if (id != Guid.Empty) await RefusedAsync(ErrorCodes.NotFound, () => dan.AskMetAsync(id));
            // One of these is what Dan asked Ann: only Dan can take it back.
            foreach (var player in new[] { ann, bob }) await RefusedAsync(ErrorCodes.NotFound, () => player.TakeBackAsync(id));
        }
        await RefusedAsync(ErrorCodes.NotFound, () => ann.UnfriendAsync(late));
        await RefusedAsync(ErrorCodes.NotFound, () => ann.AcceptAsync(friendship));
        Assert.Equal(rows, await server.RowsAsync(players));

        // Only somebody who asked gets to know that the other list is full.
        await bob.BefriendAsync(players[5]);
        await players[6].AskAsync(players[7].Code);
        await players[6].BefriendAsync(players[4]);
        await players[6].BefriendAsync(players[8]);
        var waits = (await players[7].LookAsync()).Waiting.Single().Id;
        await RefusedAsync(SocialErrorCodes.OtherFull, () => players[7].AcceptAsync(waits));
        await RefusedAsync(SocialErrorCodes.OtherFull, () => players[7].AskAsync(players[6].Code));
        Assert.Equal(waits, (await players[7].LookAsync()).Waiting.Single().Id);
    }

    [Fact]
    public async Task ABlockLooksLikeAnyOtherEnd()
    {
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await ann.BefriendAsync(bob);
        var entry = (await ann.LookAsync()).Friends.Single().Id;
        var block = await ann.BlockAsync(entry);
        Assert.Empty((await bob.LookAsync()).Friends);
        Assert.Empty((await bob.LookAsync()).Blocked);
        await RefusedAsync(ErrorCodes.NotFound, () => bob.UnfriendAsync(entry));
        await RefusedAsync(ErrorCodes.NotFound, () => bob.UnblockAsync(block.Id));
        Assert.NotNull((await bob.AskAsync(ann.Code)).Sent);
        Assert.Empty((await ann.LookAsync()).Waiting);
        await RefusedAsync(SocialErrorCodes.YouBlocked, () => ann.AskAsync(bob.Code));
        await RefusedAsync(SocialErrorCodes.TooManyBlocked, async () => await ann.BlockAsync(await ann.MetAsync(cid)));
        await RefusedAsync(SocialErrorCodes.AlreadyBlocked, async () => await ann.BlockAsync(await ann.MetAsync(bob)));
        // Also of somebody who has become younger: the list of blocks is the player's own.
        bob.Is(AgeBand.Child);
        Assert.Equal(bob.Tag, (await ann.LookAsync()).Blocked.Single().Tag);
        await RefusedAsync(SocialErrorCodes.YouBlocked, () => ann.AskAsync(bob.Code));

        Assert.Equal(block.Id, (await ann.UnblockAsync(block.Id)).EntryId);
        Assert.Empty((await ann.LookAsync()).Blocked);
        await RefusedAsync(ErrorCodes.NotFound, () => ann.UnblockAsync(block.Id));
        // A child can be blocked like anybody.
        Assert.Equal(bob.Tag, (await ann.BlockAsync((await ann.LookAsync()).Met.Single(m => m.Tag == bob.Tag).Id)).Tag);
        bob.Is(AgeBand.Adult);
        Assert.Empty((await ann.LookAsync()).Waiting);
        Assert.Equal(0, await server.WrongAsync());
    }

    /// <summary>A friend who is closed keeps the place only until somebody needs it. So "full" tells nothing, and two is the most for ever.</summary>
    [Fact]
    public async Task AHiddenFriendTakesNoPlace()
    {
        var players = await server.PlayersAsync(5);
        var (ann, bob, cid, dan, eve) = (players[0], players[1], players[2], players[3], players[4]);
        await ann.BefriendAsync(bob);
        await ann.BefriendAsync(cid);
        await dan.BefriendAsync(eve);
        bob.Is(AgeBand.Child);
        await ann.BefriendAsync(dan);
        Assert.Equal([cid.Tag, dan.Tag], (await ann.LookAsync()).Friends.Select(friend => friend.Tag));
        await RefusedAsync(SocialErrorCodes.FriendsFull, () => ann.AskAsync(eve.Code));
        bob.Is(AgeBand.Adult);
        Assert.Equal([cid.Tag, dan.Tag], (await ann.LookAsync()).Friends.Select(friend => friend.Tag));
        Assert.Empty((await bob.LookAsync()).Friends);

        // The same when the other one is it who has a hidden friend.
        eve.Is(AgeBand.Child);
        await bob.BefriendAsync(dan);
        eve.Is(AgeBand.Adult);
        Assert.Equal([ann.Tag, bob.Tag], (await dan.LookAsync()).Friends.Select(friend => friend.Tag));
        Assert.Empty((await eve.LookAsync()).Friends);
        Assert.Equal(0, await server.WrongAsync());
    }

    /// <summary>As long as nobody needs the place, the hidden friend is still there when the age is right again.</summary>
    [Fact]
    public async Task AHiddenFriendStaysWhileThereIsRoom()
    {
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await ann.BefriendAsync(bob);
        bob.Is(AgeBand.Child);
        await ann.BefriendAsync(cid);
        bob.Is(AgeBand.Adult);
        Assert.Equal([bob.Tag, cid.Tag], (await ann.LookAsync()).Friends.Select(friend => friend.Tag));
        Assert.Equal(0, await server.WrongAsync());
    }

    [Fact]
    public async Task ANewCodeEndsTheOldOne()
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await ann.AskAsync(bob.Code);
        var taken = ann.Code;
        // Somebody has it, so another one is taken. Twice: the first is looked at when the rows are locked.
        for (var i = 0; i < 2; i++) server.Server.Services.GetRequiredService<FriendKnobs>().Codes.Enqueue(taken);
        var changed = await bob.Friends.ChangeFriendCode(new() { RequestId = Guid.NewGuid(), SeenCode = bob.Code });
        Assert.Equal((9, 240_000L), (changed.Code.Length, changed.RepeatAfterMs));
        Assert.DoesNotContain(changed.Code, new[] { bob.Code, taken });
        Assert.Equal((changed.Code, ann.Code), ((await bob.LookAsync()).Code, (await ann.LookAsync()).Code));
        await RefusedAsync(SocialErrorCodes.CodeChanged, async () => await bob.OnSecondPhone.ChangeFriendCode(new() { RequestId = Guid.NewGuid(), SeenCode = bob.Code }));
        Assert.Equal(changed.Code, (await bob.LookAsync()).Code);

        // Asking the old code again tells nothing new, and nobody gets that request.
        await RefusedAsync(SocialErrorCodes.AlreadyAsked, () => ann.AskAsync(bob.Code));
        var cid = await server.PlayerAsync();
        Assert.NotNull((await cid.AskAsync(bob.Code)).Sent);
        Assert.Single((await bob.LookAsync()).Waiting);
        Assert.NotNull((await cid.AskAsync(changed.Code)).Sent);
        Assert.Equal(2, (await bob.LookAsync()).Waiting.Length);

        // The same for the first code of a new player.
        server.Server.Services.GetRequiredService<FriendKnobs>().Codes.Enqueue(taken);
        Assert.NotEqual(taken, (await server.PlayerAsync()).Code);
    }

    /// <summary>The code is given up while somebody who typed it waits for the lock.</summary>
    [Fact]
    public async Task ACodeThatChangesDuringTheWaitReachesNobody()
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await using var other = new NpgsqlConnection(server.Database + ";Pooling=false");
        await other.OpenAsync();
        await using (var hold = new NpgsqlCommand($"BEGIN; UPDATE friend_books SET code = '{FriendCode.New()}' WHERE player_id = '{bob.Id}'", other)) await hold.ExecuteNonQueryAsync();
        var asking = ann.AskAsync(bob.Code);
        while (!asking.IsCompleted && await ScalarAsync<long>(server.Database, "SELECT count(*) FROM pg_locks l JOIN pg_stat_activity a USING (pid) WHERE NOT granted AND a.datname = current_database()") == 0) await Task.Delay(20);
        Assert.False(asking.IsCompleted);
        await using (var end = new NpgsqlCommand("COMMIT", other)) await end.ExecuteNonQueryAsync();
        Assert.Equal(bob.Code, (await asking).Sent!.Code);
        Assert.Empty((await bob.LookAsync()).Waiting);
    }

    /// <summary>A request that was declined is no way to the one who sent it any more.</summary>
    [Fact]
    public async Task ADeclinedRequestIsGone()
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await ann.AskAsync(bob.Code);
        var waiting = (await bob.LookAsync()).Waiting.Single().Id;
        Assert.Equal(waiting, (await bob.DeclineAsync(waiting)).EntryId);
        Assert.Empty((await bob.LookAsync()).Waiting);
        foreach (var call in new Func<Guid, Task>[] { bob.AcceptAsync, bob.DeclineAsync, bob.BlockAsync }) await RefusedAsync(ErrorCodes.NotFound, () => call(waiting));
        // For Ann nothing has changed. When Bob asks after all, they are friends.
        Assert.Equal(waiting, (await ann.LookAsync()).Sent.Single().Id);
        Assert.NotNull((await bob.AskAsync(ann.Code)).Friend);
    }

    [Fact]
    public async Task ARepeatGetsTheFirstAnswer()
    {
        for (var round = 0; round < 5; round++)
        {
            var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
            var ask = new AskFriendRequest { RequestId = Guid.NewGuid(), Code = bob.Code };
            var sent = await BothAsync(ann, (phone) => phone.AskFriend(ask).ResponseAsync);
            await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, async () => await ann.Friends.AskFriend(new() { RequestId = ask.RequestId, Code = ann.Code }));
            var accept = Entry((await bob.LookAsync()).Waiting.Single().Id);
            Assert.Equal(sent.Sent!.Id, accept.EntryId);
            var friend = await BothAsync(bob, phone => phone.AcceptFriend(accept).ResponseAsync);
            // The old answers still come when things have moved on.
            Assert.Equivalent(sent, await ann.OnSecondPhone.AskFriend(ask), strict: true);
            var end = Entry(friend.Id);
            await BothAsync(ann, phone => phone.Unfriend(end).ResponseAsync);
            Assert.Equivalent(friend, await bob.OnSecondPhone.AcceptFriend(accept), strict: true);
            Assert.Empty((await ann.LookAsync()).Friends);
            Assert.Empty((await bob.LookAsync()).Friends);
        }

        static async Task<T> BothAsync<T>(FriendPlayer player, Func<IFriendService, Task<T>> call)
        {
            var answers = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => call(i % 2 == 0 ? player.Friends : player.OnSecondPhone)));
            Assert.All(answers, answer => Assert.Equivalent(answers[0], answer, strict: true));
            return answers[0];
        }
    }

    /// <summary>Two who ask each other at one moment, on two servers: one of them comes second and makes the friendship.</summary>
    [Fact]
    public async Task AskingEachOtherAtOnce()
    {
        for (var round = 0; round < 15; round++)
        {
            var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
            var replies = await Task.WhenAll(
                ann.Friends.AskFriend(new() { RequestId = Guid.NewGuid(), Code = bob.Code }).ResponseAsync,
                bob.OnSecondPhone.AskFriend(new() { RequestId = Guid.NewGuid(), Code = ann.Code }).ResponseAsync);
            Assert.Equal((1, 1), (replies.Count(reply => reply.Friend != null), replies.Count(reply => reply.Sent != null)));
            foreach (var player in new[] { ann, bob })
            {
                var page = await player.LookAsync();
                Assert.Equal((1, 0, 0), (page.Friends.Length, page.Sent.Length, page.Waiting.Length));
            }
        }
    }

    /// <summary>One place is left, and two want it at one moment: from two phones of the same player, and from two players.</summary>
    [Fact]
    public async Task TheLastPlaceIsTakenOnce()
    {
        for (var round = 0; round < 8; round++)
        {
            var players = await server.PlayersAsync(4);
            var (ann, bob, cid, dan) = (players[0], players[1], players[2], players[3]);
            await ann.BefriendAsync(bob);
            if (round % 2 == 0)
            {
                foreach (var asks in new[] { cid, dan }) await asks.AskAsync(ann.Code);
                var waiting = (await ann.LookAsync()).Waiting;
                await OnlyOneAsync(SocialErrorCodes.FriendsFull, ann.Friends.AcceptFriend(Entry(waiting[0].Id)).ResponseAsync, ann.OnSecondPhone.AcceptFriend(Entry(waiting[1].Id)).ResponseAsync);
            }
            else
            {
                foreach (var asked in new[] { cid, dan }) await ann.AskAsync(asked.Code);
                await OnlyOneAsync(SocialErrorCodes.OtherFull,
                    cid.Friends.AcceptFriend(Entry((await cid.LookAsync()).Waiting[0].Id)).ResponseAsync, dan.OnSecondPhone.AcceptFriend(Entry((await dan.LookAsync()).Waiting[0].Id)).ResponseAsync);
            }
            Assert.Equal(2, (await ann.LookAsync()).Friends.Length);
        }
        Assert.Equal(0, await server.WrongAsync());

        static async Task OnlyOneAsync(string code, params Task<FriendInfo>[] calls)
        {
            var failed = new List<string>();
            foreach (var call in calls)
            {
                try
                {
                    await call;
                }
                catch (RpcException e)
                {
                    failed.Add(e.Status.Detail);
                }
            }
            Assert.Equal([code], failed);
        }
    }

    /// <summary>Four players do anything to each other from two phones each. Nobody waits for ever, and what must hold holds.</summary>
    [Fact]
    public async Task AStormOfCalls()
    {
        var players = await server.PlayersAsync(4);
        foreach (var player in players) await player.FightAsync([.. players.Where(other => other != player)]);
        string[] fine =
        [
            ErrorCodes.NotFound, SocialErrorCodes.AlreadyAsked, SocialErrorCodes.AlreadyFriends, SocialErrorCodes.AlreadyBlocked, SocialErrorCodes.FriendsFull,
            SocialErrorCodes.OtherFull, SocialErrorCodes.TooManyBlocked, SocialErrorCodes.TooManySent, SocialErrorCodes.YouBlocked, SocialErrorCodes.Self,
        ];
        var done = 0;
        await Task.WhenAll(players.SelectMany(player => new[] { player.Friends, player.OnSecondPhone }).Select((phone, seed) => Task.Run(async () =>
        {
            var random = new Random(seed);
            for (var i = 0; i < 60; i++)
            {
                try
                {
                    var page = await phone.GetFriends();
                    var id = Guid.NewGuid();
                    switch (random.Next(10))
                    {
                        case 0 when page.Friends.Length > 0: await phone.Unfriend(new() { RequestId = id, EntryId = page.Friends[0].Id }); break;
                        case 1 when page.Waiting.Length > 0: await phone.DeclineFriend(new() { RequestId = id, EntryId = page.Waiting[0].Id }); break;
                        case 2 when page.Met.Length > 0: await phone.Block(new() { RequestId = id, EntryId = page.Met[random.Next(page.Met.Length)].Id }); break;
                        case 3 or 4 when page.Blocked.Length > 0: await phone.Unblock(new() { RequestId = id, EntryId = page.Blocked[0].Id }); break;
                        case 5 or 6 when page.Waiting.Length > 0: await phone.AcceptFriend(new() { RequestId = id, EntryId = page.Waiting[^1].Id }); break;
                        case 9 when page.Sent.Length > 0: await phone.TakeBack(new() { RequestId = id, EntryId = page.Sent[0].Id }); break;
                        default: await phone.AskFriend(new() { RequestId = id, Code = players[random.Next(4)].Code }); break;
                    }
                    Interlocked.Increment(ref done);
                }
                catch (RpcException e)
                {
                    Assert.Contains(e.Status.Detail, fine);
                }
            }
        })));
        Assert.True(done > 60, $"only {done} calls did something");
        Assert.Equal(0, await server.WrongAsync());
    }

    /// <summary>The id of another player goes out nowhere, and neither does a code that is not the reader's own.</summary>
    [Fact]
    public async Task NoIdOfAnotherPlayerGoesOut()
    {
        var players = await server.PlayersAsync(5);
        var (ann, others) = (players[0], players[1..]);
        await ann.BefriendAsync(others[0]);
        await others[1].AskAsync(ann.Code);
        var fight = await ann.FightAsync(others);
        var sent = await ann.AskMetAsync(fight.People.Single(person => person.Tag == others[2].Tag).Id);
        var block = await ann.BlockAsync(fight.People.Single(person => person.Tag == others[3].Tag).Id);
        var page = await ann.LookAsync();
        Assert.Equal((1, 1, 1, 1, 3), (page.Friends.Length, page.Waiting.Length, page.Sent.Length, page.Blocked.Length, page.Met.Length));
        var all = JsonSerializer.Serialize(new object[] { page, fight, sent, block });
        foreach (var other in others)
        {
            Assert.DoesNotContain(other.Id.ToString(), all);
            Assert.DoesNotContain(other.Code, all);
        }
    }

    [Fact]
    public async Task WhatRoomsAsk()
    {
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await ann.BefriendAsync(bob);
        await cid.AskAsync(ann.Code);
        var entry = (await ann.LookAsync()).Friends.Single().Id;
        Assert.Equal([(entry, bob.Id)], await EntriesAsync(ann));
        Assert.Equal([(entry, ann.Id)], await EntriesAsync(bob));
        Assert.Empty(await EntriesAsync(cid));
        Assert.Equal((true, true, false, false), (await FriendsAsync(ann, bob), await FriendsAsync(bob, ann), await FriendsAsync(ann, cid), await FriendsAsync(cid, ann)));
        Assert.True((await ann.FightAsync(bob)).People.Single().IsFriend);
        bob.Is(AgeBand.Child);
        Assert.False((await ann.FightAsync(bob)).People.Single().IsFriend);
        Assert.Equal((false, false), (await FriendsAsync(ann, bob), await FriendsAsync(bob, ann)));
        foreach (var player in new[] { ann, bob }) Assert.Empty(await EntriesAsync(player));
        bob.Is(AgeBand.Adult);
        Assert.Equal((false, false), (await BlockedAsync(ann, bob), await BlockedAsync(bob, ann)));
        await ann.BlockAsync((await ann.LookAsync()).Friends.Single().Id);
        Assert.Equal((true, true, false), (await BlockedAsync(ann, bob), await BlockedAsync(bob, ann), await BlockedAsync(ann, cid)));
        Assert.False(await FriendsAsync(ann, bob));

        Task<bool> FriendsAsync(FriendPlayer one, FriendPlayer other) => AskAsync((friends, command) => friends.AreFriendsAsync(command, one.Id, other.Id, default));

        Task<bool> BlockedAsync(FriendPlayer one, FriendPlayer other) => AskAsync((friends, command) => friends.IsBlockedAsync(command, one.Id, other.Id, default));

        async Task<(Guid, Guid)[]> EntriesAsync(FriendPlayer player) => [.. (await AskAsync((friends, command) => friends.FriendsAsync(command, player.Id, default))).Select(one => (one.Key, one.Value))];

        async Task<T> AskAsync<T>(Func<PlayerFriends, Func<string, NpgsqlCommand>, Task<T>> ask)
        {
            await using var scope = server.Server.Services.CreateAsyncScope();
            await using var connection = await scope.ServiceProvider.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
            return await ask(scope.ServiceProvider.GetRequiredService<PlayerFriends>(), sql => new(sql, connection));
        }
    }

    [Fact]
    public void OnlyTheStoreWritesTheTables()
    {
        var writes = new System.Text.RegularExpressions.Regex(@"(INSERT\s+INTO|UPDATE|DELETE\s+FROM|TRUNCATE|MERGE\s+INTO|COPY)\s+(friend_\w+|friendships)", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        Assert.Equal(["FriendStore.cs"], Directory.EnumerateFiles(FeatureTests.ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal) && writes.IsMatch(File.ReadAllText(file))).Select(Path.GetFileName));
    }
}
