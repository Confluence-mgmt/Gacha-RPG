using Game.Contracts;
using Game.Server.Privacy;
using Game.Server.Tests.Daily;
using Game.Server.Tests.Privacy;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.Summon.SummonContent;

namespace Game.Server.Tests.Summon;

/// <summary>Crystals that were bought are spent on a pull only where the law and the age allow it (spec 18.4). Free ones always.</summary>
[Collection(ServerTests.Name)]
public sealed class SummonPaidTests(PostgresFixture postgres)
{
    [Fact]
    public async Task ABoughtCrystalAsksForAgeAndCountry()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), [Setting(AsItIs), .. PrivacyServer.Settings]);
        OpenAll(server);
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        server.Services.GetRequiredService<DailyKnobs>().Now = null;

        // 7 for one pull: 6 free ones are not enough, and the seventh was bought.
        using var teen = await PlayerAsync(server, AgeBand.OldTeen, "de");
        await teen.CrystalsAsync(free: 6, paid: 100);
        var before = await EverythingAsync(server, teen.Id);
        await PrivacyPlayer.RefusedAsync(PrivacyErrorCodes.NotForThisAccount, () => PullAsync(teen));
        Assert.Equal(before, await EverythingAsync(server, teen.Id));
        await teen.CrystalsAsync(free: 1, paid: 0);
        Assert.Single((await PullAsync(teen)).Pulls);
        Assert.Equal(100, (await teen.Phone.Service<IWalletService>().GetWallet()).CrystalsPaid);

        using var adult = await PlayerAsync(server, AgeBand.Adult, "de");
        await adult.CrystalsAsync(free: 0, paid: 14);
        Assert.Single((await PullAsync(adult)).Pulls);
        adult.Lands = ["be"]; // the connection of this very pull
        before = await EverythingAsync(server, adult.Id);
        await PrivacyPlayer.RefusedAsync(PrivacyErrorCodes.CountryClosed, () => PullAsync(adult));
        Assert.Equal(before, await EverythingAsync(server, adult.Id));
    }

    /// <summary>It is the price of this very pull that counts: free ones that would do for a single one do not open the door for many.</summary>
    [Fact]
    public async Task ManyAtOnceAskForThePriceOfMany()
    {
        await using var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), [Setting(AsItIs), .. PrivacyServer.Settings]);
        OpenAll(server);
        server.Services.GetRequiredService<PrivacyKnobs>().Terms = PrivacyServer.Odd;
        server.Services.GetRequiredService<DailyKnobs>().Now = null;

        // 7 for one, 40 for all of them together.
        using var teen = await PlayerAsync(server, AgeBand.OldTeen, "de");
        await teen.CrystalsAsync(free: 39, paid: 100);
        var before = await EverythingAsync(server, teen.Id);
        await PrivacyPlayer.RefusedAsync(PrivacyErrorCodes.NotForThisAccount, () => PullAsync(teen, multi: true));
        Assert.Equal(before, await EverythingAsync(server, teen.Id));
        await teen.CrystalsAsync(free: 1, paid: 0);
        Assert.Equal(6, (await PullAsync(teen, multi: true)).Pulls.Length);
        Assert.Equal(100, (await teen.Phone.Service<IWalletService>().GetWallet()).CrystalsPaid);
    }

    private static async Task<PrivacyPlayer> PlayerAsync(TestServer server, AgeBand band, string country)
    {
        var player = new PrivacyPlayer(server, await server.NewPlayerAsync());
        await player.AnswerAsync(PrivacyServer.YearOf(band), 6);
        await player.LandAsync(country, country);
        return player;
    }

    private static async Task<PullReply> PullAsync(PrivacyPlayer player, bool multi = false)
    {
        var request = await player.Phone.RequestAsync("lim_a", multi);
        return await player.Phone.Service<ISummonService>().WithHeaders(player.Headers()).Pull(request);
    }
}
