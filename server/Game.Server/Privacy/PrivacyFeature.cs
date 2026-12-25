using Game.Config;
using Game.Server.Daily;
using Game.Server.Hosting;
using Game.Server.Social;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Game.Server.Privacy;

internal sealed class PrivacyFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<PrivacySettings>().BindConfiguration("Privacy").ValidateDataAnnotations().ValidateOnStart();
        services.AddScoped(s => PrivacyTerms.From(s.GetRequiredService<GameConfig>(), s.GetRequiredService<DailyRules>()));
        services.AddScoped<PrivacyRules>();
        services.AddScoped(s => s.GetRequiredService<PrivacyRules>().Access); // for a feature that asks the table itself
        services.AddScoped<PlayersWho>();
        services.AddScoped<IPlayersWho>(s => s.GetRequiredService<PlayersWho>());
        services.AddHttpContextAccessor();
        services.AddSingleton<ConnectionCountry>();
        services.AddSingleton<ExportPlaces>();
        services.AddScoped<PlayerAccess>();
        services.AddScoped<PlayerSpending>();
        services.AddPlayerTables(TablesBefore.All);
        services.AddScoped<PlayerTables>();
        services.AddScoped<DataExport>();
        services.AddScoped<AccountEraser>();
        services.AddHostedService<CheckAtStart>();
        services.AddHostedService<DeletionJob>();
    }

    /// <summary>
    /// The server does not start with rules that make no sense. What the config does not say yet only keeps things closed, and a
    /// table that nobody spoke for stops deletions and exports. The log names both.
    /// </summary>
    private sealed class CheckAtStart(IServiceScopeFactory scopes, NpgsqlDataSource database, IOptions<PrivacySettings> settings, ILogger<PrivacyFeature> log) : IHostedService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            foreach (var missing in scope.ServiceProvider.GetRequiredService<PrivacyRules>().Terms.Missing()) log.LogError("The config does not have {Missing}", missing);
            if (settings.Value.CountryHeader.Length == 0)
                log.LogError("Privacy:CountryHeader is not set, so the country of a connection is unknown and nothing random can be bought");
            foreach (var problem in scope.ServiceProvider.GetRequiredService<PlayerTables>().Problems(await TableCatalog.ReadAsync(database.CreateCommand, cancel)))
                log.LogCritical("No account can be deleted and no export made. {Problem}", problem);
        }

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
