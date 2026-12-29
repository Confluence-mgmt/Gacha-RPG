using System.Text.RegularExpressions;

namespace Game.Client.RealServer;

public sealed partial class WiringTests
{
    /// <summary>What a feature hangs into the menus of the real app hangs in the phone of the robot too, or it would never see it.</summary>
    [Fact]
    public void ThePhoneHasEveryPlace()
    {
        var phone = File.ReadAllText(Path.Combine(World.Repo, "client/Dotnet/RealServer/Phone.cs"));
        var brought = Directory.GetFiles(Path.Combine(World.Repo, "client/Assets/Game"), "*Feature.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains("/Tests/")).SelectMany(file => Brings().Matches(File.ReadAllText(file))).Select(match => match.Groups[1].Value).Distinct().ToArray();
        Assert.InRange(brought.Length, 15, 60);
        Assert.DoesNotContain(brought, place => !phone.Contains(place + "("));
    }

    [GeneratedRegex(@"(?:MenuPlaces\.Add\(|in )(\w+\.(?:All|Places|Place|Raid|Shop|Arena))\(")]
    private static partial Regex Brings();
}
