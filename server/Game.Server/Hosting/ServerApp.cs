using System.Reflection;
using Game.Server.Accounts;
using Game.Server.Data;
using MagicOnion.Serialization.MessagePack;
using MagicOnion.Server.Filters;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;

namespace Game.Server.Hosting;

public static class ServerApp
{
    public const string DatabaseVariable = "GAME_DB";
    private const int MaxRequestBytes = 64 * 1024;

    /// <param name="args">Command line settings, such as --Game:SessionHours=24.</param>
    /// <param name="configure">For tests: change the builder before the app is made.</param>
    /// <param name="moreServices">For tests: assemblies with extra calls.</param>
    public static WebApplication Build(
        string[] args, Action<WebApplicationBuilder>? configure = null, params Assembly[] moreServices)
    {
        // The settings file lies next to the program, wherever the program is started from.
        var builder = WebApplication.CreateBuilder(
            new WebApplicationOptions { Args = args, ContentRootPath = AppContext.BaseDirectory });
        configure?.Invoke(builder);

        var database = builder.Configuration[DatabaseVariable];
        if (string.IsNullOrWhiteSpace(database))
            throw new InvalidOperationException($"Set the environment variable {DatabaseVariable} to the Postgres connection string.");

        var services = builder.Services;
        services.AddOptions<ServerSettings>().BindConfiguration("Game").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton(_ => Database.Open(database));
        services.AddSingleton<ChangeHandler>();
        services.AddSingleton<AccountStore>();
        services.AddHostedService<RequestCleanup>();

        services.AddGrpc(o => o.MaxReceiveMessageSize = MaxRequestBytes);
        services.AddMagicOnion(o =>
        {
            o.MessageSerializer = MessagePackMagicOnionSerializerProvider.Default.WithOptions(Wire.Options);
            o.GlobalFilters.Add(new MagicOnionServiceFilterDescriptor(new FaultFilter()));
        });

        services.AddAuthentication(SessionAuthentication.Scheme)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthentication>(SessionAuthentication.Scheme, null);
        // Closed unless a call says otherwise: a forgotten attribute locks people out, it does not let them in.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddRateLimiter(RateLimits.Configure);

        var app = builder.Build();
        app.Use(Faults.CatchDatabaseFaults);
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        // Named assemblies only. Without them every loaded assembly is searched for calls.
        app.MapMagicOnionService([typeof(ServerApp).Assembly, .. moreServices]);
        return app;
    }

    public static void Migrate(WebApplication app)
    {
        using var database = Database.OpenForMigrations(app.Configuration[DatabaseVariable]!);
        Migrator.Run(database);
    }
}
