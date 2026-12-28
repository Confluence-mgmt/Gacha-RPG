using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Admin;
using Game.Server.Refunds;
using Game.Server.Tests.Box;
using Game.Server.Tests.Configs;
using Game.Server.Tests.Packs;
using Game.Server.Tests.Purchases;
using Microsoft.Extensions.DependencyInjection;
using static Game.Server.Tests.Packs.PackSteps;

namespace Game.Server.Tests.Refunds;

/// <summary>What ended with the money besides crystals is said too, in words that the app has.</summary>
[Collection(ServerTests.Name)]
public sealed class RefundMailTests(PurchaseServer shop) : IClassFixture<PurchaseServer>
{
    [Fact]
    public async Task DaysOfTheCard()
    {
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.BuyAsync(Card);
        await buyer.TakeAsync(); // one of 30, so 29 are left

        // A small part takes a day and no crystal: 4% of 10 is none.
        await IsToldAsync(4_000, "Refunds.DaysGone: days 1");
        await IsToldAsync(50_000, "Refunds.DaysGone: days 14", "Refunds.Taken: crystals 5, moved 5, owed 0");
        await IsToldAsync(50_001);
        // Of all 30 one was taken, and what is told are those that do not come: 14 more. The one that came goes back in crystals.
        await IsToldAsync(100_000, "Refunds.DaysGone: days 14", "Refunds.Taken: crystals 7, moved 7, owed 0");
        await IsToldAsync(0, "Refunds.DaysBack: days 29", "Refunds.Back: crystals 12, moved 12, owed 0");
        Assert.Equal("0, 29", await buyer.CardAsync());

        async Task IsToldAsync(int share, params string[] letters)
        {
            await shop.RefundAsync(proof, share);
            await ToldAsync(buyer, letters);
        }
    }

    /// <summary>Days that have come and were not taken are still the player's, and are lost with the money like those to come. The warning before a deletion counts them too.</summary>
    [Fact]
    public async Task DaysThatWereNotTaken()
    {
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.BuyAsync(Card);
        await buyer.TakeAsync();
        shop.Now += TimeSpan.FromDays(5);
        Assert.Equal("5, 24", await buyer.CardAsync());
        Assert.Equal(29, (await buyer.Player.WarningAsync(DeletionChoice.Now)).CardDays);
        await shop.RefundAsync(proof, 100_000);
        await ToldAsync(buyer, ["Refunds.DaysGone: days 29", "Refunds.Taken: crystals 12, moved 12, owed 0"]);
        Assert.Equal(0, (await buyer.Player.WarningAsync(DeletionChoice.Now)).CardDays);
    }

    /// <summary>After a part of the money the warning before a deletion names the days that are still paid for: those that are ready and were not taken, and those to come.</summary>
    [Fact]
    public async Task DaysLeftAfterAPartRefund()
    {
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.BuyAsync(Card);
        await buyer.TakeAsync();
        shop.Now += TimeSpan.FromDays(5);
        await shop.RefundAsync(proof, 50_000); // 15 of 30 stay, one was taken
        Assert.Equal("5, 9", await buyer.CardAsync());
        Assert.Equal(14, (await buyer.Player.WarningAsync(DeletionChoice.Now)).CardDays);
        await shop.RefundAsync(proof, 90_000); // three stay, and two of them are ready
        Assert.Equal(("2, 0", 2), (await buyer.CardAsync(), (await buyer.Player.WarningAsync(DeletionChoice.Now)).CardDays));
    }

    /// <summary>Pieces go back one by one, and one of them comes again: each time only what is new.</summary>
    [Fact]
    public async Task PiecesThatComeBack()
    {
        using var buyer = await shop.BuyerAsync();
        var proof = shop.Google.Sell(Card, await buyer.StartAsync(Card), shop.Now, pieces: 3); // 90 days and 30 crystals
        await buyer.DeliverAsync(proof);
        await IsToldAsync(2, "Refunds.DaysGone: days 30", "Refunds.Taken: crystals 10, moved 10, owed 0");
        await IsToldAsync(1, "Refunds.DaysGone: days 30", "Refunds.Taken: crystals 10, moved 10, owed 0");
        await IsToldAsync(2, "Refunds.DaysBack: days 30", "Refunds.Back: crystals 10, moved 10, owed 0");
        await IsToldAsync(2);
        Assert.Equal(("20, 0, 0", "1, 59"), (await buyer.HasAsync(), await buyer.CardAsync()));

        async Task IsToldAsync(int left, params string[] letters)
        {
            shop.Now += TimeSpan.FromSeconds(1);
            await shop.Server.Services.GetRequiredService<RefundJob>().SayAsync(StoreRefund.OfPiecesLeft(shop.Google.Of(proof).Key, left, shop.Now), default);
            await shop.SettledAsync();
            await ToldAsync(buyer, letters);
        }
    }

    /// <summary>The words themselves: "gone" is gone and "back" is back.</summary>
    [Theory]
    [InlineData("Refunds.DaysGone", "Refund: days of your Monthly Card that are gone: {days}")]
    [InlineData("Refunds.DaysBack", "Refund undone: days of your Monthly Card that are back: {days}")]
    [InlineData("Refunds.TicketGone", "Refund: the ticket of your Starter Pack is gone")]
    [InlineData("Refunds.TicketBack", "Refund undone: the ticket of your Starter Pack is back")]
    public void SaysWhatItMeans(string reason, string english) => Assert.Contains(english, Texts(reason));

    [Fact]
    public async Task TheTicket()
    {
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.BuyAsync(Starter);
        await IsToldAsync(50_000, "Refunds.Taken: crystals 15, moved 15, owed 0"); // a part takes no ticket, and says nothing of it
        await IsToldAsync(100_000, "Refunds.TicketGone: tickets 1", "Refunds.Taken: crystals 15, moved 15, owed 0");
        await IsToldAsync(0, "Refunds.TicketBack: tickets 1", "Refunds.Back: crystals 30, moved 30, owed 0");
        await buyer.UseAsync("u04");
        await IsToldAsync(100_000, "Refunds.Taken: crystals 30, moved 30, owed 0"); // the unit stays, and there was no ticket any more

        async Task IsToldAsync(int share, params string[] letters)
        {
            await shop.RefundAsync(proof, share);
            await ToldAsync(buyer, letters);
        }
    }

    private static async Task ToldAsync(Buyer buyer, string[] letters)
    {
        var mail = await buyer.Player.Phone.MailAsync();
        Assert.Equal(letters.Order(StringComparer.Ordinal), mail.Select(one => $"{one.Reason}: {string.Join(", ", one.Facts.Select(fact => $"{fact.Name} {fact.Count}"))}").Order(StringComparer.Ordinal));
        foreach (var one in mail)
        {
            Assert.NotEqual(one.Reason, AdminWords.Cause(one.Reason));
            Assert.All(Texts(one.Reason), text => Assert.All(Regex.Matches(text, @"\{(\w+)\}").Select(match => match.Groups[1].Value), name => Assert.Contains(one.Facts, fact => fact.Name == name)));
            Assert.Equal(("gold", 1L), (one.Things.Single().Id, one.Things.Single().Count));
            await buyer.Player.Phone.ClaimAsync(one.Id);
        }
    }

    /// <summary>Of every language that the app has.</summary>
    private static string[] Texts(string reason)
    {
        var files = Directory.GetFiles(Path.Combine(FeatureTests.ServerSource(), "..", "..", "strings"), "home.*.json", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        return [.. files.Select(file => Regex.Match(File.ReadAllText(file), $"\"home\\.gift\\.{reason.Replace('.', '_').ToLowerInvariant()}\": \"(.*)\"") is { Success: true } match ? match.Groups[1].Value : throw new InvalidOperationException($"{file} has no words for {reason}"))];
    }
}
