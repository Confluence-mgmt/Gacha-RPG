using Game.Server.Hosting;
using Game.Server.Purchases;
using Microsoft.Extensions.Options;

namespace Game.Server.StoreApple;

internal sealed class AppleFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<AppleSettings>().BindConfiguration("StoreApple").ValidateOnStart();
        services.AddSingleton<IValidateOptions<AppleSettings>, AppleSettings.Check>();
        services.AddSingleton(s => new AppleStandIns(s.GetRequiredService<IHostEnvironment>().IsDevelopment()));
        services.AddSingleton<AppleSignature>();
        services.AddSingleton<AppleApi>();
        services.AddSingleton<IStore, AppleStore>();
    }
}
