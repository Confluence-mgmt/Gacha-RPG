using Game.Config;
using Game.Server.Equipment;
using Game.Server.Social;
using Npgsql;

namespace Game.Server.Progress;

/// <summary>For friends: who of these has won a stage of the story. A win counts also when the stage has left the config.</summary>
internal sealed class StageWinners : IStageWinners
{
    public async Task<IReadOnlySet<Guid>> ReadAsync(Func<string, NpgsqlCommand> command, string stage, IReadOnlyCollection<Guid> players, CancellationToken cancel)
    {
        await using var read = command("SELECT player_id FROM progress_stages WHERE player_id = ANY(@winners) AND stage = @stage AND won_at IS NOT NULL");
        read.Parameters.AddWithValue("winners", players.ToArray());
        read.Parameters.AddWithValue("stage", stage);
        var winners = new HashSet<Guid>();
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) winners.Add(row.GetGuid(0));
        return winners;
    }
}

/// <summary>For recipes: how far the player is in the story. 0 also while the story is closed.</summary>
internal sealed class StoryChapters(GameConfig config, ProgressContents contents, ProgressStore store) : IChaptersWon
{
    public async Task<int> ReadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) =>
        contents.Of(config).Stages is { } stages ? stages.LastChapterWon((await store.LoadAsync(command, cancel)).State.Story) : 0;
}
