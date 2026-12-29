using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Game.Contracts;
using Game.Menu;

namespace Game.Client.RealServer;

/// <summary>
/// All that a player has, as the server says it when it is asked anew. Not what the app believes: that is what the pages show. By the ids of /config, and
/// "energy", "unit_places" and "item_places" beside them.
/// </summary>
public sealed partial class Purse
{
    /// <summary>For a promise that does not say which one: "Sell 1 items".</summary>
    public const string AnyItem = "any item", AnyUnitOrItem = "any unit or item", AnyMaterial = "any material";

    /// <summary>"Gold x500 and 13 more": so many other kinds of things, each of them more than before.</summary>
    public const string AnyMore = "any more kinds";

    private readonly Dictionary<string, long> _held = [];
    private readonly HashSet<string> _units = [], _items = [];

    public static Purse Of(Phone phone)
    {
        var purse = new Purse();
        var wallet = phone.Ask(phone.Net.Service<IWalletService>().GetWallet().ResponseAsync);
        var box = phone.Ask(phone.Net.Service<IBoxService>().GetBox().ResponseAsync);
        var energy = phone.Ask(phone.Net.Service<IDailyService>().GetDaily().ResponseAsync).Energy;
        purse._held["crystals"] = wallet.CrystalsPaid + wallet.CrystalsFree - wallet.CrystalsOwed;
        foreach (var item in wallet.Items) purse._held[item.Item] = item.Count;
        purse._held["energy"] = energy.Points;
        (purse._held["unit_places"], purse._held["item_places"]) = (box.UnitPlaces, box.ItemPlaces);
        foreach (var unit in box.Units.GroupBy(u => u.Unit)) (purse._held[unit.Key], _) = (unit.Count(), purse._units.Add(unit.Key));
        foreach (var item in box.Items.GroupBy(i => i.Item)) (purse._held[item.Key], _) = (item.Count(), purse._items.Add(item.Key));
        Assert.True(purse._held.Values.All(count => count >= 0), "less than nothing: " + Say(purse._held.Where(one => one.Value < 0)));
        return purse;
    }

    /// <summary>What has come (above zero) and gone (below) since then has to be the promise, and nothing else.</summary>
    public void Keeps(Purse before, Dictionary<string, long> promise, string what)
    {
        var change = _held.Keys.Union(before._held.Keys).Select(id => (Id: id, By: _held.GetValueOrDefault(id) - before._held.GetValueOrDefault(id))).Where(one => one.By != 0).ToDictionary(one => one.Id, one => one.By);
        var left = new Dictionary<string, long>(change);
        foreach (var (id, count) in promise.Where(one => !IsAny(one.Key)))
        {
            left[id] = left.GetValueOrDefault(id) - count;
            if (left[id] == 0) left.Remove(id);
        }
        foreach (var (any, count) in promise.Where(one => IsAny(one.Key)))
        {
            if (any == AnyMore)
            {
                if (left.Count != count || left.Values.Any(by => by <= 0)) continue;
                left.Clear();
                promise = promise.Where(one => one.Key != any).ToDictionary();
                continue;
            }
            var of = left.Where(one => any switch
            {
                AnyItem => IsItem(one.Key),
                AnyUnitOrItem => IsItem(one.Key) || IsUnit(one.Key),
                _ => !IsItem(one.Key) && !IsUnit(one.Key) && one.Key is not ("gold" or "crystals" or "energy"),
            }).ToArray();
            if (of.Sum(one => one.Value) != count) continue; // and so it stays in what is left
            foreach (var (id, _) in of) left.Remove(id);
            promise = promise.Where(one => one.Key != any).ToDictionary();
        }
        // A point of energy can come by itself while the page is read.
        if (left.GetValueOrDefault("energy") == 1) left.Remove("energy");
        Assert.True(left.Count == 0 && !promise.Keys.Any(IsAny), $"{what}: the page promised {Say(promise)}, and what changed is {Say(change)}");

        bool IsItem(string id) => _items.Contains(id) || before._items.Contains(id);
        bool IsUnit(string id) => _units.Contains(id) || before._units.Contains(id);
    }

    private static bool IsAny(string id) => id.StartsWith("any ");

    public static string Say(IEnumerable<KeyValuePair<string, long>> things) => things.Any() ? string.Join(", ", things.Select(one => $"{one.Key} {one.Value:+#;-#;0}")) : "nothing";

    /// <summary>"Gold x500, Crystals x1", as the pages write it.</summary>
    public static Dictionary<string, long> Read(string? words, int sign = 1)
    {
        var promise = new Dictionary<string, long>();
        if (words != null && More().Match(words) is { Success: true } more)
        {
            promise[AnyMore] = Number(more.Groups[1].Value);
            words = words[..more.Index];
        }
        foreach (Match one in Thing().Matches((words ?? "").Replace("You pay ", "")))
        {
            var id = Ids.TryGetValue(one.Groups["name"].Value.Trim(), out var known) ? known : throw new InvalidOperationException($"nothing is called '{one.Groups["name"].Value}' in '{words}'");
            promise[id] = promise.GetValueOrDefault(id) + sign * Number(one.Groups["count"].Value);
        }
        return promise.Keys.Any(id => !IsAny(id)) ? promise : throw new InvalidOperationException($"there is no promise in '{words}'");
    }

    public static long Number(string text) => long.Parse(text.Replace(",", ""), CultureInfo.InvariantCulture);

    public static string IdOf(string name) => Ids[name];

    /// <summary>The names that players read, and what they stand for.</summary>
    private static readonly Dictionary<string, string> Ids = Names();

    private static Dictionary<string, string> Names()
    {
        var ids = new Dictionary<string, string>();
        foreach (var file in Directory.GetFiles(Path.Combine(World.Repo, "strings/names"), "*.en.json").Append(Path.Combine(World.Repo, "strings/names.en.json")))
            foreach (var one in JsonDocument.Parse(File.ReadAllText(file)).RootElement.EnumerateObject())
                if (one.Name.Split('.') is ["item" or "unit", var id]) ids.TryAdd(one.Value.GetString()!, id);
        foreach (var file in Directory.GetFiles(Path.Combine(World.Repo, "strings"), "*.en.json", SearchOption.AllDirectories))
            foreach (var one in JsonDocument.Parse(File.ReadAllText(file)).RootElement.EnumerateObject())
                if (one.Name is "shop.unit_places" or "shop.item_places") ids.TryAdd(one.Value.GetString()!, one.Name[5..]);
        return ids;
    }

    [GeneratedRegex(@"(?:^|, |\n)(?<name>[^,\n]+?) x(?<count>[0-9][0-9,]*)(?=$|, |\n)")]
    private static partial Regex Thing();

    [GeneratedRegex(" and ([0-9]+) more$")]
    private static partial Regex More();
}
