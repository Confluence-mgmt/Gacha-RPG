using System.Security.Cryptography;
using System.Text;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Linking;
using Game.Server.Privacy;
using Grpc.Core;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.AccountChoice;

/// <param name="Other">The account that was shown beside the own one.</param>
/// <param name="YoungerTo">As young as the player was told that going on makes the other account. Null: nothing was said.</param>
public sealed record StoredChoice(Guid Id, Guid Other, byte[] LoginHash, DateTimeOffset EndsAt, AgeBand? YoungerTo);

/// <summary>
/// What a phone was shown (0027_account_choice.sql). The login that was proven is kept only as a hash that is good for nothing else, so the
/// player does not sign in twice for one choice.
/// </summary>
public sealed class ChoiceStore(LinkDesk desk, PlayersWho players, PrivacyRules rules, IOptions<AccountChoiceSettings> settings, TimeProvider clock)
{
    /// <summary>In place of what this phone was shown before.</summary>
    public async Task<Guid> SaveAsync(Change change, long phone, Guid other, ProvenLogin login, AgeState? younger)
    {
        var id = Guid.NewGuid();
        await using var save = change.Command(
            """
            INSERT INTO account_choices (login_id, id, player_id, other_id, login_hash, younger_to, ends_at)
            VALUES (@phone, @id, @me, @other, @hash, @younger, now() + make_interval(mins => @minutes))
            ON CONFLICT (login_id) DO UPDATE SET id = excluded.id, player_id = excluded.player_id, other_id = excluded.other_id,
                login_hash = excluded.login_hash, younger_to = excluded.younger_to, ends_at = excluded.ends_at
            """);
        save.Parameters.AddWithValue("phone", phone);
        save.Parameters.AddWithValue("id", id);
        save.Parameters.AddWithValue("other", other);
        save.Parameters.AddWithValue("hash", HashOf(id, login));
        save.Parameters.AddWithValue("younger", NpgsqlTypes.NpgsqlDbType.Smallint, younger is { } age ? (short)age.Band : DBNull.Value);
        save.Parameters.AddWithValue("minutes", settings.Value.ChoiceMinutes);
        await save.ExecuteNonQueryAsync(change.Cancel);
        return id;
    }

    /// <summary>The login opens nothing else, so an older look of this phone is over too.</summary>
    public static async Task ForgetAsync(Change change, long phone)
    {
        await using var forget = change.Command("DELETE FROM account_choices WHERE player_id = @me AND login_id = @phone");
        forget.Parameters.AddWithValue("phone", phone);
        await forget.ExecuteNonQueryAsync(change.Cancel);
    }

    /// <summary>Which account the choice names, to lock it. It says nothing about whether the choice still holds.</summary>
    public static async Task<Guid?> OtherOfAsync(Change change, Guid id)
    {
        await using var find = change.Command("SELECT other_id FROM account_choices WHERE id = @id AND player_id = @me");
        find.Parameters.AddWithValue("id", id);
        return await find.ExecuteScalarAsync(change.Cancel) as Guid?;
    }

    /// <param name="command">With @me: the account that this phone is in.</param>
    /// <exception cref="RefusedException">It is over, or of another phone.</exception>
    public static async Task<StoredChoice> NeedAsync(Func<string, NpgsqlCommand> command, long phone, Guid id, CancellationToken cancel)
    {
        await using var find = command("SELECT other_id, login_hash, ends_at, younger_to FROM account_choices WHERE id = @id AND player_id = @me AND login_id = @phone AND ends_at > now()");
        find.Parameters.AddWithValue("id", id);
        find.Parameters.AddWithValue("phone", phone);
        await using var row = await find.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? new(id, row.GetGuid(0), row.GetFieldValue<byte[]>(1), row.GetFieldValue<DateTimeOffset>(2), row.IsDBNull(3) ? null : (AgeBand)row.GetInt16(3)) : throw Refused(AccountChoiceErrorCodes.Over);
    }

    /// <summary>The login that was proven still opens the account that was shown. Else it was taken off for good or its days are over, and maybe it is linked elsewhere.</summary>
    /// <param name="command">With @me: the other account.</param>
    /// <returns>That login.</returns>
    public static async Task<ProvenLogin> NeedSameOwnerAsync(Func<string, NpgsqlCommand> command, StoredChoice choice, CancellationToken cancel) =>
        (await LinkDesk.WaysInAsync(command, cancel)).FirstOrDefault(link => HashOf(choice.Id, link).AsSpan().SequenceEqual(choice.LoginHash))
            ?? throw Refused(AccountChoiceErrorCodes.Changed);

    /// <summary>
    /// What this phone knows about the age, for the other account: what it says, what the own account has answered, and what the server
    /// remembers for its phones of accounts that are gone. The new secret for the other account is unknown to the server, so
    /// <see cref="LinkDesk"/> could not find that by itself. Null when nobody was asked yet: that is a guest of some minutes and no child.
    /// </summary>
    /// <param name="command">With @me: the own account.</param>
    public async Task<PlayerAgeBand?> AgeOfPhoneAsync(Func<string, NpgsqlCommand> command, Guid mine, PlayerAgeBand? says, CancellationToken cancel)
    {
        if (says is { } said && !Enum.IsDefined(said)) throw RefusedException.BadRequest();
        // A correction by support holds in the own account against what is remembered. Only its band goes along, as with a phone that is signed out.
        var known = (PlayerAgeBand?)(await desk.AgesAsync(command, mine, null, cancel)).Joined.Answer;
        return known is not { } own || says < own ? says : own;
    }

    /// <summary>
    /// The question of <see cref="LinkDesk.JoinAgeOfNewPhoneAsync"/> before anything is done, with the same ages: an existing link always opens
    /// its account, but no phone makes it a child's (ruling R81).
    /// </summary>
    /// <param name="command">With @me: the other account.</param>
    /// <returns>As young as going on makes the other account. Null: it stays as it is.</returns>
    public async Task<AgeState?> NeedAgeAsync(Func<string, NpgsqlCommand> command, Guid other, PlayerAgeBand? phone, CancellationToken cancel)
    {
        var (now, joined) = await desk.AgesAsync(command, other, phone, cancel);
        if (joined.Band >= now.Band) return null;
        var who = await players.ReadAsync(command, other, cancel);
        return rules.Access.Ask(Feature.Linking, who with { Age = joined, Deletion = DeletionState.None }, clock.GetUtcNow()).Refused == AccessRefusal.Age
            ? throw PlayerAccess.Refusal(AccessRefusal.Age) : joined;
    }

    /// <summary>How young the player was told that the other account becomes. If it would become younger than that, everything is shown anew.</summary>
    public static void NeedSaid(StoredChoice choice, AgeState? younger)
    {
        if (younger is { } age && !(age.Band >= choice.YoungerTo)) throw Refused(AccountChoiceErrorCodes.Changed);
    }

    /// <summary>With the id in it, so that no two rows show that they are about one login.</summary>
    private static byte[] HashOf(Guid id, ProvenLogin login) =>
        SHA256.HashData([.. "account-choice"u8, .. id.ToByteArray(), .. Encoding.UTF8.GetBytes($"{login.Provider}\n{login.Subject}")]);

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);
}
