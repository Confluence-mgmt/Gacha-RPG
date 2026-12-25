using System.Data;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Wallet;
using Grpc.Core;
using MagicOnion;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Privacy;

[AsksNobody("these are rights that everybody has at any age, also while the account leaves",
    nameof(GetPrivacy), nameof(AnswerAge), nameof(SayCountry), nameof(SetSpendingLimit), nameof(GetDeletionWarning),
    nameof(DeleteAccount), nameof(KeepAccount), nameof(ExportData), nameof(GetExportPart))]
public sealed class PrivacyService(
    NpgsqlDataSource database, ChangeHandler changes, PrivacyRules rules, TimeProvider clock, PlayersWho players, AccountEraser eraser,
    DataExport export, IEnumerable<ILeavingAccount> leaving, IOptions<PrivacySettings> settings, ILogger<PrivacyService> log)
    : PlayerServiceBase<IPrivacyService>(changes), IPrivacyService
{
    private const int SaltBytes = 32;
    private const int FewestDifferentBytes = 8; // as for the secret of a device: a broken generator is no salt

    public async UnaryResult<PrivacyInfo> GetPrivacy() => await LookAsync(command => InfoAsync(command, clock.GetUtcNow(), Cancel));

    public async UnaryResult<PrivacyInfo> AnswerAge(AnswerAgeRequest request) => await ChangeAsync("Privacy.AnswerAge", request, async change =>
    {
        // The check sum of the request is stored beside its id. Without a salt the few months of a life could be tried out.
        if (request.Salt is not { Length: SaltBytes } salt || salt.Distinct().Count() < FewestDifferentBytes) throw RefusedException.BadRequest();
        var phone = request.PhoneSays is { } said ? Enum.IsDefined(said) ? (AgeBand)said : throw RefusedException.BadRequest() : (AgeBand?)null;
        var book = rules.Age ?? throw Refused(PrivacyErrorCodes.Closed);
        var now = clock.GetUtcNow();
        var before = (await WhoAsync(change)).Age.Join(await PrivacyStore.DeviceAgeAsync(change));
        await PrivacyStore.SaveAsync(change, Done(book.Answer(before, new(request.Year, request.Month), now)).JoinPhone(phone));
        return await InfoAsync(change.Command, now, change.Cancel);
    });

    public async UnaryResult<PrivacyInfo> SayCountry(SayCountryRequest request) => await ChangeAsync("Privacy.SayCountry", request, async change =>
    {
        var now = clock.GetUtcNow();
        if (rules.Terms.CountryCounts != null)
            await PrivacyStore.SaveAsync(change, rules.Regions.See((await WhoAsync(change)).Region, [CountryCodes.Read(request.StoreCountry), CountryCodes.Read(CountryOfConnection())], now));
        return await InfoAsync(change.Command, now, change.Cancel);
    });

    public async UnaryResult<PrivacyInfo> SetSpendingLimit(SetSpendingLimitRequest request) => await ChangeAsync("Privacy.SetSpendingLimit", request, async change =>
    {
        var now = clock.GetUtcNow();
        var before = await PrivacyStore.SpendingAsync(change.Command, change.Cancel);
        var after = Done(rules.Spending.SetLimit(before, request.LimitCents, now));
        if (after.Raise != null && rules.Terms.RaiseWait == null) throw Refused(PrivacyErrorCodes.Closed);
        await PrivacyStore.SaveAsync(change, before, after);
        return await InfoAsync(change.Command, now, change.Cancel);
    });

    public async UnaryResult<DeletionWarningInfo> GetDeletionWarning(GetDeletionWarningRequest request) => await LookAsync(async command =>
        PrivacyReplies.Warning(rules.Deletion.Warn(await LossesAsync(command, Cancel), WayOf(request.Choice))));

    public async UnaryResult<DeletionInfo> DeleteAccount(DeleteAccountRequest request) => await ChangeAsync("Privacy.DeleteAccount", request, async change =>
    {
        var way = WayOf(request.Choice);
        var now = clock.GetUtcNow();
        var losses = await LossesAsync(change.Command, change.Cancel);
        var state = Done(rules.Deletion.Ask((await WhoAsync(change)).Deletion, way, losses, PrivacyReplies.Seen(request.Seen), now));

        if (leaving.All(feature => feature.Ends != ILeavingAccount.Friendships))
            log.LogWarning("An account is about to be deleted, and nothing ends its friendships: no ILeavingAccount for {Ends}", ILeavingAccount.Friendships);
        foreach (var feature in leaving) await feature.AskedAsync(change);

        // With a payment under way the job does it, when that has ended or its time is over.
        if (state.IsFinal && rules.Deletion.Finish(state, losses.OpenPayments, now).Change is { } done)
        {
            await eraser.EraseAsync(change.Command, now, change.Cancel);
            return PrivacyReplies.Deletion(done);
        }
        await PrivacyStore.SaveAsync(change, state);
        return PrivacyReplies.Deletion(state);
    });

    public async UnaryResult<DeletionInfo> KeepAccount(KeepAccountRequest request) => await ChangeAsync("Privacy.KeepAccount", request, async change =>
    {
        var kept = Done(rules.Deletion.TakeBack((await WhoAsync(change)).Deletion));
        await PrivacyStore.SaveAsync(change, kept);
        return PrivacyReplies.Deletion(kept);
    });

    public async UnaryResult<ExportInfo> ExportData(ExportDataRequest request) => await ChangeAsync("Privacy.ExportData", request, async change =>
    {
        var every = rules.Terms.ExportEvery ?? throw Refused(PrivacyErrorCodes.Closed);
        var now = clock.GetUtcNow();
        if (await PrivacyStore.ExportAsync(change.Command, change.Cancel) is { } last && now < last.MadeAt + every) throw Refused(PrivacyErrorCodes.ExportTooSoon);
        var content = await export.MakeAsync(change.Command, change.PlayerId, now, change.Cancel);
        var id = Guid.NewGuid();
        await PrivacyStore.SaveExportAsync(change, id, now, content);
        return PrivacyReplies.Export(new(id, now, content.Length), every);
    });

    public async UnaryResult<ExportPart> GetExportPart(GetExportPartRequest request) => await LookAsync(async command =>
    {
        // The job that drops an old one may be late.
        if (rules.Terms.ExportEvery is not { } every || request.Part is < 0 or > int.MaxValue / PrivacyReplies.PartBytes - 1) throw RefusedException.NotFound();
        await using var read = command(
            """
            SELECT substring(content FROM @from FOR @count) FROM privacy_exports
            WHERE player_id = @me AND id = @id AND made_at > @since AND octet_length(content) >= @from
            """);
        read.Parameters.AddWithValue("from", (request.Part * PrivacyReplies.PartBytes) + 1); // Postgres counts from 1
        read.Parameters.AddWithValue("count", PrivacyReplies.PartBytes);
        read.Parameters.AddWithValue("id", request.Id);
        read.Parameters.AddWithValue("since", (clock.GetUtcNow() - every).ToUniversalTime());
        return new ExportPart { Content = await read.ExecuteScalarAsync(Cancel) as byte[] ?? throw RefusedException.NotFound() };
    });

    /// <summary>What the rules decided, or the refusal for the app.</summary>
    internal static T Done<T>(PrivacyAnswer<T> answer)
        where T : class => answer.Refused switch
        {
            null => answer.Change!,
            PrivacyRefusal.NoSuchMonth => throw Refused(PrivacyErrorCodes.NoSuchMonth),
            PrivacyRefusal.NotBornYet => throw Refused(PrivacyErrorCodes.NotBornYet),
            PrivacyRefusal.TooLongAgo => throw Refused(PrivacyErrorCodes.TooLongAgo),
            PrivacyRefusal.OlderThanBefore => throw Refused(PrivacyErrorCodes.AnsweredBefore),
            PrivacyRefusal.NoSuchLimit => throw Refused(PrivacyErrorCodes.NoSuchLimit),
            PrivacyRefusal.OverLimit => throw Refused(PrivacyErrorCodes.OverLimit),
            PrivacyRefusal.AlreadyCounted => throw Refused(PrivacyErrorCodes.PurchaseKnown),
            PrivacyRefusal.NotWarned => throw Refused(PrivacyErrorCodes.NotWarned),
            PrivacyRefusal.WarningChanged => throw Refused(PrivacyErrorCodes.WarningChanged),
            PrivacyRefusal.AlreadyAsked => throw Refused(PrivacyErrorCodes.DeletionRuns),
            PrivacyRefusal.NotAsked => throw Refused(PrivacyErrorCodes.NoDeletion),
            PrivacyRefusal.NoWayBack => throw Refused(PrivacyErrorCodes.NoWayBack),
            var other => throw new InvalidOperationException($"No answer for {other}"), // NoSuchWay: WayOf. AlreadyDeleted: nobody is logged in
        };

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private DeletionWay WayOf(DeletionChoice choice) => choice switch
    {
        DeletionChoice.AfterWait when rules.Terms.DeletionWait == null => throw Refused(PrivacyErrorCodes.Closed),
        DeletionChoice.AfterWait => DeletionWay.AfterWait,
        DeletionChoice.Now => DeletionWay.Now,
        _ => throw Refused(PrivacyErrorCodes.NoSuchChoice),
    };

    /// <summary>Null when nobody says it. The country that the phone names never counts alone.</summary>
    private string? CountryOfConnection() => settings.Value.CountryHeader is { Length: > 0 } header
        ? Context.CallContext.GetHttpContext().Request.Headers[header] is [var one] ? one : null
        : null;

    private Task<Who> WhoAsync(Change change) => players.ReadAsync(change.Command, change.PlayerId, change.Cancel);

    // In a change its own token, never that of the call.
    private async Task<PrivacyInfo> InfoAsync(Func<string, NpgsqlCommand> command, DateTimeOffset now, CancellationToken cancel) => PrivacyReplies.Info(
        rules, await players.ReadAsync(command, PlayerId, cancel), await PrivacyStore.SpendingAsync(command, cancel), await PrivacyStore.ExportAsync(command, cancel), now);

    private async Task<Losses> LossesAsync(Func<string, NpgsqlCommand> command, CancellationToken cancel)
    {
        Balances wallet;
        await using (var read = command("SELECT item, amount FROM wallet WHERE player_id = @me")) wallet = PlayerWallet.ToReply(await PlayerWallet.ReadAsync(read, cancel));
        var open = (await PrivacyStore.SpendingAsync(command, cancel)).Purchases.Count(purchase => purchase.Step == PurchaseStep.Open);
        var losses = new Losses(wallet.CrystalsPaid, wallet.CrystalsFree, 0, open, false);
        foreach (var feature in leaving) losses = await feature.LosesAsync(command, losses, cancel);
        return losses;
    }

    /// <summary>Only reads, all of it at one moment.</summary>
    private async Task<T> LookAsync<T>(Func<Func<string, NpgsqlCommand>, Task<T>> look)
    {
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        return await look(sql => new(sql, connection, view) { Parameters = { new("me", PlayerId) } });
    }
}
