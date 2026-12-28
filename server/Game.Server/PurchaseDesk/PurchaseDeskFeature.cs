using Game.Server.Admin;
using Game.Server.Hosting;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.PurchaseDesks;

/// <summary>The page of support for the book of purchases. The folder has the name of the ticket, the namespace not: PurchaseDesk is a class.</summary>
internal sealed class PurchaseDeskFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<SeenPurchases>();
        services.AddScoped<SupportPurchases>();
        services.AddScoped<PaidCrystals>();
        services.AddScoped<IPlayerPanel, PurchasePanel>();
        services.AddPlayerPanel("Purchases without payment", "What the player began to buy and did not pay, or not yet. It is only for questions: nothing was taken for these. The money is our price list in US dollars.",
            ["Begun (UTC)", "What", "Price", "How it stands", "Waits since (UTC)"],
            """
            SELECT place, to_char(started_at AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS'), offer, '$' || to_char(cents / 100.0, 'FM999,999,990.00'),
                CASE step WHEN 1 THEN 'Begun: the window of the store may be open' WHEN 2 THEN 'Waits for cash or for a parent' ELSE 'Over: no money came' END,
                to_char(waits_since AT TIME ZONE 'UTC', 'YYYY-MM-DD HH24:MI:SS')
            FROM (SELECT row_number() OVER (ORDER BY started_at, id) AS place, * FROM purchase_starts WHERE player_id = @me AND step <> 4) s
            WHERE place < @before ORDER BY place DESC LIMIT @most
            """);
        services.AddScoped<IPlayerPanel, LimitPanel>();
        foreach (var number in PurchaseNumbers.All) services.AddDailyNumber(number);
        services.AddPlayerTables(PlayerTable.Removed("purchase_testers", "That your account is one of our testers: purchases in the test shop of a store count for it, without money.", ["player_id"],
            Show("marked_at", "Since when.")));
    }
}
