using Game.Server.Hosting;
using Game.Server.Purchases;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreGoogle;

internal sealed class GoogleFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<GoogleSettings>().BindConfiguration("StoreGoogle").ValidateOnStart();
        services.AddSingleton<IValidateOptions<GoogleSettings>, GoogleSettings.Check>();
        services.AddSingleton(s => new GoogleStandIn(s.GetRequiredService<IHostEnvironment>().IsDevelopment()));
        // A store that is there can be bought at. So without settings there must be none, and that has to be known now: the list of
        // stores is made from what is registered. The host puts itself there, with the settings, before any feature.
        var host = (HostBuilderContext)services.First(one => one.ServiceType == typeof(HostBuilderContext)).ImplementationInstance!;
        if (!(host.Configuration.GetSection("StoreGoogle").Get<GoogleSettings>() ?? new()).IsOff) services.AddSingleton<IStore, GoogleStore>();
    }
}
