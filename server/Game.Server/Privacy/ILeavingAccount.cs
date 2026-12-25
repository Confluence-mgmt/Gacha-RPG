using Game.Server.Data;
using Npgsql;

namespace Game.Server.Privacy;

/// <summary>
/// For a feature that must do more than let its rows go when an account is deleted: end what is between players, hand over a
/// guild, or say what the player loses. Registered in its IFeature with AddScoped. Each part may stay empty.
/// </summary>
public interface ILeavingAccount
{
    /// <summary>For <see cref="Ends"/> of the feature that has friends.</summary>
    const string Friendships = "friendships";

    /// <summary>What this one takes care of, a fixed name.</summary>
    string Ends { get; }

    /// <summary>Adds what only this feature knows to the warning: the days of a monthly card, the leader of a guild.</summary>
    Task<Losses> LosesAsync(Func<string, NpgsqlCommand> command, Losses soFar, CancellationToken cancel) => Task.FromResult(soFar);

    /// <summary>
    /// In the change in which the player asks for the deletion. It stays also if the deletion is taken back. It can come a second
    /// time, when the player first chose to wait and then "at once".
    /// </summary>
    Task AskedAsync(Change change) => Task.CompletedTask;

    /// <summary>
    /// In the transaction that removes everything, before any row goes. No change and no wallet here: it gives nothing. An error
    /// keeps the account, and the next run tries again.
    /// </summary>
    /// <param name="command">With @me.</param>
    Task GoesAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => Task.CompletedTask;
}
