using Game.Server.Hosting;
using Game.Server.Privacy;

namespace Game.Server.LinkEnding;

internal sealed class LinkEndingFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<LinkEndingSettings>().BindConfiguration("LinkEnding").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<LinkPartners>();
        services.AddScoped<AppleNotices>();
        services.AddScoped<ILeavingAccount, LinksLeave>();
    }
}
