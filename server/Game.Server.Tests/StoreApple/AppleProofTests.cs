using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.Purchases;
using Game.Server.StoreApple;
using Game.Server.Tests.Purchases;
using Microsoft.Extensions.Time.Testing;
using static Game.Server.Tests.StoreApple.StandInApple;

namespace Game.Server.Tests.StoreApple;

[Collection(ServerTests.Name)]
public sealed class AppleProofTests(PostgresFixture postgres) : IAsyncLifetime
{
    private static readonly DateTimeOffset Now = new(2027, 3, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider clock = new(Now);
    private readonly LogCatcher log = new();
    private StandInApple apple = null!;
    private AppleStore store = null!;
    private AppleApi api = null!;

    public async Task InitializeAsync()
    {
        apple = await StandInApple.StartAsync(Now);
        (store, api) = apple.Checker(log, clock);
    }

    public async Task DisposeAsync()
    {
        api.Dispose();
        await apple.DisposeAsync();
    }

    /// <summary>Each is a real purchase that Apple knows, so only the one bent thing can be what refuses it.</summary>
    private static readonly Dictionary<string, Func<StandInApple, JsonObject, string>> Forgeries = new()
    {
        ["a byte of the content"] = (apple, says) => ChangeOne(apple.Proof(says), 1),
        ["a byte of the signature"] = (apple, says) => ChangeOne(apple.Proof(says), 2),
        ["a byte of the header"] = (apple, says) => ChangeOne(apple.Proof(says), 0),
        ["the content of another"] = (apple, says) => $"{apple.Proof(says).Split('.')[0]}.{apple.Proof(apple.Sell("crystals_300")).Split('.')[1]}.{apple.Proof(says).Split('.')[2]}",
        ["no signature"] = (apple, says) => apple.Chain.Sign(says, sign: _ => []),
        ["a signature of zeros"] = (apple, says) => apple.Chain.Sign(says, sign: _ => new byte[64]), // CVE-2022-21449
        ["a signature in the other form"] = (apple, says) => apple.Chain.Sign(says, sign: bytes => apple.Chain.Key.SignData(bytes, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence)),
        ["none"] = (apple, says) => apple.Chain.Sign(says, head => head["alg"] = "none", _ => []),
        ["none, but signed"] = (apple, says) => apple.Chain.Sign(says, head => head["alg"] = "none"),
        ["HS256 with the public key"] = (apple, says) => apple.Chain.Sign(says, head => head["alg"] = "HS256", bytes => HMACSHA256.HashData(apple.Chain.Key.ExportSubjectPublicKeyInfo(), bytes)),
        ["ES384 in the header"] = (apple, says) => apple.Chain.Sign(says, head => head["alg"] = "ES384"),
        ["no algorithm"] = (apple, says) => apple.Chain.Sign(says, head => head.Remove("alg")),
        ["something that must be understood"] = (apple, says) => apple.Chain.Sign(says, head => head["crit"] = new JsonArray("b64")),
        ["a foreign root"] = (_, says) => With(new StandInChain(Now), says),
        ["a foreign chain with the right root behind it"] = (apple, says) =>
        {
            using var foreign = new StandInChain(Now);
            return foreign.Sign(says, head => head["x5c"]![2] = apple.Chain.Texts[2]);
        },
        ["a foreign signer with the right others"] = (apple, says) =>
        {
            using var foreign = new StandInChain(Now);
            return foreign.Sign(says, head => (head["x5c"]![1], head["x5c"]![2]) = (apple.Chain.Texts[1], apple.Chain.Texts[2]));
        },
        ["a signer that says where to load the rest"] = (apple, says) =>
        {
            using var foreign = new StandInChain(Now, moreAt: apple.Address(false) + "more.cer");
            // The one between them is missing: with another of the same name nobody would look for it.
            return foreign.Sign(says, head => (head["x5c"]![1], head["x5c"]![2]) = (apple.Chain.Texts[2], apple.Chain.Texts[2]));
        },
        ["the right certificates with another key"] = (apple, says) =>
        {
            using var foreign = ECDsa.Create(ECCurve.NamedCurves.nistP256);
            return apple.Chain.Sign(says, sign: bytes => foreign.SignData(bytes, HashAlgorithmName.SHA256));
        },
        ["a signer that had ended"] = (apple, says) => With(new StandInChain(Now, signerEnds: Now.AddDays(-1), under: apple.Chain), says),
        ["a signer that had not begun"] = (apple, says) => With(new StandInChain(Now, signerStarts: Now.AddDays(1), under: apple.Chain), says),
        ["a signer that begins tomorrow, signed tomorrow"] = (apple, says) =>
            With(new StandInChain(Now, signerStarts: Now.AddDays(1), under: apple.Chain), With(says, "signedDate", Now.AddDays(2).ToUnixTimeMilliseconds())),
        ["a middle one that had ended"] = (apple, says) => With(new StandInChain(Now, middleEnds: Now.AddDays(-1), signerEnds: Now.AddDays(-1), under: apple.Chain), says),
        ["a signer for something else"] = (apple, says) => With(new StandInChain(Now, signerMark: null, under: apple.Chain), says),
        ["a middle one for something else"] = (apple, says) => With(new StandInChain(Now, middleMark: null, under: apple.Chain), says),
        ["a middle one that may sign no certificates"] = (apple, says) => With(new StandInChain(Now, middleIsAuthority: false, under: apple.Chain), says),
        ["a key of another curve"] = (apple, says) => With(new StandInChain(Now, curve: ECCurve.CreateFromValue("1.3.132.0.10"), under: apple.Chain), says), // secp256k1, 256 bits too
        ["two certificates"] = (apple, says) => apple.Chain.Sign(says, head => ((JsonArray)head["x5c"]!).RemoveAt(2)),
        ["four certificates"] = (apple, says) => apple.Chain.Sign(says, head => ((JsonArray)head["x5c"]!).Add(apple.Chain.Texts[2])),
        ["no certificates"] = (apple, says) => apple.Chain.Sign(says, head => head.Remove("x5c")),
        ["numbers for certificates"] = (apple, says) => apple.Chain.Sign(says, head => head["x5c"] = new JsonArray(1, 2, 3)),
        ["nonsense for certificates"] = (apple, says) => apple.Chain.Sign(says, head => head["x5c"] = new JsonArray("AAAA", "AAAA", "AAAA")),
        ["a header that says two things"] = (apple, says) =>
        {
            var head = new JsonObject { ["alg"] = "ES256", ["x5c"] = new JsonArray([.. apple.Chain.Texts.Select(one => (JsonNode)one)]) }.ToJsonString();
            return apple.Chain.SignText($$"""{"alg":"none",{{head[1..]}}""", says.ToJsonString());
        },
        ["another app"] = (apple, says) => apple.Proof(With(says, "bundleId", "com.example.other")),
        ["another app that looks the same"] = (apple, says) => apple.Proof(With(says, "bundleId", App.ToUpperInvariant())),
        ["a renewal or a notice, which Apple signs too"] = (apple, says) => apple.Proof(Without(says, "transactionId")),
        ["a test on a developer's machine"] = (apple, says) => apple.Proof(With(says, "environment", "Xcode")),
        ["a list"] = (apple, _) => apple.Chain.SignText("[]", "[]"),
        ["half a letter as the algorithm"] = (apple, says) => apple.Chain.SignText("""{"alg":"\ud800"}""", says.ToJsonString()),
        ["half a letter in a name"] = (apple, says) => apple.Chain.SignText("""{"\ud800":"ES256"}""", says.ToJsonString()),
        ["no text of three parts"] = (_, _) => "a.b",
        ["no letters that mean something"] = (_, _) => "!.!.!",
    };

    public static TheoryData<string> Kinds => new(Forgeries.Keys);

    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task RefusesEveryForgery(string kind)
    {
        var says = apple.Sell();
        Assert.Null(await store.CheckAsync(Forgeries[kind](apple, (JsonObject)says.DeepClone()), default));
        Assert.Empty(apple.Calls); // nobody makes us ask Apple with something forged
        Assert.Empty(apple.Lost); // nor anybody else
        Assert.Equal(StoreState.Paid, (await store.CheckAsync(apple.Proof(says), default))!.State);
    }

    /// <summary>A phone that was off for a year brings what was signed with a certificate that has ended since. Apple is asked, so it still counts.</summary>
    [Fact]
    public async Task AnOldPurchaseIsNotLost()
    {
        var says = apple.Sell();
        using var old = new StandInChain(Now, signerEnds: Now.AddDays(-10), under: apple.Chain);
        var proof = old.Sign(With((JsonObject)says.DeepClone(), "signedDate", Now.AddDays(-30).ToUnixTimeMilliseconds()));
        Assert.Equal(StoreState.Paid, (await store.CheckAsync(proof, default))!.State);
        apple.Answer = one => old.Sign(With((JsonObject)one.DeepClone(), "signedDate", Now.AddDays(-30).ToUnixTimeMilliseconds()));
        await Assert.ThrowsAsync<StrangeAnswerException>(() => store.CheckAsync(proof, default)); // Apple itself signs with one that is good today
    }

    [Fact]
    public async Task AsksApple()
    {
        var says = apple.Sell();
        var proof = apple.Proof(says);
        Assert.Equal(StoreState.Paid, (await store.CheckAsync(proof, default))!.State);
        Assert.Equal([$"get real {IdOf(says)}"], apple.Calls);
        Assert.Empty(apple.Wrong);

        // Refunded since the phone got it. The phone's text is as good as before.
        (says["revocationDate"], says["revocationReason"], says["revocationType"], says["revocationPercentage"]) = (Now.ToUnixTimeMilliseconds(), 1, "REFUND_FULL", 100_000);
        Assert.Equal(StoreState.Over, (await store.CheckAsync(proof, default))!.State);
        // And an old refund that was taken back.
        var refunded = apple.Proof(says);
        foreach (var field in new[] { "revocationDate", "revocationReason", "revocationType", "revocationPercentage" }) says.Remove(field);
        Assert.Equal(StoreState.Paid, (await store.CheckAsync(refunded, default))!.State);

        // Whatever else the phone's text claims, Apple's word counts.
        says["productId"] = "crystals_5";
        Assert.Equal("crystals_5", (await store.CheckAsync(proof, default))!.Product);

        // The sandbox is asked at its own address, and neither side knows the purchases of the other.
        var test = apple.Sell(sandbox: true);
        Assert.True((await store.CheckAsync(apple.Proof(test), default))!.Key.Sandbox);
        Assert.Equal($"get sandbox {IdOf(test)}", apple.Calls.Last());
        await Assert.ThrowsAsync<StrangeAnswerException>(() => store.CheckAsync(apple.Proof(With((JsonObject)test.DeepClone(), "environment", "Production")), default));
    }

    /// <summary>The number becomes a part of an address. Apple signed it, so it is not called forged.</summary>
    [Theory]
    [InlineData("../../v1/subscriptions/1")]
    [InlineData("1/finish")]
    [InlineData("..")]
    [InlineData("1?x=2")]
    [InlineData("11111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111111")]
    public async Task OnlyANumberGoesIntoTheAddress(string id)
    {
        await Assert.ThrowsAsync<StrangeAnswerException>(() => store.CheckAsync(apple.Proof(With(apple.Sell(), "transactionId", id)), default));
        Assert.Empty(apple.Calls);
        Assert.Empty(apple.Lost);
    }

    [Fact]
    public async Task ReadsTheFields()
    {
        var id = Guid.NewGuid();
        var says = apple.Sell("crystals_56", id);
        (says["quantity"], says["somethingNew"], says["bundleProductId"]) = (3, new JsonObject { ["deep"] = new JsonArray(1, "two") }, null);
        var paidAt = DateTimeOffset.FromUnixTimeMilliseconds((long)says["purchaseDate"]!);
        Assert.Equal(new StorePurchase(new(PurchaseStore.Apple, false, IdOf(says)), StoreState.Paid, "crystals_56", 3, id, paidAt), await store.CheckAsync(apple.Proof(says), default));

        async Task<StorePurchase> NowAsync(string field, JsonNode? value)
        {
            var before = says[field]?.DeepClone();
            says[field] = value;
            try
            {
                return (await store.CheckAsync(apple.Proof(says), default))!;
            }
            finally
            {
                says[field] = before;
            }
        }
        Assert.Null((await NowAsync("appAccountToken", null)).PurchaseId);
        foreach (var odd in new JsonNode[] { "", "bob", 7, "{" + id + "}" })
            Assert.Equal(Guid.Empty, (await NowAsync("appAccountToken", odd)).PurchaseId);
        Assert.Equal(id, (await NowAsync("appAccountToken", id.ToString().ToUpperInvariant())).PurchaseId);
        // Restored, renewed or shared: nobody paid for it here.
        Assert.Equal(StoreState.Over, (await NowAsync("originalTransactionId", "1000000000000001")).State);
        Assert.Equal(StoreState.Over, (await NowAsync("inAppOwnershipType", "FAMILY_SHARED")).State);
        Assert.Equal(StoreState.Over, (await NowAsync("inAppOwnershipType", "ASSIGNED")).State);

        // The refund, for T-108 and T-109.
        var key = new StoreKey(PurchaseStore.Apple, false, IdOf(says));
        Assert.Equal((null, 0), Refund(await store.AskAsync(key, default)));
        says["revocationDate"] = Now.ToUnixTimeMilliseconds(); // before December 2025 there was no more than that
        Assert.Equal((Now, AppleTransaction.All), Refund(await store.AskAsync(key, default)));
        (says["revocationType"], says["revocationPercentage"]) = ("REFUND_PRORATED", 67_932);
        Assert.Equal((Now, 67_932), Refund(await store.AskAsync(key, default)));
        // Neither all nor nothing: nobody loses the part that was paid.
        Assert.Equal((StoreState.Paid, 67_932), await store.CheckAsync(apple.Proof(says), default) is { } part ? (part.State, part.PaidBack) : default);
        says["revocationPercentage"] = 0; // as if there had been none
        Assert.Equal((StoreState.Paid, 0), await store.CheckAsync(apple.Proof(says), default) is { } whole ? (whole.State, whole.PaidBack) : default);
        // A part of something that nobody paid here gives nothing all the same.
        says["revocationPercentage"] = 67_932;
        Assert.Equal((StoreState.Over, 0), await NowAsync("inAppOwnershipType", "FAMILY_SHARED") is var shared ? (shared.State, shared.PaidBack) : default);

        static (DateTimeOffset?, int) Refund(AppleTransaction one) => (one.TakenBackAt, one.TakenBackMilli);
    }

    /// <summary>Through the call of the app, the book and the wallet.</summary>
    [Fact]
    public async Task OnlyAnHonestPurchaseGivesCrystals()
    {
        await using var own = await StandInApple.StartAsync(Privacy.PrivacySamples.Now);
        await using var shop = await PurchaseServer.OwnAsync(postgres, null, [(StandInStoresFeature.On.Name, null!), .. own.ServerSettings]);
        using var buyer = await shop.BuyerAsync();
        using var thief = await shop.BuyerAsync();
        var says = own.Sell("crystals_13", await buyer.StartAsync(store: PurchaseStore.Apple));
        var proof = own.Proof(says);
        Task<PurchaseReceipt> BringAsync(Buyer who, string what) => who.DeliverAsync(what, PurchaseStore.Apple);

        await Buyer.NotGoodAsync(() => BringAsync(thief, ChangeOne(proof, 1)));
        await Buyer.NotGoodAsync(() => BringAsync(thief, own.Proof(own.Sell("crystals_300", sandbox: true)))); // costs nothing
        var refunded = own.Sell("crystals_300");
        refunded["revocationDate"] = own.Now.ToUnixTimeMilliseconds();
        Assert.Equal((PurchaseOutcome.NotPaid, false), Short(await BringAsync(thief, own.Proof(refunded))));

        own.Trouble = async http => { await SayAsync(http, 500, """{"errorCode":5000001}"""); return true; };
        await Refusal.IsAsync(Grpc.Core.StatusCode.Unavailable, PurchasesErrorCodes.StoreAway, () => BringAsync(buyer, proof));
        Assert.Equal((0, 0, 0), ((await buyer.CrystalsAsync()).Paid, (await thief.CrystalsAsync()).Paid, await shop.CountAsync("purchase_payments")));

        own.Trouble = null;
        Assert.Equal((PurchaseOutcome.OtherAccount, true), Short(await BringAsync(thief, proof))); // stolen, and the owner gets it
        Assert.Equal((PurchaseOutcome.Given, true), Short(await BringAsync(buyer, proof)));
        Assert.Equal((26, 0), ((await buyer.CrystalsAsync()).Paid, (await thief.CrystalsAsync()).Paid));
        await shop.AllToldAsync();
        Assert.Equal($"finish real {IdOf(says)}", Assert.Single(own.Calls, call => call.StartsWith("finish", StringComparison.Ordinal)));
        Assert.Empty(own.Wrong);
        foreach (var secret in new[] { own.PrivateKey, proof, IdOf(says) }.Concat(own.Tokens)) Assert.DoesNotContain(shop.Log.Lines, line => line.Contains(secret, StringComparison.Ordinal));

        static (PurchaseOutcome, bool) Short(PurchaseReceipt receipt) => (receipt.Outcome, receipt.Finish);
    }

    private static JsonObject With(JsonObject says, string field, JsonNode? value)
    {
        says[field] = value;
        return says;
    }

    private static JsonObject Without(JsonObject says, string field)
    {
        says.Remove(field);
        return says;
    }

    private static string With(StandInChain chain, JsonObject says)
    {
        using (chain) return chain.Sign(says);
    }

    private static string ChangeOne(string proof, int part)
    {
        var parts = proof.Split('.');
        var letters = new StringBuilder(parts[part]);
        var at = letters.Length / 2;
        letters[at] = letters[at] == 'A' ? 'B' : 'A';
        parts[part] = letters.ToString();
        return string.Join('.', parts);
    }
}
