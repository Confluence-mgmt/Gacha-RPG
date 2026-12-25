using System.Collections.Concurrent;
using System.Diagnostics;
using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Social;
using Grpc.Core;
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
        Assert.Equivalent(before, await ann.LookAsync(), strict: true);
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

    /// <summary>
    /// Thirty accounts want something from one player whose lock is held. Only a few of them may wait with a connection, those
    /// who asked already do not wait at all, and the rest can come again with the same request.
    /// </summary>
    [Fact]
    public async Task OnlyAFewWaitForOnePlayer()
    {
        var bob = await server.PlayerAsync();
        var asked = await server.PlayersAsync(3);
        foreach (var player in asked) await player.AskAsync(bob.Code);
        var many = await server.PlayersAsync(30);
        var met = new List<Guid>();
        foreach (var player in many) met.Add(await player.MetAsync(bob));
        var full = await server.PlayerAsync();
        for (var i = 0; i < 4; i++) await full.AskAsync(FriendCode.New());

        await using var other = new NpgsqlConnection(server.Database + ";Pooling=false");
        await other.OpenAsync();
        await using (var hold = new NpgsqlCommand($"BEGIN; SELECT FROM friend_books WHERE player_id = '{bob.Id}' FOR UPDATE", other)) await hold.ExecuteNonQueryAsync();

        var asks = many.Select((_, i) => new AskFriendRequest { RequestId = Guid.NewGuid(), Code = i % 3 == 0 ? bob.Code : "", MetId = i % 3 == 0 ? Guid.Empty : met[i] }).ToArray();
        var blocks = met.Select(Entry).ToArray();
        var calls = many.Select(Call).ToArray();
        // As soon as nobody else gets an answer. Four of them may wait, and they do not get one.
        while (calls.Count(call => call.IsCompleted) < 26 && await WaitingAsync() <= FriendPlaces.ForEachPlayer) await Task.Delay(20);
        Assert.InRange(await WaitingAsync(), 1, FriendPlaces.ForEachPlayer);
        foreach (var player in asked) await RefusedAsync(SocialErrorCodes.AlreadyAsked, () => player.AskAsync(bob.Code));
        await RefusedAsync(SocialErrorCodes.TooManySent, () => full.AskAsync(bob.Code));
        Assert.InRange(await WaitingAsync(), 1, FriendPlaces.ForEachPlayer);
        await using (var end = new NpgsqlCommand("COMMIT", other)) await end.ExecuteNonQueryAsync();

        var refused = 0;
        for (var i = 0; i < calls.Length; i++)
        {
            try
            {
                await calls[i];
            }
            catch (RpcException e)
            {
                refused++;
                Assert.Equal((StatusCode.Unavailable, ErrorCodes.TryAgain), (e.StatusCode, e.Status.Detail));
                await Call(many[i], i);
            }
        }
        Assert.Equal(26, refused);

        // Two kinds of call, one lock.
        Task Call(FriendPlayer player, int i) => i % 3 == 2 ? player.Friends.Block(blocks[i]).ResponseAsync : player.Friends.AskFriend(asks[i]).ResponseAsync;

        Task<long> WaitingAsync() =>
            ScalarAsync<long>(server.Database, "SELECT count(DISTINCT pid) FROM pg_locks l JOIN pg_stat_activity a USING (pid) WHERE NOT granted AND a.datname = current_database()");
    }

    /// <summary>The time must not tell either: the database gets the same questions, whoever has the code.</summary>
    [Fact]
    public async Task TheSameStatementsForACodeThatNobodyHas()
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
