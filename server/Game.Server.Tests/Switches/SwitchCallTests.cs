using System.Reflection;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Server.Battles;
using Game.Server.Box;
using Game.Server.Daily;
using Game.Server.Equipment;
using Game.Server.Growth;
using Game.Server.Hosting;
using Game.Server.Shops;
using Game.Server.Social;
using Game.Server.Switches;
using MagicOnion;

namespace Game.Server.Tests.Switches;

/// <summary>Every call that changes something says which switches close it, or why none does.</summary>
public sealed partial class SwitchCallTests
{
    /// <summary>
    /// On main before there was a place to say it: maintenance and their feature close them. New calls never come here: put
    /// [Switch] on the call. As in AccessCallTests, which asks something else: who may use a call, not whether it is on.
    /// </summary>
    private static readonly Dictionary<Type, string[]> Before = new()
    {
        [typeof(BoxService)] = ["ClaimMail", "LockUnit", "LockItem", "SaveTeam"],
        [typeof(DailyService)] = ["Open", "ClaimLogin", "ClaimMission", "ClaimAllMissions", "BuyEnergy"],
        [typeof(EquipmentService)] = ["Equip", "Enhance", "LimitBreakItem", "Craft"],
        [typeof(GrowthService)] = ["LevelUp", "Evolve", "Awaken", "Ascend", "LimitBreak", "Boost"],
        [typeof(FriendService)] = ["SayHere", "ChangeFriendCode", "AskFriend", "TakeBack", "AcceptFriend", "DeclineFriend", "Unfriend"],
    };

    [Fact]
    public void EveryChangeSaysWhatClosesIt() => Assert.Equal(
        Before.SelectMany(service => service.Value.Select(call => $"{service.Key.Name}.{call}")).Order(StringComparer.Ordinal),
        Changes(typeof(ServerApp).Assembly).Where(call => call.GetCustomAttribute<SwitchAttribute>() is null).Select(Name).Order(StringComparer.Ordinal));

    /// <summary>A stage, a shop or a banner in the request is one that can be switched off alone.</summary>
    [Fact]
    public void WhateverCanBeOffAloneIsNamed()
    {
        var all = Changes(typeof(ServerApp).Assembly).ToArray();
        Assert.Contains(all, call => Name(call) == "SummonService.Pull");
        Assert.Contains(all, call => Name(call) == "ShopsService.Buy");
        foreach (var call in all)
        {
            var (says, request) = (call.GetCustomAttribute<SwitchAttribute>(), Request(call)!);
            if (says?.StaysOpen is { } why)
            {
                Assert.True(why.Length > 20, $"{Name(call)} does not say why nothing may close it");
                Assert.True((says.Stage ?? says.Shop ?? says.Banner) == null, $"{Name(call)} stays open and is closed by something");
                continue;
            }
            foreach (var named in new[] { says?.Stage, says?.Shop, says?.Banner }.OfType<string>()) SwitchGate.Property(request, named);
            foreach (var (named, words) in new[] { (says?.Stage, new[] { "Stage", "StageId" }), (says?.Shop, ["Shop", "ShopId"]), (says?.Banner, ["Banner", "BannerId"]) })
                if (words.Select(request.GetProperty).FirstOrDefault(found => found?.PropertyType == typeof(string)) is { } property)
                    Assert.True(named == property.Name, $"{Name(call)} has {property.Name} in its request. Say so in its [Switch]");
        }
    }

    [Fact]
    public void WhatHasBegunCanAlwaysBeEnded() => Assert.Equal(
        ["ArenaService.FinishArena", "ArenaService.GiveUpArena", "BattleService.FinishBattle", "BattleService.GiveUpBattle", "DirectPullService.SayDirectPullSeen", "FriendService.Block", "FriendService.Unblock", "GuildService.LeaveGuild", "LinkEndingService.EndLogin", "LinkingService.BeginProof", "LinkingService.SignOutOthers", "MatchHub.Answer", "MatchHub.Leave",
            "NameReportService.ReportName", "PrivacyService.AnswerAge", "PrivacyService.DeleteAccount", "PrivacyService.ExportData", "PrivacyService.KeepAccount", "PrivacyService.SayCountry", "PrivacyService.SetSpendingLimit", "PurchasesService.CancelPurchase", "PurchasesService.DeliverPurchase", "PurchasesService.SayPurchaseWaits",
            "RoomHub.ChooseUnits", "RoomHub.Join", "RoomHub.Leave", "RoomHub.PlayAgain", "RoomHub.Remove", "RoomHub.Say", "RoomHub.SetReady", "RoomHub.Tap"],
        Changes(typeof(ServerApp).Assembly).Where(call => call.GetCustomAttribute<SwitchAttribute>()?.StaysOpen is not null).Select(Name).Order(StringComparer.Ordinal));

    /// <summary>A feature that the page cannot switch off is found here: the first word of its call names is missing in SwitchBoard.Features. Nothing closes a call of Privacy (the test above). The Weekly Raid has no call that changes something: rooms ask for its switch (AdminTests.TheWeeklyRaidAlone).</summary>
    [Fact]
    public void EveryFeatureHasASwitch() => Assert.Equal(
        SwitchBoard.Features.Keys.Append("Privacy").Order(StringComparer.Ordinal),
        Directory.EnumerateFiles(FeatureTests.ServerSource(), "*.cs", SearchOption.AllDirectories)
            .Where(file => !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Select(File.ReadAllText).Where(code => code.Contains(": PlayerServiceBase<", StringComparison.Ordinal) && code.Contains("ChangeAsync(", StringComparison.Ordinal))
            .SelectMany(code => CallName().Matches(code)).Select(name => name.Groups[1].Value)
            .Concat(Changes(typeof(ServerApp).Assembly).Select(call => call.GetCustomAttribute<SwitchAttribute>()?.Feature).OfType<string>()).Append(Game.Server.Rooms.RoomSwitch.WeeklyRaid).Distinct().Order(StringComparer.Ordinal));

    /// <summary>What looks like a call to friends for the store of requests has the switch of guilds.</summary>
    [Fact]
    public void GuildsHaveASwitchOfTheirOwn() => Assert.All(
        Changes(typeof(ServerApp).Assembly).Where(call => call.DeclaringType == typeof(GuildService)),
        call => Assert.True(call.GetCustomAttribute<SwitchAttribute>() is { StaysOpen: not null } or { Feature: "Guilds" }, Name(call)));

    /// <summary>The calls of the tests stand for a feature that forgot it.</summary>
    [Fact]
    public void AForgottenCallIsFound() =>
        Assert.Contains("TestService.AddRank", Changes(typeof(SwitchCallTests).Assembly).Where(call => call.GetCustomAttribute<SwitchAttribute>() is null).Select(Name));

    /// <summary>
    /// Calls that only look have a name with Get, also when they take the request of the real one (R51). A hub has no ChangeAsync:
    /// it asks by itself, as RoomSwitch does, and says at each method what closes it.
    /// </summary>
    private static IEnumerable<MethodInfo> Changes(Assembly assembly) =>
        from service in assembly.GetTypes()
        where service is { IsClass: true, IsAbstract: false }
        from face in service.GetInterfaces()
        where !face.IsGenericType && (face.IsAssignableTo(typeof(IServiceMarker)) || face.IsAssignableTo(typeof(IStreamingHubMarker))) && face != typeof(IServiceMarker) && face != typeof(IStreamingHubMarker)
        from call in service.GetInterfaceMap(face).TargetMethods
        where Request(call) is not null && !call.Name.StartsWith("Get", StringComparison.Ordinal) && (service.BaseType?.Name.StartsWith("PlayerServiceBase", StringComparison.Ordinal) == true || service.BaseType?.Name.StartsWith("StreamingHubBase", StringComparison.Ordinal) == true)
        select call;

    private static Type? Request(MethodInfo call) => call.GetParameters().Select(p => p.ParameterType).SingleOrDefault(type => type.IsAssignableTo(typeof(IChangeRequest)));

    private static string Name(MethodInfo call) => $"{call.DeclaringType!.Name}.{call.Name}";

    [GeneratedRegex("(?<!cref=)\"([A-Z][A-Za-z]+)\\.[A-Z][A-Za-z]+\"")]
    private static partial Regex CallName();
}
