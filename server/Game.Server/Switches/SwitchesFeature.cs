using Game.Server.Hosting;

namespace Game.Server.Switches;

internal sealed class SwitchesFeature : IFeature
{
    public void AddServices(IServiceCollection services) => services.AddScoped<ICallGate, SwitchGate>().AddScoped<SwitchBoard>();
}
