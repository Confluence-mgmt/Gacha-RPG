using System.Collections.Concurrent;
using System.Text;
using Game.Contracts;
using Game.Server.Arena;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Privacy;
using Game.Server.Tests.Social;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>An account is deleted, by the real calls and the real job. Nobody else may lose anything, and nobody may meet a player who is gone.</summary>
[Collection(ServerTests.Name)]
public sealed class ArenaLeaveTests(PostgresFixture postgres)
{
    private static readonly string[] Tables = ["arena_players", "arena_defenses", "arena_offers", "arena_fights", "arena_tables", "arena_paid"];

    [Fact]
    public async Task NobodyElseLosesAnything()
    {
        await using var arena = await StartAsync();
        using var gone = await arena.NewMasterAsync(1_300, ["u_three"]);
        using var attacked = await arena.NewMasterAsync(1_300);
        using var looks = await arena.NewMasterAsync(1_300);
        await attacked.SetAsync("lost_count = 1, lost_at = seen_at");
        var list = (await looks.FindAsync()).Now.Opponents;
        var line = await LineOfAsync(arena, looks, gone); // both of them are on it, because there is nobody else yet
        using var attacker = await arena.NewMasterAsync(1_300);
        using var loser = await arena.NewMasterAsync(1_300);
        var (own, win, loss) = (await gone.StartAsync(await gone.OfferAsync(attacked)), await attacker.StartAsync(await attacker.OfferAsync(gone)), await loser.StartAsync(await loser.OfferAsync(gone)));
        Assert.NotNull((await gone.OpenAsync()).Now.FightEndsAtMs);

        // What the file says of a fight is not who the others are.
        var file = await ExportAsync(gone);
        Assert.Contains(own.Token.ToString(), file, StringComparison.Ordinal);
        foreach (var other in new[] { attacked, attacker, loser, looks }) Assert.DoesNotContain(other.Id.ToString(), file, StringComparison.Ordinal);

        await DeleteAsync(gone, DeletionChoice.Now);

        foreach (var table in Tables) Assert.Equal((table, 0L), (table, await CountAsync(arena, table, gone.Id)));
        // The fight that nobody can end any more is lost, and that one gets the points. A defense that held is no lost one.
        Assert.Equal((1_320, 1), (await attacked.GetAsync<int>("rating"), await attacked.GetAsync<int>("lost_count")));
        // A line less on a list, and all others as before.
        var left = (await looks.OpenAsync()).Now.Opponents;
        Assert.Equal(list.Where(one => one.Id != line).Select(one => one.Id), left.Select(one => one.Id));
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.NotOffered, () => looks.StartAsync(line));
        // Fights against the saved copy go on, and count as if nothing had happened.
        var end = await attacker.FinishAsync(ArenaPlay.ToTheEnd((await attacker.Calls.GetArenaFight()).Fight!));
        Assert.Equal((ArenaResult.Won, 20, 1_320, 1), (end.Result, end.RatingMoved, end.Now.Rating, end.Received.Lines.Length));
        Assert.Equal(win.StartHash, ArenaPlay.Begin(win).Fingerprint);
        var given = await loser.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = loss.Token });
        Assert.Equal((-20, 1_280), (given.RatingMoved, given.Now.Rating));
        Assert.Equal(1_300, await looks.GetAsync<int>("rating"));
        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.ListRestMs);
        Assert.Equal(3, (await looks.FindAsync()).Now.Opponents.Length);
        Assert.Empty(arena.Faults);
    }

    /// <summary>From the wish on nobody is offered the account. When the wait is over the job deletes it, with a fight that is open at that moment.</summary>
    [Fact]
    public async Task WhileTheAccountWaits()
    {
        await using var arena = await StartAsync();
        using var gone = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_300);
        await other.FindAsync();
        var line = await LineOfAsync(arena, other, gone);
        await DeleteAsync(gone, DeletionChoice.AfterWait);
        await ArenaPlay.RefusedAsync(ArenaErrorCodes.OpponentGone, () => other.StartAsync(line));
        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.ListRestMs);
        Assert.All((await other.FindAsync()).Now.Opponents, one => Assert.NotNull(one.House));
        // Taken back: everything is still there.
        await gone.Client.Service<IPrivacyService>().KeepAccount(new() { RequestId = Guid.NewGuid() });
        arena.Now += TimeSpan.FromMilliseconds(ArenaServer.Rules.ListRestMs);
        await other.FindAsync();
        await LineOfAsync(arena, other, gone);

        var asked = await DeleteAsync(gone, DeletionChoice.AfterWait);
        var over = DateTimeOffset.FromUnixTimeMilliseconds(asked.EndsAtMs);
        arena.Now = over.AddMinutes(-1);
        await gone.StartAsync(await gone.OfferAsync(other));
        Assert.Equal(0, await PrivacyServer.JobOf(arena.Server).RunOnceAsync(default));
        Assert.Equal(1_300, await other.GetAsync<int>("rating"));
        arena.Now = over;
        Assert.Equal(1, await PrivacyServer.JobOf(arena.Second).RunOnceAsync(default));
        Assert.Equal(1_320, await other.GetAsync<int>("rating"));
        foreach (var table in Tables) Assert.Equal((table, 0L), (table, await CountAsync(arena, table, gone.Id)));
        Assert.Empty(arena.Faults);
    }

    /// <summary>The table is made and nobody is paid yet. Then the best one goes: the others keep their places and get their pay, once.</summary>
    [Fact]
    public async Task BetweenTheTableAndThePay()
    {
        await using var arena = await StartAsync();
        using var gone = await arena.NewMasterAsync(1_500);
        using var second = await arena.NewMasterAsync(1_400);
        using var third = await arena.NewMasterAsync(1_300);
        await ExecuteAsync(arena.Database,
            """
            CREATE FUNCTION test_stuck() RETURNS trigger LANGUAGE plpgsql AS 'BEGIN RAISE EXCEPTION ''test: stuck''; END';
            CREATE TRIGGER test_stuck BEFORE INSERT ON arena_paid FOR EACH ROW EXECUTE FUNCTION test_stuck();
            """);
        arena.Now = ArenaSamples.T("2026-04-01 21:30");
        await arena.Job().RunOnceAsync(default);
        Assert.Equal((3L, 0L), (await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_tables"), await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_paid")));
        await ExecuteAsync(arena.Database, "DROP TRIGGER test_stuck ON arena_paid");

        await DeleteAsync(gone, DeletionChoice.Now);
        await arena.Job().RunOnceAsync(default);
        await arena.Job(arena.Second).RunOnceAsync(default);

        Assert.Equal((2, 3), ((await second.OpenAsync()).Now.LastSeason!.Place, (await third.OpenAsync()).Now.LastSeason!.Place));
        foreach (var one in new[] { second, third }) Assert.Single((await one.MailAsync()).Split(" | "));
        Assert.NotEqual("", await third.MailAsync());
        foreach (var table in Tables) Assert.Equal((table, 0L), (table, await CountAsync(arena, table, gone.Id)));
        Assert.True(await ScalarAsync<bool>(arena.Database, "SELECT done_at IS NOT NULL FROM arena_seasons"));
    }

    /// <summary>The deletion has begun and is not done yet when the job wants to make the table, and when somebody asks for a list. Both wait, and then the player is not in it.</summary>
    [Theory]
    [InlineData("table")]
    [InlineData("list")]
    public async Task AtTheSameMoment(string what)
    {
        await using var arena = await StartAsync();
        using var gone = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_300);
        if (what == "table") arena.Now = ArenaSamples.T("2026-04-01 21:30");
        Task? late = null;
        Knobs(arena.Server).Trouble[gone.Id] = async _ =>
        {
            late = Task.Run(async () =>
            {
                if (what == "table") await arena.Job(arena.Second).RunOnceAsync(default);
                else await other.FindAsync();
            });
            for (var i = 0; await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'") == 0; i++)
            {
                Assert.True(i < 400 && !late.IsCompleted, "nobody waits for the deletion");
                await Task.Delay(10);
            }
        };
        await DeleteAsync(gone, DeletionChoice.Now);
        await late!;
        foreach (var table in Tables) Assert.Equal((table, 0L), (table, await CountAsync(arena, table, gone.Id)));
        if (what == "table") Assert.Equal((1, 1), (await ScalarAsync<int>(arena.Database, "SELECT masters FROM arena_seasons"), (await other.OpenAsync()).Now.LastSeason!.Place));
        else Assert.All((await other.OpenAsync()).Now.Opponents, one => Assert.NotNull(one.House));
        Assert.Empty(arena.Faults);
    }

    /// <summary>The account goes after the start has asked who the other one is, and before it takes the saved team.</summary>
    [Fact]
    public async Task InTheMiddleOfAStart()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        using var gone = await arena.NewMasterAsync(1_300);
        using var other = await arena.NewMasterAsync(1_300);
        var line = await other.OfferAsync(gone);
        Allow(arena);
        arena.Server.Services.GetRequiredService<FriendKnobs>().Meanwhile = () => DeleteAsync(gone, DeletionChoice.Now);
        var now = await ArenaPlay.RefusedAsync(ArenaErrorCodes.OpponentGone, () => other.StartAsync(line));
        Assert.Equal((4, null), (now.Tries, now.FightEndsAtMs));
        Assert.Equal(0, await CountAsync(arena, "arena_players", gone.Id));
        Assert.Empty(arena.Faults);
    }

    /// <summary>Accounts go while everybody fights them and looks for them, on two servers. Nothing deadlocks, and no call fails.</summary>
    [Fact]
    public async Task ManyGoAtOnce()
    {
        const int players = 12;
        await using var arena = await StartAsync();
        var all = new List<ArenaPhone>();
        for (var i = 0; i < players; i++)
        {
            var phone = await arena.NewMasterAsync(1_300, ["u_three"]);
            await phone.SetAsync("tries = 1000, offers_at = offers_at - interval '1 day'");
            all.Add(i % 2 == 0 ? phone : phone.On(arena.Second));
        }
        var codes = new ConcurrentBag<string>();
        for (var round = 0; round < 3; round++)
        {
            var here = all.Skip(round * 2).ToArray();
            var fights = await Task.WhenAll(here.Select(async (me, i) => (me, Sent: ArenaPlay.ToTheEnd(await me.StartAsync(await me.OfferAsync(here[(i + 1) % here.Length]))))));
            var leaving = here.Take(2).ToArray();
            arena.Now += TimeSpan.FromMinutes(1);
            await Task.WhenAll(
            [
                .. leaving.Select(async one => { await DeleteAsync(one, DeletionChoice.Now); }),
                .. fights.Where(one => !leaving.Contains(one.me)).Select(async one =>
                {
                    codes.Add((await one.me.FinishAsync(one.Sent)).Result.ToString());
                    await one.me.FindAsync();
                    try { codes.Add("began " + (await one.me.StartAsync((await one.me.OpenAsync()).Now.Opponents[0].Id)).Against.House); }
                    catch (RpcException e) { codes.Add(e.Status.Detail); }
                }),
            ]);
            foreach (var one in here.Except(leaving))
                if ((await one.Calls.GetArenaFight()).Fight is { } open) await one.Calls.GiveUpArena(new() { RequestId = Guid.NewGuid(), Token = open.Token });
        }
        Assert.All(codes, code => Assert.True(code is "Won" or ArenaErrorCodes.OpponentGone or ArenaErrorCodes.NotOffered || code.StartsWith("began ", StringComparison.Ordinal), code));
        foreach (var table in Tables)
            Assert.Equal((table, 0L), (table, await ScalarAsync<long>(arena.Database, $"SELECT count(*) FROM {table} JOIN privacy_deletions USING (player_id)")));
        Assert.Equal((6L, 6L), (await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM privacy_deletions WHERE gone_at IS NOT NULL"), await ScalarAsync<long>(arena.Database, "SELECT count(*) FROM arena_players")));
        Assert.Empty(arena.Faults);
    }

    private async Task<ArenaServer> StartAsync()
    {
        var arena = await ArenaServer.StartAsync(postgres, null, ArenaPlans.RealPeople);
        Allow(arena);
        return arena;
    }

    private static PrivacyKnobs Knobs(TestServer server) => server.Services.GetRequiredService<PrivacyKnobs>();

    private static void Allow(ArenaServer arena)
    {
        foreach (var server in new[] { arena.Server, arena.Second }) Knobs(server).Terms = PrivacyServer.Odd;
    }

    internal static async Task<DeletionInfo> DeleteAsync(ArenaPhone phone, DeletionChoice choice)
    {
        var privacy = phone.Client.Service<IPrivacyService>();
        return await privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = choice, Seen = await privacy.GetDeletionWarning(new() { Choice = choice }) });
    }

    private static async Task<string> ExportAsync(ArenaPhone phone)
    {
        var privacy = phone.Client.Service<IPrivacyService>();
        var info = await privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        var file = new List<byte>();
        for (var part = 0; part < info.Parts; part++) file.AddRange((await privacy.GetExportPart(new() { Id = info.Id, Part = part })).Content);
        return Encoding.UTF8.GetString([.. file]);
    }

    /// <summary>The line on the real list of one player that is the other one.</summary>
    private static Task<Guid> LineOfAsync(ArenaServer arena, ArenaPhone me, ArenaPhone other) =>
        ScalarAsync<Guid>(arena.Database, "SELECT id FROM arena_offers WHERE player_id = @me AND rival_id = @other", ("me", me.Id), ("other", other.Id));

    private static Task<long> CountAsync(ArenaServer arena, string table, Guid player) =>
        ScalarAsync<long>(arena.Database, $"SELECT count(*) FROM {table} WHERE player_id = @me{(table == "arena_offers" ? " OR rival_id = @me" : "")}", ("me", player));
}
