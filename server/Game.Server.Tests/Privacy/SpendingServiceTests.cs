using Game.Contracts;
using Game.Server.Privacy;
using MessagePack;
using static Game.Server.Tests.Privacy.PrivacyPlayer;
using static Game.Server.Tests.Privacy.PrivacySamples;

namespace Game.Server.Tests.Privacy;

/// <summary>The monthly limit, kept by the server.</summary>
[Collection(ServerTests.Name)]
public sealed class SpendingServiceTests : IClassFixture<PrivacyServer>
{
    private readonly PrivacyServer _privacy;

    public SpendingServiceTests(PrivacyServer privacy)
    {
        _privacy = privacy;
        privacy.Reset();
    }

    [Fact]
    public async Task LowerAtOnceHigherLater()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.OldTeen, "DE");
        Assert.Equivalent(new SpendingInfo { NextMonthAtMs = Ms("2027-01-01 17:00"), RaiseWaitMs = 360_000_000 }, (await player.LookAsync()).Spending, strict: true);
        await player.UseAsync(PrivacyUse.Start, "before", 700);
        await player.UseAsync(PrivacyUse.Paid, "before", 700);

        Assert.Equivalent(new SpendingInfo { LimitCents = 1500, UsedCents = 700, LeftCents = 800, NextMonthAtMs = Ms("2027-01-01 17:00"), RaiseWaitMs = 360_000_000 }, await SetAsync(player, 1500), strict: true);
        await RefusedAsync(PrivacyErrorCodes.OverLimit, () => player.UseAsync(PrivacyUse.Start, "big", 801));
        Assert.Equal("ok", await player.UseAsync(PrivacyUse.Start, "fits", 500));

        // Higher: after 100 hours.
        Assert.Equivalent(new SpendingInfo { LimitCents = 1500, UsedCents = 1200, LeftCents = 300, WaitingCents = 500, RaiseWaitMs = 360_000_000, RaiseWaits = true, RaiseToCents = 2600, RaiseAtMs = Ms("2026-12-29 16:00"), NextMonthAtMs = Ms("2027-01-01 17:00") },
            await SetAsync(player, 2600), strict: true);
        _privacy.Now = T("2026-12-29 15:59");
        await RefusedAsync(PrivacyErrorCodes.OverLimit, () => player.UseAsync(PrivacyUse.Start, "early", 301));
        _privacy.Now = T("2026-12-29 16:00");
        Assert.Equal("ok", await player.UseAsync(PrivacyUse.Start, "early", 301));
        Assert.Equal((2600, 1501, 1099, false), Now((await player.LookAsync()).Spending));

        // No limit is higher too. Lower than what was spent leaves nothing.
        var none = await SetAsync(player, null);
        Assert.Equal((true, null, Ms("2027-01-02 20:00")), (none.RaiseWaits, none.RaiseToCents, none.RaiseAtMs));
        Assert.Equal((0, 1501, 0, false), Now(await SetAsync(player, 0)));
        await RefusedAsync(PrivacyErrorCodes.NoSuchLimit, () => SetAsync(player, -1));
        Assert.Equal((0, 1501, 0, false), Now((await player.LookAsync()).Spending));

        // The next month begins with nothing used.
        _privacy.Now = T("2027-01-01 17:00");
        Assert.Equal((0, 0, 0, false), Now((await player.LookAsync()).Spending));

        static (long?, long, long?, bool) Now(SpendingInfo info) => (info.LimitCents, info.UsedCents, info.LeftCents, info.RaiseWaits);
    }

    [Fact]
    public async Task APurchaseFromStartToEnd()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.OldTeen, "DE");
        await SetAsync(player, 1000);
        Assert.Equal("ok", await player.UseAsync(PrivacyUse.Start, "a", 600));
        await RefusedAsync(PrivacyErrorCodes.PurchaseKnown, () => player.UseAsync(PrivacyUse.Start, "a", 1));
        Assert.Equal("ok", await player.UseAsync(PrivacyUse.Cancel, "a"));
        Assert.Equal(0, await UsedAsync());
        Assert.Equal("ok", await player.UseAsync(PrivacyUse.Paid, "a", 650)); // it was taken after all
        Assert.Equal("ok", await player.UseAsync(PrivacyUse.Paid, "a", 650));
        Assert.Equal(650, await UsedAsync());
        Assert.Equal("AlreadyPaid", await player.UseAsync(PrivacyUse.Cancel, "a"));
        Assert.Equal("ok", await player.UseAsync(PrivacyUse.Paid, "nobody started it", 900)); // over the limit, and counted
        Assert.Equal(1550, await UsedAsync());
        Assert.Equal("ok", await player.UseAsync(PrivacyUse.Refund, "a"));
        Assert.Equal("UnknownPurchase", await player.UseAsync(PrivacyUse.Refund, "b"));
        Assert.Equal("UnknownPurchase", await player.UseAsync(PrivacyUse.Cancel, "b"));
        Assert.Equal(900, await UsedAsync());
        await RefusedAsync(PrivacyErrorCodes.NotForThisAccount, () => player.UseAsync(PrivacyUse.StartRandom, "r", 1)); // 23 for that

        async Task<long> UsedAsync() => (await player.LookAsync()).Spending.UsedCents;
    }

    /// <summary>A deletion could not wait for the payment, and the player would pay for an account that is gone.</summary>
    [Fact]
    public async Task NoPurchaseWithoutTheTimeToWaitForIt()
    {
        using var player = await _privacy.PlayerAsync(AgeBand.Adult, "DE");
        await player.UseAsync(PrivacyUse.Start, "old", 5);
        _privacy.Knobs.Terms = PrivacyServer.Odd with { PaymentWait = null };
        await RefusedAsync(PrivacyErrorCodes.Closed, () => player.UseAsync(PrivacyUse.Start, "a", 5));
        await RefusedAsync(PrivacyErrorCodes.Closed, () => player.UseAsync(PrivacyUse.StartRandom, "b", 5));
        Assert.Equal(DoorReason.Closed, (await player.LookAsync()).Doors.Single(door => door.Door == PrivacyDoor.Purchase).Why);
        Assert.Equal("ok", await player.UseAsync(PrivacyUse.Paid, "old", 5)); // what was taken is always counted
    }

    /// <summary>Two phones on two servers, and every request twice.</summary>
    [Fact]
    public async Task TwoPhonesShareOneLimit()
    {
        await using var second = await PrivacyServer.StartAsync(_privacy.Server.Database);
        using var player = await _privacy.PlayerAsync(AgeBand.Adult, "DE");
        using var there = new PrivacyPlayer(second, player.Account);
        await SetAsync(player, 1000);
        var requests = Enumerable.Range(0, 6).Select(i => new UsePrivacyRequest { Use = PrivacyUse.Start, Id = "p" + i, Count = 300 }).ToArray();
        var ended = await Task.WhenAll(requests.SelectMany(request => new[] { Try(player, request), Try(there, request) }));
        Assert.Equal(6, ended.Count(how => how == "ok"));
        Assert.Equal(6, ended.Count(how => how == PrivacyErrorCodes.OverLimit));
        Assert.Equal((900L, 100L), ((await there.LookAsync()).Spending.UsedCents, (await there.LookAsync()).Spending.LeftCents));

        static async Task<string> Try(PrivacyPlayer player, UsePrivacyRequest request)
        {
            try
            {
                return await player.UseAsync(request);
            }
            catch (Grpc.Core.RpcException e)
            {
                return e.Status.Detail;
            }
        }
    }

    [Fact]
    public async Task ARepeatGetsTheFirstAnswer()
    {
        await using var second = await PrivacyServer.StartAsync(_privacy.Server.Database);
        using var player = await _privacy.PlayerAsync();
        using var there = new PrivacyPlayer(second, player.Account);
        var (age, limit, land, delete) = (Answer(2001, 6), new SetSpendingLimitRequest { RequestId = Guid.NewGuid(), LimitCents = 12 },
            new SayCountryRequest { RequestId = Guid.NewGuid(), StoreCountry = "DE" }, new DeleteAccountRequest { RequestId = Guid.NewGuid(), Choice = DeletionChoice.AfterWait });
        var export = new ExportDataRequest { RequestId = Guid.NewGuid() };
        delete.Seen = await player.WarningAsync(DeletionChoice.AfterWait);
        var first = new object[]
        {
            await player.Privacy.AnswerAge(age), await player.Privacy.SetSpendingLimit(limit), await player.Privacy.SayCountry(land),
            await player.Privacy.ExportData(export), await player.Privacy.DeleteAccount(delete),
        };

        _privacy.Now = PrivacySamples.Now.AddHours(1);
        await there.Privacy.KeepAccount(new() { RequestId = Guid.NewGuid() });
        await there.AnswerAsync(2020, 6);
        var again = new object[]
        {
            await there.Privacy.AnswerAge(age), await there.Privacy.SetSpendingLimit(limit), await there.Privacy.SayCountry(land),
            await there.Privacy.ExportData(export), await there.Privacy.DeleteAccount(delete),
        };

        Assert.Equal(first.Select(Json), again.Select(Json));
        var now = await player.LookAsync();
        Assert.Equal((PlayerAgeBand.Child, false), (now.Band, now.Deletion.IsRunning)); // and a repeat changes nothing

        static string Json(object answer) => MessagePackSerializer.ConvertToJson(MessagePackSerializer.Serialize(answer.GetType(), answer));
    }

    private static async Task<SpendingInfo> SetAsync(PrivacyPlayer player, long? cents) =>
        (await player.Privacy.SetSpendingLimit(new() { RequestId = Guid.NewGuid(), LimitCents = cents })).Spending;

    private static long Ms(string utc) => T(utc).ToUnixTimeMilliseconds();
}
