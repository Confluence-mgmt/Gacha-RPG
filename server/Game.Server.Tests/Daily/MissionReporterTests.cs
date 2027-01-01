using Game.Contracts;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Growth;
using Game.Server.Tests.Arena;
using Game.Server.Tests.Battles;
using Game.Server.Tests.Box;
using Game.Server.Tests.Equipment;
using Game.Server.Tests.Growth;
using Game.Server.Tests.Progress;
using Game.Server.Tests.Rooms;
using Game.Server.Tests.Summon;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Daily;

/// <summary>
/// A mission that nobody reports can never be finished, and nothing else would notice. So a player does each thing that the config
/// may count, with the calls of the app, and the mission moves.
/// </summary>
[Collection(ServerTests.Name)]
public sealed class MissionReporterTests(PostgresFixture postgres)
{
    public static TheoryData<string> Kinds => [.. MissionKinds.All.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task EachKindHasAReporter(string kind) => Assert.Equal(1, await DoAsync(kind));

    /// <summary>One meaning everywhere: each unit that is drawn counts, one by one or many at once, paid or free. The one that is chosen is not drawn.</summary>
    [Fact]
    public async Task EachDrawCounts()
    {
        await using (var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), SummonContent.Setting(SummonContent.AsItIs)))
        {
            SummonContent.OpenAll(server);
            Wait(server);
            var (player, phone) = await server.PlayerAsync(400);
            using var _ = phone;
            await phone.PullAsync("std_b");
            var ten = await phone.RequestAsync("std_b", multi: true);
            var units = 1 + (await phone.PullAsync(ten)).Pulls.Length;
            await phone.PullAsync(ten);
            Assert.InRange(units, 4, 20);
            Assert.Equal(units, await CountAsync(server, player.Id, MissionKinds.Summoned));
            units += (await phone.PullAsync("gear", multi: true)).Pulls.Length;
            await phone.ChooseAsync("std_b", "ua");
            Assert.Equal(units, await CountAsync(server, player.Id, MissionKinds.Summoned));
            // Too poor for the next one: nothing happened.
            await ExecuteAsync(server.Database, "UPDATE missions SET done = 0 WHERE player_id = @me", ("me", player.Id));
            for (var crystals = await phone.CrystalsAsync(); crystals >= 6; crystals = await phone.CrystalsAsync()) await phone.PullAsync("gear");
            var before = await CountAsync(server, player.Id, MissionKinds.Summoned);
            await BoxSamples.RefusedAsync(WalletErrorCodes.NotEnough, () => phone.PullAsync("gear"));
            Assert.Equal(before, await CountAsync(server, player.Id, MissionKinds.Summoned));
        }
        await using var story = await ProgressServer.StartAsync(await postgres.NewDatabaseAsync());
        Wait(story);
        SummonContent.Knobs(story).Dice = ProgressServer.High;
        using var walker = new Walker(story, await story.NewPlayerAsync());
        await walker.ToAsync(SessionStep.FreeSummon);
        await walker.DrawAsync();
        Assert.Equal(0, await CountAsync(story, walker.Id, MissionKinds.Summoned));
        var kept = (await walker.KeepAsync()).Received.Lines.Length;
        Assert.Equal((3, 3), (kept, await CountAsync(story, walker.Id, MissionKinds.Summoned)));
    }

    /// <summary>A level, a tier, a break, a boost item: each counts one, for units and equipment. Not twice for a repeat, not when refused, not for XP without a level.</summary>
    [Fact]
    public async Task EachStepOfGrowthCounts()
    {
        await using (var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), GrowthContent.Config))
        {
            server.Services.GetRequiredService<GrowthKnobs>().Terms = GrowthContent.OddTerms;
            Wait(server);
            using var me = await Grower.NewAsync(server, ("crumb", 9), ("loaf", 1), ("odd_stone", 1), ("bun", 5), ("pebble_fire", 3), ("gold", 40));
            var unit = await me.UnitAsync("ua", new(UnitTier.Star3, 1, 0, 0, 1, new(0, 0, 0)));
            await StepAsync(0, () => me.LevelUpAsync(unit, ("crumb", 1))); // 5 of the 7 for a level
            var request = Grower.LevelUp(unit, await me.SeenAsync(unit), ("loaf", 1), ("crumb", 1));
            await StepAsync(2, async () => await me.Growth.LevelUp(request)); // 20 are two levels, of 7 and 9
            await StepAsync(0, async () => await me.Growth.LevelUp(request));
            await StepAsync(1, () => me.StepAsync(unit, TierCall.Evolve));
            await StepAsync(1, () => me.BreakAsync(unit, BreakWith.Stone));
            await StepAsync(3, () => me.BoostAsync(unit, "bun", 3));
            await StepAsync(0, () => Assert.ThrowsAnyAsync<Exception>(() => me.BreakAsync(unit, BreakWith.Stone)));

            async Task StepAsync(int more, Func<Task> step)
            {
                var before = await CountAsync(server, me.Me, MissionKinds.UnitGrown);
                await step();
                Assert.Equal(before + more, await CountAsync(server, me.Me, MissionKinds.UnitGrown));
            }
        }
        var smiths = new EquipmentServers(postgres);
        await smiths.InitializeAsync();
        try
        {
            Wait(smiths.Odd);
            using var smith = await Smith.NewAsync(smiths.Odd, Smith.Rich);
            var sword = await smith.ItemAsync("sword", 2, 1);
            await smith.DoAsync(Smith.Enhance(sword, 4));
            Assert.Equal(2, await CountAsync(smiths.Odd, smith.Me, MissionKinds.UnitGrown));
            await smith.DoAsync(Smith.Break(sword, 2));
            await smith.DoAsync(Smith.Craft("craft_sword"));
            var (one, other) = (await smith.UnitAsync(), await smith.UnitAsync());
            await smith.DoAsync(Smith.Equip(one, 0, sword));
            Assert.Equal((4, 4), (await CountAsync(smiths.Odd, smith.Me, MissionKinds.UnitGrown), await CountAsync(smiths.Odd, smith.Me, MissionKinds.ItemGrown)));
            // A piece counts when it comes out of the box, not when it goes from one unit to another or comes off.
            Assert.Equal(1, await CountAsync(smiths.Odd, smith.Me, MissionKinds.ItemWorn));
            var take = Smith.Equip(other, 0, sword);
            take.TakeFromOther = true;
            await smith.DoAsync(take);
            await smith.DoAsync(Smith.Equip(other, 0, 0));
            Assert.Equal(1, await CountAsync(smiths.Odd, smith.Me, MissionKinds.ItemWorn));
        }
        finally
        {
            await smiths.DisposeAsync();
        }
    }

    /// <returns>How far the mission for this kind has come after one of it.</returns>
    private async Task<int> DoAsync(string kind)
    {
        switch (kind)
        {
            case MissionKinds.Login or MissionKinds.StageWon or MissionKinds.BossWon:
                {
                    await using var server = await ProgressServer.StartAsync(await postgres.NewDatabaseAsync());
                    Wait(server);
                    using var walker = new Walker(server, await server.NewPlayerAsync());
                    await walker.ToAsync(SessionStep.FirstStages);
                    if (kind == MissionKinds.Login) await walker.Phone.Service<IDailyService>().ClaimLogin(new() { RequestId = Guid.NewGuid() });
                    else if (kind == MissionKinds.StageWon) await walker.WinAsync("t_a");
                    else
                    {
                        await walker.ToAsync(SessionStep.Home);
                        await walker.WinAsync("t_c");
                        await walker.WinAsync("x_giant");
                    }
                    return await CountAsync(server, walker.Id, kind);
                }
            case MissionKinds.CoopWon:
                {
                    await using var rooms = await RoomServer.StartAsync(postgres);
                    Wait(rooms.Server);
                    var players = await rooms.PlayersAsync(2);
                    await rooms.RoomAsync("r_rats", players);
                    await rooms.FightAsync(players);
                    await rooms.ToTheEndAsync(players);
                    Assert.Equal(1, await CountAsync(rooms.Server, players[1].Id, MissionKinds.BossWon)); // and it was a boss
                    return await CountAsync(rooms.Server, players[1].Id, kind);
                }
            case MissionKinds.ArenaPlayed:
                {
                    await using var arena = await ArenaServer.StartAsync(postgres);
                    Wait(arena.Server);
                    using var me = await arena.NewAsync();
                    await me.FightAsync(await me.OfferHouseAsync("hard"));
                    return await CountAsync(arena.Server, me.Id, kind);
                }
            case MissionKinds.Summoned:
                {
                    await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), SummonContent.Setting(SummonContent.AsItIs));
                    SummonContent.OpenAll(server);
                    Wait(server);
                    var (player, phone) = await server.PlayerAsync(100);
                    using var _ = phone;
                    await phone.PullAsync("std_a");
                    return await CountAsync(server, player.Id, kind);
                }
            case MissionKinds.UnitGrown:
                {
                    await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), GrowthContent.Config);
                    Wait(server);
                    using var me = await Grower.NewAsync(server, ("break_stone", 1));
                    await me.BreakAsync(await me.UnitAsync("ua", new(UnitTier.Star5, 1, 0, 0, 1, new(0, 0, 0))), BreakWith.Stone);
                    return await CountAsync(server, me.Me, kind);
                }
            case MissionKinds.ItemWorn or MissionKinds.ItemGrown:
                {
                    var smiths = new EquipmentServers(postgres);
                    await smiths.InitializeAsync();
                    try
                    {
                        Wait(smiths.Odd);
                        using var smith = await Smith.NewAsync(smiths.Odd, Smith.Rich);
                        var sword = await smith.ItemAsync("sword", 2, 1);
                        if (kind == MissionKinds.ItemGrown) await smith.DoAsync(Smith.Enhance(sword, 3));
                        else await smith.DoAsync(Smith.Equip(await smith.UnitAsync(), 0, sword));
                        return await CountAsync(smiths.Odd, smith.Me, kind);
                    }
                    finally
                    {
                        await smiths.DisposeAsync();
                    }
                }
            default: throw new InvalidOperationException($"Nobody has shown yet that a player can move \"{kind}\" on: do it here");
        }
    }

    /// <summary>One mission for each kind, and all of them wait.</summary>
    private static void Wait(TestServer server)
    {
        var knobs = server.Services.GetRequiredService<DailyKnobs>();
        knobs.Rules = (knobs.Rules ?? ServerSamples.Odd) with
        {
            LoginTracks = [new("round", true, [[new("gold", 1)]])],
            Missions = [.. MissionKinds.All.Select(kind => new Game.Server.Daily.Mission(kind, MissionPeriod.Once, kind, 1_000, [new("gold", 1)]))],
        };
    }

    private static Task<int> CountAsync(TestServer server, Guid player, string kind) =>
        ScalarAsync<int>(server.Database, "SELECT coalesce(sum(done), 0)::int FROM missions WHERE player_id = @me AND mission = @kind", ("me", player), ("kind", kind));
}
