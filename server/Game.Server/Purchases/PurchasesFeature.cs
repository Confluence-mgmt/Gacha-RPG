using Game.Server.Hosting;
using Game.Server.Privacy;
using Microsoft.Extensions.Options;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Purchases;

internal sealed class PurchasesFeature : IFeature
{
    private const string Books = "It proves what was paid and what was given for it, and money that comes late is still recognised by it. It stays without your logins, under the number of the account, but with the number that the store gave the purchase. The store knows who paid it.";

    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<PurchasesSettings>().BindConfiguration("Purchases").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<IValidateOptions<PurchasesSettings>, PurchasesSettings.Check>();
        services.AddSingleton<Stores>();
        services.AddSingleton<PurchaseTries>();
        services.AddScoped<IOfferGoods, CrystalPacks>();
        services.AddScoped<PurchaseStarts>();
        services.AddScoped<MyPurchases>();
        services.AddScoped<PurchaseDesk>();
        services.AddSingleton<ClosingJob>();
        services.AddHostedService(s => s.GetRequiredService<ClosingJob>());
        services.AddSingleton<StartsJob>();
        services.AddHostedService(s => s.GetRequiredService<StartsJob>());
        services.AddPlayerTables(Tables);
    }

    private static readonly string[] Player = ["player_id"];

    private static PlayerTable[] Tables =>
    [
        PlayerTable.Stays("purchase_starts", "What you began to buy with money, also when nothing was paid.", Books, Player,
            Show("id", "The random number that went to the store with the purchase."),
            Show("offer", "What it was, by its name in the game.").NoName(),
            Show("cents", "The price in US cents, as it counts for your monthly limit."),
            Show("step", $"How it stands: {(int)StartStep.Open} begun, {(int)StartStep.Waits} waits for the payment, {(int)StartStep.Over} ended without one, {(int)StartStep.Paid} paid."),
            Show("started_at", "When you began."),
            Show("waits_since", "Since when it waited for cash or a permission.")),
        PlayerTable.Stays("purchase_payments", "What you paid for.", Books, Player,
            Show("store", "Who took the money: 1 Apple, 2 Google."),
            Show("sandbox", "Whether it was only a test without money."),
            Show("key", "The number of the purchase at the store.").NoName(),
            Show("id", "Our random number for it."),
            Show("start_id", "Which beginning it belongs to."),
            Show("named_start", "Which beginning came with it, also if you did not get it."),
            Show("count_id", "Its number in your monthly count."),
            Show("product", "What the store calls it.").NoName(),
            Show("offer", "What it was, by its name in the game.").NoName(),
            Show("pieces", "How many you bought at once."),
            Show("step", $"What became of it: {(int)PaymentStep.Given} you got it, {(int)PaymentStep.Held} held for support, {(int)PaymentStep.MoneyBack} the money goes back."),
            Show("reason", "Why you did not get it, as a number that support can read."),
            Show("cents", "The price in US cents, as it counts for your monthly limit."),
            Show("crystals", "How many crystals you got for it."),
            Show("doubled", "Whether it was doubled as the first one of its size."),
            Show("paid_at", "When you paid, says the store."),
            Show("booked_at", "When it was written down here."),
            Show("closed_at", "When support closed it."),
            Show("closed_why", $"What the store had said: {(int)WhyClosed.StoreOver} your money went back, {(int)WhyClosed.StoreForgot} it does not know the purchase any more.")),
        PlayerTable.Removed("purchase_waits", "What you bought and still have to pay, such as in cash. An entry goes once it is paid or cancelled.", Player,
            Show("store", "Who takes the money: 1 Apple, 2 Google."),
            Show("sandbox", "Whether it was only a test without money."),
            Show("key", "The number of the purchase at the store."),
            Show("start_id", "Which beginning it belongs to."),
            Show("count_id", "Its number in your monthly count."),
            Show("counts", "Whether it counts for your monthly limit."),
            Show("since", "Since when it waits.")),
        PlayerTable.Stays("purchase_closings", "What the store has not been told yet about your purchases. Each entry goes once the store knows.", "The store has to hear of a payment also when the account is gone.", Player,
            Show("store", "Who took the money: 1 Apple, 2 Google."),
            Show("sandbox", "Whether it was only a test without money."),
            Show("key", "The number of the purchase at the store.").NoName(),
            Show("product", "What the store calls it.").NoName(),
            Show("money_back", "Whether the store is told to give the money back."),
            Show("paid_at", "When you paid, says the store."),
            Show("tries", "How often we tried to tell it."),
            Show("next_at", "When we try again.")),
    ];
}
