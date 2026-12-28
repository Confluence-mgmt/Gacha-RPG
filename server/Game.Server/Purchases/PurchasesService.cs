using System.Data;
using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Refunds;
using Grpc.Core;
using MagicOnion;
using MessagePack;
using Npgsql;

namespace Game.Server.Purchases;

[AsksNobody("a look, and the end of a start", nameof(GetPurchases), nameof(GetMyPurchases), nameof(CancelPurchase), nameof(SayPurchaseWaits))]
public sealed class PurchasesService(
    NpgsqlDataSource database, ChangeHandler changes, Stores stores, PurchaseStarts starts, PurchaseDesk desk, PurchaseTries tries, MyPurchases mine, ClosingJob closings, RefundJob refunds, ICallGate gate, TimeProvider clock, ILogger<PurchasesService> log)
    : PlayerServiceBase<IPurchasesService>(changes), IPurchasesService
{
    /// <summary>Apple's signed transaction with its certificates is a few thousand letters long, Google's token far less.</summary>
    private const int LongestProof = 20_000;

    public async UnaryResult<PurchasesInfo> GetPurchases(GetPurchasesRequest request)
    {
        if (request is null) throw RefusedException.BadRequest();
        await using var connection = await database.OpenConnectionAsync(Cancel);
        await using var view = await connection.BeginTransactionAsync(IsolationLevel.RepeatableRead, Cancel);
        return await starts.PageAsync(sql => new(sql, connection, view) { Parameters = { new("me", PlayerId) } }, PlayerId, request.Store, Cancel);
    }

    /// <summary>Open to everybody, whatever age, country or a deletion that runs say: it is about money that was paid.</summary>
    public async UnaryResult<MyPurchasesInfo> GetMyPurchases(GetMyPurchasesRequest request)
    {
        if (request is null || !MyPurchases.IsPlace(request.After)) throw RefusedException.BadRequest();
        await using var connection = await database.OpenConnectionAsync(Cancel);
        return await mine.PageAsync(sql => new(sql, connection) { Parameters = { new("me", PlayerId) } }, request.After, Cancel);
    }

    [Switch(Banner = nameof(StartPurchaseRequest.Banner))]
    [Asks(Feature.Purchase, Feature.PaidPull)]
    public async UnaryResult<PurchaseStarted> StartPurchase(StartPurchaseRequest request) => await StepAsync("Purchases.Start", request, request?.Store ?? default, async change =>
    {
        // A pull that is bought directly is closed by the switch of all summoning too.
        if (!string.IsNullOrEmpty(request!.Banner)) await gate.CheckAsync(new("Summon.Pull", null, request, Context.CallContext.ResponseTrailers), change);
        return await starts.StartAsync(change, request);
    });

    [Switch(StaysOpen = "it frees the limit of something that was not bought")]
    public async UnaryResult<PurchasesInfo> CancelPurchase(CancelPurchaseRequest request) => await StepAsync("Purchases.Cancel", request, request?.Store ?? default, async change =>
    {
        await starts.CancelAsync(change, request!.PurchaseId);
        return await starts.PageAsync(change.Command, change.PlayerId, request.Store, change.Cancel);
    });

    [Switch(StaysOpen = "the window of the store was open already")]
    public async UnaryResult<PurchasesInfo> SayPurchaseWaits(SayPurchaseWaitsRequest request) => await StepAsync("Purchases.Waits", request, request?.Store ?? default, async change =>
    {
        await starts.SayWaitsAsync(change, request!.PurchaseId);
        return await starts.PageAsync(change.Command, change.PlayerId, request.Store, change.Cancel);
    });

    [Switch(StaysOpen = "the money was taken already")]
    [Asks(Feature.Purchase, Feature.PaidPull)]
    public async UnaryResult<PurchaseReceipt> DeliverPurchase(DeliverPurchaseRequest request)
    {
        if (request?.Proof is not { Length: > 0 and <= LongestProof } proof || proof.Any(letter => letter is < '!' or > '~')) throw RefusedException.BadRequest();
        if (stores.Find(request.Store) == null) throw new RefusedException(StatusCode.FailedPrecondition, PurchasesErrorCodes.StoreOff);
        tries.Take(PlayerId);

        var asked = clock.GetUtcNow();
        var purchase = await AskStoreAsync(request.Store, proof); // before the change, which may ask nobody outside
        // Kept before the booking, so that no crash in between gives the whole of something of which a part was paid back.
        if (purchase.PaidBack > 0) await refunds.SayAsync(StoreRefund.OfShare(purchase.Key, purchase.PaidBack, asked), Cancel);
        var receipt = await ChangeAsync("Purchases.Deliver", request,
            change => PurchaseDesk.OwnerAsync(change.Command, purchase, change.Cancel),
            (mine, other) => desk.BookAsync(mine, other, request, purchase));
        if (receipt.Finish || receipt.Outcome == PurchaseOutcome.MoneyBack) closings.Wake();
        if (receipt.Finish) refunds.Wake(); // the store may have told of a refund before the app brought the purchase
        return receipt;
    }

    private async Task<StorePurchase> AskStoreAsync(PurchaseStore name, string proof)
    {
        StorePurchase? purchase;
        try
        {
            purchase = await stores.AskAsync(name, (store, cancel) => store.CheckAsync(proof, cancel), Cancel);
            if (purchase != null && !IsSane(purchase, name)) throw new StoreAwayException($"{name} said something that makes no sense");
        }
        catch (StoreAwayException e)
        {
            log.LogError(e, "A purchase of {Player} could not be checked. The app sends it again", PlayerId);
            throw new RefusedException(StatusCode.Unavailable, PurchasesErrorCodes.StoreAway);
        }
        if (purchase != null) return purchase;
        log.LogWarning("{Player} sent something to {Store} that is no purchase in this app. Nothing was given", PlayerId, name);
        throw PurchaseDesk.NotGood();
    }

    internal static bool IsSane(StorePurchase purchase, PurchaseStore name) =>
        purchase.Key.Store == name && IsWord(purchase.Key.Key, 1000) && IsWord(purchase.Product, 200)
        && purchase.State is StoreState.Paid or StoreState.Waits or StoreState.Over && purchase.Pieces is > 0 and <= 1000
        && purchase.PaidBack is >= 0 and < StoreRefund.Whole && (purchase.PaidBack == 0 || purchase.State == StoreState.Paid);

    private static bool IsWord(string? text, int most) => text is { Length: > 0 } && text.Length <= most && text.All(letter => letter is >= '!' and <= '~');

    /// <summary>A change that brings PurchasesRefused with a refusal of ours.</summary>
    private Task<TAnswer> StepAsync<TRequest, TAnswer>(string call, TRequest? request, PurchaseStore store, Func<Change, Task<TAnswer>> step)
        where TRequest : class, IChangeRequest => ChangeAsync(call, request ?? throw RefusedException.BadRequest(), async change =>
        {
            try
            {
                return await step(change);
            }
            catch (RefusedException e) when (e.Status == StatusCode.FailedPrecondition)
            {
                var more = new PurchasesRefused { Now = await starts.PageAsync(change.Command, change.PlayerId, store, change.Cancel) };
                Context.CallContext.ResponseTrailers.Add(PurchasesRefused.Trailer, MessagePackSerializer.Serialize(more, Wire.Options));
                throw;
            }
        });
}
