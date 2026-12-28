using Game.Contracts;
using Game.Server.AccountChoice;
using Game.Server.Box;
using Game.Server.Summon;
using Game.Server.Tests.Box;
using Game.Server.Tests.Purchases;
using Game.Server.Tests.Summon;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using static Game.Server.Tests.Packs.PackSteps;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Packs;

/// <summary>What a player has to know about the ticket of the Starter Pack before it is paid, used or lost.</summary>
[Collection(ServerTests.Name)]
public sealed class PackTests(PurchaseServer shop) : IClassFixture<PurchaseServer>
{
    [Fact]
    public async Task TheTicketIsNamed()
    {
        using var buyer = await shop.BuyerAsync();
        Assert.Equal((false, false, false), await NamedAsync());
        var proof = await buyer.BuyAsync(Starter);
        await CrystalsOwedTests.TradeAsync(buyer.Player.Phone, take: 30); // nothing else that was paid for is left
        Assert.Equal((true, true, true), await NamedAsync());

        // Whoever was shown a warning without it is asked once more.
        var seen = await buyer.Player.WarningAsync(DeletionChoice.Now);
        seen.Ticket = false;
        var refusal = await Assert.ThrowsAsync<Grpc.Core.RpcException>(async () => await buyer.Player.Privacy.DeleteAccount(new() { RequestId = Guid.NewGuid(), Choice = DeletionChoice.Now, Seen = seen }));
        Assert.Equal(PrivacyErrorCodes.WarningChanged, refusal.Status.Detail);

        // It is gone with the money, back with it, and used it is no loss any more.
        await shop.RefundAsync(proof, 100_000);
        Assert.Equal((false, false, false), await NamedAsync());
        await shop.RefundAsync(proof, 0);
        Assert.True((await buyer.Player.WarningAsync(DeletionChoice.AfterWait)).Ticket);
        await buyer.UseAsync("u04");
        Assert.False((await buyer.Player.WarningAsync(DeletionChoice.Now)).Ticket);

        async Task<(bool Warning, bool Card, bool HasBought)> NamedAsync()
        {
            await using var scope = shop.Server.Services.CreateAsyncScope();
            await using var connection = await shop.Server.Services.GetRequiredService<NpgsqlDataSource>().OpenConnectionAsync();
            var card = await scope.ServiceProvider.GetRequiredService<AccountCards>().ReadAsync(sql => new(sql, connection) { Parameters = { new("me", buyer.Id) } }, buyer.Id, default);
            return ((await buyer.Player.WarningAsync(DeletionChoice.Now)).Ticket, card.Ticket, card.HasBought);
        }
    }

    /// <summary>The Luck is a number that is said before anybody pays, the best that a summon can bring, whatever the dice say.</summary>
    [Fact]
    public async Task NoChanceInTheTicket()
    {
        await using var scope = shop.Server.Services.CreateAsyncScope();
        var terms = scope.ServiceProvider.GetRequiredService<SummonTerms>();
        Assert.True(terms.StartLuckHighest > terms.StartLuckLowest);
        try
        {
            foreach (var dice in new Func<int, int>[] { _ => 0, below => below - 1, below => below / 2 })
            {
                shop.Server.Knobs().Dice = dice;
                using var buyer = await shop.BuyerAsync();
                var before = (await buyer.Packs().GetPacks()).Ticket;
                Assert.Equal((terms.StartLuckHighest, 0), (before.Luck, before.AsTokens.Length));
                await buyer.BuyAsync(Starter);
                Assert.Equal(before.Luck, Assert.Single((await buyer.UseAsync("u04")).Received.Lines).Unit!.Luck);
            }
        }
        finally
        {
            shop.Server.Knobs().Dice = null;
        }

        // One with every break comes as tokens, and that is said before the purchase, with their number.
        using var old = await shop.BuyerAsync();
        await old.Player.Phone.GiveAsync(Gift.Unit("u04", 1), Gift.Unit("u05", 1));
        Assert.Empty((await old.Packs().GetPacks()).Ticket.AsTokens); // to have him is not enough
        await ExecuteAsync(shop.Server.Database, "UPDATE units SET breaks = 5, tier = @last WHERE player_id = @me AND unit = 'u04'", ("me", old.Id), ("last", (short)Game.Server.Growth.UnitTier.Awakened));
        var said = Assert.Single((await old.Packs().GetPacks()).Ticket.AsTokens);
        await old.BuyAsync(Starter);
        Assert.Equal(("u04", said.Count), Assert.Single((await old.Packs().GetPacks()).Ticket.AsTokens) is var now ? (now.Unit, now.Count) : default);
        Assert.True(said.Count > 0);
        var line = Assert.Single((await old.UseAsync("u04")).Received.Lines);
        Assert.Equal((ReceivedAs.UnitAsTokens, (long)said.Count), (line.As, line.Count));
    }
}
