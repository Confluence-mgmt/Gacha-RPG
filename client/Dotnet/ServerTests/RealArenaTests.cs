using Game.ArenaScreens;
using Game.BattleOverlay;
using Game.Contracts;
using Game.Net;
using Game.Quests;
using Game.Server.Tests;
using Game.Server.Tests.Arena;
using Game.Server.Tests.Battles;
using Game.Sim;
using Grpc.Core;

namespace Game.Client.ServerTests;

/// <summary>What ArenaCalls only claims: the fights of the app against the real server, over a real connection.</summary>
[Collection(RealServer.Name)]
public sealed class RealArenaTests(PostgresFixture postgres)
{
    /// <summary>The app puts the fight together, plays it with taps, tells its end, and the server comes to the same one and gives the medals.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task TheServerComesToTheSameEnd(bool closedInBetween)
    {
        await using var server = await ArenaServer.StartAsync(postgres);
        using var ann = await server.NewAsync();
        var config = BattleSamples.Load(BattleSamples.Content);
        var opponent = await ann.OfferHouseAsync("soft");
        var folder = Path.Combine(Path.GetTempPath(), "game-arena-" + Guid.NewGuid().ToString("N"));
        var (open, files) = (QuestFight.Open, ArenaFights.Files);
        try
        {
            QuestFight.Open = _ => true;
            ArenaFights.Forget();
            ArenaFights.Files = new(folder, _ => { });
            ArenaFights.AppVersion = "1.2 (test)";
            var info = await ann.StartAsync(opponent);
            var ready = await ArenaFights.PrepareAsync(config, info, 0, false);
            Assert.Equal(ArenaStart.Fights, ready.How);
            var fight = Play(ready, closedInBetween ? 60 : int.MaxValue);
            if (closedInBetween)
            {
                Assert.False(fight.IsOver);
                info = (await ann.Calls.GetArenaFight()).Fight!;
                ready = await ArenaFights.PrepareAsync(config, info, 0, true);
                Assert.Equal(ArenaStart.Fights, ready.How);
                fight = Play(ready, int.MaxValue, from: 60);
            }
            Assert.True(ArenaFights.Ended(ready.Order!, fight, EndPhase.Results));
            var request = ArenaFights.End!.Request;
            Assert.NotEmpty(request.Taps);
            var reply = await ann.Calls.FinishArena(request);
            Assert.Equal(request.Won ? ArenaResult.Won : ArenaResult.Lost, reply.Result);
            Assert.True(request.Won);
            Assert.Equal(3, await ann.HeldAsync("ma_tooth"));
            await ann.Calls.FinishArena(request);
            Assert.Equal(3, await ann.HeldAsync("ma_tooth"));
            Assert.Empty(server.Faults);
        }
        finally
        {
            ArenaFights.Forget();
            (QuestFight.Open, ArenaFights.Files) = (open, files);
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }

        static BattleView.Fight Play(ArenaReady ready, int until, int from = 0)
        {
            Assert.True(ArenaFights.Open(ready));
            var fight = ready.Order!.Start(BattleSamples.Load(BattleSamples.Content));
            Assert.Equal(from, fight.State.Tick);
            using var recorder = ArenaFights.Began(ready.Order, fight)!;
            while (!fight.IsOver && fight.State.Tick < until)
            {
                if (fight.State.Tick % 30 == 5) fight.Press(new(0, 0, fight.State.Tick / 30 % 2, InputAction.Skill, BattleInput.AnyTarget));
                if (fight.State.Tick % 45 == 15) fight.Press(new(0, 0, fight.State.Tick / 45 % 2, InputAction.Arts, BattleInput.AnyTarget));
                fight.SkipMoment();
                fight.Pass(1f / SimInfo.TicksPerSecond);
                if (fight.Clock.Holds != 0) recorder.Settle(5000);
            }
            recorder.Settle(5000);
            return fight;
        }
    }

    /// <summary>A refusal of the real server brings the screen, through the client of the app.</summary>
    [Fact]
    public async Task ARefusalBringsTheScreen()
    {
        await using var server = await ArenaServer.StartAsync(postgres);
        using var ann = await server.NewAsync();
        await ann.OfferHouseAsync("soft");
        var refusal = await Assert.ThrowsAsync<RpcException>(() => ann.StartAsync(Guid.NewGuid()));
        Assert.Equal(ArenaErrorCodes.NotOffered, ServerFaults.CodeOf(refusal));
        Assert.Single(ArenaRefused.Of(refusal)!.Now.Opponents);
    }
}
