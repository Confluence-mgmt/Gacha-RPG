using System.Reflection;
using Game.Contracts;
using Game.Server.Accounts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Players;
using Game.Server.Privacy;
using Game.Server.Summon;
using Game.Server.Wallet;
using MagicOnion;

namespace Game.Server.Tests.Privacy;

/// <summary>Every call of the server says which question it asks AccessTable, or why it needs none.</summary>
public sealed class AccessCallTests
{
    /// <summary>
    /// On main before there was a place to say it. New calls never come here: [Asks] on the call, or [AsksNobody] on its service.
    /// </summary>
    private static readonly Dictionary<Type, string[]> Before = new()
    {
        [typeof(AccountService)] = ["Login"],
        [typeof(PlayerService)] = ["GetState", "GetConfigVersion"],
        [typeof(WalletService)] = ["GetWallet"],
        [typeof(BoxService)] = ["GetBox", "GetMail", "ClaimMail", "LockUnit", "LockItem", "SaveTeam"],
        [typeof(BattleService)] = ["StartBattle", "GetOpenBattle", "FinishBattle", "GiveUpBattle"], // alone, for energy
        [typeof(DailyService)] = ["GetDaily", "Open", "ClaimLogin", "ClaimMission", "ClaimAllMissions", "BuyEnergy"], // energy for crystals: nothing random
        [typeof(GrowthService)] =
        [
            "GetGrowth", "LevelUp", "Evolve", "Awaken", "Ascend", "LimitBreak", "Boost",
            "GetLevelUpPreview", "GetEvolvePreview", "GetAwakenPreview", "GetAscendPreview", "GetLimitBreakPreview", "GetBoostPreview",
        ],
        [typeof(SummonService)] = ["GetBanners", "GetBanner", "Choose", "GetPulls"],
    };

    /// <summary>
    /// These should ask and do not yet. Pull has to call PlayerAccess.NeedPullAsync. It can do no harm as long as nobody can have
    /// a crystal that was paid for, which the second half of the test below holds.
    /// </summary>
    private static readonly string[] StillToDo = ["SummonService.Pull"];

    [Fact]
    public void EveryCallAsks()
    {
        Assert.Equal(StillToDo, Silent(typeof(ServerApp).Assembly).Except(Before.SelectMany(service => service.Value.Select(call => $"{service.Key.Name}.{call}"))));
        // Whoever makes the first paid crystal finds this red, and closes the gap first.
        Assert.Equal(["PlayerWallet.cs"], Directory.EnumerateFiles(FeatureTests.ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("GivePaidCrystalsAsync", StringComparison.Ordinal)).Select(Path.GetFileName));
    }

    /// <summary>The words alone are not enough: the folder of the service must name the feature in its code too.</summary>
    [Fact]
    public void WhoeverSaysThatItAsksHasTheQuestionInItsCode()
    {
        foreach (var call in typeof(ServerApp).Assembly.GetTypes().SelectMany(type => type.GetMethods()).Where(method => method.IsDefined(typeof(AsksAttribute))))
        {
            var folder = Path.Combine(FeatureTests.ServerSource(), call.DeclaringType!.Namespace!.Split('.')[^1]);
            var code = string.Concat(Directory.EnumerateFiles(folder, "*.cs").Select(File.ReadAllText).Select(text => string.Join('\n', text.Split('\n').Where(line => !line.Contains("[Asks(", StringComparison.Ordinal)))));
            Assert.All(call.GetCustomAttribute<AsksAttribute>()!.Features, feature => Assert.True(
                code.Contains($"Feature.{feature}", StringComparison.Ordinal) || (feature == Feature.PaidPull && code.Contains("NeedPullAsync(", StringComparison.Ordinal)),
                $"{call.DeclaringType.Name}.{call.Name} says that it asks for {feature}, and nothing in {folder} does"));
        }
    }

    /// <summary>The calls of the tests stand for a feature that forgot one.</summary>
    [Fact]
    public void AForgottenCallIsFound()
    {
        var silent = Silent(typeof(AccessCallTests).Assembly).ToArray();
        Assert.Contains("TestService.AddRank", silent);
        Assert.Contains("TestHub.Echo", silent); // a live connection too
        Assert.Contains("HalfService.Forgotten", silent);
        Assert.DoesNotContain("HalfService.Said", silent);
        Assert.DoesNotContain("TestPrivacyService.Use", silent);
        Assert.Contains("HalfService.Gone: there is no such call", silent);
    }

    private static IEnumerable<string> Silent(Assembly assembly)
    {
        foreach (var service in assembly.GetTypes().Where(type => type is { IsClass: true, IsAbstract: false }).OrderBy(type => type.Name, StringComparer.Ordinal))
        {
            var calls = service.GetInterfaces().Where(face => !face.IsGenericType && face.GetInterfaces().Any(IsOfMagicOnion))
                .SelectMany(face => service.GetInterfaceMap(face).TargetMethods).DistinctBy(method => method.Name).ToArray();
            var open = service.GetCustomAttributes<AsksNobodyAttribute>().SelectMany(says => says.Calls).ToArray();
            foreach (var call in calls.Where(call => !open.Contains(call.Name) && call.GetCustomAttribute<AsksAttribute>() is not { Features.Count: > 0 })) yield return $"{service.Name}.{call.Name}";
            foreach (var name in open.Except(calls.Select(call => call.Name))) yield return $"{service.Name}.{name}: there is no such call";
        }

        static bool IsOfMagicOnion(Type face) => face.IsGenericType && (face.GetGenericTypeDefinition() == typeof(IService<>) || face.GetGenericTypeDefinition() == typeof(IStreamingHub<,>));
    }

    private interface IHalfService : IService<IHalfService>
    {
        UnaryResult<int> Said();

        UnaryResult<int> Forgotten();
    }

    [AsksNobody("a sample", nameof(Said), "Gone")]
    private sealed class HalfService : IHalfService
    {
        public UnaryResult<int> Said() => UnaryResult.FromResult(1);

        public UnaryResult<int> Forgotten() => UnaryResult.FromResult(1);

        IHalfService IService<IHalfService>.WithOptions(Grpc.Core.CallOptions option) => this;

        IHalfService IService<IHalfService>.WithHeaders(Grpc.Core.Metadata headers) => this;

        IHalfService IService<IHalfService>.WithDeadline(DateTime deadline) => this;

        IHalfService IService<IHalfService>.WithCancellationToken(CancellationToken cancellationToken) => this;

        IHalfService IService<IHalfService>.WithHost(string host) => this;
    }
}
