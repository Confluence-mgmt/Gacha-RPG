using System.Data;
using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.LinkEnding;
using Game.Server.Linking;
using Game.Server.Wallet;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Npgsql;

namespace Game.Server.Privacy;

[AsksNobody("these are rights that everybody has at any age, also while the account leaves",
    nameof(GetPrivacy), nameof(AnswerAge), nameof(SayCountry), nameof(SetSpendingLimit), nameof(GetDeletionWarning),
    nameof(DeleteAccount), nameof(KeepAccount), nameof(ExportData), nameof(GetExportPart))]
public sealed class PrivacyService(
    NpgsqlDataSource database, ChangeHandler changes, PrivacyRules rules, TimeProvider clock, PlayersWho players, AccountEraser eraser,
    DataExport export, IEnumerable<ILeavingAccount> leaving, ConnectionCountry country, ExportPlaces places, LinkPartners partners)
    : PlayerServiceBase<IPrivacyService>(changes), IPrivacyService
{
    private const int SaltBytes = 32;
    private const int FewestDifferentBytes = 8; // as for the secret of a device: a broken generator is no salt

    public async UnaryResult<PrivacyInfo> GetPrivacy() => await LookAsync(command => InfoAsync(command, clock.GetUtcNow(), Cancel));

    [Switch(StaysOpen = "a law asks for the age, and what a child may do hangs on it")]
    public async UnaryResult<PrivacyInfo> AnswerAge(AnswerAgeRequest request) => await StepAsync("Privacy.AnswerAge", request, async change =>
    {
        // The check sum of the request is stored beside its id. Without a salt the few months of a life could be tried out.
        if (request.Salt is not { Length: SaltBytes } salt || salt.Distinct().Count() < FewestDifferentBytes) throw RefusedException.BadRequest();
        var phone = request.PhoneSays is { } said ? Enum.IsDefined(said) ? (AgeBand)said : throw RefusedException.BadRequest() : (AgeBand?)null;
        var book = rules.Age ?? throw Refused(PrivacyErrorCodes.Closed);
        var now = clock.GetUtcNow();
        var mine = (await WhoAsync(change)).Age;
        var known = mine.JoinPhone(await PrivacyStore.DeviceBandAsync(change.Command, change.Cancel));
        var answer = book.Answer(known, new(request.Year, request.Month), now);
        // Younger because of what this device remembers of an account that is gone: no word about it, as with the phone's own
        // band. A refusal would tell what to type, and the question would come back for ever.
        var after = mine.Answer == null && answer.Refused == PrivacyRefusal.OlderThanBefore ? known : Done(answer);
        await PrivacyStore.SaveAsync(change, after.JoinPhone(phone));
        return await InfoAsync(change.Command, now, change.Cancel);
    });

    [Switch(StaysOpen = "a law of the country may close something, never open it")]
    public async UnaryResult<PrivacyInfo> SayCountry(SayCountryRequest request) => await StepAsync("Privacy.SayCountry", request, async change =>
    {
        var now = clock.GetUtcNow();
        if (rules.Terms.CountryCounts != null)
            await PrivacyStore.SaveAsync(change, rules.Regions.See((await WhoAsync(change)).Region, [CountryCodes.Read(request.StoreCountry), country.Now], now));
        return await InfoAsync(change.Command, now, change.Cancel);
    });

    [Switch(StaysOpen = "nobody waits until they may spend less")]
    public async UnaryResult<PrivacyInfo> SetSpendingLimit(SetSpendingLimitRequest request) => await StepAsync("Privacy.SetSpendingLimit", request, async change =>
    {
        var now = clock.GetUtcNow();
        var before = await PrivacyStore.SpendingAsync(change.Command, change.Cancel);
        var after = Done(rules.Spending.SetLimit(before, request.LimitCents, now));
        if (after.Raise != null && rules.Terms.RaiseWait == null) throw Refused(PrivacyErrorCodes.Closed);
        await PrivacyStore.SaveAsync(change, before, after);
        return await InfoAsync(change.Command, now, change.Cancel);
    });

    public async UnaryResult<DeletionWarningInfo> GetDeletionWarning(GetDeletionWarningRequest request) => await LookAsync(async command =>
        await WarningAsync(command, WayOf(request.Choice), Cancel));

    [Switch(StaysOpen = "a right of everybody, by law and by the rules of the stores")]
    public async UnaryResult<DeletionInfo> DeleteAccount(DeleteAccountRequest request) => await StepAsync("Privacy.DeleteAccount", request, async change =>
    {
        var way = WayOf(request.Choice);
        if (await ClosedAsync(change.Command, way, change.Cancel) is { } closed) throw Refused(closed);
        var now = clock.GetUtcNow();
        var losses = await LossesAsync(change.Command, change.Cancel);
        var state = Done(rules.Deletion.Ask((await WhoAsync(change)).Deletion, way, losses, PrivacyReplies.Seen(request.Seen, losses), now));

        foreach (var feature in leaving) await feature.AskedAsync(change);

        // With a payment under way the job does it, when that has ended or its time is over.
        if (state.IsFinal && rules.Deletion.Finish(state, losses.OpenPayments, now).Change is { } done)
        {
            var last = await DeletionAsync(change.Command, done, change.Cancel); // before the links go: afterwards nobody knows
            await eraser.EraseAsync(change.Command, now, change.Cancel);
            return last;
        }
        await PrivacyStore.SaveAsync(change, state);
        await LinkDesk.TellOthersAsync(change, await ThisPhoneAsync(change), LinkNewsKind.DeletionPlanned, "");
        return await DeletionAsync(change.Command, state, change.Cancel);
    }, request.Choice);

    [Switch(StaysOpen = "the wait of a deletion goes on during maintenance")]
    public async UnaryResult<DeletionInfo> KeepAccount(KeepAccountRequest request) => await StepAsync("Privacy.KeepAccount", request, async change =>
    {
        var kept = Done(rules.Deletion.TakeBack((await WhoAsync(change)).Deletion));
        await PrivacyStore.SaveAsync(change, kept);
        await LinkDesk.ForgetPlannedAsync(change);
        await LinkDesk.TellOthersAsync(change, await ThisPhoneAsync(change), LinkNewsKind.DeletionTakenBack, ""); // or a thief quietly keeps the account
        return await DeletionAsync(change.Command, kept, change.Cancel);
    });

    [Switch(StaysOpen = "a right of everybody, by law, with a time limit")]
    public async UnaryResult<ExportInfo> ExportData(ExportDataRequest request)
    {
        using var place = places.Take(); // before the change, so that nobody waits here with a connection
        return await StepAsync("Privacy.ExportData", request, async change =>
    {
        var every = rules.Terms.ExportEvery ?? throw Refused(PrivacyErrorCodes.Closed);
        var now = clock.GetUtcNow();
        if (await PrivacyStore.ExportAsync(change.Command, change.Cancel) is { } last && now < last.MadeAt + every) throw Refused(PrivacyErrorCodes.ExportTooSoon);
        var content = await export.MakeAsync(change.Command, change.PlayerId, now, change.Cancel);
        var id = Guid.NewGuid();
        await PrivacyStore.SaveExportAsync(change, id, now, content);
        return PrivacyReplies.Export(new(id, now, content.Length), every);
    });
    }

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
        where T : class => answer.Refused is { } reason ? throw Refused(CodeOf(reason)) : answer.Change!;

    private static string CodeOf(PrivacyRefusal reason) => reason switch
    {
        PrivacyRefusal.NoSuchMonth => PrivacyErrorCodes.NoSuchMonth,
        PrivacyRefusal.NotBornYet => PrivacyErrorCodes.NotBornYet,
        PrivacyRefusal.TooLongAgo => PrivacyErrorCodes.TooLongAgo,
        PrivacyRefusal.OlderThanBefore => PrivacyErrorCodes.AnsweredBefore,
        PrivacyRefusal.NoSuchLimit => PrivacyErrorCodes.NoSuchLimit,
        PrivacyRefusal.OverLimit => PrivacyErrorCodes.OverLimit,
        PrivacyRefusal.AlreadyCounted => PrivacyErrorCodes.PurchaseKnown,
        PrivacyRefusal.NotWarned => PrivacyErrorCodes.NotWarned,
        PrivacyRefusal.WarningChanged => PrivacyErrorCodes.WarningChanged,
        PrivacyRefusal.AlreadyAsked => PrivacyErrorCodes.DeletionRuns,
        PrivacyRefusal.NotAsked => PrivacyErrorCodes.NoDeletion,
        PrivacyRefusal.NoWayBack => PrivacyErrorCodes.NoWayBack,
        _ => throw new InvalidOperationException($"No answer for {reason}"), // NoSuchWay: WayOf. AlreadyDeleted: StepAsync
    };

    private static RefusedException Refused(string code) => new(StatusCode.FailedPrecondition, code);

    private DeletionWay WayOf(DeletionChoice choice) => choice switch
    {
        DeletionChoice.AfterWait => DeletionWay.AfterWait,
        DeletionChoice.Now => DeletionWay.Now,
        _ => throw Refused(PrivacyErrorCodes.NoSuchChoice),
    };

    /// <summary>
    /// Null: this way is open. At once is not while a login opens the account (ruling R94): the phone in a hand proves nothing, and nor
    /// does a sign-in there, which could be a thief's own.
    /// </summary>
    private async Task<string?> ClosedAsync(Func<string, NpgsqlCommand> command, DeletionWay way, CancellationToken cancel) => way switch
    {
        DeletionWay.AfterWait => rules.Terms.DeletionWait == null ? PrivacyErrorCodes.Closed : null,
        _ => (await LinkDesk.WaysInAsync(command, cancel)).Count > 0 ? PrivacyErrorCodes.HasLogin : null,
    };

    /// <summary>With what may be left at Apple and Google, which no deletion here ends by itself.</summary>
    private Task<DeletionInfo> DeletionAsync(Func<string, NpgsqlCommand> command, DeletionState state, CancellationToken cancel) =>
        partners.AddLinksAsync(PrivacyReplies.Deletion(state), command, cancel);

    private Task<long> ThisPhoneAsync(Change change) =>
        LinkDesk.ThisPhoneAsync(change.Command, SessionAuthentication.SessionHashOf(Context.CallContext.GetHttpContext()), change.Cancel);

    /// <summary>A change that brings PrivacyRefused with a refusal of ours.</summary>
    /// <param name="deletion">Not null: with the warning for this choice.</param>
    private Task<TAnswer> StepAsync<TRequest, TAnswer>(string call, TRequest request, Func<Change, Task<TAnswer>> step, DeletionChoice? deletion = null)
        where TRequest : IChangeRequest
    {
        return ChangeAsync(call, request, async change =>
        {
            // Deleted between the look at the session and the lock.
            if ((await WhoAsync(change)).Deletion.IsDone) throw RefusedException.NotLoggedIn();
            // Or signed out by another phone: a lost one must not make the account a child's or delete it while it waits.
            await ThisPhoneAsync(change);
            try
            {
                return await step(change);
            }
            catch (RefusedException e) when (e.Message.StartsWith("privacy_", StringComparison.Ordinal))
            {
                var more = new PrivacyRefused
                {
                    Now = await InfoAsync(change.Command, clock.GetUtcNow(), change.Cancel),
                    Warning = deletion is DeletionChoice.AfterWait or DeletionChoice.Now ? await WarningAsync(change.Command, WayOf(deletion.Value), change.Cancel) : null,
                };
                Context.CallContext.ResponseTrailers.Add(PrivacyRefused.Trailer, MessagePackSerializer.Serialize(more, Wire.Options));
                throw;
            }
        });
    }

    /// <summary>What DeleteAccount would answer now comes from the same rule.</summary>
    private async Task<DeletionWarningInfo> WarningAsync(Func<string, NpgsqlCommand> command, DeletionWay way, CancellationToken cancel)
    {
        var losses = await LossesAsync(command, cancel);
        var warning = rules.Deletion.Warn(losses, way);
        var running = (await players.ReadAsync(command, PlayerId, cancel)).Deletion;
        if (running.IsDone) throw RefusedException.NotLoggedIn();
        var refused = await ClosedAsync(command, way, cancel)
            ?? (rules.Deletion.Ask(running, way, losses, warning, clock.GetUtcNow()).Refused is { } reason ? CodeOf(reason) : null);
        var answer = PrivacyReplies.Warning(warning, refused, running);
        await partners.AddLinksAsync(answer.Running, command, cancel);
        return answer;
    }

    private Task<Who> WhoAsync(Change change) => players.ReadAsync(change.Command, change.PlayerId, change.Cancel);

    // In a change its own token, never that of the call.
    private async Task<PrivacyInfo> InfoAsync(Func<string, NpgsqlCommand> command, DateTimeOffset now, CancellationToken cancel)
    {
        var info = PrivacyReplies.Info(
            rules, await players.ReadAsync(command, PlayerId, cancel), await PrivacyStore.SpendingAsync(command, cancel), await PrivacyStore.ExportAsync(command, cancel), now);
        await partners.AddLinksAsync(info.Deletion, command, cancel);
        return info;
    }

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
