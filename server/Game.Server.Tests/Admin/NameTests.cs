using System.Net;
using Game.Contracts;
using Game.Server.Tests.Box;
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
        Assert.Contains("Not on this page yet", page);
        Assert.Contains("Players. They have no names that players choose yet", page);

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
        Assert.Equal(["name.reset false other_name", "name.reset true", "name.reset false other_name", "name.reset true", "name.close true", "name.close false no_report"], await one.LogAsync(line));
        Assert.Equal(3L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log WHERE about = @id", ("id", id)));
        Assert.DoesNotContain(log.Lines, text => text.Contains("Rude", StringComparison.Ordinal));
        Assert.Equal(0L, await ScalarAsync<long>(database, "SELECT count(*) FROM admin_log l WHERE l::text LIKE '%Rude%'"));

        Task<T> OfAsync<T>(string what, string name) => ScalarAsync<T>(database, $"SELECT {what} FROM test_names WHERE name = @name", ("name", name));
        Task<AdminAnswer> ResetAsync(Guid about, Guid seen) => browser.PostAsync("/Names", "/Names?handler=reset", ("kind", "Guilds"), ("about", about.ToString()), ("mark", seen.ToString()));
        Task<AdminAnswer> CloseAsync(Guid report) => browser.PostAsync("/Names", "/Names?handler=close", ("kind", "Guilds"), ("report", report.ToString()));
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
}
