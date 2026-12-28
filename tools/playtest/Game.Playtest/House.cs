using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;

namespace Game.Playtest;

/// <summary>
/// Who may talk to this server: this computer, and the house it stands in. It listens on no address that the internet knows, and hangs up on whoever comes from there all the same,
/// for example because a router passes a port on.
/// </summary>
public static class House
{
    /// <summary>Known to the test version of the app too: client/Assets/Game/Net/Logic/HouseServer.cs. HouseServerTests holds the two together.</summary>
    public const int Port = 28211;

    /// <summary>When another program has the usual one, the next ones are tried.</summary>
    public const int Tries = 10;

    /// <summary>Only the addresses that no router passes on to the internet (RFC 1918), as the app takes them: AppSettings.</summary>
    public static bool Is(IPAddress? address)
    {
        if (address == null) return false;
        if (address.IsIPv4MappedToIPv6) address = address.MapToIPv4();
        if (IPAddress.IsLoopback(address)) return true;
        if (address.AddressFamily != AddressFamily.InterNetwork) return false;
        var parts = address.GetAddressBytes();
        return parts[0] == 10 || (parts[0] == 172 && parts[1] is >= 16 and < 32) || (parts[0] == 192 && parts[1] == 168);
    }

    /// <summary>Of this computer, those of the house. The one with a way out comes first: that is the network of the phone, and not one that some program has made.</summary>
    public static IPAddress[] Addresses() => [.. NetworkInterface.GetAllNetworkInterfaces()
        .Where(card => card.OperationalStatus == OperationalStatus.Up && card.NetworkInterfaceType != NetworkInterfaceType.Loopback)
        .Select(card => card.GetIPProperties())
        .OrderByDescending(card => card.GatewayAddresses.Any(way => !way.Address.Equals(IPAddress.Any)))
        .SelectMany(card => card.UnicastAddresses).Select(one => one.Address)
        .Where(address => address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(address) && Is(address)).Distinct()];

    /// <returns>The first port that is free on all of them.</returns>
    public static int FindPort(IReadOnlyCollection<IPAddress> addresses, int first = Port)
    {
        for (var port = first; port < first + Tries; port++)
            if (addresses.All(address => IsFree(address, port))) return port;
        throw new PlainException($"Other programs use all the ports from {first} to {first + Tries - 1}. Restart the computer and try again.");
    }

    private static bool IsFree(IPAddress address, int port)
    {
        using var look = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp);
        // Windows would else share it with a program that allows that, and nobody knows then who gets a caller.
        if (OperatingSystem.IsWindows()) look.ExclusiveAddressUse = true;
        try
        {
            look.Bind(new IPEndPoint(address, port));
            look.Listen(1);
            return true;
        }
        catch (SocketException) { return false; }
    }
}
