using Game.Config;
using Game.Server.Data;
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

/// <summary>
/// Ruling R57: a free battle counts in full only as the first win of its stage. The one place where that is decided, for the XP of the
/// rank and for the currency of events, so that both always say the same.
/// </summary>
internal static class WonBefore
{
    /// <summary>
    /// Whether the player of this change had won the stage before this change. Ask when the fight is won and not when it begins: of two
    /// fights that began before the first win only one is it. It makes no difference whether <see cref="StageWins"/> has written this
    /// win down already: that has the time at which this change began, <c>now()</c>, and no other win has it. Not "earlier than": a
    /// change that began later may have had the lock first.
    /// </summary>
    /// <returns>Always false for a stage whose wins nobody writes down: <see cref="StageWins"/> does it for the story and the daily ones. No other is ever free.</returns>
    public static async Task<bool> AskAsync(Change change, string stage)
    {
        await using var read = change.Command("SELECT EXISTS (SELECT FROM progress_stages WHERE player_id = @me AND stage = @stage AND won_at <> now())");
        read.Parameters.AddWithValue("stage", stage);
        return await read.ExecuteScalarAsync(change.Cancel) is true;
    }
}

/// <summary>For recipes: how far the player is in the story. 0 also while the story is closed.</summary>
internal sealed class StoryChapters(GameConfig config, ProgressContents contents, ProgressStore store) : IChaptersWon
{
    public async Task<int> ReadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) =>
        contents.Of(config).Stages is { } stages ? stages.LastChapterWon((await store.LoadAsync(command, cancel)).State.Story) : 0;
}
