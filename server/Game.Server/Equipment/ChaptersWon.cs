using Npgsql;

namespace Game.Server.Equipment;

/// <summary>
/// The last chapter of the story that a player has won, 0 for none. The feature that saves the story registers its own in its
/// IFeature, and that one counts instead of the stand-in below.
/// </summary>
public interface IChaptersWon
{
    /// <param name="command">Makes a command for the connection in use. @me is the player.</param>
    Task<int> ReadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel);
}

/// <summary>For a server without Progress/, which saves the story: nobody has won a chapter, so recipes that wait for one stay closed.</summary>
internal sealed class NoChaptersWon : IChaptersWon
{
    public Task<int> ReadAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => Task.FromResult(0);
}
