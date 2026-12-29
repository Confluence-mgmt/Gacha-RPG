using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text.RegularExpressions;
using Game.Server.Daily;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Ranks;
using Microsoft.AspNetCore.Connections;
using Microsoft.Extensions.DependencyInjection;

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

    /// <summary>A router that passes the port on, for example: the line is cut before a word is read. On the real thing: try_on_windows.py.</summary>
    [Theory]
    [InlineData("192.168.1.20", true)]
    [InlineData("8.8.8.8", false)]
    [InlineData(null, false)]
    public async Task CallersFromElsewhereAreHungUpOn(string? caller, bool isServed)
    {
        var served = false;
        var lines = new ConnectionBuilder(new ServiceCollection().BuildServiceProvider());
        PlaytestServer.OnlyTheHouse(lines);
        lines.Run(_ =>
        {
            served = true;
            return Task.CompletedTask;
        });
        await using var line = new Line { RemoteEndPoint = caller == null ? null : new IPEndPoint(IPAddress.Parse(caller), 50_000) };
        await lines.Build()(line);
        Assert.Equal((isServed, !isServed), (served, line.IsCut));
    }

    private sealed class Line : DefaultConnectionContext
    {
        public bool IsCut { get; private set; }

        public override void Abort(ConnectionAbortedException why) => IsCut = true;
    }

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

    /// <summary>The app has both written down on its own side, because it cannot see this program.</summary>
    [Fact]
    public void TheAppKnowsTheSame()
    {
        var app = File.ReadAllText(Path.Combine(PlaytestTests.Repo(), "client/Assets/Game/Net/Logic/HouseServer.cs"));
        Assert.Contains($"public const int Port = {House.Port};", app, StringComparison.Ordinal);
        Assert.Contains($"public const string Header = \"{PlaytestServer.CommitHeader}\";", app, StringComparison.Ordinal);
    }

    /// <summary>Postgres on Windows refuses a connection that asks for more than 0 here, and only there. A real server goes on asking for it.</summary>
    [Fact]
    public void WindowsIsNotAskedForWhatItCannotDo()
    {
        const string Asks = "client_connection_check_interval=";
        static string Options(string database)
        {
            using var source = Game.Server.Data.Database.Open(database);
            return new Npgsql.NpgsqlConnectionStringBuilder(source.ConnectionString).Options!;
        }
        Assert.Contains(Asks + "1s", Options("Host=somewhere;Username=game"), StringComparison.Ordinal);
        var ours = Options($"Host=somewhere;Username=game;Options=-c {Asks}0");
        Assert.Equal(["0"], ours.Split(Asks).Skip(1).Select(rest => rest.Split(' ')[0]));
        Assert.All(new[] { "lock_timeout=5s", "statement_timeout=10s", "idle_in_transaction_session_timeout=10s", "default_transaction_read_only=on" }, limit => Assert.Contains(limit, ours, StringComparison.Ordinal));
        Assert.Contains($"Options = \"-c {Asks}0\"", File.ReadAllText(Path.Combine(PlaytestTests.Repo(), "tools/playtest/Game.Playtest/Postgres.cs")), StringComparison.Ordinal);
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

    private static readonly Regex WritesARank = new(@"\b(UPDATE\s+players\b[^;]*\bSET\b[^;]*\brank\s*=|INSERT\s+INTO\s+players\s*\([^)]*\brank\b|(INTO|UPDATE)\s+rank_xp\b)", RegexOptions.IgnoreCase);

    /// <summary>
    /// A rank comes from a won fight or a won room, and from nothing else that anybody could call. Whoever adds a way in the real server sees it here, whichever way that is: a constructor,
    /// a parameter, a lookup in the middle of a method, another method of the same class, or a line of SQL.
    /// </summary>
    [Fact]
    public void TheRealServerGivesARankForWinsOnly()
    {
        var real = typeof(ServerApp).Assembly.GetTypes();
        var (ranks, store, energy) = (Real("Ranks.PlayerRanks"), Real("Ranks.RankStore"), Real("Daily.PlayerEnergy"));
        Assert.Equal(["BattleService.FinishBattle", "RoomEnder.PayAsync"], WhoUses.Calls(real, typeof(IPlayerRanks), nameof(IPlayerRanks.EarnAsync)));
        Assert.Equal(["BattleService", "PlayerRanks", "RanksFeature", "RoomEnder"], Classes(WhoUses.Types(real, typeof(IPlayerRanks), ranks)));
        // The steps behind it, which would give one without any XP.
        Assert.Equal(["PlayerRanks.EarnAsync"], WhoUses.Calls(real, store, "SaveAsync"));
        Assert.Equal(["PlayerRanks.EarnAsync"], WhoUses.Calls(real, typeof(IPlayerEnergy), nameof(IPlayerEnergy.RankUpAsync)));
        Assert.Equal([], WhoUses.Calls(real, energy, nameof(IPlayerEnergy.RankUpAsync)));
        Assert.Equal(["PlayerEnergy.RankUpAsync"], WhoUses.Calls(real, typeof(DailyStore), nameof(DailyStore.SaveRankAsync)));
        Assert.Equal(["DailyStore.SaveRankAsync", "RankStore.SaveAsync"], WhoUses.Texts(real, WritesARank));
    }

    /// <summary>The test above would see each of these. None of them is ever run.</summary>
    [Fact]
    public void AThirdWayToARankWouldBeSeen()
    {
        var sly = typeof(Sly).Assembly.GetTypes().Where(type => type.FullName!.StartsWith(typeof(Sly).FullName!, StringComparison.Ordinal)).ToArray();
        Assert.Equal(["Sly.Lambda", "Sly.Lookup", "Sly.Parameter"], WhoUses.Calls(sly, typeof(IPlayerRanks), nameof(IPlayerRanks.EarnAsync)));
        Assert.Equal(["Sly.Lambda", "Sly.Lookup", "Sly.OnlyLooks", "Sly.Parameter"], WhoUses.Types(sly, typeof(IPlayerRanks)));
        Assert.Equal(["Sly.Sql"], WhoUses.Texts(sly, WritesARank));
    }

    /// <summary>They are internal, and the real server does not open them for a test.</summary>
    private static Type Real(string name) => typeof(ServerApp).Assembly.GetType("Game.Server." + name, throwOnError: true)!;

    private static string[] Classes(string[] methods) => [.. methods.Select(name => name.Split('.')[0]).Distinct()];

    private static class Sly
    {
        public static async Task Lookup(IServiceProvider services, Change change) => await services.GetRequiredService<IPlayerRanks>().EarnAsync(change, 1);

        public static Task Parameter(IPlayerRanks ranks, Change change) => ranks.EarnAsync(change, 1);

        public static Func<Change, Task> Lambda(IServiceProvider services) => async change => await ((IPlayerRanks)services.GetService(typeof(IPlayerRanks))!).EarnAsync(change, 1);

        public static object? OnlyLooks(IServiceProvider services) => services.GetService(typeof(IPlayerRanks));

        public static string Sql() => "UPDATE players SET name = 'x', rank = 20 WHERE id = @me";
    }

    /// <summary>The gifts have one door, the pipe of Door.cs, which is on this computer and for the same user only. This program adds nothing that the network could ask for.</summary>
    [Fact]
    public void NobodyCanAskForGiftsOverTheNetwork()
    {
        var ours = typeof(Clicks).Assembly.GetTypes();
        Assert.DoesNotContain(ours, type => type.IsAssignableTo(typeof(MagicOnion.IServiceMarker)));
        Assert.DoesNotContain(ours, type => type.IsAssignableTo(typeof(Microsoft.AspNetCore.Mvc.RazorPages.PageModel)) || type.IsAssignableTo(typeof(Microsoft.AspNetCore.Mvc.ControllerBase)));
        var program = Path.Combine(PlaytestTests.Repo(), "tools/playtest/Game.Playtest");
        Assert.DoesNotContain(Directory.GetFiles(program, "*.cs"), file => Regex.IsMatch(File.ReadAllText(file), @"\.Map(Get|Post|Put|Delete|Patch|Methods|Fallback|Group|Hub|RazorPages|Controllers|GrpcService|MagicOnionService)?[<(]"));
    }

    [Fact]
    public void KnowsItsCommit() => Assert.Matches("^[0-9a-f]{40}$", PlaytestServer.Commit);
}
