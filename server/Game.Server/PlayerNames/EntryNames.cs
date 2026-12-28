using Game.Contracts;
using Npgsql;

namespace Game.Server.PlayerNames;

/// <summary>
/// Names for answers that a change has stored. The stored bytes have none: they stay for days, and nobody would take a name out of them
/// when that account is deleted or support takes it away. So it comes in afterwards, for a repeat too, from what the entry leads to now.
/// Each question sees only entries of the player who asks.
/// </summary>
public sealed class EntryNames(NpgsqlDataSource database, NameBook names)
{
    private const string Friends = "SELECT id, CASE WHEN low = @me THEN high ELSE low END FROM friendships WHERE id = ANY(@ids) AND @me IN (low, high)";
    private const string Blocks = "SELECT id, other_id FROM friend_blocks WHERE id = ANY(@ids) AND player_id = @me";
    private const string Met = "SELECT id, other_id FROM friend_met WHERE id = ANY(@ids) AND player_id = @me";
    // Asked or invited by code there is no name, as there is no number: it would tell that the code belongs to somebody.
    private const string Asked = "SELECT id, to_id FROM friend_requests WHERE id = ANY(@ids) AND from_id = @me AND code IS NULL";
    private const string Invited = "SELECT id, to_id FROM guild_invites WHERE id = ANY(@ids) AND by_id = @me AND code IS NULL";

    public async Task<AskFriendReply> AddAsync(Guid me, AskFriendReply reply, CancellationToken cancel)
    {
        if (reply.Friend is { } friend) await AddAsync(me, friend, cancel);
        if (reply.Sent is { Tag: not 0 } sent) sent.Name = await OfAsync(me, Asked, sent.Id, cancel);
        return reply;
    }

    public async Task<FriendInfo> AddAsync(Guid me, FriendInfo friend, CancellationToken cancel)
    {
        friend.Name = await OfAsync(me, Friends, friend.Id, cancel);
        return friend;
    }

    public async Task<BlockedInfo> AddAsync(Guid me, BlockedInfo blocked, CancellationToken cancel)
    {
        blocked.Name = await OfAsync(me, Blocks, blocked.Id, cancel);
        return blocked;
    }

    public async Task<InviteToGuildReply> AddAsync(Guid me, InviteToGuildReply reply, CancellationToken cancel)
    {
        if (reply.Invited is { Tag: not 0 } invited) invited.Name = await OfAsync(me, Invited, invited.Id, cancel);
        return reply;
    }

    public async Task<RoomReward?> AddAsync(Guid me, RoomReward? reward, CancellationToken cancel)
    {
        if (reward?.First is not { People: { Length: > 0 } people }) return reward;
        var found = await ReadAsync(me, Met, [.. people.Select(one => one.Id)], cancel);
        foreach (var one in people) one.Name = found.GetValueOrDefault(one.Id, NameBook.None);
        return reward;
    }

    private async Task<string> OfAsync(Guid me, string sql, Guid id, CancellationToken cancel) => (await ReadAsync(me, sql, [id], cancel)).GetValueOrDefault(id, NameBook.None);

    /// <returns>By the id of the entry. Only those with a name.</returns>
    private async Task<Dictionary<Guid, string>> ReadAsync(Guid me, string sql, Guid[] ids, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        NpgsqlCommand Command(string text) => new(text, connection);
        var players = new Dictionary<Guid, Guid>();
        await using (var read = Command(sql))
        {
            read.Parameters.AddWithValue("me", me);
            read.Parameters.AddWithValue("ids", ids);
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) players.Add(row.GetGuid(0), row.GetGuid(1));
        }
        var found = await names.ReadAsync(Command, players.Values, cancel);
        return players.Where(one => found.ContainsKey(one.Value)).ToDictionary(one => one.Key, one => found[one.Value]);
    }
}
