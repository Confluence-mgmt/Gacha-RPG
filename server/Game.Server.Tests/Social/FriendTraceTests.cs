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

/// <summary>What the lists and the waiting could tell about somebody, and what the database refuses by itself.</summary>
[Collection(ServerTests.Name)]
public sealed class FriendTraceTests(FriendServer server) : IClassFixture<FriendServer>
{
    private static readonly DeletionState Leaving = new(DateTimeOffset.UtcNow.AddDays(9), DateTimeOffset.UtcNow.AddDays(10), false, false);

    /// <summary>Ann asked Bob and Bob blocked her for a while. When he asks her, she must not see him in both lists.</summary>
    [Theory]
    [InlineData(true, true)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public async Task APastBlockDoesNotShow(bool byCode, bool backByCode)
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        var (toBob, toAnn) = (await ann.MetAsync(bob), await bob.MetAsync(ann));
        await (byCode ? ann.AskAsync(bob.Code) : ann.AskMetAsync(toBob));
        var before = await ann.LookAsync();
        var block = await bob.BlockAsync(toAnn);
        await bob.UnblockAsync(block.Id);
        var after = await ann.LookAsync();
        before.NowMs = after.NowMs;
        Assert.Equivalent(before, after, strict: true);
        Assert.Equal(ann.Tag, (await (backByCode ? bob.AskAsync(ann.Code) : bob.AskMetAsync(toAnn))).Friend!.Tag);
        foreach (var player in new[] { ann, bob }) AssertLists(await player.LookAsync(), friends: 1, waiting: 0, sent: 0);
    }

    /// <summary>The other way round: the one who asked blocks. The old request is no yes, and the new one takes its place.</summary>
    [Fact]
    public async Task ARequestOfSomebodyWhoBlockedSinceIsNoYes()
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await ann.AskAsync(bob.Code);
        await ann.UnblockAsync((await ann.BlockAsync(await ann.MetAsync(bob))).Id);
        AssertLists(await bob.LookAsync(), 0, 0, 0);
        var sent = (await bob.AskAsync(ann.Code)).Sent!;
        var page = await ann.LookAsync();
        AssertLists(page, friends: 0, waiting: 1, sent: 0);
        Assert.Equal(sent.Id, page.Waiting[0].Id);
        Assert.Equal(bob.Tag, (await ann.AcceptAsync(sent.Id)).Tag);
    }

    /// <summary>Bob had asked Ann and was closed when she asked him. When he is back, nobody sees the other one twice.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ATimeAwayDoesNotShowInTwoLists(bool byCode)
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        var (toBob, toAnn) = (await ann.MetAsync(bob), await bob.MetAsync(ann));
        await AskAnnAsync();
        bob.Is(AgeBand.Child);
        Assert.NotNull((await (byCode ? ann.AskAsync(bob.Code) : ann.AskMetAsync(toBob))).Sent);
        bob.Is(AgeBand.Adult);
        foreach (var player in new[] { ann, bob }) AssertLists(await player.LookAsync(), friends: 0, waiting: 0, sent: 1);
        // Also with the code that he had typed before.
        Assert.NotNull((await AskAnnAsync()).Friend);
        foreach (var player in new[] { ann, bob }) AssertLists(await player.LookAsync(), friends: 1, waiting: 0, sent: 0);

        Task<AskFriendReply> AskAnnAsync() => byCode ? bob.AskAsync(ann.Code) : bob.AskMetAsync(toAnn);
    }

    /// <summary>Whoever it was sent to, and nobody has the code either: the same answer, and it is gone for both.</summary>
    [Fact]
    public async Task ARequestCanBeTakenBack()
    {
        foreach (var close in new Func<FriendPlayer, FriendPlayer, Task>[]
        {
            (_, _) => Task.CompletedTask,
            async (_, bob) => await bob.DeclineAsync((await bob.LookAsync()).Waiting.Single().Id),
            async (ann, bob) => await bob.BlockAsync(await bob.MetAsync(ann)),
            (_, bob) => { bob.Is(AgeBand.Child); return Task.CompletedTask; },
        })
        {
            var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
            var sent = (await ann.AskAsync(bob.Code)).Sent!;
            var nobody = (await ann.AskAsync(FriendCode.New())).Sent!;
            var kept = (await ann.AskAsync((await server.PlayerAsync()).Code)).Sent!;
            await RefusedAsync(ErrorCodes.NotFound, () => bob.TakeBackAsync(sent.Id));
            await close(ann, bob);
            foreach (var one in new[] { sent, nobody })
            {
                var request = Entry(one.Id);
                Assert.Equal(one.Id, (await ann.Friends.TakeBack(request)).EntryId);
                Assert.Equal(one.Id, (await ann.OnSecondPhone.TakeBack(request)).EntryId);
                await RefusedAsync(ErrorCodes.NotFound, () => ann.TakeBackAsync(one.Id));
                await RefusedAsync(SocialErrorCodes.AlreadyAsked, () => ann.AskAsync(one.Code));
            }
            Assert.Equal(kept.Id, (await ann.LookAsync()).Sent.Single().Id);
            bob.Is(AgeBand.Adult);
            Assert.Empty((await bob.LookAsync()).Waiting);
            await RefusedAsync(ErrorCodes.NotFound, () => bob.AcceptAsync(sent.Id));
            // They count on: the fourth is the last one.
            await ann.AskAsync(FriendCode.New());
            await RefusedAsync(SocialErrorCodes.TooManySent, () => ann.AskAsync(FriendCode.New()));
        }
    }

    /// <summary>Taking back and saying yes at one moment: one of the two happened, and both players see the same.</summary>
    [Fact]
    public async Task TakingBackAgainstAYes()
    {
        for (var round = 0; round < 15; round++)
        {
            var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
            var id = (await ann.AskAsync(bob.Code)).Sent!.Id;
            var calls = new Task[] { ann.Friends.TakeBack(Entry(id)).ResponseAsync, bob.OnSecondPhone.AcceptFriend(Entry(id)).ResponseAsync };
            await Task.WhenAll(calls.Select(call => call.ContinueWith(_ => { })));
            Assert.Equal(1, calls.Count(call => call.IsFaulted));
            var friends = calls[0].IsFaulted ? 1 : 0;
            foreach (var player in new[] { ann, bob }) AssertLists(await player.LookAsync(), friends, 0, 0);
        }
    }

    /// <summary>A deletion ends everything, so that a change of mind brings nobody back and tells nobody why somebody was gone.</summary>
    [Fact]
    public async Task WhoeverLeavesComesBackAlone()
    {
        var players = await server.PlayersAsync(6);
        var (ann, bob, cid, dan, eve) = (players[0], players[1], players[2], players[3], players[4]);
        await ann.BefriendAsync(bob);
        await bob.BefriendAsync(cid);
        await ann.AskAsync(cid.Code);
        await dan.AskAsync(ann.Code);
        await ann.BlockAsync(await ann.MetAsync(eve));
        var sentByDan = (await dan.LookAsync()).Sent.Single();

        await ann.Phone.Service<ITestBattleService>().Leave(new());
        ann.Is(AgeBand.Adult, deletion: Leaving);
        AssertLists(await bob.LookAsync(), friends: 1, waiting: 0, sent: 0);
        ann.Is(AgeBand.Adult);
        var page = await ann.LookAsync();
        AssertLists(page, 0, 0, 0);
        Assert.Equal((eve.Tag, eve.Tag), (page.Blocked.Single().Tag, page.Met.Single().Tag));
        Assert.NotEqual(ann.Code, page.Code);
        AssertLists(await bob.LookAsync(), friends: 1, waiting: 0, sent: 0);
        AssertLists(await cid.LookAsync(), friends: 1, waiting: 0, sent: 0);
        // Dan sees what he saw, and the old code reaches nobody.
        Assert.Equivalent(sentByDan, (await dan.LookAsync()).Sent.Single(), strict: true);
        await RefusedAsync(SocialErrorCodes.AlreadyAsked, () => dan.AskAsync(ann.Code));
        await players[5].AskAsync(ann.Code);
        AssertLists(await ann.LookAsync(), 0, 0, 0);
        // The request of before is none that Cid can say yes to by asking.
        Assert.NotNull((await cid.AskAsync(page.Code)).Sent);
        Assert.Equal(0, await server.WrongAsync());
    }

    /// <summary>Friends and people who asked each other leave at one moment, while others need the places of those who are gone.</summary>
    [Fact]
    public async Task ManyLeaveAtOnce()
    {
        for (var round = 0; round < 6; round++)
        {
            var players = await server.PlayersAsync(6);
            var (ann, bob, cid, dan, eve, fay) = (players[0], players[1], players[2], players[3], players[4], players[5]);
            await ann.BefriendAsync(bob);
            foreach (var other in new[] { cid, dan }) foreach (var leaver in new[] { ann, bob }) await leaver.AskAsync(other.Code);
            foreach (var other in new[] { cid, dan }) await other.AskAsync(eve.Code);
            await ann.BefriendAsync(eve);
            await bob.BefriendAsync(fay);
            foreach (var leaver in new[] { ann, bob }) leaver.Is(AgeBand.Adult, deletion: Leaving);
            await Task.WhenAll(
                ann.Phone.Service<ITestBattleService>().Leave(new()).ResponseAsync, bob.SecondPhone.Service<ITestBattleService>().Leave(new()).ResponseAsync,
                eve.Friends.AskFriend(new() { RequestId = Guid.NewGuid(), Code = cid.Code }).ResponseAsync, fay.OnSecondPhone.AskFriend(new() { RequestId = Guid.NewGuid(), Code = dan.Code }).ResponseAsync);
            foreach (var leaver in new[] { ann, bob }) leaver.Is(AgeBand.Adult);
            foreach (var leaver in new[] { ann, bob }) AssertLists(await leaver.LookAsync(), 0, 0, 0);
            Assert.Equal(cid.Tag, (await eve.LookAsync()).Friends.Single().Tag);
        }
        Assert.Equal(0, await server.WrongAsync());
    }

    /// <summary>Bob asked, and is closed when Ann blocks him. Then his age is put right.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ABlockHidesTheRequestOfSomebodyWhoIsClosed(bool bobAsked)
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        var (asks, other) = bobAsked ? (bob, ann) : (ann, bob);
        var id = (await asks.AskAsync(other.Code)).Sent!.Id;
        var toBob = await ann.MetAsync(bob);
        bob.Is(AgeBand.Child);
        var block = await ann.BlockAsync(toBob);
        bob.Is(AgeBand.Adult);
        Assert.Equal(0, await server.WrongAsync());
        Assert.Equal(block.Id, (await ann.LookAsync()).Blocked.Single().Id);
        Assert.Empty((await other.LookAsync()).Waiting);
        await RefusedAsync(ErrorCodes.NotFound, () => other.AcceptAsync(id));
        await RefusedAsync(ErrorCodes.NotFound, () => other.DeclineAsync(id));
        // Bob sees what he saw, and an own request before a block is no yes any more.
        Assert.Equal(bobAsked ? 1 : 0, (await bob.LookAsync()).Sent.Length);
        await ann.UnblockAsync(block.Id);
        foreach (var player in new[] { ann, bob }) Assert.Empty((await player.LookAsync()).Waiting);
        Assert.Equal(bobAsked, (await (bobAsked ? ann : bob).AskAsync(other == ann ? bob.Code : ann.Code)).Friend != null);
    }

    /// <summary>What the answer to a yes says about the new friend, each worked out by hand, and the order of the blocked.</summary>
    [Fact]
    public async Task TheAnswerToAYes()
    {
        var before = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        var (ann, bob, cid) = (await server.PlayerAsync(27), await server.PlayerAsync(38), await server.PlayerAsync(41));
        await ExecuteAsync(server.Database, "UPDATE friend_books SET seen_at = NULL WHERE player_id = @cid", ("cid", cid.Id));
        await bob.AskAsync(ann.Code);
        await cid.AskAsync(ann.Code);
        var (first, second) = ((await ann.AskAsync(bob.Code)).Friend!, (await ann.AskAsync(cid.Code)).Friend!);
        Assert.Equal([(bob.Tag, 38, true), (cid.Tag, 41, false)], new[] { first, second }.Select(friend => (friend.Tag, friend.Rank, friend.Online)));
        foreach (var friend in new[] { first, second }) Assert.InRange(friend.SinceMs, before, DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
        Assert.Equivalent(new[] { first, second }, (await ann.LookAsync()).Friends, strict: true);

        var knobs = server.Server.Services.GetRequiredService<FriendKnobs>();
        try
        {
            knobs.Terms = FriendServer.Odd with { Friends = FriendServer.Odd.Friends with { MostBlocked = 2 } };
            foreach (var other in new[] { cid, bob }) await ann.BlockAsync(await ann.MetAsync(other));
            Assert.Equal([cid.Tag, bob.Tag], (await ann.LookAsync()).Blocked.Select(one => one.Tag));
            await ann.UnblockAsync((await ann.LookAsync()).Blocked[0].Id);
        }
        finally
        {
            knobs.Terms = FriendServer.Odd;
        }
    }

    /// <summary>Requests that were taken back are in no list, so the page says why asking is refused and until when.</summary>
    [Fact]
    public async Task ThePageSaysWhenAskingGoesOn()
    {
        var ann = await server.PlayerAsync();
        var sent = new List<SentInfo>();
        for (var i = 0; i < 4; i++) sent.Add((await ann.AskAsync(FriendCode.New())).Sent!);
        foreach (var one in sent) await ann.TakeBackAsync(one.Id);
        var page = await ann.LookAsync();
        AssertLists(page, 0, 0, 0);
        Assert.Equal((4, 4, sent[0].EndsAtMs), (page.SentCount, page.MostSent, page.NextSendMs));
        await RefusedAsync(SocialErrorCodes.TooManySent, () => ann.AskAsync(FriendCode.New()));
        await ExecuteAsync(server.Database, "UPDATE friend_requests SET asked_at = asked_at - interval '5 days' WHERE id = @id", ("id", sent[0].Id));
        page = await ann.LookAsync();
        Assert.Equal((3, 0L), (page.SentCount, page.NextSendMs));
        await ann.AskAsync(FriendCode.New());
        Assert.Equal(sent[1].EndsAtMs, (await ann.LookAsync()).NextSendMs);
    }

    /// <summary>The page is one moment, whatever happens while it is read.</summary>
    [Fact]
    public async Task OneMomentForTheWholeLook()
    {
        var ann = await server.PlayerAsync();
        var knobs = server.Server.Services.GetRequiredService<FriendKnobs>();
        var next = "";
        knobs.Meanwhile = async () => next = (await ann.OnSecondPhone.ChangeFriendCode(new() { RequestId = Guid.NewGuid(), SeenCode = ann.Code })).Code;
        var page = await ann.LookAsync();
        Assert.Null(knobs.Meanwhile);
        Assert.NotEqual(ann.Code, next);
        Assert.Equal(ann.Code, page.Code);
        Assert.Equal(next, (await ann.LookAsync()).Code);
    }

    /// <summary>
    /// Many accounts want something from one player for whom enough are waiting. The test holds the places itself, so nothing
    /// here depends on how fast the machine is. Those who asked already do not wait at all, and the rest can come again with
    /// the same request.
    /// </summary>
    [Fact]
    public async Task OnlyAFewWaitForOnePlayer()
    {
        var bob = await server.PlayerAsync();
        var asked = await server.PlayersAsync(3);
        foreach (var player in asked) await player.AskAsync(bob.Code);
        var many = await server.PlayersAsync(9);
        var met = new List<Guid>();
        foreach (var player in many) met.Add(await player.MetAsync(bob));
        var full = await server.PlayerAsync();
        for (var i = 0; i < 4; i++) await full.AskAsync(FriendCode.New());
        var asks = many.Select((_, i) => new AskFriendRequest { RequestId = Guid.NewGuid(), Code = i % 3 == 0 ? bob.Code : "", MetId = i % 3 == 0 ? Guid.Empty : met[i] }).ToArray();
        var blocks = met.Select(Entry).ToArray();

        var places = server.Server.Services.GetRequiredService<FriendPlaces>();
        var held = Enumerable.Range(0, FriendPlaces.ForEachPlayer).SelectMany(_ => new[] { places.Take(bob.Id), places.TakeForCode(bob.Code) }).ToArray();
        for (var i = 0; i < many.Length; i++) await BusyAsync(() => Call(i));
        foreach (var player in asked) await RefusedAsync(SocialErrorCodes.AlreadyAsked, () => player.AskAsync(bob.Code));
        await RefusedAsync(SocialErrorCodes.TooManySent, () => full.AskAsync(bob.Code));
        foreach (var place in held) place.Dispose();
        for (var i = 0; i < many.Length; i++) await Call(i);

        // Two kinds of call, one lock.
        Task Call(int i) => i % 3 == 2 ? many[i].Friends.Block(blocks[i]).ResponseAsync : many[i].Friends.AskFriend(asks[i]).ResponseAsync;
    }

    /// <summary>How busy a code is must not tell whether somebody has it: places and lock go by what was typed.</summary>
    [Fact]
    public async Task ACodeThatNobodyHasIsAsBusy()
    {
        var bob = await server.PlayerAsync();
        var places = server.Server.Services.GetRequiredService<FriendPlaces>();
        foreach (var code in new[] { bob.Code, FriendCode.New() })
        {
            var ann = await server.PlayerAsync();
            // Those who wait for the player himself say nothing about the code.
            var others = Enumerable.Range(0, FriendPlaces.ForEachPlayer).Select(_ => places.Take(bob.Id)).ToArray();
            await (await server.PlayerAsync()).AskAsync(code);
            foreach (var place in others) place.Dispose();
            var held = Enumerable.Range(0, FriendPlaces.ForEachPlayer).Select(_ => places.TakeForCode(code)).ToArray();
            await BusyAsync(() => ann.AskAsync(code));
            foreach (var place in held) place.Dispose();

            await using var other = await HoldAsync($"SELECT pg_advisory_xact_lock(56, hashtext('{code}'))");
            var call = ann.AskAsync(code);
            await UntilOneWaitsAsync(call);
            await CommitAsync(other);
            Assert.NotNull((await call).Sent);
        }
    }

    /// <summary>Whoever waits in vain gives the place back.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task APlaceComesBackAfterWaitingInVain(bool byCode)
    {
        var bob = await server.PlayerAsync();
        var many = await server.PlayersAsync(FriendPlaces.ForEachPlayer + 1);
        var met = new List<Guid>();
        foreach (var player in many) met.Add(await player.MetAsync(bob));
        await using (var other = await HoldAsync($"SELECT FROM friend_books WHERE player_id = '{bob.Id}' FOR UPDATE"))
        {
            // Longer than any lock is waited for.
            await Task.WhenAll(many.Take(FriendPlaces.ForEachPlayer).Select((_, i) => BusyAsync(() => Call(i))));
            await CommitAsync(other);
        }
        Assert.NotNull((await Call(FriendPlaces.ForEachPlayer)).Sent);

        Task<AskFriendReply> Call(int i) => byCode ? many[i].AskAsync(bob.Code) : many[i].AskMetAsync(met[i]);
    }

    /// <summary>A step of somebody else that is under way ends before the deletion takes everything away.</summary>
    [Fact]
    public async Task ADeletionWaitsForAStepThatIsUnderWay()
    {
        var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
        await using var other = await HoldAsync($"SELECT FROM friend_books WHERE player_id = '{ann.Id}' FOR NO KEY UPDATE");
        var leaves = ann.Phone.Service<ITestBattleService>().Leave(new()).ResponseAsync;
        await UntilOneWaitsAsync(leaves);
        await using (var step = new NpgsqlCommand($"INSERT INTO friendships (low, high, since) VALUES (least('{ann.Id}'::uuid, '{bob.Id}'), greatest('{ann.Id}'::uuid, '{bob.Id}'), now())", other)) await step.ExecuteNonQueryAsync();
        await CommitAsync(other);
        await leaves;
        AssertLists(await bob.LookAsync(), 0, 0, 0);
    }

    private static Task BusyAsync(Func<Task> call) => Refusal.IsAsync(StatusCode.Unavailable, ErrorCodes.TryAgain, call);

    /// <summary>Another connection that has a lock until <see cref="CommitAsync"/>.</summary>
    private async Task<NpgsqlConnection> HoldAsync(string sql)
    {
        var other = new NpgsqlConnection(server.Database + ";Pooling=false");
        await other.OpenAsync();
        await using var hold = new NpgsqlCommand("BEGIN; " + sql, other);
        await hold.ExecuteNonQueryAsync();
        return other;
    }

    private static async Task CommitAsync(NpgsqlConnection other)
    {
        await using var end = new NpgsqlCommand("COMMIT", other);
        await end.ExecuteNonQueryAsync();
    }

    private async Task UntilOneWaitsAsync(Task call)
    {
        while (await ScalarAsync<long>(server.Database, "SELECT count(*) FROM pg_locks l JOIN pg_stat_activity a USING (pid) WHERE NOT granted AND a.datname = current_database()") == 0)
        {
            Assert.False(call.IsCompleted, "nothing waited");
            await Task.Delay(20);
        }
    }

    /// <summary>The time must not tell either: the database gets the same questions, whoever has the code.</summary>
    [Fact]
    public async Task TheSameStatementsForACodeThatNobodyHas()
    {
        var asked = new ConcurrentQueue<string>();
        // Its number goes along with the call and to every question that the call asks. Jobs ask on their own at any moment.
        using var mine = new Activity("ask").SetIdFormat(ActivityIdFormat.W3C).Start();
        using var listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name is "Npgsql" or "Microsoft.AspNetCore", // without the second one a call has no number
            Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
            ActivityStopped = activity =>
            {
                if (activity.TraceId == mine.TraceId && (activity.GetTagItem("db.query.text") ?? activity.GetTagItem("db.statement")) is string sql) asked.Enqueue(sql);
            },
        };
        ActivitySource.AddActivityListener(listener);
        var all = new List<string[]>();
        foreach (var close in new Action<FriendPlayer>[] { _ => { }, player => player.Is(AgeBand.Child), player => player.Is(AgeBand.Adult, deletion: Leaving) })
        {
            var (ann, bob) = (await server.PlayerAsync(), await server.PlayerAsync());
            close(bob);
            all.Add(await OfAsync(ann, bob.Code));
            all.Add(await OfAsync(ann, FriendCode.New()));
        }
        Assert.True(all[0].Length > 15, $"only {all[0].Length}");
        Assert.All(all, one => Assert.Equal(all[0], one));

        async Task<string[]> OfAsync(FriendPlayer player, string code)
        {
            asked.Clear();
            Assert.NotNull((await player.AskAsync(code)).Sent);
            return [.. asked];
        }
    }

    [Fact]
    public async Task TheDatabaseKeepsWhatWasGiven()
    {
        var (ann, bob, cid) = (await server.PlayerAsync(), await server.PlayerAsync(), await server.PlayerAsync());
        await ann.FightAsync(bob);
        await ann.BefriendAsync(bob);
        await ann.BlockAsync(await ann.MetAsync(cid));
        var rows = await server.RowsAsync(ann, bob, cid);
        foreach (var sql in new[]
        {
            "UPDATE friend_met SET paid = false WHERE player_id = @a", "UPDATE friend_met SET other_id = @c WHERE player_id = @a AND other_id = @b",
            "DELETE FROM friend_met WHERE player_id = @a AND other_id = @b", "TRUNCATE friend_met",
            "UPDATE friend_rewards SET total = total - 1 WHERE player_id = @a", "UPDATE friend_rewards SET player_id = @b WHERE player_id = @a",
            "DELETE FROM friend_rewards WHERE player_id = @a", "TRUNCATE friend_rewards",
            "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@a, @b, now())", "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@b, @a, now())",
            "INSERT INTO friendships (low, high, since) VALUES (least(@a, @c), greatest(@a, @c), now())",
            "UPDATE friend_blocks SET other_id = @b WHERE player_id = @a",
        }) Assert.Equal((sql, PostgresErrorCodes.RestrictViolation), (sql, await StateAsync(sql)));
        foreach (var total in new[] { 1_001, 0 })
            Assert.Equal(PostgresErrorCodes.CheckViolation, await StateAsync($"INSERT INTO friend_rewards (player_id, total) VALUES (@c, {total})"));
        Assert.Equal(rows, await server.RowsAsync(ann, bob, cid));

        // The other way is open: more, and all of it when nobody can come back to the account.
        await RunAsync("UPDATE friend_rewards SET total = 1000 WHERE player_id = @a");
        await RunAsync("UPDATE friend_met SET met_at = now() WHERE player_id = @a");
        await RunAsync("DELETE FROM logins WHERE player_id = @a");
        await RunAsync("DELETE FROM friend_met WHERE player_id = @a");
        await RunAsync("DELETE FROM friend_rewards WHERE player_id = @a");

        Task RunAsync(string sql) => ExecuteAsync(server.Database, sql, ("a", ann.Id), ("b", bob.Id), ("c", cid.Id));

        async Task<string> StateAsync(string sql) => (await Assert.ThrowsAsync<PostgresException>(() => RunAsync(sql))).SqlState;
    }

    private static void AssertLists(GetFriendsReply page, int friends, int waiting, int sent) =>
        Assert.Equal((friends, waiting, sent), (page.Friends.Length, page.Waiting.Length, page.Sent.Length));
}
