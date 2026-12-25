using Game.Contracts;
using Game.Server.Daily;
using Game.Server.Tests.Box;
using static Game.Server.Tests.Daily.DailySamples;
using static Game.Server.Tests.Daily.ServerSamples;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Daily;

[Collection(ServerTests.Name)]
public sealed class LoginServiceTests : IClassFixture<DailyServer>
{
    private readonly DailyServer _daily;

    public LoginServiceTests(DailyServer daily)
    {
        _daily = daily;
        (daily.Now, daily.Knobs.Rules) = (Noon, Odd);
    }

    [Fact]
    public async Task ClaimOnce()
    {
        using var player = await _daily.PlayerAsync();
        using var other = await _daily.PlayerAsync();
        var (got, refused) = await player.AtOnceAsync(24, async phone => await phone.Service<IDailyService>().ClaimLogin(new() { RequestId = Guid.NewGuid() }));
        Assert.Equal((1, 23), (got.Length, refused.Length));
        Assert.All(refused, code => Assert.Equal(DailyErrorCodes.LoginClaimed, code));
        Assert.Equal("Goods gold 31, Goods crystals 6", BoxSamples.Show(got[0].Received));
        Assert.Equal((6, 0), (await player.CrystalsAsync(), await other.CrystalsAsync()));
        Assert.Equal((false, true), ((await player.LookAsync()).Login.CanClaim, (await other.LookAsync()).Login.CanClaim));
        // Free crystals, with the reason in the ledger.
        Assert.Equal("crystals_free 6 Daily.ClaimLogin", await ScalarAsync<string>(_daily.Server.Database,
            "SELECT concat_ws(' ', item, change, reason) FROM wallet_ledger WHERE player_id = @me AND item LIKE 'crystals%'", ("me", player.Id)));

        // One claim is one login for the missions, however often it was tried.
        Assert.Equal(1, got[0].Daily.Missions.Single(m => m.Id == "days").Done);
        Assert.Equivalent(got[0].Daily, await player.LookAsync(), strict: true);
    }

    /// <summary>The answer got lost on the way, and the day has changed before the app asks again.</summary>
    [Fact]
    public async Task ARepeatGetsTheFirstAnswer()
    {
        using var player = await _daily.PlayerAsync();
        var request = new ClaimLoginRequest { RequestId = Guid.NewGuid() };
        var first = await player.Phone.Service<IDailyService>().ClaimLogin(request);
        _daily.Now = Noon.AddDays(1);
        Assert.Equivalent(first, await player.Phone.Service<IDailyService>().ClaimLogin(request), strict: true);
        Assert.Equal(6, await player.CrystalsAsync());
        Assert.True((await player.LookAsync()).Login.CanClaim);
        Assert.Equal("Item eq_1 1, Item eq_1 1, Goods ma_1 1, Goods crystals 7", BoxSamples.Show((await player.LoginAsync()).Received));
    }

    [Fact]
    public async Task TheCalendar()
    {
        using var player = await _daily.PlayerAsync();
        Assert.Equal("0 new 0/2, round 0/3", Show(await player.LookAsync()));
        var first = (await player.LookAsync()).Login;
        Assert.Equal((false, true), (first.Tracks[0].Repeats, first.Tracks[1].Repeats));
        Assert.Equal("eq_1 2, ma_1 1", string.Join(", ", first.Tracks[0].Days[1].Rewards.Select(r => $"{r.Item} {r.Count}")));

        string[] after = ["new 1/2, round 1/3", "new 2/2, round 2/3", "round 3/3", "round 1/3"];
        string[] before = ["new 1/2, round 1/3", "round 2/3", "round 0/3", "round 1/3"];
        for (var day = 0; day < 4; day++)
        {
            _daily.Now = T("2024-03-08 16:59:59.999").AddDays(day * 33); // away for a month: no place is lost
            Assert.Equal($"{Ms(T("2024-03-08 17:00").AddDays(day * 33))} {after[day]}", Show((await player.LoginAsync()).Daily));
            await RefusedAsync(DailyErrorCodes.LoginClaimed, player.LoginAsync);
            _daily.Now = _daily.Now.AddMilliseconds(1);
            Assert.Equal($"0 {before[day]}", Show(await player.LookAsync()));
        }

        static string Show(DailyInfo daily)
        {
            Assert.Equal(daily.Login.NextAtMs == 0, daily.Login.CanClaim);
            return $"{daily.Login.NextAtMs} {string.Join(", ", daily.Login.Tracks.Select(t => $"{t.Id} {t.Claimed}/{t.Days.Length}"))}";
        }
    }

    /// <summary>Also on the days on which clocks change in Europe and America: no day is lost, none is there twice.</summary>
    [Theory]
    [InlineData("2024-03-10")]
    [InlineData("2024-03-31")]
    [InlineData("2024-10-27")]
    [InlineData("2024-11-03")]
    [InlineData("2024-02-29")]
    public async Task ADayStartsAtFour(string date)
    {
        _daily.Knobs.Rules = null; // the numbers of the game
        using var player = await _daily.PlayerAsync(T(date).AddDays(-30));
        var claims = 0;
        for (var hour = 0; hour < 72; hour++)
        {
            _daily.Now = T(date).AddDays(-1).AddHours(hour);
            var info = await player.LookAsync();
            Assert.Equal(Ms(T(date).AddDays(hour < 4 ? -1 : hour < 28 ? 0 : hour < 52 ? 1 : 2).AddHours(4)), info.DayEndsAtMs);
            Assert.Equal(hour is 0 or 4 or 28 or 52, info.Login.CanClaim);
            if (!info.Login.CanClaim) continue;
            await player.LoginAsync();
            claims++;
        }
        Assert.Equal((4, 4), (claims, await player.CrystalsAsync()));
    }

    [Fact]
    public async Task AFullBoxLosesNothing()
    {
        using var player = await _daily.PlayerAsync();
        await player.LoginAsync();
        await BoxSamples.FillAsync(_daily.Server, player.Id, units: 0, items: 999);
        _daily.Now = Noon.AddDays(1);
        Assert.Equal("Item eq_1 1, ItemInMail eq_1 1, Goods ma_1 1, Goods crystals 7", BoxSamples.Show((await player.LoginAsync()).Received));
        var mail = Assert.Single(await player.Phone.MailAsync());
        Assert.Equal(("Daily.ClaimLogin", "eq_1", 1), (mail.Reason, mail.Things.Single().Id, mail.Things.Single().Count));
        await RefusedAsync(DailyErrorCodes.LoginClaimed, player.LoginAsync);
        Assert.Single(await player.Phone.MailAsync());
    }

    private static long Ms(DateTimeOffset time) => time.ToUnixTimeMilliseconds();
}
