using System.Net;
using Game.Contracts;
using Game.Server.Purchases;
using Google;
using Google.Apis.AndroidPublisher.v3;
using Google.Apis.AndroidPublisher.v3.Data;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Http;
using Google.Apis.Requests;
using Google.Apis.Services;
using Microsoft.Extensions.Options;
using IHttpClientFactory = Google.Apis.Http.IHttpClientFactory;

namespace Game.Server.StoreGoogle;

/// <summary>
/// Google Play, asked with Google's own client. Only what its pages describe counts as an answer: everything else is thrown, which the
/// callers take as "later". Which pages these are, and what is not on them: README.md.
/// </summary>
public sealed class GoogleStore : IStore, IDisposable
{
    /// <summary>The longest that the book can hold as a key.</summary>
    private const int MostLetters = 1000;

    private const string Paid = "PURCHASED", Waits = "PENDING", Over = "CANCELLED", Consumed = "CONSUMPTION_STATE_CONSUMED";

    /// <summary>
    /// With these Google says that a token is none of this app. They stand on no page of it. A reason that is not here is "later", which
    /// gives nothing either.
    /// </summary>
    private static readonly (HttpStatusCode Status, string Reason)[] NoSuchToken =
        [(HttpStatusCode.BadRequest, "invalid"), (HttpStatusCode.NotFound, "purchaseTokenNotFound"), (HttpStatusCode.Gone, "purchaseTokenNoLongerValid")];

    private readonly AndroidPublisherService google, pages;
    private readonly string package;
    private readonly TimeProvider clock;
    private readonly ILogger<GoogleStore> log;

    public GoogleStore(IOptions<GoogleSettings> settings, IOptions<PurchasesSettings> purchases, TimeProvider clock, ILogger<GoogleStore> log)
    {
        (package, this.clock, this.log) = (settings.Value.Package, clock, log);
        google = Within(purchases.Value.StoreSeconds);
        pages = Within(purchases.Value.PageSeconds);

        AndroidPublisherService Within(int seconds) => new(GoogleWay.To(settings.Value, TimeSpan.FromSeconds(seconds), AndroidPublisherService.Scope.Androidpublisher));
    }

    public PurchaseStore Store => PurchaseStore.Google;

    public bool GivesMoneyBack => true;

    public Task<StorePurchase?> LookAsync(string key, bool sandbox, CancellationToken cancel) => CheckAsync(key, cancel);

    public async Task<StorePurchase?> CheckAsync(string proof, CancellationToken cancel)
    {
        // "." and ".." are no names in an address but steps in it: they would ask Google something else.
        if (proof.Length > MostLetters || proof is "." or "..") return null;
        ProductPurchaseV2 said;
        try
        {
            said = await LookAsync(proof, cancel);
        }
        catch (GoogleSaidNoException e) when (NoSuchToken.Contains((e.Status, e.Reason)))
        {
            return null;
        }

        var line = LineOf(said);
        var (state, pieces) = (StateOf(said), line.ProductOfferDetails?.Quantity ?? 1); // the older page: "If not present, the quantity is 1"
        if (pieces < 1) throw new GoogleTroubleException("names a purchase of no pieces");
        int? some = null;
        // What was paid back piece by piece. The book gives all of them and Refunds/ takes these again, so that they come back if Google takes
        // the refund back. Without an order nobody paid, so nothing can be paid back either.
        if (state == StoreState.Paid && !string.IsNullOrEmpty(said.OrderId) && line.ProductOfferDetails?.RefundableQuantity is { } left)
        {
            if (left < 0 || left > pieces) throw new GoogleTroubleException("names more pieces to pay back than were bought");
            if (left == 0) state = StoreState.Over;
            else if (left < pieces) some = left;
        }
        return new(new(PurchaseStore.Google, said.TestPurchaseContext != null, proof), state, line.ProductId, pieces, IdOf(said.ObfuscatedExternalAccountId), PaidAt(said, state)) { PiecesLeft = some };
    }

    /// <summary>
    /// The voided purchases of the last 30 days: whatever was cancelled, paid back or charged back, also piece by piece. It names a purchase and
    /// says nothing that counts: whoever hears it asks about that one.
    /// </summary>
    /// <param name="page">Null: the first one. Afterwards Google does not look at the times any more.</param>
    /// <returns>Each with a word of its own, which is the same when it is asked again, and whether it counts for the pause.</returns>
    public async Task<(List<(string Token, string Word, DateTimeOffset At, bool Asked)> Voided, string? Next)> VoidedAsync(DateTimeOffset from, DateTimeOffset to, string? page, CancellationToken cancel)
    {
        var request = pages.Purchases.Voidedpurchases.List(package);
        (request.StartTime, request.EndTime, request.Type, request.Token, request.IncludeQuantityBasedPartialRefund) = (from.ToUnixTimeMilliseconds(), to.ToUnixTimeMilliseconds(), 0, page, true);
        var said = await AskAsync("list", request, cancel);
        var voided = new List<(string, string, DateTimeOffset, bool)>();
        foreach (var one in said.VoidedPurchases ?? [])
        {
            if (one.PurchaseToken is not { Length: > 0 and <= MostLetters } token || token.Any(letter => letter is < '!' or > '~') || one.VoidedTimeMillis is not (>= 0 and < 253_402_300_800_000 and var at))
                throw new GoogleTroubleException("lists a voided purchase without a name or a time");
            voided.Add((token, $"{at}:{one.VoidedQuantity ?? 0}", DateTimeOffset.FromUnixTimeMilliseconds(at), IsAsked(one.VoidedSource, one.VoidedReason)));
        }
        return (voided, said.TokenPagination?.NextPageToken is { Length: > 0 } next ? next : null);
    }

    /// <summary>
    /// Whether the refund counts for the pause (ruling R109). Every one does, whoever began it: Google writes many that a player wanted as its own. The one
    /// exception is what we gave back ourselves: the developer (voidedSource 1), for "other", "not received" or "defective" (voidedReason 0, 2, 3).
    /// A number that is missing or new excuses nobody.
    /// </summary>
    internal static bool IsAsked(int? source, int? reason) => (source, reason) is not (1, 0 or 2 or 3);

    /// <summary>
    /// By the token in the order. Whether it was a test does not stand there, and the purchase itself cannot be asked for ever: so both, of which
    /// the book has one at most.
    /// </summary>
    public async Task<IReadOnlyList<StoreKey>> FindOrderAsync(string order, CancellationToken cancel)
    {
        Order said;
        try
        {
            said = await AskAsync("order", google.Orders.Get(package, order), cancel);
        }
        catch (GoogleSaidNoException e) when (e.Status is HttpStatusCode.NotFound or HttpStatusCode.BadRequest)
        {
            return [];
        }
        if (said.OrderId != order || string.IsNullOrEmpty(said.PurchaseToken)) throw new GoogleTroubleException("answered with another order, or without its token");
        return [new(PurchaseStore.Google, false, said.PurchaseToken), new(PurchaseStore.Google, true, said.PurchaseToken)];
    }

    /// <summary>Consuming tells Google too that the purchase arrived, and the player can buy the same again.</summary>
    public async Task CloseAsync(StoreKey purchase, string product, CancellationToken cancel)
    {
        var said = await LookAsync(purchase.Key, cancel);
        var line = LineOf(said, product);
        switch (StateOf(said))
        {
            case StoreState.Over:
                log.LogWarning("Google took a purchase of {Product} back before it was told that it had arrived. Nothing is left to close", product);
                return;
            case StoreState.Paid when line.ProductOfferDetails?.ConsumptionState == Consumed:
                return; // by an earlier try whose answer was lost, or by the app
            case StoreState.Paid:
                await TellAsync("consume", google.Purchases.Products.Consume(package, product, purchase.Key), cancel);
                return;
            default:
                throw new GoogleTroubleException("says that a purchase waits which was paid before");
        }
    }

    public async Task GiveMoneyBackAsync(StoreKey purchase, string product, CancellationToken cancel)
    {
        var said = await LookAsync(purchase.Key, cancel);
        LineOf(said, product);
        switch (StateOf(said))
        {
            case StoreState.Over: return;
            case StoreState.Waits: throw new GoogleTroubleException("says that a purchase waits which was paid before");
        }
        if (string.IsNullOrEmpty(said.OrderId))
        {
            // A promo code or a gift of Google's. Nobody paid, and Google takes back by itself what is not consumed in three days.
            log.LogWarning("A purchase of {Product} at Google that is refused has no order, so there is no money to give back", product);
            return;
        }

        var order = await AskAsync("order", google.Orders.Get(package, said.OrderId), cancel);
        if (order.OrderId != said.OrderId || order.PurchaseToken is { } token && token != purchase.Key) throw new GoogleTroubleException("answered with the order of another purchase");
        switch (order.State)
        {
            case "REFUNDED" or "CANCELED": return;
            case "PROCESSED" or "PARTIALLY_REFUNDED":
                var refund = google.Orders.Refund(package, said.OrderId);
                refund.Revoke = true;
                await TellAsync("refund", refund, cancel);
                return;
            default: throw new GoogleTroubleException("names no state of an order in which money can go back"); // or it is on its way
        }
    }

    public void Dispose()
    {
        google.Dispose();
        pages.Dispose();
    }

    private Task<ProductPurchaseV2> LookAsync(string token, CancellationToken cancel) => AskAsync("look", google.Purchases.Productsv2.Getproductpurchasev2(package, token), cancel);

    private static StoreState StateOf(ProductPurchaseV2 said) => said.PurchaseStateContext?.PurchaseState switch
    {
        Paid => StoreState.Paid,
        Waits => StoreState.Waits,
        Over => StoreState.Over,
        _ => throw new GoogleTroubleException("names no state of the purchase that we know"),
    };

    /// <param name="product">What it must be, if that is known.</param>
    private static ProductLineItem LineOf(ProductPurchaseV2 said, string? product = null)
    {
        if (said.ProductLineItem is not { Count: 1 } lines || string.IsNullOrEmpty(lines[0]?.ProductId)) throw new GoogleTroubleException("does not name exactly one product");
        return product == null || lines[0].ProductId == product ? lines[0] : throw new GoogleTroubleException("names another product than before");
    }

    private static Guid? IdOf(string? text) => string.IsNullOrEmpty(text) ? null : Guid.TryParse(text, out var id) ? id : Guid.Empty;

    /// <summary>When it became paid, which is when Google's three days begin. What is not paid has no such time.</summary>
    private DateTimeOffset PaidAt(ProductPurchaseV2 said, StoreState state)
    {
        if (state != StoreState.Paid) return clock.GetUtcNow();
        try
        {
            if (said.PurchaseCompletionTimeDateTimeOffset is { } at) return at;
        }
        catch (FormatException)
        {
            // Below.
        }
        throw new GoogleTroubleException("does not say when it was paid");
    }

    /// <summary>For what Google answers with an empty body. A page of something in between is no yes.</summary>
    private static async Task TellAsync(string what, ClientServiceRequest<string> request, CancellationToken cancel)
    {
        if ((await AskAsync(what, request, cancel)).Trim() is not ("" or "{}")) throw new GoogleTroubleException($"answered a {what} with something");
    }

    /// <summary>Nothing of the error goes on but its kind: the client puts the answer and the address into it, and those hold the token.</summary>
    internal static async Task<T> AskAsync<T>(string what, ClientServiceRequest<T> request, CancellationToken cancel) where T : class
    {
        try
        {
            return await request.ExecuteAsync(cancel) ?? throw new GoogleTroubleException($"answered a {what} with nothing");
        }
        catch (GoogleApiException e)
        {
            throw new GoogleSaidNoException(what, e.HttpStatusCode, Plain(e.Error?.Errors?.FirstOrDefault()?.Reason));
        }
        catch (TokenResponseException e)
        {
            throw new GoogleTroubleException($"did not let our service account in: {Plain(e.Error?.Error)}");
        }
        catch (Exception e) when (e is not GoogleTroubleException && !cancel.IsCancellationRequested)
        {
            throw new GoogleTroubleException($"could not be asked to {what}: {e.GetType().Name}");
        }
    }

    /// <summary>A code word of Google's, or nothing: it comes from outside and goes into the log.</summary>
    private static string Plain(string? word) => word is { Length: > 0 and <= 64 } && word.All(letter => char.IsAsciiLetter(letter) || letter == '_') ? word : "no reason";
}

/// <summary>How Google's own clients find Google, or the stand-in, with our service account.</summary>
internal static class GoogleWay
{
    /// <param name="most">So long may one question take.</param>
    /// <param name="scope">The one right that is asked for.</param>
    public static BaseClientService.Initializer To(GoogleSettings settings, TimeSpan most, string scope)
    {
        var key = GoogleKey.Read(settings.Key).Key ?? throw new InvalidOperationException("The key of Google was not checked");
        var standIn = settings.Address.TrimEnd('/');
        var clients = new Clients(most);
        // Nothing here tries again by itself: the app and the jobs do, with their own pauses.
        return new()
        {
            HttpClientInitializer = new ServiceAccountCredential(new ServiceAccountCredential.Initializer(key.Account, standIn.Length > 0 ? $"{standIn}/token" : GoogleKey.LoginAddress)
            {
                KeyId = key.Id,
                Scopes = [scope],
                HttpClientFactory = clients,
                DefaultExponentialBackOffPolicy = ExponentialBackOffPolicy.None,
            }.FromPrivateKey(key.Pem)),
            HttpClientFactory = clients,
            DefaultExponentialBackOffPolicy = ExponentialBackOffPolicy.None,
            ApplicationName = "game-server",
            BaseUri = standIn.Length > 0 ? $"{standIn}/" : null,
        };
    }

    /// <summary>A sign-in or a question that hangs ends with the time that a store has, and nobody is sent elsewhere with our pass.</summary>
    private sealed class Clients(TimeSpan most) : HttpClientFactory, IHttpClientFactory
    {
        ConfigurableHttpClient IHttpClientFactory.CreateHttpClient(CreateHttpClientArgs args)
        {
            var client = CreateHttpClient(args);
            client.MessageHandler.FollowRedirect = false;
            client.MessageHandler.NumTries = 2; // the second one is for a pass that ran out: the client gets a new one and asks again
            client.Timeout = most;
            return client;
        }
    }
}

/// <summary>Something that Google said or did not say. Never with a token, a key or its own words in it.</summary>
public class GoogleTroubleException(string what) : Exception($"Google {what}");

public sealed class GoogleSaidNoException(string what, HttpStatusCode status, string reason) : GoogleTroubleException($"refused a {what} with {(int)status}, {reason}")
{
    public HttpStatusCode Status => status;

    public string Reason => reason;
}
