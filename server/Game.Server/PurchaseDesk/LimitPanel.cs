using Game.Server.Admin;
using Game.Server.Privacy;
using Npgsql;

namespace Game.Server.PurchaseDesks;

/// <summary>On the page of the player: the limit that they set for themselves, as the shop reckons with it now.</summary>
internal sealed class LimitPanel(NpgsqlDataSource database, PrivacyRules rules, TimeProvider clock) : IPlayerPanel
{
    public string Title => "Monthly limit";

    public string About => "What the player allows themselves in a month, in US dollars of our price list. Only the player can change it. What was begun and not paid yet counts too.";

    public async Task<PanelRows> ReadAsync(Guid player, long before, CancellationToken cancel)
    {
        await using var connection = await database.OpenConnectionAsync(cancel);
        var state = await PrivacyStore.SpendingAsync(sql => new(sql, connection) { Parameters = { new("me", player) } }, cancel);
        var now = rules.Spending.Look(state, clock.GetUtcNow());
        return new(["Limit", "Used this month", "Left", "New limit", "It holds from (UTC)", "The month ends (UTC)"],
            [[Limit(now.Limit), SeenPurchases.Dollars(now.Used), now.Left is { } left ? SeenPurchases.Dollars(left) : "",
                now.Raise is { } raise ? Limit(raise.To) : "", now.Raise is { } waits ? AdminWords.Time(waits.From) : "", AdminWords.Time(now.NextMonthAt)]], null);
    }

    private static string Limit(long? cents) => cents is { } some ? SeenPurchases.Dollars(some) : "none";
}
