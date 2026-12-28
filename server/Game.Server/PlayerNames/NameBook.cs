using Game.Server.Privacy;
using Npgsql;

namespace Game.Server.PlayerNames;

/// <summary>
/// The names of players, for every answer with another player in it. The one place that says who has a name to show: somebody who chose
/// one, may still have one by age, and whose account does not leave. Nothing says which of these it is.
/// Never put a name of somebody else into an answer that a change stores: it stays there for days, also when the account is deleted. Ask
/// after the change: <see cref="EntryNames"/>.
/// </summary>
public sealed class NameBook(PlayersWho players, AccessTable access, TimeProvider clock)
{
    /// <summary>What stands in an answer for a player without a name. The app shows "Player" and the number.</summary>
    public const string None = "";

    /// <param name="command">Makes a command for the connection in use.</param>
    /// <returns>Only those who have one to show. For the others: <see cref="None"/>.</returns>
    public async Task<IReadOnlyDictionary<Guid, string>> ReadAsync(Func<string, NpgsqlCommand> command, IEnumerable<Guid> people, CancellationToken cancel)
    {
        var ids = people.ToHashSet();
        if (ids.Count == 0) return new Dictionary<Guid, string>();
        var names = await NameStore.NamesAsync(command, [.. ids], cancel);
        if (names.Count == 0) return names;
        var (who, now) = (await players.ReadAsync(command, names.Keys, cancel), clock.GetUtcNow());
        return names.Where(one => access.Ask(Feature.NameChoice, who[one.Key], now).Allows(Feature.NameChoice)).ToDictionary();
    }

    /// <summary>For the player of this account alone: also while it waits for its deletion.</summary>
    public async Task<string> OwnAsync(Func<string, NpgsqlCommand> command, Guid player, CancellationToken cancel)
    {
        if (await NameStore.FindAsync(command, player, cancel) is not { Name: { } name }) return None;
        var who = await players.ReadAsync(command, player, cancel);
        return access.Ask(Feature.NameChoice, who with { Deletion = DeletionState.None }, clock.GetUtcNow()).Allows(Feature.NameChoice) ? name : None;
    }
}
