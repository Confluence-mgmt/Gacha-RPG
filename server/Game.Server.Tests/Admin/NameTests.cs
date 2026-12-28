using System.Net;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Tests.Box;
using Game.Server.Tests.Social;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Admin;

public sealed partial class AdminTests
{
    /// <summary>Through the seam that every feature with names uses: Admin/README.md, "Names".</summary>
    [Fact]
    public async Task Names()
    {
        const string Rude = "Rude <script>alert(1)</script>";
        var database = await postgres.NewDatabaseAsync();
        var log = new LogCatcher();
        await using var one = await AdminServer.StartAsync(database, log);
        await using var two = await AdminServer.StartAsync(database, log);
        using var browser = await one.LoggedInAsync();

        // What is not built yet is said, and not shown as "no reports".
        var page = (await browser.GetAsync("/Names")).Text;
        Assert.Contains("No open report", page);
        Assert.Contains("Players cannot report a name yet", Parts(page)["Players"]);
        Assert.Equal(["Guilds", "Players", "Tests"], Parts(page).Keys.Order()); // so there is no "Not on this page yet": both that the founder expects are there

        var (leader, gone) = (await one.NewPlayerAsync(), await one.NewPlayerAsync());
        await ExecuteAsync(database, "CREATE TABLE test_names (report uuid DEFAULT gen_random_uuid(), id uuid DEFAULT gen_random_uuid(), mark uuid DEFAULT gen_random_uuid(), name text, leader uuid, open boolean DEFAULT true, by_admin text)");
        foreach (var (name, who) in new[] { (Rude, leader), ("Fine people", leader), ("Of nobody", gone) })
            await ExecuteAsync(database, "INSERT INTO test_names (name, leader) VALUES (@name, @leader)", ("name", name), ("leader", who.Id));
        await ExecuteAsync(database, "DELETE FROM logins WHERE player_id = @me", ("me", gone.Id)); // as a deletion does
        var line = await one.LogEndAsync();

        page = (await browser.GetAsync("/Names")).Text;
        Assert.Contains("Rude &lt;script&gt;alert(1)&lt;/script&gt;", page);
        Assert.DoesNotContain("<script", page);

        // The leader was faster: the words that the admin saw are gone, so nothing is taken away.
        var (id, mark) = (await OfAsync<Guid>("id", Rude), await OfAsync<Guid>("mark", Rude));
        Assert.Equal(HttpStatusCode.Conflict, (await ResetAsync(id, Guid.NewGuid())).Status);
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM test_names WHERE name = @name", ("name", Rude)));

        // Pressed twice at one moment, once done.
        var answers = await Task.WhenAll(ResetAsync(id, mark), ResetAsync(id, mark));
        Assert.Equal([HttpStatusCode.Redirect, HttpStatusCode.Conflict], answers.Select(answer => answer.Status).Order());
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM test_names WHERE name = @name", ("name", Rude)));
        await ResetAsync(await OfAsync<Guid>("id", "Of nobody"), await OfAsync<Guid>("mark", "Of nobody"));
        var fine = await OfAsync<Guid>("report", "Fine people");
        Assert.Equal(HttpStatusCode.Redirect, (await CloseAsync(fine)).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await CloseAsync(fine)).Status);
        Assert.Equal("Fine people", await ScalarAsync<string>(database, "SELECT name FROM test_names WHERE report = @id", ("id", fine)));

        // The log holds the id of what is there, and never one that somebody made up.
        foreach (var made in new[] { Guid.NewGuid(), Guid.NewGuid() })
        {
            await ResetAsync(made, made);
            await CloseAsync(made);
            Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log WHERE about = @id", ("id", made)));
        }

        // One mail, whatever number of servers send. It does not repeat the name, and somebody who is gone gets none.
        await Task.WhenAll(Enumerable.Range(0, 6).Select(i => (i % 2 == 0 ? one : two).Job().TellAsync(default)));
        await AdminSteps.UntilAsync("the mails", () => ScalarAsync<bool>(database, "SELECT NOT EXISTS (SELECT FROM name_notices WHERE told_at IS NULL)"));
        using var phone = one.Connect(leader.Token);
        var mail = Assert.Single((await phone.Service<IBoxService>().GetMail(new())).Mail);
        Assert.Equal(("Admin.NameReset", "gold", 1L), (mail.Reason, mail.Things.Single().Id, mail.Things.Single().Count));
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM mail"));
        // Also when a server has an old list, or lost the note: the request of the mail is the same one.
        await ExecuteAsync(database, "UPDATE name_notices SET told_at = NULL");
        await two.Job().TellAsync(default);
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM mail"));

        // The two that were pressed at one moment are written down in the order in which the database let them in.
        Assert.Equal(["name.reset false other_name", "name.reset true", "name.reset false other_name", "name.reset true", "name.close true", "name.close false no_report",
            "name.reset false other_name", "name.close false no_report", "name.reset false other_name", "name.close false no_report"], await one.LogAsync(line));
        Assert.Equal(3L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log WHERE about = @id", ("id", id)));
        Assert.DoesNotContain(log.Lines, text => text.Contains("Rude", StringComparison.Ordinal));
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log l WHERE l::text LIKE '%Rude%'"));

        Task<T> OfAsync<T>(string what, string name) => ScalarAsync<T>(database, $"SELECT {what} FROM test_names WHERE name = @name", ("name", name));
        Task<AdminAnswer> ResetAsync(Guid about, Guid seen) => browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Tests"), ("about", about.ToString()), ("mark", seen.ToString()));
        Task<AdminAnswer> CloseAsync(Guid report) => browser.PostAsync("/Names", "/Names?handler=close", ("kind", "Tests"), ("report", report.ToString()));
    }

    /// <summary>What the founder expects there and no feature brings is said, and not shown as "no reports".</summary>
    [Fact]
    public async Task NamesThatAreNotThereYet()
    {
        await using var server = await AdminServer.StartAsync(await postgres.NewDatabaseAsync(), null, SeamFeature.NoPlayers);
        using var browser = await server.LoggedInAsync();
        var parts = Parts((await browser.GetAsync("/Names")).Text);
        Assert.Contains("Players. They have no names that players choose yet", parts["Not on this page yet"]);
        Assert.DoesNotContain("Players", parts.Keys);
    }

    [Fact]
    public async Task NamesOfNobodyAreRefused()
    {
        using var browser = await _server.LoggedInAsync();
        var line = await _server.LogEndAsync();
        Assert.Equal(HttpStatusCode.Conflict, (await browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Rooms"), ("about", Guid.NewGuid().ToString()))).Status);
        Assert.Equal(HttpStatusCode.Conflict, (await browser.PostAsync("/Names", "/Names?handler=close", ("kind", ""))).Status);
        Assert.Equal(["name.reset false bad_form", "name.close false bad_form"], await _server.LogAsync(line));
    }

    /// <summary>Notices that cannot be sent hold up nobody. One that is so old that a repeat could be a second mail ends.</summary>
    [Fact]
    public async Task NamesOldNoticesEnd()
    {
        var log = new LogCatcher();
        var database = await postgres.NewDatabaseAsync();
        await using var server = await AdminServer.StartAsync(database, log);
        var (old, stuck, fresh) = (await server.NewPlayerAsync(), await server.NewPlayerAsync(), await server.NewPlayerAsync());
        await ExecuteAsync(database, "ALTER TABLE mail ADD CONSTRAINT stuck CHECK (player_id <> '" + stuck.Id + "')");
        await ExecuteAsync(database, "INSERT INTO name_notices (player_id, at) SELECT @me, now() - interval '6 days' FROM generate_series(1, 500)", ("me", old.Id));
        await ExecuteAsync(database, "INSERT INTO name_notices (player_id) SELECT @me FROM generate_series(1, 500)", ("me", stuck.Id));
        await ExecuteAsync(database, "INSERT INTO name_notices (player_id) VALUES (@me)", ("me", fresh.Id));
        await server.Job().TellAsync(default);
        Assert.Equal(1L, await ScalarAsync<long>(database, "SELECT count(*) FROM name_notices WHERE told_at IS NOT NULL AND player_id = @me", ("me", fresh.Id)));
        Assert.Equal((500L, 0L), (await ScalarAsync<long>(database, "SELECT count(*) FROM name_notices WHERE given_up_at IS NOT NULL AND player_id = @me", ("me", old.Id)),
            await ScalarAsync<long>(database, "SELECT count(*) FROM mail WHERE player_id = @me", ("me", old.Id))));
        Assert.DoesNotContain(log.Lines, text => text.Contains(old.Id.ToString(), StringComparison.Ordinal));
        Assert.Contains(log.Lines, text => text.Contains("500 players were never told", StringComparison.Ordinal));
    }

    /// <summary>A real guild, reported from a phone and taken away on the page.</summary>
    [Fact]
    public async Task NamesOfGuilds()
    {
        var guilds = new FriendServer(postgres) { Settings = AdminOn };
        await guilds.InitializeAsync();
        try
        {
            var (server, database) = (guilds.Server, guilds.Database);
            using var browser = await server.LoggedInAsync();
            var all = await guilds.GuildAsync(3, open: true);
            var (leader, teller) = (all[0], await guilds.GuestAsync());
            await leader.EditAsync(about: "Come and see");
            var info = (await leader.HomeAsync()).Info;
            await teller.ReportAsync(info);
            await all[1].ReportAsync(info, GuildReportReason.About);

            var page = (await browser.GetAsync("/Names")).Text;
            Assert.Contains($"<td>{info.Name}</td>", page);
            Assert.Contains("<td>Come and see</td>", page);
            Assert.Contains("<td>the text</td>", page);
            foreach (var by in new[] { teller, all[1] }) Assert.DoesNotContain(by.Id.ToString(), page); // who reported is nobody's business, not even here

            // The button sends what stands in its row, so that is what the reset below sends too.
            Assert.Contains($"name=\"about\" value=\"{info.Id}\"><input type=\"hidden\" name=\"mark\" value=\"{info.Mark}\"", page);

            // The log gets no id that somebody made up.
            var made = Guid.NewGuid();
            await browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Guilds"), ("about", made.ToString()), ("mark", made.ToString()));
            await browser.PostAsync("/Names", "/Names?handler=close", ("kind", "Guilds"), ("report", made.ToString()));
            Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log WHERE about = @id", ("id", made)));

            // The leader changed the words meanwhile: what the admin saw is gone.
            await leader.EditAsync(about: "Come and look");
            Assert.Equal(HttpStatusCode.Conflict, (await ResetAsync(info)).Status);
            info = (await leader.HomeAsync()).Info;
            Assert.Equal("Come and look", info.About);

            Assert.Equal(HttpStatusCode.Redirect, (await ResetAsync(info)).Status);
            var after = (await leader.HomeAsync()).Info;
            Assert.StartsWith("Guild ", after.Name);
            Assert.Equal("", after.About);
            Assert.DoesNotContain(info.Name, (await browser.GetAsync("/Names")).Text); // both reports are done
            await server.Job().TellAsync(default);
            Assert.Equal(leader.Id, await ScalarAsync<Guid>(database, "SELECT string_agg(player_id::text, ',')::uuid FROM mail WHERE reason = 'Admin.NameReset'"));

            await teller.ReportAsync(after);
            var report = await ScalarAsync<Guid>(database, "SELECT id FROM guild_reports WHERE done_at IS NULL");
            Assert.Equal(HttpStatusCode.Redirect, (await browser.PostAsync("/Names", "/Names?handler=close", ("kind", "Guilds"), ("report", report.ToString()))).Status);
            Assert.Equal(after.Name, (await leader.HomeAsync()).Info.Name);

            // The log, which the export of the leader shows, does not say who reported.
            Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log l WHERE strpos(l::text, @one) > 0 OR strpos(l::text, @two) > 0", ("one", teller.Id.ToString()), ("two", all[1].Id.ToString())));

            // Guilds have a switch of their own. Friends go on, and nobody is kept in a guild.
            await browser.SwitchOffAsync("feature:Guilds", "No guilds today");
            await RefusedAsync(SwitchesErrorCodes.Off, SwitchKinds.Feature, "Guilds", "No guilds today", () => leader.EditAsync(about: "Hello"));
            await all[2].Friends.SayHere(new() { RequestId = Guid.NewGuid() });
            await all[2].LeaveGuildAsync();

            Task<AdminAnswer> ResetAsync(GuildInfo seen) => browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Guilds"), ("about", seen.Id.ToString()), ("mark", seen.Mark.ToString()));
        }
        finally
        {
            await guilds.DisposeAsync();
        }
    }

    /// <summary>The leader deletes the account at the moment of the reset. It waits for the deletion, and leaves no notice behind.</summary>
    [Fact]
    public async Task NamesAndADeletionAtOneMoment()
    {
        var guilds = new FriendServer(postgres) { Settings = AdminOn };
        await guilds.InitializeAsync();
        try
        {
            using var browser = await guilds.Server.LoggedInAsync();
            var leader = (await guilds.GuildAsync(2))[0];
            var info = (await leader.HomeAsync()).Info;
            Task<AdminAnswer> reset;
            await using (var connection = new Npgsql.NpgsqlConnection(guilds.Database))
            {
                await connection.OpenAsync();
                await using var deletion = await connection.BeginTransactionAsync();
                // As AccountEraser does it: under the player's lock, the notices before the logins.
                await RunAsync("SELECT FROM players WHERE id = @me FOR NO KEY UPDATE");
                await RunAsync("DELETE FROM name_notices WHERE player_id = @me");
                await RunAsync("DELETE FROM logins WHERE player_id = @me");
                reset = browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Guilds"), ("about", info.Id.ToString()), ("mark", info.Mark.ToString()));
                await AdminSteps.UntilAsync("the reset waits", async () => reset.IsCompleted || await ScalarAsync<bool>(guilds.Database,
                    "SELECT EXISTS (SELECT FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock' AND query LIKE 'SELECT FROM players%')"));
                Assert.False(reset.IsCompleted, "the reset did not wait for the deletion");
                await deletion.CommitAsync();

                async Task RunAsync(string sql)
                {
                    await using var run = new Npgsql.NpgsqlCommand(sql, connection, deletion);
                    run.Parameters.AddWithValue("me", leader.Id);
                    await run.ExecuteNonQueryAsync();
                }
            }
            Assert.Equal(HttpStatusCode.Redirect, (await reset).Status);
            Assert.Equal((1L, 0L), (await ScalarAsync<long>(guilds.Database, "SELECT count(*) FROM guild_resets"), await ScalarAsync<long>(guilds.Database, "SELECT count(*) FROM name_notices")));
        }
        finally
        {
            await guilds.DisposeAsync();
        }
    }
}
