using Game.Config;
using Game.Contracts;
using Game.Server.Box;
using Game.Server.Growth;
using Game.Server.Progress;
using Game.Server.Tests.Box;
using Game.Server.Tests.Daily;
using Grpc.Core;
using static Game.Server.Tests.PostgresFixture;
using static Game.Server.Tests.Progress.ProgressSamples;
using Feature = Game.Server.Progress.Feature;
using Unlock = Game.Contracts.Unlock;

namespace Game.Server.Tests.Progress;

/// <summary>A feature that is in the config and not in the game.</summary>
[Collection(ServerTests.Name)]
public sealed class UnlockTests(PostgresFixture postgres)
{
    /// <summary>T-143, done when 4, with the config of the launch: the row says why, the server refuses the step with a code, and the app never hears of it.</summary>
    [Fact]
    public async Task AscensionIsClosed()
    {
        var row = ConfigLoader.Load(TestConfig.Shipped).Story!.Unlocks.Single(one => one.Feature == UnlockFeature.Ascension);
        Assert.False(string.IsNullOrWhiteSpace(row.Closed));

        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), DailyServer.AnyTime, Wiring.RealSeamsFeature.Setting);
        using var walker = new Walker(server, await server.NewPlayerAsync());
        // All that the step needs, and even more than its row asks for.
        var unit = (await walker.Phone.GiveAsync(Gift.Unit("u01", 1), Gift.Goods("raid_core", 1_000), Gift.Goods("gold", 10_000_000))).Lines[0].Unit!.Id;
        await BoxSamples.ChangeAsync(server, walker.Id, (box, change, request) => box.SaveAsync(change, request, "Test", unit, new GrowthState(UnitTier.Awakened, 90, 0, 5, 1, new(0, 0, 0))));
        await ExecuteAsync(server.Database, "INSERT INTO progress_features (player_id, feature) VALUES (@me, 'Ascension')", ("me", walker.Id));
        var growth = walker.Phone.Service<IGrowthService>();
        var now = await growth.GetGrowth(new() { UnitId = unit });
        Assert.Null(now.NextTier);
        var look = await growth.GetAscendPreview(new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = now.Seen });
        Assert.Equal(GrowthErrorCodes.LastTier, look.Refused);
        await Refusal.IsAsync(StatusCode.FailedPrecondition, GrowthErrorCodes.LastTier, () => growth.Ascend(new() { RequestId = Guid.NewGuid(), UnitId = unit, Seen = now.Seen }).ResponseAsync);
        Assert.Equal((short)3, await ScalarAsync<short>(server.Database, "SELECT tier FROM units WHERE id = @id", ("id", unit)));

        var opened = await walker.OpenAsync();
        Assert.DoesNotContain(Unlock.Ascension, opened.Opened);
        var shown = (await walker.LookAsync()).Unlocks;
        Assert.Equal(Enum.GetValues<Unlock>().Where(what => what != Unlock.Ascension).Order(), shown.Select(one => one.What).Order());
    }

    /// <summary>No facts and nothing that was written down opens a closed row. Without the reason it is the row that it was.</summary>
    [Theory]
    [InlineData(Feature.Ascension)]
    [InlineData(Feature.Shop)]
    public void ClosedBeatsEverything(Feature feature)
    {
        var facts = new PlayerFacts(99, true, true);
        var stages = new StageBook(SpecStages);
        UnlockRow[] rows = [.. SpecUnlocks.Select(row => row.Feature == feature ? row with { Closed = "not at the launch" } : row)];
        var state = ProgressState.New with { Story = StoryState.New with { Won = [.. Enumerable.Range(0, 30).Select(Normal)] } };
        Assert.Null(new UnlockBook(SpecUnlocks, stages).Check(state, facts, feature));
        Assert.Equal(ProgressRefusal.FeatureLocked, new UnlockBook(rows, stages).Check(state, facts, feature));
        var saved = state with { Features = [feature] };
        Assert.Equal(ProgressRefusal.FeatureLocked, new UnlockBook(rows, stages).Check(saved, facts, feature));
        var settled = Book(unlocks: rows).Settle(state, facts);
        Assert.Equal(Enum.GetValues<Feature>().Where(one => one != feature), settled.Opened.Order());
        // What was open is not forgotten: the day the reason goes, it is open without a new message.
        Assert.Contains(feature, Book(unlocks: rows).Settle(saved, facts).After.Features);
        Assert.Null(new UnlockBook(SpecUnlocks, stages).Check(saved, new(1), feature));
    }
}
