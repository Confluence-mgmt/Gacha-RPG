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
public sealed record StoredChoice(Guid Id, Guid Other, byte[] LoginHash, DateTimeOffset EndsAt);

/// <summary>
/// What a phone was shown (0027_account_choice.sql). The login that was proven is kept only as a hash that is good for nothing else, so the
/// player does not sign in twice for one choice.
/// </summary>
public sealed class ChoiceStore(PlayersWho players, PrivacyRules rules, IOptions<AccountChoiceSettings> settings, TimeProvider clock)
{
    /// <summary>In place of what this phone was shown before.</summary>
    public async Task<Guid> SaveAsync(Change change, long phone, Guid other, ProvenLogin login)
    {
        var id = Guid.NewGuid();
        await using var save = change.Command(
            """
            INSERT INTO account_choices (login_id, id, player_id, other_id, login_hash, ends_at)
            VALUES (@phone, @id, @me, @other, @hash, now() + make_interval(mins => @minutes))
            ON CONFLICT (login_id) DO UPDATE SET id = excluded.id, player_id = excluded.player_id, other_id = excluded.other_id,
                login_hash = excluded.login_hash, ends_at = excluded.ends_at
            """);
        save.Parameters.AddWithValue("phone", phone);
        save.Parameters.AddWithValue("id", id);
        save.Parameters.AddWithValue("other", other);
        save.Parameters.AddWithValue("hash", HashOf(id, login));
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
        await using var find = command("SELECT other_id, login_hash, ends_at FROM account_choices WHERE id = @id AND player_id = @me AND login_id = @phone AND ends_at > now()");
        find.Parameters.AddWithValue("id", id);
        find.Parameters.AddWithValue("phone", phone);
        await using var row = await find.ExecuteReaderAsync(cancel);
        return await row.ReadAsync(cancel) ? new(id, row.GetGuid(0), row.GetFieldValue<byte[]>(1), row.GetFieldValue<DateTimeOffset>(2)) : throw Refused(AccountChoiceErrorCodes.Over);
    }

    /// <summary>The login that was proven still opens the account that was shown. Else somebody has unlinked it, and maybe linked it elsewhere.</summary>
    /// <param name="command">With @me: the other account.</param>
    /// <returns>That login.</returns>
    public static async Task<ProvenLogin> NeedSameOwnerAsync(Func<string, NpgsqlCommand> command, StoredChoice choice, CancellationToken cancel) =>
        (await LinkDesk.LinksAsync(command, cancel)).FirstOrDefault(link => HashOf(choice.Id, link).AsSpan().SequenceEqual(choice.LoginHash))
            ?? throw Refused(AccountChoiceErrorCodes.Changed);

    /// <summary>
    /// What this phone knows about the age: what it says, and what the account that it is in has answered. Never that nobody has answered
    /// there yet: it is a guest of some minutes, and the other account would become a child's by it.
    /// </summary>
    /// <param name="command">With any @me.</param>
    public async Task<PlayerAgeBand?> AgeOfPhoneAsync(Func<string, NpgsqlCommand> command, Guid mine, PlayerAgeBand? says, CancellationToken cancel)
    {
        if (says is { } said && !Enum.IsDefined(said)) throw RefusedException.BadRequest();
        // Only the band: a correction by support does not travel (Privacy/README.md).
        var answer = (await players.ReadAsync(command, mine, cancel)).Age.Answer;
        return answer is not { } band ? says : says is { } phone && phone < (PlayerAgeBand)band ? phone : (PlayerAgeBand)band;
    }

    /// <summary>
    /// The rule of <see cref="LinkDesk.JoinAgeOfNewPhoneAsync"/> before anything is done: an existing link always opens its account, but no
    /// phone makes it a child's (ruling R81).
    /// </summary>
    /// <param name="command">With any @me.</param>
    /// <returns>Whether going on makes the other account younger.</returns>
    public async Task<bool> NeedAgeAsync(Func<string, NpgsqlCommand> command, Guid other, PlayerAgeBand? phone, CancellationToken cancel)
    {
        var who = await players.ReadAsync(command, other, cancel);
        var joined = who.Age.JoinPhone((AgeBand?)phone);
        if (joined.Band >= who.Age.Band) return false;
        return rules.Access.Ask(Feature.Linking, new(joined, who.Region, DeletionState.None), clock.GetUtcNow()).Refused == AccessRefusal.Age
            ? throw PlayerAccess.Refusal(AccessRefusal.Age) : true;
    }

    /// <summary>With the id in it, so that no two rows show that they are about one login.</summary>
    private static byte[] HashOf(Guid id, ProvenLogin login) =>
        SHA256.HashData([.. "account-choice"u8, .. id.ToByteArray(), .. Encoding.UTF8.GetBytes($"{login.Provider}\n{login.Subject}")]);

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);
}
