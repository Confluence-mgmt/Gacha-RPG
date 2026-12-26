using System.Reflection;
using Game.Server.Accounts;
using Game.Server.Configs;
using Game.Server.Data;
using Grpc.AspNetCore.Server;
using MagicOnion.Server.Filters;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Server.Kestrel.Core;

namespace Game.Server.Hosting;

public static class ServerApp
{
    public const string DatabaseVariable = "GAME_DB";

    /// <param name="args">Command line settings, such as --Game:SessionHours=24.</param>
    /// <param name="configure">For tests: change the builder before the app is made.</param>
    /// <param name="moreServices">For tests: assemblies with extra calls and features.</param>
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
        // Before anything else, so that a bad config touches no database.
        var config = ServerConfig.Load(builder.Configuration["Game:ConfigFolder"] ?? "config");

        // Finds at the start what cannot be made, and a service that would hold on to one version of the config for ever.
        builder.Host.UseDefaultServiceProvider(o => (o.ValidateScopes, o.ValidateOnBuild) = (true, true));
        Assembly[] assemblies = [typeof(ServerApp).Assembly, .. moreServices]; // named ones, not every loaded one

        var services = builder.Services;
        services.AddOptions<ServerSettings>().BindConfiguration("Game").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton(_ => Database.Open(database));
        services.AddSingleton<ChangeHandler>();
        services.AddSingleton<DatabasePlaces>();
        services.AddSingleton<AccountStore>();
        services.AddHostedService<RequestCleanup>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton(config);
        services.AddScoped(_ => config.Live); // one call sees one version, from its first line to its last
        services.AddFeatures(assemblies);

        services.Configure<KestrelServerOptions>(ConnectionLimits.Configure);
        services.AddGrpc(o => o.MaxReceiveMessageSize = ConnectionLimits.MaxMessageBytes)
            .AddServiceOptions<AccountService>(o => o.MaxReceiveMessageSize = ConnectionLimits.MaxLoginMessageBytes);
        // gRPC measures a message before it unpacks it, so a small one could fill our memory. Ours need no packing. Afterwards,
        // because gRPC fills an empty list again while it is set up.
        services.PostConfigure<GrpcServiceOptions>(o => o.CompressionProviders.Clear());
        services.AddMagicOnion(o =>
        {
            o.MessageSerializer = new Wire();
            o.GlobalFilters.Add(new MagicOnionServiceFilterDescriptor(new FaultFilter()));
            o.GlobalFilters.Add(new MagicOnionServiceFilterDescriptor(new ReadLimit())); // inside the other one, which answers a refusal
        });

        services.AddAuthentication(SessionAuthentication.Scheme)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthentication>(SessionAuthentication.Scheme, null);
        // Closed unless a call says otherwise: a forgotten attribute locks people out, it does not let them in.
        services.AddAuthorizationBuilder()
            .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
        services.AddRateLimiter(RateLimits.Configure);

        var app = builder.Build();
        app.Use(Faults.CatchFaults);
        app.UseAuthentication();
        app.UseRateLimiter();
        app.UseAuthorization();
        app.MapMagicOnionService(assemblies);
        return app;
    }

    /// <summary>Brings the database up to this server: its tables, and which config is the newest.</summary>
    public static void Migrate(WebApplication app)
    {
        using var database = Database.OpenForMigrations(app.Configuration[DatabaseVariable]!);
        Migrator.Run(database, app.Logger);
        app.Services.GetRequiredService<ServerConfig>().Publish(database);
    }
}
