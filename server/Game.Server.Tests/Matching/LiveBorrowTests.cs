using System.Text.Json;
using Game.Contracts;
using Game.Server.Matching;
using Game.Server.Rooms;
using Game.Server.Tests.Rooms;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;
using AgeBand = Game.Server.Privacy.AgeBand;

namespace Game.Server.Tests.Matching;

/// <summary>What is saved for others to borrow, and who may have it.</summary>
[Collection(ServerTests.Name)]
public sealed class LiveBorrowTests(PostgresFixture postgres)
{
    /// <summary>It is a copy as of the raid, with no name, no number of the box and no Luck. Whatever becomes of the real unit, the copy stays as it was.</summary>
    [Fact]
    public async Task Copy()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(2);
        await LiveMatchTests.LendAsync(server, all[0]);
        var saved = await UnitAsync(server, all[0]);
        var copy = JsonSerializer.Deserialize<BattleUnit>(saved)!;
        Assert.Equal((0, 0, 0, 0), (copy.Id, copy.Luck, copy.PlayerSlot, copy.UnitSlot));
        var ownFight = all[0].Player.Fight!.Units.Single(unit => unit.UnitSlot == 0);
        Assert.Equal((ownFight.Unit, ownFight.MaxHealth, ownFight.Attack, ownFight.Defense), (copy.Unit, copy.MaxHealth, copy.Attack, copy.Defense));
        Assert.DoesNotContain(all[0].Id.ToString(), saved, StringComparison.Ordinal);

        await ExecuteAsync(server.Server.Database, "DELETE FROM equipment WHERE player_id = @me", ("me", all[0].Id));
        await ExecuteAsync(server.Server.Database, "UPDATE units SET level = level + 1 WHERE player_id = @me", ("me", all[0].Id));
        Assert.Equal(saved, await UnitAsync(server, all[0]));
        await server.AloneAsync(all[1]);
        var borrowed = all[1].Player.Fight!.Units.Single(unit => unit.PlayerSlot == all[1].Player.Fight!.Borrowed.Single().Seat);
        Assert.Equal((copy.Unit, copy.MaxHealth, copy.Attack, copy.Defense), (borrowed.Unit, borrowed.MaxHealth, borrowed.Attack, borrowed.Defense));
    }

    /// <summary>
    /// Not of a child, not of somebody who was blocked on either side, not too old, not of another config, not of one who is far
    /// stronger, and not one's own. All of it as it is today, not as it was when the unit was saved.
    /// </summary>
    [Fact]
    public async Task OnlyFromWhoeverMayAndFits()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var all = await server.SeekersAsync(2);
        var (owner, me) = (all[0], all[1]);
        await LiveMatchTests.LendAsync(server, owner);
        await LiveMatchTests.LendAsync(server, me);
        Assert.Equal([owner.Player.Tag], await BorrowedAsync());

        await server.AgeAsync(owner.Id, AgeBand.Child);
        Assert.Empty(await BorrowedAsync());
        await server.AgeAsync(owner.Id, AgeBand.Adult);
        foreach (var (one, other) in new[] { (owner, me), (me, owner) })
        {
            await LiveMatchTests.BlockAsync(server, one, other);
            Assert.Empty(await BorrowedAsync());
            await ExecuteAsync(server.Server.Database, "DELETE FROM friend_blocks WHERE player_id = @one", ("one", one.Id));
        }
        foreach (var (change, back) in new[]
        {
            ("saved_at = saved_at - interval '8 days'", "saved_at = saved_at + interval '8 days'"),
            ("config_hash = decode(repeat('00', 32), 'hex')", "config_hash = (SELECT config_hash FROM match_lenders WHERE player_id <> @me)"),
            ("power = power * 2", "power = power / 2"),
        })
        {
            await ExecuteAsync(server.Server.Database, $"UPDATE match_lenders SET {change} WHERE player_id = @me", ("me", owner.Id));
            Assert.Empty(await BorrowedAsync());
            await ExecuteAsync(server.Server.Database, $"UPDATE match_lenders SET {back} WHERE player_id = @me", ("me", owner.Id));
            Assert.Single(await BorrowedAsync());
        }

        async Task<int[]> BorrowedAsync()
        {
            await using var scope = server.Server.Services.CreateAsyncScope();
            var order = new FightOrder(Guid.NewGuid(), "r_tough", me.Id, [new(0, me.Id, me.Player.Units)]);
            var filled = await scope.ServiceProvider.GetRequiredService<IRoomGroups>().FillAsync(order, default);
            Assert.Equal(4, filled.Borrowed.Count + filled.Fighters.Sum(fighter => fighter.Units.Count));
            return [.. filled.Borrowed.Select(one => one.Tag)];
        }
    }

    /// <summary>The whole way: a unit is lent, the server starts again with other news, and somebody else goes into a fight with it.</summary>
    [Fact]
    public async Task OtherNewsTakeNobodyAway()
    {
        string database, saved;
        int owner;
        await using (var before = await MatchServer.StartAsync(postgres))
        {
            var one = (await before.SeekersAsync(1))[0];
            await LiveMatchTests.LendAsync(before, one);
            (database, saved, owner) = (before.Server.Database, await UnitAsync(before, one), one.Player.Tag);
        }
        var files = Game.Config.ConfigFiles.FromFolder(RoomServer.Content.Value);
        Assert.NotEmpty(Game.Config.ConfigLoader.Load(files).Tables.NewsItemTable.All);
        await using var after = await RoomServer.OnAsync(database, null, MatchKnobsFeature.Setting, ("Matching:RoundMs", "60000"),
            (RoomServer.Content.Name, TestConfig.Write(files.With("news", """{ "news": [] }"""))));
        var me = (await after.SeekersAsync(1))[0];
        await after.AloneAsync(me);
        var fight = me.Player.Fight!;
        Assert.Contains(owner, fight.Borrowed.Select(one => one.Tag));
        var copy = JsonSerializer.Deserialize<BattleUnit>(saved)!;
        var borrowed = fight.Units.Single(unit => unit.PlayerSlot == fight.Borrowed.Single(one => one.Tag == owner).Seat);
        Assert.Equal((copy.Unit, copy.MaxHealth, copy.Attack, copy.Defense), (borrowed.Unit, borrowed.MaxHealth, borrowed.Attack, borrowed.Defense));
    }

    /// <summary>A child can be in a room alone. Nothing of that is saved, and what was saved before is gone.</summary>
    [Fact]
    public async Task NeverOfAChild()
    {
        await using var server = await MatchServer.StartAsync(postgres);
        var one = (await server.SeekersAsync(1))[0];
        await LiveMatchTests.LendAsync(server, one);
        await server.AgeAsync(one.Id, AgeBand.Child);
        await server.UntilAsync(() => one.Player.Fight is not null);
        await one.Player.DoAsync(hub => hub.Leave(RoomPlayer.Plain));
        await server.UntilAsync(() => server.Room(one.Player) is null, 330, "the end of the first fight");
        await server.RoomAsync("r_rats", one.Player);
        await server.FightAsync(one.Player);
        await server.UntilAsync(() => LiveMatchTests.LendersAsync(server).Result == 0, what: "it is taken back");
    }

    private static Task<string> UnitAsync(RoomServer server, Seeking one) => ScalarAsync<string>(server.Server.Database, "SELECT unit::text FROM match_lenders WHERE player_id = @me", ("me", one.Id));
}
