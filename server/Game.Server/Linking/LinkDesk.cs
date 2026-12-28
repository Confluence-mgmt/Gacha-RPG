using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Linking;

/// <summary>What links and phones an account has, and every change of them. The SQL for 0025_links.sql, 0028_way_back.sql and the links of 0033_link_ending.sql, but for the numbers.</summary>
/// <remarks>All that take a <see cref="Change"/> run under the player's lock.</remarks>
public sealed class LinkDesk(PrivacyRules rules, PlayersWho players, LoginProofs proofs, IOptions<LinkingSettings> settings, IOptions<ServerSettings> server, TimeProvider clock)
{
    /// <summary>For each phone. Whoever has not looked for so long reads the newest.</summary>
    private const int MostNews = 20;

    /// <summary>
    /// Of account_links: it is linked, or was taken off and is still kept. While the account waits for its deletion, whatever opened it when
    /// that was asked for opens it to the end, however late the job is (ruling R94): so the time counts as it was then. The clock of the
    /// database decides, for all servers alike.
    /// </summary>
    internal const string Opens =
        """
        (account_links.kept_until IS NULL OR account_links.kept_until > coalesce(
            (SELECT leaves.asked_at FROM privacy_deletions leaves WHERE leaves.player_id = account_links.player_id AND leaves.gone_at IS NULL), now()))
        """;

    /// <summary>
    /// After "WITH gone AS (DELETE FROM account_links ... RETURNING player_id, provider, provider_ended_at)": what may live on at the provider is
    /// written down. DISTINCT, so that all rows of links are held before the first row here is written. Else two who do this could wait in a circle.
    /// </summary>
    private const string Remember =
        ", remembered AS (INSERT INTO link_left (player_id, provider) SELECT DISTINCT player_id, provider FROM gone WHERE provider_ended_at IS NULL ON CONFLICT DO NOTHING)";

    /// <summary>
    /// The phone that asks, if its session still counts now. It did when the call came, but another phone may have signed it out while it
    /// waited for the lock. Whatever changes the ways into an account asks this first.
    /// </summary>
    /// <returns>Its row in logins.</returns>
    public static async Task<long> ThisPhoneAsync(Func<string, NpgsqlCommand> command, byte[]? session, CancellationToken cancel)
    {
        await using var find = command("SELECT id FROM logins WHERE player_id = @me AND session_hash = @session AND session_expires_at > now()");
        find.Parameters.AddWithValue("session", session ?? throw RefusedException.NotLoggedIn());
        return await find.ExecuteScalarAsync(cancel) as long? ?? throw RefusedException.NotLoggedIn();
    }

    /// <summary>Whose account a login opens, also when it was taken off and is still kept. Null: nobody's.</summary>
    public static async Task<Guid?> OwnerAsync(Func<string, NpgsqlCommand> command, ProvenLogin login, CancellationToken cancel)
    {
        await using var find = command($"SELECT player_id FROM account_links WHERE provider = @provider AND subject = @subject AND {Opens}");
        Name(find, login);
        return await find.ExecuteScalarAsync(cancel) as Guid?;
    }

    /// <summary>The links of this account.</summary>
    public static async Task<IReadOnlyList<ProvenLogin>> LinksAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) =>
        [.. (await LoginsAsync(command, cancel)).Where(one => one.KeptUntil == null).Select(one => one.Login)];

    /// <summary>Every login that opens this account: the links, and what was taken off and is still kept.</summary>
    public static async Task<IReadOnlyList<ProvenLogin>> WaysInAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) =>
        [.. (await LoginsAsync(command, cancel)).Select(one => one.Login)];

    /// <summary>Links a login, or brings one of this account back that was taken off. The other phones hear of it.</summary>
    /// <param name="phone">The one that asks.</param>
    /// <param name="confirm">Another login that was proven with the same call.</param>
    public async Task LinkAsync(Change change, long phone, ProvenLogin login, ProvenLogin? confirm)
    {
        var all = await LoginsAsync(change.Command, change.Cancel);
        // It opens this account already, so nothing more has to be proven.
        if (all.Any(one => one.Login == login) && await ComeBackAsync(change, phone, login)) return;
        // Before anything about the other account: whoever only holds the phone hears nothing more. While a login is kept, only that one is a
        // proof (ruling R93): it may be a hidden one of a thief, and then the player would lay a new one over it in good faith.
        // One whose account at the provider is gone can be proven by nobody, so it does not count.
        all = [.. all.Where(one => one is not { IsGone: true, KeptUntil: not null })];
        var kept = all.Where(one => one.KeptUntil != null).ToList();
        if (kept.Count > 1 || kept.Any(one => one.Login != confirm)) throw Refused(LinkingErrorCodes.KeptLogin);
        if (kept.Count == 0 && all.Count > 0 && all.All(one => one.Login != confirm)) throw Refused(LinkingErrorCodes.NeedsConfirm);
        if (all.Any(one => one.KeptUntil == null && one.Login.Provider == login.Provider)) throw Refused(LinkingErrorCodes.OtherLogin);

        // The primary key decides between two accounts at one moment: the second one waits here for the commit of the first. Both hold only
        // their own player's lock and this one row, so they cannot wait in a circle. The row that has run out may be of any account.
        await using (var free = change.Command($"WITH gone AS (DELETE FROM account_links WHERE provider = @provider AND subject = @subject AND NOT {Opens} RETURNING player_id, provider, provider_ended_at){Remember} SELECT FROM gone"))
        {
            Name(free, login);
            await free.ExecuteNonQueryAsync(change.Cancel);
        }
        await using (var link = change.Command("INSERT INTO account_links (player_id, provider, subject, signed_in_at) VALUES (@me, @provider, @subject, @at) ON CONFLICT (provider, subject) DO NOTHING"))
        {
            Name(link, login);
            link.Parameters.AddWithValue("at", login.SignedInAt.ToUniversalTime());
            if (await link.ExecuteNonQueryAsync(change.Cancel) == 0) throw Refused(LinkingErrorCodes.LoginTaken);
        }
        await TellOthersAsync(change, phone, LinkNewsKind.Linked, login.Provider);
    }

    /// <summary>
    /// Takes the login of this provider off, and keeps it as a way back for some days: whoever does it and with whatever proof, because nobody
    /// can tell an owner from a thief here (ruling R93). The phone that asks stays, so a way in is left. If ever none were left, the database
    /// refuses the commit (last_way_in).
    /// </summary>
    /// <param name="id">Only this one, as the player saw it. 0: whichever is linked.</param>
    public async Task UnlinkAsync(Change change, string provider, long id, ProvenLogin confirm)
    {
        if (rules.Terms.LinkWayBack == null) throw Refused(PrivacyErrorCodes.Closed);
        var links = (await LoginsAsync(change.Command, change.Cancel)).Where(one => one.KeptUntil == null).ToList();
        if (links.All(one => one.Login != confirm)) throw Refused(LinkingErrorCodes.NeedsConfirm);
        if (links.Find(one => one.Login.Provider == provider) is not { } goes || (id != 0 && id != goes.Id)) throw Refused(LinkingErrorCodes.NotLinked);
        await KeepAsync(change, goes.Id);
    }

    /// <summary>
    /// Ends a login of this account for good, linked or kept, without a way back. Only for support, when a thief keeps coming back (ruling
    /// R93): no call of a player may lead here. The phones that came in with it stay in, see <see cref="SignOutAsync"/>.
    /// </summary>
    /// <returns>False: this account has no such login.</returns>
    public static async Task<bool> EndForGoodAsync(Change change, long id)
    {
        string? provider;
        await using (var end = change.Command($"WITH gone AS (DELETE FROM account_links WHERE player_id = @me AND id = @id RETURNING player_id, provider, provider_ended_at){Remember} SELECT provider FROM gone"))
        {
            end.Parameters.AddWithValue("id", id);
            provider = await end.ExecuteScalarAsync(change.Cancel) as string;
        }
        if (provider == null) return false;
        await TellOthersAsync(change, null, LinkNewsKind.Unlinked, provider);
        return true;
    }

    /// <summary>What was kept and has run out. It opens nothing any more, so this is only tidying up.</summary>
    /// <remarks>
    /// Two statements: somebody may be asking for the deletion at this moment, and that holds what runs out. So the locks of the players come
    /// first, without waiting for any, and only a statement that begins after them sees what was asked.
    /// </remarks>
    internal static async Task<int> ForgetKeptAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel)
    {
        Guid[] players;
        await using (var hold = command(
            $"""
            SELECT players.id FROM players JOIN (SELECT player_id, min(kept_until) AS first FROM account_links WHERE kept_until <= now() AND NOT {Opens} GROUP BY player_id) AS over
                ON players.id = over.player_id ORDER BY over.first LIMIT @most FOR NO KEY UPDATE OF players SKIP LOCKED
            """))
        {
            hold.Parameters.AddWithValue("most", most);
            var held = new List<Guid>();
            await using var row = await hold.ExecuteReaderAsync(cancel);
            while (await row.ReadAsync(cancel)) held.Add(row.GetGuid(0));
            players = [.. held];
        }
        if (players.Length == 0) return 0;
        await using var forget = command(
            $"WITH gone AS (DELETE FROM account_links WHERE player_id = ANY(@players) AND NOT {Opens} RETURNING player_id, provider, provider_ended_at){Remember} SELECT count(*) FROM gone");
        forget.Parameters.AddWithValue("players", players);
        return (int)(long)(await forget.ExecuteScalarAsync(cancel))!;
    }

    /// <summary>
    /// Where a link with this account may still live on the side of the provider: also of logins that opened it once and do so no more.
    /// </summary>
    /// <param name="command">With @me.</param>
    /// <returns>First those, then the ones among them of which a login still opens the account, so that a fresh code can be asked for.</returns>
    public static async Task<(LoginProvider[] Live, LoginProvider[] CanSignIn)> LiveAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command(
            $"""
            SELECT provider, bool_or(opens) FROM (
                SELECT provider, {Opens} AS opens FROM account_links WHERE player_id = @me AND provider_ended_at IS NULL
                UNION ALL SELECT provider, false FROM link_left WHERE player_id = @me) AS live
            GROUP BY provider ORDER BY provider
            """);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var (live, open) = (new List<LoginProvider>(), new List<LoginProvider>());
        while (await row.ReadAsync(cancel))
        {
            live.Add(LoginMaker.ProviderOf(row.GetString(0)));
            if (row.GetBoolean(1)) open.Add(live[^1]);
        }
        return ([.. live], [.. open]);
    }

    /// <summary>The logins of this provider that open the account.</summary>
    /// <param name="command">With @me.</param>
    internal static async Task<IReadOnlyList<ProvenLogin>> WaysInAtAsync(Func<string, NpgsqlCommand> command, string provider, CancellationToken cancel) =>
        [.. (await WaysInAsync(command, cancel)).Where(one => one.Provider == provider)];

    /// <summary>
    /// Somebody signed in with it, so it lives at the provider again, unless what ended it there came later. Whose account it opens does not
    /// matter. The row is written in any case: <see cref="EndedThereAsync"/> then knows that something happened to it.
    /// </summary>
    /// <param name="isNow">It happened just now for certain: the provider has taken a new code of it. So no clock is asked.</param>
    /// <returns>The version of the row that this wrote. Null: it opens no account here.</returns>
    internal static async Task<string?> LivesThereAsync(Func<string, NpgsqlCommand> command, ProvenLogin login, bool isNow, CancellationToken cancel)
    {
        await using var live = command(
            """
            UPDATE account_links SET signed_in_at = greatest(signed_in_at, @at), provider_gone = provider_gone AND provider_ended_at > @at AND NOT @now,
                provider_ended_at = CASE WHEN provider_ended_at > @at AND NOT @now THEN provider_ended_at END
            WHERE provider = @provider AND subject = @subject RETURNING pg_current_xact_id()::xid::text
            """);
        Name(live, login);
        live.Parameters.AddWithValue("at", login.SignedInAt.ToUniversalTime());
        live.Parameters.AddWithValue("now", isNow);
        return await live.ExecuteScalarAsync(cancel) as string;
    }

    /// <summary>
    /// Somebody brought a code, and the provider did not say whose it is. Whoever has one has perhaps just been in the window there, so what had
    /// ended may live again. But that the account there goes was the provider's own word, and a code that is worth nothing does not undo it.
    /// </summary>
    internal static async Task MayLiveThereAsync(Func<string, NpgsqlCommand> command, ProvenLogin login, DateTimeOffset now, CancellationToken cancel)
    {
        await using var live = command(
            """
            UPDATE account_links SET signed_in_at = greatest(signed_in_at, @now), provider_ended_at = NULL
            WHERE provider = @provider AND subject = @subject AND NOT provider_gone
            """);
        Name(live, login);
        live.Parameters.AddWithValue("now", now.ToUniversalTime());
        await live.ExecuteNonQueryAsync(cancel);
    }

    /// <summary>
    /// The provider has ended the link on its side, and said so to us. Here the login goes on opening the account. Whatever happened to the row
    /// since that was asked for, a new sign-in perhaps, leaves it as it is: then nobody knows, and it counts as alive.
    /// </summary>
    /// <param name="login">With the time of the provider at which the code was traded. Never ours: a later sign-in is compared with it.</param>
    /// <param name="version">Of <see cref="LivesThereAsync"/>, before the provider was asked.</param>
    internal static async Task EndedThereAsync(Change change, ProvenLogin login, string version)
    {
        await using var end = change.Command(
            "UPDATE account_links SET provider_ended_at = @at WHERE player_id = @me AND provider = @provider AND subject = @subject AND xmin::text = @version");
        Name(end, login);
        end.Parameters.AddWithValue("at", login.SignedInAt.ToUniversalTime());
        end.Parameters.AddWithValue("version", version);
        await end.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>
    /// The provider says by itself that the player ended the link there, or that the account there goes. The login is taken off like by any
    /// other hand, and so kept (ruling R93): a thief with the open phone can end it at Apple too, and the owner can still sign in with it.
    /// All phones hear of it.
    /// </summary>
    /// <param name="at">When it happened there, in whole seconds as a sign-in has them. Not later than the last sign-in: it was about the time before.</param>
    /// <param name="isGone">The account there goes. Most likely nobody signs in with it again, so it keeps no new login out.</param>
    /// <returns>False: nothing changed. It opens nothing here, or that it ended is known, as after our own call.</returns>
    internal async Task<bool> EndedByProviderAsync(Change change, ProvenLogin login, DateTimeOffset at, bool isGone)
    {
        long id;
        bool linked, ended, gone;
        await using (var find = change.Command($"SELECT id, kept_until IS NULL, provider_ended_at IS NOT NULL, provider_gone FROM account_links WHERE player_id = @me AND provider = @provider AND subject = @subject AND signed_in_at < @at AND {Opens} FOR UPDATE"))
        {
            Name(find, login);
            find.Parameters.AddWithValue("at", at.ToUniversalTime());
            await using var row = await find.ExecuteReaderAsync(change.Cancel);
            if (!await row.ReadAsync(change.Cancel)) return false;
            (id, linked, ended, gone) = (row.GetInt64(0), row.GetBoolean(1), row.GetBoolean(2), row.GetBoolean(3));
        }
        if (isGone ? gone : ended) return false;
        await using (var end = change.Command("UPDATE account_links SET provider_ended_at = @at, provider_gone = @gone WHERE player_id = @me AND id = @id"))
        {
            end.Parameters.AddWithValue("id", id);
            end.Parameters.AddWithValue("at", at.ToUniversalTime());
            end.Parameters.AddWithValue("gone", isGone);
            await end.ExecuteNonQueryAsync(change.Cancel);
        }
        if (linked && rules.Terms.LinkWayBack != null) await KeepAsync(change, id);
        await TellOthersAsync(change, null, LinkNewsKind.EndedByProvider, login.Provider);
        return true;
    }

    /// <summary>
    /// The deletion is about to be taken back. The phones were told that the account stays until its day, and whatever opened it when that was
    /// asked for goes on opening it until then. Else a thief asks shortly before the owner's login runs out, takes it back shortly after, and
    /// deletes at once. What had run out before stays so.
    /// </summary>
    internal static async Task KeepToThePromisedDayAsync(Change change)
    {
        await using var keep = change.Command(
            """
            UPDATE account_links SET kept_until = greatest(kept_until, leaves.latest_at) FROM privacy_deletions leaves
            WHERE account_links.player_id = @me AND leaves.player_id = @me AND leaves.gone_at IS NULL AND kept_until > leaves.asked_at
            """);
        await keep.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>The deletion was taken back, so whoever has not read of it need not.</summary>
    public static async Task ForgetPlannedAsync(Change change)
    {
        await using var forget = change.Command("DELETE FROM link_news WHERE player_id = @me AND kind = @kind");
        forget.Parameters.AddWithValue("kind", (short)LinkNewsKind.DeletionPlanned);
        await forget.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>
    /// A new phone comes in with a login that opens this account. All of it stands here, so that signing in and going on with another account
    /// are the same: the phone, the age, a link that was taken off, and the news.
    /// </summary>
    /// <returns>The sessions that ended with it. Null: the login does not open this account any more, and the change must not be kept.</returns>
    public async Task<IReadOnlyList<byte[]>?> LetInAsync(Change change, ProvenLogin login, byte[] secretHash, PlayerAgeBand? phoneSays)
    {
        var (phone, isNew) = await AddPhoneAsync(change, secretHash);
        await JoinAgeOfNewPhoneAsync(change, phoneSays);
        if (!await ComeBackAsync(change, phone, login)) return null;
        await using (var by = change.Command("INSERT INTO link_phones (login_id, link_id, player_id) SELECT @phone, id, @me FROM account_links WHERE player_id = @me AND provider = @provider AND subject = @subject ON CONFLICT DO NOTHING"))
        {
            by.Parameters.AddWithValue("phone", phone); // so that support can sign it out with the login (LoginDesk/)
            Name(by, login);
            await by.ExecuteNonQueryAsync(change.Cancel);
        }
        if (!isNew) return [];
        var ended = await SignOutForgottenAsync(change, phone);
        await TellOthersAsync(change, phone, LinkNewsKind.PhoneAdded, login.Provider);
        return ended;
    }

    /// <summary>
    /// If the login was taken off, it is linked again. One of the same provider that was linked meanwhile makes room: it is taken off like any
    /// other, and so kept itself. Changes nothing for one that is linked.
    /// </summary>
    /// <returns>False: it does not open this account.</returns>
    private async Task<bool> ComeBackAsync(Change change, long phone, ProvenLogin login)
    {
        await using (var find = change.Command($"SELECT kept_until, provider_gone FROM account_links WHERE player_id = @me AND provider = @provider AND subject = @subject AND {Opens} FOR UPDATE"))
        {
            Name(find, login);
            await using var row = await find.ExecuteReaderAsync(change.Cancel);
            if (!await row.ReadAsync(change.Cancel)) return false;
            // The account there goes, and this sign-in is older than that news. It opens, but linked again it could never be taken off.
            if (row.IsDBNull(0) || row.GetBoolean(1)) return true;
        }
        var newer = (await LoginsAsync(change.Command, change.Cancel)).FirstOrDefault(one => one.KeptUntil == null && one.Login.Provider == login.Provider);
        if (newer != null)
        {
            // No days in the config: nothing can be taken off, so this one opens the account and stays as it is.
            if (rules.Terms.LinkWayBack == null) return true;
            await KeepAsync(change, newer.Id);
            await TellOthersAsync(change, null, LinkNewsKind.Unlinked, login.Provider);
        }
        await using (var back = change.Command("UPDATE account_links SET kept_until = NULL WHERE player_id = @me AND provider = @provider AND subject = @subject"))
        {
            Name(back, login);
            await back.ExecuteNonQueryAsync(change.Cancel);
        }
        await TellOthersAsync(change, phone, LinkNewsKind.Linked, login.Provider);
        return true;
    }

    private async Task KeepAsync(Change change, long id)
    {
        await using var keep = change.Command("UPDATE account_links SET kept_until = now() + @days WHERE player_id = @me AND id = @id AND kept_until IS NULL");
        keep.Parameters.AddWithValue("id", id);
        keep.Parameters.AddWithValue("days", rules.Terms.LinkWayBack!.Value);
        await keep.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>Gives this phone a way in of its own, if it has none.</summary>
    /// <returns>Its row in logins, and whether it is new.</returns>
    public static async Task<(long Phone, bool IsNew)> AddPhoneAsync(Change change, byte[] secretHash)
    {
        await using (var find = change.Command("SELECT id, player_id FROM logins WHERE secret_hash = @secret"))
        {
            find.Parameters.AddWithValue("secret", secretHash);
            await using var row = await find.ExecuteReaderAsync(change.Cancel);
            if (await row.ReadAsync(change.Cancel))
                return row.GetGuid(1) == change.PlayerId ? (row.GetInt64(0), false) : throw Refused(LinkingErrorCodes.SecretTaken);
        }
        await using var add = change.Command("INSERT INTO logins (player_id, secret_hash) VALUES (@me, @secret) RETURNING id");
        add.Parameters.AddWithValue("secret", secretHash);
        return ((long)(await add.ExecuteScalarAsync(change.Cancel))!, true);
    }

    /// <summary>
    /// Takes the way in from the others. The rows for them in link_news go with them. Each keeps the band that was known for it, as after
    /// a deletion: else being signed out would be the way to an older one.
    /// </summary>
    /// <param name="phone">Stays in any case.</param>
    /// <param name="keep">How many others may stay, those that logged in last.</param>
    /// <returns>The sessions that ended with it, for <see cref="LivePhones"/> after the commit.</returns>
    public async Task<IReadOnlyList<byte[]>> SignOutAsync(Change change, long phone, int keep)
    {
        var (go, ended) = (new List<long>(), new List<byte[]>());
        await using (var find = change.Command(
            "SELECT id, session_hash FROM logins WHERE player_id = @me AND id <> @phone ORDER BY session_expires_at DESC NULLS LAST, id DESC OFFSET @keep"))
        {
            find.Parameters.AddWithValue("phone", phone);
            find.Parameters.AddWithValue("keep", keep);
            await using var row = await find.ExecuteReaderAsync(change.Cancel);
            while (await row.ReadAsync(change.Cancel))
            {
                go.Add(row.GetInt64(0));
                if (!row.IsDBNull(1)) ended.Add(row.GetFieldValue<byte[]>(1));
            }
        }
        if (go.Count == 0) return ended;
        await PrivacyStore.KeepDeviceAgesAsync(change.Command, clock.GetUtcNow(), change.Cancel, go);
        await using var delete = change.Command("DELETE FROM logins WHERE player_id = @me AND id = ANY(@go)");
        delete.Parameters.AddWithValue("go", go.ToArray());
        await delete.ExecuteNonQueryAsync(change.Cancel);
        return ended;
    }

    /// <summary>Those beyond <see cref="LinkingSettings.MostPhones"/>.</summary>
    public Task<IReadOnlyList<byte[]>> SignOutForgottenAsync(Change change, long phone) => SignOutAsync(change, phone, settings.Value.MostPhones - 1);

    /// <summary>Leaves a message for every other phone. The app shows it at the next look at GetLinks.</summary>
    /// <param name="phone">Knows it already. Null: tell all.</param>
    public static async Task TellOthersAsync(Change change, long? phone, LinkNewsKind kind, string provider)
    {
        await using (var tell = change.Command(
            "INSERT INTO link_news (player_id, login_id, kind, provider) SELECT @me, id, @kind, @provider FROM logins WHERE player_id = @me AND id IS DISTINCT FROM @phone ORDER BY id"))
        {
            tell.Parameters.AddWithValue("phone", NpgsqlTypes.NpgsqlDbType.Bigint, (object?)phone ?? DBNull.Value);
            tell.Parameters.AddWithValue("kind", (short)kind);
            tell.Parameters.AddWithValue("provider", provider);
            await tell.ExecuteNonQueryAsync(change.Cancel);
        }
        await using var forget = change.Command(
            "DELETE FROM link_news WHERE id IN (SELECT id FROM (SELECT id, row_number() OVER (PARTITION BY login_id ORDER BY id DESC) AS n FROM link_news WHERE player_id = @me) AS news WHERE n > @most)");
        forget.Parameters.AddWithValue("most", MostNews);
        await forget.ExecuteNonQueryAsync(change.Cancel);
    }

    public static async Task SeeAsync(Change change, long phone, long upTo)
    {
        await using var see = change.Command("DELETE FROM link_news WHERE player_id = @me AND login_id = @phone AND id <= @upTo");
        see.Parameters.AddWithValue("phone", phone);
        see.Parameters.AddWithValue("upTo", upTo);
        await see.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>
    /// The age of the account, and the stricter one of it, of what its phones remember of accounts that they lost, and of what this phone says.
    /// Never older, and nothing in an account that support has corrected.
    /// </summary>
    /// <param name="command">With @me: this player.</param>
    public async Task<(AgeState Now, AgeState Joined)> AgesAsync(Func<string, NpgsqlCommand> command, Guid player, PlayerAgeBand? phoneSays, CancellationToken cancel)
    {
        var said = phoneSays is not { } band ? (AgeBand?)null : Enum.IsDefined(band) ? (AgeBand)band : throw RefusedException.BadRequest();
        var now = (await players.ReadAsync(command, player, cancel)).Age;
        return (now, now.JoinPhone(await PrivacyStore.DeviceBandAsync(command, cancel)).JoinPhone(said));
    }

    /// <summary>The stricter age of <see cref="AgesAsync"/> is saved, if it is younger.</summary>
    /// <returns>Whether it made the account younger.</returns>
    public async Task<bool> JoinAgeAsync(Change change, PlayerAgeBand? phoneSays)
    {
        var (now, joined) = await AgesAsync(change.Command, change.PlayerId, phoneSays, change.Cancel);
        if (joined.Band >= now.Band) return false;
        await PrivacyStore.SaveAsync(change, joined);
        return true;
    }

    /// <summary>
    /// For signing in on a new phone. An existing link always opens its account (ruling R81): also when the account counts as a child's
    /// by now, or whoever finds the phone could answer the age question and lock the owner out, and also when it is about to be deleted,
    /// because the way to take that back is inside. Refused is only a phone that would itself make the account a child's.
    /// </summary>
    public async Task JoinAgeOfNewPhoneAsync(Change change, PlayerAgeBand? phoneSays)
    {
        if (!await JoinAgeAsync(change, phoneSays)) return;
        var who = await players.ReadAsync(change.Command, change.PlayerId, change.Cancel);
        if (rules.Access.Ask(Feature.Linking, who with { Deletion = DeletionState.None }, clock.GetUtcNow()).Refused == AccessRefusal.Age)
            throw PlayerAccess.Refusal(AccessRefusal.Age);
    }

    /// <param name="command">With @me. In a change, or in a transaction with one view.</param>
    public async Task<LinksInfo> InfoAsync(Func<string, NpgsqlCommand> command, Guid player, long phone, CancellationToken cancel)
    {
        var logins = await LoginsAsync(command, cancel);
        var who = await players.ReadAsync(command, player, cancel);
        var answer = rules.Access.Ask(Feature.Linking, who, clock.GetUtcNow());
        var wouldEnd = rules.Terms.LinkWayBack is { } days ? (clock.GetUtcNow() + days).ToUnixTimeMilliseconds() : (long?)null;
        // One can be proven beside a new login, several cannot. So with several it is the moment at which all but one have run out.
        var ends = logins.Where(one => !one.IsGone).Select(one => one.KeptUntil).OfType<long>().OrderDescending().ToArray();
        var others = await OthersAsync(command, phone, cancel);
        return new()
        {
            Providers = [.. LoginMaker.All.Select(maker => new LinkInfo
                {
                    Provider = maker.Provider,
                    IsLinked = logins.Any(one => one.Login.Provider == maker.Name && one.KeptUntil == null),
                    IsOpen = proofs.IsOpen(maker.Provider),
                })
                .Where(one => one.IsOpen || logins.Any(login => LoginMaker.ProviderOf(login.Login.Provider) == one.Provider))],
            LinkRefused = answer.Allows(Feature.Linking) ? null : PlayerAccess.Refusal(answer.Refused ?? AccessRefusal.Closed).Message,
            OtherPhones = others,
            News = await NewsAsync(command, phone, cancel),
            Logins = [.. logins.Select(one => new LinkedLogin
            {
                Id = one.Id,
                Provider = LoginMaker.ProviderOf(one.Login.Provider),
                IsLinked = one.KeptUntil == null,
                KeptUntilMs = one.KeptUntil ?? wouldEnd,
            })],
            LinkWaitsUntilMs = ends.Length == 0 ? null : ends[Math.Min(1, ends.Length - 1)],
            OnlyThisPhone = others.Length == 0 && logins.All(one => one.KeptUntil != null),
        };
    }

    internal static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    /// <summary>Every login that opens this account, the oldest first.</summary>
    private static async Task<IReadOnlyList<OwnLogin>> LoginsAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        // A deletion that waits holds it longer than its own days.
        await using var read = command(
            $"""
            SELECT id, provider, subject, CASE WHEN kept_until IS NOT NULL THEN
                greatest(kept_until, (SELECT latest_at FROM privacy_deletions WHERE player_id = @me AND gone_at IS NULL)) END, provider_gone
            FROM account_links WHERE player_id = @me AND {Opens} ORDER BY id
            """);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var logins = new List<OwnLogin>();
        while (await row.ReadAsync(cancel)) logins.Add(new(row.GetInt64(0), new(row.GetString(1), row.GetString(2)), row.IsDBNull(3) ? null : At(row, 3), row.GetBoolean(4)));
        return logins;
    }

    /// <param name="KeptUntil">It was taken off. Milliseconds since 1970. Null: it is linked.</param>
    /// <param name="IsGone">The provider says that the account there goes.</param>
    private sealed record OwnLogin(long Id, ProvenLogin Login, long? KeptUntil, bool IsGone);

    private async Task<OtherPhone[]> OthersAsync(Func<string, NpgsqlCommand> command, long phone, CancellationToken cancel)
    {
        await using var read = command(
            "SELECT created_at, session_expires_at - make_interval(hours => @hours) FROM logins WHERE player_id = @me AND id <> @phone ORDER BY session_expires_at DESC NULLS LAST, id DESC");
        read.Parameters.AddWithValue("phone", phone);
        read.Parameters.AddWithValue("hours", server.Value.SessionHours);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var others = new List<OtherPhone>();
        while (await row.ReadAsync(cancel)) others.Add(new() { AddedAtMs = At(row, 0), LastLoginMs = row.IsDBNull(1) ? null : At(row, 1) });
        return [.. others];
    }

    private static async Task<LinkNews[]> NewsAsync(Func<string, NpgsqlCommand> command, long phone, CancellationToken cancel)
    {
        await using var read = command("SELECT id, kind, provider, at FROM link_news WHERE player_id = @me AND login_id = @phone ORDER BY id");
        read.Parameters.AddWithValue("phone", phone);
        await using var row = await read.ExecuteReaderAsync(cancel);
        var news = new List<LinkNews>();
        while (await row.ReadAsync(cancel))
            news.Add(new() { Id = row.GetInt64(0), Kind = (LinkNewsKind)row.GetInt16(1), Provider = LoginMaker.ProviderOf(row.GetString(2)), AtMs = At(row, 3) });
        return [.. news];
    }

    private static long At(NpgsqlDataReader row, int column) => row.GetFieldValue<DateTimeOffset>(column).ToUnixTimeMilliseconds();

    private static void Name(NpgsqlCommand command, ProvenLogin login)
    {
        command.Parameters.AddWithValue("provider", login.Provider);
        command.Parameters.AddWithValue("subject", login.Subject);
    }
}
