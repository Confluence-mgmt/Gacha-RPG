using Game.Config;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Grpc.Core;
using Npgsql;

namespace Game.Server.Wallet;

/// <summary>
/// The one way to take and give anything that is counted, always inside a change: the player's lock is held, and the balance,
/// its ledger row and the caller's own work are kept or undone together. How to use it: server/README.md.
/// </summary>
/// <param name="config">The version this call works with.</param>
public sealed partial class PlayerWallet(GameConfig config)
{
    /// <summary>Everything that @me has, and what is owed.</summary>
    internal const string AllRows =
        "SELECT item, amount FROM wallet WHERE player_id = @me UNION ALL SELECT 'crystals_owed', amount FROM crystals_owed WHERE player_id = @me";

    // Not one upsert for both: Postgres checks "amount >= 0" on the row it tries to insert first, and a price is below zero.
    private const string TakeRows =
        """
        UPDATE wallet w SET amount = w.amount + line.change FROM line
        WHERE w.player_id = @me AND w.item = line.item RETURNING w.item, w.amount
        """;

    private const string GiveRows =
        """
        INSERT INTO wallet AS w (player_id, item, amount) SELECT @me, item, change FROM line
        ON CONFLICT (player_id, item) DO UPDATE SET amount = w.amount + excluded.amount RETURNING w.item, w.amount
        """;

    /// <summary>
    /// Takes all of it, or refuses with "wallet_not_enough". Then the whole change is undone, also when the caller catches it.
    /// Free crystals go first.
    /// </summary>
    /// <param name="request">The one that came in. Its id goes into the ledger.</param>
    /// <param name="reason">A fixed name for the ledger, such as "Units.LevelUp".</param>
    /// <returns>What is left of everything taken. Put it into the reply.</returns>
    public Task<Balances> TakeAsync(Change change, IChangeRequest request, string reason, Amount cost, params Amount[] more) =>
        TakeAsync(change, request, reason, [cost, .. more]);

    /// <param name="costs">An empty list is a mistake and refused: it would be a present. Something free costs zero.</param>
    public Task<Balances> TakeAsync(Change change, IChangeRequest request, string reason, IReadOnlyCollection<Amount> costs) =>
        ExchangeAsync(change, request, reason, costs, []);

    /// <summary>Gives all of it. Crystals become free ones.</summary>
    public Task<Balances> GiveAsync(Change change, IChangeRequest request, string reason, Amount gain, params Amount[] more) =>
        GiveAsync(change, request, reason, [gain, .. more]);

    /// <param name="gains">May be empty: some fights drop nothing.</param>
    public Task<Balances> GiveAsync(Change change, IChangeRequest request, string reason, IReadOnlyCollection<Amount> gains) =>
        change.MustSucceedAsync(() => MoveAsync(change, request, reason, [], gains));

    /// <summary>Takes, then gives. What is given cannot help to pay. An empty list of costs is refused.</summary>
    public Task<Balances> ExchangeAsync(
        Change change, IChangeRequest request, string reason, IReadOnlyCollection<Amount> costs, IReadOnlyCollection<Amount> gains) =>
        change.MustSucceedAsync(() => costs.Count > 0
            ? MoveAsync(change, request, reason, costs, gains)
            : throw new ArgumentException("There is nothing to pay. If it is free, say zero", nameof(costs)));

    /// <summary>Only for the purchases of Phase 7. Nothing else may make a paid crystal, a test sees to that.</summary>
    internal Task<Balances> GivePaidCrystalsAsync(Change change, IChangeRequest request, string reason, long count) =>
        change.MustSucceedAsync(async () =>
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
            NotOurs(reason);
            await WriteAsync(change, request, reason, GiveRows, [new(WalletItems.CrystalsPaid, count)]);
            return ToReply(await PayDebtAsync(change, request, reason, await ReadAsync(change, [])));
        });

    internal static Balances ToReply(IReadOnlyDictionary<string, long> rows) => new()
    {
        CrystalsPaid = rows.GetValueOrDefault(WalletItems.CrystalsPaid),
        CrystalsFree = rows.GetValueOrDefault(WalletItems.CrystalsFree),
        CrystalsOwed = rows.GetValueOrDefault(WalletItems.CrystalsOwed),
        Items = [.. rows.Where(r => r.Key is not (WalletItems.CrystalsPaid or WalletItems.CrystalsFree or WalletItems.CrystalsOwed))
            .OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => new ItemCount { Item = r.Key, Count = r.Value })],
    };

    internal static async Task<Dictionary<string, long>> ReadAsync(NpgsqlCommand read, CancellationToken cancel)
    {
        var rows = new Dictionary<string, long>(StringComparer.Ordinal);
        await using var row = await read.ExecuteReaderAsync(cancel);
        while (await row.ReadAsync(cancel)) rows.Add(row.GetString(0), row.GetInt64(1));
        return rows;
    }

    private async Task<Balances> MoveAsync(
        Change change, IChangeRequest request, string reason, IReadOnlyCollection<Amount> costs, IReadOnlyCollection<Amount> gains)
    {
        NotOurs(reason);
        string[] items = [.. costs.Concat(gains).Select(a => a.Item)];
        foreach (var item in items)
            if (!WalletItems.IsKnown(config, item))
                throw new ArgumentException($"The config knows no currency or material \"{WalletItems.ForText(item)}\"");

        // Read under the player's lock, so nobody can spend it between here and the write.
        var take = WalletRules.Take(await ReadAsync(change, items), costs)
            ?? throw new RefusedException(StatusCode.FailedPrecondition, WalletErrorCodes.NotEnough);
        await WriteAsync(change, request, reason, TakeRows, take);
        await WriteAsync(change, request, reason, GiveRows, WalletRules.Give(gains));
        return ToReply(await PayDebtAsync(change, request, reason, await ReadAsync(change, items)));
    }

    /// <summary>These items, and always both kinds of crystals and what is owed.</summary>
    private static async Task<Dictionary<string, long>> ReadAsync(Change change, string[] items)
    {
        await using var read = change.Command($"SELECT * FROM ({AllRows}) rows WHERE item = ANY(@items)");
        read.Parameters.AddWithValue("items", (string[])[.. items, WalletItems.CrystalsPaid, WalletItems.CrystalsFree, WalletItems.CrystalsOwed]);
        return await ReadAsync(read, change.Cancel);
    }

    /// <summary>The balances and their ledger rows in one statement, so that neither can be there without the other.</summary>
    private static async Task WriteAsync(Change change, IChangeRequest request, string reason, string rows, Amount[] lines)
    {
        if (lines.Length == 0) return;
        await using var write = change.Command(
            $"""
            WITH line AS (SELECT * FROM unnest(@items, @changes) AS l (item, change)), moved AS ({rows})
            INSERT INTO wallet_ledger (player_id, item, change, balance_after, reason, request_id)
            SELECT @me, line.item, line.change, moved.amount, @reason, @request FROM line JOIN moved ON moved.item = line.item
            """);
        write.Parameters.AddWithValue("items", lines.Select(l => l.Item).ToArray());
        write.Parameters.AddWithValue("changes", lines.Select(l => l.Count).ToArray());
        write.Parameters.AddWithValue("reason", reason);
        write.Parameters.AddWithValue("request", request.RequestId);
        if (await write.ExecuteNonQueryAsync(change.Cancel) != lines.Length)
            throw new InvalidOperationException("A balance that was just read is gone");
    }
}
