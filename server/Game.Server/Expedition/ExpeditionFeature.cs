using Game.Server.Hosting;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Expedition;

internal sealed class ExpeditionFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<ExpeditionStore>();
        services.AddPlayerTables(
            PlayerTable.Removed("expeditions", "Your heroes who are away, and the chest that they bring.", ["player_id"],
                Show("place", "The place they went to."),
                Show("left_at", "When they left."),
                Show("back_at", "From when on the chest can be opened."),
                Show("unit_ids", "The numbers of the units in your box."),
                Show("units", "Which heroes they are."),
                Show("chest", "What is in the chest.")));
    }
}
