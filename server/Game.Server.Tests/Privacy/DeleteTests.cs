using System.Text;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Privacy;
using Game.Server.Wallet;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Privacy.PrivacyPlayer;
using static Game.Server.Tests.Privacy.PrivacySamples;

namespace Game.Server.Tests.Privacy;

/// <summary>Deleting an account: the wait, the way back, the job, and what is left.</summary>
[Collection(ServerTests.Name)]
public sealed class DeleteTests : IClassFixture<PrivacyServer>
{
    private readonly PrivacyServer _privacy;
    private readonly PostgresFixture _postgres;

    public DeleteTests(PrivacyServer privacy, PostgresFixture postgres)
    {
        (_privacy, _postgres) = (privacy, postgres);
        privacy.Reset();
    }

    /// <summary>
    /// Goes over every table that the database really has. A new one, or a new column, is red until its feature says what
    /// becomes of it: AddPlayerTables, see README.md of Privacy/.
    /// </summary>
    [Fact]
    public async Task EveryTable()
    {
        var database = await _postgres.NewDatabaseAsync();
        var log = new LogCatcher();
        await using var server = await PrivacyServer.StartAsync(database, log);
        await using var scope = server.Services.CreateAsyncScope();
        var tables = scope.ServiceProvider.GetServices<PlayerTable>().ToArray();
        var filler = new TableFiller(database, tables);
        await filler.PrepareAsync();
        Assert.Empty(scope.ServiceProvider.GetRequiredService<PlayerTables>().Problems(filler.Catalog));
        var (anna, bert) = ((await server.NewPlayerAsync()).Id, (await server.NewPlayerAsync()).Id);
        await filler.FillAsync(anna, "anna", bert);
        await filler.FillAsync(bert, "bert", anna);
        await ExecuteAsync(database, "ALTER TABLE privacy_deletions DISABLE TRIGGER gone_stays; UPDATE privacy_deletions SET ends_at = '2026-12-20Z', latest_at = '2026-12-21Z', is_final = false, gone_at = NULL, gone_in = NULL WHERE player_id = @me; ALTER TABLE privacy_deletions ENABLE ALWAYS TRIGGER gone_stays", ("me", anna));
        await ExecuteAsync(database, "UPDATE privacy_players SET band = 1 WHERE player_id = @me", ("me", anna)); // younger than an adult, so the device remembers it
        var before = await filler.RowsAsync();
        Assert.All(tables.Where(table => table.NoPlayersBecause == null && table.Where == null), table =>
            Assert.Contains(before, row => row.StartsWith(table.Name + ":", StringComparison.Ordinal) && row.Contains(anna.ToString(), StringComparison.Ordinal)));

        var gone = await PrivacyServer.JobOf(server).RunOnceAsync(default);
        Assert.True(gone == 1, string.Join('\n', log.Lines.Where(line => line.StartsWith("Critical", StringComparison.Ordinal))));

        var after = await filler.RowsAsync();
        foreach (var table in tables)
        {
            if (table.NoPlayersBecause != null || table.Where != null) continue;
            var mine = after.Where(row => row.StartsWith(table.Name + ":", StringComparison.Ordinal) && IsAnnas(Without(table, row))).ToArray();
            if (table.StaysBecause == null)
            {
                Assert.True(mine.Length == 0, $"{table.Name} still has {string.Join('\n', mine)}");
                continue;
            }
            Assert.Equal(filler.IsShared(table) ? 2 : 1, mine.Length);
            foreach (var row in mine.Select(text => Newtonsoft.Json.Linq.JObject.Parse(text[(table.Name.Length + 2)..])))
                foreach (var cleared in table.Fields.Where(field => field.IsCleared)) Assert.NotEqual(filler.Written(table.Name, anna, cleared.Column), row[cleared.Column]?.ToString());
        }
        // A new table with a Where needs a test like TheExportShowsWhatTheDeviceRemembers, and then a place here.
        Assert.Equal(["privacy_devices"], tables.Where(table => table.Where != null).Select(table => table.Name));
        // Only histories may stay, in which nothing can be changed. One more of the others is a decision, not an oversight.
        // room_fights: the others of that fight get their rewards by it. It goes some weeks after the fight (RoomJob).
        // purchase_closings: the store has to hear of a payment also when the account is gone. A row goes when it has. purchase_starts and purchase_payments only take the steps that their triggers let through.
        // crystals_owed: like the wallet, the sum of a history that stays.
        // refunds and refund_parts: they belong to purchase_payments, and only go the way that their triggers let through.
        Assert.Equal(["crystals_owed", "players", "privacy_deletions", "privacy_devices", "purchase_closings", "room_fights", "wallet"],
            tables.Where(table => table.StaysBecause != null && !filler.Catalog.AddOnly.Contains(table.Name)).Select(table => table.Name).Order(StringComparer.Ordinal));
        Assert.Subset(tables.Where(table => table.StaysBecause != null).Select(table => table.Name).ToHashSet(), after.Where(row => IsAnnas(tables.FirstOrDefault(table => row.StartsWith(table.Name + ":", StringComparison.Ordinal)) is { } table ? Without(table, row) : row))
            .Select(row => row[..row.IndexOf(':')]).ToHashSet());
        // Everything of somebody else is as it was. What the device remembers is new, and says nothing about whose it was.
        var news = after.Where(row => !IsAnnas(row)).Except(before).ToArray();
        Assert.StartsWith("privacy_devices:", Assert.Single(news));
        Assert.Empty(before.Where(row => !IsAnnas(row)).Except(after));
        Assert.Contains("\"rank\": 1,", after.Single(row => row.StartsWith("players:", StringComparison.Ordinal) && row.Contains(anna.ToString(), StringComparison.Ordinal)));

        static string Without(PlayerTable table, string row)
        {
            var cells = Newtonsoft.Json.Linq.JObject.Parse(row[(table.Name.Length + 2)..]);
            foreach (var kept in table.Fields.Where(field => field.IsKeptByOthers)) cells.Remove(kept.Column);
            return cells.ToString();
        }
        bool IsAnnas(string row) => row.Contains(anna.ToString(), StringComparison.Ordinal) || row.Contains("anna", StringComparison.Ordinal)
            || row.Contains(Convert.ToHexString("anna"u8), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>What a later feature forgets stops the deletion of everybody and is a critical line. Nothing is kept in silence.</summary>
    [Theory]
    [InlineData("CREATE TABLE guild_notes (id integer PRIMARY KEY, author uuid, note text)", "guild_notes: nobody says")]
    [InlineData("ALTER TABLE energy ADD COLUMN note text", "energy: note: nobody says what it is")]
    [InlineData("ALTER TABLE players ADD COLUMN name text", "players: name: nobody says what it is")]
    [InlineData("CREATE SCHEMA other; CREATE TABLE other.units (player_id uuid)", "other.units: nobody says")]
    [InlineData("CREATE MATERIALIZED VIEW best AS SELECT id AS player_id FROM players", "best: nobody says")]
    public async Task WhatNobodySpokeForStopsEverything(string sql, string problem)
    {
        var log = new LogCatcher();
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database, log);
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.DeleteAsync(DeletionChoice.AfterWait);
        Assert.DoesNotContain(log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
        await ExecuteAsync(database, sql);
        server.Services.GetRequiredService<Daily.DailyKnobs>().Now = PrivacySamples.Now.AddDays(20);

        Assert.Equal(0, await PrivacyServer.JobOf(server).RunOnceAsync(default));
        Assert.Contains(log.Lines, line => line.StartsWith($"Critical The account {player.Id} could not be deleted", StringComparison.Ordinal) && line.Contains(problem, StringComparison.Ordinal));
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, async () => await player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() }));
        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => player.DeleteAsync(DeletionChoice.Now));
        Assert.False((await player.LookAsync()).Deletion.IsDone); // it is still all there

        // The next server says so when it starts.
        var second = new LogCatcher();
        await using var next = await PrivacyServer.StartAsync(database, second);
        Assert.Contains(second.Lines, line => line.StartsWith("Critical No account can be deleted", StringComparison.Ordinal) && line.Contains(problem, StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheWaitAndTheWayBack()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.OldTeen, "DE");
        await player.CrystalsAsync(free: 12, paid: 340);
        _privacy.Knobs.Loses[player.Id] = (17, true);
        await player.UseAsync(PrivacyUse.Start, "open", 99);

        var warning = await player.WarningAsync(DeletionChoice.AfterWait);
        Assert.Equivalent(new DeletionWarningInfo { Choice = DeletionChoice.AfterWait, PaidCrystals = 340, FreeCrystals = 12, CardDays = 17, OpenPayments = 1, LeadsGuild = true, WaitMs = 788_400_000, KnowsTicket = true }, warning, strict: true); // 219 hours
        await RefusedAsync(PrivacyErrorCodes.NoDeletion, KeepAsync);

        var asked = await player.DeleteAsync(DeletionChoice.AfterWait);
        Assert.Equivalent(new DeletionInfo { IsRunning = true, EndsAtMs = Ms("2027-01-03 15:00"), LatestAtMs = Ms("2027-01-05 20:00"), CanTakeBack = true }, asked, strict: true);
        var info = await player.LookAsync();
        Assert.Equivalent(asked, info.Deletion, strict: true);
        Assert.All(info.Doors.Where(door => door.Door is not (PrivacyDoor.ChatSigns or PrivacyDoor.PaidPull)), door => Assert.Equal((false, DoorReason.AccountLeaves), (door.IsOpen, door.Why)));
        await RefusedAsync(PrivacyErrorCodes.AccountLeaves, () => player.UseAsync(PrivacyUse.Start, "new", 1));
        await RefusedAsync(PrivacyErrorCodes.DeletionRuns, () => player.DeleteAsync(DeletionChoice.AfterWait));
        // The app sees that before the tap, with the time of the one that runs. At once is still possible.
        _privacy.Now = PrivacySamples.Now.AddHours(3);
        var second = await player.WarningAsync(DeletionChoice.AfterWait);
        Assert.Equal(PrivacyErrorCodes.DeletionRuns, second.Refused);
        Assert.Equivalent(asked, second.Running, strict: true);
        Assert.Null((await player.WarningAsync(DeletionChoice.Now)).Refused);

        // Until the job has really done it, also when it is late.
        _privacy.Now = T("2027-02-20 12:00");
        Assert.Equivalent(new DeletionInfo(), await KeepAsync(), strict: true);
        Assert.Equal(0, await _privacy.Job.RunOnceAsync(default));
        Assert.Contains("Purchase", await player.OpenAsync());
        Assert.Equal("", await player.RowAsync("privacy_deletions"));

        async Task<DeletionInfo> KeepAsync() => await player.Privacy.KeepAccount(new() { RequestId = Guid.NewGuid() });
    }

    [Fact]
    public async Task TheJobDeletesAtTheMomentAndNotBefore()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.Adult);
        await player.DeleteAsync(DeletionChoice.AfterWait);
        _privacy.Now = T("2027-01-03 15:00").AddMilliseconds(-1);
        Assert.Equal(0, await _privacy.Job.RunOnceAsync(default));
        Assert.True((await player.LookAsync()).Deletion.IsRunning);
        _privacy.Now = T("2027-01-03 15:00");
        Assert.Equal(1, await _privacy.Job.RunOnceAsync(default));
        await GoneAsync(player);
        Assert.Equal(0, await _privacy.Job.RunOnceAsync(default));
        using var again = await player.AgainAsync();
        Assert.NotEqual(player.Id, again.Id);
    }

    [Fact]
    public async Task OnlyWhoSawTheWarningCanDelete()
    {
        using var player = await _privacy.PlayerAsync();
        await player.CrystalsAsync(free: 5, paid: 6);
        var seen = await player.WarningAsync(DeletionChoice.Now);
        await RefusedAsync(PrivacyErrorCodes.NotWarned, () => AskAsync(DeletionChoice.Now, null));
        await RefusedAsync(PrivacyErrorCodes.NoSuchChoice, () => AskAsync(DeletionChoice.None, seen));
        await RefusedAsync(PrivacyErrorCodes.NoSuchChoice, () => AskAsync((DeletionChoice)3, seen));
        await RefusedAsync(PrivacyErrorCodes.NoSuchChoice, () => player.WarningAsync(DeletionChoice.None));
        // The first button twice is never the second one.
        await RefusedAsync(PrivacyErrorCodes.WarningChanged, async () => await AskAsync(DeletionChoice.Now, await player.WarningAsync(DeletionChoice.AfterWait)));
        foreach (var spoil in new Action<DeletionWarningInfo>[] { w => w.PaidCrystals++, w => w.FreeCrystals++, w => w.CardDays++, w => w.OpenPayments++, w => w.LeadsGuild = true, w => w.WaitMs++, w => w.WaitMs = long.MinValue, w => w.WaitMs = long.MaxValue })
        {
            var other = await player.WarningAsync(DeletionChoice.Now);
            spoil(other);
            await RefusedAsync(PrivacyErrorCodes.WarningChanged, () => AskAsync(DeletionChoice.Now, other));
        }
        await player.CrystalsAsync(free: 1, paid: 0);
        var refusal = await Assert.ThrowsAsync<RpcException>(() => AskAsync(DeletionChoice.Now, seen));
        Assert.Equal(PrivacyErrorCodes.WarningChanged, refusal.Status.Detail);
        // It brings the new warning, and that one is accepted (R51). Nothing else was changed.
        var more = PrivacyRefused.Of(refusal)!;
        Assert.Equal((6L, 6L, DeletionChoice.Now, null), (more.Warning!.FreeCrystals, more.Warning.PaidCrystals, more.Warning.Choice, more.Warning.Refused));
        Assert.Equivalent(await player.WarningAsync(DeletionChoice.Now), more.Warning, strict: true);
        Assert.False(more.Now.Deletion.IsRunning);
        Assert.Equal("", await player.RowAsync("privacy_deletions"));
        Assert.DoesNotContain(player.Id, _privacy.Knobs.Asked);
        Assert.True((await AskAsync(DeletionChoice.Now, more.Warning)).IsDone);

        async Task<DeletionInfo> AskAsync(DeletionChoice choice, DeletionWarningInfo? warning) => await player.Privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = choice, Seen = warning });
    }

    /// <summary>R46: at once, with its own confirmation. The ledger adds up afterwards, with crystals left, and holds no name.</summary>
    [Fact]
    public async Task AtOnceWithCrystalsLeft()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.Adult, "DE");
        using var other = await _privacy.PlayerAsync();
        await player.CrystalsAsync(free: 12, paid: 340);
        await other.CrystalsAsync(free: 3, paid: 4);
        var ledger = await player.RowAsync("wallet_ledger");
        const string Account = "SELECT rank || ' ' || unit_places_bought || ' ' || item_places_bought || ' ' || extract(year FROM created_at) FROM players WHERE id = @me";
        await ExecuteAsync(_privacy.Server.Database, "UPDATE players SET rank = 7, unit_places_bought = 8, item_places_bought = 9, created_at = '2019-05-05Z' WHERE id = @me", ("me", player.Id));

        Assert.Equivalent(new DeletionInfo { EndsAtMs = _privacy.Now.ToUnixTimeMilliseconds(), LatestAtMs = _privacy.Now.AddHours(53).ToUnixTimeMilliseconds(), IsDone = true }, await player.DeleteAsync(DeletionChoice.Now), strict: true);

        await GoneAsync(player);
        Assert.Equal($"1 0 0 {DateTime.UtcNow.Year}", await ScalarAsync<string>(_privacy.Server.Database, Account, ("me", player.Id))); // as if made now
        Assert.Contains(player.Id, _privacy.Knobs.Asked);
        Assert.Equal(ledger, await player.RowAsync("wallet_ledger"));
        Assert.Empty(await _privacy.Server.Services.GetServices<IHostedService>().OfType<LedgerProof>().Single().RunOnceAsync(default));
        Assert.Equal(3, (await other.Phone.Service<IWalletService>().GetWallet()).CrystalsFree);
    }

    [Fact]
    public async Task FromTheWaitToAtOnce()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.Adult);
        await player.DeleteAsync(DeletionChoice.AfterWait);
        Assert.True((await player.DeleteAsync(DeletionChoice.Now)).IsDone);
        await GoneAsync(player);
    }

    /// <summary>The account waits for a payment that the store has not ended, but not for ever, and what was paid is still counted.</summary>
    [Fact]
    public async Task APaymentUnderWay()
    {
        PrivacyPlayer paid = await _privacy.PlayerAsync(AgeBand.Adult, "DE"), never = await _privacy.PlayerAsync(AgeBand.Adult, "DE"), wait = await _privacy.PlayerAsync(AgeBand.Adult, "DE");
        foreach (var player in new[] { paid, never, wait }) await player.UseAsync(PrivacyUse.Start, "p", 50);
        foreach (var player in new[] { paid, never })
            Assert.Equivalent(new DeletionInfo { IsRunning = true, EndsAtMs = _privacy.Now.ToUnixTimeMilliseconds(), LatestAtMs = _privacy.Now.AddHours(53).ToUnixTimeMilliseconds() }, await player.DeleteAsync(DeletionChoice.Now), strict: true);
        await wait.DeleteAsync(DeletionChoice.AfterWait);
        await RefusedAsync(PrivacyErrorCodes.NoWayBack, async () => await paid.Privacy.KeepAccount(new() { RequestId = Guid.NewGuid() }));
        await RefusedAsync(PrivacyErrorCodes.DeletionRuns, () => paid.DeleteAsync(DeletionChoice.Now));
        Assert.Equal(0, await _privacy.Job.RunOnceAsync(default));

        Assert.Equal("ok", await paid.UseAsync(PrivacyUse.Paid, "p", 50));
        Assert.Equal(1, await _privacy.Job.RunOnceAsync(default));
        await GoneAsync(paid);
        _privacy.Now = PrivacySamples.Now.AddHours(53).AddSeconds(-1);
        Assert.Equal(0, await _privacy.Job.RunOnceAsync(default));
        _privacy.Now = PrivacySamples.Now.AddHours(53);
        Assert.Equal(1, await _privacy.Job.RunOnceAsync(default));
        await GoneAsync(never);
        _privacy.Now = PrivacySamples.Now.AddHours(219 + 53).AddSeconds(-1);
        Assert.Equal(0, await _privacy.Job.RunOnceAsync(default));
        _privacy.Now = PrivacySamples.Now.AddHours(219 + 53);
        Assert.Equal(1, await _privacy.Job.RunOnceAsync(default));
        await GoneAsync(wait);
    }

    /// <summary>Many servers run the job, over and over. Each account goes once.</summary>
    [Fact]
    public async Task TwoServersOneJob()
    {
        var database = await _postgres.NewDatabaseAsync();
        await using var one = await PrivacyServer.StartAsync(database);
        await using var two = await PrivacyServer.StartAsync(database);
        var players = new List<PrivacyPlayer>();
        for (var i = 0; i < 25; i++) players.Add(new(one, await one.NewPlayerAsync()));
        foreach (var player in players) await player.DeleteAsync(DeletionChoice.AfterWait);
        foreach (var server in new[] { one, two }) server.Services.GetRequiredService<Daily.DailyKnobs>().Now = PrivacySamples.Now.AddDays(30);

        var done = await Task.WhenAll(new[] { one, two, one, two }.Select(server => Task.Run(() => PrivacyServer.JobOf(server).RunOnceAsync(default))));

        Assert.Equal(25, done.Sum());
        foreach (var player in players) await GoneAsync(player, one);
    }

    /// <summary>
    /// The account goes at the very moment at which the player changes something. Then the answer is that nobody is logged in,
    /// and never a fault.
    /// </summary>
    [Fact]
    public async Task ACallAtTheMomentOfTheDeletion()
    {
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database);
        var clock = server.Services.GetRequiredService<Daily.DailyKnobs>();
        var trouble = server.Services.GetRequiredService<PrivacyKnobs>().Trouble;
        foreach (var call in new Func<PrivacyPlayer, Task>[]
        {
            async player => await player.Privacy.KeepAccount(new() { RequestId = Guid.NewGuid() }),
            async player => await player.Privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = new() { Choice = DeletionChoice.Now } }),
            async player => await player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = 3 }),
            async player => await player.AnswerAsync(2001, 6),
        })
        {
            clock.Now = PrivacySamples.Now;
            using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
            await player.DeleteAsync(DeletionChoice.AfterWait);
            clock.Now = PrivacySamples.Now.AddDays(30);
            Task? late = null;
            // The deletion has the lock and has written nothing: the call finds its login, and then waits for the lock.
            trouble[player.Id] = async _ =>
            {
                late = Task.Run(() => call(player));
                for (var i = 0; await ScalarAsync<long>(database, "SELECT count(*) FROM pg_stat_activity WHERE datname = current_database() AND wait_event_type = 'Lock'") == 0; i++)
                {
                    Assert.True(i < 400, "the call does not wait for the lock");
                    await Task.Delay(10);
                }
            };
            Assert.Equal(1, await PrivacyServer.JobOf(server).RunOnceAsync(default));
            await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, () => late!);
            await GoneAsync(player, server);
        }
    }

    /// <summary>More accounts than one page has, all with the same time.</summary>
    [Fact]
    public async Task ManyAtTheSameMoment()
    {
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database);
        await ExecuteAsync(database,
            """
            INSERT INTO players (id) SELECT gen_random_uuid() FROM generate_series(1, 405);
            INSERT INTO privacy_deletions (player_id, ends_at, latest_at, is_final) SELECT id, '2026-12-20Z', '2026-12-20Z', false FROM players
            """);
        var stuck = await ScalarAsync<Guid[]>(database, "SELECT array_agg(player_id) FROM (SELECT player_id FROM privacy_deletions ORDER BY player_id LIMIT 201) p");
        var trouble = server.Services.GetRequiredService<PrivacyKnobs>().Trouble;
        foreach (var player in stuck) trouble[player] = _ => throw new InvalidOperationException("on purpose");
        Assert.Equal(204, await PrivacyServer.JobOf(server).RunOnceAsync(default)); // a whole page that fails is in nobody's way
        trouble.Clear();
        Assert.Equal(201, await PrivacyServer.JobOf(server).RunOnceAsync(default));
    }

    /// <summary>A feature whose own time ran out throws what a stopping server throws. The job goes on all the same.</summary>
    [Fact]
    public async Task ACancelOfAFeatureStopsNothing()
    {
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database);
        var players = new[] { new PrivacyPlayer(server, await server.NewPlayerAsync()), new PrivacyPlayer(server, await server.NewPlayerAsync()) };
        foreach (var player in players) await player.DeleteAsync(DeletionChoice.AfterWait);
        server.Services.GetRequiredService<PrivacyKnobs>().Trouble[players[0].Id] = _ => throw new TaskCanceledException("on purpose");
        server.Services.GetRequiredService<Daily.DailyKnobs>().Now = PrivacySamples.Now.AddDays(30);
        Assert.Equal(1, await PrivacyServer.JobOf(server).RunOnceAsync(default));
        await GoneAsync(players[1], server);
    }

    /// <summary>Tidying up leaves what somebody holds for the next run, so the two never wait for each other.</summary>
    [Fact]
    public async Task TidyingWaitsForNobody()
    {
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database);
        using var one = new PrivacyPlayer(server, await server.NewPlayerAsync());
        using var two = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await one.LandAsync("DE", "DE");
        await two.LandAsync("DE", "DE");
        server.Services.GetRequiredService<Daily.DailyKnobs>().Now = PrivacySamples.Now.AddDays(6);
        await using (var busy = new NpgsqlConnection(database))
        {
            await busy.OpenAsync();
            await using var hold = await busy.BeginTransactionAsync();
            await using (var take = new NpgsqlCommand($"SELECT 1 FROM privacy_countries WHERE player_id = '{one.Id}' FOR UPDATE", busy, hold)) await take.ExecuteScalarAsync();
            await PrivacyServer.JobOf(server).RunOnceAsync(default);
        }
        Assert.NotEqual("", await one.RowAsync("privacy_countries"));
        Assert.Equal("", await two.RowAsync("privacy_countries"));
        await PrivacyServer.JobOf(server).RunOnceAsync(default);
        Assert.Equal("", await one.RowAsync("privacy_countries"));
    }

    /// <summary>Also past our own code, and also where session_replication_role switches ordinary triggers off.</summary>
    [Fact]
    public async Task ThatItIsGoneStaysWrittenDown()
    {
        var database = _privacy.Server.Database;
        using var gone = await _privacy.PlayerAsync();
        using var leaving = await _privacy.PlayerAsync();
        await gone.DeleteAsync(DeletionChoice.Now);
        await leaving.DeleteAsync(DeletionChoice.AfterWait);
        foreach (var role in new[] { "", "SET LOCAL session_replication_role = replica; " })
            foreach (var sql in new[]
            {
                "DELETE FROM privacy_deletions WHERE player_id = @me", "UPDATE privacy_deletions SET gone_at = NULL, gone_in = NULL WHERE player_id = @me", "TRUNCATE privacy_deletions",
                "INSERT INTO logins (player_id, secret_hash) VALUES (@me, sha256('some'))",
                "INSERT INTO requests (player_id, request_id, call, fingerprint, answer) VALUES (@me, gen_random_uuid(), 'x', sha256('x'), 'x')",
            })
            {
                var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(database, role + sql, ("me", gone.Id)));
                Assert.Matches("append-only|this account was deleted", e.Message);
            }
        foreach (var sql in new[]
        {
            "UPDATE privacy_deletions SET gone_at = now(), gone_in = pg_current_xact_id() WHERE player_id = @me", // not final
            "INSERT INTO privacy_players (player_id, limit_cents, raise_to, raise_from) VALUES (@me, 5, 5, now())", // no raise
        })
            Assert.Equal(PostgresErrorCodes.CheckViolation, (await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(database, sql, ("me", leaving.Id)))).SqlState);
        await leaving.Privacy.KeepAccount(new() { RequestId = Guid.NewGuid() });
    }

    /// <summary>
    /// The player sees that support looked, the gift and the note about them. A gift on its way holds up no deletion, and one
    /// that was read before the deletion ends without giving anything.
    /// </summary>
    [Fact]
    public async Task GiftsOfTheAdminPage()
    {
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database);
        using var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        var (gift, session) = (Guid.NewGuid(), Guid.NewGuid());
        await ExecuteAsync(database,
            """
            INSERT INTO admin_gifts (id, player_id, until, players, contents, note) VALUES (@gift, @me, now(), 1, '[{"kind":"goods","id":"gold","count":5}]', 'lost a sword');
            INSERT INTO admin_log (session_id, action, done, player_id) VALUES (@session, 'player.look', true, @me);
            INSERT INTO admin_log (session_id, action, done, player_id, gift_id) VALUES (@session, 'gift.order', true, @me, @gift)
            """, ("me", player.Id), ("gift", gift), ("session", session));
        await player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        var export = System.Text.Encoding.UTF8.GetString(await ScalarAsync<byte[]>(database, "SELECT content FROM privacy_exports WHERE player_id = @me", ("me", player.Id)));
        Assert.Contains("lost a sword", export);
        Assert.Contains("player.look", export);
        Assert.DoesNotContain(session.ToString(), export);

        await ExecuteAsync(database, "UPDATE admin_gifts SET ordered_at = @now", ("now", PrivacySamples.Now.UtcDateTime)); // on its way, by the clock of this server
        var job = server.Services.GetRequiredService<Game.Server.Admin.AdminJob>();
        var read = (await job.FindAsync(gift, default))!;
        Assert.True((await player.DeleteAsync(DeletionChoice.Now)).IsDone);
        Assert.Equal("", await ScalarAsync<string>(database, "SELECT note FROM admin_gifts"));
        await using (var scope = server.Services.CreateAsyncScope())
            await Assert.ThrowsAsync<PostgresException>(() => job.GiveAsync(scope.ServiceProvider, read, DateOnly.FromDateTime(PrivacySamples.Now.UtcDateTime), player.Id, default));
        await job.RunOnceAsync(default);
        Assert.Equal((0L, 0L, 0L), (await ScalarAsync<long>(database, "SELECT given FROM admin_gifts WHERE ended_at IS NOT NULL"),
            await ScalarAsync<long>(database, "SELECT count(*) FROM admin_gift_players"), await ScalarAsync<long>(database, "SELECT count(*) FROM mail")));
    }

    /// <summary>One account fails, one is killed in the middle, one is busy. The others go on, and the next run does what is left.</summary>
    [Fact]
    public async Task TroubleWithOneStopsNobody()
    {
        var log = new LogCatcher();
        var database = await _postgres.NewDatabaseAsync();
        await using var server = await PrivacyServer.StartAsync(database, log);
        var knobs = server.Services.GetRequiredService<PrivacyKnobs>();
        var players = new List<PrivacyPlayer>();
        for (var i = 0; i < 5; i++) players.Add(new(server, await server.NewPlayerAsync()));
        foreach (var player in players)
        {
            await player.AnswerAsync(2010, 6);
            await player.DeleteAsync(DeletionChoice.AfterWait);
        }
        knobs.Trouble[players[0].Id] = _ => throw new InvalidOperationException("on purpose");
        knobs.Trouble[players[1].Id] = async run =>
        {
            run.CommandText = "DELETE FROM energy; SELECT pg_terminate_backend(pg_backend_pid())";
            await run.ExecuteNonQueryAsync();
        };
        server.Services.GetRequiredService<Daily.DailyKnobs>().Now = PrivacySamples.Now.AddDays(30);

        await using (var busy = new NpgsqlConnection(database))
        {
            await busy.OpenAsync();
            await using var hold = await busy.BeginTransactionAsync();
            await using (var take = new NpgsqlCommand($"SELECT 1 FROM players WHERE id = '{players[2].Id}' FOR UPDATE", busy, hold)) await take.ExecuteScalarAsync();
            Assert.Equal(2, await PrivacyServer.JobOf(server).RunOnceAsync(default));
        }

        foreach (var player in players[3..]) await GoneAsync(player, server);
        foreach (var player in players[..3]) Assert.Equal(($"({player.Id},1,0,,f,,,)", true), (await player.RowAsync("privacy_players"), (await player.LookAsync()).Deletion.IsRunning));
        Assert.Single(log.Lines, line => line.StartsWith($"Critical The account {players[0].Id} could not be deleted", StringComparison.Ordinal) && line.Contains("on purpose", StringComparison.Ordinal));
        Assert.Single(log.Lines, line => line.StartsWith($"Warning The account {players[1].Id} could not be deleted", StringComparison.Ordinal));
        Assert.DoesNotContain(log.Lines, line => line.Contains(players[2].Id.ToString(), StringComparison.Ordinal)); // busy is no trouble, and the job did not wait
        knobs.Trouble.Clear();
        Assert.Equal(3, await PrivacyServer.JobOf(server).RunOnceAsync(default));
        foreach (var player in players) await GoneAsync(player, server);
    }

    /// <summary>
    /// In a battle or a room: a call or a job that is on its way when the account goes writes nothing afterwards, not even
    /// without a login.
    /// </summary>
    [Fact]
    public async Task NothingIsWrittenForAnAccountThatIsGone()
    {
        using var player = await _privacy.PlayerAsync();
        using var other = await _privacy.PlayerAsync();
        await player.CrystalsAsync(free: 1, paid: 0);
        // A job knows no login, like a call that was past it already when the deletion took the lock.
        var changes = _privacy.Server.Services.GetRequiredService<ChangeHandler>();
        await player.DeleteAsync(DeletionChoice.Now);
        var before = await player.RowAsync("wallet_ledger");
        var e = await Assert.ThrowsAsync<PostgresException>(() => GiveAsync(player.Id));
        Assert.Contains("this account was deleted", e.Message);
        Assert.True(Hosting.Faults.IsPassing(e)); // the app hears "try_again", and then "not_logged_in"
        await GiveAsync(other.Id);

        Assert.Equal(before, await player.RowAsync("wallet_ledger"));
        Assert.Equal("", await player.RowAsync("requests"));
        await GoneAsync(player);

        Task<bool> GiveAsync(Guid to) => changes.RunForJobAsync("Test.Late", DateOnly.FromDateTime(PrivacySamples.Now.UtcDateTime), to, async (change, request) =>
        {
            await using var scope = _privacy.Server.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<PlayerWallet>().GiveAsync(change, request, "Test.Late", new Amount("crystals", 7));
            return true;
        }, default);
    }

    /// <summary>
    /// A battle that is open, and one that ended today with the log of the phone. They go with the account, at once, and the
    /// guard of 0009_battles.sql still keeps those of everybody who has a login.
    /// </summary>
    [Fact]
    public async Task ABattleOfTodayGoesToo()
    {
        var database = _privacy.Server.Database;
        using var player = await _privacy.PlayerAsync();
        using var other = await _privacy.PlayerAsync();
        await ExecuteAsync(database, "INSERT INTO config_contents (content_hash, content) VALUES (sha256('x'), 'x') ON CONFLICT DO NOTHING");
        foreach (var id in new[] { player.Id, other.Id })
            await ExecuteAsync(database,
                """
                INSERT INTO battles (player_id, id, stage, config_hash, seed, seed_since, paid, team, start_hash, start_request, started_at, finish_by, ended_at, result, end_request, phone_log)
                VALUES (@me, gen_random_uuid(), 's', sha256('x'), 5, now(), 6, '[]', 7, gen_random_uuid(), now(), now() + interval '1 hour', NULL, NULL, NULL, NULL),
                    (@me, gen_random_uuid(), 's', sha256('x'), 5, now(), 6, '[]', 7, gen_random_uuid(), now(), now() + interval '1 hour', now(), 'differs', gen_random_uuid(), 'tapped')
                """, ("me", id));
        var kept = await other.RowAsync("battles");

        Assert.True((await player.DeleteAsync(DeletionChoice.Now)).IsDone);

        Assert.Equal("", await player.RowAsync("battles"));
        await GoneAsync(player);
        Assert.Equal(kept, await other.RowAsync("battles"));
        foreach (var some in new[] { "ended_at IS NULL", "ended_at IS NOT NULL" })
        {
            var e = await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(database, $"DELETE FROM battles WHERE player_id = @me AND {some}", ("me", other.Id)));
            Assert.Contains("open or young", e.Message);
        }
    }

    /// <summary>
    /// Friends end in the change that asks for the deletion, and do not come back with the account. When the account goes, rows of
    /// others that mean nothing without it go too. What somebody else was paid for a first battle stays.
    /// </summary>
    [Fact]
    public async Task FriendsEndWhenTheDeletionBegins()
    {
        using var player = await _privacy.PlayerAsync();
        using var friend = await _privacy.PlayerAsync();
        using var asker = await _privacy.PlayerAsync();
        using var foe = await _privacy.PlayerAsync();
        var database = _privacy.Server.Database;
        await ExecuteAsync(database, "INSERT INTO friendships (low, high, since) VALUES (least(@me, @other), greatest(@me, @other), now())", ("me", player.Id), ("other", friend.Id));
        await ExecuteAsync(database, "INSERT INTO friend_requests (from_id, to_id, asked_at, hidden, dead) VALUES (@other, @me, now(), false, false)", ("me", player.Id), ("other", asker.Id));
        await ExecuteAsync(database, "INSERT INTO friend_blocks (player_id, other_id, blocked_at) VALUES (@other, @me, now())", ("me", player.Id), ("other", foe.Id));
        foreach (var (one, other) in new[] { (player, friend), (friend, player) })
            await ExecuteAsync(database, "INSERT INTO friend_met (player_id, other_id, met_at, paid) VALUES (@me, @other, now(), true)", ("me", one.Id), ("other", other.Id));
        await ExecuteAsync(database, "INSERT INTO friend_rewards (player_id, total) VALUES (@me, 1)", ("me", player.Id));
        Assert.Equal((1L, 1L, 1L, 2L), await RowsAsync());

        await player.DeleteAsync(DeletionChoice.AfterWait);
        Assert.Equal((0L, 1L), ((await RowsAsync()).Friends, (await RowsAsync()).Blocks));
        await player.Privacy.KeepAccount(new() { RequestId = Guid.NewGuid() });
        Assert.Equal(0L, (await RowsAsync()).Friends);

        await player.DeleteAsync(DeletionChoice.Now);
        Assert.Equal((0L, 0L, 0L, 1L), await RowsAsync());
        Assert.Contains(friend.Id.ToString(), await friend.RowAsync("friend_met"));
        await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, () => player.LookAsync());
        Assert.Equal("", await player.RowAsync("friend_rewards") + await player.RowAsync("friend_met") + await player.RowAsync("friend_books"));

        async Task<(long Friends, long Asks, long Blocks, long Met)> RowsAsync() => (
            await CountAsync("friendships WHERE @me IN (low, high)"), await CountAsync("friend_requests WHERE @me IN (from_id, to_id)"),
            await CountAsync("friend_blocks WHERE @me IN (player_id, other_id)"), await CountAsync("friend_met WHERE @me IN (player_id, other_id)"));
        async Task<long> CountAsync(string what) => await ScalarAsync<long>(database, $"SELECT count(*) FROM {what}", ("me", player.Id));
    }

    /// <summary>A table of a later feature whose rows about others go with them, and one whose rows stay.</summary>
    [Fact]
    public async Task RowsOfOthersGoOnlyWhereTheFeatureSaysSo()
    {
        var database = await _postgres.NewDatabaseAsync();
        await ExecuteAsync(database, "CREATE TABLE gifts (player_id uuid, giver uuid); CREATE TABLE notes (player_id uuid, about uuid); CREATE TABLE players (id uuid); CREATE TABLE logins (player_id uuid)");
        var (anna, bert) = (Guid.NewGuid(), Guid.NewGuid());
        foreach (var (one, other) in new[] { (anna, bert), (bert, anna) }) await ExecuteAsync(database, "INSERT INTO gifts VALUES (@me, @other); INSERT INTO notes VALUES (@me, @other)", ("me", one), ("other", other));
        await using var source = NpgsqlDataSource.Create(database);
        PlayerTablesNow now = new(
            [
                PlayerTable.Removed("gifts", "a", ["player_id"]) with { AlsoRemovedBy = ["giver"] },
                PlayerTable.Removed("notes", "a", ["player_id"], PlayerField.Hide("about", "Another person.").KeptByOthers()),
            ], await TableCatalog.ReadAsync(source.CreateCommand, default));
        foreach (var table in now.InOrderOfRemoval()) await ExecuteAsync(database, $"DELETE FROM {table.Name} WHERE {now.RowsOf(table, also: true)}", ("me", anna));
        Assert.Equal((0L, 1L), (await ScalarAsync<long>(database, "SELECT count(*) FROM gifts"), await ScalarAsync<long>(database, "SELECT count(*) FROM notes WHERE player_id = @me", ("me", bert))));
    }

    [Fact]
    public async Task FriendsAskThisFeature()
    {
        var services = new Microsoft.Extensions.DependencyInjection.ServiceCollection();
        new PrivacyFeature().AddServices(services);
        new Game.Server.Social.SocialFeature().AddServices(services);
        await using var made = services.BuildServiceProvider();
        await using var scope = made.CreateAsyncScope();
        Assert.IsType<PlayersWho>(scope.ServiceProvider.GetRequiredService<Game.Server.Social.IPlayersWho>());
    }

    /// <summary>What the device remembers is in the export of the next account on it, and only there.</summary>
    [Fact]
    public async Task TheExportShowsWhatTheDeviceRemembers()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.YoungTeen);
        await player.DeleteAsync(DeletionChoice.Now);
        using var again = await player.AgainAsync();
        using var other = await _privacy.PlayerAsync();
        Assert.Equal("[{\"band\":1,\"correction\":0,\"kept_month\":\"2027-01-01\"}]", await DevicesAsync(again));
        Assert.Equal("[]", await DevicesAsync(other));

        static async Task<string> DevicesAsync(PrivacyPlayer player)
        {
            var info = await player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });
            using var file = System.Text.Json.JsonDocument.Parse((await player.Privacy.GetExportPart(new() { Id = info.Id })).Content);
            var part = file.RootElement.GetProperty("parts").EnumerateArray().Single(p => p.GetProperty("name").GetString() == "privacy_devices");
            return System.Text.Json.JsonSerializer.Serialize(part.GetProperty("entries"), new System.Text.Json.JsonSerializerOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
        }
    }

    private static long Ms(string utc) => T(utc).ToUnixTimeMilliseconds();

    /// <summary>The login is gone, and in no table is anything left but what may stay.</summary>
    private async Task GoneAsync(PrivacyPlayer player, TestServer? server = null)
    {
        await Refusal.IsAsync(StatusCode.Unauthenticated, ErrorCodes.NotLoggedIn, () => player.LookAsync());
        var database = (server ?? _privacy.Server).Database;
        var left = new List<string>();
        foreach (var table in await AgeServiceTests.TablesAsync(database))
            if (await ScalarAsync<bool>(database, $"SELECT EXISTS (SELECT 1 FROM {table} t WHERE t::text LIKE '%' || @me || '%')", ("me", player.Id.ToString()))) left.Add(table);
        Assert.Subset(new HashSet<string> { "players", "privacy_deletions", "wallet", "wallet_ledger" }, left.ToHashSet());
    }
}
