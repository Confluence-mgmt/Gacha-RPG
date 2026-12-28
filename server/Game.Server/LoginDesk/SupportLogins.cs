using System.Security.Cryptography;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Data;
using Game.Server.Linking;
using Game.Server.Privacy;
using Npgsql;

namespace Game.Server.LoginDesk;

/// <summary>What happened to a login on a day. The numbers stand in link_days: never change one.</summary>
internal enum LinkDay : short
{
    Linked = 1,
    TakenOff = 2,
    CameBack = 3,
    Ended = 4,

    /// <summary>It was there when the days began to be written down. The day is that one, not that of linking.</summary>
    WasThere = 5,
}

internal sealed record DayLine(DateOnly Day, LinkDay What, int Times);

/// <summary>One login at Apple or Google of an account, as support sees it. Never the number of the user there.</summary>
/// <param name="Opens">It opens the account today: it is linked, or kept.</param>
/// <param name="KeptUntil">It was taken off and opens the account until then.</param>
/// <param name="Phones">How many phones that are in the account now came in by it.</param>
/// <param name="WhyNot">Why it cannot be ended, as a word of the log. Null: it can.</param>
internal sealed record SeenLogin(long Id, LoginProvider Provider, bool Opens, DateTimeOffset? KeptUntil, IReadOnlyList<DayLine> Days, int Phones, bool IsFirst, string? WhyNot)
{
    public bool CanEnd => Opens && WhyNot == null;

    public bool IsLinked => Opens && KeptUntil == null;

    /// <summary>Null: it is from before the days were written down.</summary>
    public DateOnly? LinkedOn => Days.FirstOrDefault(line => line.What == LinkDay.Linked)?.Day;

    public DateOnly? EndedOn => Days.FirstOrDefault(line => line.What == LinkDay.Ended)?.Day;
}

internal sealed record SeenPayment(DateOnly Day, PurchaseStore Store, string What);

/// <param name="Logins">The oldest first, also those that open nothing any more.</param>
/// <param name="HasBought">Ever, with money.</param>
/// <param name="Payments">The newest, without test purchases.</param>
internal sealed record SeenAccount(Guid Player, DateOnly Began, int Phones, IReadOnlyList<SeenLogin> Logins, bool HasBought, IReadOnlyList<SeenPayment> Payments);

/// <summary>For the page of support: what logins an account has, and ending one for good (ruling R93). No call of a player leads here.</summary>
internal sealed class SupportLogins(NpgsqlDataSource database, ChangeHandler changes, LoginProofs proofs, LivePhones live, TimeProvider clock, AdminJob job)
{
    public const int MostPayments = 20;
    private const string EndJob = "Admin.EndLogin";
    private const string UnknownAction = "link.end";

    /// <summary>What support can have seen that the caller is the owner. Fixed words, because no line of the log can ever be deleted.</summary>
    public static readonly IReadOnlyList<string> Reasons = ["owner_receipts", "owner_both", "owner_days"];

    /// <summary>
    /// For the first login of an account, which most likely is the owner's, days are not enough: whoever has the phone may know them. And
    /// where nothing was ever bought, nobody has a receipt.
    /// </summary>
    /// <returns>Null: it is enough.</returns>
    public static string? WhyNotEnough(string reason, bool isFirst, bool hasBought) =>
        reason == "owner_days" ? isFirst ? "link_first" : null : hasBought ? null : "no_receipt";

    public async Task<SeenAccount?> ReadAsync(Guid player, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        await using var view = await connection.BeginTransactionAsync(System.Data.IsolationLevel.RepeatableRead, cancel);
        NpgsqlCommand Command(string sql) => new(sql, connection, view) { Parameters = { new("me", player) } };

        DateOnly began;
        int phones;
        await using (var read = Command("SELECT (created_at AT TIME ZONE 'UTC')::date, (SELECT count(*)::integer FROM logins WHERE player_id = @me) FROM players WHERE id = @me"))
        await using (var row = await read.ExecuteReaderAsync(cancel))
        {
            if (!await row.ReadAsync(cancel)) return null;
            (began, phones) = (row.GetFieldValue<DateOnly>(0), row.GetInt32(1));
        }
        var hasBought = await HasBoughtAsync(Command, cancel);
        var logins = await LoginsAsync(Command, hasBought, cancel);
        var payments = new List<SeenPayment>();
        await using (var read = Command("SELECT (paid_at AT TIME ZONE 'UTC')::date, store, coalesce(offer, product) FROM purchase_payments WHERE player_id = @me AND NOT sandbox ORDER BY paid_at DESC LIMIT @most"))
        {
            read.Parameters.AddWithValue("most", MostPayments);
            await using var row = await read.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) payments.Add(new(row.GetFieldValue<DateOnly>(0), (PurchaseStore)row.GetInt16(1), row.GetString(2)));
        }
        return new(player, began, phones, logins, hasBought, payments);
    }

    /// <summary>
    /// Ends one login for good and signs out the phones that came in by it. All of it, with its line in the log, is one change of the player.
    /// </summary>
    /// <param name="player">One that is there.</param>
    /// <param name="form">The same form a second time changes nothing and gives the first answer.</param>
    /// <returns>Why not, or null and how many phones were signed out.</returns>
    public async Task<(string? Refused, int SignedOut)> EndAsync(AdminWho who, Guid player, long login, Guid form, string? reason, bool sure)
    {
        IReadOnlyList<byte[]> ended = [];
        int signedOut;
        try
        {
            if (form == Guid.Empty) throw new NotEndedException("bad_form");
            if (reason == null || !Reasons.Contains(reason)) throw new NotEndedException("no_reason");
            if (!sure) throw new NotEndedException("not_sure");
            // Nobody who hangs up stops it in the middle.
            signedOut = await changes.RunForJobAsync($"{EndJob}.{login}.{form}", DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime), player, async (change, _) =>
            {
                // All looked at anew, now that the player's lock is held: the page may be old.
                if (await CountPhonesAsync(change) == 0) throw new NotEndedException("no_player"); // the sign that the account was deleted
                var hasBought = await HasBoughtAsync(change.Command, change.Cancel);
                var goes = (await LoginsAsync(change.Command, hasBought, change.Cancel)).FirstOrDefault(one => one.Id == login && one.Opens) ?? throw new NotEndedException("link_gone");
                if (goes.WhyNot is { } fixedReason) throw new NotEndedException(fixedReason);
                if (WhyNotEnough(reason, goes.IsFirst, hasBought) is { } tooLittle) throw new NotEndedException(tooLittle);

                if (!await LinkDesk.EndForGoodAsync(change, login)) throw new NotEndedException("link_gone");
                (ended, var count) = await SignOutAsync(change, login);
                var provider = NameOf(goes.Provider);
                await using (var write = change.Command("INSERT INTO link_days (player_id, link_id, provider, what) VALUES (@me, @link, @provider, @what)"))
                {
                    write.Parameters.AddWithValue("link", login);
                    write.Parameters.AddWithValue("provider", provider);
                    write.Parameters.AddWithValue("what", (short)LinkDay.Ended);
                    await write.ExecuteNonQueryAsync(change.Cancel);
                }
                await AdminJob.NoteAsync(change.Command, who, new($"{UnknownAction}_{provider}", reason, player) { Done = true }, change.Cancel);
                return count;
            }, CancellationToken.None);
        }
        catch (NotEndedException e)
        {
            await job.RecordAsync(who, new(UnknownAction, e.Why, player));
            return (e.Why, 0);
        }
        live.End(player, ended); // after the commit
        return (null, signedOut);
    }

    private static string NameOf(LoginProvider provider) => LoginMaker.Of(provider)!.Name;

    private static async Task<long> CountPhonesAsync(Change change)
    {
        await using var count = change.Command("SELECT count(*) FROM logins WHERE player_id = @me");
        return (long)(await count.ExecuteScalarAsync(change.Cancel))!;
    }

    private static async Task<bool> HasBoughtAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var look = command("SELECT EXISTS (SELECT FROM purchase_payments WHERE player_id = @me AND NOT sandbox)");
        return (bool)(await look.ExecuteScalarAsync(cancel))!;
    }

    private async Task<IReadOnlyList<SeenLogin>> LoginsAsync(Func<string, NpgsqlCommand> command, bool hasBought, CancellationToken cancel)
    {
        // Never the column "subject": what is not read cannot be shown.
        var open = new Dictionary<long, (string Provider, DateTimeOffset? Kept, int Phones, bool IsGone)>();
        await using (var read = command(
            $"""
            SELECT id, provider, CASE WHEN kept_until IS NOT NULL THEN
                    greatest(kept_until, (SELECT latest_at FROM privacy_deletions WHERE player_id = @me AND gone_at IS NULL)) END, -- a deletion that waits holds it
                (SELECT count(*)::integer FROM link_phones p WHERE p.link_id = account_links.id AND p.player_id = @me), provider_gone
            FROM account_links WHERE player_id = @me AND {LinkDesk.Opens}
            """))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel))
                open.Add(row.GetInt64(0), (row.GetString(1), row.IsDBNull(2) ? null : row.GetFieldValue<DateTimeOffset>(2), row.GetInt32(3), row.GetBoolean(4)));

        var days = new List<(long Link, string Provider, DayLine Line)>();
        await using (var read = command("SELECT link_id, provider, day, what, times FROM link_days WHERE player_id = @me ORDER BY link_id, day, what"))
        await using (var row = await read.ExecuteReaderAsync(cancel))
            while (await row.ReadAsync(cancel))
                days.Add((row.GetInt64(0), row.GetString(1), new(row.GetFieldValue<DateOnly>(2), (LinkDay)row.GetInt16(3), row.GetInt32(4))));

        var all = open.Select(one => (one.Key, one.Value.Provider)).Concat(days.Select(one => (one.Link, one.Provider))).Distinct().OrderBy(one => one.Item1).ToArray();
        var lines = days.ToLookup(one => one.Link, one => one.Line);
        return [.. all.Select((one, place) =>
        {
            var opens = open.TryGetValue(one.Item1, out var now);
            // Only a linked login counts. A kept one runs out, and a phone is no answer: without a linked or kept login, whoever holds an
            // open phone could link one of their own without any proof, and the account would be theirs.
            // One whose account at the provider goes, or whose provider is switched off, is of no use to the owner either.
            var othersLeft = open.Any(other => other.Key != one.Item1 && other.Value.Kept == null && !other.Value.IsGone && proofs.IsOpen(LoginMaker.ProviderOf(other.Value.Provider)));
            var whyNot = !opens ? "link_gone" : !othersLeft ? "link_last" : place == 0 && !hasBought ? "link_no_proof" : null;
            return new SeenLogin(one.Item1, LoginMaker.ProviderOf(one.Item2), opens, now.Kept, [.. lines[one.Item1]], now.Phones, place == 0, whyNot);
        })];
    }

    /// <summary>
    /// The phones that came in by this login lose their way in. An account with no phone at all counts as deleted everywhere
    /// (0015_privacy.sql), so if none were left, one entry stays with a new secret that nobody has.
    /// </summary>
    /// <returns>The sessions that ended, and how many phones it were.</returns>
    private async Task<(IReadOnlyList<byte[]> Ended, int Count)> SignOutAsync(Change change, long link)
    {
        var (go, ended) = (new List<long>(), new List<byte[]>());
        await using (var find = change.Command("SELECT id, session_hash FROM logins WHERE player_id = @me AND id IN (SELECT login_id FROM link_phones WHERE link_id = @link) ORDER BY id"))
        {
            find.Parameters.AddWithValue("link", link);
            await using var row = await find.ExecuteReaderAsync(change.Cancel);
            while (await row.ReadAsync(change.Cancel))
            {
                go.Add(row.GetInt64(0));
                if (!row.IsDBNull(1)) ended.Add(row.GetFieldValue<byte[]>(1));
            }
        }
        var count = go.Count;
        if (count == 0) return (ended, 0);
        await PrivacyStore.KeepDeviceAgesAsync(change.Command, clock.GetUtcNow(), change.Cancel, go); // as in LinkDesk.SignOutAsync
        if (count == await CountPhonesAsync(change))
        {
            await using var close = change.Command(
                "WITH gone AS (DELETE FROM link_phones WHERE login_id = @phone) UPDATE logins SET secret_hash = @nobody, session_hash = NULL, session_expires_at = NULL WHERE player_id = @me AND id = @phone");
            close.Parameters.AddWithValue("phone", go[^1]);
            close.Parameters.AddWithValue("nobody", RandomNumberGenerator.GetBytes(SHA256.HashSizeInBytes));
            await close.ExecuteNonQueryAsync(change.Cancel);
            go.RemoveAt(go.Count - 1);
        }
        await using var delete = change.Command("DELETE FROM logins WHERE player_id = @me AND id = ANY(@go)");
        delete.Parameters.AddWithValue("go", go.ToArray());
        await delete.ExecuteNonQueryAsync(change.Cancel);
        return (ended, count);
    }

    /// <summary>It ends the change, and nothing of it stays.</summary>
    private sealed class NotEndedException(string why) : Exception
    {
        public string Why => why;
    }
}
