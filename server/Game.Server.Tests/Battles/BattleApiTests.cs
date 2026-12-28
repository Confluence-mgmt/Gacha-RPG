using Game.Contracts;
using Game.Server.Box;
using Game.Server.Configs;
using Game.Server.Hosting;
using Game.Server.Tests.Box;
using Game.Server.Tests.Equipment;
using Game.Sim;
using Game.Sim.FromConfig;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Battles;

[Collection(ServerTests.Name)]
public sealed class BattleApiTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromMinutes(10), Resume = TimeSpan.FromMinutes(10);

    private readonly LogCatcher _log = new();
    private string _database = "";
    private TestServer _server = null!;

    public async Task InitializeAsync()
    {
        _database = await postgres.NewDatabaseAsync();
        _server = await TestServer.StartAsync(_database, _log, BattleSamples.Content);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    [Fact]
    public async Task ServerReplays()
    {
        using var fighter = await _server.NewFighterAsync();
        using var other = await _server.NewFighterAsync();

        var start = fighter.Start();
        var info = await fighter.StartAsync(start);
        Assert.Equal(start.RequestId, await ScalarAsync<Guid>(_database, "SELECT start_request FROM battles WHERE id = @id", ("id", info.Token)));
        Assert.NotEqual(Guid.Empty, info.Token);
        Assert.Equal(("st_rats", fighter.BattleHash), (info.Stage, info.ConfigHash));
        Assert.InRange(info.FinishWithinMs, (TimeLimit + Resume).TotalMilliseconds - 60_000, (TimeLimit + Resume).TotalMilliseconds);
        var (rules, setup) = BattleSamples.Begin(BattleSamples.Content, info);
        Assert.Equal(BattleFingerprint.Of(rules, setup, info.Seed), info.StartHash);
        Assert.Null(info.Closed);
        Assert.Equal(BattleSamples.Purse - BattleSamples.Energy, await fighter.GoldAsync());

        var played = info.Play();
        Assert.True(played.Won, "the sample battle has to be one that is won");
        Assert.InRange(played.Taps.Length, 5, 1_000);
        var answer = await fighter.FinishAsync(played);
        Assert.Equal((BattleResult.Won, 0, null), (answer.Result, answer.CostBack, answer.Energy));
        Assert.Equal(played.RequestId, await ScalarAsync<Guid>(_database, "SELECT end_request FROM battles WHERE id = @id", ("id", info.Token)));

        // The server's own numbers stand in the row, not those that were sent.
        Assert.Equal("won", await fighter.EndAsync(info.Token));
        Assert.Equal(played.Ticks, await ScalarAsync<int>(_database, "SELECT ticks FROM battles WHERE id = @id", ("id", info.Token)));
        Assert.Equal(unchecked((long)played.EndHash), await ScalarAsync<long>(_database, "SELECT end_hash FROM battles WHERE id = @id", ("id", info.Token)));

        // Another battle has another seed and token. The other player has what he had.
        var second = await fighter.StartAsync();
        Assert.NotEqual((info.Seed, info.Token), (second.Seed, second.Token));
        Assert.NotEqual(info.Seed, second.Seed);
        Assert.Equal(BattleSamples.Purse, await other.GoldAsync());
        Assert.Null((await other.Battles.GetOpenBattle()).Battle);
    }

    /// <summary>Lost is an answer too: no reward, and nothing comes back.</summary>
    [Fact]
    public async Task ALostBattleGivesNothing()
    {
        using var fighter = await _server.NewFighterAsync();
        var info = await fighter.StartAsync("st_giant");
        var played = info.Play();
        Assert.False(played.Won);

        var answer = await fighter.FinishAsync(played);

        Assert.Equal((BattleResult.Lost, 0, 0, 0), (answer.Result, answer.CostBack, answer.Received.Lines.Length, answer.Units.Length));
        Assert.Equal((BattleSamples.Purse - 11, 0, 0), (await fighter.GoldAsync(), await fighter.HeldAsync("ma_tooth"), await fighter.HeldAsync("crystals_free")));
        Assert.Empty(Knobs.Of(fighter.Id).Wins);
        Assert.Equal((null, false, 0), (answer.Rank, answer.FreeAgain, await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM rank_xp WHERE player_id = @me", ("me", fighter.Id))));
        await BoxSamples.RefusedAsync(BattleErrorCodes.Over, () => fighter.GiveUpAsync(info.Token)); // so there is no way to get it back
        Assert.Equal(BattleSamples.Purse - 11, await fighter.GoldAsync());
        Assert.NotEqual(info.Seed, (await fighter.StartAsync("st_giant")).Seed); // it was paid for
    }

    public static TheoryData<string> Edits => new(
        "won", "ticks", "hash", "tap left out", "tap added", "tap moved", "other unit", "cut short", "stopped in the middle", "played with another seed", "played with a stronger team", "played with another config", "log of another battle");

    /// <summary>What a cheater or an older app sends. Nothing is won, the energy comes back, and it is logged.</summary>
    [Theory]
    [MemberData(nameof(Edits))]
    public async Task EditedResultRefused(string edit)
    {
        using var fighter = await _server.NewFighterAsync();
        using var other = await _server.NewFighterAsync();
        var info = await fighter.StartAsync(edit == "won" ? "st_giant" : "st_rats");
        var energy = edit == "won" ? 11 : BattleSamples.Energy;
        var real = MessagePackSerializer.Deserialize<BattleInfo>(MessagePackSerializer.Serialize(info, Wire.Options), Wire.Options);
        var sent = info.Play();
        var honest = (sent.Won, sent.Ticks, sent.EndHash);
        Assert.Equal(honest, real.Truth(sent.Taps));
        var first = sent.Taps.First(tap => tap.Tick > 20 && tap.Action == (int)InputAction.Skill);
        switch (edit)
        {
            case "won": sent.Won = true; break;
            case "ticks": sent.Ticks++; break;
            case "hash": sent.EndHash++; break;
            case "tap left out": sent.Taps = [.. sent.Taps.Where(tap => tap.Tick > 7)]; break;
            case "tap added": sent.Taps = [new() { Tick = 1, UnitSlot = 1, Action = (int)InputAction.SetAuto, Target = 1 }, .. sent.Taps]; break;
            case "tap moved": sent.Taps[0].Tick--; break;
            case "other unit": sent.Taps[0].UnitSlot = 1; break;
            case "cut short":
                sent.Ticks = first.Tick;
                sent.Taps = [.. sent.Taps.Where(tap => tap.Tick <= first.Tick)];
                break;
            case "stopped in the middle": // with the true state of that moment, so only the missing end gives it away
                var battle = BattleSamples.Create(BattleSamples.Content, info);
                sent.Taps = [.. sent.Taps.Where(tap => tap.Tick <= 500)];
                while (battle.State.Tick < 500)
                    battle.Step([.. sent.Taps.Where(tap => tap.Tick == battle.State.Tick + 1).Select(tap => new BattleInput(tap.Tick, 0, tap.UnitSlot, (InputAction)tap.Action, tap.Target))]);
                Assert.Equal(BattleOutcome.Running, battle.State.Outcome);
                (sent.Won, sent.Ticks, sent.EndHash) = (false, 500, battle.StateHash());
                break;
            case "played with another seed": info.Seed ^= 0x1234; sent = info.Play(); break;
            case "played with a stronger team": info.Units[0].Attack *= 3; sent = info.Play(); break;
            case "played with another config": sent = info.Play(BattleSamples.Newer); break;
            case "log of another battle":
                sent = (await other.StartAsync()).Play();
                sent.Token = info.Token;
                break;
            default: throw new ArgumentOutOfRangeException(nameof(edit));
        }

        // The edit has to matter, or this would prove nothing: other taps lead to another end, and what is claimed is not true.
        // The taps of another battle may be the same ones. There the claimed end is that of another seed.
        var truth = real.Truth(sent.Taps);
        if (edit is "tap left out" or "tap added" or "tap moved" or "other unit" or "cut short") Assert.NotEqual(honest, truth);
        Assert.NotEqual((sent.Won, sent.Ticks, sent.EndHash), truth);

        var answer = await fighter.FinishAsync(sent);

        Assert.Equal((BattleResult.Differs, energy, 0, 0), (answer.Result, answer.CostBack, answer.Received.Lines.Length, answer.Units.Length));
        Assert.Equal((BattleSamples.Purse, 0, 0), (await fighter.GoldAsync(), await fighter.HeldAsync("ma_tooth"), await fighter.HeldAsync("crystals_free")));
        Assert.Equal("differs", await fighter.EndAsync(info.Token));
        Assert.Empty(Knobs.Of(fighter.Id).Wins);
        Assert.Contains(_log.Lines, line => line.StartsWith("Warning", StringComparison.Ordinal) && line.Contains(info.Token.ToString(), StringComparison.Ordinal) && line.Contains("1.2.3-test", StringComparison.Ordinal));
        Assert.Equal(MessagePackSerializer.Serialize(sent, Wire.Options), await ScalarAsync<byte[]>(_database, "SELECT phone_log FROM battles WHERE id = @id", ("id", info.Token)));
        // It cannot be tried once more with a better log, and the next battle has the same seed.
        await BoxSamples.RefusedAsync(BattleErrorCodes.Over, () => fighter.FinishAsync(sent.Again()));
        if (edit != "played with another seed") Assert.Equal(info.Seed, (await fighter.StartAsync(info.Stage)).Seed);
    }

    [Fact]
    public async Task ResumeWindow()
    {
        using var fighter = await _server.NewFighterAsync();
        using var other = await _server.NewFighterAsync();
        var info = await fighter.StartAsync();
        var minute = TimeSpan.FromMinutes(1);
        await BattleSamples.AgeAsync(_server, info.Token, TimeLimit + Resume - minute - Fighter.Played);

        // The app was closed. A new one finds the same battle, and what was tapped comes from the phone.
        using (var again = fighter.On(_server))
        {
            var found = (await again.Battles.GetOpenBattle()).Battle!;
            Assert.InRange(found.FinishWithinMs, 1, 60_000);
            found.FinishWithinMs = info.FinishWithinMs;
            Assert.Equal(System.Text.Json.JsonSerializer.Serialize(info), System.Text.Json.JsonSerializer.Serialize(found));
            Assert.Null((await other.Battles.GetOpenBattle()).Battle);
            Assert.Equal(BattleResult.Won, (await again.FinishAsync(found.Play())).Result);
            Assert.Null((await again.Battles.GetOpenBattle()).Battle);
        }

        // Too late: it can only be given up, and then all of it comes back, once.
        var gold = await fighter.GoldAsync();
        var late = await fighter.StartAsync();
        await BattleSamples.AgeAsync(_server, late.Token, TimeLimit + Resume + minute);
        await BoxSamples.RefusedAsync(BattleErrorCodes.TooLate, () => fighter.FinishAsync(late.Play()));
        Assert.Equal(0, (await fighter.Battles.GetOpenBattle()).Battle!.FinishWithinMs);
        Assert.Equal(gold - BattleSamples.Energy, await fighter.GoldAsync());
        Assert.Equal(BattleSamples.Energy, await fighter.GiveUpAsync(late.Token));
        await BoxSamples.RefusedAsync(BattleErrorCodes.Over, () => fighter.GiveUpAsync(late.Token));
        Assert.Equal(gold, await fighter.GoldAsync());
        Assert.Equal("given_up", await fighter.EndAsync(late.Token));
    }

    /// <summary>Whoever never came back does not lose the energy, and does not have to clean up.</summary>
    [Fact]
    public async Task TheNextStartClosesOneThatIsTooLate()
    {
        using var fighter = await _server.NewFighterAsync();
        var late = await fighter.StartAsync();
        await BattleSamples.AgeAsync(_server, late.Token, TimeSpan.FromHours(30));

        // A start that is refused closes nothing.
        Knobs.Of(fighter.Id).Closed = "st_more";
        await BoxSamples.RefusedAsync("test_closed", () => fighter.StartAsync("st_more"));
        Assert.Equal(("open", BattleSamples.Purse - BattleSamples.Energy), (await fighter.EndAsync(late.Token), await fighter.GoldAsync()));

        var closed = (await fighter.StartAsync("st_giant")).Closed!;
        Assert.Equal((late.Token, "st_rats", BattleSamples.Energy), (closed.Token, closed.Stage, closed.CostBack));
        Assert.Null((await fighter.Battles.GetOpenBattle()).Battle!.Closed); // only the start says it
        Assert.Equal(("too_late", BattleSamples.Purse - 11), (await fighter.EndAsync(late.Token), await fighter.GoldAsync()));
        await BoxSamples.RefusedAsync(BattleErrorCodes.Over, () => fighter.GiveUpAsync(late.Token));
        Assert.Equal(BattleSamples.Purse - 11, await fighter.GoldAsync());
    }

    [Fact]
    public async Task UsesOwnConfigVersion()
    {
        using var fighter = await _server.NewFighterAsync();
        var info = await fighter.StartAsync();
        await using var newer = await TestServer.StartAsync(_database, BattleSamples.Newer);
        using var there = fighter.On(newer);
        Assert.NotEqual(fighter.BattleHash, there.BattleHash);
        var (old, now) = (info.Play(), info.Play(BattleSamples.Newer));
        Assert.NotEqual((old.Ticks, old.EndHash), (now.Ticks, now.EndHash)); // or this test would prove nothing

        Assert.Equal(info.ConfigHash, (await there.Battles.GetOpenBattle()).Battle!.ConfigHash);
        Assert.Equal(BattleResult.Won, (await there.FinishAsync(old)).Result);
        Assert.Equal(old.Ticks, await ScalarAsync<int>(_database, "SELECT ticks FROM battles WHERE id = @id", ("id", info.Token)));
        Assert.Equal(400_000, Knobs.Of(fighter.Id).Wins.Single().Config.Tables.EnemyTable.FindById("e_rat").Stats.Hp);
    }

    [Fact]
    public async Task OldConfigAfterRestart()
    {
        using var fighter = await _server.NewFighterAsync();
        var info = await fighter.StartAsync();
        await _server.DisposeAsync();

        await using var restarted = await TestServer.StartAsync(_database, BattleSamples.Newer); // it never saw the files of the old one
        using var there = fighter.On(restarted);
        Assert.Equal(BattleResult.Won, (await there.FinishAsync(info.Play())).Result);
        Assert.Equal(3, await there.HeldAsync("ma_tooth"));

        // What begins now begins with the new one.
        var next = await there.StartAsync();
        Assert.Equal(there.BattleHash, next.ConfigHash);
        Assert.Equal(BattleResult.Won, (await there.FinishAsync(next.Play(BattleSamples.Newer))).Result);
    }

    /// <summary>It began on a server that still had the news in the hash and in what it kept. The one after the update finds it, and pays.</summary>
    [Fact]
    public async Task AFightFromBeforeTheNewsWereLeftOutIsPaid()
    {
        using var fighter = await _server.NewFighterAsync();
        var info = await fighter.StartAsync();
        var files = Game.Config.ConfigFiles.FromFolder(BattleSamples.Content.Value);
        Assert.Contains("news", files.Present);
        var hash = await ConfigArchiveTests.StoreAsync(_database, System.Text.Encoding.UTF8.GetString(ServerConfig.ContentOf(files)));
        Assert.NotEqual(info.ConfigHash, hash.ToString());
        await _server.DisposeAsync();
        await ExecuteAsync(_database, $"ALTER TABLE battles DISABLE TRIGGER guard_battle; UPDATE battles SET config_hash = decode('{hash}', 'hex') WHERE id = '{info.Token}'; ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle");

        await using var updated = await TestServer.StartAsync(_database, BattleSamples.Content);
        using var there = fighter.On(updated);
        Assert.Equal(hash.ToString(), (await there.Battles.GetOpenBattle()).Battle!.ConfigHash);
        Assert.Equal(BattleResult.Won, (await there.FinishAsync(info.Play())).Result);
        Assert.Equal(3, await there.HeldAsync("ma_tooth"));
    }

    [Fact]
    public async Task VersionIsTheOneThatRuns()
    {
        await using var newer = await TestServer.StartAsync(_database, BattleSamples.Newer);
        var player = await _server.NewPlayerAsync();
        using var here = _server.Connect(player.Token);
        using var there = newer.Connect(player.Token);
        var (old, now) = (await here.Player.GetConfigVersion(), await there.Player.GetConfigVersion());

        Assert.Equal((1, 2), (old.Version, now.Version));
        Assert.StartsWith(BattleSamples.Load(BattleSamples.Content).FightVersion, old.ContentHash);
        Assert.StartsWith(BattleSamples.Load(BattleSamples.Newer).FightVersion, now.ContentHash);

        // With its answer a battle can begin on this server, and with that of the other one it cannot.
        using var fighter = await _server.NewFighterAsync();
        var request = fighter.Start();
        request.ConfigHash = now.ContentHash;
        await BoxSamples.RefusedAsync(BattleErrorCodes.OtherConfig, async () => await fighter.Battles.StartBattle(request));
        Assert.Equal(BattleSamples.Purse, await fighter.GoldAsync());
        request.ConfigHash = old.ContentHash;
        Assert.Equal(old.ContentHash, (await fighter.Battles.StartBattle(request)).ConfigHash);
    }

    [Fact]
    public async Task RewardsOnce()
    {
        using var fighter = await _server.NewFighterAsync();
        using var other = await _server.NewFighterAsync();
        await using var second = await TestServer.StartAsync(_database, BattleSamples.Content);
        using var there = fighter.On(second);
        var info = await fighter.StartAsync();
        var played = info.Play();

        // Ten phones at once, each with a request id of its own, on two servers.
        var answers = await Task.WhenAll(Enumerable.Range(0, 10).Select(i => Task.Run(async () =>
        {
            try { return (await (i % 2 == 0 ? fighter : there).FinishAsync(played.Again())).Result.ToString(); }
            catch (RpcException e) { return e.Status.Detail; }
        })));

        Assert.Single(answers, "Won");
        Assert.All(answers.Where(answer => answer != "Won"), answer => Assert.Contains(answer, new[] { BattleErrorCodes.Over, ErrorCodes.TooManyRequests }));
        Assert.Equal((3, 5), (await fighter.HeldAsync("ma_tooth"), await fighter.HeldAsync("crystals_free")));
        Assert.Equal((0, 0), (await other.HeldAsync("ma_tooth"), await other.HeldAsync("crystals_free")));

        // The XP once too: 130 on a unit that had none. In the box as in the answer.
        var won = Knobs.Of(fighter.Id).Wins.First();
        Assert.Equal(new[] { 4, 6 }, won.Units.Select(unit => unit.Luck));
        Assert.Equal(info.Token, won.Token);
        Assert.Equal(played.Ticks, won.End.Tick);
        Assert.Equal("st_rats", won.Stage.Id);
        Assert.Equal(await ScalarAsync<DateTime>(_database, "SELECT started_at FROM battles WHERE id = @id", ("id", info.Token)), won.StartedAt.UtcDateTime);
        Assert.Equal(new[] { 0, 0 }, won.Falls);
        Assert.Equal(await LevelsAsync(fighter), (2, 90, 2, 90)); // level 1 takes 40 of the 130
        Assert.Equal((1, 0, 1, 0), await LevelsAsync(other));

        // A win of the past is of no use for a new battle.
        var next = await fighter.StartAsync();
        await BoxSamples.RefusedAsync(BattleErrorCodes.Over, () => fighter.FinishAsync(played.Again()));
        Assert.Equal("open", await fighter.EndAsync(next.Token));
        Assert.Equal(3, await fighter.HeldAsync("ma_tooth"));
    }

    /// <summary>The end, the goods, the XP and what others hear of it are one change.</summary>
    [Fact]
    public async Task RewardsThatFailLeaveTheBattleOpen()
    {
        using var fighter = await _server.NewFighterAsync();
        Knobs.Of(fighter.Id).ReportFails = true;
        var played = (await fighter.StartAsync()).Play();

        await Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => fighter.FinishAsync(played));
        Assert.Equal(("open", 0L), (await fighter.EndAsync(played.Token), await fighter.HeldAsync("ma_tooth")));
        Assert.Equal((1, 0, 1, 0), await LevelsAsync(fighter));

        Knobs.Of(fighter.Id).ReportFails = false;
        Assert.Equal(BattleResult.Won, (await fighter.FinishAsync(played)).Result); // the same request, as an app does it
        Assert.Equal(3, await fighter.HeldAsync("ma_tooth"));
    }

    [Fact]
    public async Task AFullBoxLosesNothing()
    {
        using var fighter = await _server.NewFighterAsync();
        Knobs.Of(fighter.Id).Drops = [Gift.Goods("ma_tooth", 4), Gift.Unit("u_three", 1), Gift.Goods("gone_since", 2)];
        await ExecuteAsync(_database, "INSERT INTO units (player_id, id, unit, tier, luck) SELECT @me, nextval('box_id'), 'u_five', 3, 1 FROM generate_series(1, 5000)", ("me", fighter.Id));

        var answer = await fighter.FinishAsync((await fighter.StartAsync()).Play());

        Assert.Equal((BattleResult.Won, true), (answer.Result, answer.Received.Lines.Any(line => line.Id == "u_three")));
        Assert.Equal(1, await ScalarAsync<long>(_database, "SELECT count(*) FROM mail WHERE player_id = @me", ("me", fighter.Id)));
        Assert.Equal(4, await fighter.HeldAsync("ma_tooth"));
        Assert.Contains(_log.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains("gone_since", StringComparison.Ordinal)); // and it kept nothing else back
    }

    /// <summary>What it fights with was fixed at the start: the numbers written out here are worked out by hand.</summary>
    [Fact]
    public async Task TheTeamIsFixedAtTheStart()
    {
        using var fighter = await _server.NewFighterAsync();
        var info = await fighter.StartAsync();

        // 15% of 60000, 20000 and 3000 at level 1, and the shield: 700, 11 and 23.
        var (ace, mate) = (info.Units[0], info.Units[1]);
        Assert.Equal((9_700, 3_011, 473), (ace.MaxHealth, ace.Attack, ace.Defense));
        Assert.Equal((2, 2), (ace.Tier, mate.Tier)); // five stars
        Assert.Equal(new[] { null, "10000 0 30000", null }, ace.Worn.Select(Show));
        Assert.Equal(new string?[3], mate.Worn.Select(Show));
        static string? Show(BattleItem? item) => item is null ? null : $"{item.StrengthBp} {item.PowerBp} {item.CooldownMs}";
        Assert.Equal((7_500, 2_400, 300), (mate.MaxHealth, mate.Attack, mate.Defense));
        Assert.Equal(new string?[] { null, "eq_shield", null }, ace.Items);
        Assert.Equal(new string?[3], mate.Items);
        Assert.Equal((fighter.Ace, "u_ace", 4, 0, 0), (ace.Id, ace.Unit, ace.Luck, ace.PlayerSlot, ace.UnitSlot));
        Assert.Equal((fighter.Mate, "u_mate", 6, 0, 1), (mate.Id, mate.Unit, mate.Luck, mate.PlayerSlot, mate.UnitSlot));

        // Grown, dressed, undressed, and the mate sold.
        await ExecuteAsync(_database, "UPDATE equipment SET worn_by = NULL, worn_slot = NULL WHERE player_id = @me", ("me", fighter.Id));
        await BattleSamples.WearAsync(_server, fighter.Items["eq_sword"], fighter.Ace, 0);
        await ExecuteAsync(_database, "UPDATE units SET level = 9 WHERE id = @ace", ("ace", fighter.Ace));
        await ExecuteAsync(_database, "DELETE FROM units WHERE id = @mate", ("mate", fighter.Mate));

        var answer = await fighter.FinishAsync(info.Play());
        Assert.Equal(BattleResult.Won, answer.Result);
        Assert.Equal((fighter.Ace, 9, 130), (Assert.Single(answer.Units).Id, answer.Units[0].Level, answer.Units[0].Xp)); // the one that is left, on top of what it is now
    }

    /// <summary>What the item does, with its level and breaks: worked out by hand from section 8.</summary>
    [Fact]
    public async Task AGrownItemIsWorthMore()
    {
        using var fighter = await _server.NewFighterAsync();
        await ExecuteAsync(_database, "UPDATE equipment SET level = 5, breaks = 2 WHERE id = @id", ("id", fighter.Items["eq_shield"]));
        await ExecuteAsync(_database, "UPDATE units SET tier = 3 WHERE id = @id", ("id", fighter.Mate));
        var info = await fighter.StartAsync();
        var expected = EquipSamples.Rules.Stars.Single(stars => stars.Stars == 5).Levels[4];
        Assert.NotEqual(10_000, expected.StrengthBp);
        var item = info.Units[0].Worn[1]!;
        Assert.Equal((expected.StrengthBp, 0, 28_200), (item.StrengthBp, item.PowerBp, item.CooldownMs)); // 6% of 30 seconds less
        Assert.Equal((2, 3), (info.Units[0].Tier, info.Units[1].Tier));
    }

    /// <summary>In the order of the team, whatever the ids are.</summary>
    [Fact]
    public async Task TheXpAnswerIsInTheOrderOfTheTeam()
    {
        using var fighter = await _server.NewFighterAsync();
        foreach (var team in new[] { new[] { fighter.Ace, fighter.Mate }, [fighter.Mate, fighter.Ace] })
        {
            var request = fighter.Start();
            request.Units = team;
            var info = await fighter.StartAsync(request);
            Assert.Equal(team, info.Units.Select(unit => unit.Id));
            var answer = await fighter.FinishAsync(info.Play());
            Assert.Equal(BattleResult.Won, answer.Result);
            Assert.Equal(team, answer.Units.Select(unit => unit.Id));
        }
    }

    [Fact]
    public async Task AutoSettingsArePartOfTheBattle()
    {
        using var fighter = await _server.NewFighterAsync();
        var request = fighter.Start();
        request.Auto = [null, new() { Modes = [1, 2, 0, 1, 2], Arts = 0, Rules = [new() { Condition = (int)Sim.AutoCondition.OwnHealthUnder, Value = 5_000, Action = (int)ActionSlot.Skill }] }];

        var info = await fighter.StartAsync(request);

        Assert.Null(info.Units[0].Auto);
        Assert.Equal(new[] { 1, 2, 0, 1, 2 }, info.Units[1].Auto!.Modes);
        Assert.Equal((0, 5_000), (info.Units[1].Auto!.Arts, info.Units[1].Auto!.Rules.Single().Value));
        Assert.Equal(BattleResult.Won, (await fighter.FinishAsync(info.Play())).Result);
    }

    /// <summary>R47: one open battle. Two phones on two servers at the same moment, many times.</summary>
    [Fact]
    public async Task OnlyOneBattleAtATime()
    {
        using var fighter = await _server.NewFighterAsync();
        using var other = await _server.NewFighterAsync();
        await using var second = await TestServer.StartAsync(_database, BattleSamples.Content);
        using var there = fighter.On(second);
        for (var round = 0; round < 5; round++)
        {
            using var together = new Barrier(2);
            var tries = await Task.WhenAll(new[] { fighter, there }.Select(phone => Task.Factory.StartNew(async () =>
            {
                together.SignalAndWait();
                try { return ((BattleInfo?)await phone.Battles.StartBattle(phone.Start()), (RpcException?)null); }
                catch (RpcException e) { return (null, e); }
            }, TaskCreationOptions.LongRunning).Unwrap()));

            var begun = Assert.Single(tries, one => one.Item1 is not null).Item1!;
            var refused = Assert.Single(tries, one => one.Item2 is not null).Item2!;
            Assert.Equal((StatusCode.FailedPrecondition, BattleErrorCodes.StillOpen), (refused.StatusCode, refused.Status.Detail));
            Assert.Equal(begun.Token.ToString(), refused.Trailers.GetValue(BattleTrailers.OpenBattle));
            Assert.Equal(BattleSamples.Purse - BattleSamples.Energy, await fighter.GoldAsync()); // one was paid
            Assert.Equal(1, await ScalarAsync<long>(_database, "SELECT count(*) FROM battles WHERE player_id = @me AND ended_at IS NULL", ("me", fighter.Id)));
            Assert.Equal(BattleSamples.Energy, await there.GiveUpAsync(begun.Token));
            Assert.Equal(BattleSamples.Purse, await fighter.GoldAsync());
        }
        await other.StartAsync(); // others are not held up
    }

    /// <summary>Playing at home until it goes well and giving up for nothing before that: the seed stays, on every way out.</summary>
    [Fact]
    public async Task GivingUpBringsNoNewSeed()
    {
        using var fighter = await _server.NewFighterAsync();
        using var other = await _server.NewFighterAsync();
        var info = await fighter.StartAsync();
        await fighter.GiveUpAsync(info.Token);
        var elsewhere = await fighter.StartAsync("st_more");
        Assert.NotEqual(info.Seed, elsewhere.Seed);
        await fighter.GiveUpAsync(elsewhere.Token);

        var again = await fighter.StartAsync();
        Assert.Equal(info.Seed, again.Seed);
        Assert.NotEqual(info.Token, again.Token);
        await BattleSamples.AgeAsync(_server, again.Token, TimeSpan.FromHours(1));
        again = await fighter.StartAsync();
        Assert.Equal(info.Seed, again.Seed);
        Assert.NotEqual(info.Seed, (await other.StartAsync()).Seed);

        await fighter.FinishAsync(again.Play());
        Assert.NotEqual(info.Seed, (await fighter.StartAsync()).Seed);
    }

    /// <summary>The server is newer and knows this content no more. It ends without a loss.</summary>
    [Fact]
    public async Task AConfigThatIsGoneCostsThePlayerNothing()
    {
        using var fighter = await _server.NewFighterAsync();
        var token = Guid.NewGuid();
        var hash = await ConfigArchiveTests.StoreAsync(_database, "of last year");
        await ExecuteAsync(_database,
            """
            INSERT INTO battles (player_id, id, stage, config_hash, seed, seed_since, paid, team, start_hash, start_request, finish_by)
            VALUES (@me, @id, 'st_rats', @hash, 1, now(), 0, '[{"Id":1,"Unit":"u_ace","Items":[]}]', 2, gen_random_uuid(), now() + interval '9 minutes')
            """, ("me", fighter.Id), ("id", token), ("hash", hash.ToArray()));

        Assert.Equal(hash.ToString(), (await fighter.Battles.GetOpenBattle()).Battle!.ConfigHash);
        var answer = await fighter.FinishAsync(new() { RequestId = Guid.NewGuid(), Token = token, Ticks = 77, Won = true });

        Assert.Equal((BattleResult.CannotCheck, 0, 0), (answer.Result, answer.CostBack, answer.Received.Lines.Length));
        Assert.Equal(BattleSamples.Purse, await fighter.GoldAsync());
        Assert.Equal("cannot_check", await fighter.EndAsync(token));
        Assert.Contains(_log.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains(token.ToString(), StringComparison.Ordinal));
        await fighter.StartAsync(); // and life goes on
    }

    /// <summary>A mistake in the sim or in the content is ours: the player gets it back, and does not have to play the same seed again.</summary>
    [Fact]
    public async Task AFaultOfOursFreesTheSeed()
    {
        using var fighter = await _server.NewFighterAsync();
        var info = await fighter.StartAsync();
        await ExecuteAsync(_database,
            "ALTER TABLE battles DISABLE TRIGGER guard_battle; UPDATE battles SET team = replace(team::text, 'u_mate', 'u_gone')::jsonb WHERE id = @id; ALTER TABLE battles ENABLE ALWAYS TRIGGER guard_battle", ("id", info.Token));

        var answer = await fighter.FinishAsync(info.Play());

        Assert.Equal((BattleResult.CannotCheck, BattleSamples.Energy), (answer.Result, answer.CostBack));
        Assert.Equal(("cannot_check", BattleSamples.Purse), (await fighter.EndAsync(info.Token), await fighter.GoldAsync()));
        Assert.Contains(_log.Lines, line => line.StartsWith("Error", StringComparison.Ordinal) && line.Contains(info.Token.ToString(), StringComparison.Ordinal));
        Assert.NotEqual(info.Seed, (await fighter.StartAsync()).Seed);
    }

    [Fact]
    public async Task ASeedIsOfOneConfig()
    {
        using var fighter = await _server.NewFighterAsync();
        await using var newer = await TestServer.StartAsync(_database, BattleSamples.Newer);
        using var there = fighter.On(newer);
        var info = await fighter.StartAsync();
        await fighter.GiveUpAsync(info.Token);
        Assert.NotEqual(info.Seed, (await there.StartAsync()).Seed);
    }

    /// <summary>A day from when the player first got it, however often it was begun again.</summary>
    [Fact]
    public async Task ASeedLivesForADay()
    {
        using var fighter = await _server.NewFighterAsync();
        var first = await fighter.Battles.StartBattle(fighter.Start());
        await fighter.GiveUpAsync(first.Token);
        await fighter.LaterAsync(TimeSpan.FromHours(23));
        var second = await fighter.Battles.StartBattle(fighter.Start());
        Assert.Equal(first.Seed, second.Seed);
        await fighter.GiveUpAsync(second.Token);
        await fighter.LaterAsync(TimeSpan.FromHours(2));
        Assert.NotEqual(first.Seed, (await fighter.StartAsync()).Seed);
    }

    /// <summary>With the energy of T-048: every answer says what moved and what there is now.</summary>
    [Fact]
    public async Task TheAnswersShowTheEnergy()
    {
        using var fighter = await _server.NewFighterAsync();
        Knobs.Of(fighter.Id).RealEnergy = true;
        using var phone = _server.Connect(fighter.Player.Token);
        var full = (await phone.Service<IDailyService>().GetDaily()).Energy.Points;

        var info = await fighter.StartAsync();
        Assert.Equal((full - BattleSamples.Energy, BattleSamples.Energy), (info.Energy!.Points, info.CostBack));
        var open = (await fighter.Battles.GetOpenBattle()).Battle!;
        Assert.Equal((BattleSamples.Energy, null), (open.CostBack, open.Energy));
        var back = await fighter.Battles.GiveUpBattle(new() { RequestId = Guid.NewGuid(), Token = info.Token });
        Assert.Equal((BattleSamples.Energy, full), (back.CostBack, back.Energy!.Points));

        var differs = (await fighter.StartAsync()).Play();
        differs.EndHash++;
        var answer = await fighter.FinishAsync(differs);
        Assert.Equal((BattleSamples.Energy, full), (answer.CostBack, answer.Energy!.Points));
    }

    private static async Task<(int, int, int, int)> LevelsAsync(Fighter fighter)
    {
        using var phone = fighter.Server.Connect(fighter.Player.Token);
        var units = (await phone.BoxAsync()).Units.ToDictionary(unit => unit.Id);
        return (units[fighter.Ace].Level, units[fighter.Ace].Xp, units[fighter.Mate].Level, units[fighter.Mate].Xp);
    }
}
