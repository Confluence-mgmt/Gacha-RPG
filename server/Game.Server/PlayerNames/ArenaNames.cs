using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Social;
using Npgsql;

namespace Game.Server.PlayerNames;

/// <summary>
/// Who the opponents in the Arena are. Name and number only of somebody with whom this player could sit in a room of strangers now, and none
/// blocked the other, as in the ranking of the Weekly Raid: the Arena is open to children too, and nobody must recognise one there or learn that it is one.
/// It comes into an answer after the change, never into the stored bytes: <see cref="EntryNames"/> says why.
/// </summary>
public sealed class ArenaNames(NpgsqlDataSource database, NameBook names, PlayersWho players, AccessTable access, TimeProvider clock)
{
    public async Task<ArenaReply> AddAsync(Guid me, ArenaReply reply, CancellationToken cancel)
    {
        await AddAsync(me, reply.Now, null, cancel);
        return reply;
    }

    public async Task<ArenaFightReply> AddAsync(Guid me, ArenaFightReply reply, CancellationToken cancel)
    {
        await AddAsync(me, reply.Now, null, cancel);
        return reply;
    }

    public async Task<ArenaFightInfo> AddAsync(Guid me, ArenaFightInfo fight, CancellationToken cancel)
    {
        await AddAsync(me, fight.Now, fight, cancel);
        return fight;
    }

    private async Task AddAsync(Guid me, ArenaInfo? now, ArenaFightInfo? fight, CancellationToken cancel)
    {
        if (now?.Opponents is not { Length: > 0 } && fight == null) return;
        await using var connection = await database.OpenConnectionAsync(cancel);
        await AddAsync(sql => new(sql, connection), me, now, fight, cancel);
    }

    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task AddAsync(Func<string, NpgsqlCommand> command, Guid me, ArenaInfo? now, ArenaFightInfo? fight, CancellationToken cancel)
    {
        // By the id of the line in the list, and by the token of the fight for the one that it is against.
        var lines = (now?.Opponents ?? []).Where(line => line.House == null).ToDictionary(line => line.Id);
        if (fight is { Against: { House: null } against }) lines[fight.Token] = against;
        if (lines.Count == 0) return;

        var shown = await ShownAsync(command, me, [.. lines.Keys], cancel);
        var named = await names.ReadAsync(command, shown.Values, cancel);
        foreach (var (line, rival) in shown) (lines[line].Tag, lines[line].Name) = (FriendReplies.Tag(rival), named.GetValueOrDefault(rival, NameBook.None));
    }

    /// <summary>Who may be recognised behind these lines of this player, by the id of the line or the token of the fight.</summary>
    /// <param name="command">Makes a command for the connection in use.</param>
    public async Task<IReadOnlyDictionary<Guid, Guid>> ShownAsync(Func<string, NpgsqlCommand> command, Guid me, Guid[] lines, CancellationToken cancel)
    {
        var rivals = new Dictionary<Guid, Guid>();
        await using (var read = command(
            """
            SELECT id, rival_id FROM (
                SELECT id, rival_id FROM arena_offers WHERE player_id = @player AND id = ANY(@lines) AND rival_id IS NOT NULL
                UNION ALL SELECT id, rival_id FROM arena_fights WHERE player_id = @player AND id = ANY(@lines) AND rival_id IS NOT NULL) a
            WHERE NOT EXISTS (SELECT FROM friend_blocks b WHERE (b.player_id, b.other_id) IN ((@player, a.rival_id), (a.rival_id, @player)))
            """))
        {
            read.Parameters.AddWithValue("player", me);
            read.Parameters.AddWithValue("lines", lines);
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) rivals[row.GetGuid(0)] = row.GetGuid(1);
        }
        var (who, at) = (await players.ReadAsync(command, [me, .. rivals.Values], cancel), clock.GetUtcNow());
        return rivals.Where(one => access.AskWith(Feature.CoopWithStrangers, who[me], who[one.Value], at).Allows(Feature.CoopWithStrangers)).ToDictionary();
    }
}
