using Game.Contracts;
using Game.Sim;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Arena;

/// <summary>What the judge writes into the log. An error there calls somebody of us, so only a fault of ours is one.</summary>
[Collection(ServerTests.Name)]
public sealed class ArenaJudgeTests(PostgresFixture postgres)
{
    private const int Before = SimInfo.Version + 1;
    private const string OtherStart = "start_hash = start_hash + 1", NoStart = "theirs = jsonb_set(theirs, '{0,Unit}', '\"u_gone\"')";

    /// <summary>A server with other rules makes another start of the fight, or none at all, and says why. The player gets the try back.</summary>
    [Fact]
    public async Task AnUpdateIsNoFault()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        foreach (var change in new[] { OtherStart, NoStart })
        {
            arena.Log.Lines.Clear();
            await NotCountedAsync(arena, change, Before);
            Assert.Empty(arena.Faults);
            Assert.Contains(arena.Log.Lines, line => line.StartsWith("Information", StringComparison.Ordinal) && line.Contains($"it began with version {Before} of the sim", StringComparison.Ordinal));
        }
    }

    /// <summary>With the same number it is one: somebody forgot to raise it. And a config that cannot be read has nothing to do with the rules of the fight.</summary>
    [Fact]
    public async Task AFaultStaysOne()
    {
        await using var arena = await ArenaServer.StartAsync(postgres);
        await ExecuteAsync(arena.Database,
            """
            ALTER TABLE config_contents DROP CONSTRAINT config_contents_check;
            INSERT INTO config_contents (content_hash, content) SELECT decode(repeat('00', 32), 'hex'), content FROM config_contents;
            """);
        foreach (var (change, began) in new[] { (OtherStart, SimInfo.Version), (NoStart, SimInfo.Version), ("config_hash = decode(repeat('00', 32), 'hex')", Before) })
        {
            arena.Log.Lines.Clear();
            await NotCountedAsync(arena, change, began);
            Assert.Contains(arena.Faults, line => line.Contains("is not counted", StringComparison.Ordinal));
        }
    }

    private static async Task NotCountedAsync(ArenaServer arena, string change, int began)
    {
        using var me = await arena.NewAsync();
        var before = await me.GetAsync<int>("tries");
        var played = ArenaPlay.ToTheEnd(await me.StartAsync(await me.OfferHouseAsync("soft")));
        await ExecuteAsync(arena.Database,
            $"""
            ALTER TABLE arena_fights DISABLE TRIGGER guard_arena_fight;
            UPDATE arena_fights SET {change}, sim_version = @began WHERE id = @id;
            ALTER TABLE arena_fights ENABLE ALWAYS TRIGGER guard_arena_fight;
            """, ("began", began), ("id", played.Token));
        Assert.Equal(ArenaResult.NotCounted, (await me.FinishAsync(played)).Result);
        Assert.Equal((before, 0), (await me.GetAsync<int>("tries"), await me.GetAsync<int>("season_fights")));
    }
}
