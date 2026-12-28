using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>social.json, rooms.json and what regions.json says beside the countries: the shipped rows, and one sentence for each mistake.</summary>
public class PeopleConfigTests
{
    private static readonly GameConfig Shipped = ConfigLoader.Load(Sample.Shipped);

    private static List<ConfigProblem> Check(ConfigFiles files) => [.. new ConfigValidator().Check(files)];

    private static readonly Dictionary<string, (string File, string Id, string Reason, Action<JObject> Change)> Cases = new()
    {
        ["a first battle for nothing we know"] = ("social", "friends.firstBattle", "currency \"golb\", which does not exist", r => r["friends"]!["firstBattle"]!["id"] = "golb"),
        ["more than the database takes"] = ("social", "-", "firstBattlesMost: number too big", r => r["friends"]!["firstBattlesMost"] = 1_001),
        ["officers only"] = ("social", "guilds", "30 officers do not fit into 30 places with a leader", r => r["guilds"]!["mostOfficers"] = 30),
        ["steps that do not rise"] = ("social", "guilds.goalSteps", "the step at 50 wins is not above the one before it", r => r["guilds"]!["goalSteps"]![0]!["wins"] = 50),
        ["a step that gives what nobody knows"] = ("social", "guilds.goalSteps", "currency \"golb\", which does not exist", r => r["guilds"]!["goalSteps"]![2]!["gives"]![0]!["id"] = "golb"),
        ["a step that gives one thing twice"] = ("social", "guilds.goalSteps", "names \"guild_mark\" 2 times", r => ((JArray)r["guilds"]!["goalSteps"]![0]!["gives"]!).Add(r["guilds"]!["goalSteps"]![0]!["gives"]![0]!.DeepClone())),
        ["a name that does not fit"] = ("social", "names", "do not fit, or not into 15 bytes", r => r["names"]!["maxBytes"] = 15),
        ["a name with more letters at least than at most"] = ("social", "names", "17 to 16 letters do not fit", r => r["names"]!["minLetters"] = 17),
        ["a letter as a mark"] = ("social", "texts", "the mark \"x\" is none", r => r["texts"]!["marks"] = "-x"),
        ["a bad word with a space"] = ("social", "badWords", "\"so bad\" has letters or signs that no name has", r => r["badWords"] = Bad("so bad")),
        ["a word that is bad and allowed"] = ("social", "allowedWords", "is bad and allowed", r => (r["badWords"], r["allowedWords"]) = (Bad("blorp"), new JArray("Blorp"))),
        ["a player's name that does not fit"] = ("player_names", "name", "2 to 12 letters do not fit, or not into 11 bytes", r => r["rules"]!["name"]!["maxBytes"] = 11),
        ["a letter as a mark in a player's name"] = ("player_names", "name", "the mark \"x\" is none", r => r["rules"]!["name"]!["marks"] = "x"),
        ["a reserved name with a digit"] = ("player_names", "reserved", "\"Player1\" has other signs than A to Z", r => ((JArray)r["rules"]!["reserved"]!).Add("Player1")),
        ["a reserved name of one letter"] = ("player_names", "reserved", "\"OOo\" has only one letter", r => ((JArray)r["rules"]!["reserved"]!).Add("OOo")),
        ["a word that is reserved and allowed"] = ("social", "allowedWords", "\"admin\" is reserved and allowed", r => r["allowedWords"] = new JArray("admin")),
        ["a word that is reserved and allowed, with an accent"] = ("social", "allowedWords", "\"\u00C4dmin\" is reserved and allowed", r => r["allowedWords"] = new JArray("\u00C4dmin")),
        ["a word that is bad and allowed, with an accent"] = ("social", "allowedWords", "\"Bl\u00F8rp\" is bad and allowed", r => (r["badWords"], r["allowedWords"]) = (Bad("blorp"), new JArray("Bl\u00F8rp"))),
        ["a reserved word that is harmless too"] = ("player_names", "harmless", "\"Syst\u00E9m\" is reserved and allowed", r => ((JArray)r["rules"]!["harmless"]!).Add("Syst\u00E9m")),
        ["a word reserved inside others of one letter"] = ("player_names", "reservedInside", "\"aAa\" has only one letter", r => ((JArray)r["rules"]!["reservedInside"]!).Add("aAa")),
        ["a reserved word that is a number in letters"] = ("player_names", "reserved", "\"Lol\" looks like a number", r => ((JArray)r["rules"]!["reserved"]!).Add("Lol")),
        ["a word reserved inside others that is a number in letters"] = ("player_names", "reservedInside", "\"Olli\" looks like a number", r => ((JArray)r["rules"]!["reservedInside"]!).Add("Olli")),
        ["a harmless word with a sign"] = ("player_names", "harmless", "\"Ad-min\" has letters or signs that no name has", r => ((JArray)r["rules"]!["harmless"]!).Add("Ad-min")),
        ["a harmless word in another script"] = ("player_names", "harmless", "\"\u0436admin\" has letters or signs that no name has", r => ((JArray)r["rules"]!["harmless"]!).Add("\u0436admin")),
        ["a harmless word with a long s"] = ("player_names", "harmless", "\"\u017Fysadmin\" has letters or signs that no name has", r => ((JArray)r["rules"]!["harmless"]!).Add("\u017Fysadmin")),
        ["a harmless word with two letters in one"] = ("player_names", "harmless", "\"\u0132admin\" has letters or signs that no name has", r => ((JArray)r["rules"]!["harmless"]!).Add("\u0132admin")),
        ["a bad word in another script"] = ("social", "badWords", "\"\u0436blorp\" has letters or signs that no name has", r => r["badWords"] = Bad("\u0436blorp")),
        ["an allowed word in another script"] = ("social", "allowedWords", "\"\u0436blorp\" has letters or signs that no name has", r => r["allowedWords"] = new JArray("\u0436blorp")),
        ["a harmless word with nothing reserved in it"] = ("player_names", "harmless", "\"Wolf\" has no reserved word in it", r => ((JArray)r["rules"]!["harmless"]!).Add("Wolf")),
        ["a telephone number as a name"] = ("player_names", "-", "mostDigits: number too big", r => r["rules"]!["mostDigits"] = 7),
        ["a name without a letter"] = ("player_names", "-", "leastLetters: number too small", r => r["rules"]!["leastLetters"] = 0),
        ["more letters than fit into a name"] = ("player_names", "leastLetters", "13 letters do not fit into 12", r => r["rules"]!["leastLetters"] = 13),
        ["a reserved word that no name could have"] = ("player_names", "reservedInside", "\"Administrator\" does not fit into a name of 12 letters", r => ((JArray)r["rules"]!["reservedInside"]!).Add("Administrator")),
        ["no days between two names"] = ("player_names", "-", "changeDays: number too small", r => r["rules"]!["changeDays"] = 0),
        ["no report of a name in a day"] = ("player_names", "-", "perDay: number too small", r => r["rules"]!["reports"]!["perDay"] = 0),
        ["reports that go before the day is over"] = ("player_names", "-", "keepDays: number too small", r => r["rules"]!["reports"]!["keepDays"] = 0),
        ["no rules for reports of names"] = ("player_names", "-", "reports: is missing", r => ((JObject)r["rules"]!).Remove("reports")),
        ["a number too few"] = ("rooms", "-", "countdownMs: is missing", r => ((JObject)r["rules"]!).Remove("countdownMs")),
        ["more than all of the reward"] = ("rooms", "-", "idleShareBp: number too big", r => r["rules"]!["idleShareBp"] = 10_001),
        ["nothing for whoever does nothing"] = ("rooms", "-", "idleShareBp: number too small", r => r["rules"]!["idleShareBp"] = 0),
        ["a late first step"] = ("matching", "steps", "the first step does not begin at 0", r => r["steps"]![0]!["afterMs"] = 1),
        ["a step at the same time"] = ("matching", "steps", "the step after 5000 is not later than the one before it", r => r["steps"]![2]!["afterMs"] = 5_000),
        ["a step that looks less far"] = ("matching", "steps", "the step after 10000 looks less far than the one before it", r => r["steps"]![2]!["delayMs"] = 99),
        ["a step for weaker friends only"] = ("matching", "steps", "the step after 10000 looks less far than the one before it", r => r["steps"]![2]!["powerBp"] = 1_499),
        ["a region twice"] = ("matching", "regions", "names \"eu\" 2 times", r => ((JArray)r["regions"]!).Add("eu")),
        ["bad networks that cost more"] = ("matching", "freeLosses", "4 lost connections are free but 5 times leaving", r => r["freeLosses"] = 4),
        ["a group that waits as long as a seat"] = ("matching", "gatherMs", "60000 is not less than the 60000 for which a room holds a seat", r => r["gatherMs"] = 60_000),
        ["no region"] = ("matching", "-", "regions", r => r["regions"] = new JArray()),
        ["a feature twice"] = ("regions", "privacy.access", "names \"Friends\" 2 times", r => r["privacy"]!["access"]![0]!["feature"] = "friends"),
        ["a feature for children"] = ("regions", "-", "is not one of the allowed values", r => r["privacy"]!["access"]![0]!["from"] = "child"),
        ["paid pulls too young"] = ("regions", "privacy.access", "PaidPull is open from YoungTeen, spec 18.4 allows it from OldTeen", r => Row(r, "paid_pull")["from"] = "young_teen"),
        ["paid pulls without purchases"] = ("regions", "privacy.access", "somebody could buy a pull but nothing else", r => Row(r, "paid_pull").Remove("closed")),
        ["purchases later than paid pulls"] = ("regions", "privacy.access", "opens later than PaidPull", r =>
            {
                Row(r, "paid_pull").Remove("closed");
                Row(r, "purchase").Remove("closed");
                Row(r, "purchase")["from"] = "adult";
            }
        ),
        ["a region that is no country"] = ("regions", "europe", "regions[0].id: pattern mismatch", r => r["regions"] = JArray.Parse("""[{ "id": "europe", "paidRandomItems": true }]""")),
        ["a deletion that takes too long"] = ("regions", "privacy", "a deletion could take 29 days with an open payment, more than 28", r => r["privacy"]!["paymentWaitDays"] = 15),
    };

    public static IEnumerable<object[]> Names => Cases.Keys.Select(name => new object[] { name });

    [Theory]
    [MemberData(nameof(Names))]
    public void EachMistakeIsNamed(string name)
    {
        var (file, id, reason, change) = Cases[name];
        var problems = Check(Sample.Change(Sample.Shipped, file, change));
        Assert.True(problems.Exists(p => p.File == file && p.Id == id && p.Reason.Contains(reason, StringComparison.Ordinal)), string.Join("\n", problems));
    }

    [Fact]
    public void AHarmlessWordIsNotBadToo()
    {
        var files = Sample.Change(Sample.Shipped, "social", r => r["badWords"] = Bad("systematic"));
        Assert.Contains(Check(files), p => p is { File: "player_names", Id: "harmless", Reason: "\"Systematic\" is bad and allowed" });
    }

    /// <summary>13.5, 13.6, 18.4 and 23 of the spec, and the ticket of guilds. The others are ours: config/README.md.</summary>
    [Fact]
    public void FriendAndGuildNumbers()
    {
        var (friends, guilds) = (Shipped.Social!.Friends, Shipped.Social.Guilds);
        Assert.Equal((100, 14, "crystals", 1, 100), (friends.MostFriends, friends.RequestDays, friends.FirstBattle.Id, friends.FirstBattle.Count, friends.FirstBattlesMost));
        Assert.Equal((30, 3, 30, 14, 24, 5), (guilds.MostMembers, guilds.MostOfficers, guilds.LeaderGoneDays, guilds.RequestDays, guilds.LeaveWaitHours, guilds.ReportsPerDay));
        Assert.Equal([(20, "guild_mark", 50), (50, "guild_mark", 100), (100, "guild_mark", 150)], guilds.GoalSteps.Select(step => (step.Wins, step.Gives.Single().Id, step.Gives.Single().Count)));
    }

    /// <summary>Ticket T-164: 2 to 12 letters, and one change in 30 days. The other numbers are ours.</summary>
    [Fact]
    public void PlayerNameNumbers()
    {
        var names = Shipped.PlayerNames!;
        Assert.Equal((2, 12, 30), (names.Name.MinLetters, names.Name.MaxLetters, names.ChangeDays));
        Assert.Contains("Player", names.Reserved); // what the app calls somebody without a name
        Assert.Equal((1, 5), (names.LeastLetters, names.MostDigits)); // a telephone number has more, and so has a tag

        Assert.Equal((10, 90), (names.Reports!.PerDay, names.Reports.KeepDays));

        // A version from before the reports stays readable, and nobody can report with it.
        var text = JObject.Parse(Sample.Shipped.Text("player_names")!);
        ((JObject)text["rules"]!).Remove("reports");
        Assert.Null(ConfigLoader.Load(Sample.Shipped.With("player_names", text.ToString())).PlayerNames!.Reports);

        // A version from before the file stays readable, and the validator wants it now.
        var before = Sample.Shipped.With("player_names", null);
        Assert.Null(ConfigLoader.Load(before).PlayerNames);
        Assert.Contains(Check(before), p => p is { File: "player_names", Reason: "the file is missing" });
    }

    /// <summary>13.1, 13.2 and 13.4.</summary>
    [Fact]
    public void RoomNumbers()
    {
        var rooms = Shipped.Rooms!;
        Assert.Equal((3_000, 3_000, 18, 3, 5_000), (rooms.CountdownMs, rooms.AutoAfterMs, rooms.Phrases, rooms.IdleWinsInFull, rooms.IdleShareBp));
        Assert.Equal((3_000, 1_000, 3_000), (rooms.ArtsChainMs, rooms.ArtsChainStepBp, rooms.ArtsChainMostBp));
    }

    /// <summary>13.1 says 25% and the offer after 20 seconds. The way there and the rest are ours.</summary>
    [Fact]
    public void MatchingNumbers()
    {
        var matching = Shipped.Matching!;
        Assert.Equal([(0, 1_000, 50), (5_000, 1_500, 100), (10_000, 2_500, 150)], matching.Steps.Select(step => (step.AfterMs, step.PowerBp, step.DelayMs)));
        Assert.Equal((20_000, 2_500, 7 * 86_400_000, 10_000), (matching.OfferAfterMs, matching.BorrowPowerBp, matching.RecentMs, matching.GatherMs));
        Assert.Equal((5, 8, 300_000, 30_000), (matching.FreeLeaves, matching.FreeLosses, matching.LeaveWindowMs, matching.PauseMs));
        Assert.Null(ConfigLoader.Load(Sample.Shipped.With("matching", null)).Matching); // a version from before it
    }

    /// <summary>18.4 and ruling R46. Nothing with real money is open, and no country is until a lawyer has looked at it.</summary>
    [Fact]
    public void AgesAndCountries()
    {
        var privacy = Shipped.Privacy!;
        Assert.Equal(["Purchase OldTeen", "PaidPull OldTeen"], privacy.Access.Where(row => row.Closed != null).Select(row => $"{row.Feature} {row.From}"));
        Assert.Equal(Enum.GetValues<GatedFeature>().Order(), privacy.Access.Select(row => row.Feature).Order());
        Assert.All(privacy.Access.Where(row => row.Closed == null), row => Assert.Equal(YoungestBand.YoungTeen, row.From));
        Assert.Equal((3, 7, 14, 3), (privacy.CountryCountsDays, privacy.RaiseWaitDays, privacy.DeletionWaitDays, privacy.PaymentWaitDays));
        Assert.Equal(0, Shipped.Tables.RegionTable.Count);
    }

    /// <summary>A version from before the two files stays readable, for its battles.</summary>
    [Fact]
    public void AnOldVersionIsRead()
    {
        var old = ConfigLoader.Load(Sample.Shipped.With("social", null).With("rooms", null).With("regions", """{ "regions": [] }"""));
        Assert.Equal((null, null, null), (old.Social, old.Rooms, old.Privacy));
        Assert.Equal(["rooms", "social"], Check(Sample.Shipped.With("social", null).With("rooms", null)).Where(p => p.Reason == "the file is missing").Select(p => p.File).Order());
    }

    private static JArray Bad(string word) => [new JObject { ["word"] = word, ["wholeOnly"] = false }];

    private static JObject Row(JObject root, string feature) => root["privacy"]!["access"]!.OfType<JObject>().First(row => (string?)row["feature"] == feature);
}
