using System.Diagnostics;
using System.Security.Cryptography;
using Cysharp.Threading;
using Game.Config;
using Game.Server.Configs;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Game.Server.Progress;
using Game.Server.Social;
using Game.Sim;
using Grpc.AspNetCore.Server;
using MagicOnion.Server;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;

namespace Game.Server.Rooms;

public sealed class RoomsFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<RoomSettings>().BindConfiguration("Rooms").ValidateDataAnnotations()
            .Validate(s => s.SilentSeconds >= 4 * s.JobSeconds, "Rooms:SilentSeconds must be four times Rooms:JobSeconds at least")
            .Validate(s => s.PhoneSilentMs >= 3L * s.HeartbeatMs, "Rooms:PhoneSilentMs must be three times Rooms:HeartbeatMs at least").ValidateOnStart();
        services.AddOptions<MagicOnionOptions>().Configure<IOptions<RoomSettings>>((all, mine) => // only hubs that say [Heartbeat]
            (all.StreamingHubHeartbeatInterval, all.StreamingHubHeartbeatTimeout) = (TimeSpan.FromMilliseconds(mine.Value.HeartbeatMs), null)); // it only asks. PhoneLine listens
        services.AddSingleton<PhoneLines>();
        services.Configure<GrpcServiceOptions>(all => all.Interceptors.Add<PhoneLines>());
        services.AddSingleton(new RoomTermsOf(RoomTerms.From));
        services.AddSingleton(new RoomClock(() => (long)Stopwatch.GetElapsedTime(0).TotalMilliseconds));
        services.AddSingleton<ILogicLooperPool>(s =>
            new LogicLooperPool(SimInfo.TicksPerSecond, s.GetRequiredService<IOptions<RoomSettings>>().Value.LoopCount, RoundRobinLogicLooperPoolBalancer.Instance));
        services.AddSingleton(s => RoomLoad.Of(s.GetRequiredService<ILogicLooperPool>()));

        // Rooms live longer than one call, and this server has one config from its start to its end. A server that gets a new one while
        // it runs has to make these anew for new rooms: README.md.
        services.AddSingleton(s => s.GetRequiredService<RoomTermsOf>().Config(s.GetRequiredService<ServerConfig>().Live));
        services.AddSingleton(s => s.GetRequiredService<RoomTerms>().Rules);
        services.AddSingleton(s => new RaidRooms(
            s.GetRequiredService<RoomRules>(), s.GetRequiredService<IOptions<RoomSettings>>().Value is var set ? set.LoopCount * set.RoomsPerLoop : 0, RandomNumberGenerator.GetInt32));
        services.AddSingleton<RoomKeeper>();

        services.AddPlayerTables(RoomTables.All);
        services.AddScoped<IRoomGate>(s => s.GetRequiredService<StageEntry>());
        services.AddScoped<RoomSwitch>();
        services.AddScoped<IGuildRooms, RoomsOfGuild>();
        services.AddScoped<IFriendRooms, RoomsOfFriends>();
        services.AddSingleton<RoomStore>();
        services.AddScoped<RoomDoor>();
        services.AddScoped<RoomStarter>();
        services.AddScoped<RoomEnder>();
        services.AddSingleton<RoomJob>();
        services.AddHostedService(s => s.GetRequiredService<RoomJob>());
        services.AddHostedService<StartAndStop>();
    }

    /// <summary>
    /// "Stopping" comes before the network stops: Kestrel waits for open connections, and a room would keep it waiting. See
    /// learn.microsoft.com/dotnet/core/extensions/generic-host, "IHostedLifecycleService".
    /// </summary>
    private sealed class StartAndStop(RoomKeeper keeper, IServiceScopeFactory scopes, ILogger<RoomsFeature> log) : IHostedLifecycleService
    {
        public async Task StartAsync(CancellationToken cancel)
        {
            await using var scope = scopes.CreateAsyncScope();
            var get = scope.ServiceProvider;
            if (get.GetRequiredService<GameConfig>().Tables.RaidTable.Count == 0) log.LogError("Raid rooms are closed for everybody: raids.json has no raid");
        }

        public Task StoppingAsync(CancellationToken cancel) => keeper.StopAsync(cancel);

        public Task StartingAsync(CancellationToken cancel) => Task.CompletedTask;

        public Task StartedAsync(CancellationToken cancel) => Task.CompletedTask;

        public Task StopAsync(CancellationToken cancel) => Task.CompletedTask;

        public Task StoppedAsync(CancellationToken cancel) => Task.CompletedTask;
    }
}
