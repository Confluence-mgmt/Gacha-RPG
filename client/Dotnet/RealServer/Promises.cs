using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Home;
using Game.Menu;
using Game.Quests;
using Game.Results;
using Game.Server.Tests;
using Game.ShopScreens;
using Game.Sim;
using Game.UiKit;
using Xunit.Abstractions;

namespace Game.Client.RealServer;

/// <summary>
/// What a page says that something costs and brings is read off the page, and then the server is asked what has really come and gone. The same once more while
/// the line breaks at the very moment of the tap: the player reads that there was no answer, taps Retry, and it has happened once.
/// </summary>
[Collection(RobotDays.Name)]
public sealed class PromiseTests(PostgresFixture postgres, ITestOutputHelper output)
{
    [Fact]
    public Task ThePageKeepsItsPromise() => PlayAsync(Loss.None);

    [Theory]
    [InlineData(Loss.OfTheRequest)]
    [InlineData(Loss.OfTheAnswer)]
    public Task ALostLineCostsNothing(Loss loss) => PlayAsync(loss);

    private Task PlayAsync(Loss loss) => RobotDays.GrownAsync(postgres, output, (world, old, box) =>
    {
        old.Wait(world.GiveGiftsAsync());
        foreach (var coin in new[] { "arena_medal", "rope_strand", "dupe_token" }) old.Wait(world.GiveAsync(old.Net.Player, coin, 20_000));
        using var phone = RobotDays.ADayWithAnEvent(world, old, box);
        var done = new List<string>();

        // The reward of the day, and nothing for whoever asks twice.
        phone.Until(() => phone.Desk.PopUp is LoginPopUp && phone.Has("Claim"), "the reward of the day");
        Do("login", Sum(phone.Own.Where(e => Regex.IsMatch(e.Id, "^Today/[^/]+/Words$")).Select(e => Purse.Read(e.Text))), "Claim");
        phone.FromHome("Tabs/Menu");
        phone.Tap("Column/LoginRewards");
        Nothing("login once more", MenuFrame.Main);

        phone.FromHome("Gifts");
        foreach (var gift in phone.Own.Where(e => e.Id.StartsWith("Claim/")).Select(e => e.Id).Take(2).ToArray()) Do("gift", Purse.Read(phone.Own.Single(e => e.Id == "Name/" + gift[6..]).Text), gift);
        Assert.Equal(2, done.Count(deed => deed.StartsWith("gift")));

        // Each page claims what it shows, and the reward on the other one is still there.
        foreach (var page in new[] { "Missions", "Starter" })
        {
            phone.FromHome(page);
            var one = phone.Own.First(e => e.Id.StartsWith("Claim/")).Id;
            Do("mission", Purse.Read(Text2("Mission/" + one[6..])), one);
            Do("all missions", Sum(phone.Own.Where(e => e.Id.StartsWith("Claim/")).Select(e => Purse.Read(Text2("Mission/" + e.Id[6..])))), MenuFrame.Main);
        }

        phone.FromHome("Items");
        phone.Tap("Use/refill");
        var refill = Regex.Match(phone.Own.Single(e => e.Id == "Box").Text2!, "Pay ([0-9,]+) Crystals and get ([0-9,]+) energy");
        Do("refill", new() { ["crystals"] = -Purse.Number(refill.Groups[1].Value), ["energy"] = Purse.Number(refill.Groups[2].Value) }, "Yes");

        phone.FromHome("Tabs/Shop");
        foreach (var offer in phone.Own.Where(e => e.Id.Split('/') is ["Offer", _, _] && Parts.Answers(e)).Select(e => e.Id).ToArray()) Buy(offer);
        phone.FromHome("Tabs/Shop");
        phone.Tap("MoreRoom");
        foreach (var room in phone.Own.Where(e => e.Id.StartsWith("Room/") && Parts.Answers(e)).Select(e => e.Id).ToArray())
        {
            if (!phone.Has(room)) phone.Tap("MoreRoom");
            Buy(room);
        }
        phone.FromHome("Town");
        phone.Tap("House/Alchemist");
        foreach (var shop in phone.Own.Where(e => e.Id.StartsWith("Shops/")).Select(e => e.Id).ToArray())
        {
            phone.Tap(shop);
            foreach (var line in phone.Own.Where(e => e.Id.StartsWith("Line/") && Parts.Answers(e) && e.Tint != "off").Select(e => e.Id).Take(4).ToArray()) Buy(line);
        }

        phone.FromHome("Town");
        phone.Tap("House/Forge");
        phone.Tap("Recipe/0");
        var price = phone.Own.Where(e => Regex.IsMatch(e.Id, "^Need/[0-9]+/Words$")).Select(e => Regex.Match(e.Text!, "^(.+): ([0-9,]+), you have")).ToDictionary(m => Purse.IdOf(m.Groups[1].Value), m => -Purse.Number(m.Groups[2].Value));
        Do("forge", Sum([price, new() { [Purse.IdOf(phone.Own.Single(e => e.Id == "Box").Text!)] = 1 }]), "Craft");

        phone.FromHome("Tabs/Equip");
        phone.Tap("Equip_sell");
        var free = phone.Own.First(e => e.Id.StartsWith("Card/") && Parts.Answers(e) && e.Tint != "off" && e.Mark == null).Id;
        phone.Tap(free);
        phone.Tap(MenuFrame.Main);
        phone.Pass(3);
        var sale = Regex.Match(phone.Own.Single(e => e.Id == "Box").Text2!, "Sell ([0-9,]+) items for ([0-9,]+) gold");
        Do("sale", new() { [Purse.AnyItem] = -Purse.Number(sale.Groups[1].Value), ["gold"] = Purse.Number(sale.Groups[2].Value) }, "Yes");

        phone.FromHome("Tabs/Equip");
        phone.Tap("Equip_enhance");
        phone.Tap("Card/0");
        Do("a better item", new()
        {
            [Purse.AnyMaterial] = -phone.Own.Where(e => Regex.IsMatch(e.Id, "^Place/[0-9]+$") && e.Text?.Contains('/') == true).Sum(e => Purse.Number(e.Text!.Split('/')[1])),
            ["gold"] = -Purse.Number(phone.Own.Single(e => e.Id == "Cost").Text!),
        }, MenuFrame.Main);

        foreach (var (banner, button, count) in new[] { ("ba_limited_01", "Single", 1), ("ba_equipment_01", "Multi", 11) })
        {
            phone.FromHome("Tabs/Summon");
            phone.Tap("Banner/" + banner);
            phone.Tap(button);
            Do("summon", new() { ["crystals"] = -Purse.Number(phone.Own.Single(e => e.Id == "Price").Text!), [Purse.AnyUnitOrItem] = count }, "Yes");
            phone.SeeReveal();
        }

        // What the event brings for a fight stands on its own page, and the page after the fight has to say the same (T-223).
        phone.FromHome("Exploring");
        phone.Tap(phone.Own.First(e => e.Id.StartsWith("Event/") && Parts.Answers(e)).Id);
        var strands = Regex.Match(phone.Own.Single(e => e.Id == "None").Text!, "^Win any stage: ([0-9]+) (.+) for each point of energy");

        // A fight takes its energy when it begins, and brings what its last page shows.
        phone.FromHome("Exploring");
        phone.Tap("Pages/training");
        phone.Tap("Daily/d_gold");
        phone.Tap(phone.Own.Last(e => e.Id.StartsWith("Stage/") && Parts.Answers(e)).Id);
        var energy = Purse.Number(phone.Own.Single(e => e.Id == "Cost").Text!.Split(' ')[^1]);
        Do("a fight begins", new() { ["energy"] = -energy }, MenuFrame.Main, () => Assert.True(phone.HasFight, phone.Where));
        var before = Purse.Of(phone);
        phone.Wire.Lose = call => call == "FinishBattle" ? loss : Loss.None;
        Assert.Equal(BattleOutcome.Victory, phone.Fight());
        phone.Settle();
        Retry("the end of a fight");
        Assert.True(phone.Desk.Page is EndPage, phone.Where);
        output.WriteLine(phone.Where);
        for (var i = 0; i < 5 && phone.Desk.Page is not DropsPage; i++) phone.Tap(EndPage.Anywhere);
        phone.Pass(10);
        output.WriteLine(phone.Where);
        var drops = new List<Dictionary<string, long>>();
        foreach (var drop in phone.Own.Where(e => Regex.IsMatch(e.Id, "^(Drop|Luck)/[0-9]+$") && Parts.Answers(e)).Select(e => e.Id).ToArray())
        {
            phone.Tap(drop);
            var said = phone.Own.Single(e => e.Id == "Box");
            drops.Add(Purse.Read(said.Text + " " + said.Text2));
            phone.Tap("Close");
        }
        Assert.Equal(energy * Purse.Number(strands.Groups[1].Value), Sum(drops).GetValueOrDefault(Purse.IdOf(strands.Groups[2].Value)));
        Purse.Of(phone).Keeps(before, Sum(drops), "the end of a fight");
        Assert.True(done.Count >= 24, "something was not there to be tried: " + string.Join(", ", done));
        output.WriteLine($"{done.Count} deeds: {string.Join(", ", done)}");

        string? Text2(string id) => phone.Own.Single(e => e.Id == id).Text2;

        void Buy(string line)
        {
            phone.Tap(line);
            if (phone.Desk.PopUp is not BuyPopUp) return;
            if (phone.Own.Single(e => e.Id == "Buy").Tint != "off")
                Do("shop: " + line, Sum([.. phone.Own.Where(e => Regex.IsMatch(e.Id, "^Gives/[0-9]+/Name$")).Select(e => Purse.Read(e.Text)), phone.Own.Where(e => Regex.IsMatch(e.Id, "^Price/[0-9]+$")).ToDictionary(e => e.Means!, e => -Purse.Number(e.Text!.Split(' ')[0]))]), "Buy");
            while (phone.Desk.PopUp != null && phone.Has("Close")) phone.Tap("Close");
        }

        void Nothing(string what, string button)
        {
            var held = Purse.Of(phone);
            phone.Tap(button);
            Purse.Of(phone).Keeps(held, [], what);
        }

        void Do(string what, Dictionary<string, long> promise, string button, Action? after = null)
        {
            var held = Purse.Of(phone);
            phone.Wire.Lose = _ => loss;
            phone.Tap(button);
            Retry(what);
            after?.Invoke();
            Purse.Of(phone).Keeps(held, promise, what);
            done.Add($"{what} ({Purse.Say(promise)})");
        }

        // The line is there again, and the player taps the one button that the message has for that.
        void Retry(string what)
        {
            var tries = phone.Wire.Lost;
            phone.Wire.Lose = null;
            if (loss == Loss.None) return;
            Assert.True(tries > 0, what + ": nothing was sent, so nothing was lost");
            Assert.True(IsOffline(phone), $"{what}: nobody says that the line broke. {phone.Where}");
            for (var i = 0; i < 5 && IsOffline(phone); i++) phone.Tap("Yes");
            Assert.False(IsOffline(phone), what + ": Retry does nothing");
        }
    });

    internal static bool IsOffline(Phone phone) => phone.Desk.PopUp is MessagePopUp && phone.Has("Yes") && phone.Own.Any(e => e.Id == "Box" && e.Text == phone.Words.Text("offline.title"));

    private static Dictionary<string, long> Sum(IEnumerable<Dictionary<string, long>> all) => all.SelectMany(one => one).GroupBy(one => one.Key).ToDictionary(one => one.Key, one => one.Sum(x => x.Value));
}
