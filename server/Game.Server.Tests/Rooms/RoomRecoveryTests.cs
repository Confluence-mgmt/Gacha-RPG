using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Data;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Rooms;

/// <summary>Energy and rewards when something breaks between two steps: nobody pays for nothing, and nobody is paid twice.</summary>
[Collection(ServerTests.Name)]
public sealed class RoomRecoveryTests(PostgresFixture postgres)
{
    private static readonly TimeSpan Later = TimeSpan.FromMinutes(5);

    /// <summary>The server is gone without a word. Another one finds the fight, and the first one is late with its own end.</summary>
    [Fact]
    public async Task ACrashCostsNobodyEnergy()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        await using var other = await RoomServer.OnAsync(server.Server.Database, null);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_rats", ann, bob);
        await server.FightAsync(ann, bob);
        await other.RunJobAsync();
        Assert.Equal("open fighting", await server.FightRowAsync(ann.Id)); // it is still alive

        await server.AgeAsync(Later);
        // Nor for the server that plays it: it says so first.
        await server.RunJobAsync();
        await other.RunJobAsync();
        Assert.Equal("open fighting", await server.FightRowAsync(ann.Id));

        await server.AgeAsync(Later);
        await Task.WhenAll(other.RunJobAsync(), other.RunJobAsync());
        Assert.Equal((RoomServer.FullEnergy, "cancelled none f"), (await ann.EnergyAsync(), await server.FightRowAsync(bob.Id)));
        // Now they can fight again there, while the first server still believes in its fight.
        var tablet = await ann.OtherPhone(other).ConnectAsync();
        await other.RoomAsync("r_tough", tablet);
        await other.FightAsync(tablet);

        await server.UntilAsync(() => ann.Result is not null, 66);
        Assert.Equal((RoomOutcome.Cancelled, RoomOutcome.Cancelled), (ann.Result!.Outcome, bob.Result?.Outcome ?? RoomOutcome.Cancelled));
        await server.RunJobAsync();
        Assert.Equal((0, 0, RoomServer.FullEnergy - 11), (await ann.HasAsync("dupe_token"), await bob.HasAsync("dupe_token"), await ann.EnergyAsync()));
    }

    /// <summary>The server dies after it paid the first player. What is owed stands in the database, and is given once.</summary>
    [Fact]
    public async Task EverybodyIsPaidOnceAfterACrashInTheMiddle()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        await using var other = await RoomServer.OnAsync(server.Server.Database, null);
        var players = await server.PlayersAsync(3);
        var (ann, bob, cid) = (players[0], players[1], players[2]);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        await BreakAsync(server, "room_fighters", $"NEW.state = 'paid' AND NEW.player_id = '{bob.Id}'");
        await server.ToTheEndAsync(ann, cid);
        await server.UntilAsync(() => bob.Result is not null);
        Assert.Equal(("won owed f", 0, 0, 0L), (await server.FightRowAsync(bob.Id), await bob.HasAsync("ma_tooth"), await bob.HasAsync("dupe_token"), await bob.RankXpAsync()));
        Assert.All((await bob.UnitXpAsync()).Values, xp => Assert.Equal(0, xp));
        Assert.True((await bob.LastAsync())!.RewardComes);

        await RepairAsync(server, "room_fighters");
        await other.RunJobAsync(); // too early: the server that has the room is at it
        Assert.Equal("won owed f", await server.FightRowAsync(bob.Id));
        await server.AgeAsync(Later);
        await Task.WhenAll(Enumerable.Range(0, 6).Select(i => (i % 2 == 0 ? server : other).RunJobAsync()));
        await server.UntilAsync(() => bob.Reward is not null, what: "his phone hears of it too");
        Assert.Equal(("won paid f", 203, 5), (await server.FightRowAsync(bob.Id), await bob.HasAsync("ma_tooth"), await bob.HasAsync("dupe_token")));
        await server.RunJobAsync();
        Assert.Equal((203, 203), (await ann.HasAsync("ma_tooth"), await cid.HasAsync("ma_tooth")));
        var last = await bob.LastAsync();
        Assert.Equal((RoomOutcome.Won, false, 2), (last!.Outcome, last.RewardComes, last.Reward!.First.People.Length));
        Assert.Equal((RoomServer.RankXp, RoomServer.RankXp), (last.Reward.Rank!.Gained, await bob.RankXpAsync()));
        // R50: the XP of the units came with it, once, only for those that fought, and the stored reward has them.
        foreach (var player in players)
        {
            var fought = (await player.LastAsync())!.Reward!.Units;
            Assert.Equal(player == ann ? 2 : 1, fought.Length); // the host fills the free seat
            Assert.All(await player.UnitXpAsync(), unit => Assert.Equal(fought.Any(one => one.Unit == unit.Key) ? RoomServer.UnitXp : 0, unit.Value));
        }
    }

    /// <summary>The host uses up the names of every change that could end the fight, for days. All are easy to work out.</summary>
    [Fact]
    public async Task TheHostCannotFreezeTheGuests()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(3);
        var (eve, bob, cid) = (players[0], players[1], players[2]);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        var (fight, today) = (eve.Fight!.Fight, DateOnly.FromDateTime(DateTime.UtcNow));
        var jobs = new[] { "Rooms.End.{0}.", "Rooms.End.{0}", "Rooms.Win.{0}", "Rooms.Back.{0}" }.Select(job => string.Format(null, job, fight)).ToArray();
        using (var phone = server.Server.Connect(eve.Account.Token))
            foreach (var job in jobs)
                await JobIds.TurnedAwayAsync(job, today, eve.Id, async id => await phone.Service<IBoxService>().LockUnit(new() { RequestId = id, UnitId = eve.Units[0], Locked = true }));
        // And even if she could: the others do not depend on her.
        await JobIds.UseUpAsync(server.Server.Database, eve.Id, [.. jobs.SelectMany(job => Enumerable.Range(-1, 4).Select(day => JobIds.Of(job, today.AddDays(day), eve.Id)))]);
        await server.ToTheEndAsync(bob, cid);
        Assert.Equal(("won paid f", "won paid f"), (await server.FightRowAsync(bob.Id), await server.FightRowAsync(cid.Id)));
    }

    /// <summary>18.4: an account can be deleted at any moment. What the others are owed does not hang on it, and what stays names nobody.</summary>
    [Theory]
    [InlineData("r_rats", 0)]
    [InlineData("r_rats", 1)]
    [InlineData("r_giant", 0)]
    public async Task SomebodyDeletesTheAccountInTheFight(string raid, int who)
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log);
        await using var other = await RoomServer.OnAsync(server.Server.Database, log);
        var players = await server.PlayersAsync(3);
        await server.RoomAsync(raid, players);
        await server.FightAsync(players);
        await EraseAsync(server, players[who].Id);
        await server.RunJobAsync();
        await server.UntilAsync(() => players[who].Closed is not null);
        var others = players.Where(player => player != players[who]).ToArray();
        await server.ToTheEndAsync(others);
        var end = raid == "r_rats" ? "won paid f" : "lost paid f";
        foreach (var player in others) Assert.Equal((end, raid == "r_rats" ? RoomServer.RankXp : 0), (await server.FightRowAsync(player.Id), await player.RankXpAsync()));
        Assert.Equal(0L, await players[who].RankXpAsync());
        await server.UntilAsync(() => server.Keeper.OpenFights.Count == 0);
        await server.AgeAsync(Later);
        await other.RunJobAsync();
        Assert.DoesNotContain(log.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("Room", StringComparison.OrdinalIgnoreCase) && !line.Contains("closed for everybody", StringComparison.Ordinal));
        Assert.DoesNotContain(log.Lines, line => line.Contains("energy of room fight", StringComparison.Ordinal) || line.Contains("energy for room fight", StringComparison.Ordinal)); // nobody tries to give it to an account that is gone
        Assert.Equal(0L, await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM room_fighters WHERE player_id = @me", ("me", players[who].Id)));

        // Nobody waits for anything, so it goes away like any other.
        await server.AgeAsync(TimeSpan.FromDays(31));
        await server.Server.Services.GetRequiredService<RoomJob>().CleanAsync(default);
        Assert.Equal(0L, await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM room_fights"));
    }

    /// <summary>The account of a guest goes after the room has looked at everybody: before the start takes hold of it, the start is refused.</summary>
    [Fact]
    public async Task AGuestIsGoneWhenTheFightBegins()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players);
        server.Knobs.InTheStart = () => EraseAsync(server, players[1].Id);
        await server.ReadyAsync(players);
        await server.PassAsync(3_100);
        await server.UntilAsync(() => players[0].Room!.Problem is not null);
        Assert.Equal((RoomsErrorCodes.Changed, RoomServer.FullEnergy, 0L), (players[0].Room!.Problem, await players[0].EnergyAsync(), await RowsAsync(server, players[1])));
    }

    /// <summary>And after that the deletion waits for the start, and takes along what it has written.</summary>
    [Fact]
    public async Task AGuestGoesWhileTheFightBegins()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players);
        await ExecuteAsync(server.Server.Database,
            """
            CREATE FUNCTION wait_a_little() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_advisory_xact_lock(777); RETURN NEW; END $$;
            CREATE TRIGGER wait_a_little BEFORE INSERT ON room_fights FOR EACH ROW EXECUTE FUNCTION wait_a_little()
            """);
        Task erase;
        await using (var connection = await server.Server.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync())
        {
            await using var transaction = await connection.BeginTransactionAsync();
            await using (var hold = new NpgsqlCommand("SELECT pg_advisory_xact_lock(777)", connection, transaction)) await hold.ExecuteNonQueryAsync();
            await server.ReadyAsync(players);
            await server.PassAsync(3_100);
            await server.UntilAsync(() => WaitingAsync().Result == 1, what: "the start is in the middle");
            erase = EraseAsync(server, players[1].Id);
            await server.UntilAsync(() => erase.IsCompleted || WaitingAsync().Result == 2, what: "the deletion waits");
            await transaction.RollbackAsync();
        }
        await erase;
        await server.UntilAsync(() => players[0].Fight is not null);
        Assert.Equal(0L, await RowsAsync(server, players[1]));

        Task<long> WaitingAsync() => ScalarAsync<long>(server.Server.Database, "SELECT count(DISTINCT pid) FROM pg_locks WHERE NOT granted AND pid IN (SELECT pid FROM pg_stat_activity WHERE datname = current_database())");
    }

    /// <summary>After an outage the round that pays what is owed can take long. The fights of this server stay alive all the same.</summary>
    [Fact]
    public async Task MuchWorkDoesNotHoldUpTheSignOfLife()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log, QuickJob);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_rats", ann);
        await server.FightAsync(ann);
        await BreakAsync(server, "room_fighters", "NEW.state = 'paid'");
        await server.UntilAsync(() => log.Lines.Any(line => line.Contains("still owed the reward", StringComparison.Ordinal)), 330); // its own server has tried
        await RepairAsync(server, "room_fighters");
        var (began, goOn) = (new TaskCompletionSource(), new TaskCompletionSource());
        server.Knobs.Raids = new SlowRaid(began, goOn.Task);
        await server.AgeAsync(Later);
        try
        {
            await server.RoomAsync("r_tough", bob);
            await server.FightAsync(bob);
            await server.UntilAsync(() => began.Task.IsCompleted, 330, "somebody pays ann");
            for (var i = 0; i < 3; i++)
            {
                var alive = await AliveAsync();
                await server.UntilAsync(() => AliveAsync().Result > alive, 330, "the next sign of life");
            }
        }
        finally
        {
            goOn.SetResult();
        }

        Task<DateTime> AliveAsync() => ScalarAsync<DateTime>(server.Server.Database, "SELECT alive_at FROM room_fights WHERE payer_id = @me", ("me", bob.Id));
    }

    private static readonly (string, string)[] QuickJob = [("Rooms:JobSeconds", "5"), ("Rooms:SilentSeconds", "20")];

    /// <summary>It cannot say that it is alive. That is no reason to cancel what it plays itself.</summary>
    [Fact]
    public async Task AServerNeverCancelsItsOwnFights()
    {
        await using var server = await RoomServer.StartAsync(postgres, QuickJob);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_tough", ann);
        await server.FightAsync(ann);
        await server.RoundsAsync(6);
        await server.AgeAsync(Later);
        await BreakAsync(server, "room_fights", "NEW.alive_at <> OLD.alive_at");
        await server.RoundsAsync(6);
        await server.RunJobAsync().ContinueWith(run => Assert.True(run.IsFaulted), TaskScheduler.Default); // it still cannot
        Assert.Equal("open fighting", await server.FightRowAsync(ann.Id));

        // Even when it feels well: the row of a fight that it plays is only late.
        await RepairAsync(server, "room_fights");
        await server.RoundsAsync(6);
        Assert.Equal("open fighting", await server.FightRowAsync(ann.Id));
    }

    /// <summary>The database was away for all. The first server that is back sees only old rows, and waits until the others could speak.</summary>
    [Fact]
    public async Task AfterAnOutageNobodyCancelsTheFightsOfTheLiving()
    {
        await using var server = await RoomServer.StartAsync(postgres, QuickJob);
        await using var other = await RoomServer.OnAsync(server.Server.Database, null, QuickJob);
        var (ann, bob) = (await server.PlayerAsync(), await other.PlayerAsync());
        await server.RoomAsync("r_tough", ann);
        await server.FightAsync(ann);
        await other.RoomAsync("r_tough", bob);
        await other.FightAsync(bob);
        await Task.WhenAll(server.RoundsAsync(6), other.RoundsAsync(6));

        await BreakAsync(server, "room_fights", "NEW.alive_at <> OLD.alive_at");
        await Task.WhenAll(server.RoundsAsync(2), other.RoundsAsync(2));
        await RepairAsync(server, "room_fights");
        await server.AgeAsync(Later); // so long was it
        await server.RoundsAsync(3);
        await StandsAsync("open fighting");
        await other.RoundsAsync(1);
        await server.RoundsAsync(6);
        await StandsAsync("open fighting");

        // Bob's server is really gone now. One that has just started does not know that yet, and ann's does.
        await server.AgeAsync(Later);
        await using (var fresh = await RoomServer.OnAsync(server.Server.Database, null, QuickJob))
        {
            await fresh.RoundsAsync(3);
            await StandsAsync("open fighting");
        }
        await server.RoundsAsync(1);
        await server.RoundsAsync(1); // the look may have been before the sign of life
        await StandsAsync("cancelled none f");

        async Task StandsAsync(string bobs) => Assert.Equal(("open fighting", bobs), (await server.FightRowAsync(ann.Id), await server.FightRowAsync(bob.Id)));
    }

    /// <summary>No try failed, this server only stood still for long: that is a gap too, and it waits like one that has just started.</summary>
    [Fact]
    public async Task AfterALongPauseItWaitsAgain()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log, QuickJob);
        await using var other = await RoomServer.OnAsync(server.Server.Database, null, QuickJob);
        var bob = await other.PlayerAsync();
        await other.RoomAsync("r_tough", bob);
        await other.FightAsync(bob);
        await server.RoundsAsync(6);
        server.Knobs.Move(60_000);
        await server.RoundsAsync(1);
        await server.AgeAsync(Later);
        await server.RoundsAsync(2);
        Assert.Equal("open fighting", await server.FightRowAsync(bob.Id));
        // Two of these are enough when all goes well. One failed sign of life on the way rightly begins the time again, so there is room
        // for that once. If this is not enough, the log says what happened.
        await server.RoundsAsync(4);
        for (var more = 0; more < 6 && await server.FightRowAsync(bob.Id) == "open fighting"; more++) await server.RoundsAsync(1);
        var row = await server.FightRowAsync(bob.Id);
        Assert.True(row == "cancelled none f", $"{row}\n{string.Join('\n', log.Lines.Where(line => line.StartsWith("Warning", StringComparison.Ordinal) || line.StartsWith("Error", StringComparison.Ordinal)))}");
    }

    /// <summary>One failed sign of life is enough: the time begins again.</summary>
    [Fact]
    public async Task AfterOneFailedSignOfLifeItWaitsAgain()
    {
        await using var server = await RoomServer.StartAsync(postgres, QuickJob);
        await using var other = await RoomServer.OnAsync(server.Server.Database, null, QuickJob);
        var (ann, bob) = (await server.PlayerAsync(), await other.PlayerAsync());
        await server.RoomAsync("r_tough", ann);
        await server.FightAsync(ann);
        await other.RoomAsync("r_tough", bob);
        await other.FightAsync(bob);
        await server.RoundsAsync(6);
        await BreakAsync(server, "room_fights", "NEW.alive_at <> OLD.alive_at");
        await server.RoundsAsync(1);
        await RepairAsync(server, "room_fights");
        await server.RoundsAsync(1);
        await server.AgeAsync(Later);
        await server.RoundsAsync(2);
        Assert.Equal("open fighting", await server.FightRowAsync(bob.Id));
        await server.RoundsAsync(4);
        Assert.Equal(("open fighting", "cancelled none f"), (await server.FightRowAsync(ann.Id), await server.FightRowAsync(bob.Id)));
    }

    /// <summary>It spoke again between the look and the end.</summary>
    [Fact]
    public async Task OnlyASilentFightIsCancelled()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_tough", ann);
        await server.FightAsync(ann);
        var job = server.Server.Services.GetRequiredService<RoomJob>();
        await job.EndAsync(FightReport.Cancelled(ann.Fight!.Fight), TimeSpan.FromMinutes(1), default);
        Assert.Equal("open fighting", await server.FightRowAsync(ann.Id));
        await server.AgeAsync(Later);
        await job.EndAsync(FightReport.Cancelled(ann.Fight.Fight), TimeSpan.FromMinutes(1), default);
        Assert.Equal("cancelled none f", await server.FightRowAsync(ann.Id));
    }

    /// <summary>Something inside has a time limit of its own. That looks like a stop, and is none.</summary>
    [Fact]
    public async Task ACancelledQuestionStopsNoRound()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log);
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        await BreakAsync(server, "room_fighters", "NEW.state = 'paid'");
        await server.UntilAsync(() => players[0].Result is not null && server.Keeper.OpenFights.Count == 0 && log.Lines.Count(line => line.Contains("still owed the reward", StringComparison.Ordinal)) == 2, 330);
        await RepairAsync(server, "room_fighters");
        await server.AgeAsync(Later);
        server.Knobs.Raids = new CancellingRaid();
        await server.RunJobAsync();
        Assert.Equal(["won owed f", "won paid f"], new[] { await server.FightRowAsync(players[0].Id), await server.FightRowAsync(players[1].Id) }.Order(StringComparer.Ordinal));
        Assert.Contains(log.Lines, line => line.Contains("failed and is still owed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ARoundThatIsCancelledComesAgain()
    {
        await using var server = await RoomServer.StartAsync(postgres, QuickJob);
        using var stop = new CancellationTokenSource();
        var calls = 0;
        var rounds = server.Server.Services.GetRequiredService<RoomJob>().AgainAndAgainAsync(
            "The test of", _ => Interlocked.Increment(ref calls) == 1 ? throw new TaskCanceledException() : Task.CompletedTask, stop.Token);
        await server.UntilAsync(() =>
        {
            server.Knobs.Move(500);
            return Volatile.Read(ref calls) >= 3 || rounds.IsCompleted;
        });
        Assert.False(rounds.IsCompleted);
        await stop.CancelAsync();
        await rounds; // a stop is no fault
    }

    private sealed class CancellingRaid : IRoomRaids
    {
        private int _asked;

        public bool Has(string raid) => raid == "r_rats";

        public Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, string raid, CancellationToken cancel) => throw new NotSupportedException();

        public Task<RoomRaidRules> RulesAsync(FightOrder order, CancellationToken cancel) => throw new NotSupportedException();

        public Task BeginAsync(Change change, FightOrder order, RoomRaidRules rules) => throw new NotSupportedException();

        public Task<RoomRaidReward?> WonAsync(Change change, IChangeRequest request, RoomRaidWin win) =>
            Interlocked.Increment(ref _asked) == 1 ? throw new TaskCanceledException() : Task.FromResult<RoomRaidReward?>(null);
    }

    private sealed class SlowRaid(TaskCompletionSource began, Task goOn) : IRoomRaids
    {
        public bool Has(string raid) => raid == "r_rats";

        public Task<string?> WhyClosedAsync(Func<string, NpgsqlCommand> command, string raid, CancellationToken cancel) => throw new NotSupportedException();

        public Task<RoomRaidRules> RulesAsync(FightOrder order, CancellationToken cancel) => throw new NotSupportedException();

        public Task BeginAsync(Change change, FightOrder order, RoomRaidRules rules) => throw new NotSupportedException();

        public async Task<RoomRaidReward?> WonAsync(Change change, IChangeRequest request, RoomRaidWin win)
        {
            began.TrySetResult();
            await goOn;
            return null;
        }
    }

    private static Task<long> RowsAsync(RoomServer server, RoomPlayer player) => ScalarAsync<long>(server.Server.Database,
        "SELECT (SELECT count(*) FROM room_fighters WHERE player_id = @me) + (SELECT count(*) FROM event_fights WHERE player_id = @me) + (SELECT count(*) FROM guild_wins WHERE player_id = @me)", ("me", player.Id));

    /// <summary>The payment is forgotten after some days. Somebody has to look.</summary>
    [Fact]
    public async Task EnergyThatComesTooLateIsSaidOnce()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_giant", ann);
        await server.FightAsync(ann);
        await BreakAsync(server, "room_fights", "NEW.energy_back IS NOT NULL");
        await server.ToTheEndAsync(ann);
        await server.UntilAsync(() => log.Lines.Any(line => line.Contains("still owed the energy", StringComparison.Ordinal)));
        await RepairAsync(server, "room_fights");
        await server.AgeAsync(TimeSpan.FromDays(29));
        await server.RunJobAsync();
        await server.RunJobAsync();
        Assert.Equal(0, (await ann.LastAsync())!.EnergyBack);
        Assert.Contains("too late to give the energy back", Assert.Single(log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal)), StringComparison.Ordinal);
    }

    /// <summary>It was full meanwhile, or the payment is not there any more. The app says what really came back, and nobody tries for ever.</summary>
    [Fact]
    public async Task EnergyThatCannotComeBackIsSaidOnce()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log);
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_giant", players);
        await server.FightAsync(players);
        await ExecuteAsync(server.Server.Database, "DELETE FROM energy_payments WHERE player_id = @me", ("me", players[0].Id));
        await server.ToTheEndAsync(players);
        await server.UntilAsync(() => players[0].LastAsync().Result is { EnergyComes: false });
        Assert.Equal((0, "lost paid f"), ((await players[0].LastAsync())!.EnergyBack, await server.FightRowAsync(players[1].Id)));
        await server.AgeAsync(Later);
        await server.RunJobAsync();
        Assert.Single(log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheAppIsToldWhatReallyCameBack()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_giant", ann);
        await BreakAsync(server, "room_fights", "NEW.energy_back IS NOT NULL");
        await server.FightAsync(ann);
        await server.ToTheEndAsync(ann);
        Assert.Equal((true, 0), ((await ann.LastAsync())!.EnergyComes, (await ann.LastAsync())!.EnergyBack));
        await RepairAsync(server, "room_fights");
        await server.AgeAsync(Later);
        await server.RunJobAsync();
        var last = (await ann.LastAsync())!;
        Assert.Equal((false, 13, RoomServer.FullEnergy), (last.EnergyComes, last.EnergyBack, await ann.EnergyAsync()));
    }

    /// <summary>The answer to the commit is lost. Nobody knows whether it happened, so the same change is asked for once more.</summary>
    [Fact]
    public async Task ABrokenCommitIsTriedAgain()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_tough", ann);
        await ExecuteAsync(server.Server.Database,
            """
            CREATE SEQUENCE tries;
            GRANT ALL ON tries TO PUBLIC;
            CREATE FUNCTION breaks() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF nextval('tries') = 1 THEN RAISE EXCEPTION 'on purpose' USING ERRCODE = '57P01'; END IF; RETURN NULL; END $$;
            CREATE CONSTRAINT TRIGGER breaks AFTER INSERT ON room_fights DEFERRABLE INITIALLY DEFERRED FOR EACH ROW EXECUTE FUNCTION breaks()
            """);
        await server.FightAsync(ann);
        Assert.Equal((RoomServer.FullEnergy - 11, 2L), (await ann.EnergyAsync(), await ScalarAsync<long>(server.Server.Database, "SELECT last_value FROM tries")));
    }

    /// <summary>More that always fail than one look takes. Whoever comes after them still gets theirs.</summary>
    [Fact]
    public async Task ThoseThatAlwaysFailStandInNobodysWay()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_rats", ann);
        await server.FightAsync(ann);
        await BreakAsync(server, "room_fighters", "NEW.state = 'paid'");
        await server.UntilAsync(() => ann.Result is not null, 66);
        await server.UntilAsync(() => server.Keeper.RoomCount == 1);
        // The same fight many times more, and all of them before hers. Their config is gone.
        await ExecuteAsync(server.Server.Database,
            """
            ALTER TABLE room_fights DISABLE TRIGGER room_fight_config;
            INSERT INTO room_fights (id, raid, stage, config_hash, seed, payer_id, paid, team, players, seats, start_hash, started_at, alive_at, ended_at, result, ticks, end_hash)
                SELECT ('00000000-0000-4000-8000-' || lpad(n::text, 12, '0'))::uuid, raid, stage, decode(repeat('00', 32), 'hex'), seed, payer_id, paid, team, players, seats, start_hash, started_at, alive_at, ended_at, result, ticks, end_hash
                FROM room_fights, generate_series(1, 520) AS n;
            INSERT INTO room_fighters (fight_id, player_id, seat, started_at, state, acted)
                SELECT f.id, p.player_id, p.seat, p.started_at, p.state, p.acted FROM room_fighters p, room_fights f WHERE f.id <> p.fight_id;
            ALTER TABLE room_fights ENABLE ALWAYS TRIGGER room_fight_config;
            """);
        await RepairAsync(server, "room_fighters");
        await server.AgeAsync(Later);
        await server.RunJobAsync();
        Assert.Equal((1L, 520L), (await CountAsync("paid"), await CountAsync("owed")));

        // Each is one line now, and none of them is tried again with the next look.
        var said = log.Lines.Count(line => line.Contains("failed and is still owed", StringComparison.Ordinal));
        await server.RunJobAsync();
        Assert.Equal((520, 520), (said, log.Lines.Count(line => line.Contains("failed and is still owed", StringComparison.Ordinal))));

        Task<long> CountAsync(string state) => ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM room_fighters WHERE state = @state", ("state", state));
    }

    [Fact]
    public async Task AWinMovesTheMissionsOn()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var daily = server.Server.Services.GetRequiredService<Daily.DailyKnobs>();
        daily.Rules = daily.Rules! with { Missions = [new("coop", MissionPeriod.Once, MissionKinds.CoopWon, 3, [new("gold", 1)]), new("boss", MissionPeriod.Once, MissionKinds.BossWon, 3, [new("gold", 1)])] };
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        await server.ToTheEndAsync(players);
        foreach (var player in players)
            Assert.Equal("boss 1, coop 1", await ScalarAsync<string>(server.Server.Database, "SELECT coalesce(string_agg(mission || ' ' || done, ', ' ORDER BY mission), '') FROM missions WHERE player_id = @me", ("me", player.Id)));
    }

    /// <summary>The same end again and again, from many sides at once.</summary>
    [Fact]
    public async Task TwiceIsOnce()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players);
        await server.FightAsync(players);
        await server.ToTheEndAsync(players);
        var fight = players[0].Reward!.Fight;
        var results = await Task.WhenAll(Enumerable.Range(0, 12).Select(async i =>
        {
            await using var scope = server.Server.Services.CreateAsyncScope();
            var ender = scope.ServiceProvider.GetRequiredService<RoomEnder>();
            var lost = new FightReport(fight, i % 3 == 0 ? RoomEnds.Cancelled : RoomEnds.Lost, 1, 1, []);
            var saved = await ender.EndAsync(lost, default);
            var reward = await ender.PayAsync(fight, players[i % 2].Id, default);
            return (saved.Result, reward!.Loot.Luck.Single().Count, reward.Rank!.Gained);
        }));
        Assert.All(results, result => Assert.Equal((RoomEnds.Won, 5, RoomServer.RankXp), result));
        Assert.Equal((RoomServer.FullEnergy - RoomServer.Energy, 103, 103), (await players[0].EnergyAsync(), await players[0].HasAsync("ma_tooth"), await players[1].HasAsync("ma_tooth")));
        // Also on another day, when the names of the changes are new.
        await ExecuteAsync(server.Server.Database, "DELETE FROM requests WHERE player_id = ANY(@all)", ("all", players.Select(player => player.Id).ToArray()));
        await using (var scope = server.Server.Services.CreateAsyncScope())
        {
            var ender = scope.ServiceProvider.GetRequiredService<RoomEnder>();
            Assert.Equal(RoomEnds.Won, (await ender.EndAsync(FightReport.Cancelled(fight), default)).Result);
            Assert.Equal(5, (await ender.PayAsync(fight, players[1].Id, default))!.Loot.Luck.Single().Count);
        }
        Assert.Equal((103, 5, RoomServer.RankXp), (await players[1].HasAsync("ma_tooth"), await players[1].HasAsync("dupe_token"), await players[1].RankXpAsync()));
    }

    /// <summary>A win is not lost because the database refuses for a while.</summary>
    [Fact]
    public async Task TheEndIsSavedWhenTheDatabaseIsBack()
    {
        var log = new LogCatcher();
        await using var server = await RoomServer.StartAsync(postgres, log);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_rats", ann);
        await server.FightAsync(ann);
        await BreakAsync(server, "room_fights", "NEW.ended_at IS NOT NULL");
        await server.UntilAsync(() => log.Lines.Any(line => line.Contains("is not saved yet", StringComparison.Ordinal)), 66);
        Assert.Null(ann.Result); // nobody is told of a win that could still be lost
        await RepairAsync(server, "room_fights");
        await server.UntilAsync(() =>
        {
            if (ann.Result is null) server.Knobs.Move(1_000); // the next try is a while away
            return ann.Reward is not null;
        });
        Assert.Equal((RoomOutcome.Won, 5), (ann.Reward!.Outcome, await ann.HasAsync("dupe_token")));
    }

    [Theory]
    [InlineData("r_giant", false)]
    [InlineData("r_tough", true)] // everybody leaves
    public async Task ALostFightCostsNoEnergy(string raid, bool leave)
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync(raid, ann, bob);
        await server.FightAsync(ann, bob);
        Assert.True(await ann.EnergyAsync() < RoomServer.FullEnergy);
        if (leave)
        {
            await server.PassAsync(500);
            await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
            await bob.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
            await server.UntilAsync(() => server.FightRowAsync(bob.Id).Result == "lost none f" && server.Keeper.RoomCount == 0, 33);
        }
        else
        {
            await server.ToTheEndAsync(ann, bob);
            Assert.Equal((RoomOutcome.Lost, "lost paid f"), (ann.Result!.Outcome, await server.FightRowAsync(bob.Id)));
            Assert.Equal((100, 0), (await bob.HasAsync("ma_tooth"), await bob.HasAsync("dupe_token"))); // they have met, and that is all
        }
        // Not in one change with the rewards, so it can come a moment after them.
        await server.UntilAsync(() => ann.EnergyAsync().Result == RoomServer.FullEnergy, what: "the energy");
        Assert.Equal(RoomServer.FullEnergy, await bob.EnergyAsync());
    }

    /// <summary>No fight, no payment, and the players hear why.</summary>
    [Fact]
    public async Task AFightThatCannotBeginCostsNothing()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        await using var other = await RoomServer.OnAsync(server.Server.Database, null);
        var players = await server.PlayersAsync(2);
        var (ann, bob) = (players[0], players[1]);
        await server.RoomAsync("r_rats", ann, bob);

        await ExecuteAsync(server.Server.Database, "INSERT INTO energy (player_id, points, counted_at, regen_ms, cap, refills) VALUES (@me, 6, @now, 180000, 60, 0)",
            ("me", ann.Id), ("now", server.Server.Services.GetRequiredService<TimeProvider>().GetUtcNow()));
        Knobs.Of(ann.Id).Closed = "st_rats"; // she has not reached it. For the guests: RoomGateTests
        await ReadyAndFailAsync("test_closed");
        Knobs.Of(ann.Id).Closed = "";
        await ReadyAndFailAsync(DailyErrorCodes.NotEnoughEnergy);
        Assert.Equal(6, await ann.EnergyAsync());
        await ExecuteAsync(server.Server.Database, "UPDATE energy SET points = 60 WHERE player_id = @me", ("me", ann.Id));

        // Bob is still in a fight, on another server.
        var tablet = await bob.OtherPhone(other).ConnectAsync();
        await other.RoomAsync("r_tough", tablet);
        await other.FightAsync(tablet);
        await ReadyAndFailAsync(RoomsErrorCodes.SomebodyBusy);
        Assert.Equal(60, await ann.EnergyAsync());
        await tablet.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await other.UntilAsync(() => server.FightRowAsync(bob.Id).Result == "lost none f", 33);

        // An error of ours after the energy was taken: the whole change is undone.
        await BreakAsync(server, "room_fighters", "true", "INSERT");
        await ReadyAndFailAsync(RoomsErrorCodes.Broken);
        await RepairAsync(server, "room_fighters");
        Assert.Equal((60, 0), (await ann.EnergyAsync(), await ScalarAsync<long>(server.Server.Database, "SELECT count(*) FROM energy_payments WHERE player_id = @me", ("me", ann.Id))));

        await server.FightAsync(ann, bob);
        await server.ToTheEndAsync(ann, bob);
        Assert.Equal(60 - RoomServer.Energy, await ann.EnergyAsync());

        async Task ReadyAndFailAsync(string why)
        {
            await server.ReadyAsync(ann, bob);
            await server.PassAsync(3_100);
            await server.UntilAsync(() => bob.Room!.Problem == why && ann.Room!.Problem == why, what: why);
            Assert.Equal((RoomStage.Lobby, false), (bob.Room!.Stage, bob.Room.Seats[0].Ready));
            Assert.Null(bob.Fight);
        }
    }

    /// <summary>The countdown ends and the fight is being paid, and at this moment everybody is gone.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhoeverLeavesWhileItIsBeingPaidGetsTheEnergyBack(bool serverStops)
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_tough", ann);
        await ExecuteAsync(server.Server.Database,
            """
            CREATE FUNCTION slowly() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN PERFORM pg_advisory_xact_lock(77); RETURN NEW; END $$;
            CREATE TRIGGER slowly BEFORE INSERT ON room_fights FOR EACH ROW EXECUTE FUNCTION slowly()
            """);
        await ann.ReadyAsync();
        await using (var hold = new NpgsqlConnection(server.Server.Database))
        {
            await hold.OpenAsync();
            await using (var take = new NpgsqlCommand("SELECT pg_advisory_lock(77)", hold)) await take.ExecuteNonQueryAsync();
            await server.PassAsync(3_100);
            await server.UntilAsync(() => ann.Room!.Stage == RoomStage.Starting);
            var stop = serverStops ? server.DisposeAsync().AsTask() : Task.CompletedTask;
            if (serverStops) await server.UntilAsync(() => ann.Closed is { Code: RoomsErrorCodes.ServerStops });
            else await ann.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
            await using var let = new NpgsqlCommand("SELECT pg_advisory_unlock(77)", hold);
            await let.ExecuteNonQueryAsync();
            await stop;
        }
        if (!serverStops) await server.UntilAsync(() => server.Keeper.RoomCount == 0 && server.Keeper.OpenFights.Count == 0 && ann.EnergyAsync().Result == RoomServer.FullEnergy, 33);
        Assert.Equal((RoomServer.FullEnergy, serverStops ? "cancelled none f" : "lost none f"), (await ann.EnergyAsync(), await server.FightRowAsync(ann.Id)));
    }

    /// <summary>The database itself keeps the rules, whatever the code does.</summary>
    [Theory]
    [InlineData("UPDATE room_fights SET result = 'lost'")]
    [InlineData("UPDATE room_fights SET ended_at = NULL, result = NULL")]
    [InlineData("UPDATE room_fighters SET state = 'owed', reward = NULL")]
    [InlineData("UPDATE room_fighters SET acted = NOT acted")]
    [InlineData("DELETE FROM room_fights")]
    [InlineData("DELETE FROM room_fighters")]
    [InlineData("TRUNCATE room_fights CASCADE")]
    [InlineData("UPDATE room_fights SET energy_back = 5")]
    [InlineData("INSERT INTO room_fights (id, raid, stage, config_hash, seed, payer_id, paid, team, players, seats, start_hash) SELECT gen_random_uuid(), raid, stage, '\\x00', seed, payer_id, paid, team, players, seats, start_hash FROM room_fights")]
    public async Task AFightThatIsOverStaysAsItIs(string sql)
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var ann = await server.PlayerAsync();
        await server.RoomAsync("r_rats", ann);
        await server.FightAsync(ann);
        await server.ToTheEndAsync(ann);
        await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(server.Server.Database, sql));
        Assert.Equal("won paid f", await server.FightRowAsync(ann.Id));
    }

    [Fact]
    public async Task OldFightsGoAwayAndUnpaidOnesStay()
    {
        await using var server = await RoomServer.StartAsync(postgres);
        var players = await server.PlayersAsync(2);
        await server.RoomAsync("r_rats", players[0]);
        await server.RoomAsync("r_rats", players[1]);
        await server.FightAsync(players[0]);
        await server.ToTheEndAsync(players[0]);
        await BreakAsync(server, "room_fighters", "NEW.state = 'paid'");
        await server.FightAsync(players[1]);
        await server.UntilAsync(() => players[1].Result is not null, 66);
        var job = server.Server.Services.GetRequiredService<RoomJob>();
        await server.AgeAsync(TimeSpan.FromDays(29));
        await job.CleanAsync(default);
        Assert.NotNull(await players[0].LastAsync());
        await server.AgeAsync(TimeSpan.FromDays(2));
        await job.CleanAsync(default);
        Assert.Equal((null, "won owed f"), (await players[0].LastAsync(), await server.FightRowAsync(players[1].Id)));
    }

    /// <summary>All of it, as the job of Privacy/ does it.</summary>
    private static async Task EraseAsync(RoomServer server, Guid player)
    {
        await using var scope = server.Server.Services.CreateAsyncScope();
        await using var connection = new NpgsqlConnection(server.Server.Database);
        await connection.OpenAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await using (var write = new NpgsqlCommand("SET TRANSACTION READ WRITE", connection, transaction)) await write.ExecuteNonQueryAsync();
        await scope.ServiceProvider.GetRequiredService<AccountEraser>().EraseAsync(sql =>
        {
            var command = new NpgsqlCommand(sql, connection, transaction);
            command.Parameters.AddWithValue("me", player);
            return command;
        }, DateTimeOffset.UtcNow, default);
        await transaction.CommitAsync();
    }

    private static Task BreakAsync(RoomServer server, string table, string when, string deed = "UPDATE") => ExecuteAsync(server.Server.Database,
        $"""
        CREATE FUNCTION on_purpose() RETURNS trigger LANGUAGE plpgsql AS $$ BEGIN IF {when} THEN RAISE EXCEPTION 'on purpose'; END IF; RETURN NEW; END $$;
        CREATE TRIGGER on_purpose BEFORE {deed} ON {table} FOR EACH ROW EXECUTE FUNCTION on_purpose()
        """);

    private static Task RepairAsync(RoomServer server, string table) => ExecuteAsync(server.Server.Database, $"DROP TRIGGER on_purpose ON {table}; DROP FUNCTION on_purpose()");
}
