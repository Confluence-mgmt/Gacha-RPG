using Npgsql;

namespace Game.Server.Privacy;

/// <summary>
/// Removes an account, all of it in one transaction, for DeletionJob and for whoever chose "at once". The row in "players" and
/// the histories that can only be added to stay under an id that leads to nobody, so the ledger adds up as before.
/// </summary>
public sealed class AccountEraser(PlayerTables tables, IEnumerable<ILeavingAccount> leaving)
{
    /// <param name="command">In the transaction that holds the player's lock. With @me.</param>
    /// <param name="now">For the book of deletions.</param>
    public async Task EraseAsync(Func<string, NpgsqlCommand> command, DateTimeOffset now, CancellationToken cancel)
    {
        var known = await tables.ReadAsync(command, cancel);
        foreach (var feature in leaving) await feature.GoesAsync(command, cancel);

        await PrivacyStore.KeepDeviceAgesAsync(command, now, cancel); // before the logins go, because they say which device it is

        foreach (var table in known.InOrderOfRemoval())
            await RunAsync($"DELETE FROM {PlayerTablesNow.Quoted(table.Name)} WHERE {known.RowsOf(table, also: true)}");
        foreach (var table in known.Tables.Where(table => table.Fields.Any(field => field.IsCleared)))
            await RunAsync($"UPDATE {PlayerTablesNow.Quoted(table.Name)} SET {string.Join(", ", table.Fields.Where(field => field.IsCleared).Select(field => PlayerTablesNow.Quoted(field.Column) + " = DEFAULT"))} WHERE {known.RowsOf(table, also: false)}");

        await RunAsync(
            """
            INSERT INTO privacy_deletions AS d (player_id, ends_at, latest_at, is_final, gone_at, gone_in) VALUES (@me, @now, @now, true, @now, pg_current_xact_id())
            ON CONFLICT (player_id) DO UPDATE SET is_final = true, gone_at = excluded.gone_at, gone_in = excluded.gone_in
            """, ("now", now.ToUniversalTime()));

        async Task RunAsync(string sql, params (string Name, object Value)[] values)
        {
            await using var run = command(sql);
            foreach (var (name, value) in values) run.Parameters.AddWithValue(name, value);
            await run.ExecuteNonQueryAsync(cancel);
        }
    }
}
