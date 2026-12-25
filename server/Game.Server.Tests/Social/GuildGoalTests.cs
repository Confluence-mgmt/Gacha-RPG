using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Privacy;
using Game.Server.Social;
using Game.Server.Tests.Box;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Social.FriendPlayer;

namespace Game.Server.Tests.Social;

/// <summary>The weekly goal: raids that others tell, steps of 1, 3, 4 and 7 wins, and two own wins to take part.</summary>
[Collection(ServerTests.Name)]
public sealed class GuildGoalTests(FriendServer server) : IClassFixture<FriendServer>
{
    /// <summary>Each step once for each member who took part, by mail, however often and wherever the jobs run.</summary>
    [Fact]
    public async Task GoalOnce()
    {
        var all = await server.GuildAsync(4);
        var (ann, bob, cid, dan) = (all[0], all[1], all[2], all[3]);
        // One raid of three, won by each of them on another phone, and told again and again.
        var fight = await ann.BeginRaidAsync(bob, cid);
        Assert.False(await dan.WonAsync(fight));
        var told = await Task.WhenAll(ann.WonAsync(fight), ann.WonAsync(fight), bob.WonAsync(fight), bob.WonAsync(fight), cid.WonAsync(fight));
        Assert.Equal(3, told.Count(one => one));
        await KeepAsync();
        await ann.WinAsync(3);
        await bob.WinAsync();
        for (var i = 0; i < 3; i++) await KeepAsync();
        // 7 wins: Ann 4, Bob 2, Cid 1, Dan 0. All four steps for Ann and Bob.
        var page = await dan.HomeAsync();
        Assert.Equal((7L, "4 2 1 0"), (page.Goal.Wins, string.Join(' ', page.Members.Select(member => member.Wins))));
        Assert.All(page.Goal.Steps, step => Assert.Equal((true, false), (step.Reached, step.Mine)));
        Assert.All((await bob.HomeAsync()).Goal.Steps, step => Assert.Equal((true, true), (step.Reached, step.Mine)));
        foreach (var player in new[] { ann, bob })
        {
            Assert.Equal(["Goods crystals 8, Goods guild_mark 1", "Goods guild_mark 11", "Goods guild_mark 9", "Goods ma_1 2"], await MailAsync(player));
            await player.Phone.ClaimAsync([.. (await player.Phone.MailAsync()).Select(mail => mail.Id)]);
            Assert.Equal(21, await WalletAsync(player, "guild_mark"));
        }
        foreach (var player in new[] { cid, dan }) Assert.Empty(await MailAsync(player));
        // One more raid of Cid: he took part now, and gets what was reached while he was here. Nobody else gets anything.
        await cid.WinAsync();
        await KeepAsync();
        Assert.Equal(4, (await MailAsync(cid)).Length);
        foreach (var player in new[] { ann, bob, dan }) Assert.Empty(await MailAsync(player));
        Assert.Equal("Guild.Goal", await ScalarAsync<string>(server.Database, "SELECT DISTINCT reason FROM mail WHERE player_id = @me", ("me", cid.Id)));
        // Days later the job has another request id, and still nothing is given again.
        await ExecuteAsync(server.Database, "DELETE FROM requests WHERE player_id = @me", ("me", cid.Id));
        await KeepAsync();
        Assert.Equal(4, (await MailAsync(cid)).Length);
    }

    /// <summary>In the middle of the week into another guild: old wins do not count there, and no step is paid twice.</summary>
    [Fact]
    public async Task AnotherGuildGivesNothingTwice()
    {
        var (first, second) = (await server.GuildAsync(2, open: true), await server.GuildAsync(2, open: true));
        var bob = first[1];
        await bob.WinAsync(3);
        await KeepAsync();
        Assert.Equal(["Goods guild_mark 11", "Goods guild_mark 9"], await MailAsync(bob));
        // This one was reached before he came.
        await second[1].WinAsync(4);
        await bob.LeaveGuildAsync();
        await server.LongAgoAsync(TimeSpan.FromHours(10), bob);
        await bob.JoinAsync((await second[0].HomeAsync()).Info);
        Assert.Equal([(0L, true)], (await bob.HomeAsync()).Members.Where(member => member.IsMe).Select(member => (member.Wins, member.IsMe)));
        Assert.Equal([true, true, false, false], (await bob.HomeAsync()).Goal.Steps.Select(step => step.Mine));
        await bob.WinAsync(2);
        await KeepAsync();
        Assert.Equal(2, (await MailAsync(bob)).Length);
        // The seventh win comes while he is here.
        await second[1].WinAsync();
        await KeepAsync();
        Assert.Equal(["Goods crystals 8, Goods guild_mark 1", "Goods guild_mark 11", "Goods guild_mark 9"], await MailAsync(bob));
        // The old guild keeps what he won for it.
        Assert.Equal(3, (await first[0].HomeAsync()).Goal.Wins);
        Assert.Equal(2, (await ScalarAsync<long>(server.Database, "SELECT count(DISTINCT guild_id) FROM guild_pays WHERE player_id = @me", ("me", bob.Id))));
    }

    /// <summary>It counts for the guild of the beginning. Whoever left it before the end has won for nobody.</summary>
    [Fact]
    public async Task ItCountsForTheGuildOfTheBeginning()
    {
        var (first, second) = (await server.GuildAsync(2, open: true), await server.GuildAsync(1, open: true));
        var bob = first[1];
        var fight = await bob.BeginRaidAsync();
        await bob.LeaveGuildAsync();
        await server.LongAgoAsync(TimeSpan.FromHours(10), bob);
        await bob.JoinAsync((await second[0].HomeAsync()).Info);
        Assert.True(await bob.WonAsync(fight));
        await KeepAsync();
        foreach (var leader in new[] { first[0], second[0] }) Assert.Equal(0, (await leader.HomeAsync()).Goal.Wins);
        // Without a guild at the beginning it counts for none, also after joining.
        var cid = await server.GuestAsync();
        var alone = await cid.BeginRaidAsync();
        await cid.JoinAsync((await second[0].HomeAsync()).Info);
        Assert.False(await cid.WonAsync(alone));
        Assert.False(await cid.WonAsync(Guid.NewGuid()));
        Assert.Equal(0, (await second[0].HomeAsync()).Goal.Wins);
    }

    /// <summary>The week turns: a new goal for everybody, a late win counts for its own week, and one that is too late for the new one.</summary>
    [Fact]
    public async Task TheWeekTurns()
    {
        var all = await server.GuildAsync(2);
        var (ann, bob) = (all[0], all[1]);
        await server.LongAgoAsync(TimeSpan.FromDays(8), all);
        await ann.WinAsync(2);
        await bob.WinAsync();
        await bob.WinAsync();
        // Everything so far was a week ago, and is counted only now.
        await ExecuteAsync(server.Database, "UPDATE guild_wins SET won_at = won_at - interval '7 days' WHERE player_id = ANY(@all)", ("all", all.Select(player => player.Id).ToArray()));
        await KeepAsync();
        // A new week on the page, before anybody has written it down.
        var page = await ann.HomeAsync();
        Assert.Equal((0L, 0L, 0L), (page.Goal.Wins, page.Members[0].Wins, page.Members[1].Wins));
        Assert.All(page.Goal.Steps, step => Assert.Equal((false, false), (step.Reached, step.Mine)));
        var late = await bob.BeginRaidAsync();
        await bob.WonAsync(late);
        await ExecuteAsync(server.Database, "UPDATE guild_wins SET won_at = won_at - interval '7 days' WHERE fight_id = @fight", ("fight", late));
        await ann.WinAsync(2);
        await KeepAsync();
        // The old week had five wins: three steps for both. The new one has two: the first step for Ann.
        Assert.Equal(["Goods guild_mark 11", "Goods guild_mark 9", "Goods guild_mark 9", "Goods ma_1 2"], await MailAsync(ann));
        Assert.Equal(["Goods guild_mark 11", "Goods guild_mark 9", "Goods ma_1 2"], await MailAsync(bob));
        page = await bob.HomeAsync();
        Assert.Equal((2L, 2L, 0L), (page.Goal.Wins, page.Members[0].Wins, page.Members[1].Wins));
        // Now the new week is written down, so one that is still late counts for it: not lost, and not twice.
        var later = await bob.BeginRaidAsync();
        await bob.WonAsync(later);
        await ExecuteAsync(server.Database, "UPDATE guild_wins SET won_at = won_at - interval '7 days' WHERE fight_id = @fight", ("fight", later));
        await KeepAsync();
        await KeepAsync();
        Assert.Equal((3L, 1L), ((await bob.HomeAsync()).Goal.Wins, (await bob.HomeAsync()).Members[1].Wins));
        Assert.Equal(["Goods guild_mark 11", "Goods guild_mark 11", "Goods guild_mark 9", "Goods guild_mark 9", "Goods ma_1 2"], await MailAsync(ann));
        Assert.Equal(3, (await MailAsync(bob)).Length);
    }

    /// <summary>The hour is that of the missions, not midnight.</summary>
    [Fact]
    public void TheWeekTurnsAtTheHourOfTheMissions()
    {
        var clock = new GuildClock(ServerSamplesWith(hour: 7, DayOfWeek.Wednesday));
        var turn = new DateTimeOffset(2026, 12, 23, 7, 0, 0, TimeSpan.Zero); // a Wednesday
        Assert.Equal(new SocialTime(turn, new(2026, 12, 23), new(2026, 12, 23)), clock.At(turn));
        Assert.Equal((new DateOnly(2026, 12, 22), new DateOnly(2026, 12, 16)), (clock.At(turn.AddMilliseconds(-1)).Day, clock.At(turn.AddMilliseconds(-1)).Week));
        Assert.Equal(turn.AddDays(7), clock.EndOf(new(2026, 12, 23)));

        static DailyRules ServerSamplesWith(int hour, DayOfWeek day) => Daily.ServerSamples.Odd with { DayStartsAtUtcHour = hour, WeekStartsOn = day };
    }

    /// <summary>Six win at the same moment while both servers count. No win is lost or counted twice.</summary>
    [Fact]
    public async Task ManyWinsAtOnce()
    {
        var all = await server.GuildAsync(6);
        await Task.WhenAll(all.Select(player => player.WinAsync(5)).Concat(Enumerable.Range(0, 12).Select(async i =>
        {
            await Task.Delay(i * 15);
            await (i % 2 == 0 ? server.Server : server.Second).Keeper().RunOnceAsync(i % 3 == 0, default);
        })));
        await KeepAsync();
        var page = await all[3].HomeAsync();
        Assert.Equal((30L, true), (page.Goal.Wins, page.Members.All(member => member.Wins == 5)));
        foreach (var player in all) Assert.Equal(4, (await MailAsync(player)).Length);
        Assert.Equal(0, await server.WrongGuildsAsync());
    }

    /// <summary>A raid never waits for its guild, whoever holds the lock.</summary>
    [Fact]
    public async Task AWinWaitsForNobody()
    {
        var all = await server.GuildAsync(2);
        var id = (await all[0].HomeAsync()).Info.Id;
        await using var other = new NpgsqlConnection(server.Database + ";Pooling=false");
        await other.OpenAsync();
        await using (var hold = new NpgsqlCommand($"BEGIN; SELECT FROM guilds WHERE id = '{id}' FOR NO KEY UPDATE", other)) await hold.ExecuteNonQueryAsync();
        await all[1].WinAsync().WaitAsync(TimeSpan.FromSeconds(20));
        Assert.Equal(1, (await all[0].HomeAsync()).Goal.Wins);
        await using var end = new NpgsqlCommand("COMMIT", other);
        await end.ExecuteNonQueryAsync();
    }

    /// <summary>One reward that cannot be sent stops no other, and comes the next day, once.</summary>
    [Fact]
    public async Task OneThatFailsStopsNoOther()
    {
        var all = await server.GuildAsync(3);
        foreach (var player in all) await player.WinAsync(2); // six: three steps each
        await server.Server.Keeper().RunOnceAsync(false, default);
        var week = (await server.NowAsync()).Week;
        // Somebody was faster with the id of the job, with another content.
        await using (var scope = server.Server.Services.CreateAsyncScope())
        {
            var day = DateOnly.FromDateTime(DateTime.UtcNow);
            var id = new Guid(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes($"Guild.Goal.{week:yyyy-MM-dd}.1\n{day:yyyy-MM-dd}\n{all[1].Id}")).AsSpan(0, 16));
            await all[1].Phone.Service<ITestBattleService>().End(new() { RequestId = id });
        }
        await server.Server.Mail().RunOnceAsync(default);
        await server.Second.Mail().RunOnceAsync(default);
        var sent = new List<int>();
        foreach (var player in all) sent.Add((await MailAsync(player)).Length);
        Assert.Equal([3, 2, 3], sent);
        // The next day it has another id.
        var knobs = server.Second.Services.GetRequiredService<Daily.DailyKnobs>();
        try
        {
            knobs.Now = DateTimeOffset.UtcNow.AddDays(1);
            await server.Second.Mail().RunOnceAsync(default);
        }
        finally
        {
            knobs.Now = null;
        }
        Assert.Equal(["Goods guild_mark 11", "Goods guild_mark 9", "Goods ma_1 2"], await MailAsync(all[1]));
        Assert.Equal(3, (await MailAsync(all[0])).Length);
    }

    /// <summary>A child gets nothing for what the guild reaches, and what was won before is not lost when the one is back in a guild.</summary>
    [Fact]
    public async Task WhoeverIsClosedGetsNoStep()
    {
        var all = await server.GuildAsync(2);
        await all[1].WinAsync(2);
        await KeepAsync();
        Assert.Single(await MailAsync(all[1]));
        all[1].Is(AgeBand.Child);
        await all[0].WinAsync(2);
        await KeepAsync();
        Assert.Single(await MailAsync(all[1]));
        Assert.Equal(3, (await MailAsync(all[0])).Length);
        Assert.Equal(4, (await all[0].HomeAsync()).Goal.Wins);
    }

    [Fact]
    public async Task TheDatabaseKeepsWhatWasGiven()
    {
        var all = await server.GuildAsync(2);
        await all[0].WinAsync(2);
        await KeepAsync();
        var rows = await server.GuildRowsAsync(all);
        foreach (var sql in new[]
        {
            "UPDATE guild_pays SET mailed_at = NULL WHERE player_id = @a", "UPDATE guild_pays SET mailed_at = now() WHERE player_id = @a", "UPDATE guild_pays SET gives = '[]' WHERE player_id = @a",
            "UPDATE guild_pays SET player_id = @b WHERE player_id = @a", "DELETE FROM guild_pays WHERE player_id = @a", "TRUNCATE guild_pays",
        }) Assert.Equal((sql, PostgresErrorCodes.RestrictViolation), (sql, await StateAsync(sql)));
        foreach (var (state, sql) in new[]
        {
            (PostgresErrorCodes.UniqueViolation, "UPDATE guild_members SET role = 2 WHERE player_id = @b"), (PostgresErrorCodes.CheckViolation, "UPDATE guild_members SET guild_id = NULL WHERE player_id = @b"),
            (PostgresErrorCodes.UniqueViolation, "INSERT INTO guild_members (player_id) VALUES (@b)"),
            (PostgresErrorCodes.UniqueViolation, "INSERT INTO guild_pays (player_id, week, step, guild_id, gives, due_at) SELECT player_id, week, step, guild_id, gives, due_at FROM guild_pays WHERE player_id = @a"),
        }) Assert.Equal((sql, state), (sql, await StateAsync(sql)));
        Assert.Equal(rows, await server.GuildRowsAsync(all));
        await RunAsync("DELETE FROM logins WHERE player_id = @a");
        await RunAsync("DELETE FROM guild_pays WHERE player_id = @a");

        Task RunAsync(string sql) => ExecuteAsync(server.Database, sql, ("a", all[0].Id), ("b", all[1].Id));

        async Task<string> StateAsync(string sql) => (await Assert.ThrowsAsync<PostgresException>(() => RunAsync(sql))).SqlState;
    }

    /// <summary>Old raids go away with a new one of the player, but never a win that still waits. And one for a closed guild is not looked at for ever.</summary>
    [Fact]
    public async Task OldRaidsGoAway()
    {
        var all = await server.GuildAsync(1);
        var ann = all[0];
        var (lost, counted) = (await ann.BeginRaidAsync(), await ann.BeginRaidAsync());
        await ann.WonAsync(counted);
        await KeepAsync();
        var waits = await ann.BeginRaidAsync();
        await ann.WonAsync(waits);
        await ExecuteAsync(server.Database, "UPDATE guild_wins SET begun_at = begun_at - interval '60 days' WHERE player_id = @me", ("me", ann.Id));
        var now = await ann.BeginRaidAsync();
        Assert.Equal([waits, now], await FightsAsync());
        Assert.DoesNotContain(lost, await FightsAsync());
        await ann.LeaveGuildAsync();
        Assert.True(await ann.WonAsync(now));
        await using (var connection = new NpgsqlConnection(server.Database))
        {
            await connection.OpenAsync();
            Assert.Empty(await GuildStore.GuildsWithWinsAsync(sql => new(sql, connection), Guid.Empty, 1_000, default));
        }
        await ExecuteAsync(server.Database, "UPDATE guild_wins SET begun_at = begun_at - interval '60 days' WHERE player_id = @me", ("me", ann.Id));
        await ann.BeginRaidAsync();
        Assert.Empty(await FightsAsync());

        async Task<Guid[]> FightsAsync() => await ScalarAsync<Guid[]>(server.Database, "SELECT coalesce(array_agg(fight_id ORDER BY begun_at), '{}') FROM guild_wins WHERE player_id = @me", ("me", ann.Id));
    }

    /// <summary>What a room and the shop ask.</summary>
    [Fact]
    public async Task WhatOthersAsk()
    {
        var all = await server.GuildAsync(2);
        var alone = await server.GuestAsync();
        var id = (await all[0].HomeAsync()).Info.Id;
        Assert.Equal([id, id, null], await AskAsync());
        all[1].Is(AgeBand.Child);
        Assert.Equal([id, null, null], await AskAsync());

        async Task<Guid?[]> AskAsync()
        {
            await using var scope = server.Second.Services.CreateAsyncScope();
            await using var connection = new NpgsqlConnection(server.Database);
            await connection.OpenAsync();
            var answers = new List<Guid?>();
            foreach (var player in new[] { all[0], all[1], alone }) answers.Add(await scope.ServiceProvider.GetRequiredService<PlayerGuild>().GuildOfAsync(sql => new(sql, connection), player.Id, default));
            return [.. answers];
        }
    }

    private async Task KeepAsync()
    {
        await Task.WhenAll(server.Server.Keeper().RunOnceAsync(false, default), server.Second.Keeper().RunOnceAsync(false, default));
        await Task.WhenAll(server.Server.Mail().RunOnceAsync(default), server.Second.Mail().RunOnceAsync(default));
    }

    private static async Task<string[]> MailAsync(FriendPlayer player) =>
        [.. (await player.Phone.MailAsync()).Select(mail => string.Join(", ", mail.Things.Select(thing => $"{thing.Kind} {thing.Id} {thing.Count}").Order(StringComparer.Ordinal))).Order(StringComparer.Ordinal)];

    private Task<long> WalletAsync(FriendPlayer player, string item) => ScalarAsync<long>(server.Database, "SELECT coalesce(sum(amount), 0)::bigint FROM wallet WHERE player_id = @me AND item = @item", ("me", player.Id), ("item", item));
}
