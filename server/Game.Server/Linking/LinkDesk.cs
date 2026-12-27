using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Linking;

/// <summary>What links and phones an account has, and every change of them. The SQL for 0025_links.sql, but for the numbers.</summary>
/// <remarks>All that take a <see cref="Change"/> run under the player's lock.</remarks>
public sealed class LinkDesk(PrivacyRules rules, PlayersWho players, LoginProofs proofs, IOptions<LinkingSettings> settings, IOptions<ServerSettings> server, TimeProvider clock)
{
    /// <summary>For each phone. Whoever has not looked for so long reads the newest.</summary>
    private const int MostNews = 20;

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

    /// <summary>Whose account a login opens. Null: nobody's.</summary>
    public static async Task<Guid?> OwnerAsync(Func<string, NpgsqlCommand> command, ProvenLogin login, CancellationToken cancel)
    {
        await using var find = command("SELECT player_id FROM account_links WHERE provider = @provider AND subject = @subject");
        Name(find, login);
        return await find.ExecuteScalarAsync(cancel) as Guid?;
    }

    /// <summary>The links of this account.</summary>
    public static async Task<IReadOnlyList<ProvenLogin>> LinksAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        await using var read = command("SELECT provider, subject FROM account_links WHERE player_id = @me ORDER BY provider");
        await using var row = await read.ExecuteReaderAsync(cancel);
        var links = new List<ProvenLogin>();
        while (await row.ReadAsync(cancel)) links.Add(new(row.GetString(0), row.GetString(1)));
        return links;
    }

    /// <param name="confirm">Another login that was proven with the same call.</param>
    /// <returns>False: it was linked already, and nothing changed.</returns>
    public static async Task<bool> LinkAsync(Change change, ProvenLogin login, ProvenLogin? confirm)
    {
        var links = await LinksAsync(change.Command, change.Cancel);
        if (links.Contains(login)) return false;
        // Before anything about the other account: whoever only holds the phone hears nothing more.
        if (links.Count > 0 && (confirm == null || !links.Contains(confirm))) throw Refused(LinkingErrorCodes.NeedsConfirm);
        if (links.Any(link => link.Provider == login.Provider)) throw Refused(LinkingErrorCodes.OtherLogin);

        // The unique index decides between two accounts at one moment: the second one waits here for the commit of the first. Both hold
        // only their own player's lock and one row here, so they cannot wait in a circle.
        await using var link = change.Command("INSERT INTO account_links (player_id, provider, subject) VALUES (@me, @provider, @subject) ON CONFLICT (provider, subject) DO NOTHING");
        Name(link, login);
        return await link.ExecuteNonQueryAsync(change.Cancel) == 1 ? true : throw Refused(LinkingErrorCodes.LoginTaken);
    }

    /// <summary>The phone that asks stays, so a way in is left. If ever none were left, the database refuses the commit (last_way_in).</summary>
    public static async Task UnlinkAsync(Change change, string provider, ProvenLogin confirm)
    {
        if (!(await LinksAsync(change.Command, change.Cancel)).Contains(confirm)) throw Refused(LinkingErrorCodes.NeedsConfirm);
        await using var unlink = change.Command("DELETE FROM account_links WHERE player_id = @me AND provider = @provider");
        unlink.Parameters.AddWithValue("provider", provider);
        if (await unlink.ExecuteNonQueryAsync(change.Cancel) == 0) throw Refused(LinkingErrorCodes.NotLinked);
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
    public async Task JoinAgeAsync(Change change, PlayerAgeBand? phoneSays)
    {
        var (now, joined) = await AgesAsync(change.Command, change.PlayerId, phoneSays, change.Cancel);
        if (joined.Band < now.Band) await PrivacyStore.SaveAsync(change, joined);
    }

    /// <summary>
    /// For signing in on a new phone. An existing link always opens its account (ruling R81): also when the account counts as a child's
    /// by now, or whoever finds the phone could answer the age question and lock the owner out, and also when it is about to be deleted,
    /// because the way to take that back is inside. Refused is only a phone that would itself make the account a child's.
    /// </summary>
    /// <param name="command">With @me: this player.</param>
    /// <returns>As young as the phone makes the account. Null: it stays as it is.</returns>
    public async Task<AgeState?> YoungerByNewPhoneAsync(Func<string, NpgsqlCommand> command, Guid player, PlayerAgeBand? phoneSays, CancellationToken cancel)
    {
        var (now, joined) = await AgesAsync(command, player, phoneSays, cancel);
        if (joined.Band >= now.Band) return null;
        var who = await players.ReadAsync(command, player, cancel);
        return rules.Access.Ask(Feature.Linking, who with { Age = joined, Deletion = DeletionState.None }, clock.GetUtcNow()).Refused == AccessRefusal.Age
            ? throw PlayerAccess.Refusal(AccessRefusal.Age) : joined;
    }

    /// <summary>The same rule, and what comes of it is saved.</summary>
    public async Task JoinAgeOfNewPhoneAsync(Change change, PlayerAgeBand? phoneSays)
    {
        if (await YoungerByNewPhoneAsync(change.Command, change.PlayerId, phoneSays, change.Cancel) is { } joined) await PrivacyStore.SaveAsync(change, joined);
    }

    /// <param name="command">With @me. In a change, or in a transaction with one view.</param>
    public async Task<LinksInfo> InfoAsync(Func<string, NpgsqlCommand> command, Guid player, long phone, CancellationToken cancel)
    {
        var linked = (await LinksAsync(command, cancel)).Select(link => LoginMaker.ProviderOf(link.Provider)).ToHashSet();
        var who = await players.ReadAsync(command, player, cancel);
        var answer = rules.Access.Ask(Feature.Linking, who, clock.GetUtcNow());
        return new()
        {
            Providers = [.. LoginMaker.All.Select(maker => new LinkInfo { Provider = maker.Provider, IsLinked = linked.Contains(maker.Provider), IsOpen = proofs.IsOpen(maker.Provider) })
                .Where(one => one.IsLinked || one.IsOpen)],
            LinkRefused = answer.Allows(Feature.Linking) ? null : PlayerAccess.Refusal(answer.Refused ?? AccessRefusal.Closed).Message,
            OtherPhones = await OthersAsync(command, phone, cancel),
            News = await NewsAsync(command, phone, cancel),
        };
    }

    internal static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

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
