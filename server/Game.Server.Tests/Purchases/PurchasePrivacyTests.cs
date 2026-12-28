using System.Text;
using Game.Contracts;
using Game.Server.Data;
using Newtonsoft.Json.Linq;
using static Game.Server.Tests.PostgresFixture;

namespace Game.Server.Tests.Purchases;

[Collection(ServerTests.Name)]
public sealed class PurchasePrivacyTests(PurchaseServer shop, PostgresFixture postgres) : IClassFixture<PurchaseServer>
{
    [Fact]
    public async Task ExportAndDeletion()
    {
        shop.Google.Before = (what, _) => what == "close" ? throw new HttpRequestException("503") : Task.CompletedTask; // so that there is something to tell
        using var buyer = await shop.BuyerAsync();
        var proof = await buyer.PayAsync();
        await buyer.DeliverAsync(proof);
        string[] late = [await buyer.PayAsync("crystals_5"), await buyer.PayAsync("crystals_27", PurchaseStore.Apple)]; // brought only when the account is gone
        foreach (var sold in late)
        {
            var id = (sold == late[0] ? shop.Google : shop.Apple).Of(sold).PurchaseId!.Value;
            await buyer.Purchases.CancelPurchase(new() { RequestId = Guid.NewGuid(), PurchaseId = id, Store = PurchaseStore.Google });
        }

        var file = await buyer.Player.Privacy.ExportData(new() { RequestId = Guid.NewGuid() });
        var text = Encoding.UTF8.GetString((await buyer.Player.Privacy.GetExportPart(new() { Id = file.Id })).Content);
        var parts = JObject.Parse(text)["parts"]!.ToDictionary(part => (string)part["name"]!);
        Assert.Equal(3, parts["purchase_starts"]["entries"]!.Count());
        var paid = Assert.Single(parts["purchase_payments"]["entries"]!);
        Assert.Equal(("crystals_13", 499, 26, true), ((string?)paid["offer"], (int)paid["cents"]!, (int)paid["crystals"]!, (bool)paid["doubled"]!));
        Assert.Single(parts["purchase_closings"]["entries"]!);

        Assert.True((await buyer.Player.DeleteAsync(DeletionChoice.Now)).IsDone);
        var kept = await buyer.Player.RowAsync("purchase_payments");
        Assert.NotEqual("", kept); // the books stay, under a number that leads to nobody
        Assert.NotEqual("", await buyer.Player.RowAsync("purchase_starts"));
        Assert.NotEqual("", await buyer.Player.RowAsync("purchase_closings"));

        // The phone makes a new account, and the stores bring what was paid with the old one.
        var ledger = await buyer.Player.RowAsync("wallet_ledger");
        var wallet = await buyer.Player.RowAsync("wallet");
        using var next = await shop.BuyerAsync();
        Assert.Equal(PurchaseOutcome.OtherAccount, (await next.DeliverAsync(proof)).Outcome);
        Assert.Equal(PurchaseOutcome.MoneyBack, (await next.DeliverAsync(late[0])).Outcome);
        Assert.Equal(PurchaseOutcome.Held, (await next.DeliverAsync(late[1])).Outcome);
        Assert.Equal((0, 0), await next.CrystalsAsync());
        Assert.Equal((ledger, wallet, ""), (await buyer.Player.RowAsync("wallet_ledger"), await buyer.Player.RowAsync("wallet"), await next.Player.RowAsync("purchase_payments")));
        Assert.Equal("4 crystals_27, 4 crystals_5", await ScalarAsync<string>(shop.Server.Database,
            "SELECT string_agg(reason || ' ' || offer, ', ' ORDER BY offer) FROM purchase_payments WHERE player_id = @me AND step <> 1", ("me", buyer.Id)));

        // What is still to be told is told, and old starts of an account that is gone are nothing to do.
        shop.Google.Before = null;
        shop.Now += TimeSpan.FromHours(2);
        await shop.Closings.RunOnceAsync(default);
        await shop.AllToldAsync();
        Assert.Equal(0, await shop.Starts.RunOnceAsync(default));
    }

    /// <summary>The books cannot be written anew, not even by mistake.</summary>
    [Theory]
    [InlineData("DELETE FROM purchase_payments")]
    [InlineData("TRUNCATE purchase_payments CASCADE")]
    [InlineData("UPDATE purchase_payments SET crystals = 1 WHERE player_id = @me")]
    [InlineData("DELETE FROM purchase_starts WHERE player_id = @me")]
    [InlineData("UPDATE purchase_starts SET cents = 1 WHERE player_id = @me")]
    [InlineData("UPDATE purchase_starts SET step = 1 WHERE player_id = @me")]
    public async Task WhatIsBookedStays(string sql)
    {
        using var buyer = await shop.BuyerAsync();
        await buyer.DeliverAsync(await buyer.PayAsync());
        await Assert.ThrowsAsync<Npgsql.PostgresException>(() => ExecuteAsync(shop.Server.Database, sql, ("me", buyer.Id)));
    }

    /// <summary>0027 and 0028 were on main before 0026. The runner goes by the names that it has run, so a database that has them still gets 0026.</summary>
    [Fact]
    public async Task ALaterMigrationDoesNotHideThisOne()
    {
        var database = await postgres.NewDatabaseAsync();
        await using var source = Database.OpenForMigrations(database);
        Migrator.Run(source);
        Assert.Equal(2, await ExecuteAsync(database, "DROP TABLE direct_pulls, purchase_closings, purchase_payments, purchase_starts CASCADE; DELETE FROM schemaversions WHERE scriptname LIKE '%0026_purchases.sql' OR scriptname LIKE '%0039_direct_pulls.sql'"));
        Assert.Equal(2, await ScalarAsync<long>(database, "SELECT count(*) FROM schemaversions WHERE scriptname LIKE '%0027_account_choice.sql' OR scriptname LIKE '%0028_way_back.sql'"));
        Migrator.Run(source);
        Assert.Equal(0, await ScalarAsync<long>(database, "SELECT count(*) FROM purchase_payments"));
    }
}
