using Game.Contracts;
using Game.Net;
using Game.Net.Tests;
using Game.Server.LinkEnding;
using Game.Server.Purchases;
using Game.Server.Tests;
using Game.Server.Tests.Purchases;
using Grpc.Core;
using Grpc.Net.Client;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Game.Client.ServerTests;

/// <summary>
/// The server asks somebody else, and that one is silent. The server has to say so before the app gives up waiting: then the player reads what is
/// wrong. Otherwise the app knows nothing and asks again, and the store is asked once more while the first question is still under way.
/// </summary>
[Collection(RealServer.Name)]
public sealed class SilentStoreTests(PostgresFixture postgres) : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "game-client-" + Guid.NewGuid().ToString("N"));

    /// <summary>The other half of a try is for the way there and back, and for the booking, which may have to wait for its turn.</summary>
    [Fact]
    public void TheServerWaitsHalfATryAtMost()
    {
        Assert.InRange(new PurchasesSettings().StoreSeconds, 1, NetTimes.OneTry.TotalSeconds / 2);
        Assert.InRange(new LinkEndingSettings().PartnerSeconds, 1, NetTimes.OneTry.TotalSeconds / 2);
    }

    /// <summary>With the real times of both sides.</summary>
    [Fact]
    public async Task ThePlayerHearsThatTheStoreIsAway()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        var asked = 0;
        shop.Google.Before = (_, _) =>
        {
            Interlocked.Increment(ref asked);
            return Task.Delay(Timeout.Infinite, CancellationToken.None);
        };
        static long NowMs() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
        using var channel = GrpcChannel.ForAddress(shop.Server.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single(),
            new GrpcChannelOptions { HttpHandler = new SocketsHttpHandler { UseProxy = false }, DisposeHttpClient = true });
        var app = new GameConnection(channel.CreateCallInvoker(), new WaitingRequests(_folder, "1.0", NowMs, _ => { }), NowMs);
        await app.LoginAsync(buyer.Player.Account.Secret);
        var request = new DeliverPurchaseRequest { RequestId = Guid.NewGuid(), Proof = proof, Store = PurchaseStore.Google };

        var fault = await Assert.ThrowsAsync<RpcException>(async () => await app.Service<IPurchasesService>().DeliverPurchase(request));

        Assert.Equal((PurchasesErrorCodes.StoreAway, 1), (ServerFaults.CodeOf(fault), asked));
        shop.Google.Before = null;
        Assert.Equal(PurchaseOutcome.Given, (await app.Service<IPurchasesService>().DeliverPurchase(request)).Outcome);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
    }
}
