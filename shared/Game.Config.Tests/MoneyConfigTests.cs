using System.Globalization;
using System.Text.RegularExpressions;
using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>money.json: what stands in it is what the spec says, and a mistake in it never reaches a player.</summary>
public class MoneyConfigTests
{
    private static GameConfig Shipped { get; } = ConfigLoader.Load(Sample.Shipped);

    private static IReadOnlyList<MoneyOffer> Offers { get; } = [.. Shipped.Tables.MoneyOfferTable.All];

    private static readonly string Spec = ReadSpec();

    private static List<ConfigProblem> Check(ConfigFiles files) => [.. new ConfigValidator().Check(files)];

    private static string ReadSpec()
    {
        var all = File.ReadAllText(Path.Combine(Sample.Root, "docs", "GACHA_RPG_SPEC.md"));
        var from = all.IndexOf("### 11.4", StringComparison.Ordinal);
        return all[from..all.IndexOf("\n### ", from + 1, StringComparison.Ordinal)];
    }

    private static int Cents(string dollars) => (int)(decimal.Parse(dollars, CultureInfo.InvariantCulture) * 100);

    private static MoneyOffer The(OfferKind kind) => Assert.Single(Offers, o => o.Kind == kind && o.Closed == null);

    /// <summary>The numbers are read out of the spec, so nobody can bend them to fit the file.</summary>
    [Fact]
    public void TheListIsTheSpec()
    {
        var packs = Regex.Matches(Spec, @"^\| \$([\d.]+) \| (\d+) \|", RegexOptions.Multiline).Select(m => (Cents(m.Groups[1].Value), int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture))).ToList();
        Assert.Equal(6, packs.Count);
        var ours = Offers.Where(o => o.Kind == OfferKind.CrystalPack && o.Closed == null).OrderBy(o => o.UsCents).ToList();
        Assert.Equal(packs, ours.Select(o => (o.UsCents, Assert.Single(o.Gives).Count)));
        Assert.All(ours, o => Assert.Equal((true, "crystals"), (o.FirstDouble, o.Gives[0].Id)));
        Assert.Contains("First purchase of each size gives double", Spec, StringComparison.Ordinal);

        var direct = Regex.Match(Spec, @"one pull for \$([\d.]+), 10\+1 for \$([\d.]+), on every banner");
        Assert.Equal(new[] { (1, 5, Cents(direct.Groups[1].Value)), (11, 50, Cents(direct.Groups[2].Value)) },
            Offers.Where(o => o.Kind == OfferKind.DirectPull && o.Closed == null).OrderBy(o => o.Pull!.Count).Select(o => (o.Pull!.Count, o.Pull.WorthCrystals, o.UsCents)));

        var card = Regex.Match(Spec, @"Monthly Card, \$([\d.]+):\*\* (\d+) crystals now and (\d+) a day for (\d+) days");
        var its = The(OfferKind.MonthlyCard);
        Assert.Equal((card.Groups[1].Value, card.Groups[2].Value, card.Groups[3].Value, card.Groups[4].Value),
            ((its.UsCents / 100m).ToString(CultureInfo.InvariantCulture), $"{Assert.Single(its.Gives).Count}", $"{its.Daily!.Crystals}", $"{its.Daily.Days}"));

        var starter = Regex.Match(Spec, @"Starter Pack, \$([\d.]+), once:\*\* (\d+) crystals, a 5★ choice ticket, materials");
        its = The(OfferKind.StarterPack);
        Assert.Equal((Cents(starter.Groups[1].Value), starter.Groups[2].Value), (its.UsCents, $"{its.Gives.Single(g => g.Id == "crystals").Count}"));
        Assert.Contains(its.Gives, g => g.Kind == RewardKind.Material);
        Assert.NotEmpty(its.ChoiceOf);
        Assert.All(its.ChoiceOf, id => Assert.Equal(5, Shipped.Tables.UnitTable.FindById(id).Stars));

        Assert.All(Offers, o => Assert.Equal(o.Kind == OfferKind.DirectPull, o.Random));
    }

    [Fact]
    public void IdsAreUnique()
    {
        Assert.All(Offers, o => Assert.All(new[] { o.Id, o.Apple, o.Google }, id => Assert.Matches("^[a-z][a-z0-9_]*$", id)));
        Assert.All(Offers, o => Assert.True(o.UsCents > 0));
        foreach (var ids in new[] { Offers.Select(o => o.Id), Offers.Select(o => o.Apple), Offers.Select(o => o.Google) })
            Assert.Equal(Offers.Count, ids.Distinct(StringComparer.Ordinal).Count());

        foreach (var store in new[] { "apple", "google" })
        {
            // Also when the other one is closed: a purchase of it can still arrive.
            var twice = Sample.Change(Sample.Shipped, "money", r => { Of(r, "crystals_5")[store] = "crystals_13"; Of(r, "crystals_13")["closed"] = "a test"; });
            Assert.Contains(Check(twice), p => p is { File: "money", Id: "crystals_5" } && p.Reason.Contains("also the product of crystals_13", StringComparison.Ordinal));
        }
    }

    /// <summary>
    /// Every offer that was ever on main: "id | product at Apple | product at Google | what it is". A purchase can arrive months later, so
    /// NEVER change or take out a line here. To give something else: "closed" at the old offer, a new one with new ids, and a new line.
    /// The price is not part of it: it may change, in the stores too.
    /// </summary>
    private static readonly string[] EverOnMain =
    [
        "crystals_5 | crystals_5 | crystals_5 | CrystalPack: 5 crystals, first double",
        "crystals_13 | crystals_13 | crystals_13 | CrystalPack: 13 crystals, first double",
        "crystals_27 | crystals_27 | crystals_27 | CrystalPack: 27 crystals, first double",
        "crystals_56 | crystals_56 | crystals_56 | CrystalPack: 56 crystals, first double",
        "crystals_145 | crystals_145 | crystals_145 | CrystalPack: 145 crystals, first double",
        "crystals_300 | crystals_300 | crystals_300 | CrystalPack: 300 crystals, first double",
        "pull_1 | pull_1 | pull_1 | DirectPull: 1 pulls worth 5, random",
        "pull_11 | pull_11 | pull_11 | DirectPull: 11 pulls worth 50, random",
        "monthly_card | monthly_card | monthly_card | MonthlyCard: 10 crystals, 2 a day for 30",
        "starter_pack | starter_pack | starter_pack | StarterPack: 30 crystals, 10 xp_big, 20 enhance_small, one of u04 u05 u07 u08 u10 u14 u15",
    ];

    private static string Meaning(MoneyOffer o)
    {
        var parts = o.Gives.Select(g => $"{g.Count} {g.Id}").ToList();
        if (o.Pull != null) parts.Add($"{o.Pull.Count} pulls worth {o.Pull.WorthCrystals}");
        if (o.Daily != null) parts.Add($"{o.Daily.Crystals} a day for {o.Daily.Days}");
        if (o.ChoiceOf.Count > 0) parts.Add("one of " + string.Join(' ', o.ChoiceOf));
        if (o.FirstDouble) parts.Add("first double");
        if (o.Random) parts.Add("random");
        return $"{o.Id} | {o.Apple} | {o.Google} | {o.Kind}: {string.Join(", ", parts)}";
    }

    [Fact]
    public void OldProductsStay()
    {
        var now = Offers.Select(Meaning).ToHashSet(StringComparer.Ordinal);
        // Changed or gone.
        Assert.Empty(EverOnMain.Except(now));
        // New ones get their line here, else nothing would hold them.
        Assert.Empty(now.Except(EverOnMain));
        // One that is closed is still there for a purchase that arrives late.
        var closed = ConfigLoader.Load(Sample.Change(Sample.Shipped, "money", r => Of(r, "starter_pack")["closed"] = "a test"));
        Assert.True(closed.Tables.MoneyOfferTable.TryFindById("starter_pack", out var old) && Meaning(old) == EverOnMain[^1]);
        Assert.Empty(Check(Sample.Change(Sample.Shipped, "money", r => Of(r, "starter_pack")["closed"] = "a test")));
    }

    private sealed record Case(string Id, string Reason, Action<JObject> Change, string File = "money");

    private static JObject Of(JObject root, string id) => (JObject)root["offers"]!.Single(row => (string?)row["id"] == id);

    private static Case Offer(string id, string reason, Action<JObject> change) => new(id, reason, r => change(Of(r, id)));

    private static Case Rule(string key, int value, string reason) => new("-", reason, r => r["rules"]![key] = value);

    private static JObject Good(string id, string kind = "currency") => new() { ["kind"] = kind, ["id"] = id, ["count"] = 1 };

    private static void Copy(JObject root, string id, string to, Action<JObject> change)
    {
        var copy = (JObject)Of(root, id).DeepClone();
        copy["id"] = copy["apple"] = copy["google"] = to;
        change(copy);
        ((JArray)root["offers"]!).Add(copy);
    }

    private static readonly Dictionary<string, Case> Cases = new()
    {
        ["a bigger pack that is worse"] = Offer("crystals_300", "is worse for each crystal than crystals_145", o => o["gives"]![0]!["count"] = 289),
        ["a bigger pack that costs no more"] = Offer("crystals_13", "costs no more than crystals_5", o => o["usCents"] = 199),
        ["a pack of the same size"] = new("crystals_5b", "costs no more than", r => Copy(r, "crystals_5", "crystals_5b", _ => { })),
        ["a pull that is not worth its crystals"] = Offer("pull_11", "ba_standard_01 wants 50", o => o["pull"]!["worthCrystals"] = 45),
        ["a single pull that is not worth its crystals"] = Offer("pull_1", "ba_standard_01 wants 5", o => o["pull"]!["worthCrystals"] = 6),
        ["a banner that costs something else"] = new("pull_1", "ba_equipment_01 wants 4", r => r["banners"]!.Single(b => (string?)b["id"] == "ba_equipment_01")["crystalsSingle"] = 4, "banners"),
        ["a size that no banner has"] = Offer("pull_11", "ba_standard_01 has no 10 pulls at once", o => o["pull"]!["count"] = 10),
        ["a pull that cannot be bought directly"] = new("offers", "nobody can buy 1 pulls directly on ba_standard_01", r => Of(r, "pull_1")["closed"] = "a test"),
        ["an unknown item"] = Offer("starter_pack", "points at material \"xp_none\", which does not exist", o => o["gives"]![1]!["id"] = "xp_none"),
        ["an unknown item in a closed one"] = Offer("starter_pack", "points at material \"xp_none\", which does not exist", o => { o["closed"] = "a test"; o["gives"]![1]!["id"] = "xp_none"; }),
        ["an unknown unit"] = Offer("starter_pack", "points at unit \"u99\", which does not exist", o => ((JArray)o["choiceOf"]!).Add("u99")),
        ["a price of zero"] = Offer("crystals_5", "usCents: number too small", o => o["usCents"] = 0),
        ["a price below zero"] = Offer("crystals_5", "usCents: number too small", o => o["usCents"] = -199),
        ["a price with a digit too many"] = Offer("crystals_300", "usCents: number too big", o => o["usCents"] = 99990),
        ["a price that no store has"] = Offer("crystals_5", "does not end in 99 cents", o => o["usCents"] = 200),
        ["no word on chance"] = Offer("crystals_5", "random: is missing", o => o.Remove("random")),
        ["a pull that is sold twice"] = new("offers", "2 offers sell 1 pulls directly", r => Copy(r, "pull_1", "pull_1b", _ => { })),
        ["a pull that gives something else"] = Offer("pull_1", "a direct pull gives its pull and nothing else", o => o["gives"] = new JArray(Good("gold"))),
        ["a starter pack with nothing in it"] = Offer("starter_pack", "gives: is missing", o => o.Remove("gives")),
        ["a pull that hides its chance"] = Offer("pull_1", "it is a pull, so its content is random", o => o["random"] = false),
        ["a pack that says it is random"] = Offer("crystals_5", "nothing in it is random", o => o["random"] = true),
        ["a pack that gives a unit"] = Offer("crystals_5", "is not one of the allowed values", o => o["gives"]![0]!["kind"] = "unit"),
        ["a pack that gives something else"] = Offer("crystals_5", "gives crystals and nothing else", o => ((JArray)o["gives"]!).Add(Good("gold"))),
        ["a pack that gives nothing"] = Offer("crystals_5", "gives crystals and nothing else", o => o.Remove("gives")),
        ["a thing without use"] = new("starter_pack", "sells xp_big, which nobody can use", r => r["materials"]!.Single(row => (string?)row["id"] == "xp_big")["unspendable"] = "a test", "growth"),
        ["the currency of an event"] = Offer("starter_pack", "kite_ribbon is the currency of an event", o => ((JArray)o["gives"]!).Add(Good("kite_ribbon"))),
        ["the same thing twice"] = Offer("starter_pack", "names \"crystals\" 2 times", o => ((JArray)o["gives"]!).Add(Good("crystals"))),
        ["a card without days"] = Offer("monthly_card", "daily: is only and always at a monthly card", o => o.Remove("daily")),
        ["a pack with days"] = Offer("crystals_5", "daily: is only and always at a monthly card", o => o["daily"] = new JObject { ["crystals"] = 1, ["days"] = 1 }),
        ["a direct pull without a pull"] = Offer("pull_1", "pull: is only and always at a direct pull", o => o.Remove("pull")),
        ["a starter pack without a choice"] = Offer("starter_pack", "choiceOf: is only and always at a starter pack", o => o.Remove("choiceOf")),
        ["a card that is double"] = Offer("monthly_card", "firstDouble: is only for crystal packs", o => o["firstDouble"] = true),
        ["a second starter pack"] = new("starter_pack_b", "is the second starter pack for sale", r => Copy(r, "starter_pack", "starter_pack_b", _ => { })),
        ["a second card"] = new("monthly_card_b", "is the second monthly card for sale", r => Copy(r, "monthly_card", "monthly_card_b", _ => { })),
        ["the unit of a limited banner"] = Offer("starter_pack", "u01 is the featured unit of ba_limited_01", o => ((JArray)o["choiceOf"]!).Add("u01")),
        ["a unit that is no 5-star"] = new("starter_pack", "u04 is Ascended, the ticket is for 5-star units", r => r["units"]!.Single(u => (string?)u["id"] == "u04")["tier"] = "ascended", "units"),
        ["an alarm too late for Google"] = Rule("closingAlarmHours", 72, "rules.closingAlarmHours"),
        ["a pause after the first refund"] = Rule("refundPauseCount", 1, "rules.refundPauseCount"),
        ["a refund that counts longer than the stores are asked about it"] = Rule("refundPauseDays", 181, "rules.refundPauseDays"),
        ["less time than a parent has"] = Rule("waitingOpenHours", 23, "rules.waitingOpenHours"),
        ["a start that is over at once"] = Rule("startOpenMinutes", 0, "rules.startOpenMinutes"),
        ["less time than cash has"] = Rule("waitingOpenHours", 47, "rules.waitingOpenHours"),
        ["a wait that outlives a deleted account"] = new("rules", "a purchase may wait 73 hours, and an account that is deleted waits for it only 72", r => r["rules"]!["waitingOpenHours"] = 73),
        ["a deleted account that does not wait long enough"] = new("rules", "a purchase may wait 72 hours, and an account that is deleted waits for it only 48", r => r["privacy"]!["paymentWaitDays"] = 2, "regions"),
        ["one size that is not double"] = Offer("crystals_27", "firstDouble: is not the same as at crystals_5", o => o.Remove("firstDouble")),
        ["eleven pulls dearer than eleven single ones"] = Offer("pull_11", "usCents: costs more than 11 times pull_1", o => o["usCents"] = 2199),
        ["a pack with a digit too many"] = Offer("crystals_300", "usCents: a crystal costs less than 1/2 of what it costs in crystals_5", o => o["gives"]![0]!["count"] = 3000),
        ["a pull that is far too dear"] = Offer("pull_1", "usCents: a crystal costs more than 2 times as much as in crystals_5", o => o["usCents"] = 499),
        ["a banner whose many pulls cost something else"] = new("pull_11", "is 50, ba_equipment_01 wants 45", r => r["banners"]!.Single(b => (string?)b["id"] == "ba_equipment_01")["crystalsMulti"] = 45, "banners"),
        ["no offers at all"] = new("-", "offers: is missing", r => r.Remove("offers")),
    };

    public static TheoryData<string> CaseNames => [.. Cases.Keys];

    [Theory]
    [MemberData(nameof(CaseNames))]
    public void RefusesBadLists(string name)
    {
        var made = Cases[name];
        var problems = Check(Sample.Change(Sample.Shipped, made.File, made.Change));
        Assert.True(problems.Any(p => p.File == "money" && p.Id == made.Id && p.Reason.Contains(made.Reason, StringComparison.Ordinal)), string.Join('\n', problems));
    }

    [Fact]
    public void WhatIsShippedIsRight() => Assert.Empty(Check(Sample.Shipped));

    [Fact]
    public void TimesAreThere()
    {
        var times = Shipped.Money!;
        Assert.Equal((60, 72, 24), (times.StartOpenMinutes, times.WaitingOpenHours, times.ClosingAlarmHours));
        Assert.Equal((3, 90), (times.RefundPauseCount, times.RefundPauseDays));
        foreach (var key in new[] { "startOpenMinutes", "waitingOpenHours", "closingAlarmHours", "refundPauseCount", "refundPauseDays" })
            Assert.Contains(Check(Sample.Change(Sample.Shipped, "money", r => ((JObject)r["rules"]!).Remove(key))), p => p.File == "money" && p.Reason.Contains($"{key}: is missing", StringComparison.Ordinal));
    }

    /// <summary>A battle keeps the config it began with, also one from before this file.</summary>
    [Fact]
    public void AnOldVersionStaysReadable()
    {
        var old = ConfigLoader.Load(Sample.Shipped.With("money", null));
        Assert.Null(old.Money);
        Assert.Empty(old.Tables.MoneyOfferTable.All);
    }

    /// <summary>tools/economy lets invented people buy. What they get for it is what stands here.</summary>
    [Fact]
    public void TheEconomyToolBuysTheSame()
    {
        var types = JObject.Parse(File.ReadAllText(Path.Combine(Sample.Root, "tools", "economy", "players.json")))["types"]!;
        var bought = types.SelectMany(type => type["buys"]!).Select(buy => ((string)buy["what"]!, (int)buy["crystals"]!)).Distinct().OrderBy(buy => buy.Item1, StringComparer.Ordinal);
        int Now(string id) => Offers.Single(o => o.Id == id).Gives.Single(g => g.Id == "crystals").Count;
        Assert.Equal(new[]
        {
            ("First purchase of 300, double", Now("crystals_300")), ("Monthly Card, at once", Now("monthly_card")), ("Monthly Card, each day", The(OfferKind.MonthlyCard).Daily!.Crystals),
            ("Pack of 300 crystals", Now("crystals_300")), ("Starter Pack", Now("starter_pack")),
        }, bought);
    }
}
