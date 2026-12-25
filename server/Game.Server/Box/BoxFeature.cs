using Game.Config;
using Game.Server.Hosting;

namespace Game.Server.Box;

internal sealed class BoxFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped(s => BoxRules.From(s.GetRequiredService<GameConfig>()));
        services.AddScoped<PlayerBox>();
    }
}
