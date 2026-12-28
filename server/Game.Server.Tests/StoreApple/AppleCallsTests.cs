using System.Text.Json.Nodes;
using Game.Contracts;
using Game.Server.Purchases;
using Game.Server.StoreApple;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Time.Testing;
using static Game.Server.Tests.StoreApple.StandInApple;

namespace Game.Server.Tests.StoreApple;

public sealed class AppleCallsTests : IAsyncLifetime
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

    private static Func<StandInApple, Func<HttpContext, Task<bool>>> Say(int status, string body) => _ => async http =>
    {
        await SayAsync(http, status, body);
        return true;
    };

    /// <summary>Apple signs, but not what was asked.</summary>
    private static Func<StandInApple, Func<HttpContext, Task<bool>>> Tell(Action<JsonObject> bend) => apple =>
    {
        apple.Answer = says =>
        {
            var other = (JsonObject)says.DeepClone();
            bend(other);
            return apple.Chain.Sign(other);
        };
        return _ => Task.FromResult(false);
    };

    private static readonly Dictionary<string, Func<StandInApple, Func<HttpContext, Task<bool>>>> Troubles = new()
    {
        ["down"] = Say(500, """{"errorCode":5000000,"errorMessage":"An unknown error occurred."}"""),
        ["down for a moment"] = Say(503, "<html>"),
        ["does not know it yet"] = Say(404, """{"errorCode":4040010,"errorMessage":"Transaction id not found."}"""),
        ["does not like it"] = Say(400, """{"errorCode":4000006,"errorMessage":"Invalid transaction id."}"""),
        ["our key is wrong"] = Say(401, ""),
        ["an error that is a list"] = Say(500, "[]"),
        ["nothing"] = Say(200, ""),
        ["no JSON"] = Say(200, "<html>all is well</html>"),
        ["a list"] = Say(200, "[]"),
        ["an empty object"] = Say(200, "{}"),
        ["a number"] = Say(200, """{"signedTransactionInfo":7}"""),
        ["not signed"] = Say(200, """{"signedTransactionInfo":"a.b.c"}"""),
        ["another good status"] = Say(204, ""),
        ["far too much, though it is right"] = apple => async http =>
        {
            var right = new JsonObject { ["signedTransactionInfo"] = apple.Proof(apple.Known(http)) }.ToJsonString();
            await SayAsync(http, 200, right + new string(' ', 300_000));
            return true;
        },
        ["sends us elsewhere"] = apple => http =>
        {
            if (http.Request.QueryString.HasValue) return Task.FromResult(false); // there it would be right
            http.Response.Redirect($"{http.Request.Path}?here");
            return Task.FromResult(true);
        },
        ["hangs up"] = _ => http =>
        {
            http.Abort();
            return Task.FromResult(true);
        },
        ["signed by somebody else"] = apple =>
        {
            apple.Answer = says =>
            {
                using var foreign = new StandInChain(Now);
                return foreign.Sign(says);
            };
            return _ => Task.FromResult(false);
        },
        ["another purchase"] = Tell(says => says["transactionId"] = "2000000099999999"),
        ["another app"] = Tell(says => says["bundleId"] = "com.example.other"),
        ["the other side"] = Tell(says => says["environment"] = "Sandbox"),
        ["no side"] = Tell(says => says.Remove("environment")),
        ["no product"] = Tell(says => says.Remove("productId")),
        ["no first number"] = Tell(says => says.Remove("originalTransactionId")),
        ["no amount"] = Tell(says => says.Remove("quantity")),
        ["an amount of none"] = Tell(says => says["quantity"] = 0),
        ["an amount below none"] = Tell(says => says["quantity"] = -1),
        ["an amount in words"] = Tell(says => says["quantity"] = "1"),
        ["half an amount"] = Tell(says => says["quantity"] = 1.5),
        ["a huge amount"] = Tell(says => says["quantity"] = 4294967297), // 1, for whoever cuts it to 32 bits
        ["no day"] = Tell(says => says.Remove("purchaseDate")),
        ["a day that does not exist"] = Tell(says => says["purchaseDate"] = long.MaxValue),
        ["an owner of a new kind"] = Tell(says => says["inAppOwnershipType"] = "RENTED"),
        ["taken back without a day"] = Tell(says => says["revocationType"] = "REFUND_FULL"),
        ["a day of a refund in words"] = Tell(says => says["revocationDate"] = "today"),
        ["a part without how much"] = Tell(says => (says["revocationDate"], says["revocationType"]) = (Now.ToUnixTimeMilliseconds(), "REFUND_PRORATED")),
        ["more than all"] = Tell(says => (says["revocationDate"], says["revocationPercentage"]) = (Now.ToUnixTimeMilliseconds(), 100_001)),
    };

    public static TheoryData<string> Kinds => new(Troubles.Keys);

    /// <summary>An error, and never "that is no purchase": then the app keeps it and brings it again. And then it counts.</summary>
    [Theory]
    [MemberData(nameof(Kinds))]
    public async Task AStoreThatFails(string kind)
    {
        var says = apple.Sell();
        var proof = apple.Proof(says);
        apple.Trouble = Troubles[kind](apple);
        var error = await Assert.ThrowsAnyAsync<Exception>(() => store.CheckAsync(proof, default));
        Assert.True(error is StrangeAnswerException or HttpRequestException, error.ToString());
        Assert.Single(apple.Calls);
        Assert.Empty(apple.Wrong);

        (apple.Trouble, apple.Answer) = (null, null);
        Assert.Equal((StoreState.Paid, IdOf(says)), (await store.CheckAsync(proof, default)) is { } now ? (now.State, now.Key.Key) : default);
    }

    [Fact]
    public async Task SlowIsLater()
    {
        var proof = apple.Proof(apple.Sell());
        apple.Trouble = async http =>
        {
            await Task.Delay(Timeout.Infinite, http.RequestAborted).ContinueWith(_ => { });
            return true;
        };
        using var limit = new CancellationTokenSource(TimeSpan.FromMilliseconds(200)); // of Stores
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => store.CheckAsync(proof, limit.Token));
        apple.Trouble = null;
        Assert.Equal(StoreState.Paid, (await store.CheckAsync(proof, default))!.State);
    }

    /// <summary>After "too many questions" that question is not asked again until the moment that Apple names. The others are.</summary>
    [Fact]
    public async Task LeavesAppleAloneWhenItAsksForIt()
    {
        var says = apple.Sell();
        var proof = apple.Proof(says);
        string? again = Now.AddMinutes(5).ToUnixTimeMilliseconds().ToString();
        apple.Trouble = async http =>
        {
            if (again != null) http.Response.Headers.RetryAfter = again;
            await SayAsync(http, 429, """{"errorCode":4290000,"errorMessage":"Rate limit exceeded."}""");
            return true;
        };
        async Task AwayAsync(int asked)
        {
            await Assert.ThrowsAsync<StrangeAnswerException>(() => store.CheckAsync(proof, default));
            Assert.Equal(asked, apple.Calls.Count);
        }
        await AwayAsync(1);
        await AwayAsync(1);
        var trouble = apple.Trouble;
        apple.Trouble = null;
        await store.CloseAsync(new(PurchaseStore.Apple, false, IdOf(says)), "crystals_13", default); // counted apart
        Assert.True((await store.CheckAsync(apple.Proof(apple.Sell(sandbox: true)), default))!.Key.Sandbox);
        clock.Advance(TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(1));
        await AwayAsync(3);
        clock.Advance(TimeSpan.FromSeconds(1));
        apple.Now = clock.GetUtcNow();

        // Without a moment a minute, and for a moment far away ten: a wrong number must not close the shop.
        foreach (var (moment, minutes) in new[] { (null, 1), ("soon", 1), ("5", 1), (long.MaxValue.ToString(), 10) })
        {
            (again, apple.Trouble) = (moment, trouble);
            var before = apple.Calls.Count;
            await AwayAsync(before + 1);
            clock.Advance(TimeSpan.FromMinutes(minutes) - TimeSpan.FromSeconds(1));
            await AwayAsync(before + 1);
            clock.Advance(TimeSpan.FromSeconds(1));
            (apple.Now, apple.Trouble) = (clock.GetUtcNow(), null);
            Assert.Equal(StoreState.Paid, (await store.CheckAsync(proof, default))!.State);
        }
    }

    [Fact]
    public async Task Finishes()
    {
        foreach (var sandbox in new[] { false, true })
        {
            var says = apple.Sell(sandbox: sandbox);
            var key = new StoreKey(PurchaseStore.Apple, sandbox, IdOf(says));
            await store.CloseAsync(key, "crystals_13", default);
            await store.CloseAsync(key, "crystals_13", default);
            Assert.Equal(Enumerable.Repeat($"finish {(sandbox ? "sandbox" : "real")} {key.Key}", 2), apple.Calls);
            apple.Calls.Clear();
            Assert.Equal(StoreState.Paid, (await store.CheckAsync(apple.Proof(says), default))!.State); // finished is not over
            apple.Calls.Clear();

            // Whatever is no success is not done, so the job tells Apple again.
            foreach (var status in new[] { 302, 400, 401, 404, 429, 500 })
            {
                apple.Trouble = async http => { await SayAsync(http, status, "{}"); return true; };
                await Assert.ThrowsAsync<StrangeAnswerException>(() => store.CloseAsync(key, "crystals_13", default));
                apple.Trouble = null;
                clock.Advance(TimeSpan.FromMinutes(1));
                apple.Now = clock.GetUtcNow();
            }
            Assert.Equal(6, apple.Calls.Count);
            apple.Calls.Clear();
        }
        Assert.Empty(apple.Wrong);
        Assert.Equal(apple.Tokens.Count, apple.Tokens.Distinct().Count()); // a new one each time
        Assert.False(store.GivesMoneyBack);
        await Assert.ThrowsAsync<NotSupportedException>(() => store.GiveMoneyBackAsync(new(PurchaseStore.Apple, false, "1"), "crystals_13", default));
    }
}
