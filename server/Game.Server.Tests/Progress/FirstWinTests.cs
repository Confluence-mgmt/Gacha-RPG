using Game.Config;
using Game.Server.Daily;
using Game.Server.Equipment;
using Game.Server.Progress;
using Game.Server.Tests.Battles;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Progress;

/// <summary>What a stage gives for the first win alone (T-267): the one that opens "Enhance equipment" brings what the first enhancement costs.</summary>
[Collection(ServerTests.Name)]
public sealed class FirstWinTests(PostgresFixture postgres)
{
    private static readonly IReadOnlyList<Game.Server.Daily.ItemAmount> Powder = [new("ma_tooth", 5), new("gold", 7)];

    [Fact]
    public void OnceAndBesideTheGoals()
    {
        var book = new StageBook([new("a", 1, null, [], [new("fast", [new("gold", 70)])], Powder), new("b", 1, null, ["a"], [])]);
        var first = book.Win(StoryState.New, "a", []).Change!;
        Assert.Equal(Powder, first.Gets);
        // The goal comes later and is paid alone; a third win gives nothing.
        var second = book.Win(first.After, "a", ["fast"]).Change!;
        Assert.Equal([new("gold", 70)], second.Gets);
        Assert.Empty(book.Win(second.After, "a", ["fast"]).Change!.Gets);
        // Both at once: one line for each thing.
        Assert.Equal([new("ma_tooth", 5), new("gold", 77)], book.Win(StoryState.New, "a", ["fast"]).Change!.Gets.OrderByDescending(line => line.Item));
        Assert.Throws<ArgumentException>(() => new StageBook([new("a", 1, null, [], [], [new("gold", 0)])]));
    }

    /// <summary>The shipped config: whatever piece he takes first, the first step is paid for, powder and gold, and the stage says so in no other place.</summary>
    [Fact]
    public void TheStageThatOpensEnhancingPaysTheFirstOne()
    {
        var config = ConfigLoader.Load(TestConfig.Shipped);
        var terms = ProgressTerms.From(config);
        var opens = terms.Unlocks!.Single(row => row.Feature == Feature.EquipmentUpgrade).Stage;
        var gets = terms.Story!.Single(stage => stage.Id == opens).First!.ToDictionary(line => line.Item, line => line.Count);
        foreach (var stars in EquipmentTerms.From(config).Rules.Stars)
            foreach (var cost in stars.Levels[1].Cost) Assert.True(gets.GetValueOrDefault(cost.Item ?? "") >= cost.Count, $"{stars.Stars} stars need {cost.Count} {cost.Item}");
        Assert.Single(terms.Story!, stage => stage.First?.Count > 0);
    }

    /// <summary>Booked by the server: the same battle ended twice, and the stage won again, give nothing more.</summary>
    [Fact]
    public async Task TheServerBooksItOnce()
    {
        var odd = ProgressServer.Odd;
        await using var server = await ProgressServer.StartAsync(await postgres.NewDatabaseAsync());
        ProgressServer.GoLive(server, odd with { Story = [odd.Story![0] with { Goals = [], First = Powder }, .. odd.Story.Skip(1)] }, energy: 7);
        var player = await server.NewPlayerAsync();
        await ExecuteAsync(server.Database, "UPDATE players SET created_at = @at WHERE id = @me", ("me", player.Id), ("at", ProgressServer.Now.AddDays(-40)));
        Knobs.Of(player.Id).Drops = [];
        using var walker = new Walker(server, player);
        await walker.ToAsync(Game.Contracts.SessionStep.FirstStages);
        await walker.WinAsync("t_a");
        Assert.Equal((7, 5), (await walker.HeldAsync("gold"), await walker.HeldAsync("ma_tooth")));
        await walker.WinAsync("t_a");
        Assert.Equal((7, 5), (await walker.HeldAsync("gold"), await walker.HeldAsync("ma_tooth")));
    }
}
