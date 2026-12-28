using Game.Contracts;
using Game.Server.Data;
using Game.Server.Wallet;
using Npgsql;

namespace Game.Server.Social;

/// <summary>The open rooms of friends, for the list of friends. The feature with rooms registers its own.</summary>
public interface IFriendRooms
{
    /// <summary>Asks the database over a connection of its own: call it while none is held.</summary>
    /// <param name="friends">Of the one who looks. They really are friends of now.</param>
    /// <returns>By the friend who is the host. Only rooms in which the one who looks could sit down.</returns>
    Task<IReadOnlyDictionary<Guid, FriendRoomInfo>> OpenAsync(Guid viewer, IReadOnlyCollection<Guid> friends, CancellationToken cancel);
}

internal sealed class NoFriendRooms : IFriendRooms
{
    public Task<IReadOnlyDictionary<Guid, FriendRoomInfo>> OpenAsync(Guid viewer, IReadOnlyCollection<Guid> friends, CancellationToken cancel) =>
        Task.FromResult<IReadOnlyDictionary<Guid, FriendRoomInfo>>(new Dictionary<Guid, FriendRoomInfo>());
}

/// <summary>For other features: what they must ask about two players, and what they tell. How to use it: README.md.</summary>
public sealed class PlayerFriends(FriendTerms terms, FriendStore store, SocialPeople people, PlayerWallet wallet, PlayerGuild guild)
{
    /// <summary>For a room that is open to friends. False also when friends are closed for one of the two by now.</summary>
    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task<bool> AreFriendsAsync(Func<string, NpgsqlCommand> command, Guid one, Guid other, CancellationToken cancel) =>
        await IsThereAsync(command, "SELECT 1 FROM friendships WHERE low = least(@one, @other) AND high = greatest(@one, @other)", one, other, cancel)
        && (await people.ReadAsync(command, [one, other], await FriendStore.NowAsync(command, cancel), cancel)).Open(one, other);

    /// <summary>
    /// The friends of this player, by the id of the entry that the phone has from GetFriends. For joining an open room of a
    /// friend with one tap: the phone sends the entry, the server finds the player. Somebody closed is not in it. The ids of the
    /// players never go to a phone.
    /// </summary>
    public async Task<IReadOnlyDictionary<Guid, Guid>> FriendsAsync(Func<string, NpgsqlCommand> command, Guid me, CancellationToken cancel)
    {
        var now = await FriendStore.NowAsync(command, cancel);
        var rows = await store.ReadAsync(command, [me], now, cancel);
        var known = await people.ReadAsync(command, [me, .. rows.FriendsOf(me)], now, cancel);
        return rows.Friends.Where(row => known.Open(me, row.Other(me))).ToDictionary(row => row.Id, row => row.Other(me));
    }

    /// <summary>
    /// Whether one of the two blocks the other, whoever it is. Then they must not come together, and the answer is the same as
    /// for a room that is not there.
    /// </summary>
    public Task<bool> IsBlockedAsync(Func<string, NpgsqlCommand> command, Guid one, Guid other, CancellationToken cancel) =>
        IsThereAsync(command, "SELECT 1 FROM friend_blocks WHERE (player_id, other_id) IN ((@one, @other), (@other, @one))", one, other, cancel);

    /// <summary>
    /// A battle with others was fought to its end. Gives the player of this change something for each person who is new, and
    /// remembers all of them for the results screen. Call it in the change of each player who took part, once.
    /// </summary>
    /// <param name="others">Those who really played, without the player. A borrowed unit is nobody.</param>
    public async Task<FirstBattleInfo> BattleOverAsync(Change change, IChangeRequest request, IReadOnlyCollection<Guid> others)
    {
        var me = change.PlayerId;
        others = others.Distinct().ToArray();
        if (others.Contains(me)) throw new ArgumentException("a player met itself", nameof(others));
        var now = await FriendStore.NowAsync(change.Command, change.Cancel);
        var known = await people.ReadAsync(change.Command, [me, .. others], now, change.Cancel);
        // Only about this player. What is closed for one of the others is not told: that one is listed and pays like anybody.
        if (known.Closed(me) != null || others.Count == 0) return new();

        var ids = new Numbers();
        var (paid, total) = await FriendStore.RewardsAsync(change);
        var met = new FirstBattles(terms.FirstBattle).After(new(ids.Of(me), paid.Select(ids.Of).ToHashSet(), total), [.. others.Select(ids.Of)]);
        await store.SaveMetAsync(change, others, [.. others.Where(other => met.After.Paid.Contains(ids.Of(other)))], met.After.Total, now);
        var balances = met.Gives.Count == 0 ? null
            : await wallet.GiveAsync(change, request, "Social.FirstBattle", [.. met.Gives.Select(gives => new Amount(gives.Item, gives.Count))]);

        var friends = (await store.ReadAsync(change.Command, [me], now, change.Cancel)).FriendsOf(me).ToHashSet();
        var rows = await store.MetAsync(change.Command, now, change.Cancel, others);
        return new()
        {
            Gives = [.. met.Gives.Select(gives => new ItemCount { Item = gives.Item, Count = gives.Count })],
            Balances = balances,
            People = [.. rows.Select(row => FriendReplies.Met(row, friends.Contains(row.Other) && known.Open(me, row.Other)))],
        };
    }

    /// <summary>
    /// The player starts the deletion of the account. Friendships, requests, the code and the place in the guild end for good,
    /// also when the player changes their mind: coming back would tell the others why somebody was gone. A guild gets its next
    /// leader at once, and closes with the last member. The page of the deletion must say so.
    /// Call it in the change that saves the deletion. Blocks stay, and so does what was paid for a first battle.
    /// </summary>
    public async Task AccountLeavesAsync(Change change)
    {
        await store.LockAsync(change, change.PlayerId);
        await store.EndAllAsync(change, await FriendStore.NowAsync(change.Command, change.Cancel));
        await store.NewCodeAsync(change);
        await guild.LeaveAsync(change);
    }

    private static async Task<bool> IsThereAsync(Func<string, NpgsqlCommand> command, string sql, Guid one, Guid other, CancellationToken cancel)
    {
        await using var read = command(sql);
        read.Parameters.AddWithValue("one", one);
        read.Parameters.AddWithValue("other", other);
        return await read.ExecuteScalarAsync(cancel) != null;
    }
}
