using System.Text;
using Game.Contracts;
using Game.Server.Tests.Purchases;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.Packs.PackSteps;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Packs;

[Collection(ServerTests.Name)]
public sealed class PackPrivacyTests(PurchaseServer shop) : IClassFixture<PurchaseServer>
{
    [Fact]
    public async Task TablesAreKnown()
    {
        using var buyer = await shop.BuyerAsync();
        using var other = await shop.BuyerAsync();
        await other.BuyAsync(Card);
        await other.BuyAsync(Starter);
        Assert.Equal(0, (await buyer.Player.WarningAsync(DeletionChoice.Now)).CardDays);
        var (card, starter) = (await buyer.BuyAsync(Card), await buyer.BuyAsync(Starter));
        await buyer.TakeAsync();
        await buyer.UseAsync("u04");

        var file = await buyer.Player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        var parts = JObject.Parse(Encoding.UTF8.GetString((await buyer.Player.Privacy.GetExportPart(new() { Id = file.Id })).Content))["parts"]!.ToDictionary(part => (string)part["name"]!);
        var row = Assert.Single(parts["monthly_cards"]["entries"]!);
        Assert.Equal((2, 30, 1, 1), ((int)row["crystals"]!, (int)row["days"]!, (int)row["reached"]!, (int)row["given"]!));
        Assert.Equal("u04", (string?)Assert.Single(parts["starter_packs"]["entries"]!)["unit"]);

        // The page before a deletion names the days that end with the account, also those that wait.
        Assert.Equal(29, (await buyer.Player.WarningAsync(DeletionChoice.Now)).CardDays);
        shop.Now += TimeSpan.FromDays(3);
        Assert.Equal(29, (await buyer.Player.WarningAsync(DeletionChoice.Now)).CardDays);

        var rest = (await other.Player.RowAsync("monthly_cards"), await other.Player.RowAsync("starter_packs"));
        Assert.True((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        Assert.Equal(("", ""), (await buyer.Player.RowAsync("monthly_cards"), await buyer.Player.RowAsync("starter_packs")));
        Assert.NotEqual("", await buyer.Player.RowAsync("purchase_payments"));
        Assert.Equal(rest, (await other.Player.RowAsync("monthly_cards"), await other.Player.RowAsync("starter_packs")));

        // The money goes back only now: the book hears of it, and nothing else is written for somebody who is gone.
        foreach (var proof in new[] { card, starter }) await shop.RefundAsync(proof, 100_000);
        Assert.Equal(2, await ScalarAsync<long>(shop.Server.Database, "SELECT count(*) FROM refunds WHERE player_id = @me AND done_turn = turn", ("me", buyer.Id)));
        Assert.Equal("", await buyer.Player.RowAsync("refund_parts"));
    }

    /// <summary>Tried as the owner of the tables and superuser: what was paid cannot get lost or come twice, not even by mistake.</summary>
    [Theory]
    [InlineData("DELETE FROM monthly_cards WHERE player_id = @me")]
    [InlineData("TRUNCATE monthly_cards")]
    [InlineData("UPDATE monthly_cards SET given = 0 WHERE player_id = @me")]
    [InlineData("UPDATE monthly_cards SET given = 31, reached = 31 WHERE player_id = @me")]
    [InlineData("UPDATE monthly_cards SET counted_to = counted_to - 1 WHERE player_id = @me")]
    [InlineData("UPDATE monthly_cards SET days = 60 WHERE player_id = @me")]
    [InlineData("DELETE FROM starter_packs WHERE player_id = @me")]
    [InlineData("TRUNCATE starter_packs")]
    [InlineData("UPDATE starter_packs SET unit = NULL, used_at = NULL WHERE player_id = @me")]
    [InlineData("UPDATE starter_packs SET unit = 'u05' WHERE player_id = @me")]
    public async Task WhatIsPaidStays(string sql)
    {
        using var buyer = await shop.BuyerAsync();
        await buyer.BuyAsync(Card);
        await buyer.BuyAsync(Starter);
        await buyer.TakeAsync();
        await buyer.UseAsync("u04");
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(shop.Server.Database, sql, ("me", buyer.Id)));
    }
}
