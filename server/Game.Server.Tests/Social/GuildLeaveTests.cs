using System.Text;
using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Social;
using Game.Server.Tests.Privacy;
using Microsoft.Extensions.DependencyInjection;
using Newtonsoft.Json.Linq;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Social.FriendPlayer;

namespace Game.Server.Tests.Social;

/// <summary>Guilds and the real deletion and export of an account.</summary>
[Collection(ServerTests.Name)]
public sealed class GuildLeaveTests(FriendServer server) : IClassFixture<FriendServer>, IAsyncLifetime
{
    public Task InitializeAsync()
    {
        foreach (var one in new[] { server.Server, server.Second }) one.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        return Task.CompletedTask;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    /// <summary>The next one leads from the moment of the question, a change of mind brings nothing back, and the job leaves no row.</summary>
    [Fact]
    public async Task ALeaderWhoWaits()
    {
        var all = await server.GuildAsync(3, officers: 1);
        var (ann, bob, cid) = (all[0], all[1], all[2]);
        await RowsEverywhereAsync(ann, bob);
        await bob.HandOverAsync(ann);
        Assert.True((await WarningAsync(ann)).LeadsGuild);
        foreach (var player in new[] { bob, cid }) Assert.False((await WarningAsync(player)).LeadsGuild);

        await DeleteAsync(ann, DeletionChoice.AfterWait);
        Assert.Equal([(bob.Tag, GuildPlace.Leader), (cid.Tag, GuildPlace.Member)], (await bob.HomeAsync()).Members.Select(member => (member.Tag, member.Role)));
        await Privacy(ann).KeepAccount(new() { RequestId = Guid.NewGuid() });
        Assert.Null((await ann.GuildPageAsync()).Guild);
        Assert.Equal(2, (await bob.HomeAsync()).Members.Length);

        Assert.False((await WarningAsync(ann)).LeadsGuild);
        await DeleteAsync(ann, DeletionChoice.AfterWait);
        Assert.NotEqual(0, await RowsOfAsync(ann));
        await WaitIsOverAsync(ann);
        await PrivacyServer.JobOf(server.Second).RunOnceAsync(default);
        await GoneAsync(ann);
        await StillFineAsync(bob, cid);
    }

    /// <summary>The same in the one call, also when the wait had begun already.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ALeaderAtOnce(bool afterAWait)
    {
        var all = await server.GuildAsync(2);
        var (ann, bob) = (all[0], all[1]);
        await RowsEverywhereAsync(ann, bob);
        if (afterAWait) await DeleteAsync(ann, DeletionChoice.AfterWait);
        await DeleteAsync(ann, DeletionChoice.Now);
        await GoneAsync(ann);
        Assert.Equal([(bob.Tag, GuildPlace.Leader)], (await bob.HomeAsync()).Members.Select(member => (member.Tag, member.Role)));
        await StillFineAsync(bob);
    }

    /// <summary>With the last one the guild ends. Nothing that was typed for it stays, and the name is free.</summary>
    [Fact]
    public async Task TheLastOne()
    {
        var (ann, bob) = (await server.GuestAsync(), await server.GuestAsync());
        var name = GuildSamples.NewName();
        var guild = await ann.FoundAsync(name, "come-in all");
        await ann.InviteAsync(bob.Code);
        await bob.JoinAsync(guild);
        await bob.LeaveGuildAsync();
        Assert.True((await WarningAsync(ann)).LeadsGuild);
        await DeleteAsync(ann, DeletionChoice.Now);

        await GoneAsync(ann);
        Assert.Equal(("-", "", 0, true), (await OfAsync<string>("name"), await OfAsync<string>("about"), await OfAsync<int>("members"), await OfAsync<bool>("closed_at IS NOT NULL")));
        Assert.Empty(await bob.SearchAsync(name));
        await server.LongAgoAsync(TimeSpan.FromHours(10), bob);
        Assert.NotEqual(guild.Id, (await bob.FoundAsync(name)).Id);
        Assert.Equal(0, await server.WrongGuildsAsync());

        Task<T> OfAsync<T>(string column) => ScalarAsync<T>(server.Database, $"SELECT {column} FROM guilds WHERE id = @g", ("g", guild.Id));
    }

    /// <summary>The leader goes at the moment at which others come in, are let in, and leave. On two servers, both ways of deleting.</summary>
    [Fact]
    public async Task WhileSomebodyComesIn()
    {
        for (var round = 0; round < 10; round++)
        {
            var all = await server.GuildAsync(2, officers: 1, open: round % 3 > 0);
            var (ann, bob) = (all[0], all[1]);
            var (cid, dan) = (await server.GuestAsync(), await server.GuestAsync());
            var guild = (await ann.HomeAsync()).Info;
            var alone = await server.GuestAsync();
            var other = await alone.FoundAsync(open: true);
            await ann.InviteAsync(dan.Code);
            var (annLeaves, aloneLeaves) = (await RequestAsync(ann, round % 2 == 0 ? DeletionChoice.Now : DeletionChoice.AfterWait), await RequestAsync(alone, DeletionChoice.Now));
            var joins = JoinAsync(cid.GuildsOnSecondPhone, other);
            await Task.WhenAll(
                QuietAsync(async () => await Privacy(ann).DeleteAccount(annLeaves)), QuietAsync(async () => await alone.SecondPhone.Service<IPrivacyService>().DeleteAccount(aloneLeaves)), joins,
                JoinAsync(dan.Guilds, guild), QuietAsync(async () => await bob.LeaveGuildAsync()));
            Assert.Equal(0, await server.WrongGuildsAsync());
            // Whoever came in before the last one went has the guild now. Otherwise it is gone, and with it the question.
            var home = (await cid.GuildPageAsync()).Guild;
            var isClosed = await ScalarAsync<bool>(server.Database, "SELECT closed_at IS NOT NULL FROM guilds WHERE id = @g", ("g", other.Id));
            Assert.Equal(isClosed, home == null);
            if (home != null) Assert.Equal((other.Id, GuildPlace.Leader, 1), (home.Info.Id, home.MyRole, home.Members.Length));
            await GoneAsync(alone);
        }

        static Task JoinAsync(IGuildService guilds, GuildInfo guild) => QuietAsync(async () => await guilds.JoinGuild(Join(guild)));
    }

    /// <summary>
    /// The job goes through the tables in one order and a step of a guild in another. With the lock of the guild neither waits for
    /// a row of the other. Without it both stood still until the database threw one of them out. The lock of the player comes first,
    /// as in a step that has to do with this player.
    /// </summary>
    [Theory]
    [InlineData("SELECT 1 FROM guilds WHERE id = @g FOR NO KEY UPDATE", "UPDATE guild_reports SET done_at = now() WHERE by_id = @p")]
    [InlineData("SELECT 1 FROM friend_books WHERE player_id = @p FOR NO KEY UPDATE", "SELECT 1 FROM guilds WHERE id = @g FOR NO KEY UPDATE")]
    public async Task TheJobWaitsForAStepOfAGuild(string first, string then)
    {
        var all = await server.GuildAsync(2, officers: 1);
        var (ann, bob, cid) = (all[0], all[1], await server.GuestAsync());
        await ann.InviteAsync(cid.Code);
        await ann.ReportAsync((await ann.HomeAsync()).Info);
        await DeleteAsync(ann, DeletionChoice.AfterWait);
        await WaitIsOverAsync(ann);

        await using var connection = new NpgsqlConnection(server.Database);
        await connection.OpenAsync();
        await using var step = await connection.BeginTransactionAsync();
        var guild = (await bob.HomeAsync()).Info.Id;
        await RunAsync(first);
        if (then.StartsWith("UPDATE", StringComparison.Ordinal)) await RunAsync(then);
        var job = PrivacyServer.JobOf(server.Second).RunOnceAsync(default);
        await using var look = NpgsqlDataSource.Create(server.Database);
        while (!await WaitsAsync()) await Task.Delay(20);
        await RunAsync(then);
        await RunAsync("UPDATE guild_invites SET hidden = true WHERE by_id = @p");
        await step.CommitAsync();
        await job;
        await GoneAsync(ann);

        async Task RunAsync(string sql)
        {
            await using var run = new NpgsqlCommand(sql, connection, step) { Parameters = { new("g", guild), new("p", ann.Id) } };
            await run.ExecuteNonQueryAsync();
        }

        async Task<bool> WaitsAsync()
        {
            Assert.False(job.IsCompleted, "it did not wait at all");
            await using var read = look.CreateCommand("SELECT EXISTS (SELECT FROM pg_stat_activity WHERE @me = ANY(pg_blocking_pids(pid)))");
            read.Parameters.AddWithValue("me", connection.ProcessID);
            return (bool)(await read.ExecuteScalarAsync())!;
        }
    }

    /// <summary>The export is no way around the game: a request that was declined looks like one that waits.</summary>
    [Fact]
    public async Task TheExportTellsNoNo()
    {
        var all = await server.GuildAsync(2, officers: 1);
        var (ann, bob) = (all[0], all[1]);
        var (cid, dan) = (await server.GuestAsync(), await server.GuestAsync());
        foreach (var player in new[] { cid, dan }) await player.JoinAsync((await ann.HomeAsync()).Info);
        await ann.DeclineMemberAsync((await ann.HomeAsync()).Asking.Single(asking => asking.Tag == cid.Tag).Id);
        await ExecuteAsync(server.Database, "UPDATE guild_requests SET asked_at = '2026-12-24 05:06:07Z' WHERE player_id = ANY(@both)", ("both", new[] { cid.Id, dan.Id }));
        var (no, waits) = (Part(await ExportAsync(cid), "guild_requests"), Part(await ExportAsync(dan), "guild_requests"));
        Assert.Equal(waits.ToString(), no.ToString());
        var entry = (JObject)no["entries"]!.Single();
        Assert.Equal(((await ann.HomeAsync()).Info.Id.ToString(), false), ((string)entry["guild_id"]!, (bool)entry["taken"]!));
        Assert.Equal(["guild_id", "asked_at", "taken"], entry.Properties().Select(field => field.Name));

        // To a code that nobody has, to somebody who declined, to somebody who waits: for the officer they are the same three.
        var eve = await server.GuestAsync();
        await bob.InviteAsync(FriendCode.New());
        await bob.InviteAsync(eve.Code);
        await bob.InviteAsync((await server.GuestAsync()).Code);
        await eve.DeclineInviteAsync((await eve.GuildPageAsync()).Invites.Single().Id);
        await ExecuteAsync(server.Database, "UPDATE guild_invites SET invited_at = '2026-12-24 05:06:07Z' WHERE by_id = @me", ("me", bob.Id));
        var invites = Part(await ExportAsync(bob), "guild_invites")["entries"]!.Cast<JObject>().ToArray();
        Assert.All(invites, one => Assert.Equal(["guild_id", "invited_at"], one.Properties().Select(field => field.Name)));
        var sent = invites.Select(one => one.ToString()).ToArray();
        Assert.Equal(3, sent.Length);
        Assert.Single(sent.Distinct());
        // And the one who was invited reads nothing of it: what the game did not show would be there too.
        var theirs = await ExportAsync(eve);
        Assert.Empty(Part(theirs, "guild_invites")["entries"]!);
        Assert.DoesNotContain(bob.Id.ToString(), theirs.ToString(), StringComparison.Ordinal);
    }

    /// <summary>What a member reads, with the values worked out by hand.</summary>
    [Fact]
    public async Task TheExportOfAMember()
    {
        var all = await server.GuildAsync(2, officers: 1);
        await all[1].WinAsync(2);
        await all[0].GuildPageAsync();
        await server.Server.Keeper().RunOnceAsync(false, default);
        var guild = (await all[1].HomeAsync()).Info;
        await all[1].ReportAsync(guild, GuildReportReason.About);
        var file = await ExportAsync(all[1]);
        var member = Part(file, "guild_members")["entries"]!.Single();
        Assert.Equal((guild.Id.ToString(), 1, 2), ((string)member["guild_id"]!, (int)member["role"]!, (int)member["wins"]!));
        Assert.Equal(2, Part(file, "guild_wins")["entries"]!.Count());
        var report = (JObject)Part(file, "guild_reports")["entries"]!.Single();
        Assert.Equal((guild.Id.ToString(), 2), ((string)report["guild_id"]!, (int)report["reason"]!));
        Assert.DoesNotContain(guild.Name, file.ToString(), StringComparison.Ordinal);
        Assert.Equal(["guild_invites", "guild_members", "guild_pays", "guild_removals", "guild_reports", "guild_requests", "guild_wins"],
            file["parts"]!.Select(part => (string)part["name"]!).Where(name => name.StartsWith("guild", StringComparison.Ordinal)));
    }

    /// <summary>A row in each table: an own invitation and one of others, a request, a removal, wins, a reward and a report.</summary>
    private async Task RowsEverywhereAsync(FriendPlayer ann, FriendPlayer bob)
    {
        var guest = await server.GuestAsync();
        await ann.InviteAsync(guest.Code);
        await ann.ReportAsync((await ann.HomeAsync()).Info);
        await ann.WinAsync(2);
        await ann.HandOverAsync(bob);
        await server.Server.Keeper().RunOnceAsync(false, default);
        var other = await guest.FoundAsync();
        await ExecuteAsync(server.Database, "INSERT INTO guild_removals (guild_id, player_id, removed_at, day) VALUES (@g, @me, now(), current_date)", ("g", other.Id), ("me", ann.Id));
        await ExecuteAsync(server.Database, "INSERT INTO guild_invites (guild_id, to_id, by_id, invited_at, hidden, dead) VALUES (@g, @me, @by, now(), false, false)", ("g", other.Id), ("me", ann.Id), ("by", guest.Id));
        await ExecuteAsync(server.Database, "INSERT INTO guild_pays (player_id, week, step, guild_id, gives, due_at) VALUES (@me, '2020-01-02', 0, @g, '[{\"Item\": \"guild_mark\", \"Count\": 1}]', now())", ("g", other.Id), ("me", ann.Id));
        foreach (var table in new[] { "guild_members", "guild_invites", "guild_removals", "guild_wins", "guild_pays", "guild_reports" }) Assert.NotEqual(0, await RowsOfAsync(ann, table));
    }

    /// <summary>The account is gone, no row of any guild table says its number, and it is in no guild.</summary>
    private async Task GoneAsync(FriendPlayer player)
    {
        Assert.Equal(0L, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM logins WHERE player_id = @me", ("me", player.Id)));
        Assert.Equal(0, await RowsOfAsync(player));
    }

    /// <summary>The jobs of the guilds have nothing to do with the account any more and no trouble because of it.</summary>
    private async Task StillFineAsync(params FriendPlayer[] left)
    {
        Assert.Equal(0, await server.WrongGuildsAsync());
        var before = await server.GuildRowsAsync(left);
        await server.Server.Keeper().RunOnceAsync(true, default);
        await server.Second.Mail().RunOnceAsync(default);
        Assert.Equal(0L, await ScalarAsync<long>(server.Database, "SELECT count(*) FROM guild_pays p WHERE NOT EXISTS (SELECT FROM logins l WHERE l.player_id = p.player_id)"));
        Assert.Equal(left.Length, (await left[0].HomeAsync()).Members.Length);
        Assert.Contains(left[0].Id.ToString(), before, StringComparison.Ordinal);
    }

    private async Task<long> RowsOfAsync(FriendPlayer player, string? only = null)
    {
        var sum = 0L;
        foreach (var table in only != null ? [only] : new[] { "guilds", "guild_names", "guild_members", "guild_invites", "guild_requests", "guild_removals", "guild_wins", "guild_pays", "guild_reports", "guild_resets" })
            sum += await ScalarAsync<long>(server.Database, $"SELECT count(*) FROM {table} t WHERE strpos(t::text, @me::text) > 0", ("me", player.Id));
        return sum;
    }

    private Task WaitIsOverAsync(FriendPlayer player) => ExecuteAsync(server.Database, "UPDATE privacy_deletions SET ends_at = now() - interval '1 minute' WHERE player_id = @me", ("me", player.Id));

    private static IPrivacyService Privacy(FriendPlayer player) => player.Phone.Service<IPrivacyService>();

    private static async Task<DeletionWarningInfo> WarningAsync(FriendPlayer player, DeletionChoice choice = DeletionChoice.AfterWait) => await Privacy(player).GetDeletionWarning(new() { Choice = choice });

    private static async Task<DeleteAccountRequest> RequestAsync(FriendPlayer player, DeletionChoice choice) => new() { RequestId = Guid.NewGuid(), Choice = choice, Seen = await WarningAsync(player, choice) };

    private static async Task DeleteAsync(FriendPlayer player, DeletionChoice choice) => await Privacy(player).DeleteAccount(await RequestAsync(player, choice));

    private static async Task<JObject> ExportAsync(FriendPlayer player)
    {
        var info = await Privacy(player).ExportData(new() { RequestId = Guid.NewGuid() });
        var file = new MemoryStream();
        for (var part = 0; part < info.Parts; part++) file.Write((await Privacy(player).GetExportPart(new() { Id = info.Id, Part = part })).Content);
        return JObject.Parse(Encoding.UTF8.GetString(file.ToArray()));
    }

    private static JToken Part(JObject file, string table) => file["parts"]!.Single(part => (string)part["name"]! == table);

    private static async Task QuietAsync(Func<Task> call)
    {
        if (await Record.ExceptionAsync(call) is { } error) Assert.NotEqual(Grpc.Core.StatusCode.Internal, Assert.IsType<Grpc.Core.RpcException>(error).StatusCode);
    }
}
