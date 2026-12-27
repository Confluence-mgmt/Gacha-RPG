using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Linking;

/// <summary>What links and phones an account has, and every change of them. The SQL for 0025_links.sql and 0028_way_back.sql, but for the numbers.</summary>
/// <remarks>All that take a <see cref="Change"/> run under the player's lock.</remarks>
public sealed class LinkDesk(PrivacyRules rules, PlayersWho players, LoginProofs proofs, IOptions<LinkingSettings> settings, IOptions<ServerSettings> server, TimeProvider clock)
{
    /// <summary>For each phone. Whoever has not looked for so long reads the newest.</summary>
    private const int MostNews = 20;

    /// <summary>Of account_links: it is linked, or was taken off and is still kept. The clock of the database decides, for all servers alike.</summary>
    private const string Opens = "(kept_until IS NULL OR kept_until > now())";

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
    public static Task<IReadOnlyList<ProvenLogin>> LinksAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => LoginsAsync(command, "kept_until IS NULL", cancel);

    /// <summary>Every login that opens this account: the links, and what was taken off and is still kept.</summary>
    public static Task<IReadOnlyList<ProvenLogin>> WaysInAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel) => LoginsAsync(command, Opens, cancel);

    /// <summary>Links a login, or brings one of this account back that was taken off. The other phones hear of it.</summary>
    /// <param name="phone">The one that asks.</param>
    /// <param name="confirm">Another login that was proven with the same call.</param>
    public static async Task LinkAsync(Change change, long phone, ProvenLogin login, ProvenLogin? confirm)
    {
        var ways = await WaysInAsync(change.Command, change.Cancel);
        // It opens this account already, so nothing more has to be proven.
        if (ways.Contains(login) && await ComeBackAsync(change, phone, login)) return;
        // Before anything about the other account: whoever only holds the phone hears nothing more. One that is only kept counts too. Else
        // the player links a login in good faith, and whoever comes back with the kept one takes it off again.
        if (ways.Count > 0 && (confirm == null || !ways.Contains(confirm))) throw Refused(LinkingErrorCodes.NeedsConfirm);
        if ((await LinksAsync(change.Command, change.Cancel)).Any(link => link.Provider == login.Provider)) throw Refused(LinkingErrorCodes.OtherLogin);

        // The primary key decides between two accounts at one moment: the second one waits here for the commit of the first. Both hold only
        // their own player's lock and this one row, so they cannot wait in a circle. The row that has run out may be of any account.
        await using (var free = change.Command("DELETE FROM account_links WHERE provider = @provider AND subject = @subject AND kept_until <= now()"))
        {
            Name(free, login);
            await free.ExecuteNonQueryAsync(change.Cancel);
        }
        await using (var link = change.Command("INSERT INTO account_links (player_id, provider, subject) VALUES (@me, @provider, @subject) ON CONFLICT (provider, subject) DO NOTHING"))
        {
            Name(link, login);
            if (await link.ExecuteNonQueryAsync(change.Cancel) == 0) throw Refused(LinkingErrorCodes.LoginTaken);
        }
        await TellOthersAsync(change, phone, LinkNewsKind.Linked, login.Provider);
    }

    /// <summary>
    /// Takes the login of this provider off, and keeps it as a way back for some days (ruling R81). Only what came later than the login that
    /// confirms goes for good, also when it was only kept: so the owner gets rid of what a thief has linked, and never the other way round.
    /// The phone that asks stays, so a way in is left. If ever none were left, the database refuses the commit (last_way_in).
    /// </summary>
    public async Task UnlinkAsync(Change change, string provider, ProvenLogin confirm)
    {
        var days = rules.Terms.LinkWayBack ?? throw Refused(PrivacyErrorCodes.Closed);
        if (!(await LinksAsync(change.Command, change.Cancel)).Contains(confirm)) throw Refused(LinkingErrorCodes.NeedsConfirm);
        await using (var end = change.Command(
            """
            DELETE FROM account_links WHERE player_id = @me AND provider = @goes
                AND linked_no > (SELECT linked_no FROM account_links WHERE player_id = @me AND provider = @provider AND subject = @subject)
            """))
        {
            Name(end, confirm);
            end.Parameters.AddWithValue("goes", provider);
            if (await end.ExecuteNonQueryAsync(change.Cancel) > 0) return;
        }
        await using var keep = change.Command(
            "UPDATE account_links SET off_no = nextval('link_order'), kept_until = now() + @days WHERE player_id = @me AND provider = @provider AND kept_until IS NULL");
        keep.Parameters.AddWithValue("provider", provider);
        keep.Parameters.AddWithValue("days", days);
        if (await keep.ExecuteNonQueryAsync(change.Cancel) == 0) throw Refused(LinkingErrorCodes.NotLinked);
    }

    /// <summary>What was kept and has run out. It opens nothing any more, so this is only tidying up.</summary>
    internal static async Task<int> ForgetKeptAsync(Func<string, NpgsqlCommand> command, int most, CancellationToken cancel)
    {
        await using var forget = command(
            "DELETE FROM account_links WHERE (provider, subject) IN (SELECT provider, subject FROM account_links WHERE kept_until <= now() ORDER BY kept_until LIMIT @most FOR UPDATE SKIP LOCKED)");
        forget.Parameters.AddWithValue("most", most);
        return await forget.ExecuteNonQueryAsync(cancel);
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
        if (!isNew) return [];
        var ended = await SignOutForgottenAsync(change, phone);
        await TellOthersAsync(change, phone, LinkNewsKind.PhoneAdded, login.Provider);
        return ended;
    }

    /// <summary>
    /// If the login was taken off, it is linked again, and every login that was linked after that goes for good. Whoever took it off linked them, and
    /// two of one provider cannot be there. Changes nothing for one that is linked.
    /// </summary>
    /// <returns>False: it does not open this account.</returns>
    private static async Task<bool> ComeBackAsync(Change change, long phone, ProvenLogin login)
    {
        long since;
        await using (var find = change.Command($"SELECT off_no FROM account_links WHERE player_id = @me AND provider = @provider AND subject = @subject AND {Opens} FOR UPDATE"))
        {
            Name(find, login);
            var off = await find.ExecuteScalarAsync(change.Cancel);
            if (off is not long number) return off is DBNull;
            since = number;
        }
        var gone = new List<string>();
        await using (var undo = change.Command("DELETE FROM account_links WHERE player_id = @me AND linked_no > @since RETURNING provider, kept_until IS NULL"))
        {
            undo.Parameters.AddWithValue("since", since);
            await using var row = await undo.ExecuteReaderAsync(change.Cancel);
            while (await row.ReadAsync(change.Cancel))
                if (row.GetBoolean(1)) gone.Add(row.GetString(0));
        }
        await using (var back = change.Command("UPDATE account_links SET off_no = NULL, kept_until = NULL WHERE player_id = @me AND provider = @provider AND subject = @subject"))
        {
            Name(back, login);
            await back.ExecuteNonQueryAsync(change.Cancel);
        }
        foreach (var provider in gone) await TellOthersAsync(change, null, LinkNewsKind.Unlinked, provider);
        await TellOthersAsync(change, phone, LinkNewsKind.Linked, login.Provider);
        return true;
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
        var linked = (await LinksAsync(command, cancel)).Select(link => LoginMaker.ProviderOf(link.Provider)).ToHashSet();
        var kept = await KeptAsync(command, cancel);
        var who = await players.ReadAsync(command, player, cancel);
        var answer = rules.Access.Ask(Feature.Linking, who, clock.GetUtcNow());
        return new()
        {
            Providers = [.. LoginMaker.All.Select(maker => new LinkInfo { Provider = maker.Provider, IsLinked = linked.Contains(maker.Provider), IsOpen = proofs.IsOpen(maker.Provider), WayBackEndsAtMs = kept.TryGetValue(maker.Name, out var end) ? end : null })
                .Where(one => one.IsLinked || one.IsOpen)],
            LinkRefused = answer.Allows(Feature.Linking) ? null : PlayerAccess.Refusal(answer.Refused ?? AccessRefusal.Closed).Message,
            OtherPhones = await OthersAsync(command, phone, cancel),
            News = await NewsAsync(command, phone, cancel),
        };
    }

    internal static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private static async Task<IReadOnlyList<ProvenLogin>> LoginsAsync(Func<string, NpgsqlCommand> command, string which, CancellationToken cancel)
    {
        await using var read = command($"SELECT provider, subject FROM account_links WHERE player_id = @me AND {which} ORDER BY provider, linked_no");
        await using var row = await read.ExecuteReaderAsync(cancel);
        var logins = new List<ProvenLogin>();
        while (await row.ReadAsync(cancel)) logins.Add(new(row.GetString(0), row.GetString(1)));
        return logins;
    }

    /// <summary>For each provider, until when the last login that was taken off is kept.</summary>
    private static async Task<IReadOnlyDictionary<string, long>> KeptAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT provider, max(kept_until) FROM account_links WHERE player_id = @me AND kept_until > now() GROUP BY provider");
        await using var row = await read.ExecuteReaderAsync(cancel);
        var kept = new Dictionary<string, long>();
        while (await row.ReadAsync(cancel)) kept.Add(row.GetString(0), At(row, 1));
        return kept;
    }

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
