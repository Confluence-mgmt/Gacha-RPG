using System.Diagnostics;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Data;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Hosting;
using Grpc.Core;
using MessagePack;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.Box.BoxSamples;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Box;

[Collection(ServerTests.Name)]
public sealed class BoxTests(BoxServer box, Xunit.Abstractions.ITestOutputHelper output) : IClassFixture<BoxServer>
{
    private readonly TestServer _server = box.Server;

    [Fact]
    public async Task OnlyMine()
    {
        using var mine = _server.Connect((await _server.NewPlayerAsync()).Token);
        using var theirs = _server.Connect((await _server.NewPlayerAsync()).Token);
        var (myUnit, myItem) = await OneOfEachAsync(mine);
        var (unit, item) = await OneOfEachAsync(theirs);
        var mail = (await theirs.RunAsync(new() { Mail = MailContents.Write([Gift.Unit("u4", 1)]) })).Lines[0].MailId;
        var (before, mineBefore) = (await theirs.BoxAsync(), await mine.BoxAsync());

        foreach (var (u, i, m) in new[] { (unit, item, mail), (long.MaxValue, long.MaxValue, long.MaxValue), (-1, -1, -1), (item, unit, unit) })
        {
            await NotFound(() => LockUnitAsync(mine, u, true));
            await NotFound(() => LockItemAsync(mine, i, true));
            await NotFound(() => mine.ClaimAsync(m));
            await NotFound(() => TeamAsync(mine, 1, myUnit, u));
            await NotFound(() => mine.RunAsync(new() { UseUnits = [myUnit, u] }));
            await NotFound(() => mine.RunAsync(new() { UseItems = [myItem, i] }));
            await NotFound(() => mine.RunAsync(new() { Grow = u }));
            await NotFound(() => mine.RunAsync(new() { Enhance = i }));
            await NotFound(() => mine.RunAsync(new() { Wear = [i], WornBy = myUnit }));
            await NotFound(() => mine.RunAsync(new() { Wear = [myItem], WornBy = u }));
        }
        Assert.Equivalent(before, await theirs.BoxAsync(), strict: true);
        Assert.Equivalent(mineBefore, await mine.BoxAsync(), strict: true);

        static Task NotFound(Func<Task> call) => Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, call);
    }

    [Fact]
    public async Task LockedIsSafe()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        var (unit, item) = await OneOfEachAsync(phone);
        var (other, otherItem) = await OneOfEachAsync(phone);

        await LockUnitAsync(phone, unit, true);
        await LockItemAsync(phone, item, true);
        await Safe(BoxErrorCodes.UnitLocked, BoxErrorCodes.ItemLocked);
        await LockUnitAsync(phone, unit, false);
        await LockItemAsync(phone, item, false);

        await phone.RunAsync(new() { Wear = [item], WornBy = unit });
        await Safe(BoxErrorCodes.UnitEquipped, BoxErrorCodes.ItemWorn);
        await phone.RunAsync(new() { Wear = [item] });

        await TeamAsync(phone, 3, 0, unit);
        Assert.Equal([0, unit, 0, 0], (await phone.BoxAsync()).Teams.Single().Units);
        await RefusedAsync(BoxErrorCodes.UnitInTeam, () => phone.RunAsync(new() { UseUnits = [other, unit] }));
        await TeamAsync(phone, 3);

        // Free of all that, it goes. Then it is gone, and its last state is still written down.
        await phone.RunAsync(new() { UseUnits = [other, unit], UseItems = [item, otherItem] });
        var state = await phone.BoxAsync();
        Assert.Equal((0, 0), (state.Units.Length, state.Items.Length));
        await Refusal.IsAsync(StatusCode.NotFound, ErrorCodes.NotFound, () => phone.RunAsync(new() { UseUnits = [unit] }));
        Assert.Equal("given 1, used 1", await ScalarAsync<string>(_server.Database,
            "SELECT string_agg(event || ' ' || (state ->> 'level'), ', ' ORDER BY id) FROM box_history WHERE thing_id = @id", ("id", unit)));
        Assert.Equal(0, await WrongAsync(_server));

        async Task Safe(string unitCode, string itemCode)
        {
            // With a good one before it, so that half of it would show.
            await RefusedAsync(unitCode, () => phone.RunAsync(new() { UseUnits = [other, unit] }));
            await RefusedAsync(itemCode, () => phone.RunAsync(new() { UseItems = [otherItem, item] }));
            await RefusedAsync(unitCode, () => phone.RunAsync(new() { UseUnits = [unit], Trouble = BoxTrouble.CatchesTheRefusal, Give = MailContents.Write([Gift.Goods("gold", 1)]) }));
            var now = await phone.BoxAsync();
            Assert.Equal((2, 2), (now.Units.Length, now.Items.Length));
        }
    }

    [Fact]
    public async Task UsedUpOnce()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        var (unit, item) = await OneOfEachAsync(phone);
        foreach (var twice in new BoxTestRequest[] { new() { UseUnits = [unit, unit] }, new() { UseItems = [item, item] } })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, () => phone.RunAsync(twice));

        var won = 0;
        await Task.WhenAll(Enumerable.Range(0, 12).Select(async _ =>
        {
            try
            {
                await phone.RunAsync(new() { UseUnits = [unit], UseItems = [item], Give = MailContents.Write([Gift.Goods("gold", 10)]) });
                Interlocked.Increment(ref won);
            }
            catch (RpcException e) when (e.StatusCode == StatusCode.NotFound)
            {
            }
        }));
        Assert.Equal(1, won);
        Assert.Equal(10, (await phone.Service<IWalletService>().GetWallet()).Items.Single().Count);
    }

    /// <summary>Else a unit could be paid with and still be there. The table is held, so that the box is surely still at work.</summary>
    [Fact]
    public async Task WorkThatNobodyWaitsForIsRefused()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        var (unit, _) = await OneOfEachAsync(phone);
        await using var other = new NpgsqlConnection(_server.Database);
        await other.OpenAsync();
        await using var transaction = await other.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("LOCK TABLE units", other, transaction)) await hold.ExecuteNonQueryAsync();
        var call = Refusal.IsAsync(StatusCode.Internal, ErrorCodes.Internal, () => phone.RunAsync(new() { UseUnits = [unit], Trouble = BoxTrouble.ForgetsToWait }));
        await WaitingAsync(call);
        await Task.Delay(300);
        await transaction.CommitAsync();
        await call;
        Assert.Single((await phone.BoxAsync()).Units);
    }

    /// <summary>Locked in time: it is still there. Too late: the player learns it. Never a lock on something that then goes.</summary>
    [Fact]
    public async Task LockingWhileItIsUsedUp()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        for (var round = 0; round < 12; round++)
        {
            var (unit, _) = await OneOfEachAsync(phone);
            var (locked, used) = await Both(LockUnitAsync(phone, unit, true), phone.RunAsync(new() { UseUnits = [unit] }));
            Assert.Equal((locked, !used), (!used, (await phone.BoxAsync()).Units.Any(u => u.Id == unit && u.Locked)));
            Assert.NotEqual(locked, used);
        }

        static async Task<(bool, bool)> Both(Task a, Task b)
        {
            await Task.WhenAll(a.ContinueWith(_ => { }, TaskScheduler.Default), b.ContinueWith(_ => { }, TaskScheduler.Default));
            return (a.IsCompletedSuccessfully, b.IsCompletedSuccessfully);
        }
    }

    [Fact]
    public async Task ManyKindsOfChangesAtOnceNeverBlockEachOther()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var (unit, item) = await OneOfEachAsync(phone);
        var before = await ScalarAsync<long>(_server.Database, "SELECT deadlocks FROM pg_stat_database WHERE datname = current_database()");
        await Task.WhenAll(Enumerable.Range(0, 30).Select(async i =>
        {
            Task call = (i % 6) switch
            {
                0 => LockUnitAsync(phone, unit, i % 4 == 0),
                1 => LockItemAsync(phone, item, i % 4 == 0),
                2 => TeamAsync(phone, 1, unit),
                3 => phone.RunAsync(new() { Wear = [item], WornBy = unit, Grow = unit, Enhance = item }),
                4 => phone.RunAsync(new() { Mail = MailContents.Write([Gift.Item("eq_1")]), Enhance = item, Grow = unit }),
                _ => phone.GiveAsync(Gift.Unit("u5", 1), Gift.Goods("gold", 1)),
            };
            await call;
        }));
        Assert.Equal(before, await ScalarAsync<long>(_server.Database, "SELECT deadlocks FROM pg_stat_database WHERE datname = current_database()"));
        Assert.Equal(10, (await phone.BoxAsync()).Units.Single(u => u.Id == unit).Breaks);
        Assert.Equal(0, await WrongAsync(_server));
    }

    /// <summary>What the rules of equipment work out goes in as it is, and comes back as they want it.</summary>
    [Fact]
    public async Task WornAsTheRulesSay()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var (a, itemA) = await OneOfEachAsync(phone);
        var (b, itemB) = await OneOfEachAsync(phone);
        await phone.RunAsync(new() { Wear = [itemA, itemB], WornBy = a });
        await phone.RunAsync(new() { Wear = [itemB, itemA], WornBy = a }); // both change places in one step
        Assert.Equal([(itemA, a, 1), (itemB, a, 0)], (await phone.BoxAsync()).Items.Select(i => (i.Id, i.WornBy, i.Slot)));
        await phone.RunAsync(new() { Wear = [itemB], WornBy = b });
        Assert.Equal([(itemA, a, 1), (itemB, b, 0)], (await phone.BoxAsync()).Items.Select(i => (i.Id, i.WornBy, i.Slot)));

        // Only this player's own, although others have some too.
        using var other = _server.Connect((await _server.NewPlayerAsync()).Token);
        await OneOfEachAsync(other);
        await using (var scope = _server.Services.CreateAsyncScope())
        {
            OwnedItem[] mine = [];
            await scope.ServiceProvider.GetRequiredService<ChangeHandler>().RunForJobAsync("Test.AllItems", DateOnly.FromDateTime(DateTime.UtcNow), player.Id,
                async (change, _) => (mine = [.. await scope.ServiceProvider.GetRequiredService<PlayerBox>().AllItemsAsync(change)]).Length, default);
            Assert.Equal([new(itemA, "eq_1", new(1, 0), false, new(a, 1)), new(itemB, "eq_1", new(1, 0), false, new(b, 0))], mine);
        }

        await phone.RunAsync(new() { Enhance = itemB, Grow = b });
        var state = await phone.BoxAsync();
        Assert.Equal((7, 0, b), (state.Items[1].Level, state.Items[1].Breaks, state.Items[1].WornBy));
        Assert.Equal((7, 1, 1), (state.Units[1].Level, state.Units[1].Breaks, state.Units[1].Luck));
        Assert.Equal(1, state.Units[0].Level);
        Assert.Equal(0, await WrongAsync(_server));
    }

    /// <summary>A present to everybody from a nightly job, which runs on every server. Its overflow waits in the mail like any other.</summary>
    [Fact]
    public async Task AJobGivesOnce()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await FillAsync(_server, player.Id, units: 1000);
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        for (var i = 0; i < 3; i++)
        {
            await using var scope = _server.Services.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<ChangeHandler>().RunForJobAsync("Test.Present", today, player.Id, (change, request) =>
                scope.ServiceProvider.GetRequiredService<PlayerBox>().GiveAsync(change, request, "Test.Present", [Gift.Unit("u5", 1), Gift.Item("eq_1")]), default);
        }
        var state = await phone.BoxAsync();
        Assert.Equal((1, 1), (state.Items.Length, state.MailWaiting));
        Assert.Equal("Test.Present", (await phone.MailAsync()).Single().Reason);
    }

    /// <summary>Numbers that all differ, so that none can be left out or land in the place of another.</summary>
    [Fact]
    public async Task EveryNumberIsSavedAndReadBack()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var (unit, item) = await OneOfEachAsync(phone);
        var (other, otherItem) = await OneOfEachAsync(phone);
        var state = new GrowthState(UnitTier.Awakened, 81, 72, 5, 64, new(501, 302, 203));
        var fresh = new GrowthState(UnitTier.Star4, 1, 0, 0, 1, new(0, 0, 0));
        await ChangeAsync(_server, player.Id, async (box, change, request) =>
        {
            await box.SaveAsync(change, request, "Test", unit, state);
            await box.SaveAsync(change, request, "Test", item, new ItemState(9, 8));
            await box.WearAsync(change, new([new(item, null, new(other, 2))]));
        });
        await LockUnitAsync(phone, unit, true);
        await LockItemAsync(phone, item, true);
        await TeamAsync(phone, 1, other);

        // Both ways round: whoever asks for "this one and its duplicate" must not get them the other way.
        BoxUnit[] units = [new(unit, "u4", state, Locked: true), new(other, "u4", fresh, Equipped: true, InTeam: true)];
        OwnedItem[] items = [new(item, "eq_1", new(9, 8), true, new(other, 2)), new(otherItem, "eq_1", new(1, 0))];
        await ChangeAsync(_server, player.Id, async (box, change, _) =>
        {
            Assert.Equal(units, await box.UnitsAsync(change, [unit, other]));
            Assert.Equal(units.Reverse(), await box.UnitsAsync(change, [other, unit]));
            Assert.Equal(items, await box.ItemsAsync(change, [item, otherItem]));
            Assert.Equal(items.Reverse(), await box.ItemsAsync(change, [otherItem, item]));
        });

        var now = await phone.BoxAsync();
        var (unitInfo, itemInfo) = (now.Units.Single(u => u.Id == unit), now.Items.Single(i => i.Id == item));
        Assert.Equivalent(new UnitInfo { Id = unit, Unit = "u4", Tier = 3, Level = 81, Xp = 72, Breaks = 5, Luck = 64, BoostHp = 501, BoostAtk = 302, BoostDef = 203, Locked = true }, unitInfo, strict: true);
        Assert.Equivalent(new ItemInfo { Id = item, Item = "eq_1", Level = 9, Breaks = 8, Locked = true, WornBy = other, Slot = 2 }, itemInfo, strict: true);
        Assert.Equal("3 81 72 5 64 501 302 203", await ScalarAsync<string>(_server.Database,
            """
            SELECT concat_ws(' ', state -> 'tier', state -> 'level', state -> 'xp', state -> 'breaks', state -> 'luck', state -> 'boost_hp', state -> 'boost_atk', state -> 'boost_def')
            FROM box_history WHERE thing_id = @id AND event = 'changed'
            """, ("id", unit)));
    }

    /// <summary>Straight on PlayerBox, without the reading before it: no call may reach another player, and a caught refusal still ends the change.</summary>
    [Fact]
    public async Task ACaughtRefusalStillUndoesEverything()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        using var other = _server.Connect((await _server.NewPlayerAsync()).Token);
        var (unit, item) = await OneOfEachAsync(other);
        var before = await other.BoxAsync();
        foreach (var work in new Func<PlayerBox, Change, IChangeRequest, Task>[]
        {
            (box, change, request) => box.SaveAsync(change, request, "Test", unit, new GrowthState(UnitTier.Star4, 2, 0, 0, 0, new(0, 0, 0))),
            (box, change, request) => box.SaveAsync(change, request, "Test", item, new ItemState(2, 0)),
            (box, change, _) => box.WearAsync(change, new([new(item, null, null)])),
            (box, change, request) => box.UseUpAsync(change, request, "Test", [Thing.Unit(unit)]),
        })
        {
            var refusal = await Assert.ThrowsAsync<RefusedException>(() => ChangeAsync(_server, player.Id, async (box, change, request) =>
            {
                await box.GiveAsync(change, request, "Test", [Gift.Unit("u4", 1)]);
                await Assert.ThrowsAsync<RefusedException>(() => work(box, change, request));
            }));
            Assert.Equal(ErrorCodes.NotFound, refusal.Message);
        }
        Assert.Equivalent(before, await other.BoxAsync(), strict: true);
        Assert.Empty((await phone.BoxAsync()).Units);
    }

    [Fact]
    public async Task TooManyToUseUp()
    {
        var player = (await _server.NewPlayerAsync()).Id;
        var refusal = await Assert.ThrowsAsync<RefusedException>(() => ChangeAsync(_server, player, (box, change, request) =>
            box.UseUpAsync(change, request, "Test", [.. Enumerable.Range(1, 1001).Select(id => Thing.Unit(-id))])));
        Assert.Equal(ErrorCodes.BadRequest, refusal.Message);
    }

    [Fact]
    public async Task ATakenSlotIsRefused()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        var (unit, item) = await OneOfEachAsync(phone);
        var (_, second) = await OneOfEachAsync(phone);
        await phone.RunAsync(new() { Wear = [item], WornBy = unit });
        await RefusedAsync(BoxErrorCodes.SlotTaken, () => phone.RunAsync(new() { Wear = [second], WornBy = unit }));
        // Two into one slot in the same list.
        var refusal = await Assert.ThrowsAsync<RefusedException>(() => ChangeAsync(_server, player.Id, (box, change, _) =>
            box.WearAsync(change, new([new(item, new(unit, 0), new(unit, 1)), new(second, null, new(unit, 1))]))));
        Assert.Equal(BoxErrorCodes.SlotTaken, refusal.Message);
        Assert.Equal([(item, unit, 0), (second, 0, 0)], (await phone.BoxAsync()).Items.Select(i => (i.Id, i.WornBy, i.Slot)));

        // As the rules say it: the old one off, the new one on.
        await ChangeAsync(_server, player.Id, (box, change, _) => box.WearAsync(change, new([new(item, new(unit, 0), null), new(second, null, new(unit, 0))])));
        Assert.Equal([(item, 0, 0), (second, unit, 0)], (await phone.BoxAsync()).Items.Select(i => (i.Id, i.WornBy, i.Slot)));
    }

    /// <summary>
    /// Somebody writes without the player's lock, by hand or by a mistake, between our reading and our writing. The row is held
    /// until we wait for it, so it is surely between.
    /// </summary>
    [Theory]
    [InlineData("UPDATE units SET locked = true WHERE id = @unit")]
    [InlineData("UPDATE equipment SET locked = true WHERE id = @item")]
    [InlineData("UPDATE equipment SET worn_by = @other, worn_slot = 0 WHERE id = @item")]
    [InlineData("UPDATE mail SET claimed_at = now(), claimed_request = gen_random_uuid() WHERE id = @mail")]
    public async Task ChangedBehindOurBack(string sql)
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        var (unit, item) = await OneOfEachAsync(phone);
        var (other, _) = await OneOfEachAsync(phone);
        var mail = (await phone.RunAsync(new() { Mail = MailContents.Write([Gift.Unit("u4", 1)]) })).Lines[0].MailId;

        await using var hand = new NpgsqlConnection(_server.Database);
        await hand.OpenAsync();
        await using var transaction = await hand.BeginTransactionAsync();
        await using (var write = new NpgsqlCommand(sql, hand, transaction))
        {
            foreach (var (name, id) in new[] { ("unit", unit), ("item", item), ("other", other), ("mail", mail) })
                if (sql.Contains("@" + name, StringComparison.Ordinal)) write.Parameters.AddWithValue(name, id);
            Assert.Equal(1, await write.ExecuteNonQueryAsync());
        }
        var call = Assert.ThrowsAsync<RpcException>(() =>
            sql.Contains("mail", StringComparison.Ordinal) ? phone.ClaimAsync(mail) : phone.RunAsync(new() { UseUnits = [unit], UseItems = [item] }));
        await WaitingAsync(call);
        await transaction.CommitAsync();
        await call;
        var now = await phone.BoxAsync();
        Assert.Equal((2, 2), (now.Units.Length, now.Items.Length));
    }

    /// <summary>A unit that comes and joins a team while we read is in both or in neither.</summary>
    [Fact]
    public async Task TheBoxIsReadAsOfOneMoment()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await using var hand = new NpgsqlConnection(_server.Database);
        await hand.OpenAsync();
        await using var transaction = await hand.BeginTransactionAsync();
        await using (var hold = new NpgsqlCommand("LOCK TABLE players", hand, transaction)) await hold.ExecuteNonQueryAsync();
        var call = phone.BoxAsync(); // has read the units, and waits for the last of its reads
        await WaitingAsync(call);
        await using (var add = new NpgsqlCommand(
            "INSERT INTO mail (player_id, id, contents, reason, request_id) VALUES (@me, nextval('box_id'), '[]', 'x', gen_random_uuid()); UPDATE players SET unit_places_bought = 5 WHERE id = @me",
            hand, transaction))
        {
            add.Parameters.AddWithValue("me", player.Id);
            await add.ExecuteNonQueryAsync();
        }
        await transaction.CommitAsync();
        var seen = await call;
        Assert.Equal((0, 1000), (seen.MailWaiting, seen.UnitPlaces));
        Assert.Equal((1, 1005), ((await phone.BoxAsync()).MailWaiting, (await phone.BoxAsync()).UnitPlaces));
    }

    /// <summary>What the database itself refuses, whoever asks.</summary>
    [Fact]
    public async Task TheTablesGuardThemselves()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        using var stranger = _server.Connect((await _server.NewPlayerAsync()).Token);
        var (worn, item) = await OneOfEachAsync(phone);
        var (inTeam, second) = await OneOfEachAsync(phone);
        var (theirs, _) = await OneOfEachAsync(stranger);
        await phone.RunAsync(new() { Wear = [item], WornBy = worn });
        await TeamAsync(phone, 1, inTeam);

        await Refuses(PostgresErrorCodes.ForeignKeyViolation, "DELETE FROM units WHERE id = @id", worn);
        await Refuses(PostgresErrorCodes.ForeignKeyViolation, "DELETE FROM units WHERE id = @id", inTeam);
        await Refuses(PostgresErrorCodes.ForeignKeyViolation, $"UPDATE equipment SET worn_by = {theirs}, worn_slot = 1 WHERE id = @id", second);
        await Refuses(PostgresErrorCodes.ForeignKeyViolation, $"UPDATE teams SET unit_id = {theirs} WHERE unit_id = @id", inTeam);
        await Refuses(PostgresErrorCodes.UniqueViolation, $"UPDATE equipment SET worn_by = {worn}, worn_slot = 0 WHERE id = @id", second);
        foreach (var (what, id) in new[] { ("given", worn), ("used", -1) })
            await Refuses(PostgresErrorCodes.UniqueViolation,
                $"INSERT INTO box_history (player_id, event, thing_id, kind, state, reason, request_id) SELECT '{player.Id}', '{what}', @id, 'u4', '{{}}', 'x', gen_random_uuid() FROM generate_series(1, 2)", id);

        async Task Refuses(string state, string sql, long id) =>
            Assert.Equal(state, (await Assert.ThrowsAsync<PostgresException>(() => ExecuteAsync(_server.Database, sql, ("id", id)))).SqlState);
    }

    [Fact]
    public async Task HistoryIsOnlyAddedTo()
    {
        foreach (var sql in new[] { "UPDATE box_history SET kind = 'x'", "DELETE FROM box_history", "TRUNCATE box_history" })
            foreach (var mode in new[] { "origin", "replica" }) // in replica mode ordinary triggers sleep
                Assert.Equal(PostgresErrorCodes.RestrictViolation, (await Assert.ThrowsAsync<PostgresException>(() =>
                    ExecuteAsync(_server.Database, $"SET session_replication_role = {mode}; {sql}"))).SqlState);
    }

    [Fact]
    public async Task Teams()
    {
        using var phone = _server.Connect((await _server.NewPlayerAsync()).Token);
        var units = (await phone.GiveAsync(Gift.Unit("u4", 1), Gift.Unit("u5", 1), Gift.Unit("ua", 1), Gift.Unit("ub", 1), Gift.Unit("u4", 1))).Lines.Select(l => l.Unit!.Id).ToArray();

        await TeamAsync(phone, 1, units[0], units[1], units[2], units[3]);
        await TeamAsync(phone, 10, units[1], 0, units[4]);
        await TeamAsync(phone, 1, units[3], units[0]); // the whole team, so nobody of the old one is left
        Assert.Equal(["1: 3 0 - -", "10: 1 - 4 -"], (await phone.BoxAsync()).Teams.Select(t =>
            $"{t.Number}: {string.Join(' ', t.Units.Select(id => id == 0 ? "-" : Array.IndexOf(units, id).ToString()))}"));

        await RefusedAsync(BoxErrorCodes.TeamSameUnit, () => TeamAsync(phone, 1, units[0], units[4])); // two copies
        foreach (var (number, team) in new (int, long[]?)[] { (1, [units[0], units[0], 0, 0]), (0, [0, 0, 0, 0]), (11, [0, 0, 0, 0]), (65537, [0, 0, 0, 0]), (1, []), (1, [0, 0, 0, 0, 0]), (1, null) })
            await Refusal.IsAsync(StatusCode.InvalidArgument, ErrorCodes.BadRequest, async () =>
                await phone.Service<IBoxService>().SaveTeam(new() { RequestId = Guid.NewGuid(), Number = number, Units = team! }));
        Assert.Equal(2, (await phone.BoxAsync()).Teams.Length);

        // The same number of another player is another team.
        using var other = _server.Connect((await _server.NewPlayerAsync()).Token);
        var (theirs, _) = await OneOfEachAsync(other);
        await TeamAsync(other, 1, theirs);
        await TeamAsync(phone, 1);
        await TeamAsync(phone, 1, units[2]);
        Assert.Equal([theirs, 0, 0, 0], (await other.BoxAsync()).Teams.Single().Units);
    }

    /// <summary>
    /// The goal is 100 ms. This machine may be busy, so what can go wrong is counted: how often the database is asked, however
    /// full the box is, and how much is sent. The time is printed, and only a very long one is a failure.
    /// </summary>
    [Fact]
    public async Task FullBoxIsFast()
    {
        var player = await _server.NewPlayerAsync();
        using var phone = _server.Connect(player.Token);
        await phone.BoxAsync();
        var empty = await CountAsync(() => phone.BoxAsync());

        // In small lists, because a request may have 64 KB.
        foreach (var units in Enumerable.Range(0, 996).Chunk(200)) await phone.GiveAsync([.. units.Select(i => Gift.Unit("u4", i % 5))]);
        var first = await phone.GiveAsync(Gift.Unit("u5", 1), Gift.Unit("ua", 1), Gift.Unit("ub", 1), Gift.Unit("u4", 1));
        await phone.GiveAsync(Gift.Item("eq_1", 1000));
        await phone.GiveAsync(Gift.Item("eq_1", 1000));
        for (var team = 1; team <= 10; team++) await TeamAsync(phone, team, [.. first.Lines.Select(l => l.Unit!.Id)]);

        GetBoxReply full = null!;
        var queries = await CountAsync(async () => full = await phone.BoxAsync());
        Assert.Equal((1000, 1000, 10, 50), (full.Units.Length, full.Items.Length, full.Teams.Length, full.MailWaiting));
        Assert.Equal(empty, queries);
        Assert.InRange(queries, 1, 5);
        var bytes = MessagePackSerializer.Serialize(full).Length;
        Assert.InRange(bytes, 10_000, 80_000);

        var times = new List<double>();
        for (var i = 0; i < 20; i++)
        {
            var start = Stopwatch.GetTimestamp();
            await phone.Player.GetState();
            await phone.BoxAsync();
            times.Add(Stopwatch.GetElapsedTime(start).TotalMilliseconds);
        }
        output.WriteLine($"GetState and GetBox, 1,000 units and 1,000 items: fastest {times.Min():F1} ms, middle {times.Order().ElementAt(10):F1} ms, {queries} queries, {bytes} bytes");
        Assert.True(times.Min() < 1000, $"the fastest of 20 took {times.Min()} ms");

        // The commands that Npgsql itself reports, a batch once. Only those of this server's database.
        async Task<int> CountAsync(Func<Task> call)
        {
            var name = await ScalarAsync<string>(_server.Database, "SELECT current_database()");
            var count = 0;
            using var listener = new ActivityListener
            {
                ShouldListenTo = source => source.Name == "Npgsql",
                Sample = (ref ActivityCreationOptions<ActivityContext> _) => ActivitySamplingResult.AllData,
                ActivityStopped = activity =>
                {
                    if (activity.TagObjects.Any(tag => Equals(tag.Value, name) || (tag.Value is string text && text.StartsWith(name + "|", StringComparison.Ordinal)))) Interlocked.Increment(ref count);
                },
            };
            ActivitySource.AddActivityListener(listener);
            await call();
            return count;
        }
    }

    /// <summary>Until the call waits for a lock that somebody holds.</summary>
    private async Task WaitingAsync(Task call)
    {
        while (!call.IsCompleted && await ScalarAsync<long>(_server.Database, "SELECT count(*) FROM pg_locks WHERE NOT granted") == 0) await Task.Delay(20);
        Assert.False(call.IsCompleted, "it did not have to wait, so this test proves nothing");
    }

    private static async Task<(long Unit, long Item)> OneOfEachAsync(TestClient phone)
    {
        var got = await phone.GiveAsync(Gift.Unit("u4", 1), Gift.Item("eq_1"));
        return (got.Lines[0].Unit!.Id, got.Lines[1].Item!.Id);
    }

    private static async Task LockUnitAsync(TestClient phone, long unit, bool locked) =>
        Assert.Equal(locked, (await phone.Service<IBoxService>().LockUnit(new() { RequestId = Guid.NewGuid(), UnitId = unit, Locked = locked })).Locked);

    private static async Task LockItemAsync(TestClient phone, long item, bool locked) =>
        Assert.Equal(locked, (await phone.Service<IBoxService>().LockItem(new() { RequestId = Guid.NewGuid(), ItemId = item, Locked = locked })).Locked);

    private static async Task TeamAsync(TestClient phone, int number, params long[] units) =>
        await phone.Service<IBoxService>().SaveTeam(new() { RequestId = Guid.NewGuid(), Number = number, Units = [.. units, .. new long[4 - units.Length]] });
}
