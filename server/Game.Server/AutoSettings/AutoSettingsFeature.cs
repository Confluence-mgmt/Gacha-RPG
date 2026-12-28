using Game.Server.Hosting;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.AutoSettings;

internal sealed class AutoSettingsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<AutoSettingsStore>();
        services.AddScoped<IUnitAuto>(s => s.GetRequiredService<AutoSettingsStore>());
        services.AddPlayerTables(
            PlayerTable.Removed("auto_settings", "What Auto does with each of your units, where you chose it.", ["player_id"],
                Show("unit_id", "The number of the unit in your box."),
                Show("modes", "When Auto uses the skill, the Arts and the three items: 0 for a boss only, 1 always, 2 never."),
                Show("arts", "The kind of Arts that Auto saves for: 0 the first, 1 the second, 2 the third. Empty: as a new unit has it."),
                Show("rules", "Your own rules, the strongest first: a condition, its number, and the action.")));
    }
}
