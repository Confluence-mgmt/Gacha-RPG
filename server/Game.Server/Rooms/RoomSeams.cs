using Npgsql;

namespace Game.Server.Rooms;

/// <summary>
/// Rooms for a guild. The guilds (T-056) register their own, and that one counts instead of the one below. The room asks when
/// somebody wants to sit down, and tells a player who may not no more than for a code that nobody has.
/// </summary>
public interface IGuildRooms
{
    /// <summary>False: nobody can open one.</summary>
    bool AreOpen { get; }

    /// <summary>Whether this player may sit down in a room that this host opened for the guild: both are in the same one now.</summary>
    /// <param name="command">Makes a command for the connection in use.</param>
    Task<bool> MayMeetAsync(Func<string, NpgsqlCommand> command, Guid host, Guid guest, CancellationToken cancel);
}

internal sealed class NoGuildRooms : IGuildRooms
{
    public bool AreOpen => false;

    public Task<bool> MayMeetAsync(Func<string, NpgsqlCommand> command, Guid host, Guid guest, CancellationToken cancel) => Task.FromResult(false);
}
