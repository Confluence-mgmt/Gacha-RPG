using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Purchases;
using Npgsql;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Packs;

internal sealed class PacksFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<PlayerCards>();
        services.AddScoped<StarterPacks>();
        services.AddScoped<IOfferGoods>(s => s.GetRequiredService<PlayerCards>());
        services.AddScoped<IOfferGoods>(s => s.GetRequiredService<StarterPacks>());
        services.AddScoped<ILeavingAccount, PacksLeave>();
        services.AddPlayerTables(
            PlayerTable.Removed("monthly_cards", "Your monthly cards.", ["player_id"],
                Show("number", "The number of this card. The oldest one runs first."),
                Show("store", "Who took the money: 1 Apple, 2 Google."),
                Show("sandbox", "Whether it was only a test without money."),
                Show("key", "The number of the purchase at the store."),
                Show("crystals", "How many crystals it gives each day."),
                Show("days", "For how many days you bought it."),
                Show("kept", "How many of them are still paid for. Fewer when money went back to you."),
                Show("reached", "How many of its days have come."),
                Show("given", "For how many of them you took the crystals."),
                Show("counted_to", "The last day of the game that was counted.")),
            PlayerTable.Removed("starter_packs", "Your starter pack and its ticket.", ["player_id"],
                Show("store", "Who took the money: 1 Apple, 2 Google."),
                Show("sandbox", "Whether it was only a test without money."),
                Show("key", "The number of the purchase at the store."),
                Show("offer", "What it was, by its name in the game."),
                Show("unit", "The unit that you chose. Empty: the ticket was not used."),
                Show("used_at", "When you chose it."),
                Show("taken_back", "Whether the money went back to you.")));
    }

    /// <summary>The page before a deletion names the days and the ticket that would be lost.</summary>
    private sealed class PacksLeave : ILeavingAccount
    {
        public string Ends => "monthly cards and the ticket";

        public async Task<Losses> LosesAsync(Func<string, NpgsqlCommand> command, Losses soFar, CancellationToken cancel) =>
            soFar with
            {
                CardDays = checked(soFar.CardDays + (await PackRows.CardsAsync(command, cancel)).Sum(card => card.Left)),
                Ticket = await PackRows.StarterAsync(command, cancel) is { HasTicket: true },
            };
    }
}
