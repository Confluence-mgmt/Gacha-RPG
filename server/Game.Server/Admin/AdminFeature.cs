using Game.Server.Hosting;
using Game.Server.Privacy;
using Microsoft.Extensions.Options;

namespace Game.Server.Admin;

internal sealed class AdminFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<AdminSettings>().BindConfiguration("Admin").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<IValidateOptions<AdminSettings>, AdminSettings.Check>();
        services.AddSingleton<AdminJob>();
        services.AddHostedService(s => s.GetRequiredService<AdminJob>());
        services.AddSingleton<NumbersJob>();
        services.AddHostedService(s => s.GetRequiredService<NumbersJob>());
        services.AddSingleton<AdminHost>();
        services.AddHostedService(s => s.GetRequiredService<AdminHost>());
        services.AddScoped<PlayerFinder>();
        services.AddScoped<IPlayerSearch, FriendCodeSearch>();
        services.AddScoped<INameDesk, GuildNameDesk>();
        services.AddPlayerTables(AdminTables.All);
        BasicPanels.Add(services);
    }
}
