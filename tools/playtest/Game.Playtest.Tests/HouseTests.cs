using System.Net;
using System.Net.Sockets;
using System.Reflection;
using Game.Server.Hosting;

namespace Game.Playtest.Tests;

/// <summary>Who gets in, and what is nowhere in the real server.</summary>
public sealed class HouseTests
{
    [Theory]
    [InlineData("127.0.0.1", true)]
    [InlineData("::1", true)]
    [InlineData("::ffff:192.168.1.20", true)]
    [InlineData("10.0.2.2", true)]
    [InlineData("172.16.0.1", true)]
    [InlineData("172.31.255.255", true)]
    [InlineData("172.32.0.1", false)]
    [InlineData("172.15.0.1", false)]
    [InlineData("192.168.1.20", true)]
    [InlineData("192.169.1.20", false)]
    [InlineData("100.64.0.1", false)]
    [InlineData("8.8.8.8", false)]
    [InlineData("::ffff:8.8.8.8", false)]
    [InlineData("2001:db8::1", false)]
    [InlineData("0.0.0.0", false)]
    public void OnlyTheHouse(string address, bool isIn) => Assert.Equal(isIn, House.Is(IPAddress.Parse(address)));

    /// <summary>So nothing listens on 0.0.0.0, nor on an address that the internet knows.</summary>
    [Fact]
    public void ListensInTheHouseOnly() => Assert.All(House.Addresses(), address => Assert.True(House.Is(address) && !IPAddress.IsLoopback(address)));

    [Fact]
    public void ATakenPortIsPassedOver()
    {
        using var other = new TcpListener(IPAddress.Loopback, 0);
        other.Start();
        var taken = ((IPEndPoint)other.LocalEndpoint).Port;
        Assert.InRange(House.FindPort([IPAddress.Loopback], taken), taken + 1, taken + House.Tries - 1);
    }

    [Fact]
    public void AMissingPartOfWindowsHasAName()
    {
        Assert.Empty(Postgres.MissingFiles(_ => true));
        Assert.Equal(["msvcp140.dll"], Postgres.MissingFiles(name => name == "vcruntime140.dll"));
    }

    /// <summary>No gift, no "start over" and no door for them: the real server is Game.Server alone, and it knows nothing of the playtest but the name that may look inside.</summary>
    [Fact]
    public void TheRealServerHasNoneOfIt()
    {
        var real = typeof(ServerApp).Assembly;
        Assert.DoesNotContain(real.GetReferencedAssemblies(), other => other.Name!.Contains("Playtest", StringComparison.Ordinal));
        Assert.DoesNotContain(real.GetTypes(), type => type.FullName!.Contains("Playtest", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(typeof(Clicks).Assembly.GetTypes(), type => type.IsAssignableTo(typeof(IFeature))); // nor would it find any by itself
        Assert.Equal("Game.Playtest", typeof(Clicks).Assembly.GetName().Name);
        Assert.NotEmpty(real.GetCustomAttributes<System.Runtime.CompilerServices.InternalsVisibleToAttribute>());
    }

    [Fact]
    public void KnowsItsCommit() => Assert.Matches("^[0-9a-f]{40}$", PlaytestServer.Commit);
}
