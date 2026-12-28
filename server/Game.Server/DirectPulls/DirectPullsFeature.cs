using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Purchases;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.DirectPulls;

internal sealed class DirectPullsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<DirectPullsSettings>().BindConfiguration("DirectPulls").ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped<IOfferGoods, DirectPulls>();
        services.AddPlayerTables(PlayerTable.Stays("direct_pulls", "The pulls that you began to buy with money.",
            "It belongs to the book of what was paid, and proves what you were shown and that it was rolled once.", ["player_id"],
            Show("start_id", "Which purchase it belongs to."),
            Show("banner", "The banner.").NoName(),
            Show("banner_version", "A check sum of what the page of the banner said.").NoName(),
            Show("odds", "A check sum of its chances.").NoName(),
            Show("seen_pulls", "Your pulls there before it."),
            Show("pulls", "How many pulls you began to buy."),
            Show("worth", "What the same pull cost in crystals then."),
            Show("request_id", "The random number of the step in which it was rolled. Your pulls have the same."),
            Hide("result", "The same as in your pulls, written for the app.").NoName(),
            Show("rolled_at", "When it was rolled."),
            Show("seen_at", "When the app had shown it to you.")));
    }
}
