using Game.Contracts;
using Game.Server.Tests.Packs;
using Game.Server.Tests.Purchases;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.DirectPulls;

/// <summary>Buy, use it, ask the money back, and again. All of it on a server of our own, with stand-ins for the stores.</summary>
[Collection(ServerTests.Name)]
public sealed class RefundLoopTests(PostgresFixture postgres)
{
    /// <summary>
    /// The attack of 28 December: a pull, its refund, packs until the debt is paid, their refund, and again. Four rounds gave 44 pulls, and all of
    /// the money went back.
    /// </summary>
    [Fact]
    public async Task FourRoundsGiveNothing()
    {
        await using var shop = await PurchaseServer.OwnAsync(postgres);
        using var buyer = await shop.BuyerAsync();
        for (var round = 0; round < 4; round++)
        {
            await shop.RefundAsync(await buyer.BuyAsync("pull_11"), 100_000);
            var packs = new List<string>();
            while ((await buyer.Player.Phone.Service<IWalletService>().GetWallet()).CrystalsOwed > 0)
            {
                packs.Add(await buyer.PayAsync("crystals_56"));
                await buyer.DeliverAsync(packs[^1]);
            }
            foreach (var pack in packs) await shop.RefundAsync(pack, 100_000);
        }
        Assert.Equal(0, await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM pulls WHERE player_id = @me", ("me", buyer.Id)));
    }
}
