using Grpc.Net.Client;
using MagicOnion;
using MagicOnion.Client;
using MagicOnion.Server;
using MessagePack;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Game.Config.Tests;

public interface IOneProgramService : IService<IOneProgramService>
{
    UnaryResult<int> AddOne(int number);
}

public sealed class OneProgramService : ServiceBase<IOneProgramService>, IOneProgramService
{
    public UnaryResult<int> AddOne(int number) => UnaryResult.FromResult(number + 1);
}

/// <summary>Server and app hold the config tables and talk through MagicOnion. Both bring MessagePack, and it must be one they share.</summary>
public class OneProgramTests
{
    [Fact]
    public async Task ConfigTablesAndServerCallsShareOneProgram()
    {
        var skill = new Skill();
        var copy = MessagePackSerializer.Deserialize<Skill>(MessagePackSerializer.Serialize(skill));
        Assert.Equal(skill.Id, copy.Id);

        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.ConfigureKestrel(kestrel =>
            kestrel.Listen(System.Net.IPAddress.Loopback, 0, port => port.Protocols = HttpProtocols.Http2));
        builder.Services.AddMagicOnion();
        await using var app = builder.Build();
        app.MapMagicOnionService([typeof(OneProgramService).Assembly]);
        await app.StartAsync();

        using var channel = GrpcChannel.ForAddress(app.Urls.Single());
        Assert.Equal(42, await MagicOnionClient.Create<IOneProgramService>(channel).AddOne(41));
    }
}
