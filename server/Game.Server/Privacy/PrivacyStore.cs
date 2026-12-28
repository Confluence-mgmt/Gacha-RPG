using Game.Server.Data;
using Npgsql;
using NpgsqlTypes;

namespace Game.Server.Privacy;

/// <param name="Id">Of the export.</param>
public sealed record StoredExport(Guid Id, DateTimeOffset MadeAt, long Bytes);

/// <summary>The SQL that writes the tables of 0015_privacy.sql, but for removing: that is AccountEraser and DeletionJob.</summary>
public static class PrivacyStore
{
    /// <summary>What a device is called in privacy_devices. Not its row in "logins", so the two cannot simply be laid side by side.</summary>
    internal const string DeviceOfLogin = "sha256('privacy-device'::bytea || secret_hash)";

    public static async Task SaveAsync(Change change, AgeState age)
    {
        await using var save = change.Command(
            """
            INSERT INTO privacy_players (player_id, band, correction) VALUES (@me, @band, @correction)
            ON CONFLICT (player_id) DO UPDATE SET band = excluded.band, correction = excluded.correction
            """);
        save.Parameters.AddWithValue("band", (short)age.Band);
        save.Parameters.AddWithValue("correction", age.Correction);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>
    /// The devices that lose their way into this account remember its band, or a new account on them would be the way to an older one.
    /// Before their rows in "logins" go: those say which device it is. An older band never takes the place of a younger one, for a deleted
    /// account as for one that signs the device out: either would make a phone forget a child. A correction by support is not kept: it
    /// belongs to the account that support looked at.
    /// </summary>
    /// <param name="logins">Which rows of the player in "logins". Null: all.</param>
    public static async Task KeepDeviceAgesAsync(Func<string, NpgsqlCommand> command, DateTimeOffset now, CancellationToken cancel, IReadOnlyCollection<long>? logins = null)
    {
        // Only a month, and the next one: the moment would lead from the next account on this device to this one, and a month that
        // is too early would forget too early.
        await using var keep = command(
            $"""
            INSERT INTO privacy_devices AS d (device, band, correction, kept_month)
            SELECT {DeviceOfLogin}, p.band, 0, (date_trunc('month', @now AT TIME ZONE 'UTC') + interval '1 month')::date
            FROM logins JOIN privacy_players p USING (player_id)
            WHERE player_id = @me AND (@logins IS NULL OR logins.id = ANY(@logins)) AND p.band < @oldest
            ON CONFLICT (device) DO UPDATE SET band = excluded.band, correction = 0, kept_month = excluded.kept_month, is_new = true
            WHERE excluded.band <= d.band
            """);
        keep.Parameters.AddWithValue("oldest", (short)AgeBand.Adult);
        keep.Parameters.AddWithValue("now", now.ToUniversalTime());
        keep.Parameters.AddWithValue("logins", NpgsqlDbType.Array | NpgsqlDbType.Bigint, (object?)logins?.ToArray() ?? DBNull.Value);
        await keep.ExecuteNonQueryAsync(cancel);
    }

    /// <summary>
    /// The youngest band that accounts which are gone, or signed the device out, left on the devices of this player. For
    /// <see cref="AgeState.JoinPhone"/>: it only makes younger, and does nothing in an account that support has corrected.
    /// </summary>
    /// <param name="command">With @me.</param>
    /// <returns>Null: nothing is remembered.</returns>
    public static async Task<AgeBand?> DeviceBandAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command(
            $"SELECT min(band) FROM privacy_devices WHERE device IN (SELECT {DeviceOfLogin} FROM logins WHERE player_id = @me)");
        return await read.ExecuteScalarAsync(cancel) is short band ? (AgeBand)band : null;
    }

    public static async Task SaveAsync(Change change, RegionState region)
    {
        await using var save = change.Command(
            """
            WITH gone AS (DELETE FROM privacy_countries WHERE player_id = @me AND country <> ALL(@countries)),
            seen AS (
                INSERT INTO privacy_countries (player_id, country, last) SELECT @me, * FROM unnest(@countries, @last)
                ON CONFLICT (player_id, country) DO UPDATE SET last = excluded.last)
            INSERT INTO privacy_players (player_id, country_looked_at, country_known) VALUES (@me, @looked, @known)
            ON CONFLICT (player_id) DO UPDATE SET country_looked_at = excluded.country_looked_at, country_known = excluded.country_known
            """);
        save.Parameters.AddWithValue("countries", region.Seen.Select(seen => seen.Country).ToArray());
        save.Parameters.AddWithValue("last", region.Seen.Select(seen => seen.Last.ToUniversalTime()).ToArray());
        save.Parameters.AddWithValue("looked", region.LookedAt!.Value.ToUniversalTime());
        save.Parameters.AddWithValue("known", region.Known);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <param name="command">In a change, or in a transaction with one view for both reads. With @me.</param>
    public static async Task<SpendingState> SpendingAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        var purchases = new List<CountedPurchase>();
        await using (var read = command("SELECT id, cents, month, step FROM privacy_purchases WHERE player_id = @me ORDER BY month, id"))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel))
                purchases.Add(new(row.GetString(0), row.GetInt64(1), row.GetFieldValue<DateOnly>(2), (PurchaseStep)row.GetInt16(3)));
        await using var limits = command("SELECT limit_cents, raise_to, raise_from FROM privacy_players WHERE player_id = @me");
        await using var limit = await limits.ExecuteReaderAsync(cancel);
        return await limit.ReadAsync(cancel)
            ? new(Cents(0), limit.IsDBNull(2) ? null : new(Cents(1), limit.GetFieldValue<DateTimeOffset>(2)), purchases)
            : SpendingState.None with { Purchases = purchases };

        long? Cents(int i) => limit.IsDBNull(i) ? null : limit.GetInt64(i);
    }

    /// <summary>Writes only the purchases that are different.</summary>
    public static async Task SaveAsync(Change change, SpendingState before, SpendingState after)
    {
        await using (var save = change.Command(
            """
            INSERT INTO privacy_players (player_id, limit_cents, raise_to, raise_from) VALUES (@me, @limit, @to, @from)
            ON CONFLICT (player_id) DO UPDATE SET limit_cents = excluded.limit_cents, raise_to = excluded.raise_to, raise_from = excluded.raise_from
            """))
        {
            save.Parameters.AddWithValue("limit", NpgsqlDbType.Bigint, (object?)after.Limit ?? DBNull.Value);
            save.Parameters.AddWithValue("to", NpgsqlDbType.Bigint, (object?)after.Raise?.To ?? DBNull.Value);
            save.Parameters.AddWithValue("from", NpgsqlDbType.TimestampTz, (object?)after.Raise?.From.ToUniversalTime() ?? DBNull.Value);
            await save.ExecuteNonQueryAsync(change.Cancel);
        }

        foreach (var purchase in after.Purchases.Except(before.Purchases))
        {
            await using var save = change.Command(
                """
                INSERT INTO privacy_purchases (player_id, id, cents, month, step) VALUES (@me, @id, @cents, @month, @step)
                ON CONFLICT (player_id, id) DO UPDATE SET cents = excluded.cents, month = excluded.month, step = excluded.step
                """);
            save.Parameters.AddWithValue("id", purchase.Id);
            save.Parameters.AddWithValue("cents", purchase.Cents);
            save.Parameters.AddWithValue("month", purchase.Month);
            save.Parameters.AddWithValue("step", (short)purchase.Step);
            await save.ExecuteNonQueryAsync(change.Cancel);
        }
    }

    /// <summary>With None: takes it back.</summary>
    public static async Task SaveAsync(Change change, DeletionState deletion)
    {
        if (!deletion.IsRunning) await Linking.LinkDesk.KeepToThePromisedDayAsync(change);
        await using var save = change.Command(deletion.IsRunning
            ? """
              INSERT INTO privacy_deletions (player_id, ends_at, latest_at, is_final) VALUES (@me, @ends, @latest, @final)
              ON CONFLICT (player_id) DO UPDATE SET ends_at = excluded.ends_at, latest_at = excluded.latest_at, is_final = excluded.is_final
              """
            : "DELETE FROM privacy_deletions WHERE player_id = @me AND gone_at IS NULL");
        if (deletion.IsRunning)
        {
            save.Parameters.AddWithValue("ends", deletion.EndsAt!.Value.ToUniversalTime());
            save.Parameters.AddWithValue("latest", deletion.LatestAt!.Value.ToUniversalTime());
            save.Parameters.AddWithValue("final", deletion.IsFinal);
        }
        await save.ExecuteNonQueryAsync(change.Cancel);
    }

    public static async Task<StoredExport?> ExportAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT id, made_at, octet_length(content)::bigint FROM privacy_exports WHERE player_id = @me");
        await using var row = await read.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? new(row.GetGuid(0), row.GetFieldValue<DateTimeOffset>(1), row.GetInt64(2)) : null;
    }

    public static async Task SaveExportAsync(Change change, Guid id, DateTimeOffset now, byte[] content)
    {
        await using var save = change.Command(
            """
            INSERT INTO privacy_exports (player_id, id, made_at, content) VALUES (@me, @id, @now, @content)
            ON CONFLICT (player_id) DO UPDATE SET id = excluded.id, made_at = excluded.made_at, content = excluded.content
            """);
        save.Parameters.AddWithValue("id", id);
        save.Parameters.AddWithValue("now", now.ToUniversalTime());
        save.Parameters.AddWithValue("content", content);
        await save.ExecuteNonQueryAsync(change.Cancel);
    }
}
