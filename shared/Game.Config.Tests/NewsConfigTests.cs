using System.Globalization;
using Game.Config.Validator;
using Newtonsoft.Json.Linq;

namespace Game.Config.Tests;

/// <summary>news.json: one sentence for each mistake, and what the shipped news say is how the game is.</summary>
public class NewsConfigTests
{
    private static readonly GameConfig Shipped = ConfigLoader.Load(Sample.Shipped);

    private static readonly Dictionary<string, (string Id, string Reason, Action<JObject> Change)> Cases = new()
    {
        ["an address"] = ("one", "leads out of the game", r => r["text"] = "Look at https://example.com now"),
        ["an address without its beginning"] = ("one", "leads out of the game", r => r["text"] = "Look at www.example now"),
        ["an address as people say it"] = ("one", "leads out of the game", r => r["title"] = "Go to example.com"),
        ["an address for mail"] = ("one", "leads out of the game", r => r["text"] = "Write to us@example"),
        ["an address in other words"] = ("one", "leads out of the game", r => r["text"] = "Tap javascript:alert"),
        ["markup"] = ("-", "text", r => r["text"] = "<b>Big</b>"),
        ["markup in the title"] = ("-", "title", r => r["title"] = "<size=90>Big"),
        ["a place that no app has"] = ("-", "place", r => r["place"] = "https://example.com"),
        ["a picture from somewhere"] = ("-", "picture", r => r["picture"] = "../../secret.png"),
        ["a bracket that is no name"] = ("one", "is no name", r => r["text"] = "You get {count} pieces"),
        ["a bracket that stays open"] = ("one", "is no name", r => r["text"] = "You get {name:item.gold"),
        ["over before it begins"] = ("one", "is not after", r => r["endsAt"] = "2027-01-01T04:00:00Z"),
        ["no day"] = ("one", "is no date", r => r["endsAt"] = "2027-02-30T04:00:00Z"),
        ["no end"] = ("-", "endsAt", r => r.Remove("endsAt")),
        ["too long for its page"] = ("-", "text", r => r["text"] = new string('a', 401)),
    };

    public static TheoryData<string> Names() => new(Cases.Keys);

    [Theory]
    [MemberData(nameof(Names))]
    public void EachMistakeIsNamed(string name)
    {
        var (id, reason, change) = Cases[name];
        var row = JObject.Parse("""{ "id": "one", "kind": "new", "startsAt": "2027-01-01T04:00:00Z", "endsAt": "2027-02-01T04:00:00Z", "title": "One", "text": "You get {name:item.gold}. Fine.", "picture": "skies", "place": "arena" }""");
        Assert.Empty(Problems(row));
        change(row);
        var problems = Problems(row);
        Assert.True(problems.Any(p => p.Reason.Contains(reason, StringComparison.Ordinal) && (id == "-" || p.Id == id)), string.Join("\n", problems));
    }

    [Fact]
    public void OneIdIsOneStory()
    {
        var twice = JObject.Parse(Sample.Shipped.Text("news")!);
        ((JArray)twice["news"]!).Add(twice["news"]![0]!.DeepClone());
        Assert.Contains(new ConfigValidator().Check(Sample.Shipped.With("news", twice.ToString())), p => p.File == "news");
    }

    /// <summary>Whoever changes one of these numbers or days has to write the news anew.</summary>
    [Fact]
    public void WhatTheNewsSayIsTrue()
    {
        Assert.InRange(Shipped.Tables.NewsItemTable.Count, 1, 6);

        var rope = Shipped.Tables.GameEventTable.FindById("ev_rope_01");
        var (from, to) = (Moment.Read(rope.StartsAt!), Moment.Read(rope.EndsAt!));
        Assert.Equal(EventForm.Collection, rope.Template);
        Says("rope_2027_01", $"Until {Day(to)}, {to:HH:mm} UTC", "costs energy", "{name:item." + rope.Currency + "}", "{name:shop." + rope.Shop + "}", $"until {Day(to.AddDays(Shipped.Events!.ShopDays))}", $"{to:HH:mm} UTC");
        Assert.Equal("{name:event.ev_rope_01}", News("rope_2027_01").Title);
        Assert.Equal((from, to), (Moment.Read(News("rope_2027_01").StartsAt), Moment.Read(News("rope_2027_01").EndsAt)));

        Says("arena_2027_01", $"rank {Needs(UnlockFeature.Arena).Rank}", "team of four", "up to five tries", "every 30 minutes");
        var arena = Shipped.Arena!.Rules;
        Assert.Equal((4, 5, 30 * 60_000), (arena.TeamSize, arena.StoredTries, arena.TryRegenMs));

        Assert.Equal("s1_10", Needs(UnlockFeature.Coop).Stage);
        Says("rooms_2027_01", "stage 1-10", "Up to four players", "Only the host pays energy");

        Assert.Equal(UnlockUnit.AwakenedUnit, Needs(UnlockFeature.WeeklyRaid).Unit);
        Says("raid_2027_01", $"rank {Needs(UnlockFeature.WeeklyRaid).Rank}", "one awakened unit", "first three wins of a week");
        Assert.Equal(3, Shipped.WeeklyRaid!.Rules.FullWinsPerWeek);
        Assert.True(Shipped.WeeklyRaid.Weeks.All(week => week.Turns.Select(turn => turn.Boss).Distinct().Count() > 1), "another boss each week");

        static string Day(DateTimeOffset day) => day.ToString("d MMMM", CultureInfo.InvariantCulture);
        static Unlock Needs(UnlockFeature what) => Shipped.Story!.Unlocks.Single(line => line.Feature == what);
    }

    private static NewsItem News(string id) => Shipped.Tables.NewsItemTable.FindById(id);

    private static void Says(string id, params string[] words) => Assert.All(words, word => Assert.Contains(word, News(id).Text, StringComparison.Ordinal));

    private static List<ConfigProblem> Problems(JObject row) => [.. new ConfigValidator().Check(Sample.Shipped.With("news", new JObject { ["news"] = new JArray(row) }.ToString())).Where(p => p.File == "news")];
}
