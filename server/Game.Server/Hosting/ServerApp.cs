using System.Reflection;
using Game.Server.Accounts;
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
        services.AddSingleton<DatabasePlaces>();
        services.AddSingleton<AccountStore>();
        services.AddHostedService<RequestCleanup>();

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
