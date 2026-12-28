using Game.Contracts;
using Game.Server.Privacy;
using Npgsql;

namespace Game.Server.Social;

/// <summary>
/// Age, countries and a running deletion of players. The feature that saves them (T-062) registers its own in its IFeature, and
/// that one counts instead of the stand-in below. Read it from the database at every call and keep nothing: a player who
/// becomes younger loses friends at once.
/// </summary>
public interface IPlayersWho
{
    /// <param name="command">Makes a command for the connection in use.</param>
    /// <returns>Whoever is not in it counts as a child.</returns>
    Task<IReadOnlyDictionary<Guid, Who>> ReadAsync(Func<string, NpgsqlCommand> command, IReadOnlyCollection<Guid> players, CancellationToken cancel);
}

/// <summary>Who has won a stage of the story. From the feature that saves the story (T-058), in the same way.</summary>
public interface IStageWinners
{
    Task<IReadOnlySet<Guid>> ReadAsync(Func<string, NpgsqlCommand> command, string stage, IReadOnlyCollection<Guid> players, CancellationToken cancel);
}

/// <summary>Nothing saves an age yet, so everybody counts as a child and friends are closed.</summary>
internal sealed class NobodyKnown : IPlayersWho
{
    public Task<IReadOnlyDictionary<Guid, Who>> ReadAsync(Func<string, NpgsqlCommand> command, IReadOnlyCollection<Guid> players, CancellationToken cancel) =>
        Task.FromResult<IReadOnlyDictionary<Guid, Who>>(new Dictionary<Guid, Who>());
}

/// <summary>Nothing saves the story yet.</summary>
internal sealed class NobodyWon : IStageWinners
{
    public Task<IReadOnlySet<Guid>> ReadAsync(Func<string, NpgsqlCommand> command, string stage, IReadOnlyCollection<Guid> players, CancellationToken cancel) =>
        Task.FromResult<IReadOnlySet<Guid>>(new HashSet<Guid>());
}

/// <summary>What friends need to know about players, as it is at this moment. For one call only.</summary>
public sealed class SocialPeople(FriendTerms terms, IPlayersWho who, IStageWinners winners)
{
    private static readonly Who Unknown = new(AgeState.None, RegionState.None, DeletionState.None);

    private readonly SocialGates gates = new(terms.Gates);

    public async Task<PeopleNow> ReadAsync(Func<string, NpgsqlCommand> command, IEnumerable<Guid> players, DateTimeOffset now, CancellationToken cancel)
    {
        var ids = players.ToHashSet().ToArray();
        var rows = new Dictionary<Guid, (int Rank, DateTimeOffset? Seen, bool HadFriends, bool HadGuilds)>();
        // What was open once stays open (Progress/): with a later stage or a higher rank in the config nobody loses friends.
        await using (var read = command(
            """
            SELECT p.id, p.rank, b.seen_at, EXISTS (SELECT FROM progress_features WHERE player_id = p.id AND feature = @friends), EXISTS (SELECT FROM progress_features WHERE player_id = p.id AND feature = @guilds)
            FROM players p LEFT JOIN friend_books b ON b.player_id = p.id WHERE p.id = ANY(@players)
            """))
        {
            read.Parameters.AddWithValue("players", ids);
            read.Parameters.AddWithValue("friends", nameof(Progress.Feature.Friends));
            read.Parameters.AddWithValue("guilds", nameof(Progress.Feature.Guilds));
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) rows.Add(row.GetGuid(0), (row.GetInt32(1), row.IsDBNull(2) ? null : row.GetFieldValue<DateTimeOffset>(2), row.GetBoolean(3), row.GetBoolean(4)));
        }
        var known = await who.ReadAsync(command, ids, cancel);
        var won = await winners.ReadAsync(command, terms.Gates.FriendsStage, ids, cancel);
        return new(terms, gates, now, who is NobodyKnown, rows.ToDictionary(row => row.Key, row =>
        {
            var one = known.GetValueOrDefault(row.Key, Unknown);
            return new PersonNow(one, new(LeastAge(one.Age.Band), row.Value.Rank, won.Contains(row.Key) || row.Value.HadFriends ? new HashSet<string> { terms.Gates.FriendsStage } : []), row.Value.Seen, row.Value.HadGuilds);
        }));
    }

    /// <summary>Only the band is known. Null for a child, which counts as too young.</summary>
    private int? LeastAge(AgeBand band) => band switch
    {
        AgeBand.YoungTeen => terms.Ages.YoungTeenFrom,
        AgeBand.OldTeen => terms.Ages.OldTeenFrom,
        AgeBand.Adult => terms.Ages.AdultFrom,
        _ => null,
    };
}

/// <param name="HadGuilds">Guilds were open for this player once.</param>
public sealed record PersonNow(Who Who, GatePlayer Gate, DateTimeOffset? Seen, bool HadGuilds);

public sealed class PeopleNow(FriendTerms terms, SocialGates gates, DateTimeOffset now, bool nobodyKnown, IReadOnlyDictionary<Guid, PersonNow> people)
{
    public int Rank(Guid player) => people[player].Gate.Rank;

    public bool Online(Guid player) => people[player].Seen is { } seen && seen.AddMinutes(terms.OnlineMinutes) > now;

    /// <summary>Why this player can have no friends. Only for the player.</summary>
    public string? Closed(Guid me)
    {
        var mine = terms.Access.Ask(Feature.Friends, people[me].Who, now);
        return mine.OwnSideIsOpen
            ? gates.Friends(people[me].Gate) switch
            {
                null => null,
                GateRefusal.StageNotWon => SocialErrorCodes.StageNotWon,
                GateRefusal.TooYoung => SocialErrorCodes.TooYoung,
                var reason => throw new InvalidOperationException($"No answer for {reason}"),
            }
            : mine.Refused switch
            {
                AccessRefusal.Age => SocialErrorCodes.TooYoung,
                AccessRefusal.AccountLeaves => SocialErrorCodes.AccountLeaves,
                _ => SocialErrorCodes.FriendsClosed,
            };
    }

    /// <summary>
    /// Why this player cannot come into a guild: not found one, not join, not be invited. Only for the player. The rank is a gate
    /// for that alone: whoever is in a guild stays, also when the config asks for a higher one.
    /// </summary>
    public string? GuildClosed(Guid me) => GuildEnds(me) ?? (!people[me].HadGuilds && gates.Guild(people[me].Gate) == GateRefusal.RankTooLow ? SocialErrorCodes.RankTooLow : null);

    /// <summary>Why this player can be in no guild, also not in the one of now: age, or the account leaves.</summary>
    public string? GuildEnds(Guid me)
    {
        var mine = terms.Access.Ask(Feature.Guild, people[me].Who, now);
        return mine.OwnSideIsOpen
            ? gates.Guild(people[me].Gate) switch
            {
                null or GateRefusal.RankTooLow => null,
                GateRefusal.TooYoung => SocialErrorCodes.TooYoung,
                var reason => throw new InvalidOperationException($"No answer for {reason}"),
            }
            : mine.Refused switch
            {
                AccessRefusal.Age => SocialErrorCodes.TooYoung,
                AccessRefusal.AccountLeaves => SocialErrorCodes.AccountLeaves,
                _ => SocialErrorCodes.GuildsClosed,
            };
    }

    /// <summary>
    /// Nobody at all can be in a guild now, because something of ours is missing or switched off. Then guilds are left as they
    /// are: else every member would lose theirs.
    /// </summary>
    public bool GuildsAreOff { get; } =
        nobodyKnown || terms.Access.Ask(Feature.Guild, new(new(AgeBand.Adult), RegionState.None, DeletionState.None), now).Refused == AccessRefusal.Closed;

    /// <summary>Whether these two can be friends. The same in both directions.</summary>
    public bool Open(Guid one, Guid other) =>
        terms.Access.AskWith(Feature.Friends, people[one].Who, people[other].Who, now).Allows(Feature.Friends) && gates.Friends(people[one].Gate, people[other].Gate) == null;
}
