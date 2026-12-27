using System.Text.Json;
using Game.Config;
using Game.Server.Arena;
using Game.Server.Daily;
using Game.Server.Matching;
using Game.Server.Privacy;
using Game.Server.Rooms;
using Game.Server.Social;
using Game.Server.Tests.Matching;
using Newtonsoft.Json.Linq;
using AgeBand = Game.Server.Privacy.AgeBand;
using Feature = Game.Server.Privacy.Feature;
using ItemAmount = Game.Server.Social.ItemAmount;

namespace Game.Server.Tests.Configs;

/// <summary>Friends, guilds, rooms and privacy: every key goes where it belongs. Each has a value of its own here, so that two swapped wires show.</summary>
public sealed class ModesAreReadTests
{
    [Fact]
    public void SocialNumbers()
    {
        var stages = ConfigLoader.Parse(TestConfig.Shipped, "stages");
        foreach (var row in stages["rules"]!["unlocks"]!)
        {
            if ((string?)row["feature"] == "guilds") row["rank"] = 88;
            if ((string?)row["feature"] == "friends") row["stage"] = "s2_4";
        }
        var regions = ConfigLoader.Parse(TestConfig.Shipped, "regions");
        (regions["ages"]!["youngTeenFrom"], regions["ages"]!["adultFrom"]) = (14, 19);
        var config = ConfigLoader.Load(TestConfig.Shipped.With("stages", stages.ToString()).With("regions", regions.ToString()).With("social", """
            {
              "friends": { "mostFriends": 11, "mostSent": 12, "mostWaiting": 13, "requestDays": 14, "mostBlocked": 15, "firstBattle": { "kind": "material", "id": "m", "count": 16 }, "firstBattlesMost": 17,
                "onlineMinutes": 18, "metHours": 19, "mostMet": 20 },
              "guilds": { "mostMembers": 21, "mostOfficers": 22, "leaderGoneDays": 23, "leastDaysToLead": 24, "mostInvites": 25, "mostInvitesWaiting": 26, "mostRequests": 27, "mostRequestsSent": 28,
                "requestDays": 29, "leaveWaitHours": 30, "mostRemovedPerDay": 31, "removedDays": 32, "goalOwnWins": 33,
                "goalSteps": [{ "wins": 34, "gives": [{ "kind": "currency", "id": "a", "count": 35 }, { "kind": "currency", "id": "b", "count": 36 }] }, { "wins": 37, "gives": [{ "kind": "currency", "id": "c", "count": 38 }] }],
                "reportsPerDay": 39, "editWaitDays": 40, "mostFound": 41 },
              "names": { "minLetters": 42, "maxLetters": 43, "maxBytes": 44, "marks": "-" },
              "texts": { "minLetters": 45, "maxLetters": 46, "maxBytes": 47, "marks": "+" },
              "badWords": [{ "word": "xa", "wholeOnly": true }, { "word": "xb", "wholeOnly": false }],
              "allowedWords": ["xc"]
            }
            """));
        var friends = FriendTerms.From(config);
        Same(new
        {
            Gates = new GateRules(14, "s2_4", 88),
            Friends = new FriendRules { MostFriends = 11, MostSent = 12, MostWaiting = 13, RequestDays = 14, MostBlocked = 15 },
            FirstBattle = new FirstBattleRules(new("m", 16), 17),
            Ages = new AgeLimits { YoungTeenFrom = 14, OldTeenFrom = 16, AdultFrom = 19, Oldest = 120 },
            OnlineMinutes = 18,
            MetHours = 19,
            MostMet = 20,
        }, new { friends.Gates, friends.Friends, friends.FirstBattle, friends.Ages, friends.OnlineMinutes, friends.MetHours, friends.MostMet });
        BadWord[] bad = [new("xa", true), new("xb", false)];
        Same(new GuildTerms
        {
            Guild = new()
            {
                MostMembers = 21,
                MostOfficers = 22,
                LeaderGoneDays = 23,
                LeastDaysToLead = 24,
                MostInvites = 25,
                MostInvitesWaiting = 26,
                MostRequests = 27,
                MostRequestsSent = 28,
                RequestDays = 29,
                LeaveWaitHours = 30,
                MostRemovedPerDay = 31,
                RemovedDays = 32,
                GoalOwnWins = 33,
                GoalSteps = [new(34, [new("a", 35), new ItemAmount("b", 36)]), new(37, [new("c", 38)])],
            },
            Names = new(42, 43, 44, "-", bad, ["xc"]),
            Texts = new(45, 46, 47, "+", bad, ["xc"]),
            Reports = new(39, 40),
            MostFound = 41,
        }, GuildTerms.From(config));
    }

    [Fact]
    public void RoomNumbers()
    {
        var combat = ConfigLoader.Parse(TestConfig.Shipped, "combat");
        combat["rules"]!["battle"]!["unitsPerParty"] = 10;
        var config = ConfigLoader.Load(TestConfig.Shipped.With("combat", combat.ToString()).With("rooms", """
            { "rules": { "countdownMs": 11, "holdSeatMs": 12, "idleMs": 13, "leavesPerRoom": 14, "autoAfterMs": 15, "mostLagMs": 16, "inputsPerSecond": 17, "inputsAtOnce": 18, "phrases": 19,
              "phraseEveryMs": 20, "idleWinsInFull": 21, "idleShareBp": 22, "artsChainMs": 23, "artsChainStepBp": 24, "artsChainMostBp": 25 } }
            """));
        Same(new RoomTerms
        {
            Rules = new()
            {
                Units = 10,
                CountdownMs = 11,
                HoldSeatMs = 12,
                IdleMs = 13,
                LeavesPerRoom = 14,
                AutoAfterMs = 15,
                MostLagMs = 16,
                InputsPerSecond = 17,
                InputsAtOnce = 18,
                Phrases = 19,
                PhraseEveryMs = 20,
                IdleWinsInFull = 21,
                IdleShareBp = 22,
            },
            ArtsChainMs = 23,
            ArtsChainStepBp = 24,
            ArtsChainMostBp = 25,
        }, RoomTerms.From(config));
    }

    [Fact]
    public void PrivacyNumbers()
    {
        var root = ConfigLoader.Parse(TestConfig.Shipped, "regions");
        root["privacy"] = JObject.Parse("""
            { "access": [{ "feature": "guild", "from": "adult" }, { "feature": "purchase", "from": "old_teen" }, { "feature": "linking", "from": "young_teen", "closed": "a test" }],
              "countryCountsDays": 11, "raiseWaitDays": 12, "deletionWaitDays": 13, "paymentWaitDays": 14, "exportEveryHours": 15, "deviceRemembersDays": 16, "linkWayBackDays": 17 }
            """);
        root["regions"] = JArray.Parse("""[{ "id": "de", "paidRandomItems": true }, { "id": "be", "paidRandomItems": false }]""");
        var config = ConfigLoader.Load(TestConfig.Shipped.With("regions", root.ToString()));
        var terms = PrivacyTerms.From(config, DailyRules.From(config));
        Assert.Equal([new(Feature.Guild, AgeBand.Adult), new(Feature.Purchase, AgeBand.OldTeen)], terms.Rows); // the closed one is not there
        Assert.Equal([new("be", false), new("de", true)], terms.Countries);
        Assert.Equal((11.0, 12.0, 13.0, 14.0, 15.0, 16.0, 17.0),
            (terms.CountryCounts!.Value.TotalDays, terms.RaiseWait!.Value.TotalDays, terms.DeletionWait!.Value.TotalDays, terms.PaymentWait!.Value.TotalDays, terms.ExportEvery!.Value.TotalHours, terms.DeviceRemembers!.Value.TotalDays, terms.LinkWayBack!.Value.TotalDays));
        // Friends ask the same table.
        Assert.False(FriendTerms.From(config).Access.Ask(Feature.Guild, new(new(AgeBand.OldTeen), RegionState.None, DeletionState.None), DateTimeOffset.UnixEpoch).OwnSideIsOpen);
        Assert.True(FriendTerms.From(config).Access.Ask(Feature.Guild, new(new(AgeBand.Adult), RegionState.None, DeletionState.None), DateTimeOffset.UnixEpoch).OwnSideIsOpen);
        Assert.Equal(AccessRefusal.Closed, FriendTerms.From(config).Access.Ask(Feature.Friends, new(new(AgeBand.Adult), RegionState.None, DeletionState.None), DateTimeOffset.UnixEpoch).Refused);
    }

    /// <summary>What the server can ask for and what the config can open are the same.</summary>
    [Fact]
    public void TheConfigAndTheServerKnowTheSameFeatures()
    {
        Assert.Equal(Enum.GetNames<Feature>().Except([nameof(Feature.Unnamed), nameof(Feature.FreePull)]).Order(), Enum.GetNames<GatedFeature>().Order());
        Assert.Equal(Enum.GetNames<AgeBand>().Except([nameof(AgeBand.Child)]).Order(), Enum.GetNames<YoungestBand>().Order());
    }

    /// <summary>Of the shipped config only what costs money is closed, and it says so at the start.</summary>
    [Fact]
    public void WhatStaysClosed()
    {
        var config = ConfigLoader.Load(TestConfig.Shipped);
        Assert.Equal(["the youngest band of purchase, paidpull: closed for everybody", "the rows of regions.json: nothing random can be bought in any country"], PrivacyTerms.From(config, DailyRules.From(config)).Missing());
    }

    [Fact]
    public void AVersionFromBeforeTheFilesSaysSo()
    {
        var old = ConfigLoader.Load(TestConfig.Shipped.With("social", null).With("rooms", null));
        Assert.Contains("social.json", Assert.Throws<InvalidOperationException>(() => FriendTerms.From(old)).Message);
        Assert.Contains("social.json", Assert.Throws<InvalidOperationException>(() => GuildTerms.From(old)).Message);
        Assert.Contains("rooms.json", Assert.Throws<InvalidOperationException>(() => RoomTerms.From(old)).Message);
        old = ConfigLoader.Load(TestConfig.Shipped.With("social", null).With("matching", null).With("arena", """{ "arena": [] }"""));
        Assert.Equal(["matching.json: all of its numbers", "arena.json: what a stat adds to the power of a unit", "social.json: how many players somebody can block"], MatchTerms.From(old).Missing);
        Assert.Null(MatchTerms.From(old).Terms);
    }

    /// <summary>Every number of matching.json goes where it belongs, and what stands in other files is taken from there.</summary>
    [Fact]
    public void TheLineForStrangers()
    {
        var plan = MatchTerms.From(ConfigLoader.Load(TestConfig.Shipped));
        Assert.Empty(plan.Missing);
        Same(MatchSamples.Rules, plan.Terms!.Rules);
        Assert.Equal(["eu"], plan.Terms.Regions);
        Assert.Equal((new PowerRules(10_000, 20_000, 10_000), 10_000), (plan.Terms.Power, plan.Terms.GatherMs));

        var (combat, arena, social) = (ConfigLoader.Parse(TestConfig.Shipped, "combat"), ConfigLoader.Parse(TestConfig.Shipped, "arena"), ConfigLoader.Parse(TestConfig.Shipped, "social"));
        combat["rules"]!["battle"]!["unitsPerParty"] = 3;
        (arena["rules"]!["power"]!["hpBp"], arena["rules"]!["power"]!["atkBp"], arena["rules"]!["power"]!["defBp"]) = (1, 2, 3);
        social["friends"]!["mostBlocked"] = 3;
        plan = MatchTerms.From(ConfigLoader.Load(TestConfig.Shipped.With("combat", combat.ToString()).With("arena", arena.ToString()).With("social", social.ToString()).With("matching", """
            {
              "steps": [{ "afterMs": 0, "powerBp": 0, "delayMs": 0 }, { "afterMs": 700, "powerBp": 4000, "delayMs": 7 }], "regions": ["b", "a"], "offerAfterMs": 900, "borrowPowerBp": 400,
              "recentMs": 60000, "freeLeaves": 1, "freeLosses": 2, "leaveWindowMs": 5000, "pauseMs": 2000, "gatherMs": 1234
            }
            """)));
        Same(MatchSamples.OddRules, plan.Terms!.Rules);
        Assert.Equal(["b", "a"], plan.Terms.Regions);
        Assert.Equal((new PowerRules(1, 2, 3), 1_234), (plan.Terms.Power, plan.Terms.GatherMs));
    }

    private static void Same<T>(T wanted, T made) => Assert.Equal(JsonSerializer.Serialize(wanted), JsonSerializer.Serialize(made));
}
