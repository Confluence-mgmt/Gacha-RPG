using Game.Server.Data;

namespace Game.Server.Social;

/// <summary>The rules count players with numbers, the database has random ids. The numbers hold for one call.</summary>
internal sealed class Numbers
{
    private readonly Dictionary<Guid, long> numbers = [];
    private long last;

    public long Of(Guid player) => numbers.TryGetValue(player, out var number) ? number : numbers[player] = Nobody();

    /// <summary>One that no player has.</summary>
    public long Nobody() => ++last;

    public Guid Player(long number) => numbers.Single(one => one.Value == number).Key;
}

/// <summary>
/// The player and one other, read under both locks, and the way from the rows to the rules and back. Whoever is closed is not
/// there for the rules: their friendships and requests are kept, but neither seen nor counted.
/// </summary>
internal sealed class FriendPair
{
    private readonly FriendRows rows;
    private readonly PeopleNow people;
    private readonly Numbers numbers = new();
    private readonly Guid me;
    private readonly Guid? other;

    /// <param name="other">Null: nobody has the code.</param>
    public FriendPair(FriendRows rows, PeopleNow people, Guid me, Guid? other)
    {
        (this.rows, this.people, this.me, this.other) = (rows, people, me, other);
        Me = State(me);
        Other = other is { } player ? State(player) : new(numbers.Nobody(), [], [], []);
    }

    public FriendState Me { get; }

    public FriendState Other { get; }

    public bool IsOpen => other is { } player && people.Open(me, player);

    /// <summary>Saves what is between the two, and only that.</summary>
    /// <param name="code">Of a new request. Null: asked after a battle.</param>
    /// <returns>The row that is new, or null.</returns>
    public async Task<Guid?> SaveAsync(Change change, FriendChange done, string? code, FriendTerms terms, DateTimeOffset now)
    {
        Guid? made = null;
        foreach (var request in done.Me.Requests.Where(IsBetween).Except(Me.Requests))
        {
            if (Row(request.From, request.To) is { } row) await FriendStore.SaveAskAsync(change, row.Id, request);
            else made = await FriendStore.AddAskAsync(change, other, code, request);
        }
        foreach (var gone in Me.Requests.Where(IsBetween).Where(request => !done.Me.Requests.Any(kept => (kept.From, kept.To) == (request.From, request.To))))
            await FriendStore.DropAskAsync(change, Row(gone.From, gone.To)!.Id);
        // From here on also for a code that nobody has, with an id that is nobody's: else the time would tell.
        var player = other ?? Guid.Empty;
        if (done.Friends)
        {
            await FriendStore.DropFriendsAsync(change, [.. Hidden(me, terms.Friends.MostFriends), .. Hidden(player, terms.Friends.MostFriends)]);
            made = await FriendStore.AddFriendAsync(change, player, now);
        }
        // Also one that is only hidden: whoever blocks or asks somebody again has not that friend any more.
        else await FriendStore.DropFriendAsync(change, me, player);

        var (was, blocks) = (Me.Blocked.Contains(Other.Player), done.Me.Blocked.Contains(Other.Player));
        if (blocks && !was)
        {
            await FriendStore.HideAsksAsync(change, player);
            made = await FriendStore.AddBlockAsync(change, player, now);
        }
        if (was && !blocks) await FriendStore.DropBlockAsync(change, player);
        return made;
    }

    /// <summary>
    /// Friends who are closed do not count for the player, or "full" would tell that somebody is only hidden. They keep their
    /// place as long as nobody needs it, so that nobody can ever have more friends than there can be.
    /// </summary>
    /// <returns>Those that have to go now.</returns>
    private IEnumerable<Guid> Hidden(Guid player, int most)
    {
        var friends = rows.Friends.Where(row => row.Low == player || row.High == player).ToArray();
        return friends.Where(row => !people.Open(row.Low, row.High)).Take(friends.Length + 1 - most).Select(row => row.Id);
    }

    private FriendState State(Guid player) => new(
        numbers.Of(player),
        [.. rows.FriendsOf(player).Where(friend => people.Open(player, friend)).Select(numbers.Of)],
        [.. rows.Asks.Where(ask => ask.From == player || ask.To == player).Select(ask => new FriendRequest(
            numbers.Of(ask.From), ask.To is { } to ? numbers.Of(to) : numbers.Nobody(), ask.At, ask.Hidden || !people.Open(ask.From, ask.To!.Value), ask.Dead, ask.Taken))],
        [.. rows.Blocks.Where(block => block.By == player).Select(block => numbers.Of(block.Other))]);

    private bool IsBetween(FriendRequest request) => (request.From, request.To) == (Me.Player, Other.Player) || (request.From, request.To) == (Other.Player, Me.Player);

    private AskRow? Row(long from, long to) => rows.Asks.FirstOrDefault(ask => ask.To is { } player && numbers.Of(ask.From) == from && numbers.Of(player) == to);
}
