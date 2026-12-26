using System.Collections.Concurrent;
using System.Security.Cryptography;
using Game.Contracts;
using Grpc.Net.Client;
using MagicOnion.Client;
using Npgsql;

namespace Game.RoomBots;

/// <param name="Units">Ids in the box, in the order of <see cref="Content.Party"/>.</param>
public sealed record Account(Guid Id, string Token, long[] Units);

/// <summary>
/// Players who can go to a raid: a real login, and then what weeks of play would give them, written straight into the database of the bots. An account plays one room after the other, one at a time.
/// </summary>
public sealed class People(string address, string database, int level) : IAsyncDisposable
{
    private const int LoginsAtOnce = 8;
    private const int Star5 = 2, Adult = 3; // Growth.UnitTier, Privacy.AgeBand

    private readonly ConcurrentQueue<Account> _free = [];
    private readonly NpgsqlDataSource _database = NpgsqlDataSource.Create(database);

    public int Count { get; private set; }

    public async Task MakeAsync(int count)
    {
        using var channel = GrpcChannel.ForAddress(address, new() { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        var service = MagicOnionClient.Create<IAccountService>(channel);
        var made = new ConcurrentBag<LoginReply>();
        await Parallel.ForAsync(0, count, new ParallelOptions { MaxDegreeOfParallelism = LoginsAtOnce }, async (_, _) =>
            made.Add(await service.Login(new() { RequestId = Guid.NewGuid(), DeviceSecret = RandomNumberGenerator.GetBytes(32) })));
        await EquipAsync([.. made.Select(one => one.PlayerId)]);
        var units = await UnitsAsync([.. made.Select(one => one.PlayerId)]);
        foreach (var one in made) _free.Enqueue(new(one.PlayerId, one.SessionToken, units[one.PlayerId]));
        Count += count;
    }

    public async Task<Account[]> TakeAsync(int count)
    {
        var taken = new List<Account>();
        while (taken.Count < count)
        {
            if (_free.TryDequeue(out var one)) taken.Add(one);
            else await MakeAsync(count);
        }
        return [.. taken];
    }

    public void GiveBack(Account one) => _free.Enqueue(one);

    public ValueTask DisposeAsync() => _database.DisposeAsync();

    private async Task EquipAsync(Guid[] players)
    {
        await using var connection = await _database.OpenConnectionAsync();
        await using var transaction = await connection.BeginTransactionAsync();
        await DoAsync("INSERT INTO privacy_players (player_id, band) SELECT unnest(@all), @adult::smallint");
        await DoAsync("INSERT INTO energy (player_id, points, counted_at, regen_ms, cap, refills) SELECT unnest(@all), 1000000, now(), 300000, 60, 0");
        await DoAsync("INSERT INTO progress_features (player_id, feature) SELECT player, feature FROM unnest(@all) player, unnest(ARRAY['Coop', 'GiantBosses']) feature");
        foreach (var (unit, items) in Content.Party)
        {
            await DoAsync("INSERT INTO units (player_id, id, unit, tier, level, breaks, luck) SELECT unnest(@all), nextval('box_id'), @unit, @star5::smallint, @level, 5, 5", ("unit", unit), ("level", level));
            for (var slot = 0; slot < items.Length; slot++)
                await DoAsync("""
                    INSERT INTO equipment (player_id, id, item, level, breaks, worn_by, worn_slot)
                    SELECT player_id, nextval('box_id'), @item, 1, 0, id, @slot::smallint FROM units WHERE player_id = ANY(@all) AND unit = @unit
                    """, ("item", items[slot]), ("slot", slot), ("unit", unit));
        }
        await transaction.CommitAsync();

        async Task DoAsync(string sql, params (string Name, object Value)[] values)
        {
            await using var command = new NpgsqlCommand(sql, connection, transaction);
            foreach (var (name, value) in values.Append(("all", players)).Append(("adult", Adult)).Append(("star5", Star5)))
                if (sql.Contains("@" + name, StringComparison.Ordinal)) command.Parameters.AddWithValue(name, value);
            await command.ExecuteNonQueryAsync();
        }
    }

    private async Task<Dictionary<Guid, long[]>> UnitsAsync(Guid[] players)
    {
        await using var command = _database.CreateCommand("SELECT player_id, unit, id FROM units WHERE player_id = ANY(@all)");
        command.Parameters.AddWithValue("all", players);
        await using var reader = await command.ExecuteReaderAsync();
        var all = new List<(Guid Player, string Unit, long Id)>();
        while (await reader.ReadAsync()) all.Add((reader.GetGuid(0), reader.GetString(1), reader.GetInt64(2)));
        return all.GroupBy(one => one.Player).ToDictionary(own => own.Key, own => Content.Party.Select(unit => own.Single(one => one.Unit == unit.Unit).Id).ToArray());
    }
}
