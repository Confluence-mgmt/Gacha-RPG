using Game.Contracts;
using Game.Server.Tests.Box;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Battles;

[Collection(ServerTests.Name)]
public sealed class RequestIdTests(PostgresFixture postgres)
{
    /// <summary>The connection was lost, and the app sends the same again: at once, later, and to another server.</summary>
    [Fact]
    public async Task RepeatReturnsFirstAnswer()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var server = await TestServer.StartAsync(database, BattleSamples.Content);
        await using var second = await TestServer.StartAsync(database, BattleSamples.Content);
        using var fighter = await server.NewFighterAsync();
        using var there = fighter.On(second);

        var start = fighter.Start();
        var begun = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i => await (i % 2 == 0 ? fighter : there).Battles.StartBattle(start)));
        Assert.Single(begun.Select(info => (info.Token, info.Seed)).Distinct());
        Assert.Equal(BattleSamples.Purse - BattleSamples.Energy, await fighter.GoldAsync());

        await BattleSamples.AgeAsync(server, begun[0].Token, Fighter.Played);
        var finish = begun[0].Play();
        var ended = await Task.WhenAll(Enumerable.Range(0, 6).Select(async i => await (i % 2 == 0 ? fighter : there).FinishAsync(finish)));
        Assert.All(ended, answer => Assert.Equal((BattleResult.Won, "Goods ma_tooth 3, Goods crystals 5", 2), (answer.Result, BoxSamples.Show(answer.Received), answer.Units.Length)));
        Assert.Equal((3, 5), (await fighter.HeldAsync("ma_tooth"), await fighter.HeldAsync("crystals_free")));

        // Later, with the next battle open, and when the time of the first one is long over.
        var next = await there.StartAsync();
        await BattleSamples.AgeAsync(server, next.Token, TimeSpan.FromMinutes(1));
        Assert.Equal(BoxSamples.Show(ended[0].Received), BoxSamples.Show((await there.FinishAsync(finish)).Received));
        Assert.Equal(3, await fighter.HeldAsync("ma_tooth"));

        var giveUp = new GiveUpBattleRequest { RequestId = Guid.NewGuid(), Token = next.Token };
        Assert.Equal(BattleSamples.Energy, (await fighter.Battles.GiveUpBattle(giveUp)).CostBack);
        Assert.Equal(BattleSamples.Energy, (await there.Battles.GiveUpBattle(giveUp)).CostBack);
        Assert.Equal(BattleSamples.Purse - BattleSamples.Energy, await fighter.GoldAsync());

        // The same id with another content is no repeat.
        finish.Ticks--;
        await Refusal.IsAsync(StatusCode.AlreadyExists, ErrorCodes.RequestIdReused, () => fighter.FinishAsync(finish));
    }
}
